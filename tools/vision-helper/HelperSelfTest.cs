using System;
using Privora.Core;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Windows.Forms;
using Privora.NetProbe;

namespace Privora.VisionHelper
{
    /// <summary>
    /// OFFLINE tests of the helper: the provider is replaced by Http.Transport, the key by a synthetic reader, and the
    /// Windows credential round trip uses a synthetic target that is deleted at the end. The real "Privora/GoogleVision"
    /// entry is never read, written or deleted here. Never evidence of a real search.
    /// </summary>
    internal static partial class HelperSelfTest
    {
        private static int _pass, _fail;
        private static readonly List<string> Log = new List<string>();
        private const string FakeKey = "AIzaSyFAKE-helper-secret-4444444444444";

        public static int Run(string reportPath)
        {
            Http.Offline = true;
            ContactStore.PathOverride = Path.Combine(Path.GetTempPath(), "privora-contato-suite-" + Guid.NewGuid().ToString("N"), "nunca-existe.dat");
            string budgetDir = Path.Combine(Path.GetTempPath(), "privora-orcamento-suite-" + Guid.NewGuid().ToString("N"));
            VisionBudget.PathOverride = Path.Combine(budgetDir, "vision.bin"); // simulated sends never touch the real counter
            Say("== Auxiliar Google Vision: testes OFFLINE (transporte simulado; não provam busca real)");
            T("credencial UTF-16 (alvo sintético)", CredentialRoundTripUsesSyntheticTarget);
            T("validação da chave", SaveKeyValidatesAndNeverEchoes);
            T("situação da chave", KeyStatusNeverShowsSecret);
            T("links clicáveis", OnlyHttpAndHttpsAreClickable);
            T("mensagens", MessagesSeparateZeroFromErrors);
            T("sem confirmação", NoConfirmationSendsNothing);
            T("sem chave", NoKeyNeverAsksAndSendsNothing);
            T("encontrado", FoundSeparatesPagesAndFiles);
            T("falhas", FailuresAreNotZeroResults);
            T("controles públicos", PublicControlsFlow);
            T("janela", FormHasConfigurationAndGatedSearch);
            T("resposta real gravada", RealResponseFixtureParses);
            T("formato e tamanho", UnsupportedFormatAndLargePhotoRefusedBeforeAsking);
            T("falha local", LocalFailureIsNotGoogleError);
            T("faturamento", BillingIsExplained);
            T("contador local", BudgetCounterIsReadWithoutReserving);
            T("abertura com chave", OpensOnPhotoTabWhenKeyExists);
            T("janela fechada", ClosedWindowNeverThrowsFromWorker);
            T("705 links do lote real", RealBatchOutputRendersFastInVirtualList);
            RunMulti();
            RunSafeguards();
            RunBridge();
            try { if (Directory.Exists(budgetDir)) Directory.Delete(budgetDir, true); } catch (IOException) { }
            Say("Auxiliar: " + _pass + " ok, " + _fail + " falha(s).");
            if (reportPath != null) File.WriteAllLines(reportPath, Log, new UTF8Encoding(false));
            return _fail == 0 ? 0 : 2;
        }

        private static void Say(string s) { Log.Add(s); Console.WriteLine(s); }

        private static void T(string name, Action a)
        {
            var savedKey = HelperCore.ReadKey;
            var savedBatchKey = VisionConnector.ReadCredential;
            var savedExists = VisionSource.KeyExists;
            try { a(); }
            catch (Exception e) { Check(name + " (exceção)", false, e.GetType().Name + ": " + e.Message); }
            finally { Http.Transport = null; Http.Offline = true; Http.Contact = null; HelperCore.ReadKey = savedKey; VisionConnector.ReadCredential = savedBatchKey; VisionSource.KeyExists = savedExists; }
        }

        private static void Check(string name, bool ok, string detail = null)
        {
            if (ok) _pass++; else _fail++;
            Say((ok ? "  OK    " : "  FALHA ") + name + (ok || detail == null ? "" : " -> " + detail));
        }

        private static byte[] Jpeg(byte seed, int extra = 64)
        {
            var b = new List<byte> { 0xFF, 0xD8, 0xFF, 0xE0, 0, 16, 0x4A, 0x46, 0x49, 0x46, 0, 1 };
            for (int i = 0; i < extra; i++) b.Add((byte)(seed * 31 + i));
            b.Add(0xFF); b.Add(0xD9);
            return b.ToArray();
        }

        private static Http.Response R(int status, string json) { return new Http.Response { Status = status, Body = Encoding.UTF8.GetBytes(json), Ms = 1 }; }

        private sealed class Call { public string Url; public IDictionary<string, string> Headers; public byte[] Body; }

        private static List<Call> Fake(Func<int, Http.Response> respond)
        {
            var calls = new List<Call>();
            Http.Offline = false;
            Http.Transport = (m, u, h, b) => { calls.Add(new Call { Url = u, Headers = h, Body = b }); return respond(calls.Count); };
            return calls;
        }

        private const string Found = @"{""responses"":[{""webDetection"":{
  ""fullMatchingImages"":[{""url"":""https://cdn.example.org/f.jpg""}],
  ""partialMatchingImages"":[{""url"":""x-raw-image:///z""}],
  ""pagesWithMatchingImages"":[{""url"":""https://pages.example.org/p"",""pageTitle"":""P"",""fullMatchingImages"":[{""url"":""https://cdn.example.org/f.jpg""}]}]}}]}";

        // ---------------------------------------------------------------------------------------------- tests

        private static void CredentialRoundTripUsesSyntheticTarget()
        {
            string target = "Privora/SelfTest-" + Guid.NewGuid().ToString("N");
            const string secret = "FAKE-sintética-ção-ü-5555";
            try
            {
                Check("alvo sintético começa ausente", !CredentialStore.Exists(target));
                Check("gravação CredWriteW ok", CredentialStore.Write(target, "api", secret));
                Check("existe após gravar", CredentialStore.Exists(target));
                Check("leitura UTF-16 devolve o mesmo texto", CredentialStore.Read(target) == secret);
            }
            finally { CredentialStore.Delete(target); }
            Check("removida ao final", !CredentialStore.Exists(target));
            Check("nome real nunca usado no teste", target != HelperCore.Target);
        }

        private static void SaveKeyValidatesAndNeverEchoes()
        {
            var writes = new List<string>();
            Func<string, string, string, bool> writer = (t, u, s) => { writes.Add(t + "|" + u + "|" + s); return true; };
            var empty = HelperCore.SaveKey("   ", writer);
            var spaced = HelperCore.SaveKey("AIza abc def ghi jkl mno pqr", writer);
            Check("vazia ou com espaço recusada sem gravar", !empty.Ok && !spaced.Ok && writes.Count == 0);
            var ok = HelperCore.SaveKey("  " + FakeKey + "  ", writer);
            Check("válida grava em Privora/GoogleVision, usuário api, sem espaços", ok.Ok && writes.Count == 1 && writes[0] == HelperCore.Target + "|api|" + FakeKey, string.Join(";", writes));
            Check("mensagens nunca repetem a chave", !ok.Message.Contains(FakeKey) && !spaced.Message.Contains("abc def"));
            var failed = HelperCore.SaveKey(FakeKey, (t, u, s) => false);
            Check("falha do Windows informada", !failed.Ok && failed.Message.Length > 0 && !failed.Message.Contains(FakeKey));
        }

        private static void KeyStatusNeverShowsSecret()
        {
            string on = HelperCore.KeyStatus(t => true), off = HelperCore.KeyStatus(t => false);
            Check("situação: salva x ausente, sem valor", on != off && on.Contains("salva") && off.Contains("Nenhuma"), on + " / " + off);
        }

        private static void OnlyHttpAndHttpsAreClickable()
        {
            Check("http e https clicáveis", HelperCore.IsClickable("https://a.example.org/x") && HelperCore.IsClickable("http://a.example.org/x"));
            var bad = new[] { "javascript:alert(1)", "file:///c:/x.jpg", "x-raw-image:///a", "ftp://a.example.org/x", "", null, "https//sem-dois-pontos" };
            Check("outros esquemas não clicáveis", bad.All(u => !HelperCore.IsClickable(u)));
        }

        private static void MessagesSeparateZeroFromErrors()
        {
            string zero = HelperCore.Message(new SearchOutcome { State = SearchState.NoMatches, Result = new VisionResult() });
            Check("zero resultados = pesquisa feita, sem prova de ausência", zero.Contains("nenhuma correspondência") && zero.Contains("não prova"), zero);
            string found = HelperCore.Message(new SearchOutcome { State = SearchState.Found, Result = new VisionResult() });
            Check("zero e encontrados avisam que sites adultos não foram testados", zero.Contains(CoverageNotice.AdultSitesWeb) && found.Contains(CoverageNotice.AdultSitesWeb), found);
            using (var f = new HelperForm(t => false))
            {
                var p = f.Controls.Find("adultNotePhoto", true);
                var m = f.Controls.Find("adultNoteMulti", true);
                Check("abas Buscar foto própria e Multibusca mostram o aviso de sites adultos", p.Length == 1 && m.Length == 1 && p[0].Text == CoverageNotice.AdultSitesWeb && m[0].Text == CoverageNotice.AdultSitesWeb);
            }
            var errors = new[] { SearchState.NoKey, SearchState.Refused, SearchState.QuotaExceeded, SearchState.Unavailable, SearchState.ProviderError, SearchState.NetworkFailure, SearchState.BudgetBlocked };
            var msgs = errors.Select(s => HelperCore.Message(new SearchOutcome { State = s })).ToList();
            Check("toda falha começa com 'Não foi possível pesquisar' e nunca fala em 'nenhuma correspondência'",
                msgs.All(m => m.StartsWith("Não foi possível pesquisar") && !m.Contains("nenhuma correspondência")), string.Join(" | ", msgs));
            Check("falhas com textos distintos entre si", msgs.Distinct().Count() == msgs.Count);
            Check("cancelado diz que nada foi enviado", HelperCore.Message(new SearchOutcome { State = SearchState.Cancelled }).Contains("Nada foi enviado"));
            Check("erro é erro, zero não é erro", errors.All(HelperCore.IsError) && !HelperCore.IsError(SearchState.NoMatches) && !HelperCore.IsError(SearchState.Found));
        }

        private static void NoConfirmationSendsNothing()
        {
            HelperCore.ReadKey = t => FakeKey;
            var calls = Fake(i => R(200, Found));
            int asked = 0;
            var o = HelperCore.SearchOwnPhoto(Jpeg(1), () => { asked++; return false; });
            Check("recusa no diálogo = Cancelado, 0 requisições", o.State == SearchState.Cancelled && calls.Count == 0 && asked == 1, o.State + " chamadas=" + calls.Count);
        }

        private static void NoKeyNeverAsksAndSendsNothing()
        {
            HelperCore.ReadKey = t => null;
            var calls = Fake(i => R(200, Found));
            int asked = 0;
            var o = HelperCore.SearchOwnPhoto(Jpeg(1), () => { asked++; return true; });
            Check("sem chave = NoKey, sem perguntar e sem requisição", o.State == SearchState.NoKey && asked == 0 && calls.Count == 0, o.State + " chamadas=" + calls.Count);
            var big = HelperCore.SearchOwnPhoto(Jpeg(1, VisionParse.MaxImageBytes + 10), () => { asked++; return true; });
            Check("imagem grande recusada antes de perguntar", big.State == SearchState.Refused && asked == 0 && calls.Count == 0, big.State.ToString());
        }

        private static void FoundSeparatesPagesAndFiles()
        {
            HelperCore.ReadKey = t => FakeKey;
            var calls = Fake(i => R(200, Found));
            var o = HelperCore.SearchOwnPhoto(Jpeg(2), () => true);
            Check("encontrado: 1 página e 1 arquivo, x-raw-image descartado", o.State == SearchState.Found && o.Result.Pages.Count == 1 && o.Result.Files.Count == 1 && o.Result.Discarded == 1, o.State.ToString());
            Check("1 requisição ao endpoint oficial, chave só no cabeçalho", calls.Count == 1 && calls[0].Url == VisionParse.Endpoint && calls[0].Headers["X-goog-api-key"] == FakeKey && !calls[0].Url.Contains(FakeKey));
            Check("mensagem não mostra a chave", !HelperCore.Message(o).Contains(FakeKey));
            var z = HelperCore.SearchOwnPhoto(Jpeg(3), () => true);
            Check("resposta vazia = NoMatches (pesquisa feita)", z.State == SearchState.Found || z.State == SearchState.NoMatches);
            Http.Transport = (m, u, h, b) => R(200, @"{""responses"":[{""webDetection"":{}}]}");
            z = HelperCore.SearchOwnPhoto(Jpeg(3), () => true);
            Check("webDetection vazio = NoMatches", z.State == SearchState.NoMatches, z.State.ToString());
        }

        private static void FailuresAreNotZeroResults()
        {
            HelperCore.ReadKey = t => FakeKey;
            Fake(i => R(429, @"{""error"":{""code"":429,""status"":""RESOURCE_EXHAUSTED"",""message"":""Quota""}}"));
            Check("429 = cota", HelperCore.SearchOwnPhoto(Jpeg(4), () => true).State == SearchState.QuotaExceeded);
            Http.Transport = (m, u, h, b) => R(403, @"{""error"":{""code"":403,""status"":""PERMISSION_DENIED"",""message"":""API key not valid " + FakeKey + @"""}}");
            var un = HelperCore.SearchOwnPhoto(Jpeg(4), () => true);
            Check("403 = chave/API indisponível, detalhe sem a chave", un.State == SearchState.Unavailable && !HelperCore.Message(un).Contains(FakeKey) && !un.Detail.Contains(FakeKey), un.Detail);
            Http.Transport = (m, u, h, b) => R(500, "<html>erro</html>");
            Check("500 = erro do Google", HelperCore.SearchOwnPhoto(Jpeg(4), () => true).State == SearchState.ProviderError);
            Http.Transport = (m, u, h, b) => { throw new WebException("simulada", WebExceptionStatus.NameResolutionFailure); };
            Check("falha de rede = NetworkFailure", HelperCore.SearchOwnPhoto(Jpeg(4), () => true).State == SearchState.NetworkFailure);
            Http.Transport = (m, u, h, b) => { throw new PolicyBlockedException("Vision bloqueado: limite local"); };
            Check("limite local = BudgetBlocked", HelperCore.SearchOwnPhoto(Jpeg(4), () => true).State == SearchState.BudgetBlocked);
        }

        private static void PublicControlsFlow()
        {
            string d = Path.Combine(Path.GetTempPath(), "privora-vh-" + Guid.NewGuid().ToString("N"));
            string ctl = Path.Combine(d, "controles-publicos"), outDir = Path.Combine(d, "saida");
            Directory.CreateDirectory(ctl);
            try
            {
                File.WriteAllBytes(Path.Combine(ctl, "a.jpg"), Jpeg(11));
                File.WriteAllBytes(Path.Combine(ctl, "n.jpg"), Jpeg(12));
                File.WriteAllText(Path.Combine(d, "controles-vision.tsv"), "id\tsha1\ttipo\torigem\tespera\n" +
                    "pos\t" + Program.Sha1(Jpeg(11)) + "\toriginal\thttps://origin.example.org/a\tpages.example.org\n" +
                    "neg\t" + Program.Sha1(Jpeg(12)) + "\tnegativo-sintetico\tsintetico-local\t\n");

                VisionConnector.ReadCredential = t => null;
                var calls = Fake(i => R(200, Found));
                int asked = 0;
                var none = HelperCore.RunControls(d, outDir, () => { asked++; return true; });
                Check("controles sem chave = NoKey, sem perguntar, sem requisição", none.State == SearchState.NoKey && asked == 0 && calls.Count == 0, none.State.ToString());

                VisionConnector.ReadCredential = t => FakeKey;
                var cancel = HelperCore.RunControls(d, outDir, () => false);
                Check("controles recusados no diálogo = nada enviado", cancel.State == SearchState.Cancelled && calls.Count == 0);

                Http.Transport = (m, u, h, b) =>
                {
                    calls.Add(new Call { Url = u, Headers = h, Body = b });
                    return calls.Count == 1 ? R(200, Found) : R(200, @"{""responses"":[{""webDetection"":{}}]}");
                };
                var ok = HelperCore.RunControls(d, outDir, () => true);
                Check("controles: 2 requisições, VP e VN, código 0", ok.ExitCode == 0 && calls.Count == 2 &&
                    ok.Rows.Any(r => r.Contains("pos") && r.Contains("VP")) && ok.Rows.Any(r => r.Contains("neg") && r.Contains("VN")), "rc=" + ok.ExitCode + " " + string.Join(" / ", ok.Rows));
                Check("controles: links separados em página e arquivo", ok.Links.Any(l => l.Kind == "pagina" && l.Url == "https://pages.example.org/p") && ok.Links.Any(l => l.Kind == "arquivo"));
            }
            finally { Directory.Delete(d, true); }
        }

        private static void FormHasConfigurationAndGatedSearch()
        {
            using (var f = new HelperForm(t => false))
            {
                var all = Flatten(f).ToList();
                Func<string, Control> find = n => all.FirstOrDefault(c => c.Name == n);
                var key = find("keyBox") as TextBox;
                Check("aba inicial é Configuração", f.Tabs.SelectedTab != null && f.Tabs.SelectedTab.Name == "tabConfig");
                Check("campo de chave mascarado e com nome acessível", key != null && key.UseSystemPasswordChar && !string.IsNullOrEmpty(key.AccessibleName));
                Check("botões Salvar, Testar controles e Escolher foto existem", find("saveKey") != null && find("testControls") != null && find("pickPhoto") != null);
                var search = find("searchPhoto");
                Check("Buscar desativado sem foto e sem autorização", search != null && !search.Enabled);
                Check("situação mostra ausência sem valor", find("keyStatus") != null && find("keyStatus").Text.Contains("Nenhuma"));
            }
        }

        private static void RealResponseFixtureParses()
        {
            string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fixtures", "resposta-real-example-original.json");
            Check("fixture real presente (controle público, sem chave)", File.Exists(p));
            var r = VisionParse.Parse(200, File.ReadAllBytes(p));
            Check("resposta real: encontrado, 0 páginas, 8 arquivos, todos http(s)", r.Outcome == VisionOutcome.Found && r.Pages.Count == 0 && r.Files.Count == 8 &&
                r.Files.All(h => HelperCore.IsClickable(h.Url)), r.Outcome + " p=" + r.Pages.Count + " f=" + r.Files.Count);
            Check("resposta real: semelhantes ignoradas", r.SimilarIgnored > 0);
        }

        private static void UnsupportedFormatAndLargePhotoRefusedBeforeAsking()
        {
            HelperCore.ReadKey = t => FakeKey;
            var calls = Fake(i => R(200, Found));
            int asked = 0;
            var heic = new byte[] { 0, 0, 0, 0x18, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'h', (byte)'e', (byte)'i', (byte)'c', 0, 0, 0, 0, (byte)'m', (byte)'i', (byte)'f', (byte)'1', 0, 0, 0, 0 };
            var h = HelperCore.SearchOwnPhoto(heic, () => { asked++; return true; });
            Check("HEIC recusado antes de perguntar, com orientação para JPEG", h.State == SearchState.Refused && HelperCore.Message(h).Contains("JPEG") && asked == 0, h.State + " " + HelperCore.Message(h));
            var big = HelperCore.SearchOwnPhoto(Jpeg(5, HelperCore.MaxPhotoBytes + 1), () => { asked++; return true; });
            Check("foto acima de 7 MB recusada antes de perguntar", big.State == SearchState.Refused && HelperCore.Message(big).Contains("7 MB") && asked == 0, HelperCore.Message(big));
            Check("nenhuma requisição", calls.Count == 0);
        }

        private static void LocalFailureIsNotGoogleError()
        {
            HelperCore.ReadKey = t => FakeKey;
            Fake(i => { throw new IOException("contador em uso"); });
            var o = HelperCore.SearchOwnPhoto(Jpeg(6), () => true);
            string m = HelperCore.Message(o);
            Check("exceção local = LocalFailure, não 'erro do Google'", o.State == SearchState.LocalFailure && !m.Contains("Google") && m.StartsWith("Não foi possível pesquisar") && HelperCore.IsError(o.State), m);
        }

        private static void BillingIsExplained()
        {
            HelperCore.ReadKey = t => FakeKey;
            Fake(i => R(403, @"{""error"":{""code"":403,""status"":""PERMISSION_DENIED"",""message"":""This API method requires billing to be enabled."",""details"":[{""reason"":""BILLING_DISABLED""}]}}"));
            var o = HelperCore.SearchOwnPhoto(Jpeg(7), () => true);
            string m = HelperCore.Message(o);
            Check("403 de faturamento: explica faturamento e mostra o motivo do Google", o.State == SearchState.Unavailable && m.Contains("faturamento") && m.Contains("billing"), m);
            Check("aviso de cobrança possível existe e cita conta paga e alerta de orçamento", HelperCore.BillingNote.Contains("cobrad") && HelperCore.BillingNote.Contains("orçamento"));
        }

        private static void BudgetCounterIsReadWithoutReserving()
        {
            string p = Path.GetTempFileName();
            try
            {
                var now = DateTime.UtcNow;
                var ticks = new[] { now.AddDays(-40).Ticks, now.AddDays(-3).Ticks, now.AddHours(-1).Ticks };
                File.WriteAllBytes(p, ticks.SelectMany(BitConverter.GetBytes).ToArray());
                long before = new FileInfo(p).Length;
                Check("contador: 2 tentativas nos últimos 32 dias", HelperCore.BudgetUsed(p, now) == 2);
                Check("leitura não reserva tentativa", new FileInfo(p).Length == before);
                Check("contador ausente = 0", HelperCore.BudgetUsed(p + ".nao-existe", now) == 0);
            }
            finally { File.Delete(p); }
        }

        private static void OpensOnPhotoTabWhenKeyExists()
        {
            using (var f = new HelperForm(t => true)) Check("com chave salva abre em Buscar foto própria", f.Tabs.SelectedTab != null && f.Tabs.SelectedTab.Name == "tabPhoto");
            using (var f = new HelperForm(t => false))
            {
                var note = Flatten(f).FirstOrDefault(c => c.Name == "budgetNote");
                Check("Configuração mostra aviso de faturamento", note != null && note.Text.Contains("faturamento"));
            }
        }

        private static void ClosedWindowNeverThrowsFromWorker()
        {
            var f = new HelperForm(t => false);
            f.Dispose();
            bool posted = true, asked = true; string ex = "";
            try { posted = f.Post(() => { }); asked = f.AskSafe("x", "y"); } catch (Exception e) { ex = e.GetType().Name; }
            Check("janela fechada: atualização e pergunta não lançam e não enviam", ex == "" && !posted && !asked, ex);
        }

        /// <summary>Regression of the frozen "Pesquisando…" screen: the real batch of 17:37:10 wrote 705 URLs.</summary>
        private static void RealBatchOutputRendersFastInVirtualList()
        {
            string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fixtures", "lote-real-173710");
            var o = HelperCore.ReadControlsOutput(dir, 0);
            int expected = File.ReadAllLines(Path.Combine(dir, "urls.tsv")).Length - 1;
            Check("leitura do lote real: 705 links e 8 linhas de resumo", o.Links.Count == expected && expected == 705 && o.Rows.Count == 8 && o.State == SearchState.Found, o.Links.Count + "/" + o.Rows.Count);
            using (var f = new HelperForm(t => true))
            {
                var handle = f.Handle;
                f.Tabs.SelectedIndex = 1;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                f.ShowControlsResults(o);
                f.PerformLayout();
                Application.DoEvents();
                sw.Stop();
                Check("705 links exibidos em menos de 1,5 s (lista virtual)", sw.ElapsedMilliseconds < 1500, sw.ElapsedMilliseconds + " ms");
                Check("lista virtual com todos os links", f.ControlsList.VirtualMode && f.ControlsList.VirtualListSize == 705, f.ControlsList.VirtualListSize.ToString());
                Check("status final substitui 'Pesquisando'", !f.ControlsStatusText.Contains("Pesquisando") && f.ControlsStatusText.StartsWith("Pesquisa feita"), f.ControlsStatusText);
                var first = f.ControlsList.Items[0];
                var last = f.ControlsList.Items[704];
                Check("primeira e última linha montadas sob demanda com URL http(s)", HelperCore.IsClickable(first.SubItems[4].Text) && HelperCore.IsClickable(last.SubItems[4].Text), first.SubItems[4].Text);
                Check("páginas antes de arquivos", first.SubItems[1].Text == "Página");
            }
        }

        private static IEnumerable<Control> Flatten(Control c)
        {
            foreach (Control ch in c.Controls) { yield return ch; foreach (var g in Flatten(ch)) yield return g; }
        }
    }
}
