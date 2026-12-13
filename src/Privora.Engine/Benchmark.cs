using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Privora.Core.Imaging;

namespace Privora.Engine
{
    /// <summary>
    /// Runs every query of the chosen split against every reference of the same split (exhaustive: retrieval metrics are
    /// exact, no candidate pre-filter), for several engine configurations, and exports raw rows plus a summary.
    /// </summary>
    internal static class Benchmark
    {
        private sealed class Config
        {
            public string Name, Description;
            public EngineOptions Options;
            public bool Mirror = true;
        }

        private sealed class QueryResult
        {
            public DatasetGenerator.Row Q;
            public string Outcome;          // TP, FN, FP, TN, WRONG
            public string DecidedOriginal;
            public MatchVerdict Best;       // best verdict among references (by score)
            public int RankOfOriginal;      // 1-based rank of the true original by score; 0 = not indexed
            public double Ms, ExtractMs;
            public int PairFalsePositives, PairNegatives;
        }

        public static int Run(string[] a)
        {
            string data = Program.Opt(a, "--data", null), outDir = Program.Opt(a, "--out", null);
            string split = Program.Opt(a, "--split", "test");
            int threads = int.Parse(Program.Opt(a, "--threads", Math.Max(1, Environment.ProcessorCount - 1).ToString(Program.Inv)), Program.Inv);
            string only = Program.Opt(a, "--configs", null);
            if (data == null || outDir == null) { Console.WriteLine("Informe --data e --out."); return 1; }
            Directory.CreateDirectory(outDir);
            var rows = DatasetGenerator.ReadManifest(data).Where(r => split == "all" || r.Split == split).ToList();
            var refs = rows.Where(r => r.Role == "reference").ToList();
            var queries = rows.Where(r => r.Role == "query").ToList();
            Console.WriteLine("Divisão " + split + ": " + refs.Count + " referências, " + queries.Count + " consultas, " + threads + " threads.");

            var configs = new List<Config>
            {
                new Config { Name = "pdq_v02", Description = "Privora v0.2: PDQ com variantes (3 recortes x 8 orientações), sem SIFT", Options = EngineOptions.PdqOnly(), Mirror = false },
                new Config { Name = "profundo", Description = "Motor v1: SHA + pixels + PDQ + SIFT/RootSIFT + RANSAC + blocos NCC, consulta espelhada", Options = new EngineOptions() }
            };
            if (Program.Flag(a, "--ablation"))
            {
                var noVar = EngineOptions.PdqOnly(); noVar.Pdq.DetectTransforms = false;
                configs.Insert(0, new Config { Name = "pdq_sem_variantes", Description = "PDQ só da imagem inteira (sem recortes/orientações)", Options = noVar, Mirror = false });
                configs.Add(new Config { Name = "profundo_sem_espelho", Description = "Sem extrair SIFT da consulta espelhada", Options = new EngineOptions(), Mirror = false });
                var noPhoto = new EngineOptions(); noPhoto.Verify.MinBlockAgreement = 0; noPhoto.Verify.MinValidBlocks = 0;
                configs.Add(new Config { Name = "profundo_sem_fotometria", Description = "Sem verificação de blocos (só geometria)", Options = noPhoto });
                var plain = new EngineOptions(); plain.Sift.RootSift = false;
                configs.Add(new Config { Name = "profundo_sift_l2", Description = "SIFT clássico (sem RootSIFT)", Options = plain });
                var r72 = new EngineOptions(); r72.Verify.RatioTest = 0.72f;
                configs.Add(new Config { Name = "profundo_ratio072", Description = "Teste da razão 0,72 (protocolo do estudo anterior)", Options = r72 });
                var noMutual = new EngineOptions(); noMutual.Verify.MutualCheck = false;
                configs.Add(new Config { Name = "profundo_sem_mutuo", Description = "Sem exigir vizinho mútuo", Options = noMutual });
                var f800 = new EngineOptions(); f800.Sift.MaxFeatures = 800;
                configs.Add(new Config { Name = "profundo_800pts", Description = "800 pontos SIFT por imagem", Options = f800 });
            }
            if (only != null) { var set = new HashSet<string>(only.Split(',')); configs = configs.Where(c => set.Contains(c.Name)).ToList(); }

            var raw = new StringBuilder();
            raw.AppendLine("config;query;dataset;transform;source;original;expected;outcome;decided_original;state;method;needs_review;rank_of_original;pdq;inliers;inlier_ratio;coverage;blocks;overlap;mirrored;transforms;ms;extract_ms");
            var summary = new List<string>();
            summary.Add("config;scope;group;n;tp;fn;fp;tn;wrong;precision;recall;specificity;f1;fpr;r_at_1;r_at_5;r_at_10;map;pair_fp;pair_negatives;pair_fpr;p50_ms;p95_ms;p99_ms;extract_p50_ms;pairs_per_s;peak_ram_mb");
            var json = new StringBuilder();
            json.Append("{\"split\":\"").Append(split).Append("\",\"references\":").Append(refs.Count).Append(",\"queries\":").Append(queries.Count)
                .Append(",\"threads\":").Append(threads).Append(",\"engine\":\"").Append(VisualEngine.Version)
                .Append("\",\"binaries\":\"").Append(Program.BinaryInfo()).Append("\",\"configs\":[");
            Console.WriteLine(Program.BinaryInfo());

            bool firstCfg = true;
            foreach (var cfg in configs)
            {
                Console.WriteLine();
                Console.WriteLine("== " + cfg.Name + ": " + cfg.Description);
                var swAll = Stopwatch.StartNew();
                var swRef = Stopwatch.StartNew();
                var refImgs = new EngineImage[refs.Count];
                Parallel.For(0, refs.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, i => refImgs[i] = EngineImage.Load(refs[i].Path, cfg.Options, false));
                double refBuildMs = swRef.Elapsed.TotalMilliseconds;
                var results = new QueryResult[queries.Count];
                int done = 0;
                Parallel.For(0, queries.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, qi =>
                {
                    var q = queries[qi];
                    var sw = Stopwatch.StartNew();
                    var qImg = EngineImage.Load(q.Path, cfg.Options, cfg.Mirror);
                    double ext = sw.Elapsed.TotalMilliseconds;
                    var verdicts = new MatchVerdict[refs.Count];
                    for (int r = 0; r < refs.Count; r++) verdicts[r] = VisualEngine.Classify(refImgs[r], qImg, cfg.Options);
                    var res = new QueryResult { Q = q, Ms = sw.Elapsed.TotalMilliseconds, ExtractMs = ext };
                    int bestIdx = -1;
                    for (int r = 0; r < refs.Count; r++) if (bestIdx < 0 || verdicts[r].Score > verdicts[bestIdx].Score) bestIdx = r;
                    res.Best = bestIdx >= 0 ? verdicts[bestIdx] : null;
                    int origIdx = refs.FindIndex(x => x.OriginalId == q.OriginalId);
                    if (origIdx >= 0)
                    {
                        double s = verdicts[origIdx].Score;
                        res.RankOfOriginal = 1 + verdicts.Where((v, i) => i != origIdx && v.Score > s).Count();
                    }
                    for (int r = 0; r < refs.Count; r++)
                    {
                        if (r == origIdx) continue;
                        res.PairNegatives++;
                        if (verdicts[r].IsCopy) res.PairFalsePositives++;
                    }
                    bool decided = res.Best != null && res.Best.IsCopy;
                    res.DecidedOriginal = decided ? refs[bestIdx].OriginalId : "";
                    bool positive = q.Expected == "positive";
                    if (positive) res.Outcome = !decided ? "FN" : res.DecidedOriginal == q.OriginalId ? "TP" : "WRONG";
                    else res.Outcome = decided ? "FP" : "TN";
                    results[qi] = res;
                    int d = Interlocked.Increment(ref done);
                    if (d % 100 == 0) Console.Write("\r  " + d + "/" + queries.Count + "   ");
                });
                double totalMs = swAll.Elapsed.TotalMilliseconds;
                long peak = Process.GetCurrentProcess().PeakWorkingSet64;
                Console.WriteLine("\r  " + queries.Count + "/" + queries.Count + " em " + (totalMs / 1000).ToString("F1", Program.Inv) + " s (referências: " + (refBuildMs / 1000).ToString("F1", Program.Inv) + " s)");

                foreach (var r in results)
                {
                    var g = r.Best != null ? r.Best.Geometry : null;
                    bool showBest = r.Best != null && (r.Best.IsCopy || r.Q.Expected == "positive");
                    raw.AppendLine(string.Join(";", cfg.Name, r.Q.Id, r.Q.Dataset, r.Q.Transform, r.Q.Source, r.Q.OriginalId, r.Q.Expected, r.Outcome, r.DecidedOriginal,
                        r.Best == null ? "" : Program.StateName(r.Best.State), r.Best == null ? "" : r.Best.Method, r.Best != null && r.Best.NeedsReview ? "1" : "0",
                        r.RankOfOriginal.ToString(Program.Inv), r.Best == null ? "" : r.Best.PdqDistance.ToString(Program.Inv),
                        g == null ? "" : g.Inliers.ToString(Program.Inv), g == null ? "" : g.InlierRatio.ToString("F3", Program.Inv), g == null ? "" : g.CoverageCells.ToString(Program.Inv),
                        g == null ? "" : g.AgreeingBlocks + "/" + g.ValidBlocks, g == null ? "" : g.OverlapFraction.ToString("F2", Program.Inv), g == null ? "" : (g.MirroredQuery ? "1" : "0"),
                        showBest ? string.Join(" | ", r.Best.Transforms) : "", r.Ms.ToString("F1", Program.Inv), r.ExtractMs.ToString("F1", Program.Inv)));
                }

                double pairsPerS = (double)queries.Count * refs.Count / (totalMs / 1000);
                var all = results.ToList();
                summary.Add(Line(cfg.Name, "total", "todas", all, pairsPerS, peak));
                foreach (var grp in all.GroupBy(r => r.Q.Dataset).OrderBy(g => g.Key)) summary.Add(Line(cfg.Name, "dataset", grp.Key, grp.ToList(), pairsPerS, peak));
                foreach (var grp in all.GroupBy(r => r.Q.Transform).OrderBy(g => g.Key)) summary.Add(Line(cfg.Name, "transform", grp.Key, grp.ToList(), pairsPerS, peak));
                foreach (var grp in all.GroupBy(r => r.Q.Source).OrderBy(g => g.Key)) summary.Add(Line(cfg.Name, "source", grp.Key, grp.ToList(), pairsPerS, peak));

                var m = Metrics.Of(all);
                Console.WriteLine("  TP " + m.Tp + "  FN " + m.Fn + "  FP " + m.Fp + "  TN " + m.Tn + "  errado " + m.Wrong + "  precisão " + Pct(m.Precision) + "  revocação " + Pct(m.Recall) +
                                  "  especificidade " + Pct(m.Specificity) + "  R@1 " + Pct(m.R1) + "  mAP " + m.Map.ToString("F3", Program.Inv) + "  p95 " + m.P95.ToString("F0", Program.Inv) + " ms");
                if (!firstCfg) json.Append(",");
                firstCfg = false;
                json.Append("{\"name\":\"").Append(cfg.Name).Append("\",\"description\":\"").Append(cfg.Description.Replace("\"", "'")).Append("\",")
                    .Append("\"tp\":").Append(m.Tp).Append(",\"fn\":").Append(m.Fn).Append(",\"fp\":").Append(m.Fp).Append(",\"tn\":").Append(m.Tn).Append(",\"wrong\":").Append(m.Wrong)
                    .Append(",\"precision\":").Append(F(m.Precision)).Append(",\"recall\":").Append(F(m.Recall)).Append(",\"specificity\":").Append(F(m.Specificity))
                    .Append(",\"f1\":").Append(F(m.F1)).Append(",\"fpr\":").Append(F(m.Fpr)).Append(",\"r1\":").Append(F(m.R1)).Append(",\"r5\":").Append(F(m.R5)).Append(",\"r10\":").Append(F(m.R10))
                    .Append(",\"map\":").Append(F(m.Map)).Append(",\"pairFalsePositives\":").Append(m.PairFp).Append(",\"pairNegatives\":").Append(m.PairNeg)
                    .Append(",\"p50Ms\":").Append(F(m.P50)).Append(",\"p95Ms\":").Append(F(m.P95)).Append(",\"p99Ms\":").Append(F(m.P99)).Append(",\"extractP50Ms\":").Append(F(m.ExtractP50))
                    .Append(",\"referenceBuildMs\":").Append(F(refBuildMs)).Append(",\"totalMs\":").Append(F(totalMs)).Append(",\"pairsPerSecond\":").Append(F(pairsPerS))
                    .Append(",\"peakWorkingSetMb\":").Append(peak / (1024 * 1024)).Append(",\"states\":{");
                bool firstState = true;
                foreach (var st in all.Where(r => r.Best != null).GroupBy(r => Program.StateName(r.Best.State)).OrderBy(g => g.Key))
                {
                    if (!firstState) json.Append(",");
                    firstState = false;
                    json.Append("\"").Append(st.Key).Append("\":").Append(st.Count());
                }
                json.Append("}}");
            }
            json.Append("],");
            json.Append(ColdWarm(refs, threads));
            json.Append("}");

            File.WriteAllText(Path.Combine(outDir, "raw-" + split + ".csv"), raw.ToString(), new UTF8Encoding(true));
            File.WriteAllLines(Path.Combine(outDir, "summary-" + split + ".csv"), summary, new UTF8Encoding(true));
            File.WriteAllText(Path.Combine(outDir, "summary-" + split + ".json"), json.ToString(), new UTF8Encoding(false));
            Console.WriteLine();
            Console.WriteLine("Resultados em " + outDir);
            return 0;
        }

        /// <summary>Cold and warm scans of the reference folder through the encrypted fingerprint cache.</summary>
        private static string ColdWarm(List<DatasetGenerator.Row> refs, int threads)
        {
            string dir = Path.Combine(Path.GetTempPath(), "privora-bench-cache-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                foreach (var r in refs) File.Copy(r.Path, Path.Combine(dir, Path.GetFileName(r.Path)));
                string cacheFile = Path.Combine(dir, "_cache", "fp.cache");
                var opt = new CompareOptions { MaxFiles = 1000000 };
                bool tr;
                var c1 = FingerprintCache.Open(cacheFile);
                var sw = Stopwatch.StartNew();
                FolderScanner.Scan(dir, opt, c1, CancellationToken.None, null, out tr);
                double cold = sw.Elapsed.TotalMilliseconds;
                var c2 = FingerprintCache.Open(cacheFile);
                sw.Restart();
                FolderScanner.Scan(dir, opt, c2, CancellationToken.None, null, out tr);
                double warm = sw.Elapsed.TotalMilliseconds;
                long size = new FileInfo(cacheFile).Length;
                Console.WriteLine("Varredura fria " + cold.ToString("F0", Program.Inv) + " ms, quente " + warm.ToString("F0", Program.Inv) + " ms (" + c2.Hits + " acertos de cache), cache " + size + " bytes para " + refs.Count + " arquivos");
                return "\"coldWarm\":{\"files\":" + refs.Count + ",\"coldMs\":" + F(cold) + ",\"warmMs\":" + F(warm) + ",\"warmCacheHits\":" + c2.Hits + ",\"cacheBytes\":" + size + "}";
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        private static string Line(string cfg, string scope, string group, List<QueryResult> rs, double pairsPerS, long peak)
        {
            var m = Metrics.Of(rs);
            return string.Join(";", cfg, scope, group, rs.Count.ToString(Program.Inv), m.Tp.ToString(Program.Inv), m.Fn.ToString(Program.Inv), m.Fp.ToString(Program.Inv), m.Tn.ToString(Program.Inv), m.Wrong.ToString(Program.Inv),
                F(m.Precision), F(m.Recall), F(m.Specificity), F(m.F1), F(m.Fpr), F(m.R1), F(m.R5), F(m.R10), F(m.Map), m.PairFp.ToString(Program.Inv), m.PairNeg.ToString(Program.Inv), F(m.PairFpr),
                F(m.P50), F(m.P95), F(m.P99), F(m.ExtractP50), F(pairsPerS), (peak / (1024 * 1024)).ToString(Program.Inv));
        }

        private static string F(double v) { return double.IsNaN(v) ? "null" : v.ToString("0.####", Program.Inv); }
        private static string Pct(double v) { return double.IsNaN(v) ? "—" : (100 * v).ToString("F2", Program.Inv) + "%"; }

        private sealed class Metrics
        {
            public int Tp, Fn, Fp, Tn, Wrong, PairFp, PairNeg;
            public double Precision, Recall, Specificity, F1, Fpr, R1, R5, R10, Map, PairFpr, P50, P95, P99, ExtractP50;

            public static Metrics Of(List<QueryResult> rs)
            {
                var m = new Metrics();
                foreach (var r in rs)
                {
                    switch (r.Outcome) { case "TP": m.Tp++; break; case "FN": m.Fn++; break; case "FP": m.Fp++; break; case "TN": m.Tn++; break; default: m.Wrong++; break; }
                    m.PairFp += r.PairFalsePositives; m.PairNeg += r.PairNegatives;
                }
                int fpAll = m.Fp + m.Wrong;
                m.Precision = m.Tp + fpAll == 0 ? double.NaN : (double)m.Tp / (m.Tp + fpAll);
                int pos = m.Tp + m.Fn + m.Wrong;
                m.Recall = pos == 0 ? double.NaN : (double)m.Tp / pos;
                m.Specificity = m.Tn + m.Fp == 0 ? double.NaN : (double)m.Tn / (m.Tn + m.Fp);
                m.Fpr = m.Tn + m.Fp == 0 ? double.NaN : (double)m.Fp / (m.Tn + m.Fp);
                m.F1 = double.IsNaN(m.Precision) || double.IsNaN(m.Recall) || m.Precision + m.Recall == 0 ? double.NaN : 2 * m.Precision * m.Recall / (m.Precision + m.Recall);
                m.PairFpr = m.PairNeg == 0 ? double.NaN : (double)m.PairFp / m.PairNeg;
                var ranked = rs.Where(r => r.Q.Expected == "positive" && r.RankOfOriginal > 0).ToList();
                if (ranked.Count > 0)
                {
                    m.R1 = ranked.Count(r => r.RankOfOriginal <= 1) / (double)ranked.Count;
                    m.R5 = ranked.Count(r => r.RankOfOriginal <= 5) / (double)ranked.Count;
                    m.R10 = ranked.Count(r => r.RankOfOriginal <= 10) / (double)ranked.Count;
                    m.Map = ranked.Average(r => 1.0 / r.RankOfOriginal); // one relevant reference per query: AP = 1/rank
                }
                else m.R1 = m.R5 = m.R10 = m.Map = double.NaN;
                var lat = rs.Select(r => r.Ms).OrderBy(x => x).ToList();
                var ext = rs.Select(r => r.ExtractMs).OrderBy(x => x).ToList();
                m.P50 = Pctl(lat, 0.50); m.P95 = Pctl(lat, 0.95); m.P99 = Pctl(lat, 0.99); m.ExtractP50 = Pctl(ext, 0.5);
                return m;
            }

            private static double Pctl(List<double> sorted, double p)
            {
                if (sorted.Count == 0) return double.NaN;
                int i = (int)Math.Ceiling(p * sorted.Count) - 1;
                return sorted[Math.Max(0, Math.Min(sorted.Count - 1, i))];
            }
        }
    }

    /// <summary>Scaling of the exact PDQ candidate index (synthetic random hashes; real hashes are less uniform).</summary>
    internal static class IndexBenchmark
    {
        public static int Run(string[] a)
        {
            string outDir = Program.Opt(a, "--out", ".");
            var sizes = Program.Opt(a, "--sizes", "1000,10000,100000,1000000").Split(',').Select(s => int.Parse(s, Program.Inv)).ToArray();
            Directory.CreateDirectory(outDir);
            var lines = new List<string> { "size;build_ms;bytes_estimate;queries;p50_us;p95_us;p99_us;linear_p50_us;recall_vs_linear;candidates_avg" };
            var rnd = new Random(7);
            foreach (int n in sizes)
            {
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                long before = GC.GetTotalMemory(true);
                var hashes = new Hash256[n];
                for (int i = 0; i < n; i++) hashes[i] = RandomHash(rnd);
                long afterHashes = GC.GetTotalMemory(true);
                var sw = Stopwatch.StartNew();
                var ix = new PdqMultiIndex();
                for (int i = 0; i < n; i++) ix.Add(i, hashes[i]);
                double build = sw.Elapsed.TotalMilliseconds;
                long afterIndex = GC.GetTotalMemory(true);
                int nq = 300;
                var lat = new List<double>(); var linLat = new List<double>();
                int agree = 0, expected = 0; long cand = 0;
                for (int k = 0; k < nq; k++)
                {
                    Hash256 q;
                    int target = rnd.Next(n);
                    if (k % 3 == 2) q = RandomHash(rnd); // unrelated query
                    else q = Flip(hashes[target], rnd, k % 3 == 0 ? rnd.Next(0, 16) : rnd.Next(16, 32));
                    sw.Restart();
                    var hits = ix.Query(q, 31);
                    lat.Add(sw.Elapsed.TotalMilliseconds * 1000);
                    cand += hits.Count;
                    if (k < 60 || n <= 100000)
                    {
                        sw.Restart();
                        var lin = new HashSet<int>();
                        for (int i = 0; i < n; i++) if (hashes[i].Distance(q) <= 31) lin.Add(i);
                        linLat.Add(sw.Elapsed.TotalMilliseconds * 1000);
                        expected += lin.Count;
                        agree += hits.Count(h => lin.Contains(h.Key));
                    }
                }
                lat.Sort(); linLat.Sort();
                string line = string.Join(";", n, build.ToString("F0", Program.Inv), (afterIndex - before).ToString(Program.Inv), nq, P(lat, 0.5), P(lat, 0.95), P(lat, 0.99), P(linLat, 0.5),
                    expected == 0 ? "null" : ((double)agree / expected).ToString("F4", Program.Inv), ((double)cand / nq).ToString("F2", Program.Inv));
                lines.Add(line);
                Console.WriteLine("n=" + n + ": construção " + build.ToString("F0", Program.Inv) + " ms, memória ~" + ((afterIndex - before) / (1024 * 1024)) + " MB (hashes " + ((afterHashes - before) / (1024 * 1024)) +
                                  " MB), consulta p50 " + P(lat, 0.5) + " µs p95 " + P(lat, 0.95) + " µs; varredura linear p50 " + P(linLat, 0.5) + " µs; revocação vs linear " +
                                  (expected == 0 ? "—" : ((double)agree / expected).ToString("P2", Program.Inv)));
                hashes = null; ix = null;
            }
            File.WriteAllLines(Path.Combine(outDir, "index-scaling.csv"), lines, new UTF8Encoding(true));
            return 0;
        }

        private static string P(List<double> s, double p)
        {
            if (s.Count == 0) return "null";
            return s[Math.Max(0, Math.Min(s.Count - 1, (int)Math.Ceiling(p * s.Count) - 1))].ToString("F1", Program.Inv);
        }

        private static Hash256 RandomHash(Random r)
        {
            var w = new ushort[16];
            for (int i = 0; i < 16; i++) w[i] = (ushort)r.Next(65536);
            return Hash256.FromWords(w);
        }

        private static Hash256 Flip(Hash256 h, Random r, int bits)
        {
            var w = new ushort[16];
            for (int i = 0; i < 16; i++) w[i] = h.Word(i);
            var used = new HashSet<int>();
            while (used.Count < bits) used.Add(r.Next(256));
            foreach (int b in used) w[b >> 4] ^= (ushort)(1 << (b & 15));
            return Hash256.FromWords(w);
        }
    }
}
