using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Privora.Core.Imaging
{
    public sealed class ImageFingerprint
    {
        public string Path;
        public long SizeBytes;
        public int Width;
        public int Height;
        public string Sha256;
        public Hash256 Pdq;
        public int PdqQuality;
        public ulong DHash;
        /// <summary>
        /// PDQ hashes of the full image and of centered crops (see ImageLoader.CropScales), each in the 8 dihedral
        /// orientations: Variants[scale][orientation]. Variants[0][0] equals Pdq. May be null (old callers/tests).
        /// </summary>
        public Hash256[][] Variants;
        public string Error; // null when ok; generic message, never file content
        /// <summary>SHA-256 of the canonical decoded pixels (same picture, different metadata = same value).</summary>
        public string PixelSha256;
        public ImageFormatKind Format;
        public int Orientation = 1;

        /// <summary>
        /// True when the picture has too little visual detail (flat or almost flat colour) for a perceptual hash to
        /// mean anything. Such images are only matched as exact copies (SHA-256).
        /// </summary>
        public bool LowInformation { get { return PdqQuality < Imaging.Pdq.MinQuality; } }
    }

    public static class ImageLoader
    {
        public const int MaxSide = 1024; // ADR-0003: decode downscale for performance
        public static readonly string[] Extensions = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic", ".jfif" };
        /// <summary>Centered crop fractions hashed besides the full image (0.9 = 5% removed on each border).</summary>
        public static readonly double[] CropScales = { 1.0, 0.9, 0.8 };

        public static bool IsSupported(string path)
        {
            string ext = System.IO.Path.GetExtension(path);
            if (ext == null) return false;
            ext = ext.ToLowerInvariant();
            return Array.IndexOf(Extensions, ext) >= 0;
        }

        /// <summary>Decodes an image file into Bgr32 pixels, downscaled so the longest side is at most MaxSide.</summary>
        public static BitmapSource Decode(byte[] bytes, int maxSide)
        {
            int w, h;
            using (var ms = new MemoryStream(bytes, false))
            {
                var probe = BitmapDecoder.Create(ms, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
                w = probe.PixelWidth;
                h = probe.PixelHeight;
            }

            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bi.StreamSource = new MemoryStream(bytes, false);
            if (maxSide > 0 && Math.Max(w, h) > maxSide)
            {
                if (w >= h) bi.DecodePixelWidth = maxSide; else bi.DecodePixelHeight = maxSide;
            }
            bi.EndInit();
            BitmapSource src = bi;
            if (src.Format != PixelFormats.Bgr32 && src.Format != PixelFormats.Bgra32)
                src = new FormatConvertedBitmap(src, PixelFormats.Bgr32, null, 0);
            src.Freeze();
            return src;
        }

        public static void ToLuma(BitmapSource src, out float[] luma, out int rows, out int cols)
        {
            cols = src.PixelWidth;
            rows = src.PixelHeight;
            int stride = cols * 4;
            var px = new byte[stride * rows];
            src.CopyPixels(px, stride, 0);
            luma = Pdq.LumaFromBgr32(px, cols, rows, stride);
        }

        internal static float[] CropCenter(float[] luma, int rows, int cols, double scale, out int newRows, out int newCols)
        {
            newRows = Math.Max(1, (int)Math.Round(rows * scale));
            newCols = Math.Max(1, (int)Math.Round(cols * scale));
            int top = (rows - newRows) / 2, left = (cols - newCols) / 2;
            var o = new float[newRows * newCols];
            for (int y = 0; y < newRows; y++) Array.Copy(luma, (top + y) * cols + left, o, y * newCols, newCols);
            return o;
        }

        /// <summary>Computes all hashes of a luminance buffer (used by Fingerprint and by tests).</summary>
        public static void HashLuma(ImageFingerprint fp, float[] luma, int rows, int cols)
        {
            float[] dct;
            var r = Pdq.FromLuma(luma, rows, cols, out dct);
            fp.Pdq = r.Hash;
            fp.PdqQuality = r.Quality;
            fp.DHash = DHash.FromLuma(luma, rows, cols);
            if (dct == null) { fp.Variants = null; return; }
            fp.Variants = new Hash256[CropScales.Length][];
            fp.Variants[0] = Pdq.Dihedral(dct);
            for (int s = 1; s < CropScales.Length; s++)
            {
                int cr, cc;
                var crop = CropCenter(luma, rows, cols, CropScales[s], out cr, out cc);
                float[] cdct;
                Pdq.FromLuma(crop, cr, cc, out cdct);
                fp.Variants[s] = Pdq.Dihedral(cdct);
            }
        }

        public static ImageFingerprint Fingerprint(string path)
        {
            CanonicalImage canonical;
            return Fingerprint(path, false, out canonical);
        }

        /// <summary>Fingerprint through the canonical decoder (ADR-0009). keepCanonical returns the pixels for SIFT.</summary>
        public static ImageFingerprint Fingerprint(string path, bool keepCanonical, out CanonicalImage canonical)
        {
            canonical = null;
            var fp = new ImageFingerprint { Path = path };
            try
            {
                if (new FileInfo(path).Length > DecodeLimits.Default.MaxFileBytes) throw new ImageRejectedException("Arquivo grande demais.");
                byte[] bytes = File.ReadAllBytes(path);
                fp.SizeBytes = bytes.LongLength;
                using (var sha = SHA256.Create()) fp.Sha256 = Hex.Of(sha.ComputeHash(bytes));
                var c = Canonicalizer.Load(bytes, DecodeLimits.Default);
                fp.Format = c.Format;
                fp.Orientation = c.Orientation;
                fp.PixelSha256 = c.PixelSha256;
                fp.Width = c.Width; fp.Height = c.Height;
                HashLuma(fp, c.Luma(), c.Height, c.Width);
                if (keepCanonical) canonical = c;
            }
            catch (ImageRejectedException ex) { fp.Error = ex.Message; }
            catch (FileNotFoundException) { fp.Error = "Arquivo não encontrado."; }
            catch (UnauthorizedAccessException) { fp.Error = "Sem permissão para ler o arquivo."; }
            catch (IOException) { fp.Error = "Falha de leitura."; }
            catch (NotSupportedException) { fp.Error = "Formato não suportado neste Windows."; }
            catch (Exception) { fp.Error = "Imagem inválida ou corrompida."; }
            return fp;
        }
    }

    public enum MatchKind { Identical, Similar }

    /// <summary>How sure the comparison is. Shown to the user with a plain-language explanation.</summary>
    public enum MatchConfidence { Exact = 0, High = 1, Medium = 2, Low = 3 }

    [Flags]
    public enum MatchTransform { None = 0, Rotated = 1, Mirrored = 2, Cropped = 4 }

    public sealed class MatchResult
    {
        public bool IsMatch;
        public MatchKind Kind;
        public MatchConfidence Confidence;
        public MatchTransform Transform;
        public int Distance = -1;   // best PDQ distance found (0..256), -1 when not computed
        public bool LowInformation; // comparison skipped because one image has too little detail
    }

    public sealed class MatchMember
    {
        public ImageFingerprint Image;
        public MatchKind Kind;       // relative to the group's first image
        public MatchConfidence Confidence;
        public MatchTransform Transform;
        public int PdqDistance;      // -1 when not applicable
        public int DHashDistance;
        /// <summary>True when the image joined the group through another member, not by direct match with the first.</summary>
        public bool Indirect;
    }

    public sealed class MatchGroup
    {
        public List<MatchMember> Members = new List<MatchMember>();
    }

    public sealed class CompareOptions
    {
        /// <summary>Maximum PDQ distance for the image as it is (reference README: 31).</summary>
        public int PdqThreshold = Pdq.MatchThreshold;
        /// <summary>
        /// Maximum distance for rotated, mirrored or cropped versions. Stricter than PdqThreshold because many more
        /// hash pairs are tried (see ADR-0003 and the false-positive test).
        /// </summary>
        public int TransformThreshold = 24;
        public int MinPdqQuality = Pdq.MinQuality;
        public bool DetectTransforms = true;
        public bool Recursive = true;
        public int MaxFiles = 5000;

        public int HighConfidenceThreshold { get { return Math.Min(15, PdqThreshold); } }
        public int EffectiveTransformThreshold { get { return Math.Min(TransformThreshold, PdqThreshold); } }
    }

    public sealed class CompareReport
    {
        public int FilesScanned;
        public int FilesFailed;
        public bool Truncated;
        public List<MatchGroup> Groups = new List<MatchGroup>();
        public List<ImageFingerprint> Failures = new List<ImageFingerprint>();
        /// <summary>Readable images with too little detail: only exact copies of them can be found.</summary>
        public List<ImageFingerprint> LowInformation = new List<ImageFingerprint>();
        public TimeSpan Elapsed;
    }

    /// <summary>Finds identical and visually similar images inside a user-authorized local set. Nothing is persisted.</summary>
    public static class ImageComparer
    {
        public static List<string> ListImages(string folder, CompareOptions opt, out bool truncated)
        {
            truncated = false;
            var result = new List<string>();
            var pending = new Stack<string>();
            pending.Push(folder);
            while (pending.Count > 0)
            {
                string dir = pending.Pop();
                string[] files, dirs;
                try { files = Directory.GetFiles(dir); dirs = opt.Recursive ? Directory.GetDirectories(dir) : new string[0]; }
                catch (UnauthorizedAccessException) { continue; }
                catch (IOException) { continue; }
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (var f in files)
                {
                    if (!ImageLoader.IsSupported(f)) continue;
                    if (result.Count >= opt.MaxFiles) { truncated = true; return result; }
                    result.Add(f);
                }
                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                for (int i = dirs.Length - 1; i >= 0; i--)
                {
                    try
                    {
                        var attr = File.GetAttributes(dirs[i]);
                        if ((attr & FileAttributes.ReparsePoint) != 0) continue; // avoid junction loops
                    }
                    catch (UnauthorizedAccessException) { continue; }
                    catch (IOException) { continue; }
                    pending.Push(dirs[i]);
                }
            }
            return result;
        }

        /// <summary>Orientation index (see Pdq.Dihedral) to the transformation it represents.</summary>
        public static MatchTransform OrientationTransform(int v)
        {
            switch (v)
            {
                case 0: return MatchTransform.None;
                case 1: case 2: return MatchTransform.Mirrored;
                case 3: case 5: case 6: return MatchTransform.Rotated;
                default: return MatchTransform.Rotated | MatchTransform.Mirrored; // 4, 7: diagonal mirrors
            }
        }

        public static MatchResult Compare(ImageFingerprint a, ImageFingerprint b, CompareOptions opt)
        {
            var r = new MatchResult();
            if (a.Sha256 != null && a.Sha256 == b.Sha256)
            {
                r.IsMatch = true; r.Kind = MatchKind.Identical; r.Confidence = MatchConfidence.Exact; r.Distance = 0;
                return r;
            }
            r.Kind = MatchKind.Similar;
            if (a.PdqQuality < opt.MinPdqQuality || b.PdqQuality < opt.MinPdqQuality)
            {
                r.LowInformation = true; // flat images: any hash comparison would be a false positive
                return r;
            }
            int direct = a.Pdq.Distance(b.Pdq);
            r.Distance = direct;
            if (direct <= opt.PdqThreshold)
            {
                r.IsMatch = true;
                r.Confidence = direct <= opt.HighConfidenceThreshold ? MatchConfidence.High : MatchConfidence.Medium;
                return r;
            }
            if (!opt.DetectTransforms || a.Variants == null || b.Variants == null) return r;

            int best = int.MaxValue; MatchTransform bestT = MatchTransform.None;
            Probe(a, b, ref best, ref bestT);
            Probe(b, a, ref best, ref bestT);
            if (best < r.Distance) r.Distance = best;
            if (best <= opt.EffectiveTransformThreshold)
            {
                r.IsMatch = true;
                r.Transform = bestT;
                r.Confidence = MatchConfidence.Low;
            }
            return r;
        }

        // Compares every variant of x (crops and orientations) with y as it is.
        private static void Probe(ImageFingerprint x, ImageFingerprint y, ref int best, ref MatchTransform bestT)
        {
            var target = y.Variants[0] != null ? y.Variants[0][0] : y.Pdq;
            for (int s = 0; s < x.Variants.Length; s++)
            {
                var set = x.Variants[s];
                if (set == null) continue;
                for (int v = 0; v < set.Length; v++)
                {
                    if (s == 0 && v == 0) continue; // direct comparison already done
                    int d = set[v].Distance(target);
                    if (d < best)
                    {
                        best = d;
                        bestT = OrientationTransform(v) | (s > 0 ? MatchTransform.Cropped : MatchTransform.None);
                    }
                }
            }
        }

        /// <summary>Kept for callers that only need a yes/no answer.</summary>
        public static bool AreSimilar(ImageFingerprint a, ImageFingerprint b, CompareOptions opt, out MatchKind kind, out int pdqDist, out int dDist)
        {
            var r = Compare(a, b, opt);
            kind = r.Kind;
            pdqDist = r.Distance;
            dDist = DHash.Distance(a.DHash, b.DHash);
            return r.IsMatch;
        }

        private static MatchMember Member(ImageFingerprint first, ImageFingerprint img, CompareOptions opt)
        {
            var r = Compare(first, img, opt);
            var m = new MatchMember
            {
                Image = img,
                Kind = r.Kind,
                Confidence = r.IsMatch ? r.Confidence : MatchConfidence.Low,
                Transform = r.Transform,
                PdqDistance = r.Distance,
                DHashDistance = DHash.Distance(first.DHash, img.DHash),
                Indirect = !r.IsMatch
            };
            return m;
        }

        public static CompareReport FindGroups(IList<ImageFingerprint> prints, CompareOptions opt, CancellationToken ct)
        {
            return FindGroups(prints, opt, ct, null);
        }

        public static CompareReport FindGroups(IList<ImageFingerprint> prints, CompareOptions opt, CancellationToken ct, Action<int, int> progress)
        {
            var report = new CompareReport();
            var ok = prints.Where(delegate(ImageFingerprint p) { return p.Error == null; }).ToList();
            report.Failures = prints.Where(delegate(ImageFingerprint p) { return p.Error != null; }).ToList();
            report.LowInformation = ok.Where(delegate(ImageFingerprint p) { return p.PdqQuality < opt.MinPdqQuality; }).ToList();
            report.FilesScanned = prints.Count;
            report.FilesFailed = report.Failures.Count;

            int n = ok.Count;
            var parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            for (int i = 0; i < n; i++)
            {
                ct.ThrowIfCancellationRequested();
                if (progress != null) progress(i, n);
                for (int j = i + 1; j < n; j++)
                {
                    if (Find(parent, i) == Find(parent, j)) continue; // already grouped
                    if (Compare(ok[i], ok[j], opt).IsMatch) Union(parent, i, j);
                }
            }
            var byRoot = new Dictionary<int, List<int>>();
            for (int i = 0; i < n; i++)
            {
                int r = Find(parent, i);
                List<int> l;
                if (!byRoot.TryGetValue(r, out l)) { l = new List<int>(); byRoot[r] = l; }
                l.Add(i);
            }
            foreach (var kv in byRoot.OrderBy(delegate(KeyValuePair<int, List<int>> e) { return e.Value[0]; }))
            {
                if (kv.Value.Count < 2) continue;
                var g = new MatchGroup();
                var first = ok[kv.Value[0]];
                foreach (int idx in kv.Value)
                {
                    var img = ok[idx];
                    if (idx == kv.Value[0])
                        g.Members.Add(new MatchMember { Image = img, Kind = MatchKind.Identical, Confidence = MatchConfidence.Exact, PdqDistance = 0, DHashDistance = 0 });
                    else
                        g.Members.Add(Member(first, img, opt));
                }
                report.Groups.Add(g);
            }
            return report;
        }

        /// <summary>Compares reference images against candidates; returns one group per reference with its matches.</summary>
        public static CompareReport MatchReferences(IList<ImageFingerprint> refs, IList<ImageFingerprint> candidates, CompareOptions opt, CancellationToken ct)
        {
            var report = new CompareReport();
            report.FilesScanned = refs.Count + candidates.Count;
            foreach (var p in refs.Concat(candidates)) if (p.Error != null) report.Failures.Add(p);
            report.FilesFailed = report.Failures.Count;
            foreach (var p in refs.Concat(candidates))
                if (p.Error == null && p.PdqQuality < opt.MinPdqQuality && !report.LowInformation.Contains(p)) report.LowInformation.Add(p);
            foreach (var r in refs)
            {
                if (r.Error != null) continue;
                var g = new MatchGroup();
                g.Members.Add(new MatchMember { Image = r, Kind = MatchKind.Identical, Confidence = MatchConfidence.Exact, PdqDistance = 0, DHashDistance = 0 });
                var matches = new List<MatchMember>();
                foreach (var c in candidates)
                {
                    ct.ThrowIfCancellationRequested();
                    if (c.Error != null || string.Equals(c.Path, r.Path, StringComparison.OrdinalIgnoreCase)) continue;
                    var res = Compare(r, c, opt);
                    if (res.IsMatch)
                        matches.Add(new MatchMember { Image = c, Kind = res.Kind, Confidence = res.Confidence, Transform = res.Transform, PdqDistance = res.Distance, DHashDistance = DHash.Distance(r.DHash, c.DHash) });
                }
                matches.Sort(delegate(MatchMember x, MatchMember y)
                {
                    int c = x.Confidence.CompareTo(y.Confidence);
                    return c != 0 ? c : x.PdqDistance.CompareTo(y.PdqDistance);
                });
                g.Members.AddRange(matches);
                if (g.Members.Count > 1) report.Groups.Add(g);
            }
            return report;
        }

        private static int Find(int[] p, int i) { while (p[i] != i) { p[i] = p[p[i]]; i = p[i]; } return i; }
        private static void Union(int[] p, int a, int b) { int ra = Find(p, a), rb = Find(p, b); if (ra != rb) p[Math.Max(ra, rb)] = Math.Min(ra, rb); }
    }

    /// <summary>Plain-language explanation of a match, shown next to each result.</summary>
    public static class MatchExplain
    {
        public static string Title(MatchMember m)
        {
            if (m.Indirect) return "Ligada pelo grupo — confira";
            switch (m.Confidence)
            {
                case MatchConfidence.Exact: return "Cópia idêntica";
                case MatchConfidence.High: return "Muito parecida";
                case MatchConfidence.Medium: return "Parecida — confira";
                default: return "Possível versão " + TransformText(m.Transform) + " — confira";
            }
        }

        public static string Detail(MatchMember m)
        {
            if (m.Indirect) return "Não se parece diretamente com a primeira imagem, mas se parece com outra imagem deste grupo.";
            switch (m.Confidence)
            {
                case MatchConfidence.Exact: return "Arquivo exatamente igual (mesmo SHA-256).";
                case MatchConfidence.High: return "Quase igual: costuma ser a mesma foto redimensionada ou salva de novo. Diferença " + m.PdqDistance + " de 256.";
                case MatchConfidence.Medium: return "Bastante parecida, mas pode ser outra foto da mesma cena. Diferença " + m.PdqDistance + " de 256.";
                default: return "Parece a mesma foto " + TransformText(m.Transform) + ". Confiança menor: confira com os próprios olhos. Diferença " + m.PdqDistance + " de 256.";
            }
        }

        public static string TransformText(MatchTransform t)
        {
            var parts = new List<string>();
            if ((t & MatchTransform.Rotated) != 0) parts.Add("girada");
            if ((t & MatchTransform.Mirrored) != 0) parts.Add("espelhada");
            if ((t & MatchTransform.Cropped) != 0) parts.Add("recortada");
            if (parts.Count == 0) return "alterada";
            if (parts.Count == 1) return parts[0];
            return string.Join(", ", parts.Take(parts.Count - 1)) + " e " + parts[parts.Count - 1];
        }

        public const string LowInformationText = "Pouca informação visual (cor lisa ou quase lisa): só encontramos cópias idênticas dessas imagens, para não indicar semelhanças falsas.";
    }

    public static class Hex
    {
        public static string Of(byte[] b)
        {
            var c = new char[b.Length * 2];
            const string digits = "0123456789abcdef";
            for (int i = 0; i < b.Length; i++) { c[i * 2] = digits[b[i] >> 4]; c[i * 2 + 1] = digits[b[i] & 15]; }
            return new string(c);
        }
    }
}
