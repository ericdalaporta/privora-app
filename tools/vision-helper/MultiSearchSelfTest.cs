using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Privora.NetProbe;

namespace Privora.VisionHelper
{
    /// <summary>
    /// OFFLINE tests of the multi-source search. Every provider is replaced by Http.Transport, routed by host. The Wikimedia
    /// contact used here is a reserved example.org address set only inside the tests, never on a real request.
    /// </summary>
    internal static partial class HelperSelfTest
    {
        private const string TestContact = "https://example.org/contato-sintetico-de-teste";

        private static void RunMulti()
        {
            T("multi: todas as fontes, mescladas", MultiAllSourcesMerge);
            T("multi: fonte única", MultiSingleSource);
            T("multi: modo estrito R$0", MultiStrictModeBlocksVision);
            T("multi: cota do Vision", MultiQuotaKeepsOtherResults);
            T("multi: falhas parciais", MultiFailuresKeepResults);
            T("multi: privacidade", MultiPrivacy);
            T("multi: duplicatas", MultiDuplicates);
            T("multi: limite de tempo", MultiTimeout);
            T("multi: sem novas tentativas", MultiNoRetries);
            T("multi: limite local do Vision", MultiBudgetBlocked);
            T("multi: TSV real", MultiRealTsv);
            T("multi: janela", MultiForm);
            T("Vision: página MediaWiki terminada em .jpg", () =>
            {
                string[] pages = { "https://commons.wikimedia.org/wiki/File:Tsunami_by_hokusai_19th_century.jpg", "https://en.wikipedia.org/wiki/File:Tsunami_by_hokusai_19th_century.jpg", "https://pt.wikipedia.org/wiki/Ficheiro:A.png" };
                Check("páginas /wiki/ do lote real são 'página', não 'arquivo'", pages.All(p => VisionUrl.Classify(p) == UrlKind.Page));
                Check("arquivo de imagem continua 'arquivo'", VisionUrl.Classify("https://upload.wikimedia.org/wikipedia/commons/a/a5/T.jpg") == UrlKind.ImageFile && VisionUrl.Classify("https://cdn.example.org/x.JPEG") == UrlKind.ImageFile);
            });
            T("contato: armazenamento local cifrado", ContactStoreSavesEncryptedAndClears);
            T("contato: campo na Multibusca", ContactFieldInForm);
            T("contato: só no User-Agent da Wikimedia", ContactOnlyInWikimediaUserAgent);
        }

        private static string TempContactFile() { return Path.Combine(Path.GetTempPath(), "privora-contato-" + Guid.NewGuid().ToString("N"), "wikimedia-contato.dat"); }

        private static void ContactStoreSavesEncryptedAndClears()
        {
            string p = TempContactFile();
            try
            {
                Check("contato inválido não é gravado", !ContactStore.Save(p, "sem formato valido") && !File.Exists(p));
                Check("contato válido gravado", ContactStore.Save(p, TestContact) && File.Exists(p));
                string raw = Encoding.UTF8.GetString(File.ReadAllBytes(p)) + Encoding.Unicode.GetString(File.ReadAllBytes(p));
                Check("arquivo cifrado (DPAPI): contato não aparece em texto claro", !raw.Contains("example.org"));
                Check("leitura devolve o mesmo contato", ContactStore.Load(p) == TestContact);
                Check("limpar apaga o arquivo", ContactStore.Clear(p) && !File.Exists(p) && ContactStore.Load(p) == null);
                File.WriteAllBytes(p.Replace(".dat", ".x"), new byte[] { 1, 2, 3 });
                Check("arquivo corrompido ou ausente = sem contato, sem exceção", ContactStore.Load(p.Replace(".dat", ".x")) == null && ContactStore.Load(p) == null);
            }
            finally { try { Directory.Delete(Path.GetDirectoryName(p), true); } catch (IOException) { } }
            Check("local padrão fica fora do repositório, em Privora-Local", ContactStore.DefaultPath.Contains("Privora-Local") && !ContactStore.DefaultPath.StartsWith(AppDomain.CurrentDomain.BaseDirectory, StringComparison.OrdinalIgnoreCase));
        }

        private static void ContactFieldInForm()
        {
            string p = TempContactFile();
            var saved = ContactStore.PathOverride;
            ContactStore.PathOverride = p;
            try
            {
                using (var f = new HelperForm(t => false, "multibusca"))
                {
                    var all = Flatten(f).ToList();
                    Func<string, Control> find = n => all.FirstOrDefault(c => c.Name == n);
                    var box = find("contactBox") as TextBox; var save = find("saveContact") as Button; var clear = find("clearContact") as Button;
                    Check("campo de contato, Salvar e Limpar existem e o campo começa vazio", box != null && save != null && clear != null && box.Text == "" && !string.IsNullOrEmpty(box.AccessibleName));
                    box.Text = "texto invalido";
                    f.SaveContact();
                    Check("inválido: não salva nem ativa", Http.Contact == null && !File.Exists(p) && find("contactStatus").Text.Contains("inválido"), find("contactStatus").Text);
                    box.Text = TestContact;
                    f.SaveContact();
                    Check("válido: salva e ativa só para a Wikimedia", Http.Contact == TestContact && File.Exists(p) && find("contactStatus").Text.Contains("User-Agent"), find("contactStatus").Text);
                    f.ClearContact();
                    Check("limpar: desativa, apaga e esvazia o campo", Http.Contact == null && !File.Exists(p) && box.Text == "" && find("contactStatus").Text.Contains("PRIVORA_NETPROBE_CONTACT"));
                }
                ContactStore.Save(p, TestContact);
                using (var f2 = new HelperForm(t => false, "multibusca"))
                    Check("contato salvo é carregado ao abrir", Http.Contact == TestContact && Flatten(f2).OfType<TextBox>().Any(b => b.Name == "contactBox" && b.Text == TestContact));
            }
            finally { ContactStore.PathOverride = saved; try { Directory.Delete(Path.GetDirectoryName(p), true); } catch (IOException) { } }
        }

        private static void ContactOnlyInWikimediaUserAgent()
        {
            Http.Contact = TestContact;
            Check("User-Agent da Wikimedia leva o contato", Http.UserAgentFor("https://commons.wikimedia.org/w/api.php").Contains(TestContact) && Http.UserAgentFor("https://pt.wikipedia.org/w/api.php").Contains(TestContact));
            Check("Google e outros hosts nunca recebem o contato", !Http.UserAgentFor(VisionParse.Endpoint).Contains(TestContact) && !Http.UserAgentFor("https://blog.example.net/a").Contains(TestContact));
        }

        private sealed class Wire { public string Method, Url; public byte[] Body; }

        private static List<Wire> Route(Func<string, Http.Response> respond)
        {
            var calls = new List<Wire>();
            Http.Offline = false;
            Http.Transport = (m, u, h, b) => { lock (calls) calls.Add(new Wire { Method = m, Url = u, Body = b }); return respond(u); };
            return calls;
        }

        private static int Count(List<Wire> calls, string host) { lock (calls) return calls.Count(c => new Uri(c.Url).Host == host); }

        private const string VisionDup = @"{""responses"":[{""webDetection"":{
  ""fullMatchingImages"":[{""url"":""https://upload.wikimedia.org/wikipedia/commons/a/ab/Sintetico.jpg""}],
  ""pagesWithMatchingImages"":[{""url"":""https://commons.wikimedia.org/wiki/File:Sintetico.jpg#topo"",""pageTitle"":""Sintetico"",""fullMatchingImages"":[{""url"":""https://upload.wikimedia.org/wikipedia/commons/a/ab/Sintetico.jpg""}]},
                               {""url"":""https://blog.example.net/post"",""pageTitle"":""Post"",""partialMatchingImages"":[{""url"":""https://blog.example.net/a.jpg""}]}]}}]}";

        private static Http.Response Wiki(string url)
        {
            var u = new Uri(url);
            if (u.Host == "commons.wikimedia.org" && url.Contains("list=allimages"))
                return R(200, @"{""query"":{""allimages"":[{""title"":""File:Sintetico.jpg"",""url"":""https://upload.wikimedia.org/wikipedia/commons/a/ab/Sintetico.jpg"",""descriptionurl"":""https://commons.wikimedia.org/wiki/File:Sintetico.jpg""}]}}");
            if (u.Host == "commons.wikimedia.org" && url.Contains("prop=globalusage"))
                return R(200, @"{""query"":{""pages"":[{""title"":""File:Sintetico.jpg"",""globalusage"":[{""title"":""Artigo"",""wiki"":""pt.wikipedia.org"",""url"":""https://pt.wikipedia.org/wiki/Artigo"",""ns"":""0""}]}]}}");
            if (u.Host == "pt.wikipedia.org") return R(200, @"{""query"":{""allimages"":[]}}");
            if (u.Host == "en.wikipedia.org" && url.Contains("list=allimages"))
                return R(200, @"{""query"":{""allimages"":[{""title"":""File:Local.jpg"",""url"":""https://upload.wikimedia.org/wikipedia/en/1/12/Local.jpg"",""descriptionurl"":""https://en.wikipedia.org/wiki/File:Local.jpg""}]}}");
            if (u.Host == "en.wikipedia.org" && url.Contains("list=imageusage"))
                return R(200, @"{""query"":{""imageusage"":[{""pageid"":1,""ns"":0,""title"":""Some page""}]}}");
            if (u.Host == "vision.googleapis.com") return R(200, VisionDup);
            return R(404, "{}");
        }

        private static SearchRequest Req(bool strict = false, bool billing = true, bool pub = true)
        {
            return new SearchRequest { Image = Jpeg(21), FileName = "foto-sintetica-nome-privado.jpg", PublicAuthorized = pub, StrictZeroCost = strict, VisionBillingAccepted = billing };
        }

        private static readonly string[] AllIds = { "vision", "commons", "ptwiki", "enwiki" };

        private static MultiOutcome RunMultiSearch(SearchRequest r, string[] ids, Func<string, bool> confirm = null, int timeoutMs = 5000)
        {
            return MultiSearch.Run(r, MultiSearch.DefaultSources(), new HashSet<string>(ids), confirm ?? (t => true), TimeSpan.FromMilliseconds(timeoutMs));
        }

        private static SourceResult S(MultiOutcome o, string id) { return o.Sources.First(s => s.SourceId == id); }

        private static void Ready() { Http.Contact = TestContact; VisionSource.KeyExists = t => true; HelperCore.ReadKey = t => FakeKey; }

        // ----------------------------------------------------------------------------------------------------- tests

        private static void MultiAllSourcesMerge()
        {
            Ready();
            var calls = Route(Wiki);
            var o = RunMultiSearch(Req(), AllIds);
            Check("estados: Vision e Commons achados, PT sem correspondência, EN achado",
                S(o, "vision").State == SourceState.Found && S(o, "commons").State == SourceState.Found && S(o, "ptwiki").State == SourceState.NoMatches && S(o, "enwiki").State == SourceState.Found,
                string.Join(", ", o.Sources.Select(s => s.SourceId + "=" + s.State + " " + s.Detail)));
            var page = o.Hits.FirstOrDefault(h => h.Url == "https://commons.wikimedia.org/wiki/File:Sintetico.jpg");
            Check("mesma página do Vision e do Commons vira 1 linha com as 2 fontes e cópia exata",
                page != null && page.Sources.Contains("Google Cloud Vision") && page.Sources.Contains("Wikimedia Commons") && page.Best == MatchKind.Exact && page.Kinds == "Página" && page.Evidence.Count >= 2,
                page == null ? "ausente" : string.Join("|", page.Sources) + " " + page.Best + " " + page.Kinds);
            Check("uso no GlobalUsage aparece como página que usa o mesmo arquivo",
                o.Hits.Any(h => h.Url == "https://pt.wikipedia.org/wiki/Artigo" && h.Best == MatchKind.EmbedsSameFile));
            Check("imageusage da Wikipédia EN gera página local",
                o.Hits.Any(h => h.Url == "https://en.wikipedia.org/wiki/Some_page" && h.Best == MatchKind.EmbedsSameFile && h.Sources.Contains("Wikipédia EN (acervo local)")));
            Check("arquivo idêntico preserva 'Arquivo' e fonte", o.Hits.Any(h => h.Url.EndsWith("/Sintetico.jpg") && h.Kinds == "Arquivo" && h.Best == MatchKind.Exact));
            Check("parcial do Vision preservado", o.Hits.Any(h => h.Url == "https://blog.example.net/post" && h.Best == MatchKind.Partial));
        }

        private static void MultiSingleSource()
        {
            Ready();
            var calls = Route(Wiki);
            var o = RunMultiSearch(Req(), new[] { "commons" });
            Check("só o Commons é consultado", Count(calls, "commons.wikimedia.org") == 2 && Count(calls, "vision.googleapis.com") == 0 && Count(calls, "pt.wikipedia.org") == 0, calls.Count + " chamadas");
            Check("demais fontes 'não selecionada'", new[] { "vision", "ptwiki", "enwiki" }.All(id => S(o, id).State == SourceState.NotSelected));
        }

        private static void MultiStrictModeBlocksVision()
        {
            Ready();
            var calls = Route(Wiki);
            string asked = null;
            var o = RunMultiSearch(Req(strict: true), new[] { "vision", "commons" }, t => { asked = t; return true; });
            Check("modo estrito: Vision bloqueado sem chamada", S(o, "vision").State == SourceState.BlockedStrict && Count(calls, "vision.googleapis.com") == 0, S(o, "vision").State.ToString());
            Check("modo estrito: confirmação não cita o Google", asked != null && !asked.Contains("vision.googleapis.com"), asked);
            var o2 = RunMultiSearch(Req(strict: false, billing: false), new[] { "vision" });
            Check("sem aceitar faturamento: Vision bloqueado e explica que o limite local não garante gratuidade",
                S(o2, "vision").State == SourceState.BlockedStrict && S(o2, "vision").Detail.Contains("não garante") && Count(calls, "vision.googleapis.com") == 0, S(o2, "vision").Detail);
            Check("padrão do pedido é estrito", new SearchRequest().StrictZeroCost && !new SearchRequest().VisionBillingAccepted);
        }

        private static void MultiQuotaKeepsOtherResults()
        {
            Ready();
            Route(u => new Uri(u).Host == "vision.googleapis.com" ? R(429, @"{""error"":{""code"":429,""status"":""RESOURCE_EXHAUSTED"",""message"":""Quota""}}") : Wiki(u));
            var o = RunMultiSearch(Req(), new[] { "vision", "commons" });
            Check("cota no Vision, resultados do Commons mantidos", S(o, "vision").State == SourceState.QuotaExceeded && S(o, "commons").State == SourceState.Found && o.Hits.Count > 0);
        }

        private static void MultiFailuresKeepResults()
        {
            Ready();
            Route(u =>
            {
                var h = new Uri(u).Host;
                if (h == "commons.wikimedia.org") throw new WebException("simulada", WebExceptionStatus.ConnectFailure);
                if (h == "en.wikipedia.org" && u.Contains("list=imageusage")) return R(500, "erro");
                return Wiki(u);
            });
            var o = RunMultiSearch(Req(), new[] { "vision", "commons", "enwiki" });
            Check("falha de rede só no Commons", S(o, "commons").State == SourceState.NetworkFailure && S(o, "vision").State == SourceState.Found);
            Check("resultados do Vision mantidos", o.Hits.Any(h => h.Sources.Contains("Google Cloud Vision")));
            var en = S(o, "enwiki");
            Check("imageusage falhou: arquivo idêntico mantido e falha anotada", en.State == SourceState.Found && en.Detail.Contains("não consultado") && en.Hits.Count == 2, en.State + " " + en.Detail);
        }

        private static void MultiPrivacy()
        {
            Ready();
            var calls = Route(Wiki);
            var r = Req();
            string sha = Program.Sha1(r.Image), b64 = Convert.ToBase64String(r.Image);
            RunMultiSearch(r, new[] { "commons", "ptwiki", "enwiki" });
            List<Wire> wiki; lock (calls) wiki = calls.Where(c => new Uri(c.Url).Host.EndsWith(".org")).ToList();
            Check("Wikimedia: só GET, sem corpo, sem foto e sem nome", wiki.Count > 0 && wiki.All(c => c.Method == "GET" && c.Body == null && !c.Url.Contains(b64) && !c.Url.Contains("nome-privado")));
            Check("Wikimedia: consulta inicial leva só o SHA-1", wiki.Where(c => c.Url.Contains("list=allimages")).All(c => c.Url.Contains("aisha1=" + sha)));
            Check("hosts fixos oficiais", wiki.All(c => new[] { "commons.wikimedia.org", "pt.wikipedia.org", "en.wikipedia.org" }.Contains(new Uri(c.Url).Host)));

            Http.Contact = null;
            int before = calls.Count;
            var noContact = RunMultiSearch(r, new[] { "commons", "ptwiki" });
            Check("sem contato: indisponível, explica como configurar, 0 requisições",
                S(noContact, "commons").State == SourceState.Unavailable && S(noContact, "commons").Detail.Contains("PRIVORA_NETPROBE_CONTACT") && calls.Count == before, S(noContact, "commons").Detail);

            Http.Contact = TestContact;
            var notPublic = RunMultiSearch(Req(pub: false), new[] { "commons" });
            Check("imagem não marcada como pública: Wikimedia recusada, 0 requisições", S(notPublic, "commons").State == SourceState.Refused && calls.Count == before);

            string text = null;
            var cancel = RunMultiSearch(Req(), AllIds, t => { text = t; return false; });
            Check("recusa na confirmação: tudo cancelado, 0 requisições", cancel.Sources.All(s => s.State == SourceState.Cancelled) && calls.Count == before);
            Check("confirmação discrimina destinos e dados", text != null && text.Contains("vision.googleapis.com") && text.Contains("foto inteira") &&
                text.Contains("commons.wikimedia.org") && text.Contains("pt.wikipedia.org") && text.Contains("en.wikipedia.org") && text.Contains("SHA-1") && text.Contains("nome do arquivo não é enviado"), text);
        }

        private static void MultiDuplicates()
        {
            Func<string, HitKind, MatchKind, string, SourceHit> H = (u, k, m, s) => new SourceHit { SourceId = s, SourceName = s, Url = u, Kind = k, Match = m, Evidence = "ev-" + s };
            var merged = HitMerger.Merge(new[]
            {
                H("HTTPS://Commons.Wikimedia.org/wiki/File:A.jpg#x", HitKind.Page, MatchKind.Partial, "A"),
                H("https://commons.wikimedia.org/wiki/File:A.jpg", HitKind.Page, MatchKind.Exact, "B"),
                H("https://x.example.org/a.jpg", HitKind.File, MatchKind.Full, "A"),
                H("https://x.example.org/a.jpg", HitKind.Page, MatchKind.Partial, "A"),
            });
            Check("normaliza esquema, host e fragmento", merged.Count == 2, merged.Count.ToString());
            var a = merged.First(m => m.Url.Contains("commons"));
            Check("preserva fontes, melhor correspondência e evidências", a.Sources.Count == 2 && a.Best == MatchKind.Exact && a.Evidence.Count == 2);
            Check("página e arquivo no mesmo endereço preservados", merged.First(m => m.Url.Contains("x.example")).Kinds == "Página e arquivo");
        }

        private static void MultiTimeout()
        {
            Ready();
            Route(u => { if (new Uri(u).Host == "vision.googleapis.com") Thread.Sleep(3000); return Wiki(u); });
            var sw = Stopwatch.StartNew();
            var o = RunMultiSearch(Req(), new[] { "vision", "commons" }, null, 600);
            sw.Stop();
            Check("Vision lento = tempo esgotado; Commons concluído; espera limitada",
                S(o, "vision").State == SourceState.TimedOut && S(o, "commons").State == SourceState.Found && sw.ElapsedMilliseconds < 2000, sw.ElapsedMilliseconds + " ms " + S(o, "vision").State);
        }

        private static void MultiNoRetries()
        {
            Ready();
            var calls = Route(u => new Uri(u).Host == "commons.wikimedia.org" ? R(503, "ocupado") : Wiki(u));
            var o = RunMultiSearch(Req(), new[] { "commons" });
            Check("503 do Commons: 1 requisição só, erro do fornecedor", Count(calls, "commons.wikimedia.org") == 1 && S(o, "commons").State == SourceState.ProviderError, Count(calls, "commons.wikimedia.org") + " " + S(o, "commons").State);
            Route(u => new Uri(u).Host == "commons.wikimedia.org" ? R(429, "lento") : Wiki(u));
            Check("429 da Wikimedia = limite, sem nova tentativa", RunMultiSearch(Req(), new[] { "commons" }).Sources.First(s => s.SourceId == "commons").State == SourceState.QuotaExceeded);
        }

        private static void MultiBudgetBlocked()
        {
            Ready();
            Route(u => { if (new Uri(u).Host == "vision.googleapis.com") throw new PolicyBlockedException("Vision bloqueado: limite local"); return Wiki(u); });
            var o = RunMultiSearch(Req(), new[] { "vision", "commons" });
            Check("sem reserva no VisionBudget: Vision bloqueado, sem resultados dele; Commons mantido",
                S(o, "vision").State == SourceState.BudgetBlocked && S(o, "vision").Hits.Count == 0 && S(o, "commons").State == SourceState.Found);
            VisionSource.KeyExists = t => false;
            var nk = RunMultiSearch(Req(), new[] { "vision" });
            Check("Vision sem chave: indisponível, sem perguntar", S(nk, "vision").State == SourceState.Unavailable && S(nk, "vision").Detail.Contains("Configuração"));
        }

        private static void MultiRealTsv()
        {
            string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fixtures", "lote-real-173710");
            var o = HelperCore.ReadControlsOutput(dir, 0);
            var hits = o.Links.Select(l => new SourceHit { SourceId = "vision", SourceName = "Google Cloud Vision", Url = l.Url, Title = l.Title,
                Kind = l.Kind == "pagina" ? HitKind.Page : HitKind.File, Match = l.Copy == "completa" ? MatchKind.Full : MatchKind.Partial, Evidence = "controle " + l.Id }).ToList();
            var merged = HitMerger.Merge(hits);
            Check("TSV real: 705 entradas mescladas sem perder endereços distintos",
                hits.Count == 705 && merged.Count < 705 && merged.Count == hits.Select(h => HitMerger.Normalize(h.Url)).Distinct().Count(), merged.Count.ToString());
            Check("TSV real: mesclado guarda as evidências de vários controles", merged.Any(m => m.Evidence.Count > 1));
            using (var f = new HelperForm(t => true, "multibusca"))
            {
                var h = f.Handle;
                var sw = Stopwatch.StartNew();
                f.ShowMultiResults(new MultiOutcome { Hits = merged, Sources = new List<SourceResult>() });
                f.PerformLayout(); Application.DoEvents();
                sw.Stop();
                Check("TSV real: lista virtual da multibusca em menos de 1,5 s", f.MultiList.VirtualListSize == merged.Count && sw.ElapsedMilliseconds < 1500, sw.ElapsedMilliseconds + " ms");
                Check("TSV real: linha montada sob demanda", HelperCore.IsClickable(f.MultiList.Items[merged.Count - 1].SubItems[4].Text));
            }
        }

        private static void MultiForm()
        {
            using (var f = new HelperForm(t => true, "multibusca"))
            {
                var all = Flatten(f).ToList();
                Func<string, Control> find = n => all.FirstOrDefault(c => c.Name == n);
                Check("abre na aba Multibusca quando pedido", f.Tabs.SelectedTab != null && f.Tabs.SelectedTab.Name == "tabMulti");
                Check("fluxo anterior continua acessível", f.Tabs.TabPages.ContainsKey("tabPhoto") && f.Tabs.TabPages.ContainsKey("tabControls") && f.Tabs.TabPages.ContainsKey("tabConfig"));
                var strict = find("strictMode") as CheckBox; var billing = find("visionBilling") as CheckBox; var vision = find("src-vision") as CheckBox;
                Check("modo estrito ligado por padrão; Vision e faturamento desligados", strict != null && strict.Checked && billing != null && !billing.Enabled && !billing.Checked && vision != null && !vision.Checked);
                Check("Commons, Wikipédia PT e EN marcáveis", find("src-commons") is CheckBox && find("src-ptwiki") is CheckBox && find("src-enwiki") is CheckBox);
                Check("buscar desativado sem foto", find("multiSearch") != null && !find("multiSearch").Enabled);
                Check("sem contato: mostra como configurar", find("contactStatus") != null && find("contactStatus").Text.Contains("PRIVORA_NETPROBE_CONTACT"));
                Check("não implementadas não aparecem como ativas", find("notImplemented") != null && find("notImplemented").Text.Contains("não implementad") && find("src-tineye") == null);
                Check("aviso: acervos diferentes da mesma rede, só cópias exatas", all.Any(c => c.Text.Contains("acervos diferentes") && c.Text.Contains("cópias exatas")));
                strict.Checked = false;
                Check("desligar o modo estrito habilita a opção de faturamento", billing.Enabled && !billing.Checked);
            }
        }
    }
}
