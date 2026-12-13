using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Privora.Setup
{
    /// <summary>
    /// Command line:
    ///   (none)                                   interactive install
    ///   /silent [/dir:X] [/noshortcuts] [/noregistry] [/desktop]
    ///   /uninstall [/silent] [/dir:X] [/removedata] [/noshortcuts] [/noregistry]
    /// Exit codes: 0 ok, 1 cancelled, 2 error, 3 app running, 4-6 package/installation problems.
    /// </summary>
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            var opt = new SetupOptions { InstallDir = SetupOptions.DefaultDir };
            bool uninstall = false;
            int fromTemp = 0;
            foreach (var raw in args)
            {
                string a = raw.Trim();
                string low = a.ToLowerInvariant();
                if (low == "/silent") opt.Silent = true;
                else if (low == "/uninstall") uninstall = true;
                else if (low == "/noshortcuts") opt.StartMenuShortcut = false;
                else if (low == "/noregistry") opt.Registry = false;
                else if (low == "/desktop") opt.DesktopShortcut = true;
                else if (low == "/removedata") opt.RemoveData = true;
                else if (low.StartsWith("/dir:")) opt.InstallDir = a.Substring(5).Trim('"');
                else if (low.StartsWith("/fromtemp:")) int.TryParse(a.Substring(10), out fromTemp);
            }

            if (uninstall) return RunUninstall(opt, args, fromTemp);
            if (opt.Silent) return RunSilent(() => Installer.Install(opt, s => { }));
            var app = new Application();
            var w = new InstallWindow(opt);
            app.Run(w);
            return w.ExitCode;
        }

        private static int RunSilent(Action a)
        {
            try { a(); return 0; }
            catch (SetupException ex) { Console.Error.WriteLine(ex.Message); return ex.ExitCode; }
            catch (Exception ex) { Console.Error.WriteLine(ex.GetType().Name); return 2; }
        }

        private static int RunUninstall(SetupOptions opt, string[] args, int fromTemp)
        {
            string self = System.Reflection.Assembly.GetExecutingAssembly().Location;
            bool runningFromInstallDir = string.Equals(Path.GetFileName(self), Installer.UninstallExe, StringComparison.OrdinalIgnoreCase)
                                         && fromTemp == 0 && File.Exists(Path.Combine(Path.GetDirectoryName(self), Installer.ManifestFile));
            if (runningFromInstallDir)
            {
                // Check what we can synchronously so callers (Settings, scripts) get a real exit code.
                try { Installer.EnsureNotRunning(Path.GetDirectoryName(self)); }
                catch (SetupException ex)
                {
                    if (!opt.Silent) MessageBox.Show(ex.Message, "Desinstalar Privora", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return ex.ExitCode;
                }
                if (!opt.Silent)
                {
                    var r = MessageBox.Show("Desinstalar o Privora deste computador?", "Desinstalar Privora", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                    if (r != MessageBoxResult.Yes) return 1;
                    var d = MessageBox.Show("Também deseja APAGAR seus dados do Privora (incidentes, prazos, configurações)?\n\nEscolha \"Não\" para mantê-los e usá-los numa futura reinstalação.",
                        "Seus dados", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                    var extra = args.ToList();
                    if (d == MessageBoxResult.Yes) extra.Add("/removedata");
                    Installer.RelaunchFromTemp(extra.ToArray());
                    return 0;
                }
                Installer.RelaunchFromTemp(args);
                return 0;
            }

            if (fromTemp > 0) Installer.WaitForParent(fromTemp);
            int code = RunSilent(() => Installer.Uninstall(opt, s => { }));
            bool interactive = !opt.Silent;
            if (interactive)
            {
                if (code == 0) MessageBox.Show("O Privora foi removido." + (opt.RemoveData ? " Seus dados também foram apagados." : " Seus dados foram mantidos."), "Desinstalar Privora", MessageBoxButton.OK, MessageBoxImage.Information);
                else if (code == 3) MessageBox.Show("Feche o Privora e tente desinstalar novamente.", "Desinstalar Privora", MessageBoxButton.OK, MessageBoxImage.Warning);
                else if (code == 7) MessageBox.Show("O programa foi removido, mas alguns arquivos de dados não puderam ser apagados em:\n" + Installer.DataDir + "\n\nFeche programas que possam estar usando essa pasta e apague-a manualmente.", "Desinstalar Privora", MessageBoxButton.OK, MessageBoxImage.Warning);
                else MessageBox.Show("Não foi possível concluir a desinstalação (código " + code + ").", "Desinstalar Privora", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            if (fromTemp > 0) Installer.ScheduleSelfDelete();
            return code;
        }
    }

    public sealed class InstallWindow : Window
    {
        private readonly SetupOptions _opt;
        private readonly TextBox _dir = new TextBox { IsReadOnly = true, Padding = new Thickness(6, 5, 6, 5) };
        private readonly CheckBox _desktop = new CheckBox { Content = "Criar atalho na área de trabalho", Margin = new Thickness(0, 6, 0, 0) };
        private readonly CheckBox _launch = new CheckBox { Content = "Abrir o Privora ao concluir", IsChecked = true, Margin = new Thickness(0, 6, 0, 0) };
        private readonly TextBlock _status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0), Foreground = new SolidColorBrush(Color.FromRgb(0x55, 0x60, 0x6B)) };
        private readonly Button _install = new Button { Content = "Instalar", Padding = new Thickness(18, 7, 18, 7), IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
        private readonly Button _cancel = new Button { Content = "Cancelar", Padding = new Thickness(18, 7, 18, 7), IsCancel = true };
        private bool _done;
        public int ExitCode = 1;

        public InstallWindow(SetupOptions opt)
        {
            _opt = opt;
            Title = "Instalar Privora " + Installer.Version;
            Width = 560;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 14;
            AutomationProperties.SetAutomationId(this, "privora-setup");

            var sp = new StackPanel { Margin = new Thickness(28, 24, 28, 22) };
            sp.Children.Add(new TextBlock { Text = "Privora " + Installer.Version, FontSize = 24, FontWeight = FontWeights.SemiBold });
            sp.Children.Add(new TextBlock { Text = "Central local de proteção e resposta a incidentes. Instala somente para o seu usuário, sem precisar de administrador e sem acessar a internet.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 14) });
            var lbl = new Label { Content = "_Pasta de instalação", Target = _dir, Padding = new Thickness(0, 0, 0, 4), FontWeight = FontWeights.SemiBold };
            sp.Children.Add(lbl);
            _dir.Text = opt.InstallDir;
            AutomationProperties.SetName(_dir, "Pasta de instalação");
            var change = new Button { Content = "Alterar…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(8, 0, 0, 0) };
            change.Click += delegate
            {
                using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Escolha a pasta (será criada uma subpasta Privora)" })
                    if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) _dir.Text = Path.Combine(d.SelectedPath, "Privora");
            };
            var row = new DockPanel();
            DockPanel.SetDock(change, Dock.Right);
            row.Children.Add(change);
            row.Children.Add(_dir);
            sp.Children.Add(row);
            sp.Children.Add(new TextBlock { Text = "Será criado um atalho no Menu Iniciar. Para remover depois, use Configurações › Aplicativos › Privora.", TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Margin = new Thickness(0, 6, 0, 4), Foreground = _status.Foreground });
            sp.Children.Add(_desktop);
            sp.Children.Add(_launch);
            var notice = new Expander { Header = "Licença (GPL-3.0) e avisos de terceiros", Margin = new Thickness(0, 12, 0, 0) };
            notice.Expanded += delegate
            {
                if (notice.Content == null)
                    notice.Content = new TextBox { Text = "O Privora é software livre, distribuído nos termos da Licença Pública Geral GNU, versão 3 (texto abaixo), SEM NENHUMA GARANTIA.\n\n" + Installer.ReadPayloadText("LICENSE.txt") + "\n\n" + Installer.ReadPayloadText("THIRD_PARTY_NOTICES.txt"), IsReadOnly = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 200, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new FontFamily("Consolas"), FontSize = 12 };
            };
            sp.Children.Add(notice);
            AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
            sp.Children.Add(_status);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            buttons.Children.Add(_install);
            buttons.Children.Add(_cancel);
            sp.Children.Add(buttons);
            Content = sp;
            AutomationProperties.SetAutomationId(_install, "setup-install");
            _install.Click += async delegate
            {
                if (_done) { Finish(); return; }
                _install.IsEnabled = false; _cancel.IsEnabled = false;
                _opt.InstallDir = _dir.Text;
                _opt.DesktopShortcut = _desktop.IsChecked == true;
                try
                {
                    await Task.Run(() => Installer.Install(_opt, s => Dispatcher.Invoke(new Action(() => _status.Text = s))));
                    _done = true;
                    ExitCode = 0;
                    _status.Text = "Privora instalado em " + _opt.InstallDir + ".";
                    _install.Content = "Concluir";
                    _install.IsEnabled = true;
                    _install.Focus();
                }
                catch (SetupException ex) { _status.Text = ex.Message; ExitCode = ex.ExitCode; _install.IsEnabled = true; _cancel.IsEnabled = true; }
                catch (Exception ex) { _status.Text = "Não foi possível instalar (" + ex.GetType().Name + "). Verifique se a pasta é gravável."; ExitCode = 2; _install.IsEnabled = true; _cancel.IsEnabled = true; }
            };
            _cancel.Click += delegate { Close(); };
        }

        private void Finish()
        {
            if (_launch.IsChecked == true)
            {
                try { Process.Start(new ProcessStartInfo(Path.Combine(_opt.InstallDir, Installer.AppExe)) { UseShellExecute = true, WorkingDirectory = _opt.InstallDir }); }
                catch (Exception) { }
            }
            Close();
        }
    }
}
