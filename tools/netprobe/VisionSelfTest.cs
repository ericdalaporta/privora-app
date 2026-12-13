using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Privora.NetProbe
{
    /// <summary>
    /// Contract tests of the Cloud Vision Web Detection adapter, run OFFLINE (Http.Offline = true) on SYNTHETIC responses
    /// written from the documented response schema (cloud.google.com/vision/docs/reference/rest/v1/AnnotateImageResponse).
    /// They prove parsing and state handling only; they are never evidence of a real search.
    /// URLs use the reserved example.* domains.
    /// </summary>
    internal static class VisionSelfTest
    {
        private static int _pass, _fail;

        public static int Run()
        {
            Http.Offline = true;
            Program.Say("== Cloud Vision: testes de contrato SIMULADOS (sem rede; não provam busca real)");
            _pass = _fail = 0;
            string budgetDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "privora-orcamento-vision-" + Guid.NewGuid().ToString("N"));
            VisionBudget.PathOverride = System.IO.Path.Combine(budgetDir, "vision.bin"); // never the real counter

            var path = System.IO.Path.GetTempFileName();
            try
            {
                var now = DateTime.UtcNow;
                System.IO.File.WriteAllBytes(path, Enumerable.Repeat(BitConverter.GetBytes(now.Ticks), 899).SelectMany(x => x).ToArray());
                Check("Vision 900", VisionBudget.TryReserve(path, now));
                Check("Vision 901 bloqueado", !VisionBudget.TryReserve(path, now.AddDays(31)));
                Check("Vision renova", VisionBudget.TryReserve(path, now.AddDays(32)));
            }
            finally { System.IO.File.Delete(path); }
            FoundSeparatesPagesFilesAndSimilar();
            PageUrlEndingInImageExtensionIsFile();
            DuplicateUrlsAreMerged();
            NonHttpUrlsAreDiscarded();
            EmptyResponseIsNoMatchesButSearched();
            OnlyEntitiesAndLabelsIsNoMatches();
            QuotaIsNotNoMatches();
            BillingOrPermissionIsUnavailable();
            PerImageErrorIsProviderError();
            ServerErrorIsProviderError();
            NonJsonBodyIsProviderError();
            RequestCarriesImageAndFeatureButNoKey();
            OversizedImageIsRefusedBeforeSending();
            KeyIsRedactedFromText();
            VerifyDownloadRefusesPrivateAddresses();
            PartialErrorKeepsResultsAndFlagsThem();
            ErrorWithEmptyDetectionIsNotNoMatches();
            RateLimit403IsQuotaButBilling403IsUnavailable();
            SavedBodyIsRedacted();
            SendWithoutCredentialStopsBeforeNetwork();
            PrecheckNeverUsesNetworkAndReportsBlock();

            VisionBudget.PathOverride = null;
            try { if (System.IO.Directory.Exists(budgetDir)) System.IO.Directory.Delete(budgetDir, true); } catch (System.IO.IOException) { }
            Program.Say("Contrato: " + _pass + " ok, " + _fail + " falha(s).");
            return _fail == 0 ? 0 : 2;
        }

        private static void Check(string name, bool ok, string detail = null)
        {
            if (ok) _pass++; else _fail++;
            Program.Say((ok ? "  OK    " : "  FALHA ") + name + (ok || detail == null ? "" : " -> " + detail));
        }

        private static VisionResult P(int status, string json) { return VisionParse.Parse(status, Encoding.UTF8.GetBytes(json)); }

        private const string FoundJson = @"{""responses"":[{""webDetection"":{
  ""webEntities"":[{""entityId"":""/m/x"",""score"":0.5,""description"":""teapot""}],
  ""fullMatchingImages"":[{""url"":""https://cdn.example.com/img/a.jpg""}],
  ""partialMatchingImages"":[{""url"":""https://cdn.example.net/b.png""}],
  ""pagesWithMatchingImages"":[
    {""url"":""https://www.example.com/post/1"",""pageTitle"":""Post <b>one</b>"",""fullMatchingImages"":[{""url"":""https://cdn.example.com/img/a.jpg""}]},
    {""url"":""https://forum.example.org/t/2"",""pageTitle"":""Thread"",""partialMatchingImages"":[{""url"":""https://forum.example.org/x.jpg""}]}
  ],
  ""visuallySimilarImages"":[{""url"":""https://s.example.com/1.jpg""},{""url"":""https://s.example.com/2.jpg""},{""url"":""https://s.example.com/3.jpg""}],
  ""bestGuessLabels"":[{""label"":""teapot""}]}}]}";

        private static void FoundSeparatesPagesFilesAndSimilar()
        {
            var r = P(200, FoundJson);
            Check("resultado com correspondências = Found", r.Outcome == VisionOutcome.Found, r.Outcome.ToString());
            Check("2 páginas", r.Pages.Count == 2, r.Pages.Count.ToString());
            Check("2 arquivos de imagem (completo + parcial)", r.Files.Count == 2, r.Files.Count.ToString());
            Check("página 1 marcada como cópia completa", r.Pages.Count > 0 && r.Pages[0].FullMatch && r.Pages[0].Url == "https://www.example.com/post/1");
            Check("página 2 marcada como parcial", r.Pages.Count > 1 && !r.Pages[1].FullMatch);
            Check("título sem HTML", r.Pages.Count > 0 && r.Pages[0].Title == "Post one", r.Pages.Count > 0 ? r.Pages[0].Title : "");
            Check("semelhantes NÃO contam como reprodução", r.SimilarIgnored == 3 && r.Pages.All(h => !h.Url.Contains("s.example.com")) && r.Files.All(h => !h.Url.Contains("s.example.com")));
            Check("pesquisa realizada", r.Searched);
        }

        private static void PageUrlEndingInImageExtensionIsFile()
        {
            var r = P(200, @"{""responses"":[{""webDetection"":{""pagesWithMatchingImages"":[{""url"":""https://img.example.com/u/photo.JPEG?w=600""},{""url"":""https://www.example.com/gallery""}]}}]}");
            Check("URL de página que é arquivo .JPEG vai para arquivos", r.Files.Any(h => h.Url.StartsWith("https://img.example.com/")) && r.Pages.Count == 1, "páginas " + r.Pages.Count + ", arquivos " + r.Files.Count);
            Check("classificação de URL: página vs arquivo", VisionUrl.Classify("https://www.example.com/a/b") == UrlKind.Page && VisionUrl.Classify("https://www.example.com/a/b.webp") == UrlKind.ImageFile);
        }

        private static void DuplicateUrlsAreMerged()
        {
            var r = P(200, @"{""responses"":[{""webDetection"":{""pagesWithMatchingImages"":[{""url"":""https://www.example.com/p""},{""url"":""https://www.example.com/p"",""fullMatchingImages"":[{""url"":""https://www.example.com/i.jpg""}]}]}}]}");
            Check("URL repetida aparece uma vez e mantém cópia completa", r.Pages.Count == 1 && r.Pages[0].FullMatch, "páginas " + r.Pages.Count);
        }

        private static void NonHttpUrlsAreDiscarded()
        {
            var r = P(200, @"{""responses"":[{""webDetection"":{""fullMatchingImages"":[{""url"":""x-raw-image:///abc""},{""url"":""javascript:alert(1)""},{""url"":""ftp://example.com/a.jpg""}],""pagesWithMatchingImages"":[{""url"":""http://www.example.com/ok""}]}}]}");
            Check("URLs não http(s) descartadas", r.Files.Count == 0 && r.Discarded == 3, "arquivos " + r.Files.Count + ", descartadas " + r.Discarded);
            Check("http simples aceito como página", r.Pages.Count == 1);
        }

        private static void EmptyResponseIsNoMatchesButSearched()
        {
            var r = P(200, @"{""responses"":[{}]}");
            Check("resposta vazia = NoMatches", r.Outcome == VisionOutcome.NoMatches, r.Outcome.ToString());
            Check("resposta vazia conta como pesquisa realizada", r.Searched);
        }

        private static void OnlyEntitiesAndLabelsIsNoMatches()
        {
            var r = P(200, @"{""responses"":[{""webDetection"":{""webEntities"":[{""description"":""x""}],""bestGuessLabels"":[{""label"":""x""}],""visuallySimilarImages"":[{""url"":""https://s.example.com/1.jpg""}]}}]}");
            Check("só entidades/semelhantes = NoMatches", r.Outcome == VisionOutcome.NoMatches && r.SimilarIgnored == 1, r.Outcome.ToString());
        }

        private static void QuotaIsNotNoMatches()
        {
            var r = P(429, @"{""error"":{""code"":429,""message"":""Quota exceeded"",""status"":""RESOURCE_EXHAUSTED""}}");
            Check("HTTP 429 = QuotaExceeded", r.Outcome == VisionOutcome.QuotaExceeded, r.Outcome.ToString());
            Check("cota esgotada NÃO é pesquisa realizada", !r.Searched);
        }

        private static void BillingOrPermissionIsUnavailable()
        {
            var a = P(403, @"{""error"":{""code"":403,""message"":""This API method requires billing to be enabled."",""status"":""PERMISSION_DENIED""}}");
            var b = P(400, @"{""error"":{""code"":400,""message"":""API key not valid."",""status"":""INVALID_ARGUMENT"",""details"":[{""reason"":""API_KEY_INVALID""}]}}");
            var c = P(401, @"{""error"":{""code"":401,""status"":""UNAUTHENTICATED""}}");
            Check("403 faturamento/permissão = Unavailable", a.Outcome == VisionOutcome.Unavailable, a.Outcome.ToString());
            Check("chave inválida = Unavailable", b.Outcome == VisionOutcome.Unavailable, b.Outcome.ToString());
            Check("401 = Unavailable", c.Outcome == VisionOutcome.Unavailable && !c.Searched, c.Outcome.ToString());
        }

        private static void PerImageErrorIsProviderError()
        {
            var r = P(200, @"{""responses"":[{""error"":{""code"":3,""message"":""Bad image data.""}}]}");
            Check("erro por imagem com HTTP 200 = ProviderError", r.Outcome == VisionOutcome.ProviderError && !r.Searched, r.Outcome.ToString());
        }

        private static void ServerErrorIsProviderError()
        {
            var r = P(503, @"{""error"":{""code"":503,""status"":""UNAVAILABLE""}}");
            Check("HTTP 503 = ProviderError", r.Outcome == VisionOutcome.ProviderError, r.Outcome.ToString());
        }

        private static void NonJsonBodyIsProviderError()
        {
            var r = P(200, "<html>proxy</html>");
            Check("corpo não JSON = ProviderError", r.Outcome == VisionOutcome.ProviderError, r.Outcome.ToString());
        }

        private static void RequestCarriesImageAndFeatureButNoKey()
        {
            var img = new byte[] { 0xFF, 0xD8, 0xFF, 1, 2, 3 };
            string body = Encoding.UTF8.GetString(VisionParse.BuildRequest(img, 50));
            Check("pedido traz WEB_DETECTION", body.Contains("\"WEB_DETECTION\""));
            Check("pedido traz a imagem em base64", body.Contains(Convert.ToBase64String(img)));
            Check("pedido não usa imageUri (imagem não precisa ser pública)", !body.Contains("imageUri"));
            Check("endpoint sem chave na URL", !VisionParse.Endpoint.Contains("key="));
            Check("host do endpoint na lista permitida", Http.IsAllowed(VisionParse.Endpoint));
        }

        private static void OversizedImageIsRefusedBeforeSending()
        {
            bool refused = false;
            try { VisionParse.BuildRequest(new byte[VisionParse.MaxImageBytes + 1], 10); }
            catch (ArgumentException) { refused = true; }
            Check("imagem acima do limite recusada antes do envio", refused);
        }

        private static void KeyIsRedactedFromText()
        {
            const string fake = "AIzaSyFAKE-synthetic-key-0000000000000";
            string s = VisionParse.Redact("erro com " + fake + " no texto", fake);
            Check("chave removida de mensagens", !s.Contains(fake) && s.Contains("[chave omitida]"), s);
        }

        // AnnotateImageResponse.error: "filled-in image annotations are guaranteed to be correct, even when error is set".
        private static void PartialErrorKeepsResultsAndFlagsThem()
        {
            var r = P(200, @"{""responses"":[{""error"":{""code"":4,""message"":""Deadline exceeded for part""},""webDetection"":{""pagesWithMatchingImages"":[{""url"":""https://www.example.com/p"",""fullMatchingImages"":[{""url"":""https://www.example.com/i.jpg""}]}]}}]}");
            Check("HTTP 200 com erro e resultados = Found parcial", r.Outcome == VisionOutcome.Found && r.Partial && r.Pages.Count == 1, r.Outcome + " parcial=" + r.Partial);
            Check("erro parcial descrito", r.Detail.Contains("Deadline"), r.Detail);
            var ok = P(200, FoundJson);
            Check("resposta completa não é parcial", !ok.Partial);
        }

        private static void ErrorWithEmptyDetectionIsNotNoMatches()
        {
            var r = P(200, @"{""responses"":[{""error"":{""code"":13,""message"":""Internal""},""webDetection"":{}}]}");
            Check("erro + detecção vazia NÃO é 'sem correspondências'", r.Outcome == VisionOutcome.ProviderError && !r.Searched, r.Outcome.ToString());
        }

        private static void RateLimit403IsQuotaButBilling403IsUnavailable()
        {
            var a = P(403, @"{""error"":{""code"":403,""message"":""Quota exceeded for quota metric"",""status"":""PERMISSION_DENIED"",""details"":[{""reason"":""RATE_LIMIT_EXCEEDED""}]}}");
            var b = P(403, @"{""error"":{""code"":403,""message"":""Billing disabled"",""status"":""PERMISSION_DENIED"",""details"":[{""reason"":""BILLING_DISABLED""}]}}");
            Check("403 RATE_LIMIT_EXCEEDED = QuotaExceeded", a.Outcome == VisionOutcome.QuotaExceeded, a.Outcome.ToString());
            Check("403 BILLING_DISABLED = Unavailable", b.Outcome == VisionOutcome.Unavailable, b.Outcome.ToString());
        }

        private static void SavedBodyIsRedacted()
        {
            const string fake = "AIzaSyFAKE-synthetic-key-1111111111111";
            var saved = Encoding.UTF8.GetString(VisionParse.SafeBody(Encoding.UTF8.GetBytes(@"{""error"":{""message"":""key " + fake + @" invalid""}}"), fake));
            Check("resposta gravada sem a chave", !saved.Contains(fake) && saved.Contains("[chave omitida]"), saved);
        }

        private static string TempImage(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            string p = System.IO.Path.Combine(dir, "sintetica.jpg");
            System.IO.File.WriteAllBytes(p, new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 16, 0x4A, 0x46, 0x49, 0x46, 0, 1, 0xFF, 0xD9 });
            return p;
        }

        private static string LogSince(int n) { return string.Join("\n", Program.LogLines.Skip(n)); }

        private static void SendWithoutCredentialStopsBeforeNetwork()
        {
            string d = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "privora-vs-" + Guid.NewGuid().ToString("N"));
            var saved = VisionConnector.ReadCredential;
            try
            {
                string img = TempImage(d);
                VisionConnector.ReadCredential = name => null;
                int before = Http.Requests, mark = Program.LogLines.Count, rc = -1; string ex = "";
                try { rc = VisionConnector.Run(new[] { "vision", "--image", img, "--send" }, d); } catch (Exception e) { ex = e.GetType().Name; }
                string log = LogSince(mark);
                Check("envio sem chave = BLOQUEADO (código 6), sem exceção", rc == 6 && ex == "", "rc=" + rc + " " + ex);
                Check("envio sem chave não usa rede", Http.Requests == before);
                Check("envio sem chave não é 'sem correspondências' nem 'pesquisa realizada'", log.Contains("BLOQUEADO") && !log.Contains("SEM CORRESPONDÊNCIAS") && !log.Contains("PESQUISA REALIZADA"), log);
                int rcDry = VisionConnector.Run(new[] { "vision", "--image", img }, d);
                Check("simulação sem --send tem código próprio (4), diferente do bloqueio", rcDry == 4, "rc=" + rcDry);
            }
            finally { VisionConnector.ReadCredential = saved; System.IO.Directory.Delete(d, true); }
        }

        private static void PrecheckNeverUsesNetworkAndReportsBlock()
        {
            string d = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "privora-vp-" + Guid.NewGuid().ToString("N"));
            var saved = VisionConnector.ReadCredential;
            try
            {
                TempImage(d);
                int before = Http.Requests;
                VisionConnector.ReadCredential = name => null;
                int mark = Program.LogLines.Count;
                int rcNoKey = VisionConnector.Precheck(d);
                string logNoKey = LogSince(mark);
                VisionConnector.ReadCredential = name => "AIzaSyFAKE-precheck-secret-2222222222";
                mark = Program.LogLines.Count;
                int rcKey = VisionConnector.Precheck(d);
                string logKey = LogSince(mark);
                Check("pré-teste sem chave = 6 e diz que nada foi pesquisado", rcNoKey == 6 && logNoKey.Contains("BLOQUEADO"), "rc=" + rcNoKey);
                Check("pré-teste com chave = 0 (pronto), sem mostrar a chave", rcKey == 0 && !logKey.Contains("AIzaSyFAKE"), "rc=" + rcKey);
                Check("pré-teste não usa rede", Http.Requests == before);
            }
            finally { VisionConnector.ReadCredential = saved; System.IO.Directory.Delete(d, true); }
        }

        private static void VerifyDownloadRefusesPrivateAddresses()
        {
            string[] priv = { "127.0.0.1", "10.1.2.3", "172.16.0.1", "192.168.1.1", "169.254.169.254", "100.64.0.1", "0.0.0.0", "::1", "fc00::1", "fe80::1" };
            var bad = priv.Where(a => Http.IsPublicAddress(System.Net.IPAddress.Parse(a))).ToList();
            Check("conferência recusa endereços locais/privados", bad.Count == 0, string.Join(",", bad));
            Check("endereço público aceito", Http.IsPublicAddress(System.Net.IPAddress.Parse("93.184.215.14")));
            Check("conferência recusa http e esquemas não https", !Http.IsPublicHttps("http://www.example.com/a.jpg") && !Http.IsPublicHttps("file:///c:/a.jpg"));
        }
    }
}
