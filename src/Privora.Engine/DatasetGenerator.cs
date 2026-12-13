using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Privora.Core.Imaging;

namespace Privora.Engine
{
    /// <summary>
    /// Builds the benchmark (datasets A–O) from local pictures read in place (e.g. C:\Windows\Web) and procedurally generated
    /// scenes. Nothing is downloaded and no personal or intimate material is used. Output stays outside the repository.
    /// </summary>
    internal static class DatasetGenerator
    {
        internal sealed class Row
        {
            public string Id, Split, Role, Dataset, Transform, OriginalId, Expected, Path, Source, Scene = "";
        }

        private sealed class Orig
        {
            public string Id, Folder, Kind;
            public BitmapSource Pic;
            public int SceneSeed;
            public bool Portrait, ForceTest, LowTexture;
        }

        private static BitmapSource Freeze(BitmapSource s) { s.Freeze(); return s; }

        /// <summary>Gradient plus 18 flat-colour shapes: the recipe of tests/Privora.Tests/SyntheticImages.Render (low texture).</summary>
        internal static BitmapSource FlatShapes(int seed, int width, int height)
        {
            var rnd = new Random(seed);
            Func<Color> col = () => Color.FromRgb((byte)rnd.Next(256), (byte)rnd.Next(256), (byte)rnd.Next(256));
            return Tx.Render(width, height, dc =>
            {
                dc.DrawRectangle(new LinearGradientBrush(col(), col(), rnd.Next(360)), null, new Rect(0, 0, width, height));
                for (int i = 0; i < 18; i++)
                {
                    var brush = new SolidColorBrush(col());
                    double x = rnd.NextDouble() * width, y = rnd.NextDouble() * height;
                    double w = (0.05 + rnd.NextDouble() * 0.3) * width, h = (0.05 + rnd.NextDouble() * 0.3) * height;
                    if (rnd.Next(2) == 0) dc.DrawRectangle(brush, null, new Rect(x - w / 2, y - h / 2, w, h));
                    else dc.DrawEllipse(brush, null, new Point(x, y), w / 2, h / 2);
                }
            });
        }

        public static int Run(string[] a)
        {
            string photos = Program.Opt(a, "--photos", null);
            string outDir = Program.Opt(a, "--out", null);
            int nSynth = int.Parse(Program.Opt(a, "--synthetic", "40"), Program.Inv);
            int nFresh = int.Parse(Program.Opt(a, "--fresh", "0"), Program.Inv);
            int nLow = int.Parse(Program.Opt(a, "--low-texture", "0"), Program.Inv);
            string previous = Program.Opt(a, "--previous-manifest", null);
            int seed = int.Parse(Program.Opt(a, "--seed", "2026"), Program.Inv);
            if (outDir == null) { Console.WriteLine("Informe --out."); return 1; }
            Directory.CreateDirectory(outDir);
            string img = Path.Combine(outDir, "img");
            Directory.CreateDirectory(img);
            var rows = new List<Row>();
            var log = new List<string>();

            // 1) originals (id, picture, folder used for scene grouping, kind)
            var originals = new List<Orig>();
            if (photos != null)
            {
                foreach (var f in Directory.GetFiles(photos, "*.*", SearchOption.AllDirectories).Where(ImageLoader.IsSupported).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    try
                    {
                        var b = Tx.Load(f, 1024);
                        if (Math.Max(b.PixelWidth, b.PixelHeight) < 400) { log.Add("ignorada (pequena): " + Path.GetFileName(f)); continue; }
                        originals.Add(new Orig { Id = "foto_" + Path.GetFileNameWithoutExtension(f), Pic = b, Folder = Path.GetFileName(Path.GetDirectoryName(f)), Kind = "papel-de-parede-local" });
                    }
                    catch (Exception ex) { log.Add("ignorada (" + ex.GetType().Name + "): " + Path.GetFileName(f)); }
                }
            }
            for (int i = 0; i < nSynth; i++)
                originals.Add(new Orig { Id = "sint_" + i.ToString("000"), Pic = Scene.Render(seed + i * 101, 0, i % 3 == 0), Kind = "sintetica", SceneSeed = seed + i * 101, Portrait = i % 3 == 0 });
            for (int i = 0; i < nFresh; i++) // fresh scenes, never generated before: test only
                originals.Add(new Orig { Id = "nova_" + i.ToString("000"), Pic = Scene.Render(50000 + seed + i * 211, 0, i % 3 == 1), Kind = "sintetica-nova", SceneSeed = 50000 + seed + i * 211, Portrait = i % 3 == 1, ForceTest = true });
            for (int i = 0; i < nLow; i++) // low texture: flat shapes on a gradient (same recipe as the unit-test images); seeds 41 and 51 are the cases that failed there
            {
                int s = i == 0 ? 41 : i == 1 ? 51 : 700 + i;
                originals.Add(new Orig { Id = "baixa_" + s.ToString("000"), Pic = FlatShapes(s, i % 2 == 0 ? 800 : 900, i % 2 == 0 ? 600 : 700), Kind = "baixa-textura", ForceTest = true, LowTexture = true });
            }

            // 2) remove originals that are copies of each other; every link found joins the two into the same scene
            var engine = new EngineOptions();
            var tmpDir = Path.Combine(outDir, "_dedupe");
            Directory.CreateDirectory(tmpDir);
            var parent = originals.ToDictionary(o => o.Id, o => o.Id);
            Func<string, string> find = null;
            find = x => parent[x] == x ? x : (parent[x] = find(parent[x]));
            Action<string, string> union = (x, y) => { string rx = find(x), ry = find(y); if (rx != ry) parent[ry] = rx; };
            foreach (var grp in originals.Where(o => o.Folder != null && (o.Folder.StartsWith("Theme") || o.Folder == "touchkeyboard")).GroupBy(o => o.Folder))
                foreach (var o in grp) union(grp.First().Id, o.Id);
            var loaded = new List<KeyValuePair<string, EngineImage>>();
            var kept = new List<Orig>();
            foreach (var o in originals)
            {
                string p = Path.Combine(tmpDir, o.Id + ".jpg");
                File.WriteAllBytes(p, Tx.Jpeg(o.Pic, 92));
                var e = EngineImage.Load(p, engine, true);
                string dupOf = null;
                foreach (var k in loaded)
                {
                    var v = VisualEngine.Classify(k.Value, e, engine);
                    if (v.IsCopy) { dupOf = k.Key + " (" + Program.StateName(v.State) + ")"; union(k.Key, o.Id); break; }
                }
                if (dupOf != null) { log.Add("original removida, cópia de " + dupOf + ": " + o.Id); continue; }
                loaded.Add(new KeyValuePair<string, EngineImage>(o.Id, e));
                kept.Add(o);
            }
            Directory.Delete(tmpDir, true);

            // 3) split by SCENE. With --previous-manifest, a scene is dev if any of its originals was dev there, so the test
            //    split only holds originals never used during development. ~25% of scenes are left out of the index (dataset O).
            var prevDev = new HashSet<string>();
            if (previous != null)
                foreach (var line in File.ReadAllLines(previous).Skip(1)) { var p = line.Split(';'); if (p.Length > 5 && p[1] == "dev") prevDev.Add(p[5]); }
            var sceneOf = kept.ToDictionary(o => o.Id, o => "cena_" + find(o.Id));
            var devScenes = new HashSet<string>(kept.Where(o => prevDev.Contains(o.Id) || (previous == null && !o.ForceTest && StableHash(sceneOf[o.Id] + "|" + seed) % 10 < 4)).Select(o => sceneOf[o.Id]));
            foreach (var g in kept.GroupBy(o => sceneOf[o.Id]).Where(g => g.Count() > 1)) log.Add("cena com várias originais: " + string.Join(", ", g.Select(o => o.Id)));
            foreach (var o in kept)
            {
                string id = o.Id;
                string scene = sceneOf[id];
                int h = StableHash(scene + "|" + seed);
                string split = devScenes.Contains(scene) && !o.ForceTest ? "dev" : "test";
                bool unseen = ((h / 10) % 4) == 0 && !o.LowTexture;
                var src = o.Pic;
                string refPath = Path.Combine(img, id + "__ref.jpg");
                File.WriteAllBytes(refPath, Tx.Jpeg(src, 92));
                string source = o.Kind;
                if (!unseen) rows.Add(new Row { Id = id + "__ref", Split = split, Role = "reference", Dataset = "-", Transform = "original", OriginalId = id, Expected = "-", Path = refPath, Source = source, Scene = scene });

                Action<string, string, byte[], string> add = (ds, tr, bytes, ext) =>
                {
                    string qid = id + "__" + tr;
                    string p = Path.Combine(img, qid + ext);
                    File.WriteAllBytes(p, bytes);
                    bool positive = !unseen && ds != "M" && !(ds == "N" && tr != "N_exact");
                    rows.Add(new Row { Id = qid, Split = split, Role = "query", Dataset = unseen ? "O" : ds, Transform = unseen ? "O_" + tr : tr, OriginalId = id,
                                       Expected = positive ? "positive" : "negative", Path = p, Source = source, Scene = scene });
                };

                if (o.LowTexture)
                {
                    // P: few distinctive points. The first two reproduce the failing unit-test cases exactly.
                    add("P", "P_exact", File.ReadAllBytes(refPath), ".jpg");
                    add("P", "P_jpeg35", Tx.Jpeg(src, 35), ".jpg");
                    add("P", "P_mirror", Tx.Jpeg(Tx.Mirror(src), 90), ".jpg");
                    add("P", "P_crop15_mirror_scale60", Tx.Jpeg(Tx.Scale(Tx.Mirror(Tx.Crop(src, 0.15, 0.15, 0.7, 0.7)), 0.6), 90), ".jpg");
                    add("P", "P_severe_crop_330x300", Tx.Jpeg(Freeze(new CroppedBitmap(src, new Int32Rect(40, 40, 330, 300))), 90), ".jpg");
                    continue;
                }

                if (unseen)
                {
                    add("A", "A_exact", File.ReadAllBytes(refPath), ".jpg");
                    add("B", "B_jpeg35", Tx.Jpeg(src, 35), ".jpg");
                    add("D", "D_crop80_center", Tx.Jpeg(Tx.Crop(src, 0.1, 0.1, 0.8, 0.8), 85), ".jpg");
                    add("F", "F_mirror", Tx.Jpeg(Tx.Mirror(src), 85), ".jpg");
                    add("J", "J_screenshot", Tx.Jpeg(Tx.Screenshot(src), 80), ".jpg");
                    add("L", "L_combo_crop_mirror_resize_jpeg35", Tx.Jpeg(Tx.Scale(Tx.Mirror(Tx.Crop(src, 0.1, 0.1, 0.8, 0.8)), 0.6), 35), ".jpg");
                    continue;
                }

                // A exact / exact visual
                add("A", "A_exact", File.ReadAllBytes(refPath), ".jpg");
                add("A", "A_png_reencode", Tx.Png(Tx.Load(refPath, 4096)), ".png");
                add("A", "A_exif_orientation6", Tx.JpegWithOrientation(src, 6, 92), ".jpg");
                // B compression
                add("B", "B_jpeg60", Tx.Jpeg(src, 60), ".jpg");
                add("B", "B_jpeg35", Tx.Jpeg(src, 35), ".jpg");
                add("B", "B_jpeg18", Tx.Jpeg(src, 18), ".jpg");
                // C resizing
                add("C", "C_scale50", Tx.Jpeg(Tx.Scale(src, 0.5), 85), ".jpg");
                add("C", "C_scale25", Tx.Jpeg(Tx.Scale(src, 0.25), 85), ".jpg");
                add("C", "C_small120x96", Tx.Png(Tx.Resize(src, 120, 96)), ".png");
                // D mild crop
                add("D", "D_crop90_center", Tx.Jpeg(Tx.Crop(src, 0.05, 0.05, 0.9, 0.9), 85), ".jpg");
                add("D", "D_crop80_center", Tx.Jpeg(Tx.Crop(src, 0.1, 0.1, 0.8, 0.8), 85), ".jpg");
                add("D", "D_crop80_offset", Tx.Jpeg(Tx.Crop(src, 0.18, 0.02, 0.8, 0.85), 85), ".jpg");
                // E severe crop
                add("E", "E_crop50_corner", Tx.Jpeg(Tx.Crop(src, 0.04, 0.04, 0.5, 0.5), 85), ".jpg");
                add("E", "E_crop30_corner", Tx.Jpeg(Tx.Crop(src, 0.6, 0.55, 0.32, 0.32), 85), ".jpg");
                // F mirror
                add("F", "F_mirror", Tx.Jpeg(Tx.Mirror(src), 85), ".jpg");
                add("F", "F_mirror_jpeg50", Tx.Jpeg(Tx.Mirror(src), 50), ".jpg");
                // G rotation
                add("G", "G_rot90", Tx.Jpeg(Tx.Rotate(src, 90, Colors.Black), 85), ".jpg");
                add("G", "G_rot5", Tx.Jpeg(Tx.Rotate(src, 5, Colors.White), 85), ".jpg");
                add("G", "G_rot15", Tx.Jpeg(Tx.Rotate(src, -15, Colors.Black), 85), ".jpg");
                // H watermark
                add("H", "H_watermark30", Tx.Jpeg(Tx.Watermark(src, 0.30), 85), ".jpg");
                add("H", "H_watermark55", Tx.Jpeg(Tx.Watermark(src, 0.55), 85), ".jpg");
                // I text overlay
                add("I", "I_captions", Tx.Jpeg(Tx.Captions(src), 85), ".jpg");
                // J screenshots
                add("J", "J_screenshot", Tx.Jpeg(Tx.Screenshot(src), 80), ".jpg");
                add("J", "J_screenshot_png", Tx.Png(Tx.Screenshot(src)), ".png");
                // K occlusion
                add("K", "K_patch18", Tx.Jpeg(Tx.Patch(src, 0.18, 0.5, 0.5, Color.FromRgb(128, 128, 128)), 85), ".jpg");
                add("K", "K_patch35", Tx.Jpeg(Tx.Patch(src, 0.35, 0.45, 0.55, Colors.Black), 85), ".jpg");
                add("K", "K_stickers", Tx.Jpeg(Tx.Stickers(src, h), 85), ".jpg");
                // L combined
                add("L", "L_combo_crop_mirror_resize_jpeg35", Tx.Jpeg(Tx.Scale(Tx.Mirror(Tx.Crop(src, 0.1, 0.1, 0.8, 0.8)), 0.6), 35), ".jpg");
                add("L", "L_combo_rot5_crop_captions_jpeg50", Tx.Jpeg(Tx.Captions(Tx.Crop(Tx.Rotate(src, 5, Colors.White), 0.08, 0.08, 0.84, 0.84)), 50), ".jpg");
                add("L", "L_combo_bright_screenshot_mirror", Tx.Jpeg(Tx.Screenshot(Tx.Brightness(Tx.Mirror(Tx.Crop(src, 0.05, 0, 0.9, 1)), 1.15, 18)), 70), ".jpg");
                // M hard negatives: same synthetic scene, different "shot" (objects moved, resized, recoloured)
                if (o.SceneSeed != 0)
                {
                    var sib = Scene.Render(o.SceneSeed, 1, o.Portrait);
                    add("M", "M_sibling_shot", Tx.Jpeg(sib, 85), ".jpg");
                    var sib2 = Scene.Render(o.SceneSeed, 2, o.Portrait);
                    add("M", "M_sibling_shot_jpeg50", Tx.Jpeg(sib2, 50), ".jpg");
                    // another frame of the same scene: objects moved AND the camera panned 8% (like consecutive video frames)
                    var sib3 = Scene.Render(o.SceneSeed, 3, o.Portrait);
                    add("M", "M_frame_pan", Tx.Jpeg(Tx.Resize(Tx.Crop(sib3, 0.08, 0.03, 0.92, 0.97), sib3.PixelWidth, sib3.PixelHeight), 85), ".jpg");
                }
            }

            // N low information: flat and gradient references, other flat pictures as queries
            var flats = new[] { Color.FromRgb(128, 128, 128), Color.FromRgb(236, 224, 205), Color.FromRgb(20, 22, 30), Color.FromRgb(200, 60, 60) };
            for (int i = 0; i < flats.Length; i++)
            {
                string split = i % 2 == 0 ? "dev" : "test";
                string id = "flat_" + i;
                var c = flats[i];
                var refImg = i < 2 ? Tx.Render(800, 600, dc => dc.DrawRectangle(new SolidColorBrush(c), null, new Rect(0, 0, 800, 600)))
                                   : Tx.Render(800, 600, dc => dc.DrawRectangle(new LinearGradientBrush(c, Colors.White, 90), null, new Rect(0, 0, 800, 600)));
                string refPath = Path.Combine(img, id + "__ref.jpg");
                File.WriteAllBytes(refPath, Tx.Jpeg(refImg, 92));
                rows.Add(new Row { Id = id + "__ref", Split = split, Role = "reference", Dataset = "-", Transform = "original", OriginalId = id, Expected = "-", Path = refPath, Source = "sintetica-plana" });
                string qe = Path.Combine(img, id + "__N_exact.jpg");
                File.Copy(refPath, qe, true);
                rows.Add(new Row { Id = id + "__N_exact", Split = split, Role = "query", Dataset = "N", Transform = "N_exact", OriginalId = id, Expected = "positive", Path = qe, Source = "sintetica-plana" });
                var other = Color.FromRgb((byte)(255 - c.R), (byte)((c.G + 90) % 256), (byte)((c.B + 40) % 256));
                var oi = Tx.Render(640, 480, dc => dc.DrawRectangle(new LinearGradientBrush(other, Color.FromRgb((byte)(other.R / 2), other.G, other.B), 45), null, new Rect(0, 0, 640, 480)));
                string qo = Path.Combine(img, id + "__N_other_flat.jpg");
                File.WriteAllBytes(qo, Tx.Jpeg(oi, 70));
                rows.Add(new Row { Id = id + "__N_other_flat", Split = split, Role = "query", Dataset = "N", Transform = "N_other_flat", OriginalId = "flat_other_" + i, Expected = "negative", Path = qo, Source = "sintetica-plana" });
            }

            var sb = new StringBuilder();
            sb.AppendLine("id;split;role;dataset;transform;original_id;expected;source;path;scene");
            foreach (var r in rows) sb.AppendLine(string.Join(";", r.Id, r.Split, r.Role, r.Dataset, r.Transform, r.OriginalId, r.Expected, r.Source, Path.GetFileName(r.Path), r.Scene));
            File.WriteAllText(Path.Combine(outDir, "manifest.csv"), sb.ToString(), new UTF8Encoding(false));
            log.Insert(0, "seed " + seed + "; originais lidas " + originals.Count + ", mantidas " + kept.Count + "; linhas " + rows.Count);
            File.WriteAllLines(Path.Combine(outDir, "generation-log.txt"), log, new UTF8Encoding(false));
            foreach (var l in log) Console.WriteLine(l);
            Console.WriteLine("Referências: " + rows.Count(r => r.Role == "reference") + "; consultas: " + rows.Count(r => r.Role == "query") +
                              " (positivas " + rows.Count(r => r.Expected == "positive") + ", negativas " + rows.Count(r => r.Expected == "negative") + ")");
            return 0;
        }

        internal static int StableHash(string s)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in s) { h ^= c; h *= 16777619; }
                return (int)(h & 0x7fffffff);
            }
        }

        internal static List<Row> ReadManifest(string dir)
        {
            var res = new List<Row>();
            foreach (var line in File.ReadAllLines(Path.Combine(dir, "manifest.csv")).Skip(1))
            {
                var p = line.Split(';');
                if (p.Length < 9) continue;
                res.Add(new Row { Id = p[0], Split = p[1], Role = p[2], Dataset = p[3], Transform = p[4], OriginalId = p[5], Expected = p[6], Source = p[7], Path = Path.Combine(dir, "img", p[8]), Scene = p.Length > 9 ? p[9] : "" });
            }
            return res;
        }
    }

    /// <summary>Procedural photo-like scenes: textured background, overlapping shapes, lines and text blocks.</summary>
    internal static class Scene
    {
        public static BitmapSource Render(int seed, int variant, bool portrait)
        {
            int W = portrait ? 768 : 1024, H = portrait ? 1024 : 768;
            var rnd = new Random(seed);
            var pert = new Random(seed * 7919 + variant * 31 + 1);
            Func<double, double> jitter = range => variant == 0 ? 0 : (pert.NextDouble() * 2 - 1) * range;
            Color c1 = RandomColor(rnd), c2 = RandomColor(rnd);
            int noiseSeed = variant == 0 ? seed : seed + 100000 * variant;
            var bg = Texture(W, H, c1, c2, rnd.NextDouble() * 360, noiseSeed);
            int n = 14 + rnd.Next(10);
            var shapes = new List<Action<DrawingContext>>();
            for (int i = 0; i < n; i++)
            {
                var col = RandomColor(rnd);
                if (variant != 0) col = Color.FromRgb(Clamp(col.R + jitter(45)), Clamp(col.G + jitter(45)), Clamp(col.B + jitter(45)));
                double x = rnd.NextDouble() * W + jitter(0.10 * W), y = rnd.NextDouble() * H + jitter(0.10 * H);
                double w = (0.04 + rnd.NextDouble() * 0.22) * W * (1 + jitter(0.25)), h = (0.04 + rnd.NextDouble() * 0.22) * H * (1 + jitter(0.25));
                double ang = rnd.NextDouble() * 360 + jitter(25);
                int kind = rnd.Next(4);
                var stroke = rnd.Next(3) == 0 ? new Pen(new SolidColorBrush(RandomColor(rnd)), 2 + rnd.Next(5)) : null;
                var brush = rnd.Next(3) == 0 ? (Brush)new LinearGradientBrush(col, RandomColor(rnd), rnd.Next(360)) : new SolidColorBrush(col);
                string word = Words[rnd.Next(Words.Length)];
                shapes.Add(dc =>
                {
                    dc.PushTransform(new RotateTransform(ang, x, y));
                    if (kind == 0) dc.DrawRectangle(brush, stroke, new Rect(x - w / 2, y - h / 2, w, h));
                    else if (kind == 1) dc.DrawEllipse(brush, stroke, new Point(x, y), w / 2, h / 2);
                    else if (kind == 2)
                    {
                        var g = new StreamGeometry();
                        using (var ctx = g.Open())
                        {
                            ctx.BeginFigure(new Point(x - w / 2, y + h / 2), true, true);
                            ctx.LineTo(new Point(x, y - h / 2), true, false);
                            ctx.LineTo(new Point(x + w / 2, y + h / 3), true, false);
                        }
                        dc.DrawGeometry(brush, stroke, g);
                    }
                    else dc.DrawText(Tx.Text(word, Math.Max(18, h / 2.5), brush), new Point(x - w / 2, y - h / 4));
                    dc.Pop();
                });
            }
            return Tx.Render(W, H, dc =>
            {
                dc.DrawImage(bg, new Rect(0, 0, W, H));
                foreach (var s in shapes) s(dc);
            });
        }

        private static readonly string[] Words = { "praia", "verão", "2024", "Lorem", "ipsum", "café", "★★★", "#42", "rua", "luz", "mar", "Ω" };

        private static BitmapSource Texture(int w, int h, Color a, Color b, double angle, int seed)
        {
            var rnd = new Random(seed);
            int gs = 16;
            var grid = new double[(w / gs + 2) * (h / gs + 2)];
            for (int i = 0; i < grid.Length; i++) grid[i] = rnd.NextDouble();
            int gw = w / gs + 2;
            double ca = Math.Cos(angle * Math.PI / 180), sa = Math.Sin(angle * Math.PI / 180);
            var px = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    double t = ((x - w / 2.0) * ca + (y - h / 2.0) * sa) / Math.Max(w, h) + 0.5;
                    t = Math.Max(0, Math.Min(1, t));
                    double gx = (double)x / gs, gy = (double)y / gs;
                    int ix = (int)gx, iy = (int)gy;
                    double fx = gx - ix, fy = gy - iy;
                    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
                    double n00 = grid[iy * gw + ix], n10 = grid[iy * gw + ix + 1], n01 = grid[(iy + 1) * gw + ix], n11 = grid[(iy + 1) * gw + ix + 1];
                    double nz = (n00 * (1 - fx) + n10 * fx) * (1 - fy) + (n01 * (1 - fx) + n11 * fx) * fy;
                    double k = (nz - 0.5) * 70;
                    int p = (y * w + x) * 4;
                    px[p] = Clamp(a.B + (b.B - a.B) * t + k);
                    px[p + 1] = Clamp(a.G + (b.G - a.G) * t + k);
                    px[p + 2] = Clamp(a.R + (b.R - a.R) * t + k);
                    px[p + 3] = 255;
                }
            var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, w * 4);
            bmp.Freeze();
            return bmp;
        }

        private static byte Clamp(double v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : v); }
        private static Color RandomColor(Random r) { return Color.FromRgb((byte)r.Next(256), (byte)r.Next(256), (byte)r.Next(256)); }
    }
}
