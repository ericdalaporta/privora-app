using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Privora.Core;
using Privora.Core.Imaging;

namespace Privora.App
{
    public interface IPage
    {
        FrameworkElement View { get; }
        void Refresh();
        /// <summary>Returns false to cancel navigation (e.g. unsaved changes kept).</summary>
        bool CanLeave();
    }

    public sealed class MainWindow : Window
    {
        private readonly AppState _state;
        private readonly ListBox _nav = new ListBox();
        private readonly ContentControl _host = new ContentControl { Focusable = false };
        private readonly Dictionary<string, IPage> _pages = new Dictionary<string, IPage>();
        private readonly Dictionary<string, TextBlock> _navLabels = new Dictionary<string, TextBlock>();
        private string _current;
        private bool _suppressNav;

        /// <summary>Top-level tabs, in order (Ctrl+1..5). Sub-pages of "Mais" highlight the "more" tab.</summary>
        private static readonly string[] Tabs = { "home", "search", "incidents", "deadlines", "more" };

        public AppState State { get { return _state; } }

        public MainWindow(AppState state)
        {
            _state = state;
            Title = "Privora";
            Width = 1180; Height = 800; MinWidth = 880; MinHeight = 600;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = Theme.Font;
            FontSize = 14;
            Background = Theme.Page;
            Foreground = Theme.Text;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            AutomationProperties.SetAutomationId(this, "privora-main");

            _pages["home"] = new HomePage(this);
            _pages["search"] = new SearchPage(this);
            _pages["incidents"] = new IncidentsPage(this);
            _pages["deadlines"] = new DeadlinesPage(this);
            _pages["more"] = new MorePage(this);
            _pages["templates"] = new TemplatesPage(this);
            _pages["resources"] = new ResourcesPage(this);
            _pages["privacy"] = new PrivacyPage(this);
            _pages["evidence-guide"] = new EvidenceGuidePage(this);

            var root = new DockPanel();
            var top = BuildTopBar();
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);
            var banner = BuildEmergencyBanner();
            DockPanel.SetDock(banner, Dock.Top);
            root.Children.Add(banner);
            root.Children.Add(_host);
            Content = root;

            _state.Changed += delegate { UpdateBadges(); if (_current != null) _pages[_current].Refresh(); };
            UpdateBadges();
            Navigate("home");

            for (int i = 0; i < Tabs.Length; i++)
            {
                string k = Tabs[i];
                var cmd = new RoutedCommand();
                CommandBindings.Add(new CommandBinding(cmd, delegate { Navigate(k); }));
                InputBindings.Add(new KeyBinding(cmd, Key.D1 + i, ModifierKeys.Control));
            }
            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                if (_current != null && !_pages[_current].CanLeave()) e.Cancel = true;
            };
            Closed += delegate { SecureClipboard.ClearIfOwned(); PhotoPrep.CleanupWorkDir(); }; // the 120 s timer dies with the app
        }

        private FrameworkElement BuildTopBar()
        {
            var bar = new DockPanel { LastChildFill = true };
            var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(28, 0, 24, 0) };
            var mark = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(8), Background = Theme.Accent, Margin = new Thickness(0, 0, 10, 0),
                Child = new TextBlock { Text = "P", Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            brand.Children.Add(mark);
            brand.Children.Add(new TextBlock { Text = "Privora", FontFamily = Theme.Display, FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(brand, Dock.Left);
            bar.Children.Add(brand);

            var local = new TextBlock { Text = "Tudo fica neste computador", FontSize = 12.5, Foreground = Theme.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 28, 0) };
            DockPanel.SetDock(local, Dock.Right);
            bar.Children.Add(local);

            var web = Ui.Secondary("Buscar na internet", "open-vision-helper", delegate { OpenVisionHelper(); });
            web.VerticalAlignment = VerticalAlignment.Center;
            web.Margin = new Thickness(12, 0, 0, 0);
            web.ToolTip = "Abre o auxiliar separado do Google Cloud Vision. Nada é enviado sem a sua confirmação.";
            AutomationProperties.SetHelpText(web, "Abre o auxiliar separado do Google Cloud Vision. Nada é enviado sem a sua confirmação.");
            DockPanel.SetDock(web, Dock.Right);
            bar.Children.Add(web);

            _nav.Background = Brushes.Transparent;
            _nav.BorderThickness = new Thickness(0);
            _nav.VerticalAlignment = VerticalAlignment.Stretch;
            var panelFactory = new FrameworkElementFactory(typeof(StackPanel));
            panelFactory.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            _nav.ItemsPanel = new ItemsPanelTemplate(panelFactory);
            ScrollViewer.SetHorizontalScrollBarVisibility(_nav, ScrollBarVisibility.Disabled);
            KeyboardNavigation.SetDirectionalNavigation(_nav, KeyboardNavigationMode.Cycle);
            AutomationProperties.SetName(_nav, "Seções do Privora");
            AutomationProperties.SetAutomationId(_nav, "nav");
            AddNav("home", "Início", "Ctrl+1");
            AddNav("search", "Buscar por imagem", "Ctrl+2");
            AddNav("incidents", "Meus casos", "Ctrl+3");
            AddNav("deadlines", "Prazos", "Ctrl+4");
            AddNav("more", "Mais", "Ctrl+5");
            _nav.SelectionChanged += delegate
            {
                if (_suppressNav) return;
                var it = _nav.SelectedItem as ListBoxItem;
                if (it != null) Navigate((string)it.Tag);
            };
            bar.Children.Add(_nav);
            return new Border { Background = Theme.Surface, BorderBrush = Theme.Border, BorderThickness = new Thickness(0, 0, 0, 1), Child = bar, MinHeight = 64 };
        }

        /// <summary>
        /// Opens the separate helper Privora.VisionHelper.exe (ADR-0013). This app never talks to the network itself:
        /// it only starts the other program, which asks for confirmation before sending anything.
        /// </summary>
        private void OpenVisionHelper()
        {
            const string title = "Buscar na internet";
            string exe = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Privora.VisionHelper.exe");
            if (!System.IO.File.Exists(exe))
            {
                MessageBox.Show(this, "O auxiliar de busca na internet não acompanha esta instalação. Ele vem na prévia portátil do Privora.", title, MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (Environment.GetEnvironmentVariable("PRIVORA_TEST_NO_BROWSER") == "1")
            {
                MessageBox.Show(this, "Modo de teste: o auxiliar de busca na internet seria aberto agora.", title, MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory }); }
            catch (Exception ex) { MessageBox.Show(this, "Não foi possível abrir o auxiliar: " + ex.Message, title, MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        private void AddNav(string key, string label, string shortcut)
        {
            var text = new TextBlock { Text = label };
            _navLabels[key] = text;
            var li = new ListBoxItem { Content = text, Tag = key };
            var style = Application.Current.TryFindResource("NavTab") as Style;
            if (style != null) li.Style = style; else li.Padding = new Thickness(12, 8, 12, 8);
            AutomationProperties.SetName(li, label);
            AutomationProperties.SetAutomationId(li, "nav-" + key);
            AutomationProperties.SetAcceleratorKey(li, shortcut);
            li.ToolTip = label + " (" + shortcut + ")";
            // clicking the already selected "Mais" tab from a sub-page must still go back to it
            li.PreviewMouseLeftButtonUp += delegate { if (li.IsSelected && _current != key) Navigate(key); };
            li.KeyUp += delegate(object s, KeyEventArgs e) { if ((e.Key == Key.Enter || e.Key == Key.Space) && li.IsSelected && _current != key) { Navigate(key); e.Handled = true; } };
            _nav.Items.Add(li);
        }

        /// <summary>Shows how many deadlines need attention next to "Prazos".</summary>
        private void UpdateBadges()
        {
            var data = _state.Data;
            var list = Deadlines.Compute(data, DateTime.Today, data.Settings.UpcomingDeadlineDays);
            int urgent = list.Count(d => d.State != DeadlineState.Later);
            string label = urgent > 0 ? "Prazos (" + urgent + ")" : "Prazos";
            _navLabels["deadlines"].Text = label;
            foreach (ListBoxItem it in _nav.Items)
                if ((string)it.Tag == "deadlines")
                    AutomationProperties.SetName(it, urgent > 0 ? "Prazos, " + urgent + " precisando de atenção" : "Prazos");
        }

        private FrameworkElement BuildEmergencyBanner()
        {
            var text = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center };
            text.Inlines.Add(new System.Windows.Documents.Run("Em perigo agora? ") { FontWeight = FontWeights.SemiBold });
            text.Inlines.Add(new System.Windows.Documents.Run("Ligue 190. Violência contra a mulher: 180. Fotos de menores de 18 anos: SaferNet e Take It Down."));
            var btn = Ui.Quiet("Ver canais de ajuda", "banner-resources", delegate { Navigate("resources"); });
            btn.Margin = new Thickness(12, 0, 0, 0);
            btn.FontSize = 13;
            var dp = new DockPanel();
            DockPanel.SetDock(btn, Dock.Right);
            dp.Children.Add(btn);
            dp.Children.Add(text);
            var b = new Border { Background = Theme.WarnSoft, BorderBrush = Theme.Border, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(40, 4, 28, 4), Child = dp };
            AutomationProperties.SetName(b, "Aviso de emergência");
            return b;
        }

        public void Navigate(string key)
        {
            if (_current == key) { SelectNav(key); return; }
            if (_current != null && !_pages[_current].CanLeave())
            {
                SelectNav(_current);
                return;
            }
            _current = key;
            var page = _pages[key];
            page.Refresh();
            _host.Content = Array.IndexOf(Tabs, key) >= 0 ? page.View : WithBack(key, page.View);
            SelectNav(key);
        }

        private readonly Dictionary<string, FrameworkElement> _wrapped = new Dictionary<string, FrameworkElement>();

        /// <summary>Sub-pages of "Mais" get a way back (built once per page so the view keeps a single parent).</summary>
        private FrameworkElement WithBack(string key, FrameworkElement view)
        {
            FrameworkElement w;
            if (_wrapped.TryGetValue(key, out w)) return w;
            var dp = new DockPanel();
            var back = Ui.Quiet("Voltar para Mais", "back-more", delegate { Navigate("more"); });
            back.HorizontalAlignment = HorizontalAlignment.Left;
            back.Margin = new Thickness(34, 12, 0, 0);
            DockPanel.SetDock(back, Dock.Top);
            dp.Children.Add(back);
            dp.Children.Add(view);
            _wrapped[key] = dp;
            return dp;
        }

        /// <summary>Opens a case; tab 1 (requests) by default, for deadlines. A case just created opens on its details (tab 0).</summary>
        public void OpenIncident(string incidentId, int tab = 1)
        {
            Navigate("incidents");
            if (_current == "incidents") ((IncidentsPage)_pages["incidents"]).Select(incidentId, tab);
        }

        public void StartNewIncident()
        {
            Navigate("incidents");
            if (_current == "incidents") ((IncidentsPage)_pages["incidents"]).CreateNew();
        }

        /// <summary>Creates a case from a web search: the photo's file name and the addresses the person found.</summary>
        public void StartCaseFromSearch(string title, IList<string> links)
        {
            Navigate("incidents");
            if (_current == "incidents") ((IncidentsPage)_pages["incidents"]).CreateFromSearch(title, links);
        }

        private void SelectNav(string key)
        {
            string tab = Array.IndexOf(Tabs, key) >= 0 ? key : "more";
            _suppressNav = true;
            foreach (ListBoxItem it in _nav.Items) if ((string)it.Tag == tab) _nav.SelectedItem = it;
            _suppressNav = false;
        }

        public void ShowOnboarding()
        {
            var w = new OnboardingWindow { Owner = this };
            w.ShowDialog();
            if (!_state.Data.Settings.OnboardingCompleted)
            {
                _state.Data.Settings.OnboardingCompleted = true;
                _state.Save();
            }
        }
    }
}
