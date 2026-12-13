using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Privora.Core.Imaging;

namespace Privora.NetProbe
{
    /// <summary>
    /// TinEye API adapter (official reverse image search API, documented at services.tineye.com/developers/tineyeapi,
    /// OpenAPI at api.tineye.com/rest/docs/openapi.json, read on 2026-12-12).
    ///  - Sandbox: official test environment. Same endpoint, published PUBLIC sandbox key, does not count searches and
    ///    ALWAYS returns the "melon cat" results whatever image is sent. It proves the integration contract only; it is
    ///    never a real search.
    ///  - Production: needs a TinEye API account with a purchased search bundle (paid). The key is read from the Windows
    ///    Credential Manager (generic credential "Privora/TinEye"), never from code, arguments or files, and is never logged.
    ///    It also requires --allow-paid-search. Without both, nothing is sent.
    /// </summary>
    internal static class TinEye
    {
        private const string Base = "https://api.tineye.com/rest/";
        // Public sandbox key, printed by TinEye in its API documentation for integration tests. Not a secret.
        private const string SandboxKey = "6mm60lsCNIBqFwOWjJqA80QZHh9BMwc-ber4u=t^";
        private const string MelonCat = "https://api.tineye.com/rest/docs/img/meloncat.jpg";

        public static int Sandbox(string outDir)
        {
            Program.Say("== TinEye API, SANDBOX OFICIAL (teste de contrato; resultados fictícios, sempre o \"melon cat\"; não é busca real)");
            var h = new Dictionary<string, string> { { "X-API-KEY", SandboxKey } };
            bool ok = true;

            // 1) search by URL of the documentation's own sample image (no upload at all)
            var r1 = Http.Get(Base + "search/?image_url=" + Uri.EscapeDataString(MelonCat) + "&limit=5&backlink_limit=3", h);
            File.WriteAllBytes(Path.Combine(outDir, "tineye-sandbox-search-url.json"), r1.Body);
            ok &= Report("GET /search/?image_url=<amostra da documentação>", r1);

            // 2) upload path, with a synthetic picture generated here (never a personal file): the sandbox ignores it
            var synth = SyntheticJpeg(300, 225);
            var r2 = Http.PostFile(Base + "search/?limit=5&backlink_limit=3", h, "image_upload", "sintetica.jpg", synth, "image/jpeg");
            File.WriteAllBytes(Path.Combine(outDir, "tineye-sandbox-search-upload.json"), r2.Body);
            ok &= Report("POST /search/ (image_upload = imagem sintética de " + synth.Length + " bytes)", r2);

            // 3) quota endpoint
            var r3 = Http.Get(Base + "remaining_searches/", h);
            File.WriteAllBytes(Path.Combine(outDir, "tineye-sandbox-remaining.json"), r3.Body);
            Program.Say("GET /remaining_searches/ -> HTTP " + r3.Status + " em " + r3.Ms.ToString("F0") + " ms: " + Trim(Encoding.UTF8.GetString(r3.Body), 300));

            // 4) local check of the pipeline: does the first returned image really match the sample? (engine, offline)
            try
            {
                var json = Program.ParseJson(r1.Body);
                var matches = Program.Path_(json, "results", "matches") as ArrayList;
                string img = matches != null && matches.Count > 0 ? (string)((Dictionary<string, object>)matches[0])["image_url"] : null;
                if (img != null && Http.IsAllowed(img))
                {
                    string a = Path.Combine(outDir, "tineye-meloncat.jpg"), b = Path.Combine(outDir, "tineye-match1" + Path.GetExtension(new Uri(img).AbsolutePath));
                    File.WriteAllBytes(a, Http.Get(MelonCat, null).Body);
                    File.WriteAllBytes(b, Http.Get(img, null).Body);
                    var o = new EngineOptions();
                    var v = VisualEngine.Classify(EngineImage.Load(a, o, false), EngineImage.Load(b, o, true), o);
                    Program.Say("Conferência local (amostra x 1º resultado devolvido): " + v.State + " | " + string.Join(" / ", v.Positive.Concat(v.Negative)));
                }
                else Program.Say("Conferência local não feita: imagem do 1º resultado em host fora da lista permitida (" + (img == null ? "nenhuma" : new Uri(img).Host) + ").");
            }
            catch (Exception ex) { Program.Say("Conferência local falhou: " + ex.GetType().Name + " " + ex.Message); }

            Program.Say(ok ? "RESULTADO: contrato do adaptador confirmado no sandbox oficial (resultados fictícios)." : "RESULTADO: contrato não confirmado.");
            Program.Say("Busca real: exige conta TinEye API com pacote de buscas pago e a credencial \"Privora/TinEye\" no Gerenciador de Credenciais. BLOQUEADO (orçamento R$ 0).");
            return ok ? 0 : 2;
        }

        public static int Production(string image)
        {
            Program.Say("== TinEye API, PRODUÇÃO (busca real, paga)");
            string key = CredentialStore.Read("Privora/TinEye");
            if (key == null)
            {
                Program.Say("BLOQUEADO: credencial \"Privora/TinEye\" não existe no Gerenciador de Credenciais. Conta necessária: TinEye API com pacote de buscas comprado (services.tineye.com/TinEyeAPI). Nada foi enviado.");
                return 4;
            }
            if (Environment.GetCommandLineArgs().All(x => x != "--allow-paid-search"))
            {
                Program.Say("BLOQUEADO: a busca de produção consome buscas pagas. Repita com --allow-paid-search se o proprietário autorizar. Nada foi enviado.");
                return 4;
            }
            if (image == null || !File.Exists(image)) { Program.Say("Informe --image com uma imagem pública não sensível."); return 1; }
            var r = Http.PostFile(Base + "search/?limit=10&backlink_limit=5", new Dictionary<string, string> { { "X-API-KEY", key } }, "image_upload", "consulta.jpg", File.ReadAllBytes(image), "image/jpeg");
            return Report("POST /search/ (produção)", r) ? 0 : 2;
        }

        private static bool Report(string what, Http.Response r)
        {
            Program.Say(what + " -> HTTP " + r.Status + ", " + r.Body.Length + " bytes, " + r.Ms.ToString("F0") + " ms");
            if (r.Status != 200) { Program.Say("  resposta: " + Trim(Encoding.UTF8.GetString(r.Body), 400)); return false; }
            var json = Program.ParseJson(r.Body);
            var matches = Program.Path_(json, "results", "matches") as ArrayList ?? new ArrayList();
            Program.Say("  correspondências: " + matches.Count + "; stats: " + Trim(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(json.ContainsKey("stats") ? json["stats"] : null), 300));
            int k = 0;
            foreach (Dictionary<string, object> m in matches)
            {
                if (++k > 3) break;
                var bl = m.ContainsKey("backlinks") ? m["backlinks"] as ArrayList : null;
                var first = bl != null && bl.Count > 0 ? (Dictionary<string, object>)bl[0] : null;
                Program.Say("  #" + k + " score " + Get(m, "score") + ", domínio " + Get(m, "domain") + ", imagem " + Get(m, "image_url") +
                            (first != null ? ", página " + Get(first, "backlink") + " (mídia " + Get(first, "url") + ", visto em " + Get(first, "crawl_date") + ")" : ""));
            }
            return matches.Count > 0;
        }

        private static string Get(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) : "—"; }
        private static string Trim(string s, int n) { s = s ?? ""; return s.Length <= n ? s : s.Substring(0, n) + "…"; }

        private static byte[] SyntheticJpeg(int w, int h)
        {
            var rnd = new Random(20261212);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(Colors.SteelBlue, Colors.Khaki, 30), null, new System.Windows.Rect(0, 0, w, h));
                for (int i = 0; i < 25; i++)
                    dc.DrawEllipse(new SolidColorBrush(Color.FromRgb((byte)rnd.Next(256), (byte)rnd.Next(256), (byte)rnd.Next(256))), null,
                        new System.Windows.Point(rnd.Next(w), rnd.Next(h)), 6 + rnd.Next(40), 6 + rnd.Next(30));
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new JpegBitmapEncoder { QualityLevel = 90 };
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }
    }

    /// <summary>Reads a generic credential created by the owner (cmdkey /generic:NAME /user:api /pass). Returns null when absent.</summary>
    internal static class CredentialStore
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct CREDENTIAL
        {
            public int Flags; public int Type; public IntPtr TargetName; public IntPtr Comment;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            public int CredentialBlobSize; public IntPtr CredentialBlob; public int Persist; public int AttributeCount;
            public IntPtr Attributes; public IntPtr TargetAlias; public IntPtr UserName;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CredReadW")]
        private static extern bool CredRead(string target, int type, int flags, out IntPtr credential);

        [DllImport("advapi32.dll")]
        private static extern void CredFree(IntPtr cred);

        public static string Read(string target)
        {
            IntPtr p;
            if (!CredRead(target, 1 /* CRED_TYPE_GENERIC */, 0, out p)) return null;
            try
            {
                var c = (CREDENTIAL)Marshal.PtrToStructure(p, typeof(CREDENTIAL));
                if (c.CredentialBlob == IntPtr.Zero || c.CredentialBlobSize == 0) return null;
                return Marshal.PtrToStringUni(c.CredentialBlob, c.CredentialBlobSize / 2);
            }
            finally { CredFree(p); }
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CredWriteW")]
        private static extern bool CredWrite(ref CREDENTIAL credential, int flags);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CredDeleteW")]
        private static extern bool CredDelete(string target, int type, int flags);

        /// <summary>True when the generic credential exists. The secret is not copied out of the native buffer.</summary>
        public static bool Exists(string target)
        {
            IntPtr p;
            if (!CredRead(target, 1, 0, out p)) return false;
            CredFree(p);
            return true;
        }

        /// <summary>
        /// Creates or replaces a GENERIC credential (CredWriteW) with the secret stored as UTF-16, the same layout cmdkey
        /// uses and Read expects. Persisted for this Windows user on this machine. Buffers are zeroed after the call.
        /// </summary>
        public static bool Write(string target, string user, string secret)
        {
            if (string.IsNullOrEmpty(target) || string.IsNullOrEmpty(secret)) return false;
            byte[] blob = Encoding.Unicode.GetBytes(secret);
            if (blob.Length > 2560) { Array.Clear(blob, 0, blob.Length); return false; } // CRED_MAX_CREDENTIAL_BLOB_SIZE
            IntPtr t = Marshal.StringToCoTaskMemUni(target), u = Marshal.StringToCoTaskMemUni(user ?? ""), b = Marshal.AllocCoTaskMem(blob.Length);
            try
            {
                Marshal.Copy(blob, 0, b, blob.Length);
                var c = new CREDENTIAL { Type = 1 /* GENERIC */, TargetName = t, UserName = u, CredentialBlob = b, CredentialBlobSize = blob.Length, Persist = 2 /* LOCAL_MACHINE */ };
                return CredWrite(ref c, 0);
            }
            finally
            {
                Marshal.Copy(new byte[blob.Length], 0, b, blob.Length);
                Array.Clear(blob, 0, blob.Length);
                Marshal.FreeCoTaskMem(b); Marshal.FreeCoTaskMem(t); Marshal.FreeCoTaskMem(u);
            }
        }

        public static bool Delete(string target) { return CredDelete(target, 1, 0); }
    }
}
