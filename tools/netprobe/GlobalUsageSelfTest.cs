using System;
using System.IO;
using System.Linq;
using System.Text;

namespace Privora.NetProbe
{
    /// <summary>
    /// Contract tests, OFFLINE, on SYNTHETIC responses in the documented formats of prop=globalusage
    /// (mediawiki.org/wiki/Extension:GlobalUsage/API) and prop=images (mediawiki.org/wiki/API:Images), plus the
    /// Wikimedia User-Agent contact gate. Not evidence of any real usage.
    /// </summary>
    internal static class GlobalUsageSelfTest
    {
        private static int _pass, _fail;

        public static int Run()
        {
            Http.Offline = true;
            Program.Say("== Commons globalusage e incorporação: testes de contrato SIMULADOS (sem rede; não provam uso real)");
            _pass = _fail = 0;

            ParsesUsesWithWikiNamespaceAndContinue();
            ZeroUsesIsNotMissingFile();
            MissingFileIsAnError();
            ApiErrorIsNotZeroUses();
            QueryUrlOnlyForFileTitles();
            TitlesComeOnlyFromSha1HitsNotFromAnswerKey();
            ArticleVersusOtherNamespace();
            EmbedCheckMatchesLocalizedNamespace();
            EmbedCheckWithoutImagesIsNotEmbedded();
            EmbedQueryOnlyOnWikimediaProjects();
            WikimediaWithoutContactIsBlockedBeforeNetwork();
            NonWikimediaHostIsNotGated();
            ContactValidation();
            UserAgentCarriesContactOnlyWhenSet();

            Program.Say("Contrato: " + _pass + " ok, " + _fail + " falha(s).");
            return _fail == 0 ? 0 : 2;
        }

        private static void Check(string name, bool ok, string detail = null)
        {
            if (ok) _pass++; else _fail++;
            Program.Say((ok ? "  OK    " : "  FALHA ") + name + (ok || detail == null ? "" : " -> " + detail));
        }

        private static GlobalUsageResult GU(string json) { return GlobalUsage.Parse(Encoding.UTF8.GetBytes(json)); }

        private static void ParsesUsesWithWikiNamespaceAndContinue()
        {
            var r = GU(@"{""continue"":{""gucontinue"":""Alpha.jpg|ptwiki|123"",""continue"":""||""},""query"":{""pages"":[{""pageid"":1,""ns"":6,""title"":""File:Alpha.jpg"",""globalusage"":[
              {""title"":""Exemplo"",""wiki"":""pt.wikipedia.org"",""url"":""https://pt.wikipedia.org/wiki/Exemplo"",""ns"":""0""},
              {""title"":""User:Alguem"",""wiki"":""en.wikipedia.org"",""url"":""https://en.wikipedia.org/wiki/User:Alguem"",""ns"":""2""}]}]}}");
            Check("consulta válida", r.Ok, r.Error);
            Check("2 usos", r.Uses.Count == 2, r.Uses.Count.ToString());
            Check("wiki, página e namespace", r.Uses.Count > 0 && r.Uses[0].Wiki == "pt.wikipedia.org" && r.Uses[0].Url == "https://pt.wikipedia.org/wiki/Exemplo" && r.Uses[0].Ns == 0);
            Check("token de continuação guardado", r.Continue == "Alpha.jpg|ptwiki|123", r.Continue);
        }

        private static void ZeroUsesIsNotMissingFile()
        {
            var r = GU(@"{""batchcomplete"":true,""query"":{""pages"":[{""pageid"":1,""ns"":6,""title"":""File:Alpha.jpg"",""globalusage"":[]}]}}");
            Check("0 usos = consulta feita, arquivo existe", r.Ok && !r.Missing && r.Uses.Count == 0, r.Error);
        }

        private static void MissingFileIsAnError()
        {
            var r = GU(@"{""query"":{""pages"":[{""ns"":6,""title"":""File:Nao existe.jpg"",""missing"":true}]}}");
            Check("arquivo inexistente NÃO é '0 usos'", !r.Ok && r.Missing, r.Error);
        }

        private static void ApiErrorIsNotZeroUses()
        {
            var r = GU(@"{""error"":{""code"":""maxlag"",""info"":""lagged""}}");
            Check("erro da API = erro", !r.Ok && r.Error.Contains("maxlag"), r.Error);
            Check("corpo não JSON = erro", !GlobalUsage.Parse(Encoding.UTF8.GetBytes("<html/>")).Ok);
        }

        private static void QueryUrlOnlyForFileTitles()
        {
            bool refused = false;
            try { GlobalUsage.QueryUrl("Exemplo", null); } catch (ArgumentException) { refused = true; }
            Check("só aceita título File:", refused);
            string u = GlobalUsage.QueryUrl("File:Felis catus-cat on snow.jpg", "a|b|1");
            Check("URL: prop=globalusage, guprop=url|namespace, maxlag, formatversion=2", u.Contains("prop=globalusage") && u.Contains("guprop=url%7Cnamespace") && u.Contains("maxlag=5") && u.Contains("formatversion=2"), u);
            Check("URL: título codificado e continuação", u.Contains("titles=File%3AFelis%20catus-cat%20on%20snow.jpg") && u.Contains("gucontinue=a%7Cb%7C1"), u);
        }

        private static void TitlesComeOnlyFromSha1HitsNotFromAnswerKey()
        {
            string d = Path.Combine(Path.GetTempPath(), "privora-gu-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            try
            {
                string res = Path.Combine(d, "resultados.tsv");
                File.WriteAllLines(res, new[]
                {
                    "id\tsha1\tconsulta_ok\terro\tn\ttitulos\tpaginas\tpagina_http\tarquivo_sha256_igual",
                    "q01\taaa\tsim\t\t0\t\t\t\t",
                    "q02\tbbb\tsim\t\t1\tFile:Alpha.jpg\thttps://commons.wikimedia.org/wiki/File:Alpha.jpg\t200\tsim",
                    "q03\tccc\tnão\tErro da API: maxlag\t0\t\t\t\t",
                    "q04\tddd\tsim\t\t2\tFile:Alpha.jpg|File:Beta.jpg\tx|y\t200|200\tsim|sim"
                });
                File.WriteAllLines(Path.Combine(d, "gabarito.tsv"), new[] { "id\tesperado\ttipo\torigem", "q01\tFile:Gabarito.jpg\toriginal\tx" });
                var titles = GlobalUsage.TitlesFromSha1Results(res);
                Check("títulos só das consultas SHA-1 com resultado, sem repetição", titles.SequenceEqual(new[] { "File:Alpha.jpg", "File:Beta.jpg" }), string.Join(",", titles));
                Check("gabarito ao lado não é lido", !titles.Contains("File:Gabarito.jpg"));
            }
            finally { Directory.Delete(d, true); }
        }

        private static void ArticleVersusOtherNamespace()
        {
            Check("ns 0 = artigo", new GlobalUse { Ns = 0 }.Kind == UseKind.Article);
            Check("ns 2 = outra página", new GlobalUse { Ns = 2 }.Kind == UseKind.OtherPage);
        }

        private static void EmbedCheckMatchesLocalizedNamespace()
        {
            var r = EmbedCheck.Parse(Encoding.UTF8.GetBytes(@"{""query"":{""pages"":[{""pageid"":9,""ns"":0,""title"":""Gato"",""images"":[{""ns"":6,""title"":""Ficheiro:Felis catus-cat on snow.jpg""}]}]}}"), "File:Felis_catus-cat_on_snow.jpg");
            Check("incorporação reconhecida com namespace traduzido", r.Ok && r.Embedded, r.Error);
        }

        private static void EmbedCheckWithoutImagesIsNotEmbedded()
        {
            var a = EmbedCheck.Parse(Encoding.UTF8.GetBytes(@"{""query"":{""pages"":[{""pageid"":9,""ns"":0,""title"":""Gato""}]}}"), "File:Alpha.jpg");
            var b = EmbedCheck.Parse(Encoding.UTF8.GetBytes(@"{""query"":{""pages"":[{""ns"":0,""title"":""Gato"",""missing"":true}]}}"), "File:Alpha.jpg");
            var c = EmbedCheck.Parse(Encoding.UTF8.GetBytes(@"{""query"":{""pages"":[{""pageid"":9,""ns"":0,""title"":""Gato"",""images"":[{""ns"":6,""title"":""File:Beta.jpg""}]}]}}"), "File:Alpha.jpg");
            Check("página sem a imagem = não incorporada", a.Ok && !a.Embedded);
            Check("página inexistente = erro", !b.Ok);
            Check("outra imagem não conta", c.Ok && !c.Embedded);
        }

        private static void EmbedQueryOnlyOnWikimediaProjects()
        {
            string u = EmbedCheck.QueryUrl("pt.wikipedia.org", "Gato", "File:Alpha.jpg");
            Check("URL de conferência: prop=images com imimages", u.StartsWith("https://pt.wikipedia.org/w/api.php?") && u.Contains("prop=images") && u.Contains("imimages=File%3AAlpha.jpg"), u);
            bool refused = false;
            try { EmbedCheck.QueryUrl("wikipedia.org.example.com", "Gato", "File:Alpha.jpg"); } catch (ArgumentException) { refused = true; }
            Check("recusa host fora dos projetos Wikimedia", refused);
            Check("lista permitida aceita projeto Wikimedia e recusa imitação", Http.IsAllowed("https://pt.wikipedia.org/w/api.php") && !Http.IsAllowed("https://pt.wikipedia.org.example.com/x"));
        }

        private static void WikimediaWithoutContactIsBlockedBeforeNetwork()
        {
            string saved = Http.Contact; int before = Http.Requests;
            Http.Contact = null;
            string got = "nenhuma";
            try { Http.Get("https://commons.wikimedia.org/w/api.php?action=query", null); }
            catch (Exception ex) { got = ex.GetType().Name; }
            finally { Http.Contact = saved; }
            Check("Wikimedia sem contato = bloqueado pela política antes da rede", got == "PolicyBlockedException" && Http.Requests == before, got);
        }

        private static void NonWikimediaHostIsNotGated()
        {
            string saved = Http.Contact; Http.Contact = null;
            string got = "nenhuma";
            try { Http.Get("https://vision.googleapis.com/v1/images:annotate", null); }
            catch (Exception ex) { got = ex.GetType().Name; }
            finally { Http.Contact = saved; }
            Check("host não Wikimedia não passa pela trava de contato (chega ao modo desconectado)", got == "InvalidOperationException", got);
        }

        private static void ContactValidation()
        {
            Check("contato válido: URL https", Http.IsValidContact("https://example.org/operador"));
            Check("contato válido: e-mail", Http.IsValidContact("operador@example.org"));
            Check("contato válido: usuário wiki", Http.IsValidContact("wikipedia:pt; User:Exemplo"));
            Check("contato inválido: vazio, quebra de linha, parênteses, não Latin-1",
                !Http.IsValidContact("") && !Http.IsValidContact("a@b.org\r\nX-Evil: 1") && !Http.IsValidContact("a@b.org) (x") && !Http.IsValidContact("ação@exemplo.org中"));
            Check("contato inválido: texto sem e-mail, URL ou usuário", !Http.IsValidContact("sem contato"));
        }

        private static void UserAgentCarriesContactOnlyWhenSet()
        {
            string saved = Http.Contact;
            try
            {
                Http.Contact = "operador@example.org";
                string a = Http.UserAgentFor("https://commons.wikimedia.org/w/api.php");
                Http.Contact = null;
                string b = Http.UserAgentFor("https://vision.googleapis.com/v1/images:annotate");
                Check("User-Agent Wikimedia com contato e 'bot'", a.Contains("(operador@example.org)") && a.ToLowerInvariant().Contains("bot"), a);
                Check("User-Agent sem contato não inventa contato", !b.Contains("@") && !b.Contains("http"), b);
            }
            finally { Http.Contact = saved; }
        }
    }
}
