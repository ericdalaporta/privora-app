using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace Privora.NetProbe
{
    /// <summary>
    /// OFFLINE contract tests of the Vision batch proof (vision-controls + vision-batch). Images are synthetic bytes made
    /// here; the provider is replaced by Http.Transport, so no request can leave the machine. Responses follow the
    /// documented AnnotateImageResponse schema and use reserved example.* domains. Never evidence of a real search.
    /// </summary>
    internal static class VisionBatchSelfTest
    {
        private static int _pass, _fail;
        private const string FakeKey = "AIzaSyFAKE-batch-secret-3333333333333";

        public static int Run()
        {
            Http.Offline = true;
            Program.Say("== Cloud Vision em lote: testes de contrato SIMULADOS (sem rede; não provam busca real)");
            _pass = _fail = 0;
            string budgetDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "privora-orcamento-lote-" + Guid.NewGuid().ToString("N"));
            VisionBudget.PathOverride = System.IO.Path.Combine(budgetDir, "vision.bin"); // never the real counter
            T("manifesto", ManifestIsValidatedStrictly);
            T("localização por conteúdo", ControlsAreLocatedByContentNotName);
            T("cópia durável", StageCopiesOnlyListedControls);
            T("simulação", DryRunSendsNothing);
            T("sem chave", SendWithoutKeyStopsBeforeNetwork);
            T("integridade", MissingOrAlteredControlStopsBeforeNetwork);
            T("fluxo completo", FullFlowSeparatesPagesFilesAndFailures);
            T("cota", QuotaStopsTheBatchAndMarksTheRestNotSearched);
            VisionBudget.PathOverride = null;
            try { if (System.IO.Directory.Exists(budgetDir)) System.IO.Directory.Delete(budgetDir, true); } catch (System.IO.IOException) { }
            Program.Say("Contrato (lote): " + _pass + " ok, " + _fail + " falha(s).");
            return _fail == 0 ? 0 : 2;
        }

        private static void T(string name, Action a)
        {
            try { a(); }
            catch (Exception e) { Check(name + " (exceção)", false, e.GetType().Name + ": " + e.Message); }
            finally { Http.Transport = null; Http.Offline = true; }
        }

        private static void Check(string name, bool ok, string detail = null)
        {
            if (ok) _pass++; else _fail++;
            Program.Say((ok ? "  OK    " : "  FALHA ") + name + (ok || detail == null ? "" : " -> " + detail));
        }

        // ---------------------------------------------------------------- fixtures

        private static byte[] Jpeg(byte seed)
        {
            var b = new List<byte> { 0xFF, 0xD8, 0xFF, 0xE0, 0, 16, 0x4A, 0x46, 0x49, 0x46, 0, 1 };
            for (int i = 0; i < 64; i++) b.Add((byte)(seed * 31 + i));
            b.Add(0xFF); b.Add(0xD9);
            return b.ToArray();
        }

        private static string NewDir(string tag)
        {
            string d = Path.Combine(Path.GetTempPath(), "privora-vb-" + tag + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        /// <summary>Folder with controls A (positive), B (negative), C (positive) under opaque names, plus an unlisted file.</summary>
        private static string Fixture(out string manifestPath, out byte[] unlisted)
        {
            string d = NewDir("ctl");
            File.WriteAllBytes(Path.Combine(d, "x1.jpg"), Jpeg(1));
            File.WriteAllBytes(Path.Combine(d, "x2.jpg"), Jpeg(2));
            File.WriteAllBytes(Path.Combine(d, "x3.jpg"), Jpeg(3));
            unlisted = Jpeg(9);
            File.WriteAllBytes(Path.Combine(d, "nao-listado.jpg"), unlisted);
            manifestPath = Path.Combine(d, "manifesto.tsv");
            File.WriteAllText(manifestPath,
                "id\tsha1\ttipo\torigem\tespera\n" +
                "ctl-a\t" + Program.Sha1(Jpeg(1)) + "\toriginal\thttps://origin.example.org/a\ta-control\n" +
                "ctl-b\t" + Program.Sha1(Jpeg(2)) + "\tnegativo-sintetico\thttps://origin.example.org/none\t\n" +
                "ctl-c\t" + Program.Sha1(Jpeg(3)) + "\trecomprimida\thttps://origin.example.org/c\tc-control\n", new UTF8Encoding(false));
            return d;
        }

        private sealed class Call { public string Method, Url; public IDictionary<string, string> Headers; public byte[] Body; }

        private static List<Call> Fake(Func<int, Http.Response> respond)
        {
            var calls = new List<Call>();
            Http.Offline = false;
            Http.Transport = (m, u, h, b) =>
            {
                calls.Add(new Call { Method = m, Url = u, Headers = h, Body = b });
                return respond(calls.Count);
            };
            return calls;
        }

        private static Http.Response R(int status, string json) { return new Http.Response { Status = status, Body = Encoding.UTF8.GetBytes(json), Ms = 1 }; }

        private static string LogSince(int n) { return string.Join("\n", Program.LogLines.Skip(n)); }

        private static string AllText(string dir)
        {
            return string.Join("\n", Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Where(p => !p.EndsWith(".jpg")).Select(File.ReadAllText));
        }

        private static string[] Row(string tsv, string id)
        {
            var line = File.ReadAllLines(tsv).FirstOrDefault(l => l.StartsWith(id + "\t", StringComparison.Ordinal));
            return line == null ? new string[0] : line.Split('\t');
        }

        // ---------------------------------------------------------------- tests

        private static void ManifestIsValidatedStrictly()
        {
            string h = "id\tsha1\ttipo\torigem\tespera\n";
            string sha = new string('a', 40);
            var ok = VisionControls.ParseManifest(h + "x\t" + sha + "\toriginal\thttps://o.example.org/x\tx\ny\t" + new string('b', 40) + "\tnegativo-sintetico\thttps://o.example.org/y\t\n");
            Check("manifesto válido: 2 controles, negativo sem expectativa", ok.Count == 2 && !ok[0].IsNegative && ok[1].IsNegative);
            Func<string, bool> bad = text => { try { VisionControls.ParseManifest(text); return false; } catch (FormatException) { return true; } };
            Check("SHA-1 inválido recusado", bad(h + "x\tzz\toriginal\thttps://o.example.org/x\tx\n"));
            Check("origem sem https recusada", bad(h + "x\t" + sha + "\toriginal\thttp://o.example.org/x\tx\n"));
            Check("id repetido recusado", bad(h + "x\t" + sha + "\toriginal\thttps://o.example.org/x\tx\nx\t" + new string('c', 40) + "\toriginal\thttps://o.example.org/x\tx\n"));
            Check("manifesto vazio recusado", bad(h));
            var neg = VisionControls.ParseManifest(h + "n\t" + sha + "\tnegativo-sintetico\tsintetico-local\t\n");
            Check("origem 'sintetico-local' aceita para negativo", neg.Count == 1 && neg[0].IsNegative);
            Check("origem 'sintetico-local' recusada para positivo", bad(h + "p\t" + sha + "\toriginal\tsintetico-local\tp\n"));
        }

        private static void ControlsAreLocatedByContentNotName()
        {
            string m; byte[] u;
            string d = Fixture(out m, out u);
            try
            {
                var loc = VisionControls.Locate(VisionControls.ParseManifest(File.ReadAllText(m)), d);
                Check("3 controles achados pelos bytes (nomes opacos)", loc.Found.Count == 3 && loc.Missing.Count == 0, "achados=" + loc.Found.Count);
                Check("arquivo fora do manifesto é ignorado", loc.Ignored.Count == 1 && loc.Ignored[0] == "nao-listado.jpg", string.Join(",", loc.Ignored));
                File.WriteAllBytes(Path.Combine(d, "x3.jpg"), Jpeg(7));
                loc = VisionControls.Locate(VisionControls.ParseManifest(File.ReadAllText(m)), d);
                Check("bytes alterados = controle faltando", loc.Missing.Count == 1 && loc.Missing[0].Id == "ctl-c");
            }
            finally { Directory.Delete(d, true); }
        }

        private static void StageCopiesOnlyListedControls()
        {
            string m; byte[] u;
            string d = Fixture(out m, out u), to = NewDir("dur");
            try
            {
                int rc = VisionControls.Stage(m, d, to);
                var names = Directory.GetFiles(to).Select(Path.GetFileName).OrderBy(x => x).ToArray();
                Check("cópia durável: código 0 e só os listados, com nome = id", rc == 0 && names.SequenceEqual(new[] { "ctl-a.jpg", "ctl-b.jpg", "ctl-c.jpg" }), "rc=" + rc + " " + string.Join(",", names));
                Check("cópia preserva os bytes", Program.Sha1(File.ReadAllBytes(Path.Combine(to, "ctl-a.jpg"))) == Program.Sha1(Jpeg(1)));
                File.Delete(Path.Combine(d, "x2.jpg"));
                string to2 = NewDir("dur2");
                int rc2 = VisionControls.Stage(m, d, to2);
                Check("cópia com controle faltando = código 1", rc2 == 1, "rc=" + rc2);
                Directory.Delete(to2, true);
            }
            finally { Directory.Delete(d, true); Directory.Delete(to, true); }
        }

        private static void DryRunSendsNothing()
        {
            string m; byte[] u;
            string d = Fixture(out m, out u), o = NewDir("out");
            var saved = VisionConnector.ReadCredential;
            try
            {
                VisionConnector.ReadCredential = n => FakeKey;
                var calls = Fake(i => R(200, "{}"));
                int rc = VisionBatch.Run(m, d, o, false, 50);
                Check("lote sem --send = simulação (código 4)", rc == 4, "rc=" + rc);
                Check("simulação: nenhuma requisição", calls.Count == 0, "chamadas=" + calls.Count);
                Check("simulação registrada por controle", Row(Path.Combine(o, "resultados.tsv"), "ctl-a").Contains("SIMULACAO"));
            }
            finally { VisionConnector.ReadCredential = saved; Directory.Delete(d, true); Directory.Delete(o, true); }
        }

        private static void SendWithoutKeyStopsBeforeNetwork()
        {
            string m; byte[] u;
            string d = Fixture(out m, out u), o = NewDir("out");
            var saved = VisionConnector.ReadCredential;
            try
            {
                VisionConnector.ReadCredential = n => null;
                var calls = Fake(i => R(200, "{}"));
                int mark = Program.LogLines.Count;
                int rc = VisionBatch.Run(m, d, o, true, 50);
                string log = LogSince(mark);
                Check("lote --send sem chave = BLOQUEADO (código 6)", rc == 6 && log.Contains("BLOQUEADO"), "rc=" + rc);
                Check("sem chave: nenhuma requisição", calls.Count == 0, "chamadas=" + calls.Count);
                Check("sem chave não vira 'sem correspondências' nem 'pesquisa realizada'", !log.Contains("SEM CORRESPONDÊNCIAS") && !log.Contains("PESQUISA REALIZADA"), log);
            }
            finally { VisionConnector.ReadCredential = saved; Directory.Delete(d, true); Directory.Delete(o, true); }
        }

        private static void MissingOrAlteredControlStopsBeforeNetwork()
        {
            string m; byte[] u;
            string d = Fixture(out m, out u), o = NewDir("out");
            var saved = VisionConnector.ReadCredential;
            try
            {
                File.WriteAllBytes(Path.Combine(d, "x1.jpg"), Jpeg(8));
                VisionConnector.ReadCredential = n => FakeKey;
                var calls = Fake(i => R(200, "{}"));
                int rc = VisionBatch.Run(m, d, o, true, 50);
                Check("controle alterado = código 1, mesmo com chave", rc == 1, "rc=" + rc);
                Check("controle alterado: nenhuma requisição", calls.Count == 0, "chamadas=" + calls.Count);
            }
            finally { VisionConnector.ReadCredential = saved; Directory.Delete(d, true); Directory.Delete(o, true); }
        }

        private const string FoundA = @"{""responses"":[{""webDetection"":{
  ""fullMatchingImages"":[{""url"":""https://cdn.example.org/img/a-control.jpg""}],
  ""partialMatchingImages"":[{""url"":""x-raw-image:///abc""}],
  ""visuallySimilarImages"":[{""url"":""https://similar.example.net/other.jpg""}],
  ""pagesWithMatchingImages"":[{""url"":""https://pages.example.org/post/a-control"",""pageTitle"":""<b>A</b> control"",
     ""fullMatchingImages"":[{""url"":""https://cdn.example.org/img/a-control.jpg""}]}]}}]}";

        private static void FullFlowSeparatesPagesFilesAndFailures()
        {
            string m; byte[] u;
            string d = Fixture(out m, out u), o = NewDir("out");
            var saved = VisionConnector.ReadCredential;
            try
            {
                VisionConnector.ReadCredential = n => FakeKey;
                var calls = Fake(i =>
                {
                    if (i == 1) return R(200, FoundA);
                    if (i == 2) return R(200, @"{""responses"":[{""webDetection"":{}}]}");
                    throw new WebException("simulada: conexão recusada", WebExceptionStatus.ConnectFailure);
                });
                int mark = Program.LogLines.Count;
                int rc = VisionBatch.Run(m, d, o, true, 50);
                string log = LogSince(mark);
                string res = Path.Combine(o, "resultados.tsv"), urls = File.ReadAllText(Path.Combine(o, "urls.tsv"));

                Check("3 requisições, todas POST ao endpoint oficial", calls.Count == 3 && calls.All(c => c.Method == "POST" && c.Url == VisionParse.Endpoint), "chamadas=" + calls.Count);
                Check("chave só no cabeçalho, nunca na URL", calls.All(c => c.Headers != null && c.Headers.ContainsKey("X-goog-api-key") && !c.Url.Contains("key=")));
                string unlistedB64 = Convert.ToBase64String(u);
                Check("arquivo fora do manifesto nunca é enviado", calls.All(c => !Encoding.UTF8.GetString(c.Body).Contains(unlistedB64)));
                Check("página separada como 'pagina'", urls.Contains("ctl-a\tpagina\tcompleta\thttps://pages.example.org/post/a-control"), urls);
                Check("arquivo separado como 'arquivo'", urls.Contains("ctl-a\tarquivo\tcompleta\thttps://cdn.example.org/img/a-control.jpg"), urls);
                Check("x-raw-image e semelhantes não entram", !urls.Contains("x-raw-image") && !urls.Contains("similar.example.net"), urls);
                Check("positivo encontrado = VP", Row(res, "ctl-a").Contains("VP"), string.Join("|", Row(res, "ctl-a")));
                Check("negativo sem URLs = VN e SEM_CORRESPONDENCIAS", Row(res, "ctl-b").Contains("VN") && Row(res, "ctl-b").Contains("SEM_CORRESPONDENCIAS"), string.Join("|", Row(res, "ctl-b")));
                var c3 = Row(res, "ctl-c");
                Check("falha de rede NÃO é 'sem correspondências'", c3.Contains("NAO_PESQUISADO") && !c3.Contains("SEM_CORRESPONDENCIAS") && c3.Any(x => x.Contains("falha de rede")), string.Join("|", c3));
                Check("lote com falha de rede = código 3", rc == 3, "rc=" + rc);
                Check("chave ausente de relatórios e respostas gravadas", !AllText(o).Contains(FakeKey) && !log.Contains(FakeKey));
            }
            finally { VisionConnector.ReadCredential = saved; Directory.Delete(d, true); Directory.Delete(o, true); }
        }

        private static void QuotaStopsTheBatchAndMarksTheRestNotSearched()
        {
            string m; byte[] u;
            string d = Fixture(out m, out u), o = NewDir("out");
            var saved = VisionConnector.ReadCredential;
            try
            {
                VisionConnector.ReadCredential = n => FakeKey;
                var calls = Fake(i => R(429, @"{""error"":{""code"":429,""message"":""Quota exceeded"",""status"":""RESOURCE_EXHAUSTED""}}"));
                int rc = VisionBatch.Run(m, d, o, true, 50);
                string res = Path.Combine(o, "resultados.tsv");
                Check("cota esgotada = código 5", rc == 5, "rc=" + rc);
                Check("cota: para após a 1ª requisição", calls.Count == 1, "chamadas=" + calls.Count);
                Check("todos marcados NAO_PESQUISADO, nenhum SEM_CORRESPONDENCIAS",
                    new[] { "ctl-a", "ctl-b", "ctl-c" }.All(id => Row(res, id).Contains("NAO_PESQUISADO") && !Row(res, id).Contains("SEM_CORRESPONDENCIAS")),
                    File.ReadAllText(res));
            }
            finally { VisionConnector.ReadCredential = saved; Directory.Delete(d, true); Directory.Delete(o, true); }
        }
    }
}
