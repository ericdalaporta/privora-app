using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Privora.NetProbe
{
    /// <summary>
    /// Contract tests of the Commons exact-copy search (list=allimages&amp;aisha1=), OFFLINE, on SYNTHETIC responses in the
    /// documented MediaWiki API format (mediawiki.org/wiki/API:Allimages). Not evidence of a real search.
    /// </summary>
    internal static class CommonsSha1SelfTest
    {
        private static int _pass, _fail;

        public static int Run()
        {
            Http.Offline = true;
            Program.Say("== Commons SHA-1: testes de contrato SIMULADOS (sem rede; não provam busca real)");
            _pass = _fail = 0;

            ParsesHitsWithDescriptionPage();
            EmptyListIsSearchedWithoutMatches();
            ApiErrorIsNotEmpty();
            NonJsonIsError();
            QueryUrlAcceptsOnlyAHexSha1();
            QueryUrlCarriesNothingButTheHash();
            Sha1OfBytesIsLowercaseHex();
            ScoringSeparatesOutcomes();
            EmptyQueryFolderIsAnErrorNotZeroResults();
            MissingAnswerKeyIsAnError();
            VariantIdenticalToOriginalKeepsOriginalAsExpected();

            Program.Say("Contrato: " + _pass + " ok, " + _fail + " falha(s).");
            return _fail == 0 ? 0 : 2;
        }

        private static void Check(string name, bool ok, string detail = null)
        {
            if (ok) _pass++; else _fail++;
            Program.Say((ok ? "  OK    " : "  FALHA ") + name + (ok || detail == null ? "" : " -> " + detail));
        }

        private static CommonsLookup P(string json) { return CommonsSha1.Parse(Encoding.UTF8.GetBytes(json)); }

        private static void ParsesHitsWithDescriptionPage()
        {
            var r = P(@"{""batchcomplete"":"""",""query"":{""allimages"":[
              {""name"":""Alpha.jpg"",""title"":""File:Alpha.jpg"",""url"":""https://upload.wikimedia.org/a/ab/Alpha.jpg"",""descriptionurl"":""https://commons.wikimedia.org/wiki/File:Alpha.jpg"",""sha1"":""aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa""},
              {""name"":""Alpha_dup.jpg"",""title"":""File:Alpha dup.jpg"",""url"":""https://upload.wikimedia.org/b/bc/Alpha_dup.jpg"",""descriptionurl"":""https://commons.wikimedia.org/wiki/File:Alpha_dup.jpg"",""sha1"":""aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa""}]}}");
            Check("consulta válida", r.Ok, r.Error);
            Check("2 resultados (duplicatas no Commons)", r.Hits.Count == 2, r.Hits.Count.ToString());
            Check("página de descrição e arquivo separados", r.Hits.Count > 0 && r.Hits[0].DescriptionUrl == "https://commons.wikimedia.org/wiki/File:Alpha.jpg" && r.Hits[0].FileUrl.StartsWith("https://upload.wikimedia.org/"));
            Check("título preservado", r.Hits.Count > 0 && r.Hits[0].Title == "File:Alpha.jpg");
        }

        private static void EmptyListIsSearchedWithoutMatches()
        {
            var r = P(@"{""batchcomplete"":"""",""query"":{""allimages"":[]}}");
            Check("lista vazia = consulta feita, 0 resultados", r.Ok && r.Hits.Count == 0, r.Error);
        }

        private static void ApiErrorIsNotEmpty()
        {
            var r = P(@"{""error"":{""code"":""maxlag"",""info"":""Waiting for a database server: 7 seconds lagged.""},""servedby"":""mw1""}");
            Check("erro da API (maxlag) NÃO é 'sem resultados'", !r.Ok && r.Error.Contains("maxlag"), r.Error);
        }

        private static void NonJsonIsError()
        {
            var r = CommonsSha1.Parse(Encoding.UTF8.GetBytes("<html>Too many requests</html>"));
            Check("corpo não JSON = erro", !r.Ok);
        }

        private static void QueryUrlAcceptsOnlyAHexSha1()
        {
            bool refusedName = false, refusedShort = false;
            try { CommonsSha1.QueryUrl("File:Example.jpg"); } catch (ArgumentException) { refusedName = true; }
            try { CommonsSha1.QueryUrl("abc123"); } catch (ArgumentException) { refusedShort = true; }
            Check("consulta recusa nome de arquivo como entrada", refusedName);
            Check("consulta recusa hash inválido", refusedShort);
        }

        private static void QueryUrlCarriesNothingButTheHash()
        {
            string sha = "0123456789abcdef0123456789abcdef01234567";
            string u = CommonsSha1.QueryUrl(sha.ToUpperInvariant());
            Check("URL usa list=allimages&aisha1=<hash minúsculo>", u.Contains("list=allimages") && u.Contains("aisha1=" + sha), u);
            Check("URL não usa titles/aifrom/aiprefix", !u.Contains("titles=") && !u.Contains("aifrom") && !u.Contains("aiprefix"), u);
            Check("URL pede maxlag (etiqueta da API)", u.Contains("maxlag="), u);
            Check("host permitido", Http.IsAllowed(u));
        }

        private static void Sha1OfBytesIsLowercaseHex()
        {
            Check("SHA-1 de 'abc'", CommonsSha1.Sha1Hex(Encoding.ASCII.GetBytes("abc")) == "a9993e364706816aba3e25717850c26c9cd0d89d");
        }

        private static void EmptyQueryFolderIsAnErrorNotZeroResults()
        {
            string d = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "privora-selftest-vazia-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(d);
            int rc;
            try { rc = CommonsSha1.Query(d, d); } finally { System.IO.Directory.Delete(d, true); }
            Check("pasta de consultas vazia = erro (não 'consulta feita')", rc == 1, "rc=" + rc);
        }

        private static void MissingAnswerKeyIsAnError()
        {
            string d = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "privora-selftest-semgab-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(d);
            int rc = -1; string ex = "";
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(d, "r.tsv"), "id\n"); rc = CommonsSha1.ScoreRun(System.IO.Path.Combine(d, "r.tsv"), d, d); }
            catch (Exception e) { ex = e.GetType().Name; }
            finally { System.IO.Directory.Delete(d, true); }
            Check("gabarito ausente = erro tratado", rc == 1 && ex == "", "rc=" + rc + " " + ex);
        }

        // Regression (2026-12-12 run): a Commons "thumbnail" of an image narrower than the requested width is the original
        // file itself, so labelling it "absent" made a false FP. The label must come from the bytes.
        private static void VariantIdenticalToOriginalKeepsOriginalAsExpected()
        {
            var orig = Encoding.ASCII.GetBytes("bytes-originais");
            Check("variante idêntica herda a página do original", CommonsSha1.VariantExpectation(orig, orig, "File:Alpha.jpg") == "File:Alpha.jpg");
            Check("variante diferente fica como ausente", CommonsSha1.VariantExpectation(Encoding.ASCII.GetBytes("outros"), orig, "File:Alpha.jpg") == "");
        }

        private static void ScoringSeparatesOutcomes()
        {
            var hit = new List<CommonsHit> { new CommonsHit { Title = "File:Alpha.jpg" } };
            var none = new List<CommonsHit>();
            Check("positivo achado = TP", CommonsSha1.Score("File:Alpha.jpg", true, hit) == "TP");
            Check("positivo não achado = FN", CommonsSha1.Score("File:Alpha.jpg", true, none) == "FN");
            Check("positivo com página errada = FP", CommonsSha1.Score("File:Beta.jpg", true, hit) == "FP");
            Check("ausente sem resultado = TN", CommonsSha1.Score("", true, none) == "TN");
            Check("ausente com resultado = FP", CommonsSha1.Score("", true, hit) == "FP");
            Check("consulta com erro = ERRO (não conta como TN)", CommonsSha1.Score("", false, none) == "ERRO");
        }
    }
}
