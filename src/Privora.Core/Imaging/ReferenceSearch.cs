using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Privora.Core.Imaging
{
    /// <summary>One file of the folder compared with the reference photo.</summary>
    public sealed class ReferenceHit
    {
        public ImageFingerprint Image;
        public MatchVerdict Verdict;
    }

    public sealed class ReferenceSearchReport
    {
        public ImageFingerprint Reference;
        /// <summary>The reference has too little detail for PDQ and for SIFT: only exact copies can be confirmed.</summary>
        public bool ReferenceLowInformation;
        public int ReferenceKeypoints;
        public int FilesScanned;
        public bool Truncated;
        /// <summary>Copies (exact, high, probable or partial), best first.</summary>
        public List<ReferenceHit> Hits = new List<ReferenceHit>();
        /// <summary>Files the engine could not decide on (too little visual information). Never reported as "not a copy".</summary>
        public List<ReferenceHit> Undecided = new List<ReferenceHit>();
        public int Rejected;
        public List<ImageFingerprint> Failures = new List<ImageFingerprint>();
        public TimeSpan Elapsed;
        public string AlgorithmVersion = VisualEngine.Version;
    }

    /// <summary>
    /// "Nas minhas pastas" with a reference photo: every file is compared with the reference by the full engine
    /// (SHA, pixels, PDQ and, when needed, SIFT with geometric and photometric verification). Local only; nothing is
    /// stored. Features of each candidate are discarded right after its comparison, so memory does not grow with the folder.
    /// </summary>
    public static class ReferenceSearch
    {
        public const int MinKeypointsForDeep = 12;

        public static ReferenceSearchReport Run(string referencePath, IList<string> files, EngineOptions o, CancellationToken ct, IProgress<int[]> progress, int threads)
        {
            var report = new ReferenceSearchReport();
            var reference = EngineImage.Load(referencePath, o, false);
            report.Reference = reference.Fp;
            if (reference.Fp.Error != null)
            {
                report.Failures.Add(reference.Fp);
                return report;
            }
            report.ReferenceKeypoints = reference.Sift != null ? reference.Sift.Count : 0;
            bool pdqWeak = reference.Fp.PdqQuality < o.Pdq.MinPdqQuality;
            report.ReferenceLowInformation = pdqWeak && (!o.Deep || report.ReferenceKeypoints < MinKeypointsForDeep);

            var candidates = files.Where(f => !string.Equals(System.IO.Path.GetFullPath(f), System.IO.Path.GetFullPath(referencePath), StringComparison.OrdinalIgnoreCase)).ToList();
            var results = new ReferenceHit[candidates.Count];
            int done = 0;
            var po = new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = Math.Max(1, threads) };
            Parallel.For(0, candidates.Count, po, i =>
            {
                ct.ThrowIfCancellationRequested();
                var c = EngineImage.Load(candidates[i], o, true);
                results[i] = new ReferenceHit { Image = c.Fp, Verdict = VisualEngine.Classify(reference, c, o) };
                int d = Interlocked.Increment(ref done);
                if (progress != null && (d % 2 == 0 || d == candidates.Count)) progress.Report(new[] { d, candidates.Count });
            });
            ct.ThrowIfCancellationRequested();

            report.FilesScanned = candidates.Count + 1;
            foreach (var r in results)
            {
                if (r.Image.Error != null) report.Failures.Add(r.Image);
                else if (r.Verdict.IsCopy) report.Hits.Add(r);
                else if (r.Verdict.State == MatchState.InsufficientInformation) report.Undecided.Add(r);
                else report.Rejected++;
            }
            report.Hits.Sort(CompareHits);
            return report;
        }

        /// <summary>
        /// Order shown to the person: stronger state first; inside a state, the version closest to the original (fewer
        /// alterations, smaller PDQ distance) before heavily edited ones. The engine verdicts themselves are unchanged.
        /// </summary>
        public static int CompareHits(ReferenceHit x, ReferenceHit y)
        {
            int c = x.Verdict.State.CompareTo(y.Verdict.State);
            if (c != 0) return c;
            c = x.Verdict.Transforms.Count.CompareTo(y.Verdict.Transforms.Count);
            if (c != 0) return c;
            int dx = x.Verdict.PdqDistance < 0 ? 999 : x.Verdict.PdqDistance, dy = y.Verdict.PdqDistance < 0 ? 999 : y.Verdict.PdqDistance;
            c = dx.CompareTo(dy);
            if (c != 0) return c;
            int ix = x.Verdict.Geometry != null ? x.Verdict.Geometry.Inliers : 0, iy = y.Verdict.Geometry != null ? y.Verdict.Geometry.Inliers : 0;
            c = iy.CompareTo(ix);
            return c != 0 ? c : string.Compare(x.Image.Path, y.Image.Path, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Plain-language text for the engine states, shown in the app next to each result.</summary>
    public static class VerdictText
    {
        public static string Title(MatchState s)
        {
            switch (s)
            {
                case MatchState.ExactBinaryMatch: return "Cópia idêntica";
                case MatchState.ExactVisualMatch: return "Mesma imagem, arquivo diferente";
                case MatchState.HighConfidenceCopy: return "Cópia quase certa";
                case MatchState.ProbableModifiedCopy: return "Provável cópia alterada";
                case MatchState.PossiblePartialCopy: return "Possível cópia de uma parte";
                case MatchState.SemanticallySimilar: return "Só parecida";
                case MatchState.InsufficientInformation: return "Não dá para decidir";
                default: return "Não é cópia";
            }
        }

        public static string Explain(MatchState s)
        {
            switch (s)
            {
                case MatchState.ExactBinaryMatch: return "O arquivo é exatamente igual ao da referência.";
                case MatchState.ExactVisualMatch: return "Os pixels são os mesmos; só mudaram dados do arquivo (nome, metadados ou formato).";
                case MatchState.HighConfidenceCopy: return "É a mesma foto, talvez com mudanças de tamanho, compressão, giro, espelho ou recorte leve.";
                case MatchState.ProbableModifiedCopy: return "Grande parte da foto foi reaproveitada, com alterações. Confira com os próprios olhos.";
                case MatchState.PossiblePartialCopy: return "Um pedaço da foto aparece nesta imagem (recorte, montagem ou parte coberta). Confira com os próprios olhos.";
                case MatchState.InsufficientInformation: return "Há pouco detalhe visual (cor lisa, imagem muito pequena ou recorte mínimo) para decidir.";
                default: return "Não encontramos partes da foto de referência nesta imagem.";
            }
        }

        /// <summary>Severity for colouring: 0 strong (exact/high), 1 needs review, 2 neutral.</summary>
        public static int Level(MatchState s)
        {
            if (s <= MatchState.HighConfidenceCopy) return 0;
            if (s <= MatchState.PossiblePartialCopy) return 1;
            return 2;
        }

        public static string Transforms(MatchVerdict v)
        {
            if (v.Transforms.Count == 0) return "";
            // the engine writes numbers with a dot (also used by the CLI and the benchmark); the app shows Brazilian notation
            var parts = v.Transforms.Select(t => t.StartsWith("escala ") ? "mudança de tamanho (fator " + t.Substring(7).Replace('.', ',') + ")" : t);
            return "Alterações prováveis: " + string.Join(", ", parts) + ".";
        }

        public const string Caveat = "O Privora compara imagens; não reconhece pessoas. Duas fotos seguidas da mesma sessão ou dois quadros vizinhos de um vídeo podem aparecer como cópia, porque são quase iguais.";
    }
}
