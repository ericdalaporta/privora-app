using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Privora.NetProbe;

namespace Privora.VisionHelper
{
    internal enum HitKind { Page, File }
    /// <summary>Ascending strength: a merged URL keeps the strongest evidence.</summary>
    internal enum MatchKind { Partial, EmbedsSameFile, Full, Exact }
    internal enum SourceState { NotSelected, Unavailable, BlockedStrict, Refused, Cancelled, Found, NoMatches, QuotaExceeded, NetworkFailure, ProviderError, BudgetBlocked, LocalFailure, TimedOut }

    internal sealed class SourceHit
    {
        public string SourceId = "", SourceName = "", Url = "", Title = "", Evidence = "";
        public HitKind Kind;
        public MatchKind Match;
    }

    internal sealed class SourceResult
    {
        public string SourceId = "", SourceName = "", Detail = "";
        public SourceState State;
        public List<SourceHit> Hits = new List<SourceHit>();
        public long Ms;
    }

    internal sealed class SearchRequest
    {
        public byte[] Image;
        /// <summary>Shown locally only; never sent to any source.</summary>
        public string FileName = "";
        public bool PublicAuthorized;
        public bool StrictZeroCost = true;
        public bool VisionBillingAccepted;
    }

    internal sealed class MergedHit
    {
        public string Url = "", Title = "", Kinds = "";
        public List<string> Sources = new List<string>();
        public List<string> Evidence = new List<string>();
        public MatchKind Best;
    }

    internal sealed class MultiOutcome
    {
        public List<SourceResult> Sources = new List<SourceResult>();
        public List<MergedHit> Hits = new List<MergedHit>();
    }

    /// <summary>One independent search source. Precheck never uses the network; Search runs only after confirmation.</summary>
    internal interface ISearchSource
    {
        string Id { get; }
        string Name { get; }
        string Destination { get; }
        string DataSent { get; }
        bool MayCharge { get; }
        /// <summary>null when the source can run; otherwise a result (Unavailable/Refused) that explains how to fix it.</summary>
        SourceResult Precheck(SearchRequest r);
        SourceResult Search(SearchRequest r);
    }

    internal static class HitMerger
    {
        public static string Normalize(string url)
        {
            Uri u;
            if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out u)) return (url ?? "").Trim();
            var b = new UriBuilder(u) { Fragment = "", Scheme = u.Scheme.ToLowerInvariant(), Host = u.Host.ToLowerInvariant() };
            if (u.IsDefaultPort) b.Port = -1;
            return b.Uri.AbsoluteUri;
        }

        public static string MatchLabel(MatchKind m)
        {
            switch (m)
            {
                case MatchKind.Exact: return "cópia exata (SHA-1)";
                case MatchKind.Full: return "integral";
                case MatchKind.EmbedsSameFile: return "usa o mesmo arquivo";
                default: return "parcial";
            }
        }

        public static List<MergedHit> Merge(IEnumerable<SourceHit> hits)
        {
            var map = new Dictionary<string, MergedHit>();
            var kinds = new Dictionary<string, HashSet<HitKind>>();
            var order = new List<string>();
            foreach (var h in hits)
            {
                string k = Normalize(h.Url);
                MergedHit m;
                if (!map.TryGetValue(k, out m))
                {
                    m = new MergedHit { Url = k, Best = h.Match };
                    map[k] = m; kinds[k] = new HashSet<HitKind>(); order.Add(k);
                }
                if (m.Title == "" && !string.IsNullOrEmpty(h.Title)) m.Title = h.Title;
                if (!m.Sources.Contains(h.SourceName)) m.Sources.Add(h.SourceName);
                if (!string.IsNullOrEmpty(h.Evidence) && !m.Evidence.Contains(h.Evidence)) m.Evidence.Add(h.Evidence);
                if (h.Match > m.Best) m.Best = h.Match;
                kinds[k].Add(h.Kind);
            }
            foreach (var k in order)
                map[k].Kinds = kinds[k].Count == 2 ? "Página e arquivo" : kinds[k].Contains(HitKind.Page) ? "Página" : "Arquivo";
            // strongest evidence first, then pages before files, stable otherwise
            return order.Select((k, i) => new { m = map[k], i }).OrderByDescending(x => x.m.Best).ThenBy(x => x.m.Kinds == "Arquivo" ? 1 : 0).ThenBy(x => x.i).Select(x => x.m).ToList();
        }
    }

    /// <summary>
    /// Orchestrator: precheck (offline) -> strict R$0 gate -> ONE confirmation listing destinations and data -> one thread per
    /// runnable source with a shared deadline. No automatic retry; a failed or late source never removes other results.
    /// </summary>
    internal static class MultiSearch
    {
        public static List<ISearchSource> DefaultSources()
        {
            return new List<ISearchSource>
            {
                new VisionSource(),
                new WikiRepoSource("commons", "Wikimedia Commons", "commons.wikimedia.org", true),
                new WikiRepoSource("ptwiki", "Wikipédia PT (acervo local)", "pt.wikipedia.org", false),
                new WikiRepoSource("enwiki", "Wikipédia EN (acervo local)", "en.wikipedia.org", false)
            };
        }

        public static string ConfirmationText(SearchRequest r, IList<ISearchSource> runnable)
        {
            var sb = new StringBuilder("Confirme o envio para estas fontes:\n\n");
            foreach (var s in runnable) sb.Append("• " + s.Name + " (" + s.Destination + "): " + s.DataSent + "\n");
            sb.Append("\nO nome do arquivo não é enviado a nenhuma fonte. Nada é publicado e nada fica gravado pelo Privora.");
            sb.Append("\n\nEsses serviços podem processar dados fora do Brasil (transferência internacional de dados).");
            if (runnable.Any(s => s.Id == "vision")) sb.Append(" " + Safeguards.InternationalNote);
            if (runnable.Any(s => s.MayCharge))
                sb.Append("\n\nGoogle Cloud Vision: com faturamento ativo, uso acima das 1.000 unidades grátis do mês pode ser cobrado; o limite local não garante gratuidade.");
            sb.Append("\n\nEnviar agora?");
            return sb.ToString();
        }

        /// <summary>
        /// Entry point used by the window: the declaration is checked before the photo is read. A minor or a missing
        /// declaration marks every selected source as refused, with no read, no question and no request.
        /// </summary>
        public static MultiOutcome RunDeclared(SendDeclaration d, string photoPath, Func<string, byte[]> readPhoto, SearchRequest template,
            IList<ISearchSource> sources, ISet<string> selected, Func<string, bool> confirm, TimeSpan perSourceTimeout)
        {
            byte[] image;
            GateResult gate;
            try { gate = Safeguards.CheckAndRead(d, photoPath, readPhoto, out image); }
            catch (Exception ex)
            {
                var failed = new MultiOutcome();
                failed.Sources.Add(new SourceResult { SourceName = "Multibusca", State = SourceState.LocalFailure, Detail = "não consegui ler a foto (" + ex.GetType().Name + ")" });
                return failed;
            }
            if (gate != GateResult.Ok)
            {
                var refused = new MultiOutcome();
                foreach (var s in sources)
                    refused.Sources.Add(new SourceResult
                    {
                        SourceId = s.Id, SourceName = s.Name,
                        State = selected.Contains(s.Id) ? SourceState.Refused : SourceState.NotSelected,
                        Detail = selected.Contains(s.Id) ? Safeguards.Message(gate) : "não selecionada"
                    });
                return refused;
            }
            var r = new SearchRequest { Image = image, FileName = template.FileName, PublicAuthorized = template.PublicAuthorized, StrictZeroCost = template.StrictZeroCost, VisionBillingAccepted = template.VisionBillingAccepted };
            try { return Run(r, sources, selected, confirm, perSourceTimeout); }
            finally { Array.Clear(image, 0, image.Length); }
        }

        public static MultiOutcome Run(SearchRequest r, IList<ISearchSource> sources, ISet<string> selected, Func<string, bool> confirm, TimeSpan perSourceTimeout)
        {
            var o = new MultiOutcome();
            var runnable = new List<ISearchSource>();
            foreach (var s in sources)
            {
                SourceResult res;
                if (!selected.Contains(s.Id)) res = new SourceResult { State = SourceState.NotSelected, Detail = "não selecionada" };
                else if (s.MayCharge && r.StrictZeroCost) res = new SourceResult { State = SourceState.BlockedStrict, Detail = "modo estrito R$0: esta fonte pode gerar cobrança. Desligue o modo estrito e aceite o aviso de faturamento para usá-la." };
                else if (s.MayCharge && !r.VisionBillingAccepted) res = new SourceResult { State = SourceState.BlockedStrict, Detail = "marque o aviso: exige faturamento ativo e o limite local não garante gratuidade." };
                else res = s.Precheck(r);
                if (res == null) { runnable.Add(s); res = new SourceResult { State = SourceState.Cancelled, Detail = "aguardando confirmação" }; }
                res.SourceId = s.Id; res.SourceName = s.Name;
                o.Sources.Add(res);
            }
            if (runnable.Count == 0) return o;
            if (!confirm(ConfirmationText(r, runnable)))
            {
                foreach (var res in o.Sources.Where(x => runnable.Any(s => s.Id == x.SourceId))) res.Detail = "envio cancelado; nada foi enviado";
                return o;
            }

            var started = DateTime.UtcNow;
            var jobs = new List<KeyValuePair<ISearchSource, ManualResetEvent>>();
            var done = new Dictionary<string, SourceResult>();
            foreach (var s in runnable)
            {
                var src = s; var ev = new ManualResetEvent(false);
                jobs.Add(new KeyValuePair<ISearchSource, ManualResetEvent>(src, ev));
                var t = new Thread(() =>
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    SourceResult res;
                    try { res = src.Search(r); }
                    catch (PolicyBlockedException ex) { res = new SourceResult { State = SourceState.Unavailable, Detail = ex.Message }; }
                    catch (WebException ex) { res = new SourceResult { State = SourceState.NetworkFailure, Detail = ex.Status.ToString() }; }
                    catch (Exception ex) { res = new SourceResult { State = SourceState.LocalFailure, Detail = ex.GetType().Name }; }
                    res.Ms = sw.ElapsedMilliseconds;
                    lock (done) done[src.Id] = res;
                    ev.Set();
                }) { IsBackground = true };
                t.Start();
            }
            foreach (var j in jobs)
            {
                var left = perSourceTimeout - (DateTime.UtcNow - started);
                j.Value.WaitOne(left > TimeSpan.Zero ? left : TimeSpan.Zero);
            }
            foreach (var j in jobs)
            {
                SourceResult res;
                lock (done) done.TryGetValue(j.Key.Id, out res);
                if (res == null) res = new SourceResult { State = SourceState.TimedOut, Detail = "sem resposta em " + (int)perSourceTimeout.TotalSeconds + " s; a foto pode ter chegado ao serviço (e, no Google, a tentativa pode ser cobrada). Resultado tardio é ignorado, sem nova tentativa" };
                res.SourceId = j.Key.Id; res.SourceName = j.Key.Name;
                foreach (var h in res.Hits) { h.SourceId = j.Key.Id; h.SourceName = j.Key.Name; }
                int i = o.Sources.FindIndex(x => x.SourceId == j.Key.Id);
                o.Sources[i] = res;
            }
            o.Hits = HitMerger.Merge(o.Sources.SelectMany(s => s.Hits));
            return o;
        }

        public static string StateLabel(SourceState s)
        {
            switch (s)
            {
                case SourceState.NotSelected: return "não selecionada";
                case SourceState.Unavailable: return "indisponível";
                case SourceState.BlockedStrict: return "bloqueada (R$0)";
                case SourceState.Refused: return "recusada antes do envio";
                case SourceState.Cancelled: return "não enviada";
                case SourceState.Found: return "pesquisada: com resultados";
                case SourceState.NoMatches: return "pesquisada: nenhuma correspondência (não prova ausência)";
                case SourceState.QuotaExceeded: return "não foi possível: cota ou limite do serviço";
                case SourceState.NetworkFailure: return "não foi possível: falha de rede";
                case SourceState.ProviderError: return "não foi possível: erro do serviço";
                case SourceState.BudgetBlocked: return "não foi possível: limite local do Vision";
                case SourceState.TimedOut: return "tempo esgotado: o envio pode ter sido concluído, sem resposta";
                default: return "não foi possível: falha neste computador";
            }
        }
    }

    /// <summary>Google Cloud Vision: the whole photo to vision.googleapis.com; VisionBudget is reserved by Http before sending.</summary>
    internal sealed class VisionSource : ISearchSource
    {
        /// <summary>Presence check only (the secret is never copied); replaced by the offline tests.</summary>
        internal static Func<string, bool> KeyExists = CredentialStore.Exists;
        public string Id { get { return "vision"; } }
        public string Name { get { return "Google Cloud Vision"; } }
        public string Destination { get { return "vision.googleapis.com"; } }
        public string DataSent { get { return "a foto inteira (imagem), para procurar páginas com a mesma imagem"; } }
        public bool MayCharge { get { return true; } }

        public SourceResult Precheck(SearchRequest r)
        {
            string problem = HelperCore.PhotoProblem(r.Image);
            if (problem != null) return new SourceResult { State = SourceState.Refused, Detail = problem };
            if (!KeyExists(HelperCore.Target)) return new SourceResult { State = SourceState.Unavailable, Detail = "nenhuma chave salva: salve a chave na aba Configuração" };
            return null;
        }

        public SourceResult Search(SearchRequest r)
        {
            var o = HelperCore.SearchOwnPhoto(r.Image, () => true); // the orchestrator already asked
            var res = new SourceResult { Detail = o.Detail };
            switch (o.State)
            {
                case SearchState.Found: res.State = SourceState.Found; if (o.Result.Partial) res.Detail = "resultado parcial: " + o.Detail; break;
                case SearchState.NoMatches: res.State = SourceState.NoMatches; break;
                case SearchState.QuotaExceeded: res.State = SourceState.QuotaExceeded; break;
                case SearchState.NetworkFailure: res.State = SourceState.NetworkFailure; break;
                case SearchState.BudgetBlocked: res.State = SourceState.BudgetBlocked; break;
                case SearchState.NoKey: res.State = SourceState.Unavailable; res.Detail = "nenhuma chave salva"; break;
                case SearchState.Refused: res.State = SourceState.Refused; break;
                case SearchState.LocalFailure: res.State = SourceState.LocalFailure; break;
                case SearchState.Unavailable: res.State = SourceState.ProviderError; res.Detail = HelperCore.Message(o); break;
                default: res.State = SourceState.ProviderError; break;
            }
            foreach (var h in o.Result.Pages)
                res.Hits.Add(new SourceHit { Url = h.Url, Title = h.Title, Kind = HitKind.Page, Match = h.FullMatch ? MatchKind.Full : MatchKind.Partial, Evidence = "Google Vision: página com imagem " + (h.FullMatch ? "integral" : "parcial") });
            foreach (var h in o.Result.Files)
                res.Hits.Add(new SourceHit { Url = h.Url, Kind = HitKind.File, Match = h.FullMatch ? MatchKind.Full : MatchKind.Partial, Evidence = "Google Vision: arquivo " + (h.FullMatch ? "integral" : "parcial") });
            return res;
        }
    }

    /// <summary>
    /// A Wikimedia file repository on a FIXED official host: Commons (shared) or a Wikipedia's local repository. Sends only
    /// the SHA-1 of the bytes (allimages&amp;aisha1), then the public title of each identical file to globalusage (Commons) or
    /// imageusage (local wiki). Exact copies only. Requires the operator contact (User-Agent policy) and public material.
    /// </summary>
    internal sealed class WikiRepoSource : ISearchSource
    {
        private readonly string _id, _name, _host;
        private readonly bool _global;
        private const int MaxTitles = 3;

        public WikiRepoSource(string id, string name, string host, bool globalUsage) { _id = id; _name = name; _host = host; _global = globalUsage; }
        public string Id { get { return _id; } }
        public string Name { get { return _name; } }
        public string Destination { get { return _host; } }
        public string DataSent { get { return "só o SHA-1 dos bytes (40 caracteres) e, se houver cópia idêntica, o título público do arquivo; nunca a foto"; } }
        public bool MayCharge { get { return false; } }

        public SourceResult Precheck(SearchRequest r)
        {
            if (Http.Contact == null)
                return new SourceResult { State = SourceState.Unavailable, Detail = "falta o contato do operador exigido pela Wikimedia: preencha e salve o contato na aba Multibusca (ou defina PRIVORA_NETPROBE_CONTACT) e tente de novo" };
            if (!r.PublicAuthorized)
                return new SourceResult { State = SourceState.Refused, Detail = "marque que a imagem já é pública e autorizada; a Wikimedia não é usada para fotos privadas" };
            if (r.Image == null || r.Image.Length == 0) return new SourceResult { State = SourceState.Refused, Detail = "imagem vazia" };
            return null;
        }

        private string Api { get { return "https://" + _host + "/w/api.php"; } }

        private static string PageUrl(string host, string title)
        {
            return "https://" + host + "/wiki/" + Uri.EscapeDataString(title.Replace(' ', '_')).Replace("%3A", ":").Replace("%2F", "/");
        }

        private static SourceState HttpState(int status) { return status == 429 ? SourceState.QuotaExceeded : SourceState.ProviderError; }

        public SourceResult Search(SearchRequest r)
        {
            var res = new SourceResult();
            string sha = Program.Sha1(r.Image);
            var resp = Http.Get(Api + "?action=query&format=json&list=allimages&aiprop=url&ailimit=50&maxlag=5&aisha1=" + sha, null);
            if (resp.Status != 200) { res.State = HttpState(resp.Status); res.Detail = "HTTP " + resp.Status + "; sem nova tentativa automática"; return res; }
            var look = CommonsSha1.Parse(resp.Body);
            if (!look.Ok) { res.State = SourceState.ProviderError; res.Detail = look.Error; return res; }
            if (look.Hits.Count == 0) { res.State = SourceState.NoMatches; return res; }
            res.State = SourceState.Found;
            foreach (var h in look.Hits)
            {
                string ev = "SHA-1 idêntico em " + _name + " (" + h.Title + ")";
                if (h.DescriptionUrl != "") res.Hits.Add(new SourceHit { Url = h.DescriptionUrl, Title = h.Title, Kind = HitKind.Page, Match = MatchKind.Exact, Evidence = ev });
                if (h.FileUrl != "") res.Hits.Add(new SourceHit { Url = h.FileUrl, Title = h.Title, Kind = HitKind.File, Match = MatchKind.Exact, Evidence = ev });
            }
            var notes = new List<string>();
            foreach (var h in look.Hits.Take(MaxTitles))
            {
                try
                {
                    if (_global) GlobalUses(h.Title, res, notes); else LocalUses(h.Title, res, notes);
                }
                catch (WebException ex) { notes.Add("uso de " + h.Title + " não consultado: falha de rede (" + ex.Status + ")"); }
                catch (PolicyBlockedException ex) { notes.Add("uso de " + h.Title + " não consultado: " + ex.Message); }
            }
            if (look.Hits.Count > MaxTitles) notes.Add("usos consultados só para os " + MaxTitles + " primeiros arquivos idênticos");
            res.Detail = string.Join("; ", notes);
            return res;
        }

        private void GlobalUses(string title, SourceResult res, List<string> notes)
        {
            if (!title.StartsWith("File:", StringComparison.Ordinal)) { notes.Add("uso de " + title + " não consultado: título fora do padrão"); return; }
            var resp = Http.Get(GlobalUsage.QueryUrl(title, null), null);
            if (resp.Status != 200) { notes.Add("uso de " + title + " não consultado: HTTP " + resp.Status); return; }
            var g = GlobalUsage.Parse(resp.Body);
            if (!g.Ok) { notes.Add("uso de " + title + " não consultado: " + g.Error); return; }
            foreach (var u in g.Uses)
                if (u.Url != "") res.Hits.Add(new SourceHit { Url = u.Url, Title = u.Title, Kind = HitKind.Page, Match = MatchKind.EmbedsSameFile, Evidence = "GlobalUsage: " + u.Wiki + " usa " + title });
            if (g.Continue != "") notes.Add("há mais usos de " + title + " além dos 100 primeiros");
        }

        private void LocalUses(string title, SourceResult res, List<string> notes)
        {
            var resp = Http.Get(Api + "?action=query&format=json&formatversion=2&list=imageusage&iulimit=100&maxlag=5&iutitle=" + Uri.EscapeDataString(title), null);
            if (resp.Status != 200) { notes.Add("uso de " + title + " não consultado: HTTP " + resp.Status); return; }
            Dictionary<string, object> json;
            try { json = Program.ParseJson(resp.Body); } catch (Exception) { notes.Add("uso de " + title + " não consultado: resposta inválida"); return; }
            var list = Program.Path_(json, "query", "imageusage") as ArrayList;
            if (list == null) { notes.Add("uso de " + title + " não consultado: resposta sem imageusage"); return; }
            foreach (var item in list.OfType<Dictionary<string, object>>())
            {
                object t;
                if (!item.TryGetValue("title", out t) || Convert.ToString(t) == "") continue;
                string pt = Convert.ToString(t);
                res.Hits.Add(new SourceHit { Url = PageUrl(_host, pt), Title = pt, Kind = HitKind.Page, Match = MatchKind.EmbedsSameFile, Evidence = "imageusage: página de " + _name + " usa " + title });
            }
        }
    }

    /// <summary>
    /// Operator contact for the Wikimedia User-Agent policy, typed by the operator in the Multibusca tab. Saved only when
    /// they click "Salvar", per Windows user (DPAPI CurrentUser) under %LOCALAPPDATA%\Privora-Local, outside the repository.
    /// </summary>
    internal static class ContactStore
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Privora/WikimediaContact/v1");
        /// <summary>Set only by the offline tests, so they never read the real saved contact.</summary>
        internal static string PathOverride;
        public static string DefaultPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Privora-Local", "wikimedia-contato.dat"); }
        }
        public static string CurrentPath { get { return PathOverride ?? DefaultPath; } }

        public static bool Save(string path, string contact)
        {
            string c = (contact ?? "").Trim();
            if (!Http.IsValidContact(c)) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, ProtectedData.Protect(Encoding.UTF8.GetBytes(c), Entropy, DataProtectionScope.CurrentUser));
            return true;
        }

        public static string Load(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                string c = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path), Entropy, DataProtectionScope.CurrentUser));
                return Http.IsValidContact(c) ? c : null;
            }
            catch (CryptographicException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        public static bool Clear(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }
}
