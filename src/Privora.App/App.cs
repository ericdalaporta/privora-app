using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Privora.Core;

[assembly: AssemblyTitle("Privora")]
[assembly: AssemblyProduct("Privora")]
[assembly: AssemblyDescription("Central local de proteção e resposta a incidentes")]
[assembly: AssemblyCopyright("Privora contributors")]
[assembly: AssemblyVersion("0.3.0.0")]
[assembly: AssemblyFileVersion("0.3.0.0")]
[assembly: AssemblyInformationalVersion("0.3.0")]

namespace Privora.App
{
    /// <summary>Single owner of the in-memory data and its persistence.</summary>
    public sealed class AppState
    {
        public SecureStore Store { get; private set; }
        public AppData Data { get; private set; }
        public event EventHandler Changed;

        public AppState(SecureStore store, AppData data) { Store = store; Data = data; }

        /// <summary>Persists and notifies. Shows a friendly message on failure; never loses the in-memory copy.</summary>
        public bool Save()
        {
            try
            {
                Store.Save(Data);
                var h = Changed;
                if (h != null) h(this, EventArgs.Empty);
                return true;
            }
            catch (StoreException ex)
            {
                SafeLog.Error("store.save", ex);
                MessageBox.Show(ex.Message + "\n\nSuas alterações continuam abertas no Privora. Verifique o espaço em disco e tente novamente.",
                    "Não foi possível salvar", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            catch (Exception ex)
            {
                SafeLog.Error("store.save.unexpected", ex);
                MessageBox.Show("Não foi possível salvar por um erro inesperado. Suas alterações continuam abertas no Privora.",
                    "Não foi possível salvar", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        public void ReplaceData(AppData d) { Data = d; var h = Changed; if (h != null) h(this, EventArgs.Empty); }
    }

    public static class Program
    {
        private static Mutex _single;

        [STAThread]
        public static int Main(string[] args)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.Resources.MergedDictionaries.Add(Theme.Styles());
            app.DispatcherUnhandledException += OnUnhandled;
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { SafeLog.Error("domain", e.ExceptionObject as Exception); };

            string dataDir = AppPaths.DataDir;
            bool created;
            string norm = Path.GetFullPath(dataDir).TrimEnd('\\').ToLowerInvariant();
            try { _single = new Mutex(true, "Global\\Privora-" + ShortHash(norm), out created); }
            catch (UnauthorizedAccessException) { _single = new Mutex(true, "Local\\Privora-" + ShortHash(norm), out created); }
            if (!created)
            {
                MessageBox.Show("O Privora já está aberto. Use a janela existente.", "Privora", MessageBoxButton.OK, MessageBoxImage.Information);
                return 0;
            }

            Privora.Core.Imaging.PhotoPrep.CleanupWorkDir(); // leftovers from a previous run that did not close normally
            var store = new SecureStore(dataDir);
            AppData data;
            if (store.IsPasswordProtected)
            {
                // the dialog must not become the main window: closing it would end the application
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var unlock = new UnlockDialog(store);
                data = unlock.ShowDialog() == true ? unlock.Data : null;
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                if (data == null) return 0; // cancelled: nothing changed
            }
            else
            {
                data = LoadWithRecovery(store);
                if (data == null) return 2;
            }
            var state = new AppState(store, data);
            ResultBridge.PurgeExpired(store.DataDir, DateTime.UtcNow); // ADR-0014: hand-offs never outlive 24 hours

            var main = new MainWindow(state);
            app.MainWindow = main;
            main.Show();
            if (!state.Data.Settings.OnboardingCompleted && state.Store.ParkedFiles().Count == 0) main.ShowOnboarding();
            else main.Dispatcher.BeginInvoke(new Action(() => RemindDeadlines(main, state)), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            int code = app.Run();
            GC.KeepAlive(_single);
            return code;
        }

        /// <summary>Etapa 6: once a day, counts only (no case titles), with a way to open Prazos.</summary>
        private static void RemindDeadlines(MainWindow main, AppState state)
        {
            try
            {
                // Etapa 6: a protected file was set aside with "Esqueci a senha". Say so at every opening until it is
                // recovered or deleted: someone else using this Windows account could have done it.
                int parked = state.Store.ParkedFiles().Count;
                if (parked > 0)
                {
                    var p = MessageBox.Show(main, "Há " + (parked == 1 ? "um arquivo de dados protegido por senha guardado" : parked + " arquivos de dados protegidos por senha guardados") +
                        " à parte (opção \"Esqueci a senha\"). Se não foi você, alguém com acesso à sua conta do Windows pode ter feito isso.\n\nCom a senha, você recupera os casos em Privacidade e dados. Abrir agora?",
                        "Dados guardados à parte", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.Yes);
                    if (p == MessageBoxResult.Yes) { main.Navigate("privacy"); return; }
                }
                var today = DateTime.Today;
                if (!Reminders.ShouldRemind(state.Data, today)) return;
                var s = Reminders.Summary(state.Data, today);
                Reminders.MarkShown(state.Data, today);
                state.Save();
                var r = MessageBox.Show(main, Reminders.Text(s) + "\n\nAbrir Prazos agora?\n\nVocê pode desligar este lembrete em Prazos.", "Lembrete de prazos",
                    MessageBoxButton.YesNo, MessageBoxImage.Information, MessageBoxResult.No);
                if (r == MessageBoxResult.Yes) main.Navigate("deadlines");
            }
            catch (Exception ex) { SafeLog.Error("reminder", ex); }
        }

        private static AppData LoadWithRecovery(SecureStore store)
        {
            try { return store.Load(); }
            catch (StoreException ex)
            {
                SafeLog.Error("store.load", ex);
                if (ex.Code == StoreErrorCode.UnsupportedVersion)
                {
                    MessageBox.Show(ex.Message + "\n\nAtualize o Privora para abrir seus dados. Nada foi alterado.", "Versão mais nova detectada", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return null;
                }
                if (ex.Code == StoreErrorCode.Corrupted)
                {
                    var r = MessageBox.Show(ex.Message + "\n\nDeseja guardar o arquivo ilegível à parte (ele não será apagado) e começar com dados vazios?\n\nEscolha \"Não\" para fechar sem alterar nada.",
                        "Não foi possível abrir seus dados", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                    if (r != MessageBoxResult.Yes) return null;
                    try
                    {
                        string moved = store.QuarantineCorruptFile();
                        MessageBox.Show("O arquivo foi guardado como:\n" + moved, "Privora", MessageBoxButton.OK, MessageBoxImage.Information);
                        return new AppData();
                    }
                    catch (IOException ioEx) { SafeLog.Error("store.quarantine", ioEx); }
                }
                MessageBox.Show(ex.Message + "\n\nFeche outros programas que possam estar usando a pasta de dados e tente novamente.", "Privora", MessageBoxButton.OK, MessageBoxImage.Error);
                return null;
            }
        }

        private static void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            SafeLog.Error("ui", e.Exception);
            MessageBox.Show("Ocorreu um erro inesperado nesta ação. Seus dados salvos não foram afetados.\n\nSe o problema continuar, reinicie o Privora.",
                "Privora", MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
        }

        private static string ShortHash(string s)
        {
            using (var sha = SHA256.Create())
            {
                var b = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
                return BitConverter.ToString(b, 0, 8).Replace("-", "");
            }
        }

        /// <summary>Opens a curated https URL in the default browser after explicit confirmation (ADR-0004).</summary>
        public static void OpenOfficialSite(Window owner, string url, string serviceName)
        {
            if (!ResourceCatalog.IsAllowedUrl(url))
            {
                MessageBox.Show(owner, "Este endereço não está no catálogo verificado do Privora e não será aberto.", "Privora", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var r = MessageBox.Show(owner,
                "Abrir o site oficial de " + serviceName + " no navegador?\n\n" + url +
                "\n\nO Privora não envia nenhuma informação. O que você digitar no site será recebido diretamente por " + ResourceCatalog.Host(url) + ".",
                "Abrir site externo", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (r != MessageBoxResult.Yes) return;
            OpenAllowedUrl(owner, url);
        }

        /// <summary>UI tests only: no browser, no Explorer window, no change to the real clipboard.</summary>
        public static bool NoBrowserTestMode { get { return Environment.GetEnvironmentVariable(AppPaths.TestModeEnv) == "1" && Environment.GetEnvironmentVariable("PRIVORA_TEST_NO_BROWSER") == "1"; } }

        /// <summary>UI tests only: exports go to this folder without the Windows save dialog.</summary>
        public static string TestExportDir
        {
            get { string d = Environment.GetEnvironmentVariable("PRIVORA_TEST_EXPORT_DIR"); return NoBrowserTestMode && !string.IsNullOrEmpty(d) ? d : null; }
        }

        /// <summary>Opens a catalog URL after the caller has already obtained explicit confirmation.</summary>
        public static bool OpenAllowedUrl(Window owner, string url)
        {
            if (!ResourceCatalog.IsAllowedUrl(url))
            {
                MessageBox.Show(owner, "Este endereço não está no catálogo verificado do Privora e não será aberto.", "Privora", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            if (NoBrowserTestMode) return true; // automated UI tests: never open a real browser
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); return true; }
            catch (Exception ex)
            {
                SafeLog.Error("open.url", ex);
                MessageBox.Show(owner, "Não foi possível abrir o navegador. Copie o endereço:\n" + url, "Privora", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        public static void ShowInFolder(string path)
        {
            try
            {
                if (File.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else if (Directory.Exists(path)) Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch (Exception ex) { SafeLog.Error("explorer", ex); }
        }
    }
}
