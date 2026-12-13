using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Privora.Core.Imaging;

namespace Privora.Engine
{
    /// <summary>
    /// Pair protocol of the earlier study (bench.py): in a folder, references are ref_NN.*, every other file is a query
    /// whose original is the NN in its name; every query is compared with every reference and each pair is a decision.
    /// Folders are opened read-only. Two operating points are fixed before running: "copia" = any copy state
    /// (IsCopy) and "forte" = without POSSIBLE_PARTIAL_COPY (IsStrongCopy).
    /// Optional .npy matrices of the earlier study (bool, queries x references, alphabetical order) give a paired comparison.
    /// </summary>
    internal static class PairsBenchmark
    {
        public static int Run(string[] a)
        {
            string data = Program.Opt(a, "--data", null), outDir = Program.Opt(a, "--out", null), name = Program.Opt(a, "--name", null);
            string refNpy = Program.Opt(a, "--ref-npy", null), baseNpy = Program.Opt(a, "--baseline-npy", null);
            int threads = int.Parse(Program.Opt(a, "--threads", Math.Max(1, Environment.ProcessorCount - 1).ToString(Program.Inv)), Program.Inv);
            bool fast = Program.Flag(a, "--fast");
            if (data == null || outDir == null) { Console.WriteLine("Informe --data e --out."); return 1; }
            name = name ?? Path.GetFileName(Path.GetFullPath(data).TrimEnd('\\'));
            Directory.CreateDirectory(outDir);
            var all = Directory.GetFiles(data).Where(ImageLoader.IsSupported).Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var refs = all.Where(f => f.StartsWith("ref_", StringComparison.Ordinal)).ToList();
            var qs = all.Where(f => !f.StartsWith("ref_", StringComparison.Ordinal)).ToList();
            var o = fast ? EngineOptions.PdqOnly() : new EngineOptions();
            string ba = Program.Opt(a, "--block-agreement", null);
            if (ba != null) o.Verify.MinBlockAgreement = float.Parse(ba, Program.Inv);
            string suffix = Program.Opt(a, "--tag", null);
            Console.WriteLine(name + ": " + refs.Count + " referências x " + qs.Count + " consultas = " + refs.Count * qs.Count + " pares (" + (fast ? "PDQ" : "profundo") + ")");

            var sw = Stopwatch.StartNew();
            var R = new EngineImage[refs.Count];
            Parallel.For(0, refs.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, i => R[i] = EngineImage.Load(Path.Combine(data, refs[i]), o, false));
            var verdicts = new MatchVerdict[qs.Count, refs.Count];
            var qMs = new double[qs.Count];
            Parallel.For(0, qs.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, qi =>
            {
                var t = Stopwatch.StartNew();
                var q = EngineImage.Load(Path.Combine(data, qs[qi]), o, true);
                for (int r = 0; r < refs.Count; r++) verdicts[qi, r] = VisualEngine.Classify(R[r], q, o);
                qMs[qi] = t.Elapsed.TotalMilliseconds;
            });
            double secs = sw.Elapsed.TotalSeconds;
            long peak = Process.GetCurrentProcess().PeakWorkingSet64;

            var truth = new bool[qs.Count, refs.Count];
            for (int qi = 0; qi < qs.Count; qi++)
            {
                int idx = int.Parse(Path.GetFileNameWithoutExtension(qs[qi]).Split('_')[1], Program.Inv);
                for (int r = 0; r < refs.Count; r++) truth[qi, r] = idx == r;
            }
            var copy = new bool[qs.Count, refs.Count];
            var strong = new bool[qs.Count, refs.Count];
            var csv = new StringBuilder("query;ref;truth;state;copia;forte;pdq;inliers;coverage;blocks;mirrored\n");
            for (int qi = 0; qi < qs.Count; qi++)
                for (int r = 0; r < refs.Count; r++)
                {
                    var v = verdicts[qi, r];
                    copy[qi, r] = v.IsCopy; strong[qi, r] = v.IsStrongCopy;
                    var g = v.Geometry;
                    csv.Append(Path.GetFileNameWithoutExtension(qs[qi])).Append(';').Append(r).Append(';').Append(truth[qi, r] ? 1 : 0).Append(';').Append(Program.StateName(v.State)).Append(';')
                       .Append(v.IsCopy ? 1 : 0).Append(';').Append(v.IsStrongCopy ? 1 : 0).Append(';').Append(v.PdqDistance).Append(';')
                       .Append(g == null ? "" : g.Inliers.ToString(Program.Inv)).Append(';').Append(g == null ? "" : g.CoverageCells.ToString(Program.Inv)).Append(';')
                       .Append(g == null ? "" : g.AgreeingBlocks + "/" + g.ValidBlocks).Append(';').Append(g != null && g.MirroredQuery ? 1 : 0).Append('\n');
                }
            string tag = name + (fast ? "-pdq" : "-profundo") + (suffix != null ? "-" + suffix : "");
            File.WriteAllLines(Path.Combine(outDir, "bands-" + tag + ".csv"), Bands(verdicts, truth, qs, refs, o), new UTF8Encoding(true));
            File.WriteAllText(Path.Combine(outDir, "pairs-" + tag + ".csv"), csv.ToString(), new UTF8Encoding(true));

            var tags = qs.Select(q => q.Split('_')[0]).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            var lines = new List<string> { "folder;method;TP;FP;FN;TN;precision;recall;seconds;peakMiB;" + string.Join(";", tags) };
            lines.Add(Row(name, fast ? "privora_pdq" : "privora_copia", copy, truth, qs, tags, secs, peak));
            if (!fast) lines.Add(Row(name, "privora_forte", strong, truth, qs, tags, secs, peak));
            var notes = new List<string> { Program.BinaryInfo() };
            foreach (var kv in new[] { new KeyValuePair<string, string>("referencia", refNpy), new KeyValuePair<string, string>("baseline", baseNpy) })
            {
                if (kv.Value == null) continue;
                var m = ReadNpyBool(kv.Value);
                if (m.GetLength(0) != qs.Count || m.GetLength(1) != refs.Count) { notes.Add(kv.Key + ": dimensões diferentes " + m.GetLength(0) + "x" + m.GetLength(1)); continue; }
                lines.Add(Row(name, kv.Key + "_" + Path.GetFileNameWithoutExtension(kv.Value), m, truth, qs, tags, double.NaN, 0));
                notes.Add(Paired(kv.Key + " (" + Path.GetFileName(kv.Value) + ") x privora_copia", m, fast ? copy : copy, truth, qs, refs));
                if (!fast) notes.Add(Paired(kv.Key + " (" + Path.GetFileName(kv.Value) + ") x privora_forte", m, strong, truth, qs, refs));
            }
            File.WriteAllLines(Path.Combine(outDir, "summary-" + tag + ".csv"), lines, new UTF8Encoding(true));
            File.WriteAllLines(Path.Combine(outDir, "paired-" + tag + ".txt"), notes, new UTF8Encoding(false));
            foreach (var l in lines) Console.WriteLine(l);
            foreach (var n in notes) Console.WriteLine(n);
            var lat = qMs.OrderBy(x => x).ToList();
            Console.WriteLine(string.Format(Program.Inv, "tempo {0:F1} s; por consulta (contra {1} referências) p50 {2:F0} ms, p95 {3:F0} ms; pico {4} MiB",
                secs, refs.Count, lat[lat.Count / 2], lat[Math.Min(lat.Count - 1, (int)Math.Ceiling(0.95 * lat.Count) - 1)], peak / (1024 * 1024)));
            return 0;
        }

        /// <summary>
        /// Results per confidence band (pairs) and per query (best reference by score). Bands: high (exact or near
        /// certain), review (probable or partial copy), abstention (not enough information). "app_total" = what the app shows.
        /// </summary>
        internal static List<string> Bands(MatchVerdict[,] v, bool[,] truth, List<string> qs, List<string> refs, EngineOptions o)
        {
            var lines = new List<string> { "# " + Program.BinaryInfo() + "; MinBlockAgreement=" + o.Verify.MinBlockAgreement.ToString(Program.Inv),
                "unidade;faixa;TP;FP;precisao;recall_acumulado;FP_por_mil_negativos;cobertura" };
            int nq = qs.Count, nr = refs.Count, pos = 0, neg = 0;
            for (int i = 0; i < nq; i++) for (int j = 0; j < nr; j++) { if (truth[i, j]) pos++; else neg++; }
            var bands = new[] { new { N = "alta", Lo = 0, Hi = 2 }, new { N = "revisao", Lo = 3, Hi = 4 }, new { N = "app_total", Lo = 0, Hi = 4 }, new { N = "abstencao", Lo = 6, Hi = 6 } };
            foreach (var b in bands)
            {
                int tp = 0, fp = 0, shown = 0;
                for (int i = 0; i < nq; i++)
                    for (int j = 0; j < nr; j++)
                    {
                        int s = (int)v[i, j].State;
                        if (s < b.Lo || s > b.Hi) continue;
                        shown++;
                        if (truth[i, j]) tp++; else fp++;
                    }
                lines.Add(string.Join(";", "par", b.N, tp, fp, tp + fp == 0 ? "null" : ((double)tp / (tp + fp)).ToString("F4", Program.Inv),
                    ((double)tp / pos).ToString("F4", Program.Inv), (1000.0 * fp / neg).ToString("F2", Program.Inv), ((double)shown / (nq * nr)).ToString("F4", Program.Inv)));
            }
            // per query: the reference with the highest score decides; a query whose index has no reference is a negative query
            foreach (var b in new[] { new { N = "alta", Hi = 2 }, new { N = "app_total", Hi = 4 } })
            {
                int tp = 0, fn = 0, wrong = 0, fp = 0, tn = 0, posQ = 0, negQ = 0;
                for (int i = 0; i < nq; i++)
                {
                    int idx = QueryIndex(qs[i]);
                    int best = -1; double bs = double.MinValue;
                    for (int j = 0; j < nr; j++) if ((int)v[i, j].State <= b.Hi && v[i, j].Score > bs) { bs = v[i, j].Score; best = j; }
                    if (idx < nr) { posQ++; if (best < 0) fn++; else if (best == idx) tp++; else wrong++; }
                    else { negQ++; if (best < 0) tn++; else fp++; }
                }
                lines.Add(string.Join(";", "consulta", b.N, tp, fp + wrong, tp + fp + wrong == 0 ? "null" : ((double)tp / (tp + fp + wrong)).ToString("F4", Program.Inv),
                    posQ == 0 ? "null" : ((double)tp / posQ).ToString("F4", Program.Inv), negQ == 0 ? "null" : (1000.0 * fp / negQ).ToString("F2", Program.Inv),
                    "posQ=" + posQ + " negQ=" + negQ + " FN=" + fn + " errada=" + wrong + " FPneg=" + fp + " TN=" + tn));
            }
            // false-positive pairs per query kind and band, to see which classes produce them
            lines.Add("fp_por_tipo;tipo;alta;revisao;abstencao");
            foreach (var kind in qs.Select(Kind).Distinct().OrderBy(x => x, StringComparer.Ordinal))
            {
                int hi = 0, rv = 0, ab = 0;
                for (int i = 0; i < nq; i++)
                {
                    if (Kind(qs[i]) != kind) continue;
                    for (int j = 0; j < nr; j++)
                    {
                        if (truth[i, j]) continue;
                        int s = (int)v[i, j].State;
                        if (s <= 2) hi++; else if (s <= 4) rv++; else if (s == 6) ab++;
                    }
                }
                lines.Add(string.Join(";", "fp_por_tipo", kind, hi, rv, ab));
            }
            return lines;
        }

        private static readonly char[] Underscore = { '_' };
        private static string Kind(string q) { return q.Split(Underscore)[0]; }
        private static int QueryIndex(string q) { return int.Parse(Path.GetFileNameWithoutExtension(q).Split(Underscore)[1], Program.Inv); }

        private static string Row(string folder, string method, bool[,] x, bool[,] truth, List<string> qs, List<string> tags, double secs, long peak)
        {
            int tp = 0, fp = 0, fn = 0, tn = 0;
            var perTag = tags.ToDictionary(t => t, t => 0);
            for (int i = 0; i < x.GetLength(0); i++)
                for (int j = 0; j < x.GetLength(1); j++)
                {
                    if (truth[i, j]) { if (x[i, j]) { tp++; perTag[qs[i].Split('_')[0]]++; } else fn++; }
                    else if (x[i, j]) fp++; else tn++;
                }
            return string.Join(";", folder, method, tp, fp, fn, tn, tp + fp == 0 ? "null" : ((double)tp / (tp + fp)).ToString("F5", Program.Inv),
                ((double)tp / (tp + fn)).ToString("F5", Program.Inv), double.IsNaN(secs) ? "null" : secs.ToString("F2", Program.Inv),
                peak == 0 ? "null" : (peak / (1024 * 1024)).ToString(Program.Inv), string.Join(";", tags.Select(t => perTag[t].ToString(Program.Inv))));
        }

        /// <summary>Paired outcome counts (same pairs, two methods): which positives/negatives each one gets right.</summary>
        private static string Paired(string label, bool[,] a, bool[,] b, bool[,] truth, List<string> qs, List<string> refs)
        {
            int bothHit = 0, onlyA = 0, onlyB = 0, none = 0, fpBoth = 0, fpOnlyA = 0, fpOnlyB = 0;
            var onlyBList = new List<string>(); var onlyAList = new List<string>(); var fpBList = new List<string>();
            for (int i = 0; i < a.GetLength(0); i++)
                for (int j = 0; j < a.GetLength(1); j++)
                {
                    string id = Path.GetFileNameWithoutExtension(qs[i]) + "->" + Path.GetFileNameWithoutExtension(refs[j]);
                    if (truth[i, j])
                    {
                        if (a[i, j] && b[i, j]) bothHit++;
                        else if (a[i, j]) { onlyA++; onlyAList.Add(id); }
                        else if (b[i, j]) { onlyB++; onlyBList.Add(id); }
                        else none++;
                    }
                    else
                    {
                        if (a[i, j] && b[i, j]) fpBoth++;
                        else if (a[i, j]) fpOnlyA++;
                        else if (b[i, j]) { fpOnlyB++; fpBList.Add(id); }
                    }
                }
            return label + ": positivos acertados por ambos " + bothHit + ", só pela referência " + onlyA + ", só pelo Privora " + onlyB + ", por nenhum " + none +
                   "; falsos positivos em ambos " + fpBoth + ", só na referência " + fpOnlyA + ", só no Privora " + fpOnlyB +
                   (onlyAList.Count > 0 ? "\n  perdidos pelo Privora: " + string.Join(", ", onlyAList.Take(60)) : "") +
                   (fpBList.Count > 0 ? "\n  falsos positivos só do Privora: " + string.Join(", ", fpBList.Take(60)) : "");
        }

        /// <summary>Minimal reader for NumPy .npy v1/v2 files holding a 2-D C-ordered bool array.</summary>
        internal static bool[,] ReadNpyBool(string path)
        {
            var b = File.ReadAllBytes(path);
            if (b.Length < 10 || b[0] != 0x93 || b[1] != (byte)'N') throw new InvalidDataException("não é .npy");
            int major = b[6];
            int hlen = major == 1 ? BitConverter.ToUInt16(b, 8) : BitConverter.ToInt32(b, 8);
            int start = major == 1 ? 10 : 12;
            string header = Encoding.ASCII.GetString(b, start, hlen);
            if (!header.Contains("'|b1'") || header.Contains("'fortran_order': True")) throw new InvalidDataException("esperado bool em ordem C: " + header);
            var m = Regex.Match(header, @"'shape':\s*\((\d+),\s*(\d+)\)");
            int rows = int.Parse(m.Groups[1].Value), cols = int.Parse(m.Groups[2].Value);
            int off = start + hlen;
            var res = new bool[rows, cols];
            for (int i = 0; i < rows; i++) for (int j = 0; j < cols; j++) res[i, j] = b[off + i * cols + j] != 0;
            return res;
        }
    }
}
