using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Privora.Engine
{
    /// <summary>Image edits used to build the benchmark (all synthetic; nothing is downloaded).</summary>
    internal static class Tx
    {
        private static readonly Typeface Face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

        public static BitmapSource Load(string path, int maxSide)
        {
            var bytes = File.ReadAllBytes(path);
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bi.StreamSource = new MemoryStream(bytes, false);
            bi.DecodePixelWidth = maxSide;
            bi.EndInit();
            BitmapSource s = bi;
            if (s.PixelHeight > maxSide) { s = new TransformedBitmap(s, new ScaleTransform((double)maxSide / s.PixelHeight, (double)maxSide / s.PixelHeight)); }
            return Freeze(new FormatConvertedBitmap(s, PixelFormats.Bgr32, null, 0));
        }

        public static BitmapSource Freeze(BitmapSource s) { if (s.CanFreeze) s.Freeze(); return s; }

        public static BitmapSource Render(int w, int h, Action<DrawingContext> draw)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen()) draw(dc);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            return Freeze(new FormatConvertedBitmap(rtb, PixelFormats.Bgr32, null, 0));
        }

        public static BitmapSource Resize(BitmapSource s, int w, int h)
        {
            var g = new DrawingGroup();
            RenderOptions.SetBitmapScalingMode(g, BitmapScalingMode.HighQuality);
            using (var c = g.Open()) c.DrawImage(s, new Rect(0, 0, w, h));
            return Render(w, h, dc => dc.DrawDrawing(g));
        }

        public static BitmapSource Scale(BitmapSource s, double f)
        {
            return Resize(s, Math.Max(8, (int)Math.Round(s.PixelWidth * f)), Math.Max(8, (int)Math.Round(s.PixelHeight * f)));
        }

        public static BitmapSource Crop(BitmapSource s, double fx, double fy, double fw, double fh)
        {
            int x = (int)Math.Round(s.PixelWidth * fx), y = (int)Math.Round(s.PixelHeight * fy);
            int w = Math.Max(8, Math.Min(s.PixelWidth - x, (int)Math.Round(s.PixelWidth * fw)));
            int h = Math.Max(8, Math.Min(s.PixelHeight - y, (int)Math.Round(s.PixelHeight * fh)));
            return Freeze(new CroppedBitmap(s, new Int32Rect(x, y, w, h)));
        }

        public static BitmapSource Mirror(BitmapSource s) { return Freeze(new TransformedBitmap(s, new ScaleTransform(-1, 1))); }

        /// <summary>Rotation by any angle; the canvas grows and the corners are filled with a flat colour (as editors do).</summary>
        public static BitmapSource Rotate(BitmapSource s, double deg, Color fill)
        {
            if (Math.Abs(deg % 90) < 1e-9) return Freeze(new TransformedBitmap(s, new RotateTransform(deg)));
            double r = deg * Math.PI / 180, c = Math.Abs(Math.Cos(r)), si = Math.Abs(Math.Sin(r));
            int w = (int)Math.Ceiling(s.PixelWidth * c + s.PixelHeight * si), h = (int)Math.Ceiling(s.PixelWidth * si + s.PixelHeight * c);
            return Render(w, h, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(fill), null, new Rect(0, 0, w, h));
                dc.PushTransform(new RotateTransform(deg, w / 2.0, h / 2.0));
                dc.DrawImage(s, new Rect((w - s.PixelWidth) / 2.0, (h - s.PixelHeight) / 2.0, s.PixelWidth, s.PixelHeight));
                dc.Pop();
            });
        }

        public static BitmapSource Overlay(BitmapSource s, Action<DrawingContext, int, int> draw)
        {
            int w = s.PixelWidth, h = s.PixelHeight;
            return Render(w, h, dc => { dc.DrawImage(s, new Rect(0, 0, w, h)); draw(dc, w, h); });
        }

        public static FormattedText Text(string t, double size, Brush b)
        {
            return new FormattedText(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, b, 1.0);
        }

        /// <summary>Semi-transparent diagonal "PRIVORA" text repeated across the picture.</summary>
        public static BitmapSource Watermark(BitmapSource s, double opacity)
        {
            return Overlay(s, (dc, w, h) =>
            {
                var brush = new SolidColorBrush(Color.FromArgb((byte)(255 * opacity), 255, 255, 255));
                double size = Math.Max(14, h / 9.0);
                dc.PushTransform(new RotateTransform(-25, w / 2.0, h / 2.0));
                for (double y = -h * 0.5; y < h * 1.5; y += size * 2.6)
                    for (double x = -w * 0.5; x < w * 1.5; x += size * 6.5)
                        dc.DrawText(Text("PRIVORA", size, brush), new Point(x + (y / (size * 2.6) % 2) * size * 3, y));
                dc.Pop();
            });
        }

        /// <summary>Caption bars at the top and bottom, as in memes and reposts.</summary>
        public static BitmapSource Captions(BitmapSource s)
        {
            return Overlay(s, (dc, w, h) =>
            {
                double size = Math.Max(12, h / 12.0);
                var outline = Brushes.Black; var fill = Brushes.White;
                foreach (var line in new[] { new { T = "QUANDO VOCÊ VÊ ISSO", Y = h * 0.03 }, new { T = "compartilhe com todo mundo", Y = h - size * 1.6 } })
                {
                    var ft = Text(line.T, size, fill);
                    double x = (w - ft.Width) / 2;
                    foreach (var d in new[] { -2, 2 }) { dc.DrawText(Text(line.T, size, outline), new Point(x + d, line.Y)); dc.DrawText(Text(line.T, size, outline), new Point(x, line.Y + d)); }
                    dc.DrawText(ft, new Point(x, line.Y));
                }
            });
        }

        /// <summary>The picture shown inside a phone screenshot: status bar, app header, comment area, scaled to fit.</summary>
        public static BitmapSource Screenshot(BitmapSource s)
        {
            int W = 720, H = 1480;
            double scale = (double)W / s.PixelWidth;
            int ih = (int)Math.Round(s.PixelHeight * scale);
            return Render(W, H, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(250, 250, 250)), null, new Rect(0, 0, W, H));
                dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, W, 48));
                dc.DrawText(Text("21:47", 22, Brushes.White), new Point(24, 10));
                dc.DrawText(Text("●●● 87%", 20, Brushes.White), new Point(W - 140, 12));
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(200, 80, 120)), null, new Point(52, 104), 28, 28);
                dc.DrawText(Text("perfil_exemplo", 26, Brushes.Black), new Point(96, 88));
                dc.DrawImage(s, new Rect(0, 160, W, ih));
                double y = 160 + ih + 24;
                dc.DrawText(Text("♥ 1.204 curtidas", 24, Brushes.Black), new Point(24, y));
                for (int i = 0; i < 4; i++) dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(225, 225, 225)), null, new Rect(24, y + 60 + i * 52, W - 48 - i * 90, 26));
            });
        }

        /// <summary>Flat rectangle covering the given fraction of the area (censor box, sticker).</summary>
        public static BitmapSource Patch(BitmapSource s, double areaFraction, double cx, double cy, Color c)
        {
            return Overlay(s, (dc, w, h) =>
            {
                double side = Math.Sqrt(areaFraction * w * h);
                double pw = Math.Min(w, side * 1.2), ph = Math.Min(h, side / 1.2);
                dc.DrawRectangle(new SolidColorBrush(c), null, new Rect(cx * w - pw / 2, cy * h - ph / 2, pw, ph));
            });
        }

        public static BitmapSource Stickers(BitmapSource s, int seed)
        {
            var rnd = new Random(seed);
            return Overlay(s, (dc, w, h) =>
            {
                for (int i = 0; i < 6; i++)
                {
                    double r = Math.Min(w, h) * (0.06 + rnd.NextDouble() * 0.06);
                    dc.DrawEllipse(Brushes.Gold, new Pen(Brushes.Black, 3), new Point(rnd.NextDouble() * w, rnd.NextDouble() * h), r, r);
                }
            });
        }

        public static BitmapSource Brightness(BitmapSource s, double gain, double offset)
        {
            var conv = new FormatConvertedBitmap(s, PixelFormats.Bgr32, null, 0);
            int stride = conv.PixelWidth * 4;
            var px = new byte[stride * conv.PixelHeight];
            conv.CopyPixels(px, stride, 0);
            for (int i = 0; i < px.Length; i++)
            {
                if ((i & 3) == 3) continue;
                double v = px[i] * gain + offset;
                px[i] = (byte)(v < 0 ? 0 : v > 255 ? 255 : v);
            }
            return Freeze(BitmapSource.Create(conv.PixelWidth, conv.PixelHeight, 96, 96, PixelFormats.Bgr32, null, px, stride));
        }

        public static byte[] Jpeg(BitmapSource s, int q)
        {
            var enc = new JpegBitmapEncoder { QualityLevel = q };
            enc.Frames.Add(BitmapFrame.Create(s));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }

        public static byte[] Png(BitmapSource s)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(s));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }

        /// <summary>JPEG whose EXIF says "rotate 90° clockwise to display" while the pixels are stored sideways.</summary>
        public static byte[] JpegWithOrientation(BitmapSource upright, ushort orientation, int q)
        {
            BitmapSource stored = upright;
            if (orientation == 6) stored = Freeze(new TransformedBitmap(upright, new RotateTransform(-90)));
            else if (orientation == 8) stored = Freeze(new TransformedBitmap(upright, new RotateTransform(90)));
            else if (orientation == 3) stored = Freeze(new TransformedBitmap(upright, new RotateTransform(180)));
            var md = new BitmapMetadata("jpg");
            md.SetQuery("/app1/ifd/{ushort=274}", orientation);
            var enc = new JpegBitmapEncoder { QualityLevel = q };
            enc.Frames.Add(BitmapFrame.Create(stored, null, md, null));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }
    }
}
