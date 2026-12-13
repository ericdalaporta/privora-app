using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Privora.Core.Imaging;

namespace Privora.NetProbe
{
    /// <summary>One public control of the Vision proof, pinned by the SHA-1 of its bytes.</summary>
    internal sealed class ControlEntry
    {
        public string Id = "", Sha1 = "", Kind = "", Origin = "", Expect = "";
        /// <summary>A control with no expected URL text is a negative: a correct search returns no page and no file.</summary>
        public bool IsNegative { get { return Expect == ""; } }
    }

    internal sealed class ControlLocation
    {
        public List<KeyValuePair<ControlEntry, string>> Found = new List<KeyValuePair<ControlEntry, string>>();
        public List<ControlEntry> Missing = new List<ControlEntry>();
        public List<string> Ignored = new List<string>();
    }

    /// <summary>
    /// Manifest of public controls (tools/netprobe/controles-vision.tsv): id, sha1, tipo, origem, espera. Controls are
    /// found by the SHA-1 of their bytes, never by file name, so an altered or unknown file can never be sent: a file
    /// that is not in the manifest is listed as ignored and stays on the machine.
    /// </summary>
    internal static class VisionControls
    {
        public static List<ControlEntry> ParseManifest(string text)
        {
            var list = new List<ControlEntry>();
            foreach (var raw in (text ?? "").Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Trim() == "" || line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("id\t", StringComparison.Ordinal)) continue;
                var f = line.Split('\t');
                if (f.Length < 4 || f.Length > 5) throw new FormatException("linha com " + f.Length + " colunas (esperado: id, sha1, tipo, origem, espera)");
                var e = new ControlEntry { Id = f[0].Trim(), Sha1 = f[1].Trim().ToLowerInvariant(), Kind = f[2].Trim(), Origin = f[3].Trim(), Expect = f.Length == 5 ? f[4].Trim() : "" };
                if (!Regex.IsMatch(e.Id, "^[a-z0-9][a-z0-9-]{0,40}$")) throw new FormatException("id inválido: " + e.Id);
                if (!Regex.IsMatch(e.Sha1, "^[0-9a-f]{40}$")) throw new FormatException("SHA-1 inválido em " + e.Id);
                Uri u;
                bool synthetic = e.Origin == "sintetico-local" && e.IsNegative;
                if (!synthetic && (!Uri.TryCreate(e.Origin, UriKind.Absolute, out u) || u.Scheme != Uri.UriSchemeHttps)) throw new FormatException("origem sem https em " + e.Id);
                if (list.Any(x => x.Id == e.Id || x.Sha1 == e.Sha1)) throw new FormatException("id ou SHA-1 repetido: " + e.Id);
                list.Add(e);
            }
            if (list.Count == 0) throw new FormatException("manifesto sem controles");
            return list;
        }

        public static ControlLocation Locate(List<ControlEntry> manifest, string folder)
        {
            var loc = new ControlLocation();
            var bySha = new Dictionary<string, string>();
            if (folder != null && Directory.Exists(folder))
            {
                foreach (var p in Directory.GetFiles(folder).OrderBy(x => x, StringComparer.Ordinal))
                {
                    var b = File.ReadAllBytes(p);
                    if (ImageFormatSniffer.Detect(b) == ImageFormatKind.Unknown) continue;
                    string sha = Program.Sha1(b);
                    if (manifest.Any(m => m.Sha1 == sha)) { if (!bySha.ContainsKey(sha)) bySha[sha] = p; }
                    else loc.Ignored.Add(Path.GetFileName(p));
                }
            }
            foreach (var m in manifest)
            {
                string p;
                if (bySha.TryGetValue(m.Sha1, out p)) loc.Found.Add(new KeyValuePair<ControlEntry, string>(m, p));
                else loc.Missing.Add(m);
            }
            return loc;
        }

        internal static string Ext(byte[] b)
        {
            switch (ImageFormatSniffer.Detect(b)) { case ImageFormatKind.Png: return ".png"; case ImageFormatKind.Gif: return ".gif"; case ImageFormatKind.Webp: return ".webp"; default: return ".jpg"; }
        }

        /// <summary>Offline: copies the controls whose bytes match the manifest to a durable folder as id + extension.</summary>
        public static int Stage(string manifestPath, string from, string to)
        {
            Program.Say("== Controles públicos do Vision: conferência de integridade e cópia (sem rede)");
            if (manifestPath == null || !File.Exists(manifestPath) || to == null) { Program.Say("Informe --manifest <tsv> --from <pasta> --to <pasta>."); return 1; }
            List<ControlEntry> man;
            try { man = ParseManifest(File.ReadAllText(manifestPath)); }
            catch (FormatException ex) { Program.Say("Manifesto inválido: " + ex.Message); return 1; }
            var loc = Locate(man, from);
            foreach (var m in loc.Missing) Program.Say("  FALTA " + m.Id + " (SHA-1 " + m.Sha1 + "; origem " + m.Origin + ")");
            if (loc.Ignored.Count > 0) Program.Say("  " + loc.Ignored.Count + " arquivo(s) fora do manifesto ignorado(s); não são copiados.");
            if (loc.Missing.Count > 0) { Program.Say("PARADO: " + loc.Missing.Count + " controle(s) ausente(s) ou com bytes diferentes. Nada foi copiado."); return 1; }
            Directory.CreateDirectory(to);
            foreach (var kv in loc.Found)
            {
                var b = File.ReadAllBytes(kv.Value);
                string dest = Path.Combine(to, kv.Key.Id + Ext(b));
                File.WriteAllBytes(dest, b);
                bool same = Program.Sha1(File.ReadAllBytes(dest)) == kv.Key.Sha1;
                Program.Say("  " + kv.Key.Id + ": " + b.Length + " bytes, SHA-1 " + (same ? "confere" : "DIFERENTE") + " (" + kv.Key.Kind + "; origem " + kv.Key.Origin + ")");
                if (!same) return 1;
            }
            Program.Say("OK: " + loc.Found.Count + " controle(s) em \"" + Path.GetFileName(to.TrimEnd('\\', '/')) + "\".");
            return 0;
        }
    }

    /// <summary>
    /// Command "vision-batch": the real Vision proof over the pinned public controls, in one process.
    /// Order, always: manifest and integrity (offline) -> every request built (offline) -> without --send: simulation (4)
    /// -> without the credential: blocked (6) -> one POST per control. Results separate page URLs from image-file URLs
    /// and searched-with-no-match from could-not-search. Quota or key/billing errors stop the batch (the rest would fail
    /// the same way and are marked as not searched). Exit: 0 all controls as expected; 2 searched, some control not as
    /// expected; 3 network failure; 5 could not search; 1 input/integrity; 4 simulation; 6 blocked.
    /// </summary>
    internal static class VisionBatch
    {
        private const string CredentialName = "Privora/GoogleVision";
        private const string Header = "id\ttipo\tsituacao\tdetalhe\tpaginas\tarquivos\tparcial\tcontrole\torigem";

        private static string Clean(string s) { return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }

        private static string Row(ControlEntry c, string state, string detail, int pages, int files, bool partial, string verdict)
        {
            return string.Join("\t", c.Id, c.Kind, state, Clean(detail), pages.ToString(), files.ToString(), partial ? "sim" : "não", verdict, c.Origin);
        }

        public static int Run(string manifestPath, string controls, string outDir, bool send, int max)
        {
            bool offlineBefore = Http.Offline;
            Http.Offline = true;
            try { return RunCore(manifestPath, controls, outDir, send, max, offlineBefore); }
            finally { Http.Offline = offlineBefore; }
        }

        private static int RunCore(string manifestPath, string controls, string outDir, bool send, int max, bool offlineBefore)
        {
            Program.Say("== Cloud Vision em lote, controles públicos fixados por SHA-1 (" + (send ? "envio solicitado" : "simulação") + ")");
            if (manifestPath == null || !File.Exists(manifestPath)) { Program.Say("Informe --manifest <tsv> --controls <pasta>. Nada foi enviado."); return 1; }
            List<ControlEntry> man;
            try { man = VisionControls.ParseManifest(File.ReadAllText(manifestPath)); }
            catch (FormatException ex) { Program.Say("Manifesto inválido: " + ex.Message + ". Nada foi enviado."); return 1; }

            var loc = VisionControls.Locate(man, controls);
            if (loc.Ignored.Count > 0) Program.Say(loc.Ignored.Count + " arquivo(s) fora do manifesto: ignorado(s), NUNCA enviados.");
            foreach (var m in loc.Missing) Program.Say("  FALTA " + m.Id + " (ausente ou com bytes diferentes do SHA-1 fixado)");
            if (loc.Missing.Count > 0) { Program.Say("PARADO antes da rede: integridade dos controles não confere. Nada foi enviado."); return 1; }
            Program.Say("Integridade: " + loc.Found.Count + " controle(s) conferido(s) pelo SHA-1 dos bytes.");

            var bodies = new List<byte[]>();
            foreach (var kv in loc.Found)
            {
                try { bodies.Add(VisionParse.BuildRequest(File.ReadAllBytes(kv.Value), max)); }
                catch (ArgumentException ex) { Program.Say("RECUSADO antes do envio (" + kv.Key.Id + "): " + ex.Message + ". Nada foi enviado."); return 1; }
            }

            Directory.CreateDirectory(outDir);
            var rows = new List<string> { Header };
            var urls = new List<string> { "id\ttipo_url\tcopia\turl\ttitulo" };
            string resPath = Path.Combine(outDir, "resultados.tsv"), urlPath = Path.Combine(outDir, "urls.tsv");

            if (!send)
            {
                for (int i = 0; i < loc.Found.Count; i++)
                {
                    var c = loc.Found[i].Key;
                    rows.Add(Row(c, "SIMULACAO", "pedido de " + bodies[i].Length + " bytes; nada enviado", 0, 0, false, "—"));
                    Program.Say("  " + c.Id + ": pedido de " + bodies[i].Length + " bytes montado; nada enviado");
                }
                File.WriteAllLines(resPath, rows, new UTF8Encoding(false));
                Program.Say("SIMULAÇÃO: nada foi enviado. Com --send seriam " + loc.Found.Count + " unidade(s) da cota (1.000/mês grátis). Requisições de rede: 0.");
                return 4;
            }

            string key = VisionConnector.ReadCredential(CredentialName);
            if (key == null)
            {
                Program.Say("BLOQUEADO: credencial \"" + CredentialName + "\" ausente. Nenhuma pesquisa foi feita; isto NÃO é \"sem correspondências\". Requisições de rede: 0.");
                return 6;
            }

            Http.Offline = offlineBefore;
            string respDir = Path.Combine(outDir, "respostas");
            Directory.CreateDirectory(respDir);
            bool couldNot = false, netFail = false, notAsExpected = false;
            string stopReason = null;
            int sent = 0;
            for (int i = 0; i < loc.Found.Count; i++)
            {
                var c = loc.Found[i].Key;
                if (stopReason != null) { rows.Add(Row(c, "NAO_PESQUISADO", stopReason, 0, 0, false, "—")); continue; }
                Http.Response resp;
                try
                {
                    sent++;
                    resp = Http.PostBytes(VisionParse.Endpoint, new Dictionary<string, string> { { "X-goog-api-key", key } }, bodies[i], "application/json; charset=utf-8");
                }
                catch (WebException ex)
                {
                    netFail = true;
                    rows.Add(Row(c, "NAO_PESQUISADO", "falha de rede: " + ex.Status, 0, 0, false, "—"));
                    Program.Say("  " + c.Id + ": NÃO PESQUISADO, falha de rede (" + ex.Status + ")");
                    continue;
                }
                catch (Exception ex)
                {
                    if (ex is PolicyBlockedException) throw;
                    netFail = true;
                    rows.Add(Row(c, "NAO_PESQUISADO", "falha: " + ex.GetType().Name, 0, 0, false, "—"));
                    Program.Say("  " + c.Id + ": NÃO PESQUISADO, " + ex.GetType().Name + " " + VisionParse.Redact(ex.Message, key));
                    continue;
                }

                File.WriteAllBytes(Path.Combine(respDir, c.Id + ".json"), VisionParse.SafeBody(resp.Body, key));
                var r = VisionParse.Parse(resp.Status, resp.Body);
                string detail = VisionParse.Redact(r.Detail, key);
                if (!r.Searched)
                {
                    couldNot = true;
                    string why = r.Outcome == VisionOutcome.QuotaExceeded ? "cota esgotada" : r.Outcome == VisionOutcome.Unavailable ? "chave, API ou faturamento indisponível" : "erro do fornecedor";
                    rows.Add(Row(c, "NAO_PESQUISADO", why + " (HTTP " + resp.Status + "): " + detail, 0, 0, false, "—"));
                    Program.Say("  " + c.Id + ": NÃO FOI POSSÍVEL PESQUISAR, " + why + " (HTTP " + resp.Status + ")");
                    if (r.Outcome != VisionOutcome.ProviderError) stopReason = "lote interrompido: " + why + " em " + c.Id;
                    continue;
                }

                foreach (var h in r.Pages) urls.Add(string.Join("\t", c.Id, "pagina", h.FullMatch ? "completa" : "parcial", Clean(h.Url), Clean(h.Title)));
                foreach (var h in r.Files) urls.Add(string.Join("\t", c.Id, "arquivo", h.FullMatch ? "completa" : "parcial", Clean(h.Url), ""));
                var all = r.Pages.Concat(r.Files).Select(h => h.Url).ToList();
                string verdict;
                if (c.IsNegative) verdict = all.Count == 0 ? "VN" : "FP-revisar";
                else
                {
                    var needles = c.Expect.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x != "");
                    verdict = needles.All(n => all.Any(u => u.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0)) ? "VP" : "FN";
                }
                if (verdict != "VP" && verdict != "VN") notAsExpected = true;
                string state = r.Outcome == VisionOutcome.NoMatches ? "SEM_CORRESPONDENCIAS" : "PESQUISADO";
                rows.Add(Row(c, state, r.Partial ? detail : "", r.Pages.Count, r.Files.Count, r.Partial, verdict));
                Program.Say("  " + c.Id + ": " + (state == "PESQUISADO" ? "PESQUISA REALIZADA" : "SEM CORRESPONDÊNCIAS (não prova ausência na internet)") + ", " +
                            r.Pages.Count + " página(s), " + r.Files.Count + " arquivo(s)" + (r.Partial ? ", PARCIAL" : "") + " -> " + verdict);
            }

            File.WriteAllLines(resPath, rows, new UTF8Encoding(false));
            File.WriteAllLines(urlPath, urls, new UTF8Encoding(false));
            Program.Say("Requisições ao Vision: " + sent + ". Resultados em resultados.tsv e urls.tsv (página e arquivo separados).");
            if (couldNot) return 5;
            if (netFail) return 3;
            return notAsExpected ? 2 : 0;
        }
    }
}
