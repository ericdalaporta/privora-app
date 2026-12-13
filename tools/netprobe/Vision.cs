using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Privora.Core.Imaging;

namespace Privora.NetProbe
{
    internal enum VisionOutcome { Found, NoMatches, QuotaExceeded, Unavailable, ProviderError }
    internal enum UrlKind { Page, ImageFile }

    internal sealed class VisionHit
    {
        public string Url;
        public string Title = "";
        public UrlKind Kind;
        public bool FullMatch;
    }

    internal sealed class VisionResult
    {
        public VisionOutcome Outcome = VisionOutcome.ProviderError;
        public List<VisionHit> Pages = new List<VisionHit>();
        public List<VisionHit> Files = new List<VisionHit>();
        public int SimilarIgnored;
        public int Discarded;
        public string Detail = "";
        /// <summary>HTTP 200 with a per-image error AND results: results are valid but may be incomplete.</summary>
        public bool Partial = false;
        /// <summary>True only when the provider really ran the search (with or without matches).</summary>
        public bool Searched { get { return Outcome == VisionOutcome.Found || Outcome == VisionOutcome.NoMatches; } }
    }

    internal static class VisionUrl
    {
        private static readonly string[] ImageExt = { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".tif", ".tiff", ".avif", ".heic" };

        public static bool IsUsable(string url)
        {
            Uri u;
            return Uri.TryCreate(url, UriKind.Absolute, out u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp) && !string.IsNullOrEmpty(u.Host);
        }

        public static UrlKind Classify(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return UrlKind.Page;
            // MediaWiki description pages (/wiki/File:X.jpg) end in an image extension but are pages, not image files.
            if (u.AbsolutePath.StartsWith("/wiki/", StringComparison.Ordinal)) return UrlKind.Page;
            string ext = Path.GetExtension(u.AbsolutePath).ToLowerInvariant();
            return ImageExt.Contains(ext) ? UrlKind.ImageFile : UrlKind.Page;
        }
    }

    /// <summary>
    /// Google Cloud Vision API, feature WEB_DETECTION (images:annotate, v1), per the official reference
    /// (cloud.google.com/vision/docs/detecting-web, AnnotateImageResponse.WebDetection), read on 2026-12-12.
    /// The image goes inline as base64 (image.content), so it never needs to be published anywhere.
    /// The API key goes in the X-goog-api-key header, never in the URL, arguments, files or logs.
    /// </summary>
    internal static class VisionParse
    {
        public const string Endpoint = "https://vision.googleapis.com/v1/images:annotate";
        public const int MaxImageBytes = 10 * 1024 * 1024;

        public static byte[] BuildRequest(byte[] image, int maxResults)
        {
            if (image == null || image.Length == 0) throw new ArgumentException("Imagem vazia.");
            if (image.Length > MaxImageBytes) throw new ArgumentException("Imagem maior que " + MaxImageBytes + " bytes.");
            string json = "{\"requests\":[{\"image\":{\"content\":\"" + Convert.ToBase64String(image) +
                          "\"},\"features\":[{\"type\":\"WEB_DETECTION\",\"maxResults\":" + Math.Max(1, maxResults) +
                          "}],\"imageContext\":{\"webDetectionParams\":{\"includeGeoResults\":false}}}]}";
            return Encoding.UTF8.GetBytes(json);
        }

        /// <summary>Response body as saved to disk: the key is removed even if a provider ever echoes it.</summary>
        public static byte[] SafeBody(byte[] body, string key)
        {
            if (body == null || string.IsNullOrEmpty(key)) return body;
            return Encoding.UTF8.GetBytes(Redact(Encoding.UTF8.GetString(body), key));
        }

        public static string Redact(string text, string key)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(key)) return text;
            return text.Replace(key, "[chave omitida]");
        }

        public static VisionResult Parse(int status, byte[] body)
        {
            var r = new VisionResult();
            Dictionary<string, object> json = null;
            try { json = Program.ParseJson(body); } catch (Exception) { json = null; }

            if (status != 200)
            {
                var err = json != null ? Program.Path_(json, "error") as Dictionary<string, object> : null;
                string st = err != null && err.ContainsKey("status") ? Convert.ToString(err["status"]) : "";
                string msg = err != null && err.ContainsKey("message") ? Convert.ToString(err["message"]) : "";
                string blob = json != null ? new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(json) : "";
                r.Detail = "HTTP " + status + (st != "" ? " " + st : "") + (msg != "" ? ": " + msg : "");
                if (status == 429 || st == "RESOURCE_EXHAUSTED" || blob.Contains("RATE_LIMIT_EXCEEDED")) r.Outcome = VisionOutcome.QuotaExceeded;
                else if (status == 401 || status == 403 || st == "PERMISSION_DENIED" || st == "UNAUTHENTICATED" || blob.Contains("API_KEY_INVALID"))
                    r.Outcome = VisionOutcome.Unavailable;
                else r.Outcome = VisionOutcome.ProviderError;
                return r;
            }
            if (json == null) { r.Outcome = VisionOutcome.ProviderError; r.Detail = "Resposta não é JSON."; return r; }

            var first = Program.Path_(json, "responses", "0") as Dictionary<string, object>;
            if (first == null) { r.Outcome = VisionOutcome.ProviderError; r.Detail = "Resposta sem 'responses'."; return r; }
            var perImageError = Program.Path_(first, "error") as Dictionary<string, object>;
            string perImageMsg = perImageError == null ? null :
                Convert.ToString(perImageError.ContainsKey("message") ? perImageError["message"] : perImageError.ContainsKey("code") ? perImageError["code"] : "");

            var wd = Program.Path_(first, "webDetection") as Dictionary<string, object> ?? new Dictionary<string, object>();
            var byUrl = new Dictionary<string, VisionHit>(StringComparer.Ordinal);
            var order = new List<VisionHit>();

            foreach (var p in Items(wd, "pagesWithMatchingImages"))
            {
                bool full = Items(p, "fullMatchingImages").Any();
                Add(r, byUrl, order, Str(p, "url"), CleanTitle(Str(p, "pageTitle")), full, UrlKind.Page);
            }
            foreach (var f in Items(wd, "fullMatchingImages")) Add(r, byUrl, order, Str(f, "url"), "", true, UrlKind.ImageFile);
            foreach (var f in Items(wd, "partialMatchingImages")) Add(r, byUrl, order, Str(f, "url"), "", false, UrlKind.ImageFile);
            r.SimilarIgnored = Items(wd, "visuallySimilarImages").Count();

            foreach (var h in order) (h.Kind == UrlKind.Page ? r.Pages : r.Files).Add(h);
            if (perImageMsg != null)
            {
                // per the API, filled-in annotations stay valid even when error is set; without any, nothing was proven
                if (order.Count == 0) { r.Outcome = VisionOutcome.ProviderError; r.Detail = "Erro na imagem: " + perImageMsg; return r; }
                r.Partial = true;
                r.Detail = "Resultado parcial: " + perImageMsg;
            }
            r.Outcome = order.Count > 0 ? VisionOutcome.Found : VisionOutcome.NoMatches;
            return r;
        }

        private static void Add(VisionResult r, Dictionary<string, VisionHit> byUrl, List<VisionHit> order, string url, string title, bool full, UrlKind declared)
        {
            if (!VisionUrl.IsUsable(url)) { r.Discarded++; return; }
            VisionHit h;
            if (byUrl.TryGetValue(url, out h))
            {
                h.FullMatch |= full;
                if (h.Title == "") h.Title = title;
                return;
            }
            // a "page" whose path is an image file is reported as a file
            var kind = declared == UrlKind.Page ? VisionUrl.Classify(url) : UrlKind.ImageFile;
            h = new VisionHit { Url = url, Title = title, FullMatch = full, Kind = kind };
            byUrl[url] = h;
            order.Add(h);
        }

        private static IEnumerable<Dictionary<string, object>> Items(Dictionary<string, object> d, string key)
        {
            object v;
            var list = d != null && d.TryGetValue(key, out v) ? v as ArrayList : null;
            return list == null ? Enumerable.Empty<Dictionary<string, object>>() : list.OfType<Dictionary<string, object>>();
        }

        private static string Str(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v) : ""; }

        private static string CleanTitle(string t) { return WebUtility.HtmlDecode(Regex.Replace(t ?? "", "<[^>]*>", "")).Trim(); }
    }

    /// <summary>
    /// Command "vision": REAL request to Cloud Vision Web Detection. Sends only with --send and only when the owner has
    /// created the credential "Privora/GoogleVision" (cmdkey /generic:Privora/GoogleVision /user:api /pass).
    /// --private: for the owner's own sensitive control; nothing is written to disk except counts, file name not shown,
    /// URLs only on the console, and --verify is refused.
    /// --verify: public controls only; downloads up to 5 returned image files and compares them with the local engine.
    /// </summary>
    internal static class VisionConnector
    {
        private const string CredentialName = "Privora/GoogleVision";
        /// <summary>Credential reader; replaced only by the offline contract tests.</summary>
        internal static Func<string, string> ReadCredential = CredentialStore.Read;

        /// <summary>
        /// Offline pre-test: checks that the credential exists (never reads it into the log) and that each image would be
        /// accepted, WITHOUT sending anything. 6 = blocked (no credential, nothing searched); 1 = no usable image; 0 = ready.
        /// </summary>
        public static int Precheck(string folder)
        {
            Http.Offline = true;
            int before = Http.Requests;
            Program.Say("== Cloud Vision, PRÉ-TESTE sem rede (nenhuma imagem é enviada)");
            bool hasKey = ReadCredential(CredentialName) != null;
            Program.Say("Credencial \"" + CredentialName + "\": " + (hasKey ? "presente (valor não exibido)" : "AUSENTE"));
            int ok = 0, refused = 0;
            var files = folder != null && Directory.Exists(folder)
                ? Directory.GetFiles(folder).Where(p => ImageFormatSniffer.Detect(File.ReadAllBytes(p)) != ImageFormatKind.Unknown).OrderBy(p => p, StringComparer.Ordinal).ToList()
                : new List<string>();
            foreach (var p in files)
            {
                try { var b = VisionParse.BuildRequest(File.ReadAllBytes(p), 50); ok++; Program.Say("  " + Path.GetFileName(p) + ": pedido de " + b.Length + " bytes aceito"); }
                catch (ArgumentException ex) { refused++; Program.Say("  " + Path.GetFileName(p) + ": RECUSADO (" + ex.Message + ")"); }
            }
            Program.Say("Requisições de rede no pré-teste: " + (Http.Requests - before));
            if (!hasKey) { Program.Say("BLOQUEADO: sem credencial. Nenhuma pesquisa foi feita; isto NÃO é \"sem correspondências\"."); return 6; }
            if (ok == 0 || refused > 0) { Program.Say("Imagens: " + ok + " aceita(s), " + refused + " recusada(s). Corrija antes de enviar."); return 1; }
            Program.Say("PRONTO para envio: " + ok + " imagem(ns). Nada foi enviado no pré-teste.");
            return 0;
        }

        public static int Run(string[] args, string outDir)
        {
            string image = Program.Opt(args, "--image", null);
            bool send = args.Contains("--send"), priv = args.Contains("--private"), verify = args.Contains("--verify");
            string expect = Program.Opt(args, "--expect", null);
            int max; if (!int.TryParse(Program.Opt(args, "--max", "50"), out max)) max = 50;

            Program.Say("== Google Cloud Vision, WEB_DETECTION (busca real no índice web do Google Vision; não é o Google Lens do site)");
            if (priv) Program.Say("Modo privado: nome do arquivo e URLs não vão para o relatório; nada além de contagens é gravado.");
            if (image == null || !File.Exists(image)) { Program.Say("Informe --image <arquivo>."); return 1; }
            if (priv && verify) { Program.Say("--verify é recusado em modo privado (baixaria imagens sensíveis)."); return 1; }

            byte[] img = File.ReadAllBytes(image);
            byte[] body;
            try { body = VisionParse.BuildRequest(img, max); }
            catch (ArgumentException ex) { Program.Say("RECUSADO antes do envio: " + ex.Message); return 1; }
            Program.Say("Imagem: " + (priv ? "(nome omitido)" : Path.GetFileName(image)) + ", " + img.Length + " bytes, formato " + ImageFormatSniffer.Detect(img) + "; pedido de " + body.Length + " bytes.");

            if (!send)
            {
                Program.Say("SIMULAÇÃO: nada foi enviado. Repita com --send para consumir 1 unidade da cota (1.000/mês grátis; teste gratuito de US$ 300).");
                return 4;
            }
            string key = ReadCredential(CredentialName);
            if (key == null)
            {
                Program.Say("BLOQUEADO: credencial \"" + CredentialName + "\" ausente no Gerenciador de Credenciais. Nenhuma pesquisa foi feita; isto NÃO é \"sem correspondências\". Nada foi enviado.");
                return 6;
            }

            var resp = Http.PostBytes(VisionParse.Endpoint, new Dictionary<string, string> { { "X-goog-api-key", key } }, body, "application/json; charset=utf-8");
            var r = VisionParse.Parse(resp.Status, resp.Body);
            if (!priv) File.WriteAllBytes(Path.Combine(outDir, "vision-response.json"), VisionParse.SafeBody(resp.Body, key));
            Program.Say("POST images:annotate -> HTTP " + resp.Status + " em " + resp.Ms.ToString("F0") + " ms");

            switch (r.Outcome)
            {
                case VisionOutcome.QuotaExceeded: Program.Say("NÃO FOI POSSÍVEL PESQUISAR: cota esgotada. " + VisionParse.Redact(r.Detail, key)); return 5;
                case VisionOutcome.Unavailable: Program.Say("NÃO FOI POSSÍVEL PESQUISAR: chave, API ou faturamento indisponível. " + VisionParse.Redact(r.Detail, key)); return 5;
                case VisionOutcome.ProviderError: Program.Say("NÃO FOI POSSÍVEL PESQUISAR: erro do fornecedor. " + VisionParse.Redact(r.Detail, key)); return 5;
            }

            Program.Say("PESQUISA REALIZADA: " + r.Pages.Count + " página(s), " + r.Files.Count + " arquivo(s) de imagem; " +
                        r.SimilarIgnored + " semelhante(s) ignorada(s) (não são reprodução); " + r.Discarded + " URL(s) inválida(s) descartada(s).");
            if (r.Partial) Program.Say("ATENÇÃO: " + VisionParse.Redact(r.Detail, key) + " (os resultados abaixo são válidos, mas podem estar incompletos).");
            if (r.Outcome == VisionOutcome.NoMatches)
                Program.Say("SEM CORRESPONDÊNCIAS no índice do Google Vision. Isso não prova que a imagem não está na internet.");

            Action<string> show = s => { if (priv) Console.WriteLine(s); else Program.Say(s); };
            int k = 0;
            foreach (var h in r.Pages) show("  página " + (++k) + (h.FullMatch ? " [cópia completa]" : " [parcial]") + ": " + h.Url + (h.Title != "" ? " — " + h.Title : ""));
            k = 0;
            foreach (var h in r.Files) show("  arquivo " + (++k) + (h.FullMatch ? " [cópia completa]" : " [parcial]") + ": " + h.Url);

            bool expectOk = true;
            if (!string.IsNullOrEmpty(expect))
            {
                var needles = expect.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray();
                var all = r.Pages.Concat(r.Files).Select(h => h.Url).ToList();
                foreach (var n in needles)
                {
                    bool hit = all.Any(u => u.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0);
                    expectOk &= hit;
                    Program.Say("Controle positivo " + (priv ? "(texto omitido)" : "\"" + n + "\"") + ": " + (hit ? "ENCONTRADO" : "não encontrado"));
                }
            }

            if (verify) VerifyFiles(img, r, outDir);
            return expectOk ? 0 : 2;
        }

        private static void VerifyFiles(byte[] reference, VisionResult r, string outDir)
        {
            string refPath = Path.Combine(outDir, "vision-referencia" + Ext(reference));
            File.WriteAllBytes(refPath, reference);
            var o = new EngineOptions();
            var refImg = EngineImage.Load(refPath, o, false);
            int n = 0, copies = 0;
            foreach (var h in r.Files.Where(x => x.FullMatch).Concat(r.Files.Where(x => !x.FullMatch)))
            {
                if (n >= 5) break;
                n++;
                try
                {
                    var got = Http.GetPublicImage(h.Url);
                    if (got.Status != 200 || ImageFormatSniffer.Detect(got.Body) == ImageFormatKind.Unknown)
                    { Program.Say("  conferência " + n + ": HTTP " + got.Status + ", não é imagem reconhecida (" + h.Url + ")"); continue; }
                    string p = Path.Combine(outDir, "vision-devolvida-" + n + Ext(got.Body));
                    File.WriteAllBytes(p, got.Body);
                    var v = VisualEngine.Classify(refImg, EngineImage.Load(p, o, true), o);
                    if (v.IsCopy) copies++;
                    Program.Say("  conferência " + n + " (motor local): " + v.State + " | SHA-256 " + (Program.Sha256(got.Body) == Program.Sha256(reference) ? "igual" : "diferente") + " | " + h.Url);
                }
                catch (Exception ex) { Program.Say("  conferência " + n + " falhou: " + ex.GetType().Name + " " + ex.Message + " (" + h.Url + ")"); }
            }
            Program.Say("Conferência local: " + copies + " de " + n + " arquivo(s) baixado(s) reconhecido(s) como cópia pelo motor.");
        }

        private static string Ext(byte[] b)
        {
            switch (ImageFormatSniffer.Detect(b)) { case ImageFormatKind.Png: return ".png"; case ImageFormatKind.Gif: return ".gif"; case ImageFormatKind.Webp: return ".webp"; default: return ".jpg"; }
        }
    }
}
