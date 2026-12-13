using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Privora.Core;
using Privora.Core.Imaging;

namespace Privora.App
{
    /// <summary>
    /// "Buscar por imagem": web search (assisted, manual upload on the official site) kept clearly apart from the
    /// local folder comparison. Privora itself never sends the picture anywhere (ADR-0007).
    /// </summary>
    public sealed class SearchPage : IPage
    {
        private readonly MainWindow _main;
        private readonly Grid _view = new Grid();
        private readonly TabControl _tabs = new TabControl();
        private readonly WebSearchPanel _web;
        private readonly FolderSearchPanel _folder;
        private readonly IntimatePanel _intimate;

        public SearchPage(MainWindow main)
        {
            _main = main;
            _web = new WebSearchPanel(main);
            _folder = new FolderSearchPanel(main);
            _intimate = new IntimatePanel(main);
            var root = new DockPanel { Margin = new Thickness(40, 28, 40, 0), MaxWidth = 1040, HorizontalAlignment = HorizontalAlignment.Left };
            var head = new StackPanel();
            head.Children.Add(Ui.H1("Buscar por imagem"));
            head.Children.Add(Ui.Muted("Escolha onde procurar. As buscas são separadas: uma usa sites de busca na internet; as outras só olham pastas deste computador. Para foto íntima, use a aba Foto íntima."));
            DockPanel.SetDock(head, Dock.Top);
            root.Children.Add(head);

            _tabs.Margin = new Thickness(0, 12, 0, 0);
            _tabs.Background = Brushes.Transparent;
            _tabs.BorderThickness = new Thickness(0, 1, 0, 0);
            AutomationProperties.SetAutomationId(_tabs, "search-tabs");
            var t1 = new TabItem { Header = "Na internet", Content = Ui.Scroll(_web.View) };
            AutomationProperties.SetAutomationId(t1, "search-tab-web");
            var t2 = new TabItem { Header = "Nas minhas pastas", Content = Ui.Scroll(_folder.View) };
            AutomationProperties.SetAutomationId(t2, "search-tab-folder");
            var t3 = new TabItem { Header = "Foto íntima", Content = Ui.Scroll(_intimate.View) };
            AutomationProperties.SetAutomationId(t3, "search-tab-intimate");
            _tabs.Items.Add(t1);
            _tabs.Items.Add(t2);
            _tabs.Items.Add(t3);
            // previews are blurred again whenever the person leaves the tab or the window
            _tabs.SelectionChanged += delegate(object s, SelectionChangedEventArgs e) { if (e.Source == _tabs) _intimate.BlurAll(); };
            main.Deactivated += delegate { _intimate.BlurAll(); };
            root.Children.Add(_tabs);
            _view.Children.Add(root);
        }

        public FrameworkElement View { get { return _view; } }
        public void Refresh() { }
        public bool CanLeave() { return _folder.CanLeave() && _intimate.CanLeave(); }
    }

    /// <summary>Shared helpers for both search panels.</summary>
    internal static class SearchUi
    {
        /// <summary>A dashed drop area. Keyboard users get the button inside it; drag and drop is a shortcut, never the only way.</summary>
        public static Grid DropZone(UIElement content, Func<string[], bool> accepts, Action<string[]> onDrop, string name)
        {
            var g = new Grid { AllowDrop = true, MinHeight = 150, Background = Theme.Surface };
            var rect = new System.Windows.Shapes.Rectangle { StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 5, 4 }, RadiusX = 14, RadiusY = 14, Stroke = Theme.Border, SnapsToDevicePixels = true };
            g.Children.Add(rect);
            var holder = new Border { Padding = new Thickness(24, 20, 24, 20), Child = content };
            g.Children.Add(holder);
            AutomationProperties.SetName(g, name);
            DragEventHandler over = delegate(object s, DragEventArgs e)
            {
                string[] files = e.Data.GetDataPresent(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
                bool ok = files != null && files.Length > 0 && accepts(files);
                e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None;
                rect.Stroke = ok ? Theme.Accent : Theme.Border;
                g.Background = ok ? Theme.AccentSoft : Theme.Surface;
                e.Handled = true;
            };
            g.DragEnter += over;
            g.DragOver += over;
            g.DragLeave += delegate { rect.Stroke = Theme.Border; g.Background = Theme.Surface; };
            g.Drop += delegate(object s, DragEventArgs e)
            {
                rect.Stroke = Theme.Border; g.Background = Theme.Surface;
                string[] files = e.Data.GetDataPresent(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
                if (files != null && files.Length > 0 && accepts(files)) onDrop(files);
                e.Handled = true;
            };
            return g;
        }

        public static ImageSource LoadThumb(string path, int height)
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bi.DecodePixelHeight = height;
                bi.StreamSource = new MemoryStream(File.ReadAllBytes(path), false);
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch (Exception) { return null; }
        }

        /// <summary>Loads a thumbnail off the UI thread (frozen bitmap), then shows it.</summary>
        public static void LoadThumbAsync(Image img, string path, int height)
        {
            var ui = TaskScheduler.FromCurrentSynchronizationContext();
            Task.Factory.StartNew(() => LoadThumb(path, height)).ContinueWith(t => { if (t.Result != null) img.Source = t.Result; }, ui);
        }

        public static void Announce(TextBlock t, string s)
        {
            t.Text = s;
            var peer = UIElementAutomationPeer.FromElement(t) ?? UIElementAutomationPeer.CreatePeerForElement(t);
            if (peer != null) peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        public static bool IsImage(string p) { return File.Exists(p) && ImageLoader.IsSupported(p); }
    }

    // ------------------------------------------------------------------ web

    internal sealed class WebSearchPanel
    {
        private readonly MainWindow _main;
        private readonly StackPanel _root = new StackPanel { Margin = new Thickness(0, 20, 12, 32) };
        private readonly ContentControl _zoneContent = new ContentControl { Focusable = false };
        private readonly TextBox _path = Ui.Input("web-path", "");
        private readonly CheckBox _confirm = new CheckBox { Content = "É uma foto comum, minha ou que tenho autorização para pesquisar. Não vou usá-la para descobrir quem é uma pessoa. (Foto íntima: use a aba Foto íntima, que não envia nada.)" };
        private readonly CheckBox _clean = new CheckBox { Content = "Enviar uma cópia sem localização, câmera e data (recomendado)", IsChecked = true };
        private readonly StackPanel _engines = new StackPanel();
        private readonly TextBlock _status = new TextBlock { FontSize = 13.5, TextWrapping = TextWrapping.Wrap, Foreground = Theme.Text, Margin = new Thickness(0, 6, 0, 0) };
        private readonly TextBox _found = Ui.MultiInput("web-found-links", "", 3);
        private readonly HashSet<string> _opened = new HashSet<string>();
        private readonly List<Button> _engineButtons = new List<Button>();
        private string _photo;       // the person's original file (never modified)
        private PhotoInfo _info;
        private string _prepared;    // clean copy in Privora's temporary folder, or null

        public WebSearchPanel(MainWindow main)
        {
            _main = main;
            AutomationProperties.SetAutomationId(_confirm, "web-confirm");
            AutomationProperties.SetAutomationId(_clean, "web-clean");
            AutomationProperties.SetAutomationId(_status, "web-status");
            AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
            _confirm.Checked += delegate { UpdateEnabled(); };
            _confirm.Unchecked += delegate { UpdateEnabled(); };
            _clean.Checked += delegate { DiscardPrepared(); };
            _clean.Unchecked += delegate { DiscardPrepared(); };

            // step 1
            var zone = SearchUi.DropZone(_zoneContent, f => f.Length == 1 && SearchUi.IsImage(f[0]), f => SetPhoto(f[0]), "Área para soltar a foto");
            var pathRow = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            var use = Ui.Secondary("Usar este arquivo", "web-path-use", delegate { SetPhoto(_path.Text.Trim().Trim('"')); });
            use.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(use, Dock.Right);
            pathRow.Children.Add(use);
            pathRow.Children.Add(_path);
            AutomationProperties.SetName(_path, "Ou cole o caminho do arquivo da foto");
            var step1 = Ui.Stack(zone, Ui.Muted("Também dá para colar o caminho do arquivo:"), pathRow);
            ((TextBlock)step1.Children[1]).Margin = new Thickness(0, 10, 0, 0);
            _root.Children.Add(Ui.Step(1, "Escolha a foto", step1));

            // step 2
            _root.Children.Add(Ui.Step(2, "Confira antes de enviar", Ui.Stack(_confirm, _clean,
                Ui.Muted("A cópia limpa tem a mesma imagem, sem os dados escondidos no arquivo. O arquivo original não é alterado."))));

            // step 3
            _root.Children.Add(Ui.Step(3, "Abra um buscador e envie a foto por lá", Ui.Stack(
                Ui.Muted("O Privora abre o site oficial e mostra o arquivo na pasta. Quem envia a foto é você, no site. Para cobrir mais lugares, repita em mais de um buscador."),
                _engines, _status)));
            foreach (var e in ReverseSearchCatalog.Engines) _engines.Children.Add(EngineRow(e));

            // step 4
            var create = Ui.Primary("Criar caso com esses links", "web-create-case", delegate { CreateCase(); });
            var tpl = Ui.Secondary("Ver modelos para pedir remoção", null, delegate { _main.Navigate("templates"); });
            _root.Children.Add(Ui.Step(4, "Encontrou a foto em algum site?", Ui.Stack(
                Ui.Field("Cole os endereços das páginas, um por linha", _found, "Eles vão para um caso novo em Meus casos, onde você acompanha os pedidos de remoção."),
                Ui.Row(create, tpl))));

            _root.Children.Add(Ui.Callout(Ui.Tone.Info, "O que esperar", ReverseSearchCatalog.Limits));
            ShowEmptyZone();
            UpdateEnabled();
        }

        public FrameworkElement View { get { return _root; } }

        private FrameworkElement EngineRow(SearchEngine e)
        {
            bool primary = e.Id == "google";
            var b = primary ? Ui.Primary("Abrir " + e.Name, "web-engine-" + e.Id, null) : Ui.Secondary("Abrir " + e.Name, "web-engine-" + e.Id, null);
            b.MinWidth = 210;
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            string id = e.Id;
            b.Click += delegate { Open(ReverseSearchCatalog.Find(id)); };
            _engineButtons.Add(b);
            var dp = new DockPanel { Margin = new Thickness(0, 6, 0, 6) };
            DockPanel.SetDock(b, Dock.Left);
            b.VerticalAlignment = VerticalAlignment.Top;
            dp.Children.Add(b);
            var txt = Ui.Muted(e.Strength + " " + e.Company + ".");
            txt.VerticalAlignment = VerticalAlignment.Center;
            txt.Margin = new Thickness(12, 0, 0, 0);
            dp.Children.Add(txt);
            return dp;
        }

        private void ShowEmptyZone()
        {
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = "Arraste a foto para cá", FontFamily = Theme.Display, FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = "JPG, PNG, BMP, GIF, TIFF ou WebP", FontSize = 13, Foreground = Theme.Muted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 12) });
            var pick = Ui.Secondary("Escolher foto…", "web-pick", delegate { Pick(); });
            pick.HorizontalAlignment = HorizontalAlignment.Center;
            pick.Margin = new Thickness(0);
            sp.Children.Add(pick);
            _zoneContent.Content = sp;
        }

        private void Pick()
        {
            var ofd = new OpenFileDialog { Title = "Escolha a foto", Filter = "Imagens|" + string.Join(";", ImageLoader.Extensions.Select(x => "*" + x)), CheckFileExists = true };
            if (ofd.ShowDialog(_main) == true) SetPhoto(ofd.FileName);
        }

        private void SetPhoto(string path)
        {
            if (!SearchUi.IsImage(path))
            {
                MessageBox.Show(_main, "Escolha um arquivo de imagem que exista neste computador (JPG, PNG, BMP, GIF, TIFF ou WebP).", "Buscar por imagem", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            PhotoInfo info;
            try { info = PhotoPrep.Inspect(path); }
            catch (Exception ex)
            {
                SafeLog.Error("web.inspect", ex);
                MessageBox.Show(_main, "Não foi possível abrir essa imagem. Ela pode estar corrompida ou em um formato que este Windows não lê.", "Buscar por imagem", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            DiscardPrepared();
            SecureClipboard.ClearIfOwned(); // the previous photo must not stay on the clipboard
            _photo = path; _info = info;
            _path.Text = path;
            _opened.Clear();
            _confirm.IsChecked = false; // consent is per photo

            var dp = new DockPanel();
            var img = new Image { Height = 140, MaxWidth = 220, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 20, 0) };
            AutomationProperties.SetName(img, "Prévia da foto escolhida");
            SearchUi.LoadThumbAsync(img, path, 280);
            DockPanel.SetDock(img, Dock.Left);
            dp.Children.Add(img);
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var name = Ui.Strong(Path.GetFileName(path));
            AutomationProperties.SetAutomationId(name, "web-photo-name");
            sp.Children.Add(name);
            sp.Children.Add(Ui.Muted(info.Width + " × " + info.Height + " pixels, " + Labels.Size(info.SizeBytes)));
            var hidden = new List<string>();
            if (info.HasLocation) hidden.Add("localização (GPS)");
            if (info.HasCamera) hidden.Add("modelo da câmera");
            if (info.HasDateTaken) hidden.Add("data em que foi tirada");
            if (info.HasOtherMetadata) hidden.Add("outros dados (XMP, IPTC ou texto), que podem incluir local, autor ou data");
            var hiddenText = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13.5, Margin = new Thickness(0, 6, 0, 8),
                Text = hidden.Count == 0 ? "Não achamos localização, câmera nem data no arquivo. Mesmo assim, a cópia limpa leva só a imagem." : "O arquivo guarda: " + string.Join(", ", hidden) + ". A cópia limpa remove tudo isso.",
                Foreground = hidden.Count == 0 ? Theme.Success : Theme.Warn };
            AutomationProperties.SetAutomationId(hiddenText, "web-hidden-data");
            sp.Children.Add(hiddenText);
            var change = Ui.Quiet("Trocar foto", "web-change", delegate { Pick(); });
            change.HorizontalAlignment = HorizontalAlignment.Left;
            sp.Children.Add(change);
            dp.Children.Add(sp);
            _zoneContent.Content = dp;
            SearchUi.Announce(_status, "Foto escolhida: " + Path.GetFileName(path) + ". Confira o passo 2 para continuar.");
            UpdateEnabled();
        }

        private void UpdateEnabled()
        {
            bool ready = _photo != null && _confirm.IsChecked == true;
            foreach (var b in _engineButtons) b.IsEnabled = ready;
        }

        private void DiscardPrepared()
        {
            if (_prepared == null) return;
            PhotoPrep.DeleteSession(Path.GetDirectoryName(_prepared)); // refuses paths outside Privora's folder; leftovers go at exit/start
            _prepared = null;
        }

        private async void Open(SearchEngine e)
        {
            if (_photo == null || _confirm.IsChecked != true) return;
            bool clean = _clean.IsChecked == true;
            string file = _photo;
            if (clean && (_prepared == null || !File.Exists(_prepared)))
            {
                // the clean copy can take a few seconds on large photos: prepare it off the interface thread
                foreach (var b in _engineButtons) b.IsEnabled = false;
                SearchUi.Announce(_status, "Preparando a cópia limpa…");
                string source = _photo;
                try { _prepared = await Task.Run(() => PhotoPrep.CreateCleanCopy(source, PhotoPrep.NewSessionDir())); }
                catch (Exception ex)
                {
                    SafeLog.Error("web.prepare", ex);
                    SearchUi.Announce(_status, "");
                    MessageBox.Show(_main, "Não foi possível preparar a cópia limpa. Escolha outra foto ou desmarque a opção para usar o arquivo original.", "Buscar por imagem", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                finally { UpdateEnabled(); }
                if (_photo != source || _clean.IsChecked != true || _confirm.IsChecked != true) { DiscardPrepared(); return; } // changed meanwhile
            }
            if (clean) file = _prepared;

            string what = clean
                ? "vamos mostrar a cópia limpa \"" + Path.GetFileName(file) + "\" na pasta (você pode arrastá-la para o navegador) e copiar a imagem" +
                  (e.AcceptsPaste ? " para colar com Ctrl+V." : "; se o site aceitar, cole com Ctrl+V.")
                : "vamos mostrar o arquivo original na pasta para você arrastar para o navegador.\n\nAtenção: sem a cópia limpa, o site recebe o arquivo como está, com o nome \"" +
                  Path.GetFileName(file) + "\"" + (_info.HasHiddenData ? " e os dados escondidos (localização, câmera, data ou outros) que ele guarda." : ".");
            string msg = "Vamos abrir " + e.Name + " (" + ResourceCatalog.Host(e.Url) + ") no seu navegador.\n\n" +
                "O Privora não envia a foto. No site: " + e.HowTo + "\n\n" +
                "Para facilitar, " + what + "\n\n" +
                "Se você enviar, a foto passa a ser tratada pela " + e.Company + ". " + e.Privacy + "\n\nAbrir agora?";
            var r = MessageBox.Show(_main, msg, "Abrir " + e.Name, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (r != MessageBoxResult.Yes) { SearchUi.Announce(_status, "Nada foi aberto."); return; }
            if (clean && !Program.NoBrowserTestMode)
            {
                // only the clean copy goes to the clipboard: it is already upright and has no hidden data
                try
                {
                    var bmp = SearchUi.LoadThumb(file, 0) as BitmapSource;
                    if (bmp != null) SecureClipboard.SetImage(bmp, TimeSpan.FromSeconds(120));
                }
                catch (Exception ex) { SafeLog.Error("web.clipboard", ex); }
            }
            if (!Program.NoBrowserTestMode) Program.ShowInFolder(file);
            if (!Program.OpenAllowedUrl(_main, e.Url)) return;
            _opened.Add(e.Id);
            int total = ReverseSearchCatalog.Engines.Count;
            SearchUi.Announce(_status, e.Name + " aberto no navegador. Você já abriu " + _opened.Count + " de " + total + " buscadores." +
                (_opened.Count < total ? " Para cobrir mais lugares, tente outro." : " Se encontrou a foto, cole os endereços no passo 4."));
        }

        private void CreateCase()
        {
            var links = _found.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).Where(l => l.Length > 0).Distinct().ToList();
            if (links.Count == 0)
            {
                MessageBox.Show(_main, "Cole pelo menos um endereço de página onde a foto apareceu.", "Criar caso", MessageBoxButton.OK, MessageBoxImage.Information);
                _found.Focus();
                return;
            }
            string title = "Foto encontrada na internet" + (_photo != null ? ": " + Path.GetFileName(_photo) : "");
            if (title.Length > Limits.TitleMax) title = title.Substring(0, Limits.TitleMax);
            _found.Text = "";
            _main.StartCaseFromSearch(title, links);
        }
    }

    // ------------------------------------------------------------------ folders

    internal sealed class FolderSearchPanel
    {
        private readonly MainWindow _main;
        private readonly StackPanel _root = new StackPanel { Margin = new Thickness(0, 20, 12, 32) };
        private readonly TextBox _folder = Ui.Input("compare-folder", "");
        private readonly TextBox _reference = Ui.Input("compare-reference", "");
        private readonly CheckBox _recursive = new CheckBox { Content = "Incluir subpastas", IsChecked = true };
        private readonly CheckBox _transforms = new CheckBox { Content = "Também achar fotos giradas, espelhadas ou recortadas", IsChecked = true };
        private readonly CheckBox _confirm = new CheckBox { Content = "São fotos comuns, em pastas minhas ou que tenho autorização para analisar. (Foto íntima: use a aba Foto íntima, com prévia desfocada.)" };
        private readonly CheckBox _deep = new CheckBox { Content = "Análise detalhada: também achar recortes fortes, giros, partes copiadas e montagens", IsChecked = true };
        private readonly ComboBox _rigor;
        private readonly ProgressBar _progress = new ProgressBar { Height = 8, Minimum = 0, Maximum = 100, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 10, 0, 4) };
        private readonly TextBlock _status = new TextBlock { FontSize = 13.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4), Foreground = Theme.Text };
        private readonly StackPanel _results = new StackPanel();
        private readonly Button _start, _cancel;
        private CancellationTokenSource _cts;

        public FolderSearchPanel(MainWindow main)
        {
            _main = main;
            AutomationProperties.SetAutomationId(_confirm, "compare-confirm");
            AutomationProperties.SetAutomationId(_transforms, "compare-transforms");
            AutomationProperties.SetAutomationId(_deep, "compare-deep");
            _deep.Margin = new Thickness(0, 10, 0, 0);
            AutomationProperties.SetAutomationId(_status, "compare-status");
            AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
            _rigor = Ui.Choice("compare-rigor", new[] { 20, 31, 45 }, v => v == 20 ? "Rigoroso: só quase iguais" : v == 31 ? "Padrão (recomendado)" : "Amplo: mais resultados, mais alarmes falsos", 31);

            var folderZone = SearchUi.DropZone(FolderZoneContent(), f => f.Length == 1 && Directory.Exists(f[0]), f => _folder.Text = f[0], "Área para soltar a pasta");
            _root.Children.Add(Ui.Step(1, "Escolha a pasta", Ui.Stack(folderZone, PathRow("_Pasta", _folder, "compare-browse-folder", delegate { PickFolder(); }), _recursive)));

            var refRow = PathRow("_Foto de referência (opcional)", _reference, "compare-browse-reference", delegate { PickReference(); });
            refRow.AllowDrop = true;
            refRow.PreviewDragOver += delegate(object s, DragEventArgs e) { e.Effects = DragDropEffects.Copy; e.Handled = true; };
            refRow.PreviewDrop += delegate(object s, DragEventArgs e)
            {
                var f = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (f != null && f.Length == 1 && SearchUi.IsImage(f[0])) _reference.Text = f[0];
                e.Handled = true;
            };
            _root.Children.Add(Ui.Step(2, "Quer achar uma foto específica?", Ui.Stack(
                Ui.Muted("Deixe em branco para achar fotos repetidas ou parecidas dentro da pasta. Com uma foto de referência, mostramos só as parecidas com ela."),
                refRow, _deep,
                Ui.Muted("Vale só com foto de referência. É mais lenta: cerca de 1 segundo por foto da pasta. Cada resultado vem com o motivo."))));

            var options = new Expander { Header = "Opções", Margin = new Thickness(0, 0, 0, 8) };
            AutomationProperties.SetAutomationId(options, "compare-options");
            options.Content = Ui.Stack(_transforms, Ui.Field("_Rigor", _rigor, "Mais rigor mostra menos resultados, com menos alarmes falsos."));
            _start = Ui.Primary("Procurar nas pastas", "compare-start", delegate { Start(); });
            _cancel = Ui.Secondary("Cancelar", "compare-cancel", delegate { if (_cts != null) { _cts.Cancel(); SearchUi.Announce(_status, "Cancelando…"); } });
            _cancel.IsEnabled = false;
            _root.Children.Add(Ui.Step(3, "Procure", Ui.Stack(options, _confirm, Ui.Row(_start, _cancel), _progress, _status,
                Ui.Muted("Tudo acontece neste computador. Nada é enviado e nada é guardado depois que você sai desta tela."))));
            _root.Children.Add(_results);
        }

        public FrameworkElement View { get { return _root; } }

        private UIElement FolderZoneContent()
        {
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = "Arraste uma pasta para cá", FontFamily = Theme.Display, FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = "ou use o botão Procurar abaixo", FontSize = 13, Foreground = Theme.Muted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
            return sp;
        }

        public bool CanLeave()
        {
            if (_cts == null) return true;
            var r = MessageBox.Show(_main, "A busca nas pastas ainda está em andamento. Cancelar e sair?", "Buscar nas pastas", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (r != MessageBoxResult.Yes) return false;
            _cts.Cancel();
            return true;
        }

        private FrameworkElement PathRow(string label, TextBox box, string id, RoutedEventHandler browse)
        {
            var f = (StackPanel)Ui.Field(label, box, null);
            f.Margin = new Thickness(0, 12, 0, 4);
            f.Children.Remove(box);
            var dp = new DockPanel();
            var b = Ui.Secondary("Procurar…", id, browse);
            b.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(b, Dock.Right);
            dp.Children.Add(b);
            dp.Children.Add(box);
            f.Children.Add(dp);
            return f;
        }

        private void PickFolder()
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Escolha a pasta com as fotos", ShowNewFolderButton = false })
            {
                if (_folder.Text.Length > 0 && Directory.Exists(_folder.Text)) d.SelectedPath = _folder.Text;
                if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) _folder.Text = d.SelectedPath;
            }
        }

        private void PickReference()
        {
            var ofd = new OpenFileDialog { Title = "Escolha a foto de referência", Filter = "Imagens|" + string.Join(";", ImageLoader.Extensions.Select(e => "*" + e)), CheckFileExists = true };
            if (ofd.ShowDialog(_main) == true) _reference.Text = ofd.FileName;
        }

        private async void Start()
        {
            string folder = _folder.Text.Trim().Trim('"');
            string reference = _reference.Text.Trim().Trim('"');
            bool refMode = reference.Length > 0;
            if (folder.Length == 0 || !Directory.Exists(folder)) { MessageBox.Show(_main, "Escolha uma pasta que exista neste computador.", "Buscar nas pastas", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            if (refMode && !File.Exists(reference)) { MessageBox.Show(_main, "A foto de referência não foi encontrada. Escolha outra ou deixe o campo em branco.", "Buscar nas pastas", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            if (_confirm.IsChecked != true) { MessageBox.Show(_main, "Confirme que são fotos comuns e que você pode analisá-las.", "Buscar nas pastas", MessageBoxButton.OK, MessageBoxImage.Information); _confirm.Focus(); return; }

            var opt = new CompareOptions { Recursive = _recursive.IsChecked == true, PdqThreshold = Ui.Selected<int>(_rigor), DetectTransforms = _transforms.IsChecked == true };
            _results.Children.Clear();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            _start.IsEnabled = false; _cancel.IsEnabled = true;
            _progress.Visibility = Visibility.Visible; _progress.Value = 0;
            SearchUi.Announce(_status, "Procurando fotos na pasta…");
            var progress = new Progress<int[]>(p =>
            {
                if (p[2] == 0) { _progress.Value = p[1] == 0 ? 0 : 70.0 * p[0] / p[1]; _status.Text = "Lendo " + p[0] + " de " + p[1] + " fotos…"; }
                else { _progress.Value = 70 + (p[1] == 0 ? 30 : 30.0 * p[0] / p[1]); _status.Text = "Comparando… " + (p[1] == 0 ? 100 : 100 * p[0] / p[1]) + "%"; }
            });
            var started = DateTime.UtcNow;
            bool deep = refMode && _deep.IsChecked == true;
            try
            {
                if (deep)
                {
                    var eo = new EngineOptions { Pdq = opt };
                    var deepProgress = new Progress<int[]>(p =>
                    {
                        _progress.Value = p[1] == 0 ? 100 : 100.0 * p[0] / p[1];
                        _status.Text = "Analisando " + p[0] + " de " + p[1] + " fotos…";
                    });
                    ReferenceSearchReport dr = await Task.Run(() => RunDeep(folder, reference, opt, eo, ct, deepProgress), ct);
                    dr.Elapsed = DateTime.UtcNow - started;
                    ShowDeepReport(dr);
                }
                else
                {
                    CompareReport report = await Task.Run(() => Run(folder, refMode ? reference : null, opt, ct, progress), ct);
                    report.Elapsed = DateTime.UtcNow - started;
                    ShowReport(report, refMode, reference);
                }
            }
            catch (OperationCanceledException) { SearchUi.Announce(_status, "Busca cancelada. Nada foi guardado."); }
            catch (Exception ex) { SafeLog.Error("compare", ex); SearchUi.Announce(_status, "Não foi possível terminar a busca. Confira se a pasta continua acessível e tente de novo."); }
            finally
            {
                _cts.Dispose(); _cts = null;
                _confirm.IsChecked = false; // consent is per run
                _start.IsEnabled = true; _cancel.IsEnabled = false;
                _progress.Visibility = Visibility.Collapsed;
            }
        }

        private static CompareReport Run(string folder, string reference, CompareOptions opt, CancellationToken ct, IProgress<int[]> progress)
        {
            bool truncated;
            var files = ImageComparer.ListImages(folder, opt, out truncated);
            var prints = new ImageFingerprint[files.Count];
            int done = 0;
            var po = new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) };
            Parallel.For(0, files.Count, po, i =>
            {
                prints[i] = ImageLoader.Fingerprint(files[i]);
                int d = Interlocked.Increment(ref done);
                if (d % 5 == 0 || d == files.Count) progress.Report(new[] { d, files.Count, 0 });
            });
            CompareReport report;
            if (reference != null)
            {
                var r = ImageLoader.Fingerprint(reference);
                report = ImageComparer.MatchReferences(new[] { r }, prints, opt, ct);
            }
            else
            {
                int last = -1;
                report = ImageComparer.FindGroups(prints, opt, ct, (i, n) =>
                {
                    int pct = n == 0 ? 100 : 100 * i / n;
                    if (pct != last) { last = pct; progress.Report(new[] { i, n, 1 }); }
                });
            }
            report.Truncated = truncated;
            return report;
        }

        private static ReferenceSearchReport RunDeep(string folder, string reference, CompareOptions opt, EngineOptions eo, CancellationToken ct, IProgress<int[]> progress)
        {
            bool truncated;
            var files = ImageComparer.ListImages(folder, opt, out truncated);
            var report = ReferenceSearch.Run(reference, files, eo, ct, progress, Math.Max(1, Environment.ProcessorCount - 1));
            report.Truncated = truncated;
            return report;
        }

        private void ShowDeepReport(ReferenceSearchReport r)
        {
            if (r.Reference != null && r.Reference.Error != null)
            {
                SearchUi.Announce(_status, "Não foi possível ler a foto de referência. Escolha outra.");
                _results.Children.Add(Ui.Callout(Ui.Tone.Danger, null, "Não foi possível ler a foto de referência: " + r.Reference.Error));
                return;
            }
            int n = r.FilesScanned;
            int review = r.Hits.Count(h => h.Verdict.NeedsReview);
            string summary = n + (n == 1 ? " imagem analisada" : " imagens analisadas") + " em " + r.Elapsed.TotalSeconds.ToString("F1") + " s. " +
                (r.Hits.Count == 0 ? "Nenhuma cópia da foto de referência encontrada nesta pasta." :
                 r.Hits.Count + (r.Hits.Count == 1 ? " cópia encontrada" : " cópias encontradas") + (review > 0 ? ", " + review + " para conferir com os próprios olhos." : ".")) +
                (r.Undecided.Count > 0 ? " " + r.Undecided.Count + " sem informação suficiente para decidir." : "") +
                (r.Failures.Count > 0 ? " " + r.Failures.Count + " arquivo(s) não puderam ser lidos." : "") +
                (r.Truncated ? " Limite de 5.000 arquivos atingido: escolha uma pasta menor." : "");
            SearchUi.Announce(_status, summary);

            if (r.ReferenceLowInformation)
            {
                var low = Ui.Callout(Ui.Tone.Warn, "A foto de referência tem pouco detalhe visual",
                    "Ela é lisa ou quase lisa. Só cópias idênticas ou com os mesmos pixels podem ser confirmadas; versões alteradas aparecem como \"não dá para decidir\".");
                AutomationProperties.SetAutomationId(low, "compare-ref-lowinfo");
                _results.Children.Add(low);
            }

            if (r.Hits.Count > 0)
            {
                _results.Children.Add(Ui.H2("Cópias da foto de referência"));
                _results.Children.Add(Ui.Muted("Da mais certa para a menos certa. Os resultados marcados \"confira\" mostram partes ou versões alteradas: olhe as duas imagens antes de usar como prova."));
                int shown = 0;
                foreach (var h in r.Hits)
                {
                    if (++shown > 200) { _results.Children.Add(Ui.Muted("Mostrando os primeiros 200 resultados.")); break; }
                    _results.Children.Add(HitRow(h, shown));
                }
            }
            else if (!r.ReferenceLowInformation)
            {
                _results.Children.Add(Ui.Callout(Ui.Tone.Info, "Nenhuma cópia nesta pasta",
                    "Isso vale só para os arquivos desta pasta. Não quer dizer que a foto não exista em outro lugar, como sites ou outros aparelhos."));
            }

            if (r.Undecided.Count > 0)
            {
                var names = string.Join(", ", r.Undecided.Take(8).Select(u => Path.GetFileName(u.Image.Path)));
                var c = Ui.Callout(Ui.Tone.Info, r.Undecided.Count + " foto(s) sem informação suficiente para decidir",
                    VerdictText.Explain(MatchState.InsufficientInformation) + " Elas não foram descartadas: confira com os próprios olhos se precisar. Arquivos: " + names + (r.Undecided.Count > 8 ? "…" : "."));
                AutomationProperties.SetAutomationId(c, "compare-undecided");
                _results.Children.Add(c);
            }
            if (r.Failures.Count > 0)
            {
                var sb = new System.Text.StringBuilder();
                foreach (var f in r.Failures.Take(50)) sb.AppendLine(Path.GetFileName(f.Path) + ": " + f.Error);
                _results.Children.Add(Ui.Callout(Ui.Tone.Info, "Arquivos que não foram lidos", sb.ToString().TrimEnd()));
            }

            var caveat = Ui.Muted(VerdictText.Caveat + " Versão da análise: " + r.AlgorithmVersion + ".");
            caveat.Margin = new Thickness(0, 12, 0, 8);
            AutomationProperties.SetAutomationId(caveat, "compare-caveat");
            _results.Children.Add(caveat);
            if (r.Hits.Count > 0)
            {
                var next = Ui.Secondary("Registrar em um caso", null, delegate { _main.StartNewIncident(); });
                next.HorizontalAlignment = HorizontalAlignment.Left;
                _results.Children.Add(Ui.Stack(Ui.Muted("Achou uma cópia que não deveria existir? Registre num caso para acompanhar."), next));
            }
        }

        private Border HitRow(ReferenceHit h, int n)
        {
            var v = h.Verdict;
            string path = h.Image.Path, name = Path.GetFileName(path);
            int level = VerdictText.Level(v.State);
            Brush color = level == 0 ? Theme.Success : Theme.Warn;

            var dp = new DockPanel();
            var img = new Image { Height = 110, Width = 160, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
            SearchUi.LoadThumbAsync(img, path, 110);
            AutomationProperties.SetName(img, "Miniatura de " + name);
            var thumb = new Border { Height = 114, Width = 164, Background = Theme.Page, BorderBrush = Theme.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = img, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 18, 0) };
            DockPanel.SetDock(thumb, Dock.Left);
            dp.Children.Add(thumb);

            var sp = new StackPanel();
            string title = VerdictText.Title(v.State) + (v.NeedsReview ? " — confira" : "");
            var t = new TextBlock { Text = title, FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = color, TextWrapping = TextWrapping.Wrap };
            AutomationProperties.SetAutomationId(t, "compare-hit-state-" + n);
            sp.Children.Add(t);
            sp.Children.Add(new TextBlock { Text = name, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = path, Margin = new Thickness(0, 2, 0, 2) });
            sp.Children.Add(Ui.Muted(VerdictText.Explain(v.State)));
            string tr = VerdictText.Transforms(v);
            if (tr.Length > 0) sp.Children.Add(Ui.Muted(tr));
            sp.Children.Add(new TextBlock { Text = h.Image.Width + "×" + h.Image.Height + ", " + Labels.Size(h.Image.SizeBytes), FontSize = 12, Foreground = Theme.Muted, Margin = new Thickness(0, 2, 0, 0) });

            var why = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            why.Children.Add(Ui.Muted("Método: " + v.Method + "."));
            foreach (var s in v.Positive) why.Children.Add(Ui.Muted("A favor: " + s));
            foreach (var s in v.Negative) why.Children.Add(Ui.Muted("Contra: " + s));
            var exp = new Expander { Header = "Por que o Privora acha isso", Content = why, Margin = new Thickness(0, 6, 0, 0) };
            AutomationProperties.SetAutomationId(exp, "compare-hit-why-" + n);
            AutomationProperties.SetName(exp, "Por que o Privora acha que " + name + " é " + VerdictText.Title(v.State).ToLowerInvariant());
            sp.Children.Add(exp);

            var show = Ui.Quiet("Mostrar na pasta", null, delegate { Program.ShowInFolder(path); });
            show.FontSize = 12.5; show.HorizontalAlignment = HorizontalAlignment.Left;
            AutomationProperties.SetName(show, "Mostrar " + name + " na pasta");
            sp.Children.Add(show);
            dp.Children.Add(sp);
            AutomationProperties.SetName(dp, name + ", " + title + ". " + VerdictText.Explain(v.State) + (tr.Length > 0 ? " " + tr : ""));
            var card = Ui.Card(dp);
            card.Margin = new Thickness(0, 0, 0, 10);
            return card;
        }

        private void ShowReport(CompareReport report, bool refMode, string reference)
        {
            int n = report.FilesScanned;
            string summary = n + (n == 1 ? " imagem analisada" : " imagens analisadas") + " em " + report.Elapsed.TotalSeconds.ToString("F1") + " s. " +
                (report.Groups.Count == 0 ? "Nenhuma foto igual ou parecida encontrada." :
                 refMode ? (report.Groups[0].Members.Count - 1) + " parecida(s) com a foto de referência." :
                 report.Groups.Count + (report.Groups.Count == 1 ? " grupo" : " grupos") + " de fotos iguais ou parecidas.") +
                (report.FilesFailed > 0 ? " " + report.FilesFailed + " arquivo(s) não puderam ser lidos." : "") +
                (report.Truncated ? " Limite de 5.000 arquivos atingido: escolha uma pasta menor." : "");
            SearchUi.Announce(_status, summary);
            if (refMode && report.Failures.Any(f => string.Equals(f.Path, reference, StringComparison.OrdinalIgnoreCase)))
                _results.Children.Add(Ui.Callout(Ui.Tone.Danger, null, "Não foi possível ler a foto de referência. Escolha outra."));

            if (report.Groups.Count > 0)
            {
                _results.Children.Add(Ui.H2(refMode ? "Fotos parecidas com a referência" : "Resultados"));
                _results.Children.Add(Ui.Muted("Cópia idêntica: o mesmo arquivo. Muito parecida: quase certamente a mesma foto. Parecida ou possível versão alterada: confira com os próprios olhos."));
            }
            int shown = 0;
            foreach (var g in report.Groups)
            {
                if (++shown > 200) { _results.Children.Add(Ui.Muted("Mostrando os primeiros 200 grupos.")); break; }
                _results.Children.Add(GroupCard(g, shown, refMode));
            }
            if (report.LowInformation.Count > 0)
            {
                var names = string.Join(", ", report.LowInformation.Take(8).Select(f => Path.GetFileName(f.Path)));
                var c = Ui.Callout(Ui.Tone.Info, report.LowInformation.Count + " foto(s) com pouca informação visual", MatchExplain.LowInformationText + " Arquivos: " + names + (report.LowInformation.Count > 8 ? "…" : "."));
                AutomationProperties.SetAutomationId(c, "compare-lowinfo");
                _results.Children.Add(c);
            }
            if (report.Failures.Count > 0)
            {
                var sb = new System.Text.StringBuilder();
                foreach (var f in report.Failures.Take(50)) sb.AppendLine(Path.GetFileName(f.Path) + ": " + f.Error);
                _results.Children.Add(Ui.Callout(Ui.Tone.Info, "Arquivos que não foram lidos", sb.ToString().TrimEnd()));
            }
            if (report.Groups.Count > 0)
            {
                var next = Ui.Secondary("Registrar em um caso", null, delegate { _main.StartNewIncident(); });
                next.HorizontalAlignment = HorizontalAlignment.Left;
                _results.Children.Add(Ui.Stack(Ui.Muted("Achou uma cópia que não deveria existir? Registre num caso para acompanhar."), next));
            }
        }

        private Border GroupCard(MatchGroup g, int n, bool refMode)
        {
            var sp = new StackPanel();
            sp.Children.Add(Ui.Strong((refMode ? "Referência e parecidas" : "Grupo " + n) + ": " + g.Members.Count + " fotos"));
            var wrap = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            for (int i = 0; i < g.Members.Count; i++)
            {
                var m = g.Members[i];
                string label = i == 0 ? (refMode ? "Foto de referência" : "Primeira do grupo") : MatchExplain.Title(m);
                string detail = i == 0 ? "" : MatchExplain.Detail(m);
                Brush color = i == 0 ? Theme.Muted : m.Confidence == MatchConfidence.Exact || m.Confidence == MatchConfidence.High ? Theme.Success : Theme.Warn;
                var tile = new StackPanel { Width = 196, Margin = new Thickness(0, 0, 14, 14) };
                var img = new Image { Height = 120, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
                SearchUi.LoadThumbAsync(img, m.Image.Path, 120);
                AutomationProperties.SetName(img, "Miniatura de " + Path.GetFileName(m.Image.Path));
                tile.Children.Add(new Border { Height = 124, Background = Theme.Page, BorderBrush = Theme.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = img });
                tile.Children.Add(new TextBlock { Text = Path.GetFileName(m.Image.Path), FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = m.Image.Path, Foreground = Theme.Text, Margin = new Thickness(0, 6, 0, 0) });
                tile.Children.Add(new TextBlock { Text = label, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = color, TextWrapping = TextWrapping.Wrap });
                if (detail.Length > 0) tile.Children.Add(new TextBlock { Text = detail, FontSize = 12, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap });
                tile.Children.Add(new TextBlock { Text = m.Image.Width + "×" + m.Image.Height + ", " + Labels.Size(m.Image.SizeBytes), FontSize = 12, Foreground = Theme.Muted });
                string path = m.Image.Path;
                var show = Ui.Quiet("Mostrar na pasta", null, delegate { Program.ShowInFolder(path); });
                show.FontSize = 12.5; show.HorizontalAlignment = HorizontalAlignment.Left;
                AutomationProperties.SetName(show, "Mostrar " + Path.GetFileName(path) + " na pasta");
                tile.Children.Add(show);
                AutomationProperties.SetName(tile, Path.GetFileName(path) + ", " + label + (detail.Length > 0 ? ". " + detail : ""));
                wrap.Children.Add(tile);
            }
            sp.Children.Add(wrap);
            return Ui.Card(sp);
        }
    }
}
