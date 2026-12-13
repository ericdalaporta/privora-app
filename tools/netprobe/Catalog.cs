using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Privora.Core.Imaging;

namespace Privora.NetProbe
{
    /// <summary>
    /// "Busca visual em catálogo limitado". Four separate steps:
    ///  1. catalog-acquire (network): builds the index from a catalog defined beforehand, using only official APIs
    ///     (Openverse, Wikimedia Commons) and allowed media hosts; stores page URL, media URL, license and author.
    ///  2. catalog-derive (offline): makes altered versions of indexed AND absent items, re-encoded (pixels only, no
    ///     metadata) with random names; the answer key goes to a separate folder.
    ///  3. catalog-query (offline): gets only the query folder and the index; ranks index items with the visual engine and
    ///     returns page URLs. Never reads the answer key.
    ///  4. catalog-score (offline): compares results with the answer key (top-1, top-5, false alerts on absent items).
    /// Text coming from the APIs (titles, tags, authors) is stored as data only; it never drives what the tool does.
    /// </summary>
    internal static class Catalog
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal sealed class Item
        {
            public string Id, Theme, Source, Role, PageUrl, MediaUrl, Title, Creator, License, File, Sha256, Group;
            public int Rank;
            public double DownloadMs;
        }

        // ------------------------------------------------------------------ 1. acquisition

        public static int Acquire(string catalogPath, string indexDir)
        {
            if (catalogPath == null || !System.IO.File.Exists(catalogPath)) { Program.Say("Informe --catalog com o arquivo de definição."); return 1; }
            var defBytes = System.IO.File.ReadAllBytes(catalogPath);
            var def = Program.ParseJson(defBytes);
            string imgDir = Path.Combine(indexDir, "img");
            Directory.CreateDirectory(imgDir);
            System.IO.File.WriteAllBytes(Path.Combine(indexDir, "catalogo.json"), defBytes);
            var themes = ((ArrayList)def["temas"]).Cast<string>().ToList();
            var ov = (Dictionary<string, object>)def["openverse"];
            var cm = (Dictionary<string, object>)def["commons"];
            var exclude = ((ArrayList)def["excluir_palavras"]).Cast<string>().Select(x => x.ToLowerInvariant()).ToList();
            int minSide = Convert.ToInt32(def["min_lado"], Inv);
            Program.Say("== Aquisição do catálogo " + def["versao"] + " (SHA-256 da definição " + Program.Sha256(defBytes) + ")");
            var items = new List<Item>();
            var failures = new List<string>();
            int ti = 0;
            foreach (var theme in themes)
            {
                ti++;
                // Openverse
                int perTheme = Convert.ToInt32(ov["por_tema"], Inv), indexed = Convert.ToInt32(ov["indexadas"], Inv);
                string url = "https://api.openverse.org/v1/images/?format=json&mature=false&category=photograph&license=" + ov["licencas"] +
                             "&source=" + ov["fontes"] + "&page_size=" + ov["pagina"] + "&q=" + Uri.EscapeDataString(theme);
                var res = SafeJson(url, failures);
                int accepted = 0;
                if (res != null)
                    foreach (Dictionary<string, object> r in (ArrayList)res["results"])
                    {
                        if (accepted >= perTheme) break;
                        string media = S(r, "url"), why = Reject(r, exclude, minSide, media);
                        if (why != null) { Program.Say("  [openverse/" + theme + "] ignorado " + S(r, "id") + ": " + why); continue; }
                        var it = new Item { Id = "ov" + ti.ToString("00") + "_" + (accepted + 1), Theme = theme, Source = "openverse/" + S(r, "source"), Rank = accepted + 1,
                            PageUrl = S(r, "foreign_landing_url"), MediaUrl = media, Title = S(r, "title"), Creator = S(r, "creator"),
                            License = (S(r, "license") + " " + S(r, "license_version")).Trim() };
                        it.Role = accepted < indexed ? "indexada" : "ausente";
                        if (Download(it, imgDir, failures)) { items.Add(it); accepted++; }
                    }
                // Wikimedia Commons
                int perThemeC = Convert.ToInt32(cm["por_tema"], Inv);
                string curl = "https://commons.wikimedia.org/w/api.php?action=query&format=json&generator=search&gsrnamespace=6&gsrlimit=" + cm["pagina"] +
                              "&gsrsearch=" + Uri.EscapeDataString(theme + " filetype:bitmap") + "&prop=imageinfo&iiprop=url|mime|size|extmetadata&iiurlwidth=1024";
                var cres = SafeJson(curl, failures);
                var pages = cres == null ? null : Program.Path_(cres, "query", "pages") as Dictionary<string, object>;
                int acceptedC = 0;
                if (pages != null)
                    foreach (var p in pages.Values.Cast<Dictionary<string, object>>().OrderBy(x => Convert.ToInt32(x["index"], Inv)))
                    {
                        if (acceptedC >= perThemeC) break;
                        var ii = Program.Path_(p, "imageinfo", "0") as Dictionary<string, object>;
                        if (ii == null) continue;
                        string title = S(p, "title"), mime = S(ii, "mime"), thumb = S(ii, "thumburl");
                        string cats = Convert.ToString(Program.Path_(ii, "extmetadata", "Categories", "value"), Inv) ?? "";
                        string lic = Convert.ToString(Program.Path_(ii, "extmetadata", "LicenseShortName", "value"), Inv) ?? "";
                        string artist = StripTags(Convert.ToString(Program.Path_(ii, "extmetadata", "Artist", "value"), Inv) ?? "");
                        int w = Convert.ToInt32(ii.ContainsKey("width") ? ii["width"] : 0, Inv), h = Convert.ToInt32(ii.ContainsKey("height") ? ii["height"] : 0, Inv);
                        string why = null;
                        if (mime != "image/jpeg" && mime != "image/png") why = "tipo " + mime;
                        else if (Math.Min(w, h) < minSide) why = "pequena";
                        else if (lic.Length == 0) why = "sem licença declarada";
                        else if (HasWord((title + " " + cats).ToLowerInvariant(), exclude)) why = "pode mostrar pessoas";
                        else if (!Http.IsAllowed(thumb)) why = "host não permitido";
                        if (why != null) { Program.Say("  [commons/" + theme + "] ignorado " + title + ": " + why); continue; }
                        var it = new Item { Id = "cm" + ti.ToString("00") + "_" + (acceptedC + 1), Theme = theme, Source = "wikimedia-commons", Rank = acceptedC + 1, Role = "indexada",
                            PageUrl = S(ii, "descriptionurl"), MediaUrl = thumb, Title = title, Creator = artist, License = lic };
                        if (Download(it, imgDir, failures)) { items.Add(it); acceptedC++; }
                    }
                Program.Say("Tema \"" + theme + "\": Openverse " + accepted + ", Commons " + acceptedC);
            }

            // duplicates: exact bytes, then the engine (exact or near-certain copies) -> same group
            Program.Say("Agrupando duplicatas entre " + items.Count + " itens…");
            var o = new EngineOptions();
            var eng = new EngineImage[items.Count];
            Parallel.For(0, items.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i => eng[i] = EngineImage.Load(Path.Combine(imgDir, items[i].File), o, true));
            var parent = Enumerable.Range(0, items.Count).ToArray();
            Func<int, int> find = null;
            find = x => parent[x] == x ? x : (parent[x] = find(parent[x]));
            for (int i = 0; i < items.Count; i++)
                for (int j = i + 1; j < items.Count; j++)
                {
                    var v = VisualEngine.Classify(eng[i], eng[j], o);
                    if (v.State <= MatchState.HighConfidenceCopy) { parent[find(j)] = find(i); Program.Say("  duplicata: " + items[i].Id + " ~ " + items[j].Id + " (" + v.State + ")"); }
                }
            for (int i = 0; i < items.Count; i++) items[i].Group = "g" + find(i);
            foreach (var g in items.GroupBy(x => x.Group))
                if (g.Any(x => x.Role == "indexada"))
                    foreach (var x in g.Where(x => x.Role == "ausente")) { x.Role = "retirada (duplica uma indexada)"; Program.Say("  " + x.Id + " retirada do teste: duplica uma indexada"); }

            var manifest = new Dictionary<string, object>
            {
                { "catalogo", def["versao"] }, { "definicao_sha256", Program.Sha256(defBytes) }, { "adquirido_em", DateTime.UtcNow.ToString("o", Inv) },
                { "motor", VisualEngine.Version }, { "requisicoes_http", Http.Requests }, { "falhas", failures },
                { "itens", items.Select(x => new Dictionary<string, object> { { "id", x.Id }, { "tema", x.Theme }, { "fonte", x.Source }, { "papel", x.Role }, { "posicao", x.Rank },
                    { "pagina", x.PageUrl }, { "midia", x.MediaUrl }, { "titulo", x.Title }, { "autor", x.Creator }, { "licenca", x.License }, { "arquivo", x.File },
                    { "sha256", x.Sha256 }, { "grupo", x.Group }, { "download_ms", Math.Round(x.DownloadMs) } }).ToList() }
            };
            System.IO.File.WriteAllText(Path.Combine(indexDir, "manifest.json"), new JavaScriptSerializer().Serialize(manifest), new UTF8Encoding(false));
            var csv = new StringBuilder("id;tema;fonte;papel;pagina;midia;licenca;autor;titulo;sha256;grupo\n");
            foreach (var x in items) csv.AppendLine(string.Join(";", x.Id, x.Theme, x.Source, x.Role, x.PageUrl, x.MediaUrl, Clean(x.License), Clean(x.Creator), Clean(x.Title), x.Sha256, x.Group));
            System.IO.File.WriteAllText(Path.Combine(indexDir, "manifest.csv"), csv.ToString(), new UTF8Encoding(true));
            Program.Say("Índice: " + items.Count(x => x.Role == "indexada") + " indexadas, " + items.Count(x => x.Role == "ausente") + " ausentes, " +
                        items.Count(x => x.Role.StartsWith("retirada", StringComparison.Ordinal)) + " retiradas; " + failures.Count + " falha(s); " + Http.Requests + " requisições HTTP.");
            return items.Count > 0 ? 0 : 2;
        }

        private static Dictionary<string, object> SafeJson(string url, List<string> failures)
        {
            try
            {
                var r = Http.Get(url, null);
                Program.Say("GET " + url + " -> " + r.Status + ", " + r.Body.Length + " bytes, " + r.Ms.ToString("F0") + " ms");
                if (r.Status != 200) { failures.Add("HTTP " + r.Status + " " + url); return null; }
                return Program.ParseJson(r.Body);
            }
            catch (Exception ex) { failures.Add(ex.GetType().Name + " " + url + ": " + ex.Message); Program.Say("  falha: " + ex.Message); return null; }
        }

        private static string Reject(Dictionary<string, object> r, List<string> exclude, int minSide, string media)
        {
            if (string.IsNullOrEmpty(media) || !Http.IsAllowed(media)) return "host da mídia não permitido";
            string text = (S(r, "title") + " " + string.Join(" ", ((r.ContainsKey("tags") ? r["tags"] as ArrayList : null) ?? new ArrayList()).Cast<Dictionary<string, object>>().Select(t => S(t, "name")))).ToLowerInvariant();
            if (HasWord(text, exclude)) return "pode mostrar pessoas (título ou etiquetas)";
            int w = r.ContainsKey("width") && r["width"] != null ? Convert.ToInt32(r["width"], Inv) : 0, h = r.ContainsKey("height") && r["height"] != null ? Convert.ToInt32(r["height"], Inv) : 0;
            if (w > 0 && h > 0 && Math.Min(w, h) < minSide) return "pequena";
            if (string.IsNullOrEmpty(S(r, "foreign_landing_url"))) return "sem página de origem";
            return null;
        }

        private static bool Download(Item it, string imgDir, List<string> failures)
        {
            try
            {
                var r = Http.Get(it.MediaUrl, null);
                it.DownloadMs = r.Ms;
                if (r.Status != 200) { failures.Add("HTTP " + r.Status + " " + it.MediaUrl); return false; }
                var kind = ImageFormatSniffer.Detect(r.Body);
                if (kind != ImageFormatKind.Jpeg && kind != ImageFormatKind.Png) { failures.Add("formato " + kind + " " + it.MediaUrl); return false; }
                it.File = it.Id + (kind == ImageFormatKind.Png ? ".png" : ".jpg");
                it.Sha256 = Program.Sha256(r.Body);
                System.IO.File.WriteAllBytes(Path.Combine(imgDir, it.File), r.Body);
                var fp = ImageLoader.Fingerprint(Path.Combine(imgDir, it.File));
                if (fp.Error != null) { failures.Add("ilegível " + it.MediaUrl + ": " + fp.Error); System.IO.File.Delete(Path.Combine(imgDir, it.File)); return false; }
                Program.Say("  baixada " + it.Id + " (" + it.Source + ", " + it.License + ") " + r.Body.Length + " bytes em " + r.Ms.ToString("F0") + " ms");
                return true;
            }
            catch (Exception ex) { failures.Add(ex.GetType().Name + " " + it.MediaUrl + ": " + ex.Message); Program.Say("  falha ao baixar " + it.MediaUrl + ": " + ex.Message); return false; }
        }

        // ------------------------------------------------------------------ 1b. human review (offline)

        /// <summary>Removes items a person flagged on visual review (e.g. a person visible): file deleted, role recorded.</summary>
        public static int Exclude(string indexDir, string ids, string reason)
        {
            if (indexDir == null || string.IsNullOrEmpty(ids)) { Program.Say("Informe --index e --ids."); return 1; }
            string path = Path.Combine(indexDir, "manifest.json");
            var m = Program.ParseJson(System.IO.File.ReadAllBytes(path));
            var set = new HashSet<string>(ids.Split(','));
            int n = 0;
            foreach (Dictionary<string, object> d in (ArrayList)m["itens"])
            {
                if (!set.Contains(S(d, "id"))) continue;
                string f = Path.Combine(indexDir, "img", S(d, "arquivo"));
                if (System.IO.File.Exists(f)) System.IO.File.Delete(f);
                d["papel"] = "excluída na revisão visual: " + (reason ?? "sem motivo informado");
                n++;
                Program.Say("Excluída " + S(d, "id") + " (" + S(d, "papel") + "); arquivo apagado.");
            }
            System.IO.File.WriteAllText(path, new JavaScriptSerializer().Serialize(m), new UTF8Encoding(false));
            Program.Say(n + " item(ns) excluído(s).");
            return n == set.Count ? 0 : 2;
        }

        // ------------------------------------------------------------------ 2. derivation (offline)

        private static readonly string[] Transforms = { "recorte70_jpeg70", "espelho_metade_jpeg60", "giro8_recorte85", "legenda_reduzida", "brilho_recorte80_jpeg50", "moldura_captura" };

        public static int Derive(string indexDir, string queriesDir, string answersDir)
        {
            if (indexDir == null || queriesDir == null || answersDir == null) { Program.Say("Informe --index, --queries e --answers."); return 1; }
            if (string.Equals(Path.GetFullPath(queriesDir).TrimEnd('\\'), Path.GetFullPath(answersDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) { Program.Say("As consultas e o gabarito precisam ficar em pastas diferentes."); return 1; }
            var items = LoadItems(indexDir);
            var def = Program.ParseJson(System.IO.File.ReadAllBytes(Path.Combine(indexDir, "catalogo.json")));
            int perImage = Convert.ToInt32(def["derivados_por_imagem"], Inv), seed = Convert.ToInt32(def["semente"], Inv);
            Directory.CreateDirectory(queriesDir); Directory.CreateDirectory(answersDir);
            var groupPages = items.GroupBy(x => x.Group).ToDictionary(g => g.Key, g => g.Where(x => x.Role == "indexada").Select(x => x.PageUrl).Distinct().ToList());
            var key = new StringBuilder("arquivo;item;papel;tema;transformacao;paginas_aceitas\n");
            int n = 0;
            using (var rng = RandomNumberGenerator.Create())
                foreach (var it in items.Where(x => x.Role == "indexada" || x.Role == "ausente"))
                {
                    var rnd = new Random(seed ^ StableHash(it.Id));
                    var order = Enumerable.Range(0, Transforms.Length).OrderBy(x => rnd.Next()).Take(perImage).ToList();
                    var src = LoadBitmap(Path.Combine(indexDir, "img", it.File), 1600);
                    foreach (int t in order)
                    {
                        var bytes = new byte[8]; rng.GetBytes(bytes);
                        string name = "q_" + BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant() + ".jpg";
                        var d = Apply(src, Transforms[t], rnd);
                        var enc = new JpegBitmapEncoder { QualityLevel = Transforms[t].Contains("jpeg50") ? 50 : Transforms[t].Contains("jpeg60") ? 60 : Transforms[t].Contains("jpeg70") ? 70 : 85 };
                        enc.Frames.Add(BitmapFrame.Create(d));
                        using (var fs = System.IO.File.Create(Path.Combine(queriesDir, name))) enc.Save(fs);
                        string accepted = it.Role == "indexada" ? string.Join("|", groupPages[it.Group]) : "AUSENTE";
                        key.AppendLine(string.Join(";", name, it.Id, it.Role, it.Theme, Transforms[t], accepted));
                        n++;
                    }
                }
            System.IO.File.WriteAllText(Path.Combine(answersDir, "gabarito.csv"), key.ToString(), new UTF8Encoding(true));
            Program.Say("Consultas geradas: " + n + " (só pixels, nomes aleatórios, sem metadados) em " + queriesDir + "; gabarito separado em " + answersDir + ".");
            return 0;
        }

        private static BitmapSource Apply(BitmapSource s, string t, Random rnd)
        {
            int w = s.PixelWidth, h = s.PixelHeight;
            switch (t)
            {
                case "recorte70_jpeg70": return Crop(s, rnd.NextDouble() * 0.3, rnd.NextDouble() * 0.3, 0.7, 0.7);
                case "espelho_metade_jpeg60": return Freeze(new TransformedBitmap(s, new ScaleTransform(-0.5, 0.5)));
                case "giro8_recorte85": return Crop(Rotate(s, rnd.Next(2) == 0 ? 8 : -8), 0.075, 0.075, 0.85, 0.85);
                case "legenda_reduzida":
                    return Freeze(new TransformedBitmap(Draw(w, h, dc =>
                    {
                        dc.DrawImage(s, new Rect(0, 0, w, h));
                        double size = Math.Max(14, h / 12.0);
                        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)), null, new Rect(0, h - size * 1.8, w, size * 1.8));
                        dc.DrawText(new FormattedText("compartilhado sem autorização", Inv, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, Brushes.White, 1.0), new Point(size * 0.5, h - size * 1.5));
                    }), new ScaleTransform(0.7, 0.7)));
                case "brilho_recorte80_jpeg50": return Brightness(Crop(s, 0.1, 0.1, 0.8, 0.8), 1.15, 12);
                default:
                    int W = (int)(w * 1.1), H = (int)(h * 1.35);
                    return Freeze(new TransformedBitmap(Draw(W, H, dc =>
                    {
                        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, W, H));
                        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(30, 30, 30)), null, new Rect(0, 0, W, H * 0.08));
                        dc.DrawImage(s, new Rect((W - w) / 2.0, H * 0.12, w, h));
                    }), new ScaleTransform(0.6, 0.6)));
            }
        }

        // ------------------------------------------------------------------ 3. query (offline)

        public static int Query(string indexDir, string queriesDir, string outDir, string blockAgreement)
        {
            if (indexDir == null || queriesDir == null) { Program.Say("Informe --index e --queries."); return 1; }
            var items = LoadItems(indexDir).Where(x => x.Role == "indexada").ToList();
            var o = new EngineOptions();
            if (blockAgreement != null) o.Verify.MinBlockAgreement = float.Parse(blockAgreement, Inv);
            Program.Say("Motor: " + VisualEngine.Version + "; concordância mínima de blocos " + o.Verify.MinBlockAgreement.ToString("0.00", Inv));
            var sw = Stopwatch.StartNew();
            var refs = new EngineImage[items.Count];
            Parallel.For(0, items.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i => refs[i] = EngineImage.Load(Path.Combine(indexDir, "img", items[i].File), o, false));
            double indexMs = sw.Elapsed.TotalMilliseconds;
            var queries = Directory.GetFiles(queriesDir, "*.jpg").OrderBy(x => x, StringComparer.Ordinal).ToList();
            var rows = new string[queries.Count];
            var lat = new double[queries.Count];
            Parallel.For(0, queries.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, qi =>
            {
                var t = Stopwatch.StartNew();
                var q = EngineImage.Load(queries[qi], o, true);
                var hits = new List<ReferenceHit>();
                for (int r = 0; r < refs.Length; r++)
                {
                    var v = VisualEngine.Classify(refs[r], q, o);
                    if (v.IsCopy) hits.Add(new ReferenceHit { Image = refs[r].Fp, Verdict = v });
                }
                hits.Sort(ReferenceSearch.CompareHits);
                lat[qi] = t.Elapsed.TotalMilliseconds;
                var sb = new StringBuilder();
                string qn = Path.GetFileName(queries[qi]);
                if (hits.Count == 0) sb.AppendLine(string.Join(";", qn, 0, "NENHUM", "", "", "", lat[qi].ToString("F0", Inv)));
                for (int k = 0; k < Math.Min(5, hits.Count); k++)
                {
                    var it = items[Array.FindIndex(refs, e => ReferenceEquals(e.Fp, hits[k].Image))];
                    sb.AppendLine(string.Join(";", qn, k + 1, it.Id, it.PageUrl, Program_State(hits[k].Verdict.State), hits[k].Verdict.Method, lat[qi].ToString("F0", Inv)));
                }
                rows[qi] = sb.ToString();
            });
            Directory.CreateDirectory(outDir);
            var outCsv = new StringBuilder("consulta;posicao;item;pagina;estado;metodo;ms\n");
            foreach (var r in rows) outCsv.Append(r);
            System.IO.File.WriteAllText(Path.Combine(outDir, "resultados.csv"), outCsv.ToString(), new UTF8Encoding(true));
            var sorted = lat.OrderBy(x => x).ToList();
            Program.Say("Consultas: " + queries.Count + " contra " + items.Count + " imagens indexadas; índice carregado em " + (indexMs / 1000).ToString("F1", Inv) + " s; latência por consulta p50 " +
                        sorted[sorted.Count / 2].ToString("F0", Inv) + " ms, p95 " + sorted[Math.Min(sorted.Count - 1, (int)(0.95 * sorted.Count))].ToString("F0", Inv) + " ms; pico " +
                        (Process.GetCurrentProcess().PeakWorkingSet64 / (1024 * 1024)) + " MiB; requisições de rede nesta etapa: " + Http.Requests + ".");
            return 0;
        }

        private static string Program_State(MatchState s)
        {
            switch (s)
            {
                case MatchState.ExactBinaryMatch: return "EXACT_BINARY_MATCH";
                case MatchState.ExactVisualMatch: return "EXACT_VISUAL_MATCH";
                case MatchState.HighConfidenceCopy: return "HIGH_CONFIDENCE_COPY";
                case MatchState.ProbableModifiedCopy: return "PROBABLE_MODIFIED_COPY";
                case MatchState.PossiblePartialCopy: return "POSSIBLE_PARTIAL_COPY";
                default: return s.ToString();
            }
        }

        // ------------------------------------------------------------------ 4. scoring (offline)

        public static int Score(string resultsCsv, string answersDir, string outDir)
        {
            if (resultsCsv == null || answersDir == null) { Program.Say("Informe --results e --answers."); return 1; }
            var key = System.IO.File.ReadAllLines(Path.Combine(answersDir, "gabarito.csv"), Encoding.UTF8).Skip(1).Where(l => l.Length > 0).Select(l => l.Split(';')).ToList();
            var res = System.IO.File.ReadAllLines(resultsCsv, Encoding.UTF8).Skip(1).Where(l => l.Length > 0).Select(l => l.Split(';')).GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.ToList());
            int pos = 0, top1 = 0, top5 = 0, wrong1 = 0, missed = 0, absent = 0, alerts = 0, alertsHigh = 0;
            var perT = new Dictionary<string, int[]>();
            var detail = new StringBuilder("consulta;item;papel;transformacao;esperado;primeiro;estado_primeiro;acerto1;acerto5\n");
            var lats = new List<double>();
            foreach (var k in key)
            {
                string q = k[0], role = k[2], tr = k[4];
                var accepted = k[5] == "AUSENTE" ? new HashSet<string>() : new HashSet<string>(k[5].Split('|'));
                List<string[]> rr;
                if (!res.TryGetValue(q, out rr)) rr = new List<string[]>();
                var ranked = rr.Where(p => p[1] != "0").OrderBy(p => int.Parse(p[1], Inv)).ToList();
                if (rr.Count > 0) lats.Add(double.Parse(rr[0][6], Inv));
                string first = ranked.Count > 0 ? ranked[0][3] : "", firstState = ranked.Count > 0 ? ranked[0][4] : "NENHUM";
                bool h1 = false, h5 = false;
                if (role == "indexada")
                {
                    pos++;
                    h1 = ranked.Count > 0 && accepted.Contains(first);
                    h5 = ranked.Take(5).Any(p => accepted.Contains(p[3]));
                    if (h1) top1++; else if (ranked.Count > 0) wrong1++; else missed++;
                    if (h5) top5++;
                    int[] c; if (!perT.TryGetValue(tr, out c)) perT[tr] = c = new int[3];
                    c[0]++; if (h1) c[1]++; if (h5) c[2]++;
                }
                else
                {
                    absent++;
                    if (ranked.Count > 0) { alerts++; if (firstState == "HIGH_CONFIDENCE_COPY" || firstState.StartsWith("EXACT", StringComparison.Ordinal)) alertsHigh++; }
                }
                detail.AppendLine(string.Join(";", q, k[1], role, tr, k[5], first, firstState, h1 ? 1 : 0, h5 ? 1 : 0));
            }
            Directory.CreateDirectory(outDir);
            System.IO.File.WriteAllText(Path.Combine(outDir, "pontuacao-detalhe.csv"), detail.ToString(), new UTF8Encoding(true));
            var lines = new List<string>
            {
                "Busca visual em catálogo limitado (não é busca na internet inteira).",
                "Consultas de imagens indexadas: " + pos + "; acerto no 1º: " + top1 + " (" + Pct(top1, pos) + "); acerto nos 5 primeiros: " + top5 + " (" + Pct(top5, pos) + "); página errada em 1º: " + wrong1 + "; sem resultado: " + missed + ".",
                "Consultas de imagens ausentes do índice (mesmos temas, parecidas): " + absent + "; falsos alertas: " + alerts + " (" + Pct(alerts, absent) + "), dos quais em alta confiança: " + alertsHigh + ".",
                "Latência por consulta (contra todo o índice): p50 " + (lats.Count > 0 ? lats.OrderBy(x => x).ElementAt(lats.Count / 2).ToString("F0", Inv) : "—") + " ms."
            };
            foreach (var kv in perT.OrderBy(x => x.Key)) lines.Add("  " + kv.Key + ": " + kv.Value[1] + "/" + kv.Value[0] + " no 1º, " + kv.Value[2] + "/" + kv.Value[0] + " nos 5 primeiros");
            System.IO.File.WriteAllLines(Path.Combine(outDir, "pontuacao.txt"), lines, new UTF8Encoding(false));
            foreach (var l in lines) Program.Say(l);
            return 0;
        }

        private static string Pct(int a, int b) { return b == 0 ? "—" : (100.0 * a / b).ToString("F1", Inv) + "%"; }

        // ------------------------------------------------------------------ helpers

        private static List<Item> LoadItems(string indexDir)
        {
            var m = Program.ParseJson(System.IO.File.ReadAllBytes(Path.Combine(indexDir, "manifest.json")));
            return ((ArrayList)m["itens"]).Cast<Dictionary<string, object>>().Select(d => new Item
            {
                Id = S(d, "id"), Theme = S(d, "tema"), Source = S(d, "fonte"), Role = S(d, "papel"), PageUrl = S(d, "pagina"), MediaUrl = S(d, "midia"),
                Title = S(d, "titulo"), Creator = S(d, "autor"), License = S(d, "licenca"), File = S(d, "arquivo"), Sha256 = S(d, "sha256"), Group = S(d, "grupo")
            }).ToList();
        }

        private static string S(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, Inv) : ""; }
        private static bool HasWord(string text, List<string> words)
        {
            var tokens = new HashSet<string>(text.Split(new[] { ' ', ',', '.', ';', ':', '-', '_', '/', '(', ')', '|', '"', '\'' }, StringSplitOptions.RemoveEmptyEntries));
            return words.Any(tokens.Contains);
        }
        private static string StripTags(string s) { return System.Text.RegularExpressions.Regex.Replace(s, "<[^>]+>", "").Trim(); }
        private static string Clean(string s) { return (s ?? "").Replace(';', ',').Replace('\n', ' ').Replace('\r', ' '); }
        private static int StableHash(string s) { unchecked { int h = (int)2166136261; foreach (char c in s) { h ^= c; h *= 16777619; } return h & 0x7fffffff; } }

        private static BitmapSource Freeze(BitmapSource b) { if (b.CanFreeze) b.Freeze(); return b; }

        private static BitmapSource LoadBitmap(string path, int maxSide)
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bi.StreamSource = new MemoryStream(System.IO.File.ReadAllBytes(path), false);
            bi.EndInit();
            BitmapSource s = bi;
            double f = Math.Min(1.0, (double)maxSide / Math.Max(s.PixelWidth, s.PixelHeight));
            if (f < 1) s = new TransformedBitmap(s, new ScaleTransform(f, f));
            return Freeze(new FormatConvertedBitmap(s, PixelFormats.Bgr32, null, 0));
        }

        private static BitmapSource Draw(int w, int h, Action<DrawingContext> draw)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen()) draw(dc);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            return Freeze(new FormatConvertedBitmap(rtb, PixelFormats.Bgr32, null, 0));
        }

        private static BitmapSource Crop(BitmapSource s, double fx, double fy, double fw, double fh)
        {
            int x = (int)(s.PixelWidth * fx), y = (int)(s.PixelHeight * fy);
            int w = Math.Min(s.PixelWidth - x, (int)(s.PixelWidth * fw)), h = Math.Min(s.PixelHeight - y, (int)(s.PixelHeight * fh));
            return Freeze(new CroppedBitmap(s, new Int32Rect(x, y, w, h)));
        }

        private static BitmapSource Rotate(BitmapSource s, double deg)
        {
            double r = deg * Math.PI / 180, c = Math.Abs(Math.Cos(r)), si = Math.Abs(Math.Sin(r));
            int w = (int)Math.Ceiling(s.PixelWidth * c + s.PixelHeight * si), h = (int)Math.Ceiling(s.PixelWidth * si + s.PixelHeight * c);
            return Draw(w, h, dc =>
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h));
                dc.PushTransform(new RotateTransform(deg, w / 2.0, h / 2.0));
                dc.DrawImage(s, new Rect((w - s.PixelWidth) / 2.0, (h - s.PixelHeight) / 2.0, s.PixelWidth, s.PixelHeight));
                dc.Pop();
            });
        }

        private static BitmapSource Brightness(BitmapSource s, double gain, double offset)
        {
            var conv = new FormatConvertedBitmap(s, PixelFormats.Bgr32, null, 0);
            int stride = conv.PixelWidth * 4;
            var px = new byte[stride * conv.PixelHeight];
            conv.CopyPixels(px, stride, 0);
            for (int i = 0; i < px.Length; i++) { if ((i & 3) == 3) continue; double v = px[i] * gain + offset; px[i] = (byte)(v < 0 ? 0 : v > 255 ? 255 : v); }
            return Freeze(BitmapSource.Create(conv.PixelWidth, conv.PixelHeight, 96, 96, PixelFormats.Bgr32, null, px, stride));
        }
    }
}
