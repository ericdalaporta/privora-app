// Privora.NetProbe.exe: ISOLATED network test tool (ADR-0011). Not part of the app, the engine CLI or the installer.
// It only talks to official public APIs, sends only public data (a SHA-1 of a public file, a text query), never uploads a
// local or personal image, never uses credentials and never enables billing.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;
using Privora.Core.Imaging;

namespace Privora.NetProbe
{
    public static class Program
    {
        private static string _out;
        private static readonly List<string> Log = new List<string>();

        [STAThread]
        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            if (args.Length == 0)
            {
                Console.WriteLine("Privora.NetProbe (ferramenta isolada de teste de rede)\n  commons --title \"File:Example.jpg\" --out <pasta>\n  openverse --q <texto> --out <pasta>\n  vision --image <arquivo> [--send] [--expect a,b] [--verify | --private] [--max 50]  (Cloud Vision real; sem --send não envia)\n  vision-selftest   (contrato simulado, sem rede)\n  vision-controls --manifest <tsv> --from <pasta> --to <pasta>   (sem rede: copia só controles com SHA-1 do manifesto)\n  vision-batch --manifest <tsv> --controls <pasta> --out <pasta> [--send]   (lote real; sem --send ou sem chave não envia)\n  vision-batch-selftest   (contrato simulado do lote, sem rede)\n  commons-sha1-acquire --queries <pasta> --answers <pasta> --out <pasta>   (controles públicos; só esta etapa usa nomes)\n  commons-sha1-query --queries <pasta> --out <pasta>   (envia só o SHA-1 dos bytes)\n  commons-sha1-score --results <tsv> --answers <pasta> --out <pasta>   (sem rede)\n  commons-sha1-selftest   (contrato simulado, sem rede)\n  tineye-sandbox --out <pasta> (teste de contrato: resultados fictícios do sandbox oficial)\n  tineye --image <arquivo público> (produção: exige conta paga; bloqueado sem credencial)\n  catalog-acquire --catalog <json> --out <índice>   (com rede: só APIs oficiais permitidas)\n  catalog-exclude --index <índice> --ids a,b --reason <texto>   (sem rede; revisão visual humana)\n  catalog-derive --index <índice> --queries <pasta> --answers <pasta>   (sem rede)\n  catalog-query --index <índice> --queries <pasta> --out <pasta> [--block-agreement 0.7]   (sem rede)\n  catalog-score --results <csv> --answers <pasta> --out <pasta>   (sem rede)");
                return 1;
            }
            string contact = Environment.GetEnvironmentVariable("PRIVORA_NETPROBE_CONTACT");
            if (!string.IsNullOrEmpty(contact))
            {
                if (Http.IsValidContact(contact)) Http.Contact = contact;
                else Console.WriteLine("AVISO: PRIVORA_NETPROBE_CONTACT inválido (use e-mail, URL https ou \"wikipedia:pt; User:Nome\"); ignorado.");
            }
            _out = Opt(args, "--out", Path.Combine(Path.GetTempPath(), "privora-netprobe"));
            Directory.CreateDirectory(_out);
            try
            {
                int rc;
                switch (args[0])
                {
                    case "commons": rc = Commons(Opt(args, "--title", "File:Example.jpg")); break;
                    case "openverse": rc = Openverse(Opt(args, "--q", "sunflower")); break;
                    case "vision": rc = VisionConnector.Run(args, _out); break;
                    case "vision-selftest": rc = VisionSelfTest.Run(); break;
                    case "commons-sha1-selftest": rc = CommonsSha1SelfTest.Run(); break;
                    case "globalusage-selftest": rc = GlobalUsageSelfTest.Run(); break;
                    case "commons-globalusage": rc = GlobalUsage.Discover(Opt(args, "--results", null), _out, Opt(args, "--sample", "3")); break;
                    case "vision-batch-selftest": rc = VisionBatchSelfTest.Run(); break;
                    case "vision-controls": Http.Offline = true; rc = VisionControls.Stage(Opt(args, "--manifest", null), Opt(args, "--from", null), Opt(args, "--to", null)); break;
                    case "vision-batch": { int mx; if (!int.TryParse(Opt(args, "--max", "50"), out mx)) mx = 50; rc = VisionBatch.Run(Opt(args, "--manifest", null), Opt(args, "--controls", null), _out, args.Contains("--send"), mx); } break;
                    case "vision-precheck": Http.Offline = true; rc = VisionConnector.Precheck(Opt(args, "--images", null)); break;
                    case "commons-sha1-acquire": rc = CommonsSha1.Acquire(Opt(args, "--queries", null), Opt(args, "--answers", null)); break;
                    case "commons-sha1-query": rc = CommonsSha1.Query(Opt(args, "--queries", null), _out); break;
                    case "commons-sha1-score": Http.Offline = true; rc = CommonsSha1.ScoreRun(Opt(args, "--results", null), Opt(args, "--answers", null), _out); break;
                    case "tineye-sandbox": rc = TinEye.Sandbox(_out); break;
                    case "tineye": rc = TinEye.Production(Opt(args, "--image", null)); break;
                    case "catalog-acquire": rc = Catalog.Acquire(Opt(args, "--catalog", null), _out); break;
                    case "catalog-exclude": Http.Offline = true; rc = Catalog.Exclude(Opt(args, "--index", null), Opt(args, "--ids", null), Opt(args, "--reason", null)); break;
                    case "catalog-derive": Http.Offline = true; rc = Catalog.Derive(Opt(args, "--index", null), Opt(args, "--queries", null), Opt(args, "--answers", null)); break;
                    case "catalog-query": Http.Offline = true; rc = Catalog.Query(Opt(args, "--index", null), Opt(args, "--queries", null), _out, Opt(args, "--block-agreement", null)); break;
                    case "catalog-score": Http.Offline = true; rc = Catalog.Score(Opt(args, "--results", null), Opt(args, "--answers", null), _out); break;
                    default: Console.WriteLine("comando desconhecido"); return 1;
                }
                File.WriteAllLines(Path.Combine(_out, args[0] + "-report.txt"), Log, new UTF8Encoding(false));
                return rc;
            }
            catch (PolicyBlockedException ex)
            {
                Say("BLOQUEADO (antes da rede): " + ex.Message);
                File.WriteAllLines(Path.Combine(_out, args[0] + "-report.txt"), Log, new UTF8Encoding(false));
                return 6;
            }
            catch (WebException ex)
            {
                Say("FALHA DE REDE: " + ex.Status + " " + ex.Message);
                File.WriteAllLines(Path.Combine(_out, args[0] + "-report.txt"), Log, new UTF8Encoding(false));
                return 3;
            }
        }

        internal static string Opt(string[] a, string n, string d) { for (int i = 0; i < a.Length - 1; i++) if (a[i] == n) return a[i + 1]; return d; }
        internal static void Say(string s) { Console.WriteLine(s); Log.Add(s); }
        internal static List<string> LogLines { get { return Log; } }

        internal static byte[] Get(string url, out string contentType)
        {
            var r = Http.Get(url, null);
            Say("GET " + url + " -> " + r.Status + ", " + r.Body.Length + " bytes, " + r.ContentType + ", " + r.Ms.ToString("F0") + " ms");
            if (r.Status != 200) throw new WebException("HTTP " + r.Status + " em " + url);
            contentType = r.ContentType;
            return r.Body;
        }

        internal static Dictionary<string, object> ParseJson(byte[] bytes)
        {
            return new JavaScriptSerializer { MaxJsonLength = 50 * 1024 * 1024 }.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(bytes));
        }

        internal static Dictionary<string, object> Json(string url, string saveAs)
        {
            string ct;
            var bytes = Get(url, out ct);
            File.WriteAllBytes(Path.Combine(_out, saveAs), bytes);
            return new JavaScriptSerializer { MaxJsonLength = 50 * 1024 * 1024 }.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(bytes));
        }

        internal static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }
        internal static string Sha1(byte[] b) { using (var h = SHA1.Create()) return Hex(h.ComputeHash(b)); }
        internal static string Sha256(byte[] b) { using (var h = SHA256.Create()) return Hex(h.ComputeHash(b)); }

        internal static object Path_(object o, params string[] keys)
        {
            foreach (var k in keys)
            {
                var d = o as Dictionary<string, object>;
                if (d != null) { if (!d.TryGetValue(k, out o)) return null; continue; }
                var l = o as ArrayList;
                int i;
                if (l != null && int.TryParse(k, out i) && i < l.Count) { o = l[i]; continue; }
                return null;
            }
            return o;
        }

        // -------------------------------------------------------------- Wikimedia Commons: exact search by SHA-1

        private static int Commons(string title)
        {
            const string Api = "https://commons.wikimedia.org/w/api.php";
            Say("== Wikimedia Commons: busca por hash exato (SHA-1) de arquivo público conhecido: " + title);
            var info = Json(Api + "?action=query&format=json&prop=imageinfo&iiprop=url|sha1|size|mime|extmetadata&titles=" + Uri.EscapeDataString(title), "commons-imageinfo.json");
            var pages = (Dictionary<string, object>)Path_(info, "query", "pages");
            var page = (Dictionary<string, object>)pages.Values.First();
            var ii = (Dictionary<string, object>)Path_(page, "imageinfo", "0");
            string url = (string)ii["url"], apiSha1 = (string)ii["sha1"];
            Say("Arquivo: " + url + " | SHA-1 informado pela API: " + apiSha1 + " | licença: " + Path_(ii, "extmetadata", "LicenseShortName", "value"));

            string ct;
            var bytes = Get(url, out ct);
            string localSha1 = Sha1(bytes), localSha256 = Sha256(bytes);
            Say("Bytes baixados: SHA-1 local " + localSha1 + (localSha1 == apiSha1 ? " (= API)" : " (DIFERENTE da API)") + "; SHA-256 " + localSha256);

            var found = Json(Api + "?action=query&format=json&list=allimages&aiprop=url|sha1|size&aisha1=" + localSha1, "commons-allimages-by-sha1.json");
            var list = Path_(found, "query", "allimages") as ArrayList ?? new ArrayList();
            Say("Busca list=allimages&aisha1=" + localSha1 + ": " + list.Count + " arquivo(s)");
            bool ok = false;
            foreach (Dictionary<string, object> f in list)
            {
                string furl = (string)f["url"];
                Say("  encontrado: " + f["name"] + " | página: " + f["descriptionurl"] + " | mídia: " + furl);
                var again = Get(furl, out ct);
                string s256 = Sha256(again);
                bool same = s256 == localSha256;
                Say("  SHA-256 dos bytes da URL retornada: " + s256 + (same ? " = arquivo de referência (cópia exata confirmada)" : " DIFERENTE"));
                ok |= same;
            }

            // negative control: SHA-1 of a synthetic picture made here (never published) -> expected 0 results
            var synth = SyntheticJpeg(4242);
            string negSha1 = Sha1(synth);
            var neg = Json(Api + "?action=query&format=json&list=allimages&aiprop=url&aisha1=" + negSha1, "commons-allimages-negative-control.json");
            var negList = Path_(neg, "query", "allimages") as ArrayList ?? new ArrayList();
            Say("Controle negativo (imagem sintética gerada agora, SHA-1 " + negSha1 + "): " + negList.Count + " resultado(s). Zero resultados NÃO prova ausência fora do Commons.");
            Say(ok ? "RESULTADO: busca por hash exato no Commons funcionou de ponta a ponta." : "RESULTADO: não confirmado.");
            return ok ? 0 : 2;
        }

        // -------------------------------------------------------------- Openverse: discovery by text, then local comparison

        private static int Openverse(string q)
        {
            Say("== Openverse: descoberta por TEXTO (não é busca reversa). Consulta: \"" + q + "\"");
            var res = Json("https://api.openverse.org/v1/images/?format=json&page_size=8&mature=false&license=cc0,by,by-sa&q=" + Uri.EscapeDataString(q), "openverse-search.json");
            var results = (ArrayList)res["results"];
            Say("Resultados: " + results.Count + " (total informado: " + res["result_count"] + ")");
            var picked = new List<KeyValuePair<Dictionary<string, object>, byte[]>>();
            foreach (Dictionary<string, object> r in results)
            {
                Say(string.Format("  {0} | {1} | autor: {2} | licença: {3} {4} | página: {5} | mídia: {6}", r["id"], r["title"], r["creator"], r["license"], r["license_version"], r["foreign_landing_url"], r["url"]));
                if (picked.Count >= 2) continue;
                try
                {
                    string ct;
                    var b = Get((string)r["url"], out ct);
                    if (ImageFormatSniffer.Detect(b) == ImageFormatKind.Unknown) { Say("    ignorado: não é imagem reconhecida"); continue; }
                    picked.Add(new KeyValuePair<Dictionary<string, object>, byte[]>(r, b));
                    Say("    baixado: SHA-256 " + Sha256(b));
                }
                catch (Exception ex) { Say("    falha ao baixar: " + ex.GetType().Name + " " + ex.Message); }
            }
            if (picked.Count < 2) { Say("RESULTADO: menos de duas imagens baixadas; comparação local não feita."); return 2; }

            string origPath = Path.Combine(_out, "openverse-original" + Ext(picked[0].Value));
            File.WriteAllBytes(origPath, picked[0].Value);
            string otherPath = Path.Combine(_out, "openverse-outra" + Ext(picked[1].Value));
            File.WriteAllBytes(otherPath, picked[1].Value);
            // modified version made locally: crop 80% + mirror + 60% + JPEG 40 (nothing is sent anywhere)
            var src = new BitmapImage();
            src.BeginInit(); src.CacheOption = BitmapCacheOption.OnLoad; src.StreamSource = new MemoryStream(picked[0].Value); src.DecodePixelWidth = 1200; src.EndInit();
            int w = src.PixelWidth, h = src.PixelHeight;
            BitmapSource m = new CroppedBitmap(src, new System.Windows.Int32Rect(w / 10, h / 10, w * 8 / 10, h * 8 / 10));
            m = new TransformedBitmap(m, new System.Windows.Media.ScaleTransform(-0.6, 0.6));
            var enc = new JpegBitmapEncoder { QualityLevel = 40 };
            enc.Frames.Add(BitmapFrame.Create(m));
            string modPath = Path.Combine(_out, "openverse-modificada-local.jpg");
            using (var fs = File.Create(modPath)) enc.Save(fs);

            var o = new EngineOptions();
            var refImg = EngineImage.Load(origPath, o, false);
            var v1 = VisualEngine.Classify(refImg, EngineImage.Load(modPath, o, true), o);
            var v2 = VisualEngine.Classify(refImg, EngineImage.Load(otherPath, o, true), o);
            Say("Comparação LOCAL original x versão modificada (recorte 80% + espelho + 60% + JPEG 40): " + v1.State + " | " + v1.Method + " | " + string.Join(" / ", v1.Positive.Concat(v1.Negative)));
            Say("Comparação LOCAL original x outro resultado da busca (controle negativo): " + v2.State + " | " + string.Join(" / ", v2.Positive.Concat(v2.Negative)));
            Say("Atribuição da imagem usada: " + picked[0].Key["title"] + ", " + picked[0].Key["creator"] + ", " + picked[0].Key["license"] + " " + picked[0].Key["license_version"] + ", " + picked[0].Key["foreign_landing_url"]);
            bool ok = v1.IsCopy && !v2.IsCopy;
            Say(ok ? "RESULTADO: descoberta por texto + comparação local funcionaram." : "RESULTADO: comparação local não confirmou o esperado.");
            return ok ? 0 : 2;
        }

        private static string Ext(byte[] b)
        {
            switch (ImageFormatSniffer.Detect(b)) { case ImageFormatKind.Png: return ".png"; case ImageFormatKind.Gif: return ".gif"; case ImageFormatKind.Webp: return ".webp"; default: return ".jpg"; }
        }

        private static byte[] SyntheticJpeg(int seed)
        {
            var rnd = new Random(seed);
            var px = new byte[64 * 64 * 4];
            rnd.NextBytes(px);
            var bmp = BitmapSource.Create(64, 64, 96, 96, System.Windows.Media.PixelFormats.Bgr32, null, px, 256);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }
    }
}
