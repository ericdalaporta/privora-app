using System;
using Privora.Core;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using Privora.NetProbe;

namespace Privora.VisionHelper
{
    internal enum SearchState { Found, NoMatches, Cancelled, NoKey, Refused, QuotaExceeded, Unavailable, ProviderError, NetworkFailure, BudgetBlocked, LocalFailure, MinorBlocked, DeclarationMissing }

    internal sealed class SearchOutcome
    {
        public SearchState State;
        public VisionResult Result = new VisionResult();
        public string Detail = "";
    }

    internal sealed class SaveResult { public bool Ok = false; public string Message = ""; }

    /// <summary>ADR-0014: "Levar ao Privora". Only addresses, kinds, source names and public titles go to the app.</summary>
    internal static class BridgeSend
    {
        /// <summary>Folder shared with the app (honors the test-mode redirect on both sides).</summary>
        public static string DataDir { get { return Privora.Core.AppPaths.DataDir; } }
    }

    internal sealed class ControlLink { public string Id = "", Kind = "", Copy = "", Url = "", Title = ""; }

    internal sealed class ControlsOutcome
    {
        public SearchState State = SearchState.NoKey;
        public int ExitCode = -1;
        public List<string> Rows = new List<string>();
        public List<ControlLink> Links = new List<ControlLink>();
        public string Detail = "";
    }

    /// <summary>
    /// Logic of the helper, without UI. Order of a search, always: image checked locally -> key present -> the person
    /// confirms -> one POST. A missing key, a refusal or a local check stops before any request. Errors are never
    /// reported as "no matches".
    /// </summary>
    internal static class HelperCore
    {
        public static List<Privora.Core.BridgeItem> BridgeItems(SearchOutcome o)
        {
            var list = new List<Privora.Core.BridgeItem>();
            if (o == null || o.Result == null) return list;
            foreach (var h in o.Result.Pages) list.Add(new Privora.Core.BridgeItem { Url = h.Url, Kind = Privora.Core.BridgeKind.Page, Source = "Google Cloud Vision", Title = h.Title ?? "" });
            foreach (var h in o.Result.Files) list.Add(new Privora.Core.BridgeItem { Url = h.Url, Kind = Privora.Core.BridgeKind.File, Source = "Google Cloud Vision", Title = "" });
            return list;
        }

        public static List<Privora.Core.BridgeItem> BridgeItems(MultiOutcome o)
        {
            var list = new List<Privora.Core.BridgeItem>();
            if (o == null) return list;
            foreach (var h in o.Hits)
                list.Add(new Privora.Core.BridgeItem { Url = h.Url, Kind = h.Kinds == "Arquivo" ? Privora.Core.BridgeKind.File : Privora.Core.BridgeKind.Page,
                    Source = string.Join(", ", h.Sources), Title = h.Title ?? "" });
            return list;
        }

        public static string BridgeConfirmation(int n)
        {
            return "Levar " + n + " endereço(s) ao Privora?\n\n" +
                   "Vão só os endereços, o tipo (página ou arquivo), o nome da fonte e o título público da página. O auxiliar não leva a foto, o nome do arquivo, a chave nem o contato.\n\n" +
                   "Eles ficam num arquivo cifrado para a sua conta do Windows, por até 24 horas, até você importar ou descartar em Privora > Meus casos > Importar do auxiliar. " +
                   "Lá eles entram como \"a conferir\": são resultados de terceiros.";
        }

        /// <summary>Writes the hand-off only after confirmation. Never logs addresses.</summary>
        public static SaveResult SendToApp(string dataDir, List<Privora.Core.BridgeItem> items, DateTime nowUtc, Func<string, bool> confirm)
        {
            var r = new SaveResult();
            int n = items == null ? 0 : items.Count(i => Privora.Core.ResultBridge.Clean(i) != null);
            if (n == 0) { r.Message = "Nenhum endereço para levar ao Privora."; return r; }
            if (!confirm(BridgeConfirmation(n))) { r.Message = "Nada foi levado ao Privora."; return r; }
            try
            {
                int written = Privora.Core.ResultBridge.Write(dataDir, items, nowUtc);
                r.Ok = written > 0;
                r.Message = r.Ok ? written + " endereço(s) prontos no Privora: abra Meus casos > Importar do auxiliar. Válido por 24 horas." : "Nada foi levado ao Privora.";
            }
            catch (Exception ex) { r.Message = "Não foi possível levar ao Privora (" + ex.GetType().Name + "). Nada foi gravado."; }
            return r;
        }
        public const string Target = "Privora/GoogleVision";
        /// <summary>Key reader; replaced only by the offline tests.</summary>
        internal static Func<string, string> ReadKey = CredentialStore.Read;
        /// <summary>Base64 grows the photo by 4/3 and Google caps the JSON request at 10 MB: refuse above 7 MB before asking.</summary>
        public const int MaxPhotoBytes = 7 * 1024 * 1024;
        public const string BillingNote =
            "O Cloud Vision só funciona com faturamento ativado no projeto do Google Cloud, inclusive no teste gratuito. No teste, o uso sai dos créditos; " +
            "numa conta paga, o que passar das 1.000 unidades grátis por mês pode ser cobrado. O limite local de 900 tentativas em 32 dias reduz o risco, " +
            "mas não substitui um alerta de orçamento configurado no Google Cloud.";
        public static string BudgetPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Privora-Local", "quota", "vision.bin"); }
        }

        /// <summary>Attempts recorded by VisionBudget in the last 32 days. Read-only: never reserves; 0 when absent or unreadable.</summary>
        public static int BudgetUsed(string path, DateTime nowUtc)
        {
            try
            {
                if (!File.Exists(path)) return 0;
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var r = new BinaryReader(f))
                {
                    long start = nowUtc.AddDays(-32).Ticks; int n = 0;
                    while (f.Length - f.Position >= 8) if (r.ReadInt64() > start) n++;
                    return n;
                }
            }
            catch (IOException) { return 0; }
            catch (UnauthorizedAccessException) { return 0; }
        }

        public static SaveResult SaveKey(string raw, Func<string, string, string, bool> writer)
        {
            string s = (raw ?? "").Trim();
            if (s == "") return new SaveResult { Message = "Digite ou cole a chave antes de salvar. Nada foi salvo." };
            if (s.Length < 20 || s.Length > 200 || s.Any(c => c <= ' ' || c > '~'))
                return new SaveResult { Message = "Formato inválido: a chave do Google é um texto contínuo, sem espaços (normalmente começa com AIza). Nada foi salvo." };
            bool ok = writer(Target, "api", s);
            return ok
                ? new SaveResult { Ok = true, Message = "Chave salva no Gerenciador de Credenciais do Windows (" + Target + "). O valor não é exibido." }
                : new SaveResult { Message = "O Windows recusou a gravação da chave. Nada foi salvo." };
        }

        public static string KeyStatus(Func<string, bool> exists)
        {
            return exists(Target) ? "Chave salva no Windows (valor oculto)." : "Nenhuma chave salva ainda.";
        }

        public static bool IsClickable(string url)
        {
            Uri u;
            return !string.IsNullOrEmpty(url) && Uri.TryCreate(url, UriKind.Absolute, out u) &&
                   (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps) && u.Host != "";
        }

        public static bool IsError(SearchState s) { return s != SearchState.Found && s != SearchState.NoMatches && s != SearchState.Cancelled; }

        private static string Short(string s) { s = (s ?? "").Trim(); return s.Length > 200 ? s.Substring(0, 200) + "…" : s; }

        public static string Message(SearchOutcome o)
        {
            string d = Short(o.Detail);
            switch (o.State)
            {
                case SearchState.Found:
                    return "Pesquisa feita: " + o.Result.Pages.Count + " página(s) e " + o.Result.Files.Count + " arquivo(s) de imagem com correspondência." +
                           (o.Result.Partial ? " Resultado parcial: pode estar incompleto." : "") + " " + CoverageNotice.AdultSitesWeb;
                case SearchState.NoMatches:
                    return "Pesquisa feita: nenhuma correspondência no índice do Google. Isso não prova que a foto não esteja na internet. " + CoverageNotice.AdultSitesWeb;
                case SearchState.Cancelled: return "Envio cancelado. Nada foi enviado.";
                case SearchState.NoKey: return "Não foi possível pesquisar: nenhuma chave salva. Salve a chave na aba Configuração.";
                case SearchState.Refused: return "Não foi possível pesquisar: recusado antes do envio" + (d != "" ? " (" + d + ")" : "") + ".";
                case SearchState.QuotaExceeded: return "Não foi possível pesquisar: cota do Google esgotada. Tente mais tarde.";
                case SearchState.Unavailable: return "Não foi possível pesquisar: o Google recusou a chave ou o projeto (chave inválida, API Cloud Vision desativada ou faturamento não ativado)" + (d != "" ? ". Motivo informado: " + d : "") + ".";
                case SearchState.LocalFailure: return "Não foi possível pesquisar: falha neste computador" + (d != "" ? " (" + d + ")" : "") + ".";
                case SearchState.NetworkFailure: return "Não foi possível pesquisar: falha de rede" + (d != "" ? " (" + d + ")" : "") + ".";
                case SearchState.BudgetBlocked: return "Não foi possível pesquisar: limite local de segurança atingido (900 tentativas em 32 dias).";
                case SearchState.MinorBlocked: return Safeguards.Message(GateResult.MinorBlocked);
                case SearchState.DeclarationMissing: return d != "" ? d : Safeguards.Message(GateResult.OwnershipMissing);
                default: return "Não foi possível pesquisar: erro do Google" + (d != "" ? " (" + d + ")" : "") + ".";
            }
        }

        /// <summary>Local checks before anything is asked or sent: size, format accepted by Google, 7 MB cap. null = ok.</summary>
        public static string PhotoProblem(byte[] image)
        {
            try { VisionParse.BuildRequest(image, 1); }
            catch (ArgumentException ex) { return ex.Message; }
            var kind = Privora.Core.Imaging.ImageFormatSniffer.Detect(image);
            if (kind == Privora.Core.Imaging.ImageFormatKind.Unknown || kind == Privora.Core.Imaging.ImageFormatKind.Heif ||
                kind == Privora.Core.Imaging.ImageFormatKind.Avif || kind == Privora.Core.Imaging.ImageFormatKind.JpegXr)
                return "formato " + kind + " não aceito pelo Google; salve a foto como JPEG ou PNG";
            if (image.Length > MaxPhotoBytes) return "a foto tem " + (image.Length / (1024 * 1024)) + " MB; o limite é 7 MB. Salve uma cópia menor em JPEG";
            return null;
        }

        /// <summary>
        /// The only entry point used by the window: the declaration is checked before the photo is read. Minors and
        /// missing declarations stop here, with no read, no question and no request.
        /// </summary>
        public static SearchOutcome SearchDeclaredPhoto(SendDeclaration d, string photoPath, Func<string, byte[]> readPhoto, Func<bool> confirm)
        {
            byte[] image;
            GateResult gate;
            try { gate = Safeguards.CheckAndRead(d, photoPath, readPhoto, out image); }
            catch (Exception ex) { return new SearchOutcome { State = SearchState.LocalFailure, Detail = "não consegui ler a foto (" + ex.GetType().Name + ")" }; }
            if (gate == GateResult.MinorBlocked) return new SearchOutcome { State = SearchState.MinorBlocked, Detail = Safeguards.Message(gate) };
            if (gate != GateResult.Ok) return new SearchOutcome { State = SearchState.DeclarationMissing, Detail = Safeguards.Message(gate) };
            try { return SearchOwnPhoto(image, confirm); }
            finally { if (image != null) Array.Clear(image, 0, image.Length); }
        }

        public static string OwnPhotoConfirmation(string name, int kb, int budgetUsed)
        {
            return "A foto \"" + name + "\" (" + kb + " KB) será enviada ao Google Cloud Vision para procurar páginas com a mesma imagem.\n\n" +
                   Safeguards.InternationalNote + " Segundo a documentação do Google, imagens de consultas síncronas não ficam guardadas; o Privora não consegue verificar isso.\n\n" +
                   "Usa 1 tentativa (" + budgetUsed + " de 900 usadas nos últimos 32 dias). Com faturamento ativo, uso acima das 1.000 unidades grátis do mês pode ser cobrado.\n\nEnviar agora?";
        }

        public static SearchOutcome SearchOwnPhoto(byte[] image, Func<bool> confirm)
        {
            var o = new SearchOutcome();
            string problem = PhotoProblem(image);
            if (problem != null) { o.State = SearchState.Refused; o.Detail = problem; return o; }
            byte[] body = VisionParse.BuildRequest(image, 50);
            string key = ReadKey(Target);
            if (key == null) { o.State = SearchState.NoKey; return o; }
            if (!confirm()) { o.State = SearchState.Cancelled; return o; }
            try
            {
                var resp = Http.PostBytes(VisionParse.Endpoint, new Dictionary<string, string> { { "X-goog-api-key", key } }, body, "application/json; charset=utf-8");
                var r = VisionParse.Parse(resp.Status, resp.Body);
                o.Result = r;
                o.Detail = VisionParse.Redact(r.Detail, key);
                switch (r.Outcome)
                {
                    case VisionOutcome.Found: o.State = SearchState.Found; break;
                    case VisionOutcome.NoMatches: o.State = SearchState.NoMatches; break;
                    case VisionOutcome.QuotaExceeded: o.State = SearchState.QuotaExceeded; break;
                    case VisionOutcome.Unavailable: o.State = SearchState.Unavailable; break;
                    default: o.State = SearchState.ProviderError; break;
                }
            }
            catch (PolicyBlockedException ex) { o.State = SearchState.BudgetBlocked; o.Detail = ex.Message; }
            catch (WebException ex) { o.State = SearchState.NetworkFailure; o.Detail = ex.Status.ToString(); }
            catch (Exception ex) { o.State = SearchState.LocalFailure; o.Detail = ex.GetType().Name + ": " + VisionParse.Redact(ex.Message, key); }
            return o;
        }

        /// <summary>Real Vision proof over the public controls shipped next to the helper (manifest + folder).</summary>
        public static ControlsOutcome RunControls(string baseDir, string outDir, Func<bool> confirm)
        {
            var o = new ControlsOutcome();
            string manifest = Path.Combine(baseDir, "controles-vision.tsv"), ctl = Path.Combine(baseDir, "controles-publicos");
            List<ControlEntry> man;
            try { man = VisionControls.ParseManifest(File.Exists(manifest) ? File.ReadAllText(manifest) : ""); }
            catch (FormatException ex) { o.State = SearchState.Refused; o.Detail = "manifesto de controles ausente ou inválido: " + ex.Message; return o; }
            var loc = VisionControls.Locate(man, ctl);
            if (loc.Missing.Count > 0)
            {
                o.State = SearchState.Refused;
                o.Detail = loc.Missing.Count + " controle(s) ausente(s) ou alterado(s): " + string.Join(", ", loc.Missing.Select(m => m.Id));
                return o;
            }
            if (VisionConnector.ReadCredential(Target) == null) { o.State = SearchState.NoKey; return o; }
            if (!confirm()) { o.State = SearchState.Cancelled; return o; }
            try { o.ExitCode = VisionBatch.Run(manifest, ctl, outDir, true, 50); }
            catch (PolicyBlockedException ex) { o.State = SearchState.BudgetBlocked; o.Detail = ex.Message; return o; }
            catch (WebException ex) { o.State = SearchState.NetworkFailure; o.Detail = ex.Status.ToString(); return o; }
            catch (Exception ex) { o.State = SearchState.LocalFailure; o.Detail = ex.GetType().Name + ": " + ex.Message; return o; }
            return ReadControlsOutput(outDir, o.ExitCode);
        }

        /// <summary>Reads resultados.tsv and urls.tsv of a batch (offline). Links: pages first, then image files.</summary>
        public static ControlsOutcome ReadControlsOutput(string outDir, int exitCode)
        {
            var o = new ControlsOutcome { ExitCode = exitCode };
            string res = Path.Combine(outDir, "resultados.tsv"), urls = Path.Combine(outDir, "urls.tsv");
            if (File.Exists(res))
                foreach (var l in File.ReadAllLines(res).Skip(1))
                {
                    var f = l.Split('\t');
                    if (f.Length >= 8) o.Rows.Add(f[0] + " — " + f[2] + " — " + f[7] + " — " + f[4] + " página(s), " + f[5] + " arquivo(s)" + (f[3] != "" ? " — " + f[3] : ""));
                }
            if (File.Exists(urls))
                foreach (var l in File.ReadAllLines(urls).Skip(1))
                {
                    var f = l.Split('\t');
                    if (f.Length >= 4) o.Links.Add(new ControlLink { Id = f[0], Kind = f[1], Copy = f[2], Url = f[3], Title = f.Length > 4 ? f[4] : "" });
                }
            o.Links = o.Links.Where(l => l.Kind == "pagina").Concat(o.Links.Where(l => l.Kind != "pagina")).ToList();
            switch (o.ExitCode)
            {
                case 0: case 2: o.State = SearchState.Found; break;
                case 3: o.State = SearchState.NetworkFailure; break;
                case 6: o.State = SearchState.NoKey; break;
                case 1: o.State = SearchState.Refused; break;
                default:
                    string all = string.Join(" ", o.Rows);
                    o.State = all.Contains("cota esgotada") ? SearchState.QuotaExceeded : all.Contains("chave, API ou faturamento") ? SearchState.Unavailable : SearchState.ProviderError;
                    o.Detail = "veja a lista: algum controle não pôde ser pesquisado";
                    break;
            }
            return o;
        }

        public static string ControlsMessage(ControlsOutcome o)
        {
            if (o.State != SearchState.Found) return Message(new SearchOutcome { State = o.State, Detail = o.Detail });
            return o.ExitCode == 0
                ? "Pesquisa feita: todos os controles como esperado (positivos encontrados, negativo sem correspondência)."
                : "Pesquisa feita, mas algum controle ficou fora do esperado (veja a lista). Isso mede a cobertura do Google, não é falha do Privora.";
        }
    }
}
