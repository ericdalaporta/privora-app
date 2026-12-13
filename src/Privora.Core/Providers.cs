using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using Privora.Core.Imaging;

namespace Privora.Core.Providers
{
    // ------------------------------------------------------------------ contracts (ADR-0010)

    public enum ProviderStatus { Available, Disabled, RequiresCredentials, QuotaExhausted, PolicyUnverified, Unsupported, TemporarilyUnavailable, Experimental }
    public enum CostTier { A_LocalFree, B_RecurringFreeQuota, C_PromotionalCredits, D_BillingRisk, E_PaidOnly }
    [Flags] public enum IoKind { None = 0, LocalFile = 1, ImageBytes = 2, ImageUrl = 4, Sha1 = 8, Text = 16, PageUrl = 32, MediaUrl = 64, MatchVerdict = 128 }

    public sealed class ProviderCapability
    {
        public string ProviderId, ProviderVersion, Name;
        public IoKind SupportedInputTypes, SupportedOutputTypes;
        public string AuthenticationRequirements;
        public int MonthlyQuota;              // 0 = none/unknown
        public CostTier Tier;
        public string BillingRisk, DataRetentionPolicy, CommercialUsageStatus, SensitiveContentPolicy;
        public bool RequiresExternalUpload;
        public string OfficialDocumentationUrl, LastVerifiedAt;
        public ProviderStatus OperationalStatus;
        public string StatusReason;
        /// <summary>True only for code that really runs in this build. Never true for a page that is merely opened.</summary>
        public bool ImplementedInThisBuild;
    }

    /// <summary>Image acquisition: yields files the person authorized (A).</summary>
    public interface IImageProvider
    {
        ProviderCapability Capability { get; }
        IEnumerable<string> Enumerate(CancellationToken ct);
    }

    public interface IImageFingerprintExtractor { ImageFingerprint Extract(string path); }
    public interface IGeometricVerifier { GeometricEvidence Verify(SiftFeatures query, SiftFeatures queryMirrored, SiftFeatures reference); }
    public interface IMatchClassifier { MatchVerdict Classify(EngineImage reference, EngineImage candidate); }
    public interface ISimilarityIndex { void Add(int id, Hash256 h); List<KeyValuePair<int, int>> Query(Hash256 h, int maxDistance); int Count { get; } }
    public interface IVisualMatchingEngine { MatchVerdict Compare(string referencePath, string candidatePath); }
    public interface IProviderCapabilityRegistry { IList<ProviderCapability> All { get; } ProviderCapability Find(string id); bool CanRunAutomatically(string id, out string reason); }

    /// <summary>External discovery (B). No implementation ships in this build: network is forbidden by ADR-0001.</summary>
    public interface ICandidateDiscoveryProvider
    {
        ProviderCapability Capability { get; }
        IList<DiscoveredReference> Discover(DiscoveryQuery query, CancellationToken ct);
    }

    public sealed class DiscoveryQuery { public IoKind Kind; public string Value; public string IdempotencyKey; }

    public sealed class DiscoveredReference
    {
        public string PageUrl, MediaUrl, ThumbnailUrl, ProviderId;
        public DateTime FoundUtc;
        public UrlState State = UrlState.Unverified;
    }

    public enum UrlState { Active, Unreachable, AccessRestricted, RemovedAtSource, Deindexed, Unverified, Reappeared }

    // ------------------------------------------------------------------ local implementations (real, tested)

    public sealed class LocalFolderProvider : IImageProvider
    {
        private readonly string _folder; private readonly CompareOptions _opt;
        public LocalFolderProvider(string folder, CompareOptions opt) { _folder = folder; _opt = opt ?? new CompareOptions(); }
        public ProviderCapability Capability { get { return ProviderRegistry.Default.Find("local-folder"); } }
        public IEnumerable<string> Enumerate(CancellationToken ct)
        {
            bool truncated;
            foreach (var f in ImageComparer.ListImages(_folder, _opt, out truncated)) { ct.ThrowIfCancellationRequested(); yield return f; }
        }
    }

    public sealed class LocalVisualEngine : IVisualMatchingEngine, IMatchClassifier
    {
        private readonly EngineOptions _o;
        public LocalVisualEngine(EngineOptions o) { _o = o ?? new EngineOptions(); }
        public MatchVerdict Classify(EngineImage reference, EngineImage candidate) { return VisualEngine.Classify(reference, candidate, _o); }
        public MatchVerdict Compare(string referencePath, string candidatePath)
        {
            return VisualEngine.Classify(EngineImage.Load(referencePath, _o, false), EngineImage.Load(candidatePath, _o, true), _o);
        }
    }

    public sealed class PdqIndexAdapter : ISimilarityIndex
    {
        private readonly PdqMultiIndex _ix = new PdqMultiIndex();
        public void Add(int id, Hash256 h) { _ix.Add(id, h); }
        public List<KeyValuePair<int, int>> Query(Hash256 h, int maxDistance) { return _ix.Query(h, maxDistance); }
        public int Count { get { return _ix.Count; } }
    }

    // ------------------------------------------------------------------ registry

    /// <summary>Declared capabilities with sources (see PROVIDER_MATRIX.md). Status reflects this build, not marketing.</summary>
    public sealed class ProviderRegistry : IProviderCapabilityRegistry
    {
        public static readonly ProviderRegistry Default = new ProviderRegistry();
        private readonly List<ProviderCapability> _all;
        public IList<ProviderCapability> All { get { return _all; } }

        private ProviderRegistry()
        {
            const string D = "2026-12-12";
            _all = new List<ProviderCapability>
            {
                new ProviderCapability { ProviderId = "local-folder", Name = "Pastas autorizadas (local)", ProviderVersion = "1", SupportedInputTypes = IoKind.LocalFile, SupportedOutputTypes = IoKind.LocalFile,
                    AuthenticationRequirements = "Nenhuma", Tier = CostTier.A_LocalFree, BillingRisk = "Nenhum", DataRetentionPolicy = "Nada sai do computador; cache opcional cifrado (DPAPI).",
                    CommercialUsageStatus = "Código próprio", SensitiveContentPolicy = "Processa imagens íntimas autorizadas localmente.", RequiresExternalUpload = false,
                    LastVerifiedAt = D, OperationalStatus = ProviderStatus.Available, ImplementedInThisBuild = true },
                new ProviderCapability { ProviderId = "local-engine", Name = "Motor visual local (SHA, pixels, PDQ, SIFT)", ProviderVersion = VisualEngine.Version, SupportedInputTypes = IoKind.LocalFile, SupportedOutputTypes = IoKind.MatchVerdict,
                    AuthenticationRequirements = "Nenhuma", Tier = CostTier.A_LocalFree, BillingRisk = "Nenhum", DataRetentionPolicy = "Em memória.", CommercialUsageStatus = "Código próprio; PDQ BSD-3 (Meta)",
                    SensitiveContentPolicy = "Sem classificador de conteúdo; não bloqueia nudez adulta.", LastVerifiedAt = D, OperationalStatus = ProviderStatus.Available, ImplementedInThisBuild = true },
                new ProviderCapability { ProviderId = "wikimedia-commons", Name = "Wikimedia Commons API (busca por SHA-1)", ProviderVersion = "MediaWiki Action API", SupportedInputTypes = IoKind.Sha1, SupportedOutputTypes = IoKind.PageUrl | IoKind.MediaUrl,
                    AuthenticationRequirements = "Nenhuma (User-Agent identificável)", Tier = CostTier.A_LocalFree, BillingRisk = "Nenhum", DataRetentionPolicy = "Logs do servidor da Wikimedia; o hash enviado revela qual arquivo a pessoa tem.",
                    CommercialUsageStatus = "API pública; conteúdo sob licenças livres", SensitiveContentPolicy = "Só acha cópias exatas já publicadas no Commons; valor baixo para intimidade.", RequiresExternalUpload = true,
                    OfficialDocumentationUrl = "https://www.mediawiki.org/wiki/API:Allimages", LastVerifiedAt = "2026-12-12 (testado em tools/netprobe)", OperationalStatus = ProviderStatus.PolicyUnverified,
                    StatusReason = "Funciona na ferramenta isolada tools/netprobe (ADR-0011); o app não tem rede (ADR-0001), então não roda aqui." },
                new ProviderCapability { ProviderId = "openverse", Name = "Openverse API", ProviderVersion = "v1", SupportedInputTypes = IoKind.Text, SupportedOutputTypes = IoKind.PageUrl | IoKind.MediaUrl,
                    AuthenticationRequirements = "Anônimo (limites menores) ou OAuth", MonthlyQuota = 0, Tier = CostTier.A_LocalFree, BillingRisk = "Nenhum", DataRetentionPolicy = "Consulta textual; não recebe imagem.",
                    CommercialUsageStatus = "Uso conforme termos", SensitiveContentPolicy = "Busca textual em obras com licença aberta; não faz busca reversa.", RequiresExternalUpload = false,
                    OfficialDocumentationUrl = "https://docs.openverse.org/api/reference/authentication_and_throttling.html", LastVerifiedAt = "2026-12-12 (testado em tools/netprobe)",
                    OperationalStatus = ProviderStatus.Unsupported, StatusReason = "Não aceita imagem como entrada: não resolve descoberta de cópias." },
                new ProviderCapability { ProviderId = "google-cloud-vision-web", Name = "Google Cloud Vision Web Detection", ProviderVersion = "v1", SupportedInputTypes = IoKind.ImageBytes | IoKind.ImageUrl, SupportedOutputTypes = IoKind.PageUrl | IoKind.MediaUrl,
                    AuthenticationRequirements = "Projeto Google Cloud com faturamento e chave/conta de serviço", MonthlyQuota = 1000, Tier = CostTier.D_BillingRisk, BillingRisk = "US$ 3,50 por 1.000 após 1.000/mês; exige faturamento ativo",
                    DataRetentionPolicy = "Processamento externo (ver data-usage)", CommercialUsageStatus = "Permitido sob contrato Cloud", SensitiveContentPolicy = "Não enviar material íntimo.", RequiresExternalUpload = true,
                    OfficialDocumentationUrl = "https://cloud.google.com/vision/pricing", LastVerifiedAt = "2026-12-12 (estudo anterior)", OperationalStatus = ProviderStatus.Disabled,
                    StatusReason = "Tier D: risco de cobrança e exige rede. Sem adaptador: tools/netprobe só simula o pedido." },
                new ProviderCapability { ProviderId = "tineye-api", Name = "TinEye API", Tier = CostTier.E_PaidOnly, SupportedInputTypes = IoKind.ImageBytes | IoKind.ImageUrl, SupportedOutputTypes = IoKind.PageUrl,
                    AuthenticationRequirements = "Chave paga", BillingRisk = "Pacotes pagos", RequiresExternalUpload = true, OfficialDocumentationUrl = "https://services.tineye.com/developers/tineyeapi/",
                    LastVerifiedAt = "2026-12-12 (sandbox oficial testado em tools/netprobe)", OperationalStatus = ProviderStatus.Disabled, StatusReason = "Tier E: somente pago. Adaptador em tools/netprobe testado só no sandbox (resultados fictícios)." },
                new ProviderCapability { ProviderId = "serpapi-google-lens", Name = "SerpApi (Google Lens)", Tier = CostTier.B_RecurringFreeQuota, SupportedInputTypes = IoKind.ImageUrl, SupportedOutputTypes = IoKind.PageUrl,
                    AuthenticationRequirements = "Conta e chave", BillingRisk = "Plano gratuito limitado (valor não verificado nesta sessão)", RequiresExternalUpload = true,
                    CommercialUsageStatus = "Revende resultados de páginas de consumidor do Google; termos do Google proíbem acesso automatizado", SensitiveContentPolicy = "Não enviar material íntimo.",
                    LastVerifiedAt = "não verificado", OperationalStatus = ProviderStatus.PolicyUnverified, StatusReason = "Conformidade com os termos do Google não comprovada; exige URL pública da imagem." },
                new ProviderCapability { ProviderId = "brave-search", Name = "Brave Search API", Tier = CostTier.B_RecurringFreeQuota, SupportedInputTypes = IoKind.Text, SupportedOutputTypes = IoKind.PageUrl,
                    AuthenticationRequirements = "Conta e chave", RequiresExternalUpload = false, LastVerifiedAt = "não verificado", OperationalStatus = ProviderStatus.Unsupported,
                    StatusReason = "Busca por texto; sem busca reversa por imagem documentada." },
                new ProviderCapability { ProviderId = "stopncii", Name = "StopNCII.org", Tier = CostTier.A_LocalFree, SupportedInputTypes = IoKind.None, SupportedOutputTypes = IoKind.None,
                    AuthenticationRequirements = "Uso pela própria pessoa no site", RequiresExternalUpload = false, SensitiveContentPolicy = "Especializado em intimidade adulta; hash gerado no aparelho; parceiros moderam.",
                    OfficialDocumentationUrl = "https://stopncii.org/faq/", LastVerifiedAt = "2026-12-11", OperationalStatus = ProviderStatus.Unsupported,
                    StatusReason = "Sem API pública para terceiros: apenas encaminhamento (o app abre o site)." },
                new ProviderCapability { ProviderId = "google-lens-manual", Name = "Google Lens / Bing / TinEye / Yandex (sites)", Tier = CostTier.A_LocalFree, SupportedInputTypes = IoKind.None, SupportedOutputTypes = IoKind.None,
                    AuthenticationRequirements = "Uso manual no navegador", RequiresExternalUpload = true, LastVerifiedAt = "2026-12-12", OperationalStatus = ProviderStatus.Unsupported,
                    StatusReason = "Fluxo assistido (ADR-0007): abrir a página não é integração nem prova de busca." }
            };
        }

        public ProviderCapability Find(string id) { return _all.FirstOrDefault(p => p.ProviderId == id); }

        /// <summary>Only Tier A/B providers that are implemented, available and do not need an external upload of sensitive data.</summary>
        public bool CanRunAutomatically(string id, out string reason)
        {
            var p = Find(id);
            if (p == null) { reason = "Provedor desconhecido."; return false; }
            if (!p.ImplementedInThisBuild) { reason = "Não implementado nesta versão: " + (p.StatusReason ?? ""); return false; }
            if (p.OperationalStatus != ProviderStatus.Available) { reason = "Estado: " + p.OperationalStatus + ". " + (p.StatusReason ?? ""); return false; }
            if (p.Tier != CostTier.A_LocalFree && p.Tier != CostTier.B_RecurringFreeQuota) { reason = "Tier " + p.Tier + ": execução automática bloqueada."; return false; }
            reason = null; return true;
        }
    }

    // ------------------------------------------------------------------ quota, budget and resilience

    public interface IClock { DateTime UtcNow { get; } }
    public sealed class SystemClock : IClock { public DateTime UtcNow { get { return DateTime.UtcNow; } } }

    public sealed class QuotaPolicy
    {
        public int MonthlyLimit;               // hard limit of units per calendar month (UTC)
        public decimal CostPerUnitAboveFree;   // must stay 0 for automatic use (R$ 0 budget)
        public decimal HardBudget;             // money allowed per month; 0 = nothing
        public int MaxPerMinute;               // rate limit
        public int FailuresToOpenCircuit = 3;
        public TimeSpan CircuitOpenFor = TimeSpan.FromMinutes(5);
    }

    public sealed class QuotaReservation
    {
        public string ProviderId, IdempotencyKey; public int Units; public bool Committed, Released;
    }

    /// <summary>
    /// Atomic usage accounting per provider and month, with reservation before a call, commit/release after, idempotency
    /// keys (the same request is never counted twice), a per-minute rate limit and a circuit breaker. Persisted with DPAPI.
    /// Refuses anything that could cost money: with HardBudget 0 the paid units above the free quota are never reserved.
    /// </summary>
    public sealed class QuotaManager
    {
        private readonly object _gate = new object();
        private readonly IClock _clock;
        private readonly string _file;
        private readonly Dictionary<string, QuotaPolicy> _policies = new Dictionary<string, QuotaPolicy>();
        private readonly Dictionary<string, int> _used = new Dictionary<string, int>();          // key: provider|yyyy-MM
        private readonly Dictionary<string, int> _reserved = new Dictionary<string, int>();
        private readonly HashSet<string> _idempotency = new HashSet<string>();
        private readonly Dictionary<string, Queue<DateTime>> _recent = new Dictionary<string, Queue<DateTime>>();
        private readonly Dictionary<string, int> _failures = new Dictionary<string, int>();
        private readonly Dictionary<string, DateTime> _openUntil = new Dictionary<string, DateTime>();
        private static readonly byte[] Entropy = System.Text.Encoding.ASCII.GetBytes("Privora.Quota.v1");

        public QuotaManager(IClock clock, string file) { _clock = clock ?? new SystemClock(); _file = file; Load(); }

        public void SetPolicy(string providerId, QuotaPolicy p) { lock (_gate) _policies[providerId] = p; }

        private string MonthKey(string id) { return id + "|" + _clock.UtcNow.ToString("yyyy-MM"); }

        public int Used(string id) { lock (_gate) { int v; return _used.TryGetValue(MonthKey(id), out v) ? v : 0; } }
        public int Remaining(string id)
        {
            lock (_gate)
            {
                QuotaPolicy p; if (!_policies.TryGetValue(id, out p)) return 0;
                int r; _reserved.TryGetValue(MonthKey(id), out r);
                return Math.Max(0, p.MonthlyLimit - Used(id) - r);
            }
        }

        public bool TryReserve(string id, int units, string idempotencyKey, out QuotaReservation res, out string reason)
        {
            res = null;
            lock (_gate)
            {
                QuotaPolicy p;
                if (!_policies.TryGetValue(id, out p)) { reason = "Sem política de cota: bloqueado."; return false; }
                if (idempotencyKey != null && _idempotency.Contains(id + "|" + idempotencyKey)) { reason = "Pedido repetido (idempotência): não executado de novo."; return false; }
                DateTime until;
                if (_openUntil.TryGetValue(id, out until) && until > _clock.UtcNow) { reason = "Circuito aberto após falhas seguidas."; return false; }
                if (p.CostPerUnitAboveFree > 0 && p.HardBudget <= 0 && units > Remaining(id)) { reason = "Cota gratuita esgotada; orçamento R$ 0 impede cobrança."; return false; }
                if (units > Remaining(id)) { reason = "Cota mensal esgotada."; return false; }
                Queue<DateTime> q;
                if (!_recent.TryGetValue(id, out q)) { q = new Queue<DateTime>(); _recent[id] = q; }
                while (q.Count > 0 && (_clock.UtcNow - q.Peek()).TotalSeconds >= 60) q.Dequeue();
                if (p.MaxPerMinute > 0 && q.Count + units > p.MaxPerMinute) { reason = "Limite por minuto atingido."; return false; }
                for (int i = 0; i < units; i++) q.Enqueue(_clock.UtcNow);
                string mk = MonthKey(id);
                int r; _reserved.TryGetValue(mk, out r); _reserved[mk] = r + units;
                res = new QuotaReservation { ProviderId = id, Units = units, IdempotencyKey = idempotencyKey };
                reason = null;
                return true;
            }
        }

        public void Commit(QuotaReservation res, bool success)
        {
            lock (_gate)
            {
                if (res.Committed || res.Released) return;
                string mk = MonthKey(res.ProviderId);
                _reserved[mk] = Math.Max(0, _reserved[mk] - res.Units);
                int u; _used.TryGetValue(mk, out u); _used[mk] = u + res.Units; // a call that reached the provider counts, even if it failed
                if (res.IdempotencyKey != null && success) _idempotency.Add(res.ProviderId + "|" + res.IdempotencyKey);
                res.Committed = true;
                RecordOutcome(res.ProviderId, success);
                Save();
            }
        }

        public void Release(QuotaReservation res)
        {
            lock (_gate)
            {
                if (res.Committed || res.Released) return;
                string mk = MonthKey(res.ProviderId);
                _reserved[mk] = Math.Max(0, _reserved[mk] - res.Units);
                res.Released = true;
            }
        }

        private void RecordOutcome(string id, bool success)
        {
            QuotaPolicy p; _policies.TryGetValue(id, out p);
            if (success) { _failures[id] = 0; return; }
            int f; _failures.TryGetValue(id, out f); _failures[id] = ++f;
            if (p != null && f >= p.FailuresToOpenCircuit) { _openUntil[id] = _clock.UtcNow + p.CircuitOpenFor; _failures[id] = 0; }
        }

        /// <summary>Exponential backoff with full jitter, capped; attempt starts at 0.</summary>
        public static TimeSpan Backoff(int attempt, TimeSpan baseDelay, TimeSpan cap, Random rnd)
        {
            double max = Math.Min(cap.TotalMilliseconds, baseDelay.TotalMilliseconds * Math.Pow(2, Math.Min(attempt, 20)));
            return TimeSpan.FromMilliseconds(rnd.NextDouble() * max);
        }

        private void Load()
        {
            if (_file == null || !File.Exists(_file)) return;
            try
            {
                var plain = ProtectedData.Unprotect(File.ReadAllBytes(_file), Entropy, DataProtectionScope.CurrentUser);
                using (var br = new BinaryReader(new MemoryStream(plain)))
                {
                    int n = br.ReadInt32();
                    for (int i = 0; i < n; i++) { string k = br.ReadString(); _used[k] = br.ReadInt32(); }
                    n = br.ReadInt32();
                    for (int i = 0; i < n; i++) _idempotency.Add(br.ReadString());
                }
            }
            catch (Exception) { /* unreadable: start from zero is unsafe for money, but this build never spends; documented */ }
        }

        private void Save()
        {
            if (_file == null) return;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(_used.Count); foreach (var kv in _used) { bw.Write(kv.Key); bw.Write(kv.Value); }
                bw.Write(_idempotency.Count); foreach (var k in _idempotency) bw.Write(k);
                bw.Flush();
                var enc = ProtectedData.Protect(ms.ToArray(), Entropy, DataProtectionScope.CurrentUser);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_file)));
                string tmp = _file + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllBytes(tmp, enc);
                if (File.Exists(_file)) File.Replace(tmp, _file, null); else File.Move(tmp, _file);
            }
        }
    }

    // ------------------------------------------------------------------ URLs and evidence

    public static class UrlTools
    {
        /// <summary>Comparison key: lower-case scheme and host, default port removed, fragment removed. Path and query kept as they are (signed URLs).</summary>
        public static string Normalize(string url)
        {
            Uri u;
            if (!Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out u)) return null;
            if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) return null;
            string port = u.IsDefaultPort ? "" : ":" + u.Port;
            return u.Scheme.ToLowerInvariant() + "://" + u.Host.ToLowerInvariant() + port + u.AbsolutePath + u.Query;
        }

        /// <summary>Deduplicates occurrences by normalized page URL, keeping distinct pages that show the same image.</summary>
        public static List<DiscoveredReference> Dedupe(IEnumerable<DiscoveredReference> refs)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var res = new List<DiscoveredReference>();
            foreach (var r in refs)
            {
                string key = Normalize(r.PageUrl) ?? ("raw:" + r.PageUrl);
                if (seen.Add(key)) res.Add(r);
            }
            return res;
        }
    }
}
