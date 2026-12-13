using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Privora.Core;
using Privora.NetProbe;

namespace Privora.VisionHelper
{
    /// <summary>ADR-0014 on the helper side: "Levar ao Privora". Offline; synthetic addresses; temporary data folder.</summary>
    internal static partial class HelperSelfTest
    {
        private static void RunBridge()
        {
            Say("-- Levar ao Privora (ponte local, ADR-0014)");
            T("ponte: itens da foto própria", BridgeItemsFromPhotoKeepKindsTitlesAndSource);
            T("ponte: itens da Multibusca", BridgeItemsFromMultiKeepKindsAndSources);
            T("ponte: sem confirmação nada é gravado", BridgeWritesNothingWithoutConfirmation);
            T("ponte: confirmado grava só endereços", BridgeWritesOnlyAddressesAfterConfirmation);
            T("ponte: sem resultados não pergunta", BridgeWithoutResultsNeverAsks);
            T("ponte: limpeza ao abrir", BridgePurgeOnStartRemovesLeftovers);
            T("ponte: botões na janela", BridgeButtonsFollowResults);
        }

        private static string TempData() { return Path.Combine(Path.GetTempPath(), "privora-ponte-" + Guid.NewGuid().ToString("N")); }

        private static SearchOutcome PhotoOutcome()
        {
            var o = new SearchOutcome { State = SearchState.Found };
            o.Result.Pages.Add(new VisionHit { Url = "https://pages.example.org/p", Title = "Página sintética", FullMatch = true });
            o.Result.Files.Add(new VisionHit { Url = "https://cdn.example.org/f.jpg", FullMatch = false });
            return o;
        }

        private static void BridgeItemsFromPhotoKeepKindsTitlesAndSource()
        {
            var items = HelperCore.BridgeItems(PhotoOutcome());
            Check("dois endereços", items.Count == 2);
            Check("página com título", items[0].Kind == BridgeKind.Page && items[0].Title == "Página sintética");
            Check("arquivo sem título", items[1].Kind == BridgeKind.File && items[1].Title == "");
            Check("fonte Google Cloud Vision", items.All(i => i.Source == "Google Cloud Vision"));
        }

        private static void BridgeItemsFromMultiKeepKindsAndSources()
        {
            var o = new MultiOutcome();
            o.Hits.Add(new MergedHit { Url = "https://commons.example.org/wiki/A", Title = "A", Kinds = "Página", Sources = new List<string> { "Wikimedia Commons" } });
            o.Hits.Add(new MergedHit { Url = "https://upload.example.org/a.jpg", Kinds = "Arquivo", Sources = new List<string> { "Google Cloud Vision", "Wikimedia Commons" } });
            o.Hits.Add(new MergedHit { Url = "https://x.example.org/b", Kinds = "Página e arquivo", Sources = new List<string> { "Wikipédia PT" } });
            var items = HelperCore.BridgeItems(o);
            Check("três endereços", items.Count == 3);
            Check("tipos", items[0].Kind == BridgeKind.Page && items[1].Kind == BridgeKind.File && items[2].Kind == BridgeKind.Page);
            Check("fontes somadas", items[1].Source == "Google Cloud Vision, Wikimedia Commons");
        }

        private static void BridgeWritesNothingWithoutConfirmation()
        {
            string dir = TempData();
            try
            {
                string asked = null;
                var r = HelperCore.SendToApp(dir, HelperCore.BridgeItems(PhotoOutcome()), DateTime.UtcNow, t => { asked = t; return false; });
                Check("perguntou antes", asked != null);
                Check("nada gravado", !ResultBridge.Exists(dir) && !r.Ok);
                Check("mensagem diz que nada foi levado", r.Message.StartsWith("Nada foi levado"));
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

        private static void BridgeWritesOnlyAddressesAfterConfirmation()
        {
            string dir = TempData();
            try
            {
                string asked = null;
                var r = HelperCore.SendToApp(dir, HelperCore.BridgeItems(PhotoOutcome()), DateTime.UtcNow, t => { asked = t; return true; });
                Check("confirmação diz quantos, o que vai e o que não vai", asked.Contains("2 endereço(s)") && asked.Contains("não leva a foto") && asked.Contains("24 horas"));
                Check("confirmação diz onde importar", asked.Contains("Meus casos"));
                Check("gravado", r.Ok && ResultBridge.Exists(dir));
                var back = ResultBridge.Read(dir, DateTime.UtcNow);
                Check("lido de volta no formato do app", back.State == BridgeReadState.Ok && back.Items.Count == 2 && back.Items[0].Url == "https://pages.example.org/p");
                Check("mensagem de sucesso sem endereços", r.Message.Contains("2 endereço(s)") && !r.Message.Contains("example.org"));
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

        private static void BridgeWithoutResultsNeverAsks()
        {
            string dir = TempData();
            bool asked = false;
            var r = HelperCore.SendToApp(dir, new List<BridgeItem>(), DateTime.UtcNow, t => { asked = true; return true; });
            Check("sem pergunta", !asked && !r.Ok);
            Check("nada gravado", !ResultBridge.Exists(dir));
        }

        private static void BridgePurgeOnStartRemovesLeftovers()
        {
            string dir = TempData();
            try
            {
                ResultBridge.Write(dir, HelperCore.BridgeItems(PhotoOutcome()), DateTime.UtcNow);
                File.SetLastWriteTimeUtc(ResultBridge.FilePath(dir), DateTime.UtcNow.AddHours(-30));
                File.WriteAllText(ResultBridge.FilePath(dir) + ".abc.tmp", "sobra");
                ResultBridge.PurgeExpired(dir, DateTime.UtcNow);
                Check("vencido e sobras apagados", !Directory.Exists(ResultBridge.Folder(dir)));
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

        private static void BridgeButtonsFollowResults()
        {
            using (var f = new HelperForm(t => false))
            {
                var all = Flatten(f).ToList();
                Func<string, Control> find = n => all.FirstOrDefault(c => c.Name == n);
                var photo = find("photoToApp"); var multi = find("multiToApp");
                Check("botões existem com nome acessível", photo != null && multi != null && !string.IsNullOrEmpty(photo.AccessibleName) && !string.IsNullOrEmpty(multi.AccessibleName));
                Check("desativados sem resultados", !photo.Enabled && !multi.Enabled);
                f.ShowPhotoResults(PhotoOutcome());
                Check("ativado com resultados da foto", photo.Enabled);
                f.ShowPhotoResults(new SearchOutcome { State = SearchState.NoMatches });
                Check("desativado de novo sem resultados", !photo.Enabled);
            }
        }
    }
}
