using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Privora.Tests
{
    /// <summary>Generates purely synthetic, non-personal test images (random shapes from a seed).</summary>
    public static class SyntheticImages
    {
        public static BitmapSource Render(int seed, int width, int height)
        {
            var rnd = new Random(seed);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(RandomColor(rnd), RandomColor(rnd), rnd.Next(360)), null, new Rect(0, 0, width, height));
                for (int i = 0; i < 18; i++)
                {
                    var brush = new SolidColorBrush(RandomColor(rnd));
                    double x = rnd.NextDouble() * width, y = rnd.NextDouble() * height;
                    double w = (0.05 + rnd.NextDouble() * 0.3) * width, h = (0.05 + rnd.NextDouble() * 0.3) * height;
                    if (rnd.Next(2) == 0) dc.DrawRectangle(brush, null, new Rect(x - w / 2, y - h / 2, w, h));
                    else dc.DrawEllipse(brush, null, new Point(x, y), w / 2, h / 2);
                }
            }
            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        /// <summary>Shapes over a smooth random texture: closer to photos for local-feature (SIFT) tests than flat colours.</summary>
        public static BitmapSource Textured(int seed, int width, int height)
        {
            var rnd = new Random(seed ^ 0x5bd1e995);
            int gs = 12, gw = width / gs + 2, gh = height / gs + 2;
            var grid = new double[gw * gh];
            for (int i = 0; i < grid.Length; i++) grid[i] = rnd.NextDouble();
            var px = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    double gx = (double)x / gs, gy = (double)y / gs;
                    int ix = (int)gx, iy = (int)gy;
                    double fx = gx - ix, fy = gy - iy;
                    double n = (grid[iy * gw + ix] * (1 - fx) + grid[iy * gw + ix + 1] * fx) * (1 - fy) + (grid[(iy + 1) * gw + ix] * (1 - fx) + grid[(iy + 1) * gw + ix + 1] * fx) * fy;
                    int p = (y * width + x) * 4;
                    byte v = (byte)(40 + 170 * n);
                    px[p] = v; px[p + 1] = (byte)(255 - v); px[p + 2] = (byte)(v / 2 + 60); px[p + 3] = 255;
                }
            var bg = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, px, width * 4);
            bg.Freeze();
            var shapes = Render(seed, width, height);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawImage(bg, new Rect(0, 0, width, height));
                dc.PushOpacity(0.55);
                dc.DrawImage(shapes, new Rect(0, 0, width, height));
                dc.Pop();
            }
            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        public static BitmapSource Brighten(BitmapSource src, int delta)
        {
            var conv = new FormatConvertedBitmap(src, PixelFormats.Bgr32, null, 0);
            int stride = conv.PixelWidth * 4;
            var px = new byte[stride * conv.PixelHeight];
            conv.CopyPixels(px, stride, 0);
            for (int i = 0; i < px.Length; i++)
            {
                if (i % 4 == 3) continue;
                int v = px[i] + delta;
                px[i] = (byte)(v < 0 ? 0 : v > 255 ? 255 : v);
            }
            var bmp = BitmapSource.Create(conv.PixelWidth, conv.PixelHeight, 96, 96, PixelFormats.Bgr32, null, px, stride);
            bmp.Freeze();
            return bmp;
        }

        public static BitmapSource Resize(BitmapSource src, double scale)
        {
            var t = new TransformedBitmap(src, new ScaleTransform(scale, scale));
            t.Freeze();
            return t;
        }

        public static BitmapSource CropBorders(BitmapSource src, double fractionPerBorder)
        {
            int dx = (int)Math.Round(src.PixelWidth * fractionPerBorder), dy = (int)Math.Round(src.PixelHeight * fractionPerBorder);
            var c = new CroppedBitmap(src, new Int32Rect(dx, dy, src.PixelWidth - 2 * dx, src.PixelHeight - 2 * dy));
            c.Freeze();
            return c;
        }

        public static BitmapSource Rotate(BitmapSource src, double degrees)
        {
            var t = new TransformedBitmap(src, new RotateTransform(degrees));
            t.Freeze();
            return t;
        }

        public static BitmapSource Mirror(BitmapSource src)
        {
            var t = new TransformedBitmap(src, new ScaleTransform(-1, 1));
            t.Freeze();
            return t;
        }

        public static BitmapSource Solid(Color color, int width, int height)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen()) dc.DrawRectangle(new SolidColorBrush(color), null, new Rect(0, 0, width, height));
            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        public static byte[] Png(BitmapSource src)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(src));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }

        public static byte[] Jpeg(BitmapSource src, int quality)
        {
            var enc = new JpegBitmapEncoder { QualityLevel = quality };
            enc.Frames.Add(BitmapFrame.Create(src));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }

        private static Color RandomColor(Random r)
        {
            return Color.FromRgb((byte)r.Next(256), (byte)r.Next(256), (byte)r.Next(256));
        }
    }
}
