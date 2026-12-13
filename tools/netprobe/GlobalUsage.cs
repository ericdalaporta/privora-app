using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Privora.NetProbe
{
    internal enum UseKind { Article, OtherPage }

    /// <summary>A page of a Wikimedia project that EMBEDS the Commons file (same file, not a re-upload).</summary>
    internal sealed class GlobalUse
    {
        public string Title = "";
        public string Wiki = "";
        public string Url = "";
        public int Ns;
        public UseKind Kind { get { return Ns == 0 ? UseKind.Article : UseKind.OtherPage; } }
    }

    internal sealed class GlobalUsageResult
    {
        public bool Ok;
        public bool Missing;
        public string Error = "";
        public string Continue = "";
        public List<GlobalUse> Uses = new List<GlobalUse>();
    }

    internal sealed class EmbedResult
    {
        public bool Ok;
        public bool Embedded;
        public string Error = "";
    }

    /// <summary>
    /// Commons prop=globalusage (Extension:GlobalUsage): which pages of other Wikimedia projects embed a given Commons
    /// file. Input = titles found by the SHA-1 step only (never the answer key). It finds embedding of the SAME Commons
    /// file inside Wikimedia projects; it does not see independent re-uploads or anything outside Wikimedia.
    /// Every request goes through the Wikimedia User-Agent contact gate in Http.
    /// </summary>
    internal static class GlobalUsage
    {
        private const string Api = "https://commons.wikimedia.org/w/api.php";

        public static string QueryUrl(string fileTitle, string gucontinue)
        {
            if (fileTitle == null || !fileTitle.StartsWith("File:", StringComparison.Ordinal) || fileTitle.Length <= 5)
                throw new ArgumentException("globalusage aceita só títulos de arquivo (File:...).");
            return Api + "?action=query&format=json&formatversion=2&prop=globalusage&guprop=url%7Cnamespace&gulimit=100&maxlag=5&titles=" +
                   Uri.EscapeDataString(fileTitle) + (string.IsNullOrEmpty(gucontinue) ? "" : "&gucontinue=" + Uri.EscapeDataString(gucontinue));
        }

        public static GlobalUsageResult Parse(byte[] body)
        {
            var r = new GlobalUsageResult();
            Dictionary<string, object> json;
            try { json = Program.ParseJson(body); } catch (Exception) { r.Error = "Resposta não é JSON."; return r; }
            if (json == null) { r.Error = "Resposta vazia."; return r; }
            var err = Program.Path_(json, "error") as Dictionary<string, object>;
            if (err != null) { r.Error = "Erro da API: " + S(err, "code") + " " + S(err, "info"); return r; }
            var page = Program.Path_(json, "query", "pages", "0") as Dictionary<string, object>;
            if (page == null) { r.Error = "Resposta sem query.pages."; return r; }
            if (page.ContainsKey("missing")) { r.Missing = true; r.Error = "Arquivo não existe no Commons."; return r; }
            foreach (var u in (Program.Path_(page, "globalusage") as ArrayList ?? new ArrayList()).OfType<Dictionary<string, object>>())
            {
                int ns;
                int.TryParse(S(u, "ns"), NumberStyles.Integer, CultureInfo.InvariantCulture, out ns);
                r.Uses.Add(new GlobalUse { Title = S(u, "title"), Wiki = S(u, "wiki"), Url = S(u, "url"), Ns = ns });
            }
            r.Continue = Convert.ToString(Program.Path_(json, "continue", "gucontinue") ?? "", CultureInfo.InvariantCulture);
            r.Ok = true;
            return r;
        }

        /// <summary>Distinct titles found by the SHA-1 query step (rows that ran and had hits). Reads nothing else.</summary>
        public static List<string> TitlesFromSha1Results(string resultsTsv)
        {
            var titles = new List<string>();
            foreach (var line in File.ReadAllLines(resultsTsv).Skip(1))
            {
                var c = line.Split('\t');
                int n;
                if (c.Length < 6 || c[2] != "sim" || !int.TryParse(c[4], out n) || n == 0) continue;
                foreach (var t in c[5].Split('|').Select(x => x.Trim()).Where(x => x != ""))
                    if (!titles.Contains(t)) titles.Add(t);
            }
            return titles;
        }

        internal static string S(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : ""; }

        /// <summary>Command commons-globalusage. Blocked before the network when the owner has not set a contact.</summary>
        public static int Discover(string resultsTsv, string outDir, string sampleText)
        {
            if (resultsTsv == null || !File.Exists(resultsTsv)) { Program.Say("Informe --results <resultados.tsv da etapa SHA-1>."); return 1; }
            var titles = TitlesFromSha1Results(resultsTsv);
            Program.Say("== Commons globalusage: usos do MESMO arquivo em páginas de projetos Wikimedia (entrada: " + titles.Count + " título(s) achados por SHA-1)");
            if (titles.Count == 0) { Program.Say("ERRO: nenhum título nos resultados SHA-1; nada foi consultado."); return 1; }
            if (Http.Contact == null)
            {
                Program.Say("BLOQUEADO (antes da rede): a política de User-Agent da Wikimedia exige contato do operador, e PRIVORA_NETPROBE_CONTACT não foi definido pelo proprietário. Nenhuma consulta foi feita; isto não é \"0 usos\".");
                return 6;
            }
            int sample; if (!int.TryParse(sampleText, out sample)) sample = 3;
            var rows = new List<string> { "arquivo\twiki\tpagina\turl\tns\ttipo" };
            var articles = new List<KeyValuePair<string, GlobalUse>>();
            foreach (var t in titles)
            {
                string cont = null; int total = 0, art = 0;
                for (int pageNo = 0; pageNo < 3; pageNo++)
                {
                    var r = Parse(Http.Get(QueryUrl(t, cont), null).Body);
                    if (!r.Ok) { Program.Say("  " + t + ": ERRO " + r.Error); break; }
                    foreach (var u in r.Uses)
                    {
                        total++;
                        if (u.Kind == UseKind.Article) { art++; articles.Add(new KeyValuePair<string, GlobalUse>(t, u)); }
                        rows.Add(string.Join("\t", t, u.Wiki, u.Title.Replace('\t', ' '), u.Url, u.Ns.ToString(CultureInfo.InvariantCulture), u.Kind == UseKind.Article ? "artigo (uso incorporado)" : "outra página (uso incorporado)"));
                    }
                    cont = r.Continue;
                    Thread.Sleep(1000);
                    if (string.IsNullOrEmpty(cont)) break;
                }
                Program.Say("  " + t + ": " + total + " uso(s) incorporado(s), " + art + " em artigos" + (string.IsNullOrEmpty(cont) ? "" : " (mais páginas não lidas: limite de 3 lotes)"));
            }
            File.WriteAllLines(Path.Combine(outDir, "globalusage.tsv"), rows, new UTF8Encoding(false));

            // small sample: page answers 200 AND the page's own wiki lists the file among its images
            var amostra = new List<string> { "arquivo\tpagina_url\thttp\tincorpora" };
            foreach (var kv in articles.GroupBy(x => x.Value.Wiki).Select(g => g.First()).Take(sample))
            {
                string status, embedded;
                try { status = Http.Get(kv.Value.Url, null).Status.ToString(CultureInfo.InvariantCulture); } catch (Exception ex) { status = "falha:" + ex.GetType().Name; }
                Thread.Sleep(1000);
                try
                {
                    var e = EmbedCheck.Parse(Http.Get(EmbedCheck.QueryUrl(kv.Value.Wiki, kv.Value.Title, kv.Key), null).Body, kv.Key);
                    embedded = !e.Ok ? "erro: " + e.Error : e.Embedded ? "sim" : "não";
                }
                catch (Exception ex) { embedded = "falha:" + ex.GetType().Name; }
                Thread.Sleep(1000);
                amostra.Add(string.Join("\t", kv.Key, kv.Value.Url, status, embedded));
                Program.Say("  amostra: " + kv.Value.Url + " -> HTTP " + status + ", incorpora " + kv.Key + ": " + embedded);
            }
            File.WriteAllLines(Path.Combine(outDir, "amostra-incorporacao.tsv"), amostra, new UTF8Encoding(false));
            Program.Say("Limites: só usos do mesmo arquivo do Commons dentro de projetos Wikimedia; republicações independentes e sites externos não aparecem.");
            return 0;
        }
    }

    /// <summary>prop=images on the page's own wiki: does the page really list the file among the images it uses?</summary>
    internal static class EmbedCheck
    {
        public static string QueryUrl(string wikiHost, string pageTitle, string fileTitle)
        {
            if (!Http.IsWikimediaHost(wikiHost) || wikiHost.Contains("/")) throw new ArgumentException("Conferência só em projetos Wikimedia.");
            if (fileTitle == null || !fileTitle.StartsWith("File:", StringComparison.Ordinal)) throw new ArgumentException("Título de arquivo inválido.");
            return "https://" + wikiHost + "/w/api.php?action=query&format=json&formatversion=2&prop=images&imlimit=10&maxlag=5&titles=" +
                   Uri.EscapeDataString(pageTitle ?? "") + "&imimages=" + Uri.EscapeDataString(fileTitle);
        }

        public static EmbedResult Parse(byte[] body, string fileTitle)
        {
            var r = new EmbedResult();
            Dictionary<string, object> json;
            try { json = Program.ParseJson(body); } catch (Exception) { r.Error = "Resposta não é JSON."; return r; }
            if (json == null) { r.Error = "Resposta vazia."; return r; }
            var err = Program.Path_(json, "error") as Dictionary<string, object>;
            if (err != null) { r.Error = "Erro da API: " + GlobalUsage.S(err, "code"); return r; }
            var page = Program.Path_(json, "query", "pages", "0") as Dictionary<string, object>;
            if (page == null) { r.Error = "Resposta sem query.pages."; return r; }
            if (page.ContainsKey("missing") || page.ContainsKey("invalid")) { r.Error = "Página não existe."; return r; }
            string want = Name(fileTitle);
            r.Embedded = (Program.Path_(page, "images") as ArrayList ?? new ArrayList()).OfType<Dictionary<string, object>>().Any(i => Name(GlobalUsage.S(i, "title")) == want);
            r.Ok = true;
            return r;
        }

        // namespace-independent file name ("Ficheiro:", "Datei:", "File:" ...), underscores as spaces, first letter case-insensitive
        private static string Name(string title)
        {
            string t = (title ?? "").Replace('_', ' ').Trim();
            int i = t.IndexOf(':');
            if (i >= 0) t = t.Substring(i + 1).Trim();
            return t.Length == 0 ? t : char.ToUpperInvariant(t[0]) + t.Substring(1);
        }
    }
}
