using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using Privora.Core.Imaging;
using Privora.Core.Providers;

namespace Privora.Core
{
    // Phase A protection flow (ADR-0008, ADR-0013): the person gives a name to identify the case locally and at least one
    // reference photo of their own (intimate adult content accepted, no category blocking). Privora looks for copies of
    // those pictures in folders the person chooses. Nothing leaves the computer; nothing is saved until "Criar caso".

    /// <summary>Who the case protects. The name only identifies the case on this computer; it is never searched for.</summary>
    [DataContract]
    public sealed class ProtectionProfile
    {
        [DataMember(Order = 1)] public string Name { get; set; }
        [DataMember(Order = 2)] public string Username { get; set; }
        [DataMember(Order = 3)] public string ProfileUrl { get; set; }
        [DataMember(Order = 4)] public string Details { get; set; }
        [DataMember(Order = 5)] public List<EvidenceRef> References { get; set; }
        [DataMember(Order = 6)] public bool StrictMode { get; set; }

        public ProtectionProfile() { Name = ""; Username = ""; ProfileUrl = ""; Details = ""; References = new List<EvidenceRef>(); }

        public void Normalize()
        {
            if (Name == null) Name = "";
            if (Username == null) Username = "";
            if (ProfileUrl == null) ProfileUrl = "";
            if (Details == null) Details = "";
            if (References == null) References = new List<EvidenceRef>();
            References.RemoveAll(r => r == null);
        }
    }

    /// <summary>Declared: typed by the person. CheckedByPerson: the person says they opened it and saw this picture. Privora never checks pages itself.</summary>
    public enum UrlKind { Declared = 0, CheckedByPerson = 1 }

    [DataContract]
    public sealed class SourceUrl
    {
        [DataMember(Order = 1)] public string Url { get; set; }
        [DataMember(Order = 2)] public UrlKind Kind { get; set; }
        [DataMember(Order = 3)] public DateTime AddedUtc { get; set; }
        public SourceUrl() { Url = ""; AddedUtc = DateTime.UtcNow; }
    }

    /// <summary>A copy found on this computer and confirmed by the person ("é esta foto"). Similarity alone never confirms.</summary>
    [DataContract]
    public sealed class MatchRecord
    {
        [DataMember(Order = 1)] public string Id { get; set; }
        [DataMember(Order = 2)] public string FileName { get; set; }
        [DataMember(Order = 3)] public string FullPath { get; set; }
        [DataMember(Order = 4)] public long SizeBytes { get; set; }
        [DataMember(Order = 5)] public string Sha256 { get; set; }
        [DataMember(Order = 6)] public string State { get; set; }
        [DataMember(Order = 7)] public string Method { get; set; }
        [DataMember(Order = 8)] public bool NeedsReview { get; set; }
        [DataMember(Order = 9)] public bool Confirmed { get; set; }
        [DataMember(Order = 10)] public DateTime? ConfirmedUtc { get; set; }
        [DataMember(Order = 11)] public int ReferenceIndex { get; set; }
        [DataMember(Order = 12)] public List<SourceUrl> Sources { get; set; }
        [DataMember(Order = 13)] public string AlgorithmVersion { get; set; }

        public MatchRecord() { Id = Ids.New(); FileName = ""; FullPath = ""; Sha256 = ""; State = ""; Method = ""; AlgorithmVersion = ""; Sources = new List<SourceUrl>(); }

        public void Normalize()
        {
            if (string.IsNullOrEmpty(Id)) Id = Ids.New();
            if (Sources == null) Sources = new List<SourceUrl>();
            Sources.RemoveAll(s => s == null || string.IsNullOrWhiteSpace(s.Url));
            if (FileName == null) FileName = "";
            if (FullPath == null) FullPath = "";
            if (Sha256 == null) Sha256 = "";
        }

        /// <summary>Adds an address typed by the person. Returns null when added, or a plain-language reason.</summary>
        public string AddUrl(string url, UrlKind kind)
        {
            string key = UrlTools.Normalize(url);
            if (key == null) return "Endereço inválido. Use um link completo que comece com http:// ou https://.";
            var existing = Sources.FirstOrDefault(s => UrlTools.Normalize(s.Url) == key);
            if (existing != null)
            {
                if (kind == UrlKind.CheckedByPerson) existing.Kind = UrlKind.CheckedByPerson;
                return null; // same page already listed: kept once
            }
            Sources.Add(new SourceUrl { Url = url.Trim(), Kind = kind });
            return null;
        }
    }

    /// <summary>Everything typed in the protection flow before the case exists. Held only in memory.</summary>
    public sealed class ProtectionDraft
    {
        public const int NameMax = 120;
        public bool AdultConfirmed;
        public string Name = "", Username = "", ProfileUrl = "", Details = "";
        public readonly List<string> References = new List<string>();
        public bool StrictMode;

        /// <summary>Checks the required fields (adult confirmation, name, at least one readable reference picture).
        /// Returns plain-language problems; empty when valid. Reference files are decoded, never copied.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            if (!AdultConfirmed) errors.Add("Confirme que a pessoa da foto tinha 18 anos ou mais. Se não, use os canais de ajuda indicados.");
            string n = (Name ?? "").Trim();
            if (n.Length == 0) errors.Add("Informe um nome para o caso. Pode ser o nome artístico.");
            else if (n.Length > NameMax) errors.Add("O nome tem " + n.Length + " caracteres. O limite é " + NameMax + ".");
            string p = (ProfileUrl ?? "").Trim();
            if (p.Length > 0 && UrlTools.Normalize(p) == null) errors.Add("O link do perfil não é um endereço completo (http:// ou https://). Corrija ou deixe em branco.");
            int valid = 0;
            foreach (var r in References)
            {
                string why = ReferenceProblem(r);
                if (why == null) valid++;
                else errors.Add(why);
            }
            if (valid == 0 && References.Count == 0) errors.Add("Escolha pelo menos uma foto de referência sua.");
            else if (valid == 0) errors.Add("Nenhuma foto de referência pôde ser lida. Escolha outra imagem.");
            return errors;
        }

        public IEnumerable<string> ValidReferences() { return References.Where(r => ReferenceProblem(r) == null); }

        /// <summary>Null when the file exists, has an image format the app reads and decodes; otherwise a message with the file name only.</summary>
        public static string ReferenceProblem(string path)
        {
            string name = Path.GetFileName(path ?? "");
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return "A foto de referência \"" + name + "\" não foi encontrada.";
            if (!ImageLoader.IsSupported(path)) return "\"" + name + "\" não é um tipo de imagem que o Privora lê.";
            var fp = ImageLoader.Fingerprint(path);
            if (fp.Error != null) return "\"" + name + "\" não pôde ser lida como imagem: " + fp.Error;
            return null;
        }
    }

    public sealed class ProtectionCandidate
    {
        public ReferenceHit Hit;
        public int ReferenceIndex;
    }

    public sealed class ProtectionReport
    {
        public readonly List<ProtectionCandidate> Candidates = new List<ProtectionCandidate>();
        public readonly List<ImageFingerprint> Undecided = new List<ImageFingerprint>();
        public readonly List<ImageFingerprint> Failures = new List<ImageFingerprint>();
        public int FilesScanned, ReferencesUsed;
        public bool Truncated, AnyReferenceLowInformation;
        public string AlgorithmVersion;
        public float BlockAgreement;
    }

    public static class ProtectionService
    {
        public static EngineOptions Options(bool strict)
        {
            var o = new EngineOptions();
            if (strict) o.Verify.MinBlockAgreement = VerifyOptions.StrictBlockAgreement;
            return o;
        }

        /// <summary>Runs the reference search for every valid reference over the same files and keeps, per file, the closest verdict.</summary>
        public static ProtectionReport Search(IList<string> references, IList<string> files, bool strict, CancellationToken ct, IProgress<int[]> progress)
        {
            var o = Options(strict);
            var rep = new ProtectionReport { AlgorithmVersion = VisualEngine.Version, BlockAgreement = o.Verify.MinBlockAgreement, ReferencesUsed = references.Count };
            var best = new Dictionary<string, ProtectionCandidate>(StringComparer.OrdinalIgnoreCase);
            var undecided = new Dictionary<string, ImageFingerprint>(StringComparer.OrdinalIgnoreCase);
            var failures = new Dictionary<string, ImageFingerprint>(StringComparer.OrdinalIgnoreCase);
            var refSet = new HashSet<string>(references.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
            var candidates = files.Where(f => !refSet.Contains(Path.GetFullPath(f))).ToList();
            for (int i = 0; i < references.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                int ri = i;
                var p = progress == null ? null : new Progress<int[]>(x => progress.Report(new[] { ri * x[1] + x[0], references.Count * Math.Max(1, x[1]) }));
                var r = ReferenceSearch.Run(references[i], candidates, o, ct, p, Math.Max(1, Environment.ProcessorCount - 1));
                rep.FilesScanned = candidates.Count; // folder files only; the engine report also counts the reference
                rep.AnyReferenceLowInformation |= r.ReferenceLowInformation;
                foreach (var h in r.Hits)
                {
                    ProtectionCandidate cur;
                    if (!best.TryGetValue(h.Image.Path, out cur) || ReferenceSearch.CompareHits(h, cur.Hit) < 0)
                        best[h.Image.Path] = new ProtectionCandidate { Hit = h, ReferenceIndex = i };
                }
                foreach (var u in r.Undecided) undecided[u.Image.Path] = u.Image;
                foreach (var f in r.Failures) failures[f.Path] = f;
            }
            rep.Candidates.AddRange(best.Values.OrderBy(c => c.Hit, Comparer<ReferenceHit>.Create(ReferenceSearch.CompareHits)));
            rep.Undecided.AddRange(undecided.Where(kv => !best.ContainsKey(kv.Key)).Select(kv => kv.Value));
            rep.Failures.AddRange(failures.Values);
            return rep;
        }

        public static MatchRecord ToRecord(ProtectionCandidate c)
        {
            var fi = new FileInfo(c.Hit.Image.Path);
            return new MatchRecord
            {
                FileName = fi.Name,
                FullPath = fi.FullName,
                SizeBytes = fi.Exists ? fi.Length : c.Hit.Image.SizeBytes,
                Sha256 = fi.Exists ? EvidenceService.Sha256OfFile(fi.FullName) : "",
                State = c.Hit.Verdict.State.ToString(),
                Method = c.Hit.Verdict.Method,
                NeedsReview = c.Hit.Verdict.NeedsReview,
                ReferenceIndex = c.ReferenceIndex,
                AlgorithmVersion = VisualEngine.Version
            };
        }

        /// <summary>Builds the case. Only matches the person confirmed are kept; the reference photos are kept by reference (never copied).</summary>
        public static Incident CreateIncident(ProtectionDraft d, IEnumerable<MatchRecord> matches)
        {
            var errors = d.Validate();
            if (errors.Count > 0) throw new InvalidOperationException(errors[0]);
            var inc = new Incident
            {
                Title = "Proteção de foto: " + d.Name.Trim(),
                Type = IncidentType.IntimateImageNonConsensual,
                Description = "Caso criado pelo fluxo de proteção. Cópias encontradas só em pastas deste computador e conferidas pela pessoa."
            };
            inc.Protection = new ProtectionProfile
            {
                Name = d.Name.Trim(), Username = (d.Username ?? "").Trim(), ProfileUrl = (d.ProfileUrl ?? "").Trim(), Details = (d.Details ?? "").Trim(),
                StrictMode = d.StrictMode
            };
            foreach (var r in d.ValidReferences()) inc.Protection.References.Add(EvidenceService.Register(r, "Foto de referência"));
            foreach (var m in matches.Where(x => x.Confirmed))
            {
                inc.Matches.Add(m);
                foreach (var s in m.Sources)
                    if (!inc.Links.Any(l => UrlTools.Normalize(l) == UrlTools.Normalize(s.Url))) inc.Links.Add(s.Url);
            }
            inc.Timeline.Add(new TimelineEntry { Kind = TimelineKind.Note, Text = inc.Matches.Count + " cópia(s) confirmada(s) pela pessoa no fluxo de proteção." });
            return inc;
        }
    }

    /// <summary>Same picture (same SHA-256 of the file bytes) found in several places: one group, every origin kept.</summary>
    public sealed class MatchGroupView
    {
        public string Sha256;
        public long SizeBytes;
        public readonly List<MatchRecord> Files = new List<MatchRecord>();
        public readonly List<SourceUrl> Urls = new List<SourceUrl>();
    }

    public static class ProtectionDossier
    {
        public static List<MatchGroupView> Groups(IEnumerable<MatchRecord> matches)
        {
            var res = new List<MatchGroupView>();
            foreach (var m in matches)
            {
                string key = string.IsNullOrEmpty(m.Sha256) ? "id:" + m.Id : m.Sha256;
                var g = res.FirstOrDefault(x => (string.IsNullOrEmpty(x.Sha256) ? "id:" + x.Files[0].Id : x.Sha256) == key);
                if (g == null) { g = new MatchGroupView { Sha256 = m.Sha256, SizeBytes = m.SizeBytes }; res.Add(g); }
                g.Files.Add(m);
                foreach (var s in m.Sources)
                {
                    var same = g.Urls.FirstOrDefault(u => UrlTools.Normalize(u.Url) == UrlTools.Normalize(s.Url));
                    if (same == null) g.Urls.Add(new SourceUrl { Url = s.Url, Kind = s.Kind, AddedUtc = s.AddedUtc });
                    else if (s.Kind == UrlKind.CheckedByPerson) same.Kind = UrlKind.CheckedByPerson;
                }
            }
            return res;
        }

        public static string KindLabel(UrlKind k)
        {
            return k == UrlKind.CheckedByPerson ? "conferido pela pessoa (abriu o link e viu a imagem)" : "informado pela pessoa, não conferido";
        }

        /// <summary>
        /// HTML for a lawyer with confirmed copies only. Never embeds pictures or absolute paths. The person's name,
        /// username, profile link and file names appear only when includeIdentity is true.
        /// </summary>
        public static string Html(Incident inc, bool includeIdentity, DateTime generatedLocal)
        {
            var confirmed = inc.Matches.Where(m => m.Confirmed).ToList();
            var groups = Groups(confirmed);
            var sb = new StringBuilder();
            Func<string, string> E = ReportExporter.E;
            sb.Append("<!DOCTYPE html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\"><title>Dossiê de cópias confirmadas</title>");
            sb.Append("<style>body{font-family:Segoe UI,Arial,sans-serif;max-width:860px;margin:32px auto;color:#1d2433;line-height:1.5}h1{font-size:24px}h2{font-size:18px;margin-top:28px}td,th{border:1px solid #c9ced8;padding:6px 8px;text-align:left;vertical-align:top}table{border-collapse:collapse;width:100%}.n{color:#5a6273;font-size:13px}</style></head><body>");
            sb.Append("<h1>Dossiê de cópias confirmadas</h1>");
            sb.Append("<p class=\"n\">Gerado pelo Privora em ").Append(E(generatedLocal.ToString("dd/MM/yyyy HH:mm"))).Append(". Sem imagens e sem caminhos de arquivo. ");
            sb.Append("Semelhança visual não é prova automática: cada item abaixo foi conferido pela pessoa (\"é esta foto\").</p>");
            if (includeIdentity && inc.Protection != null)
            {
                sb.Append("<h2>Identificação informada</h2><p>Nome: ").Append(E(inc.Protection.Name)).Append("</p>");
                if (inc.Protection.Username.Length > 0) sb.Append("<p>Usuário: ").Append(E(inc.Protection.Username)).Append("</p>");
                if (inc.Protection.ProfileUrl.Length > 0) sb.Append("<p>Perfil: ").Append(E(inc.Protection.ProfileUrl)).Append("</p>");
            }
            else sb.Append("<p class=\"n\">Nome e dados de perfil omitidos por padrão.</p>");
            sb.Append("<h2>Cópias confirmadas (").Append(confirmed.Count).Append(" arquivo(s), ").Append(groups.Count).Append(" imagem(ns) distinta(s))</h2>");
            if (groups.Count == 0) sb.Append("<p>Nenhuma cópia confirmada neste caso.</p>");
            int gi = 0;
            foreach (var g in groups)
            {
                gi++;
                sb.Append("<h2>Imagem ").Append(gi).Append("</h2><table><tr><th>SHA-256</th><td>").Append(E(g.Sha256)).Append("</td></tr>");
                sb.Append("<tr><th>Tamanho</th><td>").Append(g.SizeBytes).Append(" bytes</td></tr>");
                sb.Append("<tr><th>Origens no computador</th><td>").Append(g.Files.Count).Append(" arquivo(s)");
                if (includeIdentity) sb.Append(": ").Append(E(string.Join(", ", g.Files.Select(f => f.FileName))));
                sb.Append("</td></tr><tr><th>Análise</th><td>").Append(E(string.Join("; ", g.Files.Select(f => f.State + " (" + f.Method + ")").Distinct())));
                sb.Append("</td></tr><tr><th>Endereços</th><td>");
                if (g.Urls.Count == 0) sb.Append("Nenhum endereço informado.");
                foreach (var u in g.Urls) sb.Append(E(u.Url)).Append(" — ").Append(E(KindLabel(u.Kind))).Append("<br>");
                sb.Append("</td></tr></table>");
            }
            sb.Append("<p class=\"n\">O Privora não acessa sites: os endereços foram informados pela pessoa. Confira o SHA-256 do arquivo original para comprovar que é o mesmo.</p>");
            sb.Append("</body></html>");
            return sb.ToString();
        }
    }
}
