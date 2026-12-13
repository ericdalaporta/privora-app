using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Media.Imaging;

namespace Privora.NetProbe
{
    internal sealed class CommonsHit
    {
        public string Title = "";
        public string DescriptionUrl = "";
        public string FileUrl = "";
    }

    internal sealed class CommonsLookup
    {
        public bool Ok;
        public string Error = "";
        public List<CommonsHit> Hits = new List<CommonsHit>();
    }

    /// <summary>
    /// Exact-copy search in ONE index (Wikimedia Commons) by the SHA-1 of the file bytes:
    /// MediaWiki API list=allimages&amp;aisha1= (mediawiki.org/wiki/API:Allimages). No key, no account.
    /// Three separated steps, so the query never sees names, URLs, metadata or the answer key:
    ///  1. commons-sha1-acquire: downloads known public controls by title (acquisition only), writes the queries as opaque
    ///     files (qNN.ext) plus a recompressed variant, a Commons thumbnail and a synthetic negative; the answer key goes to
    ///     a separate folder.
    ///  2. commons-sha1-query: input is only the query folder; sends only the SHA-1 of each file's bytes; checks each
    ///     returned file by downloading it again and comparing SHA-256, and checks the description page answers HTTP 200.
    ///  3. commons-sha1-score: offline, compares results with the answer key.
    /// It finds byte-identical copies hosted on Commons only. It is NOT visual search and says nothing about nudity.
    /// </summary>
    internal static class CommonsSha1
    {
        private const string Api = "https://commons.wikimedia.org/w/api.php";

        // Known public controls (public domain / free licences on Commons). Used only by the acquisition step.
        private static readonly string[] ControlTitles =
        {
            "File:Example.jpg",
            "File:Tsunami by hokusai 19th century.jpg",
            "File:Felis catus-cat on snow.jpg",
            "File:Sunflower from Silesia2.jpg"
        };

        public static string Sha1Hex(byte[] b) { using (var h = SHA1.Create()) return Program.Hex(h.ComputeHash(b)); }

        public static string QueryUrl(string sha1)
        {
            if (sha1 == null || !Regex.IsMatch(sha1, "^[0-9a-fA-F]{40}$")) throw new ArgumentException("A consulta aceita só um SHA-1 hexadecimal de 40 dígitos.");
            return Api + "?action=query&format=json&list=allimages&aiprop=url&ailimit=50&maxlag=5&aisha1=" + sha1.ToLowerInvariant();
        }

        public static CommonsLookup Parse(byte[] body)
        {
            var r = new CommonsLookup();
            Dictionary<string, object> json;
            try { json = Program.ParseJson(body); } catch (Exception) { r.Error = "Resposta não é JSON."; return r; }
            if (json == null) { r.Error = "Resposta vazia."; return r; }
            var err = Program.Path_(json, "error") as Dictionary<string, object>;
            if (err != null)
            {
                r.Error = "Erro da API: " + Convert.ToString(err.ContainsKey("code") ? err["code"] : "") + " " + Convert.ToString(err.ContainsKey("info") ? err["info"] : "");
                return r;
            }
            var list = Program.Path_(json, "query", "allimages") as ArrayList;
            if (list == null) { r.Error = "Resposta sem query.allimages."; return r; }
            foreach (var item in list.OfType<Dictionary<string, object>>())
                r.Hits.Add(new CommonsHit { Title = S(item, "title"), DescriptionUrl = S(item, "descriptionurl"), FileUrl = S(item, "url") });
            r.Ok = true;
            return r;
        }

        public static string Score(string expectedTitle, bool queryOk, List<CommonsHit> hits)
        {
            if (!queryOk) return "ERRO";
            bool expected = !string.IsNullOrEmpty(expectedTitle);
            if (!expected) return hits.Count == 0 ? "TN" : "FP";
            if (hits.Count == 0) return "FN";
            return hits.Any(h => string.Equals(Norm(h.Title), Norm(expectedTitle), StringComparison.Ordinal)) ? "TP" : "FP";
        }

        private static string Norm(string t) { return (t ?? "").Replace('_', ' ').Trim(); }
        private static string S(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : ""; }

        // ------------------------------------------------------------------ step 1: acquisition (uses titles)

        public static int Acquire(string queries, string answers)
        {
            if (queries == null || answers == null) { Program.Say("Informe --queries <pasta> e --answers <pasta> (separadas)."); return 1; }
            Directory.CreateDirectory(queries); Directory.CreateDirectory(answers);
            Program.Say("== Commons SHA-1, AQUISIÇÃO de controles públicos conhecidos (só esta etapa usa nomes)");
            var blobs = new List<KeyValuePair<byte[], string[]>>();
            string firstThumb = null, firstThumbOrigin = null, firstThumbTitle = null; byte[] firstThumbOriginal = null; int originals = 0;

            foreach (var title in ControlTitles)
            {
                var info = Program.Json(Api + "?action=query&format=json&prop=imageinfo&iiprop=url|sha1|size|mime|dimensions&iiurlwidth=640&maxlag=5&titles=" + Uri.EscapeDataString(title), "acq-" + Regex.Replace(title, "[^A-Za-z0-9]", "_") + ".json");
                var pages = Program.Path_(info, "query", "pages") as Dictionary<string, object>;
                var page = pages == null ? null : pages.Values.OfType<Dictionary<string, object>>().FirstOrDefault();
                var ii = page == null ? null : Program.Path_(page, "imageinfo", "0") as Dictionary<string, object>;
                if (ii == null) { Program.Say("  " + title + ": sem imageinfo; ignorado."); continue; }
                long size = Convert.ToInt64(ii["size"], CultureInfo.InvariantCulture);
                if (size > Http.MaxBytes) { Program.Say("  " + title + ": " + size + " bytes, acima do limite; ignorado."); continue; }
                var bytes = PoliteDownload(S(ii, "url"));
                if (bytes == null) { Program.Say("  " + title + ": download recusado pelo servidor (limite de taxa); controle ignorado."); continue; }
                bool sameSha = Sha1Hex(bytes) == S(ii, "sha1");
                Program.Say("  " + title + ": " + bytes.Length + " bytes; SHA-1 local " + (sameSha ? "= API" : "DIFERENTE da API"));
                if (!sameSha) continue;
                string origin = S(ii, "descriptionurl"), title0 = NormTitle(S(page, "title"));
                blobs.Add(new KeyValuePair<byte[], string[]>(bytes, new[] { title0, "original", origin }));
                if (++originals <= 2)
                {
                    var rec = Recompress(bytes, 85);
                    blobs.Add(new KeyValuePair<byte[], string[]>(rec, new[] { VariantExpectation(rec, bytes, title0), "recomprimida-q85", "derivada local de " + origin }));
                }
                // a thumbnail only differs from the original when the original is wider than the requested width
                int width = ii.ContainsKey("width") ? Convert.ToInt32(ii["width"], CultureInfo.InvariantCulture) : 0;
                if (firstThumb == null && S(ii, "thumburl") != "" && width > 640) { firstThumb = S(ii, "thumburl"); firstThumbOrigin = origin; firstThumbTitle = title0; firstThumbOriginal = bytes; }
                Thread.Sleep(2000);
            }
            var thumb = firstThumb == null ? null : PoliteDownload(firstThumb);
            if (thumb != null)
            {
                blobs.Add(new KeyValuePair<byte[], string[]>(thumb, new[] { VariantExpectation(thumb, firstThumbOriginal, firstThumbTitle), "miniatura-640-do-commons", "miniatura gerada pelo Commons de " + firstThumbOrigin }));
            }
            blobs.Add(new KeyValuePair<byte[], string[]>(Synthetic(20261212), new[] { "", "negativo-sintetico", "gerada agora, nunca publicada" }));

            // opaque, shuffled ids: the query step cannot infer anything from names or order
            var rnd = new Random(1212);
            var shuffled = blobs.OrderBy(x => rnd.Next()).ToList();
            var key = new List<string> { "id\tesperado\ttipo\torigem" };
            for (int i = 0; i < shuffled.Count; i++)
            {
                string id = "q" + (i + 1).ToString("00");
                File.WriteAllBytes(Path.Combine(queries, id + Ext(shuffled[i].Key)), shuffled[i].Key);
                key.Add(id + "\t" + string.Join("\t", shuffled[i].Value));
            }
            File.WriteAllLines(Path.Combine(answers, "gabarito.tsv"), key, new UTF8Encoding(false));
            Program.Say("Consultas: " + shuffled.Count + " arquivo(s) opacos na pasta \"" + Path.GetFileName(queries.TrimEnd('\\', '/')) + "\"; gabarito separado na pasta \"" + Path.GetFileName(answers.TrimEnd('\\', '/')) + "\" (caminhos completos omitidos).");
            return 0;
        }

        private static string NormTitle(string t) { return Norm(t); }

        /// <summary>Expected page of a derived query: the original's page if the bytes are identical, otherwise absent ("").</summary>
        public static string VariantExpectation(byte[] variant, byte[] original, string originalTitle)
        {
            return Sha1Hex(variant) == Sha1Hex(original) ? originalTitle : "";
        }

        /// <summary>GET that respects HTTP 429/503: waits Retry-After (5 to 30 s) once, then gives up (returns null).</summary>
        private static byte[] PoliteDownload(string url)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var r = Http.Get(url, null);
                Program.Say("GET " + url + " -> " + r.Status + ", " + r.Body.Length + " bytes, " + r.Ms.ToString("F0") + " ms");
                if (r.Status == 200) return r.Body;
                if ((r.Status != 429 && r.Status != 503) || attempt == 1) return null;
                Thread.Sleep(15000);
            }
            return null;
        }

        private static byte[] Recompress(byte[] jpeg, int quality)
        {
            var src = new BitmapImage();
            src.BeginInit(); src.CacheOption = BitmapCacheOption.OnLoad; src.StreamSource = new MemoryStream(jpeg); src.EndInit();
            var enc = new JpegBitmapEncoder { QualityLevel = quality };
            enc.Frames.Add(BitmapFrame.Create(src));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }

        private static byte[] Synthetic(int seed)
        {
            var rnd = new Random(seed);
            var px = new byte[96 * 96 * 4];
            rnd.NextBytes(px);
            var bmp = BitmapSource.Create(96, 96, 96, 96, System.Windows.Media.PixelFormats.Bgr32, null, px, 96 * 4);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }

        private static string Ext(byte[] b)
        {
            switch (Privora.Core.Imaging.ImageFormatSniffer.Detect(b)) { case Privora.Core.Imaging.ImageFormatKind.Png: return ".png"; default: return ".jpg"; }
        }

        // ------------------------------------------------------------------ step 2: query (bytes only)

        public static int Query(string queries, string outDir)
        {
            if (queries == null || !Directory.Exists(queries)) { Program.Say("Informe --queries <pasta>."); return 1; }
            if (Directory.GetFiles(queries).Length == 0) { Program.Say("ERRO: pasta de consultas vazia; nada foi consultado."); return 1; }
            Program.Say("== Commons SHA-1, CONSULTA: entrada = só os bytes de cada arquivo; sai para a rede só o SHA-1");
            var rows = new List<string> { "id\tsha1\tconsulta_ok\terro\tn\ttitulos\tpaginas\tpagina_http\tarquivo_sha256_igual" };
            foreach (var path in Directory.GetFiles(queries).OrderBy(p => p, StringComparer.Ordinal))
            {
                string id = Path.GetFileNameWithoutExtension(path);
                var bytes = File.ReadAllBytes(path);
                string sha1 = Sha1Hex(bytes), sha256 = Program.Sha256(bytes);
                var look = Lookup(sha1);
                var pageStatus = new List<string>(); var fileEq = new List<string>();
                foreach (var h in look.Hits)
                {
                    pageStatus.Add(SafeStatus(h.DescriptionUrl));
                    try
                    {
                        var f = Http.Get(h.FileUrl, null);
                        fileEq.Add(f.Status != 200 ? "não conferido (HTTP " + f.Status + ")" : Program.Sha256(f.Body) == sha256 ? "sim" : "DIFERENTE");
                    }
                    catch (Exception ex) { fileEq.Add("falha:" + ex.GetType().Name); }
                    Thread.Sleep(2000);
                }
                Program.Say("  " + id + ": SHA-1 " + sha1 + " -> " + (look.Ok ? look.Hits.Count + " resultado(s)" : "ERRO " + look.Error));
                foreach (var h in look.Hits) Program.Say("      página " + h.DescriptionUrl + " | arquivo " + h.FileUrl);
                rows.Add(string.Join("\t", id, sha1, look.Ok ? "sim" : "não", Clean(look.Error), look.Hits.Count.ToString(CultureInfo.InvariantCulture),
                    string.Join("|", look.Hits.Select(h => Clean(h.Title))), string.Join("|", look.Hits.Select(h => h.DescriptionUrl)),
                    string.Join("|", pageStatus), string.Join("|", fileEq)));
                Thread.Sleep(500);
            }
            File.WriteAllLines(Path.Combine(outDir, "resultados.tsv"), rows, new UTF8Encoding(false));
            Program.Say("Resultados em " + Path.Combine(outDir, "resultados.tsv") + " (requisições: " + Http.Requests + ")");
            return 0;
        }

        private static CommonsLookup Lookup(string sha1)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var r = Http.Get(QueryUrl(sha1), null);
                var look = Parse(r.Body);
                if (r.Status != 200 && look.Ok) { look.Ok = false; look.Error = "HTTP " + r.Status; }
                bool retry = !look.Ok && (r.Status == 429 || r.Status == 503 || look.Error.Contains("maxlag"));
                if (!retry || attempt == 1) return look;
                Thread.Sleep(5000);
            }
            return new CommonsLookup { Error = "inalcançável" };
        }

        private static string SafeStatus(string url)
        {
            try { return Http.Get(url, null).Status.ToString(CultureInfo.InvariantCulture); }
            catch (Exception ex) { return "falha:" + ex.GetType().Name; }
        }

        private static string Clean(string s) { return (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ').Replace('|', '/'); }

        // ------------------------------------------------------------------ step 3: scoring (offline)

        public static int ScoreRun(string results, string answers, string outDir)
        {
            if (results == null || answers == null) { Program.Say("Informe --results <tsv> e --answers <pasta>."); return 1; }
            if (!File.Exists(results) || !File.Exists(Path.Combine(answers, "gabarito.tsv"))) { Program.Say("ERRO: resultados ou gabarito ausente."); return 1; }
            var key = File.ReadAllLines(Path.Combine(answers, "gabarito.tsv")).Skip(1).Select(l => l.Split('\t')).ToDictionary(c => c[0], c => c);
            var res = File.ReadAllLines(results).Skip(1).Select(l => l.Split('\t')).ToList();
            var tally = new SortedDictionary<string, int>(StringComparer.Ordinal);
            var lines = new List<string> { "id\ttipo\tesperado\tresultado\tclasse\tpáginas" };
            foreach (var c in res)
            {
                string[] k;
                if (!key.TryGetValue(c[0], out k)) { Program.Say("  " + c[0] + ": fora do gabarito"); continue; }
                var hits = c[5] == "" ? new List<CommonsHit>() : c[5].Split('|').Select(t => new CommonsHit { Title = t }).ToList();
                string cls = Score(k[1], c[2] == "sim", hits);
                tally[cls] = (tally.ContainsKey(cls) ? tally[cls] : 0) + 1;
                lines.Add(string.Join("\t", c[0], k[2], k[1] == "" ? "(ausente)" : k[1], c[4] + " resultado(s)", cls, c[6]));
                Program.Say("  " + c[0] + " [" + k[2] + "] esperado " + (k[1] == "" ? "(ausente)" : k[1]) + " -> " + cls + (c[6] != "" ? " | " + c[6] + " | página HTTP " + c[7] + " | arquivo SHA-256 igual: " + c[8] : ""));
            }
            File.WriteAllLines(Path.Combine(outDir, "pontuacao.tsv"), lines, new UTF8Encoding(false));
            Program.Say("Totais: " + string.Join(", ", tally.Select(kv => kv.Key + "=" + kv.Value)));
            bool ok = !tally.ContainsKey("FP") && !tally.ContainsKey("FN") && !tally.ContainsKey("ERRO") && tally.ContainsKey("TP");
            Program.Say(ok ? "RESULTADO: busca exata por SHA-1 no Commons confirmada nos controles." : "RESULTADO: não confirmada em todos os controles (ver linhas).");
            return ok ? 0 : 2;
        }
    }
}
