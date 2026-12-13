using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Privora.Core.Imaging
{
    /// <summary>Outcome of comparing a candidate with a reference (ADR-0009). Never a statement about identity or authorship.</summary>
    public enum MatchState
    {
        ExactBinaryMatch = 0,        // same bytes (SHA-256)
        ExactVisualMatch = 1,        // same decoded pixels, different file
        HighConfidenceCopy = 2,      // near-identical PDQ, or PDQ and geometric verification agree
        ProbableModifiedCopy = 3,    // one strong method (PDQ medium/transform or SIFT with large overlap)
        PossiblePartialCopy = 4,     // SIFT-verified region only (crop, occlusion): human review required
        SemanticallySimilar = 5,     // reserved for embeddings; never treated as a copy (not produced by engine v1)
        InsufficientInformation = 6, // too little visual detail to decide
        Rejected = 7
    }

    public sealed class MatchVerdict
    {
        public MatchState State = MatchState.Rejected;
        public string Method = "";
        public List<string> Positive = new List<string>();
        public List<string> Negative = new List<string>();
        public List<string> Transforms = new List<string>();
        public bool NeedsReview;
        public int PdqDistance = -1;
        public bool PdqLowInformation;
        public GeometricEvidence Geometry;   // null when SIFT did not run
        public string AlgorithmVersion = VisualEngine.Version;
        public double Score;                 // ordering only, not a probability

        public bool IsCopy { get { return State <= MatchState.PossiblePartialCopy; } }
        public bool IsStrongCopy { get { return State <= MatchState.ProbableModifiedCopy; } }
    }

    public sealed class EngineOptions
    {
        public CompareOptions Pdq = new CompareOptions();
        public SiftOptions Sift = new SiftOptions();
        public VerifyOptions Verify = new VerifyOptions();
        /// <summary>Run SIFT + geometric verification ("modo profundo"). Off = PDQ only, as in v0.2.</summary>
        public bool Deep = true;
        /// <summary>Also verify PDQ medium-confidence matches, to confirm (upgrade) them.</summary>
        public bool VerifyPdqMatches = true;
        public static EngineOptions PdqOnly() { return new EngineOptions { Deep = false }; }
    }

    /// <summary>A decoded picture ready for comparison: hashes plus (optionally) SIFT features as is and mirrored.</summary>
    public sealed class EngineImage
    {
        public ImageFingerprint Fp;
        public SiftFeatures Sift;
        public SiftFeatures SiftMirror;
        public string Path { get { return Fp.Path; } }

        public static EngineImage Load(string path, EngineOptions o, bool withMirror)
        {
            CanonicalImage c;
            var fp = ImageLoader.Fingerprint(path, o.Deep, out c);
            var e = new EngineImage { Fp = fp };
            if (fp.Error == null && c != null) e.ComputeFeatures(c.Luma(), c.Width, c.Height, o, withMirror);
            return e;
        }

        public void ComputeFeatures(float[] luma, int w, int h, EngineOptions o, bool withMirror)
        {
            Sift = Imaging.Sift.Extract(luma, w, h, o.Sift, false);
            if (withMirror) SiftMirror = Imaging.Sift.Extract(luma, w, h, o.Sift, true);
        }
    }

    public static class VisualEngine
    {
        public const string Version = "privora-engine/1 (canonical+pdq-variants, sift-c#-rootsift-adaptive ratio0.75 mutual, similarity-ransac 4px, block-ncc 0.6)";

        /// <summary>Compares a candidate (query) with a reference. Mirrored features of the candidate are used when present.</summary>
        public static MatchVerdict Classify(EngineImage reference, EngineImage candidate, EngineOptions o)
        {
            var v = new MatchVerdict();
            var a = reference.Fp; var b = candidate.Fp;
            if (a.Error != null || b.Error != null) { v.State = MatchState.InsufficientInformation; v.Negative.Add("Imagem ilegível."); return Finish(v); }
            if (a.Sha256 != null && a.Sha256 == b.Sha256)
            {
                v.State = MatchState.ExactBinaryMatch; v.Method = "SHA-256"; v.PdqDistance = 0;
                v.Positive.Add("Bytes idênticos (mesmo SHA-256)."); return Finish(v);
            }
            if (a.PixelSha256 != null && a.PixelSha256 == b.PixelSha256)
            {
                v.State = MatchState.ExactVisualMatch; v.Method = "SHA-256 dos pixels"; v.PdqDistance = 0;
                v.Positive.Add("Pixels decodificados idênticos; o arquivo difere (metadados ou codificação)."); return Finish(v);
            }

            var pdq = ImageComparer.Compare(a, b, o.Pdq);
            v.PdqDistance = pdq.Distance;
            v.PdqLowInformation = pdq.LowInformation;
            if (pdq.LowInformation) v.Negative.Add("Pouca informação visual: o PDQ não decide (qualidade abaixo de " + o.Pdq.MinPdqQuality + ").");
            else if (pdq.IsMatch) v.Positive.Add("PDQ: diferença " + pdq.Distance + " de 256" + (pdq.Transform != MatchTransform.None ? " (" + MatchExplain.TransformText(pdq.Transform) + ")" : "") + ".");
            else v.Negative.Add("PDQ: diferença " + pdq.Distance + " de 256, acima do limite.");
            if (pdq.Transform != MatchTransform.None) AddTransforms(v, pdq.Transform);

            bool runSift = o.Deep && reference.Sift != null && candidate.Sift != null &&
                           (!pdq.IsMatch || (o.VerifyPdqMatches && pdq.Confidence != MatchConfidence.High));
            if (runSift)
            {
                var g = GeometricVerifier.Verify(candidate.Sift, candidate.SiftMirror, reference.Sift, o.Verify);
                v.Geometry = g;
                Describe(v, g);
            }

            var geo = v.Geometry;
            bool verified = geo != null && geo.Verified;
            bool wide = verified && geo.OverlapFraction >= 0.5 && geo.CoverageCells >= 6;
            if (pdq.IsMatch && pdq.Confidence == MatchConfidence.High)
            {
                v.State = MatchState.HighConfidenceCopy; v.Method = "PDQ";
            }
            else if (pdq.IsMatch)
            {
                if (verified) { v.State = MatchState.HighConfidenceCopy; v.Method = "PDQ + SIFT verificado"; }
                else { v.State = MatchState.ProbableModifiedCopy; v.Method = "PDQ"; v.NeedsReview = true; }
            }
            else if (verified)
            {
                v.State = wide ? MatchState.ProbableModifiedCopy : MatchState.PossiblePartialCopy;
                v.Method = "SIFT verificado (geometria + blocos)";
                v.NeedsReview = true;
            }
            else if (pdq.LowInformation)
            {
                v.State = MatchState.InsufficientInformation; v.Method = "—";
            }
            else
            {
                v.State = MatchState.Rejected; v.Method = runSift ? "PDQ + SIFT" : "PDQ";
            }
            return Finish(v);
        }

        private static void Describe(MatchVerdict v, GeometricEvidence g)
        {
            string facts = g.Inliers + " pontos coerentes de " + g.PutativeMatches + " correspondências, " + g.CoverageCells + "/16 regiões, blocos concordantes " +
                           g.AgreeingBlocks + "/" + g.ValidBlocks + (g.MirroredQuery ? ", candidato espelhado" : "");
            if (g.Verified) v.Positive.Add("SIFT: " + facts + ".");
            else if (g.GeometryOk) v.Negative.Add("SIFT: geometria coerente, mas os pixels das regiões não conferem (" + facts + ").");
            else if (g.PutativeMatches > 0) v.Negative.Add("SIFT: sem geometria consistente (" + facts + ").");
            else v.Negative.Add("SIFT: nenhuma correspondência de pontos.");
            if (!g.GeometryOk) return;
            double s = g.Transform.Scale, rot = g.Transform.RotationDeg;
            if (g.MirroredQuery) Add(v.Transforms, "espelhada");
            if (Math.Abs(rot) > 3) Add(v.Transforms, "girada " + Math.Round(rot) + "°");
            if (s < 0.9 || s > 1.1) Add(v.Transforms, "escala " + s.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            if (g.OverlapFraction < 0.9) { v.Transforms.Remove("recortada"); Add(v.Transforms, "recortada (cobre " + Math.Round(100 * g.OverlapFraction) + "% da referência)"); }
            if (g.Verified && g.BlockAgreement < 0.85) Add(v.Transforms, "parcialmente coberta ou editada");
        }

        private static void AddTransforms(MatchVerdict v, MatchTransform t)
        {
            if ((t & MatchTransform.Rotated) != 0) Add(v.Transforms, "girada");
            if ((t & MatchTransform.Mirrored) != 0) Add(v.Transforms, "espelhada");
            if ((t & MatchTransform.Cropped) != 0) Add(v.Transforms, "recortada");
        }

        private static void Add(List<string> l, string s) { if (!l.Contains(s)) l.Add(s); }

        private static MatchVerdict Finish(MatchVerdict v)
        {
            v.NeedsReview = v.NeedsReview || v.State >= MatchState.ProbableModifiedCopy && v.State <= MatchState.PossiblePartialCopy;
            int inl = v.Geometry != null ? v.Geometry.Inliers : 0;
            double pdq = v.PdqDistance >= 0 ? v.PdqDistance : 256;
            v.Score = (8 - (int)v.State) * 10000 + Math.Min(inl, 999) * 5 + (256 - pdq);
            return v;
        }
    }

    // ------------------------------------------------------------------ index

    /// <summary>
    /// Exact PDQ candidate search without comparing every pair. The 256-bit hash is split in 16 chunks of 16 bits; by the
    /// pigeonhole principle two hashes at distance <= 31 share at least one chunk that differs in at most 1 bit. Each query
    /// probes 16 x 17 buckets and the full distance is checked afterwards, so no match within 31 is missed.
    /// </summary>
    public sealed class PdqMultiIndex
    {
        private readonly Dictionary<int, List<int>>[] _tables = new Dictionary<int, List<int>>[16];
        private readonly List<Hash256> _hashes = new List<Hash256>();
        private readonly List<int> _ids = new List<int>();

        public PdqMultiIndex() { for (int i = 0; i < 16; i++) _tables[i] = new Dictionary<int, List<int>>(); }
        public int Count { get { return _hashes.Count; } }

        public void Add(int id, Hash256 h)
        {
            int slot = _hashes.Count;
            _hashes.Add(h); _ids.Add(id);
            for (int c = 0; c < 16; c++)
            {
                List<int> l; int key = h.Word(c);
                if (!_tables[c].TryGetValue(key, out l)) { l = new List<int>(2); _tables[c][key] = l; }
                l.Add(slot);
            }
        }

        /// <summary>Ids of indexed hashes within maxDistance (must be <= 31 for the guarantee), with their distance.</summary>
        public List<KeyValuePair<int, int>> Query(Hash256 q, int maxDistance)
        {
            if (maxDistance > 31) throw new ArgumentOutOfRangeException("maxDistance", "O índice garante resultados até 31.");
            var seen = new HashSet<int>();
            var res = new List<KeyValuePair<int, int>>();
            for (int c = 0; c < 16; c++)
            {
                int w = q.Word(c);
                for (int flip = -1; flip < 16; flip++)
                {
                    int key = flip < 0 ? w : w ^ (1 << flip);
                    List<int> l;
                    if (!_tables[c].TryGetValue(key, out l)) continue;
                    foreach (int slot in l)
                    {
                        if (!seen.Add(slot)) continue;
                        int d = _hashes[slot].Distance(q);
                        if (d <= maxDistance) res.Add(new KeyValuePair<int, int>(_ids[slot], d));
                    }
                }
            }
            return res;
        }
    }

    // ------------------------------------------------------------------ incremental cache

    /// <summary>
    /// Versioned fingerprint cache keyed by full path, size and last write time, protected with DPAPI (CurrentUser) because
    /// hashes reveal which files a person holds. Deleting the file only costs recomputation.
    /// </summary>
    public sealed class FingerprintCache
    {
        public const int FormatVersion = 1;
        private static readonly byte[] Entropy = System.Text.Encoding.ASCII.GetBytes("Privora.FingerprintCache.v1");
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        private readonly object _gate = new object();
        public string FilePath { get; private set; }
        public int Hits, Misses;

        private sealed class Entry { public long Size; public long Ticks; public ImageFingerprint Fp; }

        public FingerprintCache(string filePath) { FilePath = filePath; }
        public int Count { get { lock (_gate) return _entries.Count; } }

        public static FingerprintCache Open(string filePath)
        {
            var c = new FingerprintCache(filePath);
            if (filePath == null || !File.Exists(filePath)) return c;
            try
            {
                byte[] plain = ProtectedData.Unprotect(File.ReadAllBytes(filePath), Entropy, DataProtectionScope.CurrentUser);
                using (var br = new BinaryReader(new MemoryStream(plain)))
                {
                    if (br.ReadInt32() != FormatVersion || br.ReadString() != VisualEngine.Version) return c; // different algorithm: rebuild
                    int n = br.ReadInt32();
                    for (int i = 0; i < n; i++)
                    {
                        string path = br.ReadString();
                        var e = new Entry { Size = br.ReadInt64(), Ticks = br.ReadInt64() };
                        var fp = new ImageFingerprint { Path = path, SizeBytes = e.Size };
                        fp.Sha256 = br.ReadString(); fp.PixelSha256 = br.ReadString();
                        fp.Width = br.ReadInt32(); fp.Height = br.ReadInt32(); fp.PdqQuality = br.ReadInt32();
                        fp.Format = (ImageFormatKind)br.ReadInt32(); fp.Orientation = br.ReadInt32();
                        fp.DHash = br.ReadUInt64();
                        int scales = br.ReadInt32();
                        fp.Variants = new Hash256[scales][];
                        for (int s = 0; s < scales; s++)
                        {
                            fp.Variants[s] = new Hash256[8];
                            for (int v = 0; v < 8; v++)
                            {
                                var words = new ushort[16];
                                for (int k = 0; k < 16; k++) words[k] = br.ReadUInt16();
                                fp.Variants[s][v] = Hash256.FromWords(words);
                            }
                        }
                        fp.Pdq = fp.Variants[0][0];
                        e.Fp = fp;
                        c._entries[path] = e;
                    }
                }
            }
            catch (Exception) { c._entries.Clear(); } // unreadable or from another user: start over
            return c;
        }

        public ImageFingerprint TryGet(string path, long size, long ticks)
        {
            lock (_gate)
            {
                Entry e;
                if (_entries.TryGetValue(path, out e) && e.Size == size && e.Ticks == ticks) { Hits++; return e.Fp; }
                Misses++;
                return null;
            }
        }

        public void Put(string path, long size, long ticks, ImageFingerprint fp)
        {
            if (fp.Error != null || fp.Variants == null || fp.Variants.Length == 0 || fp.Variants.Any(x => x == null)) return; // only cache complete results
            lock (_gate) _entries[path] = new Entry { Size = size, Ticks = ticks, Fp = fp };
        }

        /// <summary>Removes entries under the folder whose files were not seen in the last scan.</summary>
        public int Prune(string folder, ICollection<string> seen)
        {
            string prefix = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
            var set = new HashSet<string>(seen, StringComparer.OrdinalIgnoreCase);
            lock (_gate)
            {
                var gone = _entries.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !set.Contains(k)).ToList();
                foreach (var k in gone) _entries.Remove(k);
                return gone.Count;
            }
        }

        public void Save()
        {
            if (FilePath == null) return;
            byte[] plain;
            lock (_gate)
            {
                using (var ms = new MemoryStream())
                using (var bw = new BinaryWriter(ms))
                {
                    bw.Write(FormatVersion); bw.Write(VisualEngine.Version); bw.Write(_entries.Count);
                    foreach (var kv in _entries)
                    {
                        var fp = kv.Value.Fp;
                        bw.Write(kv.Key); bw.Write(kv.Value.Size); bw.Write(kv.Value.Ticks);
                        bw.Write(fp.Sha256 ?? ""); bw.Write(fp.PixelSha256 ?? "");
                        bw.Write(fp.Width); bw.Write(fp.Height); bw.Write(fp.PdqQuality); bw.Write((int)fp.Format); bw.Write(fp.Orientation);
                        bw.Write(fp.DHash);
                        bw.Write(fp.Variants.Length);
                        foreach (var set in fp.Variants) foreach (var h in set) for (int k = 0; k < 16; k++) bw.Write(h.Word(k));
                    }
                    bw.Flush();
                    plain = ms.ToArray();
                }
            }
            byte[] enc = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
            Array.Clear(plain, 0, plain.Length);
            string dir = Path.GetDirectoryName(Path.GetFullPath(FilePath));
            Directory.CreateDirectory(dir);
            string tmp = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllBytes(tmp, enc);
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
        }
    }

    public sealed class ScanProgress { public int Done, Total, CacheHits; }

    /// <summary>Lists and fingerprints a folder in batches, reusing the cache, saving it periodically (resumable).</summary>
    public static class FolderScanner
    {
        public static List<ImageFingerprint> Scan(string folder, CompareOptions opt, FingerprintCache cache, CancellationToken ct, IProgress<ScanProgress> progress, out bool truncated)
        {
            var files = ImageComparer.ListImages(folder, opt, out truncated);
            var result = new ImageFingerprint[files.Count];
            int done = 0, hits = 0;
            const int Batch = 256;
            for (int start = 0; start < files.Count; start += Batch)
            {
                ct.ThrowIfCancellationRequested();
                int end = Math.Min(files.Count, start + Batch);
                Parallel.For(start, end, new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i =>
                {
                    var fi = new FileInfo(files[i]);
                    ImageFingerprint fp = null;
                    long size = 0, ticks = 0;
                    try { size = fi.Length; ticks = fi.LastWriteTimeUtc.Ticks; } catch (IOException) { } catch (UnauthorizedAccessException) { }
                    if (cache != null) fp = cache.TryGet(fi.FullName, size, ticks);
                    if (fp != null) Interlocked.Increment(ref hits);
                    else
                    {
                        fp = ImageLoader.Fingerprint(fi.FullName);
                        if (cache != null) cache.Put(fi.FullName, size, ticks, fp);
                    }
                    result[i] = fp;
                    Interlocked.Increment(ref done);
                });
                if (cache != null) cache.Save(); // checkpoint: an interrupted scan resumes from here
                if (progress != null) progress.Report(new ScanProgress { Done = done, Total = files.Count, CacheHits = hits });
            }
            if (cache != null && !truncated) { cache.Prune(folder, files.Select(f => Path.GetFullPath(f)).ToList()); cache.Save(); }
            return result.ToList();
        }
    }
}
