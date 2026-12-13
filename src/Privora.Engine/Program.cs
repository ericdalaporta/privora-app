// Privora.Engine.exe: command-line access to the local visual engine (ADR-0009). Offline, no network APIs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Privora.Core.Imaging;
using Privora.Core.Providers;

namespace Privora.Engine
{
    public static class Program
    {
        internal static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        [STAThread]
        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            try
            {
                if (args.Length == 0) return Usage();
                switch (args[0].ToLowerInvariant())
                {
                    case "info": return Info(args);
                    case "compare": return Compare(args);
                    case "scan": return Scan(args);
                    case "codecs": return Codecs.Run(args);
                    case "providers": return Providers();
                    case "version": Console.WriteLine(BinaryInfo()); return 0;
                    case "bench":
                        if (args.Length < 2) return Usage();
                        switch (args[1].ToLowerInvariant())
                        {
                            case "gen": return DatasetGenerator.Run(args);
                            case "run": return Benchmark.Run(args);
                            case "index": return IndexBenchmark.Run(args);
                            case "pairs": return PairsBenchmark.Run(args);
                            case "gen-pairs": return HardPairsGenerator.Run(args);
                        }
                        return Usage();
                    default: return Usage();
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Erro: " + ex.GetType().Name + ": " + ex.Message);
                return 2;
            }
        }

        private static int Usage()
        {
            Console.WriteLine(@"Privora.Engine — motor visual local (sem rede)
  info <imagem>                         formato real, orientação, hashes, qualidade PDQ, pontos SIFT
  compare <referencia> <candidata> [--fast]   classificação explicável (--fast = só PDQ)
  scan <referencia> <pasta> [--fast] [--cache <arquivo>] [--csv <saida>] [--max <n>]
  codecs [--out <pasta>]                decodificadores WIC registrados e teste real de formatos
  providers                             matriz de provedores e por que cada um está ativo ou não
  bench gen --photos <pasta> --out <pasta> [--synthetic 40] [--seed 2026]
  bench run --data <pasta> --out <pasta> [--split dev|test|all] [--ablation] [--threads n]
  bench index --out <pasta> [--sizes 1000,10000,100000,1000000]
  bench pairs --data <pasta ref_NN/derivadas> --out <pasta> [--fast] [--ref-npy m.npy] [--baseline-npy m.npy]
  version                               versão do algoritmo e SHA-256 dos binários");
            return 1;
        }

        internal static string Opt(string[] a, string name, string def)
        {
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return def;
        }
        internal static bool Flag(string[] a, string name) { return a.Contains(name); }

        /// <summary>Algorithm version plus SHA-256 of the engine and core binaries actually running (recorded in every result).</summary>
        internal static string BinaryInfo()
        {
            var sb = new StringBuilder(VisualEngine.Version);
            foreach (var asm in new[] { typeof(Program).Assembly, typeof(VisualEngine).Assembly })
            {
                string path = asm.Location;
                using (var sha = System.Security.Cryptography.SHA256.Create())
                using (var fs = File.OpenRead(path))
                    sb.Append("; ").Append(Path.GetFileName(path)).Append(" sha256=").Append(BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant());
            }
            return sb.ToString();
        }

        private static int Info(string[] a)
        {
            if (a.Length < 2) return Usage();
            var o = new EngineOptions();
            var sw = Stopwatch.StartNew();
            var e = EngineImage.Load(a[1], o, true);
            var fp = e.Fp;
            if (fp.Error != null) { Console.WriteLine("Erro: " + fp.Error); return 3; }
            Console.WriteLine("Formato real: " + fp.Format + "; orientação EXIF: " + fp.Orientation + "; canônica " + fp.Width + "x" + fp.Height);
            Console.WriteLine("SHA-256 do arquivo: " + fp.Sha256);
            Console.WriteLine("SHA-256 dos pixels: " + fp.PixelSha256);
            Console.WriteLine("PDQ: " + fp.Pdq.ToHex() + " (qualidade " + fp.PdqQuality + (fp.LowInformation ? ", pouca informação" : "") + ")");
            Console.WriteLine("SIFT: " + e.Sift.Count + " pontos (" + e.Sift.Width + "x" + e.Sift.Height + "), espelhada: " + e.SiftMirror.Count);
            Console.WriteLine("Tempo: " + sw.ElapsedMilliseconds + " ms");
            return 0;
        }

        private static int Compare(string[] a)
        {
            if (a.Length < 3) return Usage();
            var o = Flag(a, "--fast") ? EngineOptions.PdqOnly() : new EngineOptions();
            var sw = Stopwatch.StartNew();
            var r = EngineImage.Load(a[1], o, false);
            var c = EngineImage.Load(a[2], o, true);
            long load = sw.ElapsedMilliseconds;
            sw.Restart();
            var v = VisualEngine.Classify(r, c, o);
            PrintVerdict(v);
            Console.WriteLine("Tempo: carga " + load + " ms, comparação " + sw.ElapsedMilliseconds + " ms");
            return v.IsCopy ? 0 : 10;
        }

        internal static void PrintVerdict(MatchVerdict v)
        {
            Console.WriteLine("Estado: " + StateName(v.State) + (v.NeedsReview ? " (revisão humana necessária)" : ""));
            Console.WriteLine("Método: " + v.Method);
            foreach (var p in v.Positive) Console.WriteLine("  + " + p);
            foreach (var n in v.Negative) Console.WriteLine("  - " + n);
            if (v.Transforms.Count > 0) Console.WriteLine("Transformações prováveis: " + string.Join(", ", v.Transforms));
            var g = v.Geometry;
            if (g != null && g.GeometryOk)
                Console.WriteLine(string.Format(Inv, "Geometria: candidata {0}x{1}{2} -> referência {3}x{4}; a={5:F4} b={6:F4} tx={7:F1} ty={8:F1}; RMSE {9:F2} px; razão de inliers {10:P0}",
                    g.QueryWidth, g.QueryHeight, g.MirroredQuery ? " (espelhada)" : "", g.ReferenceWidth, g.ReferenceHeight, g.Transform.A, g.Transform.B, g.Transform.Tx, g.Transform.Ty, g.ReprojRmse, g.InlierRatio));
            Console.WriteLine("Versão: " + v.AlgorithmVersion);
        }

        internal static string StateName(MatchState s)
        {
            switch (s)
            {
                case MatchState.ExactBinaryMatch: return "EXACT_BINARY_MATCH";
                case MatchState.ExactVisualMatch: return "EXACT_VISUAL_MATCH";
                case MatchState.HighConfidenceCopy: return "HIGH_CONFIDENCE_COPY";
                case MatchState.ProbableModifiedCopy: return "PROBABLE_MODIFIED_COPY";
                case MatchState.PossiblePartialCopy: return "POSSIBLE_PARTIAL_COPY";
                case MatchState.SemanticallySimilar: return "SEMANTICALLY_SIMILAR";
                case MatchState.InsufficientInformation: return "INSUFFICIENT_INFORMATION";
                default: return "REJECTED";
            }
        }

        private static int Scan(string[] a)
        {
            if (a.Length < 3) return Usage();
            var o = Flag(a, "--fast") ? EngineOptions.PdqOnly() : new EngineOptions();
            o.Pdq.MaxFiles = int.Parse(Opt(a, "--max", "1000000"), Inv);
            string cachePath = Opt(a, "--cache", null);
            var cache = cachePath != null ? FingerprintCache.Open(cachePath) : null;
            var sw = Stopwatch.StartNew();
            var reference = EngineImage.Load(a[1], o, false);
            if (reference.Fp.Error != null) { Console.WriteLine("Referência ilegível: " + reference.Fp.Error); return 3; }
            bool truncated;
            var cts = new CancellationTokenSource();
            Console.CancelKeyPress += delegate(object s, ConsoleCancelEventArgs e) { e.Cancel = true; cts.Cancel(); Console.WriteLine("Cancelando…"); };
            var progress = new Progress<ScanProgress>(p => Console.Write("\rIndexando " + p.Done + "/" + p.Total + " (cache: " + p.CacheHits + ")   "));
            List<ImageFingerprint> prints;
            try { prints = FolderScanner.Scan(a[2], o.Pdq, cache, cts.Token, progress, out truncated); }
            catch (OperationCanceledException) { Console.WriteLine("\nCancelado. O progresso já salvo no cache será reaproveitado."); return 4; }
            Console.WriteLine();
            Console.WriteLine(prints.Count + " arquivos em " + sw.Elapsed.TotalSeconds.ToString("F1", Inv) + " s" + (truncated ? " (limite atingido: use --max)" : ""));
            var rows = new List<string> { "arquivo;estado;metodo;pdq;inliers;regioes;blocos;transformacoes;revisao" };
            int found = 0;
            foreach (var fp in prints)
            {
                if (fp.Error != null || string.Equals(fp.Path, reference.Path, StringComparison.OrdinalIgnoreCase)) continue;
                var cand = new EngineImage { Fp = fp };
                MatchVerdict v = VisualEngine.Classify(reference, cand, EngineOptions.PdqOnly());
                if (o.Deep && !v.IsCopy)
                {
                    cand = EngineImage.Load(fp.Path, o, true); // deep mode: SIFT is not filtered by PDQ proximity
                    v = VisualEngine.Classify(reference, cand, o);
                }
                if (!v.IsCopy) continue;
                found++;
                var g = v.Geometry;
                rows.Add(string.Join(";", fp.Path, StateName(v.State), v.Method, v.PdqDistance.ToString(Inv), g == null ? "" : g.Inliers.ToString(Inv),
                    g == null ? "" : g.CoverageCells.ToString(Inv), g == null ? "" : g.AgreeingBlocks + "/" + g.ValidBlocks, string.Join(" | ", v.Transforms), v.NeedsReview ? "sim" : "nao"));
                Console.WriteLine(StateName(v.State) + "  " + fp.Path);
            }
            Console.WriteLine(found + " correspondência(s). Tempo total " + sw.Elapsed.TotalSeconds.ToString("F1", Inv) + " s. Nenhuma correspondência não prova ausência fora desta pasta.");
            string csv = Opt(a, "--csv", null);
            if (csv != null) File.WriteAllLines(csv, rows, new UTF8Encoding(true));
            return 0;
        }

        private static int Providers()
        {
            foreach (var p in ProviderRegistry.Default.All)
            {
                string why;
                bool ok = ProviderRegistry.Default.CanRunAutomatically(p.ProviderId, out why);
                Console.WriteLine(p.ProviderId + " [" + p.OperationalStatus + ", " + p.Tier + "]" + (ok ? " executável" : " bloqueado: " + why));
            }
            return 0;
        }
    }
}
