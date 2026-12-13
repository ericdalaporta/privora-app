using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Privora.Engine
{
    /// <summary>
    /// `bench gen-pairs`: unseen synthetic scenes in the pair layout of the prior study (ref_NN + kind_NN; truth is
    /// "same NN"). Hard negatives get an index with no reference (100 + NN, 200 + NN...), so they are negatives for every
    /// reference. Purely synthetic: nothing is downloaded.
    ///
    /// Each original NN is built as base scene + its own overlay layer ("foreground"). Hard negatives:
    ///  - fundo:  the same base scene with a different foreground (repeated background, like the corpus siblings);
    ///  - quadro: the next "frame": the same foreground objects moved a little and the camera panned 3%;
    ///  - logo:   an unrelated scene carrying the same corner logo as the reference (only references with a logo);
    ///  - outra:  an unrelated scene.
    /// Positives cover occlusion (patch, stickers), logo-like marks, crops, rotation, mirror, scale and recompression.
    /// </summary>
    internal static class HardPairsGenerator
    {
        public static int Run(string[] a)
        {
            string outDir = Program.Opt(a, "--out", null);
            int n = int.Parse(Program.Opt(a, "--n", "30"), Program.Inv);
            int seed = int.Parse(Program.Opt(a, "--seed", "777000"), Program.Inv);
            if (outDir == null) { Console.WriteLine("Informe --out."); return 1; }
            Directory.CreateDirectory(outDir);
            var log = new StringBuilder("seed " + seed + "; originais " + n + "\n");
            int files = 0;
            for (int i = 0; i < n; i++)
            {
                int s = seed + i * 313;
                bool portrait = i % 4 == 1;
                bool withLogo = i % 3 == 0;
                var baseScene = Scene.Render(s, 0, portrait);
                var fg = Foreground(s + 1, baseScene.PixelWidth, baseScene.PixelHeight, 0, 0);
                var refImg = Compose(baseScene, fg, withLogo);
                string nn = i.ToString("00");
                Save(outDir, "ref_" + nn + ".jpg", Tx.Jpeg(refImg, 92)); files++;

                // positives (index NN)
                var pos = new List<KeyValuePair<string, byte[]>>
                {
                    P("same", Tx.Jpeg(refImg, 92)),
                    P("jpeg", Tx.Jpeg(refImg, 30)),
                    P("small", Tx.Png(Tx.Scale(refImg, 0.3))),
                    P("mirror", Tx.Jpeg(Tx.Mirror(refImg), 85)),
                    P("center", Tx.Jpeg(Tx.Crop(refImg, 0.1, 0.1, 0.8, 0.8), 85)),
                    P("corner", Tx.Jpeg(Tx.Crop(refImg, 0.0, 0.05, 0.6, 0.6), 85)),
                    P("patch", Tx.Jpeg(Tx.Patch(refImg, 0.20, 0.55, 0.5, Color.FromRgb(128, 128, 128)), 85)),
                    P("stickers", Tx.Jpeg(Tx.Stickers(refImg, s + 7), 85)),
                    P("mark", Tx.Jpeg(Tx.Watermark(refImg, 0.35), 85)),
                    P("rot", Tx.Jpeg(Tx.Crop(Tx.Rotate(refImg, 12, Colors.White), 0.12, 0.12, 0.76, 0.76), 85)),
                    P("combo", Tx.Jpeg(Tx.Scale(Tx.Mirror(Tx.Crop(refImg, 0.15, 0.1, 0.7, 0.75)), 0.6), 45))
                };
                foreach (var p in pos) { Save(outDir, p.Key + "_" + nn + Ext(p.Value), p.Value); files++; }

                // hard negatives (indices without a reference)
                var otherFg = Foreground(s + 2, baseScene.PixelWidth, baseScene.PixelHeight, 0, 0);
                Save(outDir, "fundo_" + (100 + i).ToString("000") + ".jpg", Tx.Jpeg(Compose(baseScene, otherFg, withLogo), 90)); files++;
                var movedFg = Foreground(s + 1, baseScene.PixelWidth, baseScene.PixelHeight, 0.012, 0.01);
                var frame = Compose(baseScene, movedFg, withLogo);
                frame = Tx.Resize(Tx.Crop(frame, 0.03, 0.02, 0.97, 0.98), frame.PixelWidth, frame.PixelHeight);
                Save(outDir, "quadro_" + (200 + i).ToString("000") + ".jpg", Tx.Jpeg(frame, 88)); files++;
                var unrelated = Scene.Render(s + 150000, 0, portrait);
                if (withLogo) { Save(outDir, "logo_" + (300 + i).ToString("000") + ".jpg", Tx.Jpeg(Logo(unrelated), 90)); files++; }
                Save(outDir, "outra_" + (400 + i).ToString("000") + ".jpg", Tx.Jpeg(unrelated, 90)); files++;
            }
            log.AppendLine("arquivos " + files);
            File.WriteAllText(Path.Combine(outDir, "generation-log.txt"), log.ToString(), new UTF8Encoding(false));
            Console.Write(log.ToString());
            return 0;
        }

        private static KeyValuePair<string, byte[]> P(string k, byte[] b) { return new KeyValuePair<string, byte[]>(k, b); }
        private static string Ext(byte[] b) { return b.Length > 4 && b[0] == 0x89 ? ".png" : ".jpg"; }
        private static void Save(string dir, string name, byte[] b) { File.WriteAllBytes(Path.Combine(dir, name), b); }

        /// <summary>12 opaque objects over ~35% of the picture; dx/dy move every object (fraction of the size) for "next frame".</summary>
        private static DrawingGroup Foreground(int seed, int w, int h, double dx, double dy)
        {
            var rnd = new Random(seed);
            var mv = new Random(seed * 31 + 7);
            var g = new DrawingGroup();
            using (var dc = g.Open())
            {
                for (int k = 0; k < 12; k++)
                {
                    var col = Color.FromRgb((byte)rnd.Next(256), (byte)rnd.Next(256), (byte)rnd.Next(256));
                    double x = rnd.NextDouble() * w, y = rnd.NextDouble() * h;
                    double ow = (0.05 + rnd.NextDouble() * 0.14) * w, oh = (0.05 + rnd.NextDouble() * 0.14) * h;
                    if (dx != 0 || dy != 0) { x += (mv.NextDouble() * 2 - 1) * dx * w * 3; y += (mv.NextDouble() * 2 - 1) * dy * h * 3; }
                    var brush = new SolidColorBrush(col);
                    var pen = new Pen(new SolidColorBrush(Color.FromRgb((byte)rnd.Next(256), (byte)rnd.Next(256), (byte)rnd.Next(256))), 3);
                    if (k % 3 == 0) dc.DrawRectangle(brush, pen, new Rect(x - ow / 2, y - oh / 2, ow, oh));
                    else if (k % 3 == 1) dc.DrawEllipse(brush, pen, new Point(x, y), ow / 2, oh / 2);
                    else dc.DrawText(Tx.Text("#" + rnd.Next(100, 999), Math.Max(20, oh / 2), brush), new Point(x - ow / 2, y - oh / 4));
                }
            }
            g.Freeze();
            return g;
        }

        private static BitmapSource Compose(BitmapSource scene, DrawingGroup fg, bool logo)
        {
            var img = Tx.Overlay(scene, (dc, w, h) => dc.DrawDrawing(fg));
            return logo ? Logo(img) : img;
        }

        /// <summary>The same site logo in the bottom-right corner (badge with text), about 18% of the width.</summary>
        private static BitmapSource Logo(BitmapSource s)
        {
            return Tx.Overlay(s, (dc, w, h) =>
            {
                double lw = w * 0.18, lh = lw * 0.45, x = w - lw - w * 0.03, y = h - lh - h * 0.03;
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(20, 90, 200)), new Pen(Brushes.White, 3), new Rect(x, y, lw, lh), lh * 0.2, lh * 0.2);
                dc.DrawEllipse(Brushes.Orange, null, new Point(x + lh * 0.5, y + lh * 0.5), lh * 0.32, lh * 0.32);
                dc.DrawText(Tx.Text("fotosite", lh * 0.38, Brushes.White), new Point(x + lh * 0.95, y + lh * 0.26));
            });
        }
    }
}
