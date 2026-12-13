using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Privora.Core;

namespace Privora.App
{
    public sealed class IncidentsPage : IPage
    {
        private readonly MainWindow _main;
        private readonly Grid _view = new Grid();
        private readonly ListBox _list = new ListBox();
        private readonly TextBox _search = Ui.Input("incident-search", "");
        private readonly ContentControl _detailHost = new ContentControl { Focusable = false };
        private readonly Button _bridgeHint;
        private Incident _selected;
        private bool _dirty;
        private bool _suppress;
        private int _tabIndex;

        // detail editors
        private TextBox _title, _platform, _links, _description;
        private ComboBox _type, _status;
        private DatePicker _discovered;

        public IncidentsPage(MainWindow main)
        {
            _main = main;
            _view.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });
            _view.ColumnDefinitions.Add(new ColumnDefinition());

            var left = new DockPanel { Background = Theme.Surface };
            var leftTop = new StackPanel { Margin = new Thickness(20, 24, 16, 8) };
            leftTop.Children.Add(Ui.H1("Meus casos"));
            var newBtn = Ui.Primary("Novo caso", "incident-new", delegate { CreateNew(); });
            newBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
            newBtn.Margin = new Thickness(0, 4, 0, 12);
            leftTop.Children.Add(newBtn);
            leftTop.Children.Add(Ui.Field("_Procurar nos casos", _search, null));
            _bridgeHint = Ui.Secondary("Endereços do auxiliar prontos para importar…", "incident-bridge-hint", delegate { ImportBridge(); });
            _bridgeHint.HorizontalAlignment = HorizontalAlignment.Stretch;
            _bridgeHint.Margin = new Thickness(0, 0, 0, 8);
            leftTop.Children.Add(_bridgeHint);
            UpdateBridgeHint();
            _search.TextChanged += delegate { RefreshList(); };
            DockPanel.SetDock(leftTop, Dock.Top);
            left.Children.Add(leftTop);
            _list.BorderThickness = new Thickness(0);
            _list.Margin = new Thickness(12, 0, 8, 12);
            _list.Background = Brushes.Transparent;
            ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
            AutomationProperties.SetName(_list, "Lista de casos");
            AutomationProperties.SetAutomationId(_list, "incident-list");
            _list.SelectionChanged += OnListSelection;
            left.Children.Add(_list);
            var leftBorder = new Border { BorderBrush = Theme.Border, BorderThickness = new Thickness(0, 0, 1, 0), Child = left };
            _view.Children.Add(leftBorder);

            Grid.SetColumn(_detailHost, 1);
            _view.Children.Add(_detailHost);
        }

        public FrameworkElement View { get { return _view; } }

        private void UpdateBridgeHint()
        {
            _bridgeHint.Visibility = ResultBridge.Exists(_main.State.Store.DataDir) ? Visibility.Visible : Visibility.Collapsed;
        }

        public void Refresh()
        {
            UpdateBridgeHint();
            if (_selected != null && _main.State.Data.Find(_selected.Id) == null) { _selected = null; _dirty = false; }
            RefreshList();
            if (!_dirty) ShowDetail();
        }

        public bool CanLeave() { return ResolveDirty(); }

        public void Select(string id, int tab = 1)
        {
            var inc = _main.State.Data.Find(id);
            if (inc == null || !ResolveDirty()) return;
            _search.Text = "";
            _selected = inc;
            _tabIndex = tab;
            RefreshList();
            ShowDetail();
        }

        public void CreateNew()
        {
            if (!ResolveDirty()) return;
            var inc = new Incident { Title = "Novo caso", DiscoveredOn = DateTime.Today };
            _main.State.Data.Incidents.Insert(0, inc);
            _selected = inc;
            _tabIndex = 0;
            _search.Text = "";
            _main.State.Save();
            RefreshList();
            ShowDetail();
            if (_title != null) { _title.Focus(); _title.SelectAll(); }
        }

        /// <summary>New case pre-filled from a web search: the addresses the person found and a timeline note.</summary>
        public void CreateFromSearch(string title, IList<string> links)
        {
            if (!ResolveDirty()) return;
            var inc = new Incident { Title = title, Type = IncidentType.PhotoReusedWithoutPermission, DiscoveredOn = DateTime.Today };
            inc.Links.AddRange(links);
            inc.Timeline.Add(new TimelineEntry { Kind = TimelineKind.Note, Text = "Foto encontrada com busca por imagem na internet (" + links.Count + (links.Count == 1 ? " endereço)." : " endereços).") });
            _main.State.Data.Incidents.Insert(0, inc);
            _selected = inc;
            _tabIndex = 0;
            _search.Text = "";
            if (!_main.State.Save()) { _main.State.Data.Incidents.Remove(inc); _selected = null; }
            RefreshList();
            ShowDetail();
        }

        /// <summary>Asks to save pending edits. Returns false if the user cancels.</summary>
        private bool ResolveDirty()
        {
            if (!_dirty || _selected == null) return true;
            var r = MessageBox.Show(_main, "Há alterações não salvas neste caso. Deseja salvá-las?", "Alterações não salvas",
                MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Yes);
            if (r == MessageBoxResult.Cancel) return false;
            if (r == MessageBoxResult.Yes) return SaveDetail();
            _dirty = false;
            return true;
        }

        private void OnListSelection(object sender, SelectionChangedEventArgs e)
        {
            if (_suppress) return;
            var item = _list.SelectedItem as ListBoxItem;
            var inc = item == null ? null : (Incident)item.Tag;
            if (inc == _selected) return;
            if (!ResolveDirty()) { SelectInList(_selected); return; }
            _selected = inc;
            _tabIndex = 0;
            SelectInList(_selected); // a save above may have rebuilt the list
            ShowDetail();
        }

        private void RefreshList()
        {
            _suppress = true;
            _list.Items.Clear();
            string q = _search.Text.Trim();
            foreach (var inc in _main.State.Data.Incidents.OrderByDescending(i => i.IsActive).ThenByDescending(i => i.UpdatedUtc))
            {
                if (q.Length > 0 && inc.Title.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) < 0 &&
                    inc.Platform.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) < 0) continue;
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock { Text = inc.Title.Length > 0 ? inc.Title : "(sem nome)", FontWeight = FontWeights.SemiBold, FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Theme.Text });
                sp.Children.Add(new TextBlock { Text = Labels.Of(inc.Status) + (inc.Platform.Length > 0 ? " · " + inc.Platform : ""), FontSize = 12.5, Foreground = Theme.Muted, TextTrimming = TextTrimming.CharacterEllipsis });
                var li = Ui.ListItem((inc.Title.Length > 0 ? inc.Title : "sem nome") + ", " + Labels.Of(inc.Status), sp, inc);
                li.Padding = new Thickness(10, 8, 10, 8);
                _list.Items.Add(li);
            }
            SelectInList(_selected);
            _suppress = false;
        }

        private void SelectInList(Incident inc)
        {
            bool prev = _suppress;
            _suppress = true;
            _list.SelectedItem = null;
            foreach (ListBoxItem li in _list.Items) if (li.Tag == inc) _list.SelectedItem = li;
            _suppress = prev;
        }

        private void MarkDirty() { if (!_suppress) _dirty = true; }

        private void ShowDetail()
        {
            _dirty = false;
            if (_selected == null)
            {
                var empty = new StackPanel { Margin = new Thickness(36, 32, 36, 32), MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Left };
                bool none = _main.State.Data.Incidents.Count == 0;
                empty.Children.Add(Ui.Empty(none ? "Nenhum caso ainda" : "Escolha um caso na lista",
                    "Um caso reúne tudo sobre uma situação: onde aconteceu, os links, os pedidos de remoção, o que foi acontecendo e as evidências.",
                    none ? Ui.Primary("Criar meu primeiro caso", "incident-empty-new", delegate { CreateNew(); }) : null));
                empty.Children.Add(Ui.Callout(Ui.Tone.Info, "Dica", "Anote os links exatos e a data em que você ficou sabendo. Faça capturas de tela e guarde-as numa pasta sua; aqui você registra a referência e a impressão digital (SHA-256) delas."));
                _detailHost.Content = empty;
                return;
            }
            var inc = _selected;
            _suppress = true;
            var tabs = new TabControl { Margin = new Thickness(0, 8, 0, 0), Background = Brushes.Transparent, BorderThickness = new Thickness(0, 1, 0, 0) };
            AutomationProperties.SetAutomationId(tabs, "incident-tabs");
            tabs.Items.Add(new TabItem { Header = "Detalhes", Content = BuildDetailsTab(inc) });
            tabs.Items.Add(new TabItem { Header = "Pedidos de remoção (" + inc.Requests.Count + ")", Content = BuildRequestsTab(inc) });
            tabs.Items.Add(new TabItem { Header = "Linha do tempo (" + inc.Timeline.Count + ")", Content = BuildTimelineTab(inc) });
            tabs.Items.Add(new TabItem { Header = "Evidências (" + inc.Evidence.Count + ")", Content = BuildEvidenceTab(inc) });
            tabs.SelectedIndex = Math.Max(0, Math.Min(_tabIndex, 3));
            tabs.SelectionChanged += delegate(object s, SelectionChangedEventArgs e) { if (e.Source == tabs) _tabIndex = tabs.SelectedIndex; };

            var header = new DockPanel();
            var actions = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) }; // wraps at 200% instead of clipping
            actions.Children.Add(Ui.Secondary("Dossiê para advogado…", "incident-dossier", delegate { ExportDossier(); }));
            actions.Children.Add(Ui.Secondary("Importar do auxiliar…", "incident-import-bridge", delegate { ImportBridge(); }));
            actions.Children.Add(Ui.Secondary("Exportar relatório…", "incident-export", delegate { Export(); }));
            actions.Children.Add(Ui.DangerBtn("Excluir caso…", "incident-delete", delegate { Delete(); }));
            DockPanel.SetDock(actions, Dock.Bottom);
            header.Children.Add(actions);
            var title = Ui.H1(inc.Title.Length > 0 ? inc.Title : "(sem nome)");
            title.FontSize = 22;
            header.Children.Add(title);

            var sp = new DockPanel { Margin = new Thickness(28, 22, 28, 16) };
            DockPanel.SetDock(header, Dock.Top);
            sp.Children.Add(header);
            var meta = Ui.Muted("Registrado em " + Labels.LocalDateTime(inc.CreatedUtc) + " · Atualizado em " + Labels.LocalDateTime(inc.UpdatedUtc));
            DockPanel.SetDock(meta, Dock.Top);
            sp.Children.Add(meta);
            sp.Children.Add(tabs);
            _detailHost.Content = sp;
            _suppress = false;
        }

        private FrameworkElement BuildDetailsTab(Incident inc)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 16, 12, 16), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };
            _title = Ui.Input("incident-title", inc.Title);
            _title.MaxLength = Limits.TitleMax; // typing stops at the limit; pasted/automated text is checked on save
            _platform = Ui.Input("incident-platform", inc.Platform);
            _type = Ui.Choice("incident-type", Enum.GetValues(typeof(IncidentType)).Cast<IncidentType>(), t => Labels.Of(t), inc.Type);
            _status = Ui.Choice("incident-status", Enum.GetValues(typeof(IncidentStatus)).Cast<IncidentStatus>(), s => Labels.Of(s), inc.Status);
            _discovered = new DatePicker { SelectedDate = inc.DiscoveredOn };
            AutomationProperties.SetAutomationId(_discovered, "incident-discovered");
            _links = Ui.MultiInput("incident-links", string.Join(Environment.NewLine, inc.Links), 3);
            _links.FontFamily = Theme.Mono;
            _description = Ui.MultiInput("incident-description", inc.Description, 5);

            sp.Children.Add(Ui.Field("_Nome do caso", _title, "Um nome curto que só você precisa entender (até " + Limits.TitleMax + " caracteres)."));
            if (!inc.IsActive && Deadlines.PendingWithDate(inc) > 0)
            {
                var note = Ui.Callout(Ui.Tone.Info, "Prazos pausados", Deadlines.ClosedCaseNote);
                AutomationProperties.SetAutomationId(note, "incident-closed-note");
                sp.Children.Add(note);
            }
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var ft = Ui.Field("_Tipo de situação", _type, null);
            var fs = Ui.Field("_Situação", _status, null);
            Grid.SetColumn(fs, 2);
            g.Children.Add(ft); g.Children.Add(fs);
            sp.Children.Add(g);
            var g2 = new Grid();
            g2.ColumnDefinitions.Add(new ColumnDefinition());
            g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            g2.ColumnDefinitions.Add(new ColumnDefinition());
            var fp = Ui.Field("_Plataforma ou site", _platform, null);
            var fd = Ui.Field("_Descoberto em", _discovered, null);
            Grid.SetColumn(fd, 2);
            g2.Children.Add(fp); g2.Children.Add(fd);
            sp.Children.Add(g2);
            sp.Children.Add(Ui.Field("_Endereços (URLs), um por linha", _links, "Copie o endereço exato de cada publicação. O Privora não abre esses links."));
            if (inc.UncheckedLinks.Count > 0) sp.Children.Add(BuildUncheckedLinks(inc));
            sp.Children.Add(Ui.Field("_Descrição", _description, "O que aconteceu, em suas palavras. Escreva apenas o necessário."));

            if (inc.Type == IncidentType.IntimateImageNonConsensual)
                sp.Children.Add(Ui.Callout(Ui.Tone.Accent, "Próximos passos sugeridos", "Siga o checklist de remoção na aba Pedidos de remoção: Google, StopNCII, denúncia na plataforma, notificação do art. 21 e SaferNet. Procure apoio (Mais > Canais de ajuda) e, se quiser, registre boletim de ocorrência."));

            if (inc.Protection != null)
            {
                int confirmed = inc.Matches.Count(m => m.Confirmed);
                var prot = Ui.Callout(Ui.Tone.Info, "Proteção de foto",
                    inc.Protection.References.Count + " foto(s) de referência e " + confirmed + " cópia(s) confirmada(s), guardadas por referência (nome, local, tamanho e SHA-256), sem as imagens. " +
                    "O Dossiê para advogado lista as cópias pelo SHA-256 e pelos endereços, sem nomes de arquivo.");
                AutomationProperties.SetAutomationId(prot, "incident-protection");
                sp.Children.Add(prot);
            }

            var save = Ui.Primary("Salvar alterações", "incident-save", delegate { if (SaveDetail()) { RefreshList(); ShowDetail(); } });
            save.HorizontalAlignment = HorizontalAlignment.Left;
            sp.Children.Add(save);

            foreach (var t in new[] { _title, _platform, _links, _description }) t.TextChanged += delegate { MarkDirty(); };
            _type.SelectionChanged += delegate { MarkDirty(); };
            _status.SelectionChanged += delegate { MarkDirty(); };
            _discovered.SelectedDateChanged += delegate { MarkDirty(); };
            return Ui.Scroll(sp);
        }

        private bool SaveDetail()
        {
            if (_selected == null || _title == null) return true;
            string title = _title.Text.Trim();
            string problem = Limits.ValidateTitle(title);
            if (problem != null)
            {
                // never truncate silently: tell the person and keep the text so they can shorten it
                MessageBox.Show(_main, problem, "Nome do caso", MessageBoxButton.OK, MessageBoxImage.Information);
                _title.Focus();
                return false;
            }
            var s = _selected;
            bool wasActive = s.IsActive;
            // snapshot so a failed save does not leave unsaved edits in the model (they would be persisted later)
            var old = new { s.Title, s.Platform, s.Type, s.Status, s.DiscoveredOn, s.Links, s.Description, s.UpdatedUtc };
            s.Title = title;
            s.Platform = _platform.Text.Trim();
            s.Type = Ui.Selected<IncidentType>(_type);
            s.Status = Ui.Selected<IncidentStatus>(_status);
            s.DiscoveredOn = _discovered.SelectedDate;
            s.Links = _links.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).Where(l => l.Length > 0).Distinct().ToList();
            s.Description = _description.Text;
            s.Touch();
            _dirty = false; // set before Save: Save raises Changed, which refreshes the page
            if (!_main.State.Save())
            {
                s.Title = old.Title; s.Platform = old.Platform; s.Type = old.Type; s.Status = old.Status;
                s.DiscoveredOn = old.DiscoveredOn; s.Links = old.Links; s.Description = old.Description; s.UpdatedUtc = old.UpdatedUtc;
                _dirty = true;
                return false;
            }
            int pending = Deadlines.PendingWithDate(s);
            if (wasActive && !s.IsActive && pending > 0)
                MessageBox.Show(_main, "Caso encerrado. " + (pending == 1 ? "O pedido ainda pendente deixa" : "Os " + pending + " pedidos ainda pendentes deixam") +
                    " de gerar alertas em Prazos.\n\nPara voltar a acompanhá-los, mude a situação do caso para Aberto ou Em andamento.",
                    "Caso encerrado", MessageBoxButton.OK, MessageBoxImage.Information);
            return true;
        }

        /// <summary>Sub-entity edits require the details form to be saved or discarded first.</summary>
        private bool BeforeSubEdit()
        {
            bool wasDirty = _dirty;
            if (!ResolveDirty()) return false;
            if (wasDirty) { RefreshList(); ShowDetail(); } // form now mirrors the model (saved or discarded)
            return true;
        }

        private FrameworkElement BuildRequestsTab(Incident inc)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 16, 12, 16) };
            var steps = RemovalChecklist.For(inc);
            if (steps.Count > 0) sp.Children.Add(BuildChecklist(inc, steps));
            sp.Children.Add(Ui.Muted("Registre cada pedido ou denúncia enviada, com protocolo e prazo. O Privora não envia pedidos: use os canais oficiais."));
            var lb = new ListBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, MaxHeight = 420 };
            AutomationProperties.SetName(lb, "Pedidos de remoção");
            AutomationProperties.SetAutomationId(lb, "request-list");
            foreach (var r in inc.Requests)
            {
                var row = new StackPanel();
                row.Children.Add(Ui.Strong(r.Channel));
                row.Children.Add(Ui.Muted(Labels.Of(r.Status) + " · Enviado: " + Labels.Date(r.SubmittedOn) + " · Prazo: " + Labels.Date(r.DueOn) + (r.Protocol.Length > 0 ? " · Protocolo: " + r.Protocol : "")));
                lb.Items.Add(Ui.ListItem(r.Channel + ", " + Labels.Of(r.Status), row, r));
            }
            if (inc.Requests.Count == 0) sp.Children.Add(Ui.Callout(Ui.Tone.Info, null, "Nenhum pedido registrado. Gere um texto em Mais > Modelos de texto ou adicione um pedido que você já enviou."));
            else sp.Children.Add(lb);
            sp.Children.Add(Ui.Row(
                Ui.Primary("Adicionar pedido", "request-add", delegate
                { if (!BeforeSubEdit()) return;
                    var d = new RequestDialog(null) { Owner = _main };
                    if (d.ShowDialog() == true) { inc.Requests.Add(d.Result); inc.Touch(); CommitSub(1); }
                }),
                Ui.Secondary("Editar selecionado", "request-edit", delegate
                { if (!BeforeSubEdit()) return;
                    var it = lb.SelectedItem as ListBoxItem;
                    if (it == null) { Hint("Selecione um pedido na lista."); return; }
                    var d = new RequestDialog((RemovalRequest)it.Tag) { Owner = _main };
                    if (d.ShowDialog() == true) { inc.Touch(); CommitSub(1); }
                }),
                Ui.DangerBtn("Remover selecionado", "request-remove", delegate
                { if (!BeforeSubEdit()) return;
                    var it = lb.SelectedItem as ListBoxItem;
                    if (it == null) { Hint("Selecione um pedido na lista."); return; }
                    if (Confirm("Remover este pedido do registro?")) { inc.Requests.Remove((RemovalRequest)it.Tag); inc.Touch(); CommitSub(1); }
                })));
            return Ui.Scroll(sp);
        }

        private FrameworkElement BuildTimelineTab(Incident inc)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 16, 12, 16) };
            sp.Children.Add(Ui.Muted("Registre comunicações, respostas, notificações recebidas e outros fatos, com data."));
            var lb = new ListBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, MaxHeight = 420 };
            AutomationProperties.SetName(lb, "Linha do tempo");
            foreach (var t in inc.Timeline.OrderByDescending(x => x.Date))
            {
                var row = new StackPanel();
                row.Children.Add(Ui.Strong(Labels.Date(t.Date) + " — " + Labels.Of(t.Kind)));
                row.Children.Add(new TextBlock { Text = t.Text, TextWrapping = TextWrapping.Wrap, Foreground = Theme.Text, FontSize = 13.5 });
                lb.Items.Add(Ui.ListItem(Labels.Date(t.Date) + ", " + Labels.Of(t.Kind) + ", " + t.Text, row, t));
            }
            if (inc.Timeline.Count == 0) sp.Children.Add(Ui.Callout(Ui.Tone.Info, null, "Nenhum registro ainda."));
            else sp.Children.Add(lb);
            sp.Children.Add(Ui.Row(
                Ui.Primary("Adicionar registro", "timeline-add", delegate
                { if (!BeforeSubEdit()) return;
                    var d = new TimelineDialog { Owner = _main };
                    if (d.ShowDialog() == true) { inc.Timeline.Add(d.Result); inc.Touch(); CommitSub(2); }
                }),
                Ui.DangerBtn("Remover selecionado", "timeline-remove", delegate
                { if (!BeforeSubEdit()) return;
                    var it = lb.SelectedItem as ListBoxItem;
                    if (it == null) { Hint("Selecione um registro na lista."); return; }
                    if (Confirm("Remover este registro da linha do tempo?")) { inc.Timeline.Remove((TimelineEntry)it.Tag); inc.Touch(); CommitSub(2); }
                })));
            return Ui.Scroll(sp);
        }

        private FrameworkElement BuildEvidenceTab(Incident inc)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 16, 12, 16) };
            sp.Children.Add(Ui.Callout(Ui.Tone.Info, "Evidências por referência",
                "O Privora não copia nem abre seus arquivos: registra nome, local, tamanho, data e o SHA-256 (uma impressão digital que muda se o arquivo for alterado). Guarde os originais em local seguro."));
            var lb = new ListBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, MaxHeight = 420 };
            AutomationProperties.SetName(lb, "Evidências registradas");
            foreach (var e in inc.Evidence)
            {
                var row = new StackPanel();
                row.Children.Add(Ui.Strong(e.FileName + " (" + Labels.Size(e.SizeBytes) + ")"));
                row.Children.Add(new TextBlock { Text = "SHA-256: " + e.Sha256, FontFamily = Theme.Mono, FontSize = 12, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap });
                row.Children.Add(Ui.Muted("Registrado em " + Labels.LocalDateTime(e.RegisteredUtc) + " · " + e.FullPath + (e.Note.Length > 0 ? " · " + e.Note : "")));
                lb.Items.Add(Ui.ListItem(e.FileName, row, e));
            }
            if (inc.Evidence.Count == 0) sp.Children.Add(Ui.Muted("Nenhuma evidência registrada."));
            else sp.Children.Add(lb);
            sp.Children.Add(Ui.Row(
                Ui.Primary("Registrar arquivo…", "evidence-add", delegate
                { if (!BeforeSubEdit()) return;
                    var ofd = new OpenFileDialog { Title = "Escolha o arquivo de evidência", CheckFileExists = true, Multiselect = true };
                    if (ofd.ShowDialog(_main) != true) return;
                    int added = 0;
                    foreach (var f in ofd.FileNames)
                    {
                        try { inc.Evidence.Add(EvidenceService.Register(f, "")); added++; }
                        catch (Exception ex) { SafeLog.Error("evidence.add", ex); MessageBox.Show(_main, "Não foi possível ler: " + Path.GetFileName(f), "Privora", MessageBoxButton.OK, MessageBoxImage.Warning); }
                    }
                    if (added > 0) { inc.Touch(); CommitSub(3); }
                }),
                Ui.Secondary("Verificar integridade", "evidence-verify", delegate
                {
                    if (inc.Evidence.Count == 0) { Hint("Nenhuma evidência registrada."); return; }
                    var lines = new List<string>();
                    foreach (var e in inc.Evidence)
                    {
                        var v = EvidenceService.Verify(e);
                        string s = v == EvidenceService.VerifyResult.Matches ? "inalterado" : v == EvidenceService.VerifyResult.Changed ? "ALTERADO desde o registro" : v == EvidenceService.VerifyResult.Missing ? "não encontrado no local registrado" : "não foi possível ler";
                        lines.Add("• " + e.FileName + ": " + s);
                    }
                    MessageBox.Show(_main, string.Join("\n", lines), "Verificação de integridade", MessageBoxButton.OK, MessageBoxImage.Information);
                }),
                Ui.Secondary("Mostrar na pasta", "evidence-show", delegate
                {
                    var it = lb.SelectedItem as ListBoxItem;
                    if (it == null) { Hint("Selecione uma evidência na lista."); return; }
                    Program.ShowInFolder(((EvidenceRef)it.Tag).FullPath);
                }),
                Ui.DangerBtn("Remover registro", "evidence-remove", delegate
                { if (!BeforeSubEdit()) return;
                    var it = lb.SelectedItem as ListBoxItem;
                    if (it == null) { Hint("Selecione uma evidência na lista."); return; }
                    if (Confirm("Remover este registro? O arquivo original não será apagado.")) { inc.Evidence.Remove((EvidenceRef)it.Tag); inc.Touch(); CommitSub(3); }
                })));
            return Ui.Scroll(sp);
        }

        /// <summary>Etapa 5: guided removal for intimate-image cases. Opens official sites only after a click and a confirmation.</summary>
        private FrameworkElement BuildChecklist(Incident inc, List<ChecklistStep> steps)
        {
            var box = new StackPanel { Margin = new Thickness(0, 0, 0, 16), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };
            int done = steps.Count(st => RemovalChecklist.IsDone(inc, st));
            var h = Ui.H2("Checklist de remoção: " + done + " de " + steps.Count + " passos registrados");
            AutomationProperties.SetAutomationId(h, "checklist-progress");
            box.Children.Add(h);
            box.Children.Add(Ui.Muted("Faça na ordem que preferir. O Privora não envia nada: ele abre o site oficial depois do seu clique ou mostra o modelo de texto. Ao enviar, registre o pedido para acompanhar o prazo. Nenhum canal garante a remoção."));
            int n = 0;
            foreach (var st in steps)
            {
                var step = st;
                n++;
                bool isDone = RemovalChecklist.IsDone(inc, step);
                var card = new StackPanel();
                card.Children.Add(Ui.Strong(n + ". " + step.Title));
                card.Children.Add(Ui.Muted(step.What));
                card.Children.Add(Ui.Muted(step.LinkNote));
                var state = new TextBlock { Text = isDone ? "Registrado em Pedidos de remoção." : "Ainda não registrado.", FontSize = 13, Foreground = isDone ? Theme.Success : Theme.Muted, TextWrapping = TextWrapping.Wrap };
                AutomationProperties.SetAutomationId(state, "checklist-state-" + step.Id);
                card.Children.Add(state);
                var buttons = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
                if (step.Url != null)
                {
                    var open = Ui.Secondary("Abrir site oficial (" + ResourceCatalog.Host(step.Url) + ")", "checklist-open-" + step.Id, delegate { Program.OpenOfficialSite(_main, step.Url, step.SiteName); });
                    AutomationProperties.SetName(open, "Abrir site oficial: " + step.SiteName);
                    open.Margin = new Thickness(0, 0, 8, 4);
                    buttons.Children.Add(open);
                }
                if (step.TemplateId != null)
                {
                    var tpl = Ui.Secondary("Abrir modelos de texto", "checklist-template-" + step.Id, delegate { _main.Navigate("templates"); });
                    tpl.Margin = new Thickness(0, 0, 8, 4);
                    buttons.Children.Add(tpl);
                }
                if (!isDone)
                {
                    var reg = Ui.Secondary("Registrar como pedido…", "checklist-register-" + step.Id, delegate
                    { if (!BeforeSubEdit()) return;
                        var d = new RequestDialog(RemovalChecklist.NewRequest(step), true) { Owner = _main };
                        if (d.ShowDialog() == true) { inc.Requests.Add(d.Result); inc.Touch(); CommitSub(1); }
                    });
                    AutomationProperties.SetName(reg, "Registrar como pedido: " + step.Title);
                    reg.Margin = new Thickness(0, 0, 8, 4);
                    buttons.Children.Add(reg);
                }
                card.Children.Add(buttons);
                var c = Ui.Card(card);
                c.Margin = new Thickness(0, 8, 0, 0);
                box.Children.Add(c);
            }
            var legal = Ui.Muted(RemovalChecklist.LegalNote);
            legal.Margin = new Thickness(0, 8, 0, 0);
            box.Children.Add(legal);
            return box;
        }

        /// <summary>ADR-0014: addresses imported from the helper, kept apart until the person opens and checks each one.</summary>
        private FrameworkElement BuildUncheckedLinks(Incident inc)
        {
            var box = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            var head = Ui.Callout(Ui.Tone.Warn, "A conferir: " + inc.UncheckedLinks.Count + " endereço(s) importado(s) do auxiliar",
                "São resultados de busca de terceiros. O Privora não abre esses endereços. Abra cada um no navegador e, se mostrar o conteúdo, marque como conferido: só então ele passa para os endereços do caso e para os modelos de pedido.");
            AutomationProperties.SetAutomationId(head, "incident-unchecked-note");
            box.Children.Add(head);
            var lb = new ListBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, MaxHeight = 240 };
            AutomationProperties.SetName(lb, "Endereços a conferir");
            AutomationProperties.SetAutomationId(lb, "incident-unchecked-list");
            foreach (var u in inc.UncheckedLinks)
                lb.Items.Add(Ui.ListItem(u, new TextBlock { Text = u, FontFamily = Theme.Mono, FontSize = 12.5, Foreground = Theme.Text, TextWrapping = TextWrapping.Wrap }, u));
            box.Children.Add(lb);
            box.Children.Add(Ui.Row(
                Ui.Secondary("Conferi: abri e vi o conteúdo", "incident-unchecked-ok", delegate
                { if (!BeforeSubEdit()) return;
                    var it = lb.SelectedItem as ListBoxItem;
                    if (it == null) { Hint("Selecione um endereço na lista."); return; }
                    if (!Confirm("Você abriu este endereço e viu o conteúdo?\n\n" + (string)it.Tag + "\n\nEle passa para os endereços do caso e pode entrar nos modelos de pedido.")) return;
                    ResultBridge.MarkChecked(inc, (string)it.Tag); CommitSub(0);
                }),
                Ui.DangerBtn("Remover da lista", "incident-unchecked-remove", delegate
                { if (!BeforeSubEdit()) return;
                    var it = lb.SelectedItem as ListBoxItem;
                    if (it == null) { Hint("Selecione um endereço na lista."); return; }
                    ResultBridge.RemoveUnchecked(inc, (string)it.Tag); CommitSub(0);
                })));
            return box;
        }

        /// <summary>ADR-0014: takes the helper's hand-off; nothing is marked by default; "Cancelar" keeps it for later.</summary>
        private void ImportBridge()
        {
            if (!BeforeSubEdit()) return;
            var inc = _selected;
            string dir = _main.State.Store.DataDir;
            if (inc == null) { Hint("Abra ou crie o caso que vai receber os endereços e use Importar do auxiliar."); return; }
            BridgeReadResult r;
            try { r = ResultBridge.Read(dir, DateTime.UtcNow); }
            catch (Exception ex) { SafeLog.Error("bridge.read", ex); r = null; }
            UpdateBridgeHint();
            if (r == null || r.State == BridgeReadState.Invalid)
            { MessageBox.Show(_main, "Os endereços do auxiliar não puderam ser lidos e foram descartados. Nada foi importado. No auxiliar, use Levar ao Privora de novo.", "Importar do auxiliar", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            if (r.State == BridgeReadState.None)
            { MessageBox.Show(_main, "Não há endereços para importar. No auxiliar Buscar na internet, use Levar ao Privora depois de uma busca.", "Importar do auxiliar", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            if (r.State == BridgeReadState.Expired)
            { MessageBox.Show(_main, "Os endereços do auxiliar passaram de 24 horas e foram apagados. Nada foi importado.", "Importar do auxiliar", MessageBoxButton.OK, MessageBoxImage.Information); return; }

            var dlg = new BridgeImportDialog(r, inc.Title) { Owner = _main };
            if (dlg.ShowDialog() == true)
            {
                int n = ResultBridge.Apply(inc, dlg.Chosen, DateTime.Today);
                if (n > 0) CommitSub(0);
                MessageBox.Show(_main, n > 0 ? n + " endereço(s) entraram como \"a conferir\" em Detalhes. Os não marcados foram descartados." : "Esses endereços já estavam no caso. Nada novo foi importado.",
                    "Importar do auxiliar", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else if (!dlg.Discarded)
            {
                try { ResultBridge.Write(dir, r.Items, r.CreatedUtc); } // "Cancelar": kept for later, the 24 hours still count from the search
                catch (Exception ex) { SafeLog.Error("bridge.keep", ex); }
            }
            UpdateBridgeHint();
        }

        /// <summary>Saves sub-entity changes (the details form is clean here, see BeforeSubEdit).</summary>
        private void CommitSub(int tab)
        {
            _tabIndex = tab;
            _main.State.Save(); // on success, Changed refreshes the page; on failure data stays in memory and the user was told
            RefreshList();
            ShowDetail();
        }

        /// <summary>HTML for a lawyer (Dossier.Html). The file name never uses the case title; nothing typed in the dialog is stored.</summary>
        private void ExportDossier()
        {
            if (!ResolveDirty()) return;
            var inc = _selected;
            if (inc == null) return;
            var dlg = new DossierDialog { Owner = _main };
            if (dlg.ShowDialog() != true) return;
            string name = "dossie-caso-" + DateTime.Now.ToString("yyyyMMdd") + ".html";
            string path;
            if (Program.TestExportDir != null) path = Path.Combine(Program.TestExportDir, name);
            else
            {
                var sfd = new SaveFileDialog { Title = "Salvar dossiê para advogado", Filter = "Dossiê HTML (imprimível em PDF)|*.html", FileName = name, AddExtension = true, OverwritePrompt = true };
                if (sfd.ShowDialog(_main) != true) return;
                path = sfd.FileName;
            }
            var ok = MessageBox.Show(_main, "O dossiê será salvo SEM criptografia em:\n" + path + "\n\nEle traz o relato, os endereços e as provas registradas, sem imagens. Guarde-o em local seguro e apague-o quando não precisar mais. Continuar?",
                "Exportar dossiê", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (ok != MessageBoxResult.Yes) return;
            try
            {
                var integrity = Dossier.VerifyAll(inc, EvidenceService.Verify);
                ReportExporter.WriteFile(path, Dossier.Html(inc, dlg.Result, DateTime.Now, integrity));
                MessageBox.Show(_main, "Dossiê salvo. Para PDF, abra no navegador e use Imprimir > Salvar como PDF.", "Dossiê salvo", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                SafeLog.Error("dossier", ex);
                MessageBox.Show(_main, "Não foi possível salvar o dossiê. Escolha outra pasta e tente de novo.", "Privora", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void Export()
        {
            if (!ResolveDirty()) return;
            var inc = _selected;
            var sfd = new SaveFileDialog
            {
                Title = "Exportar relatório do caso",
                Filter = "Relatório HTML (imprimível em PDF)|*.html|Dados estruturados JSON|*.json",
                FileName = "relatorio-caso-" + DateTime.Now.ToString("yyyyMMdd") + ".html",
                AddExtension = true, OverwritePrompt = true
            };
            if (sfd.ShowDialog(_main) != true) return;
            var ok = MessageBox.Show(_main, "O relatório será salvo SEM criptografia em:\n" + sfd.FileName + "\n\nGuarde-o em local seguro e apague-o quando não precisar mais. Continuar?",
                "Exportar relatório", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.Yes);
            if (ok != MessageBoxResult.Yes) return;
            try
            {
                string content = sfd.FilterIndex == 2 ? ReportExporter.Json(inc) : ReportExporter.Html(inc, DateTime.Now);
                ReportExporter.WriteFile(sfd.FileName, content);
                MessageBox.Show(_main, "Relatório salvo.", "Privora", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                SafeLog.Error("export", ex);
                MessageBox.Show(_main, "Não foi possível salvar o relatório nesse local. Escolha outra pasta.", "Privora", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void Delete()
        {
            var inc = _selected;
            var r = MessageBox.Show(_main, "Excluir de vez o caso \"" + inc.Title + "\" com todos os pedidos, registros e referências de evidência?\n\nSeus arquivos originais não serão apagados. Isto não pode ser desfeito.",
                "Excluir caso", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (r != MessageBoxResult.Yes) return;
            int index = _main.State.Data.Incidents.IndexOf(inc);
            _main.State.Data.Incidents.Remove(inc);
            _dirty = false;
            if (!_main.State.Save())
            {
                _main.State.Data.Incidents.Insert(Math.Max(0, index), inc); // keep screen consistent with disk
                RefreshList();
                return;
            }
            _selected = null;
            RefreshList();
            ShowDetail();
        }

        private bool Confirm(string msg)
        {
            return MessageBox.Show(_main, msg, "Confirmar", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        private void Hint(string msg) { MessageBox.Show(_main, msg, "Privora", MessageBoxButton.OK, MessageBoxImage.Information); }
    }
}
