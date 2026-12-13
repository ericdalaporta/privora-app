using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Microsoft.Win32;
using Privora.Core;
using Privora.Core.Imaging;

namespace Privora.App
{
    /// <summary>
    /// A thumbnail that starts blurred and is blurred again whenever the person leaves the screen (ADR-0008). The
    /// picture is decoded small and kept only in memory.
    /// </summary>
    internal sealed class BlurredThumb
    {
        private readonly Image _img;
        private readonly Button _toggle;
        private readonly string _label;
        public readonly FrameworkElement View;
        public bool Revealed { get; private set; }
        /// <summary>Elements that may reveal the content (file name, path): visible only while the picture is shown.</summary>
        private readonly List<UIElement> _companions = new List<UIElement>();

        public BlurredThumb(string path, string label, string id, int height)
        {
            _label = label;
            _img = new Image { Height = height, MaxWidth = height * 1.6, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
            AutomationProperties.SetName(_img, label);
            SearchUi.LoadThumbAsync(_img, path, height);
            var frame = new Border { Height = height + 4, Width = height * 1.6 + 4, Background = Theme.Page, BorderBrush = Theme.Border, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6), Child = _img, ClipToBounds = true };
            _toggle = Ui.Quiet("Mostrar foto", id, delegate { if (Revealed) Blur(); else Reveal(); });
            _toggle.FontSize = 12.5;
            _toggle.HorizontalAlignment = HorizontalAlignment.Left;
            var sp = new StackPanel { Margin = new Thickness(0, 0, 18, 0) };
            sp.Children.Add(frame);
            sp.Children.Add(_toggle);
            View = sp;
            Blur();
        }

        public void Blur()
        {
            Revealed = false;
            _img.Effect = new BlurEffect { Radius = 40, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Performance };
            _toggle.Content = "Mostrar foto";
            AutomationProperties.SetName(_toggle, "Mostrar " + _label);
            AutomationProperties.SetItemStatus(_img, "desfocada");
            foreach (var c in _companions) c.Visibility = Visibility.Collapsed;
        }

        private void Reveal()
        {
            Revealed = true;
            _img.Effect = null;
            _toggle.Content = "Desfocar";
            AutomationProperties.SetName(_toggle, "Desfocar " + _label);
            AutomationProperties.SetItemStatus(_img, "visível");
            foreach (var c in _companions) c.Visibility = Visibility.Visible;
        }

        public void AddCompanion(UIElement e) { _companions.Add(e); e.Visibility = Revealed ? Visibility.Visible : Visibility.Collapsed; }
    }

    /// <summary>
    /// "Foto íntima": Phase A protection flow inside "Buscar por imagem" (ADR-0008, ADR-0013). Age first; minors and
    /// "not sure" only see official channels. Previews are blurred. Copies are searched only in folders the person
    /// picks, each one is confirmed ("é esta foto?"), and nothing is saved until "Criar caso". Nothing leaves the computer.
    /// </summary>
    internal sealed class IntimatePanel
    {
        private sealed class HitUi
        {
            public ProtectionCandidate Candidate;
            public MatchRecord Record;     // set only after "Sim, é esta foto"
            public TextBlock State;
            public StackPanel UrlArea, UrlList;
            public TextBox UrlBox;
            public CheckBox Checked;
            public Button Yes;
            public bool Decided;           // "Sim" or "Não" answered
        }

        private readonly MainWindow _main;
        private readonly StackPanel _root = new StackPanel { Margin = new Thickness(0, 20, 12, 32) };
        private readonly RadioButton _adult = new RadioButton { Content = "18 anos ou mais", GroupName = "intimate-age", Margin = new Thickness(0, 0, 18, 6) };
        private readonly RadioButton _minor = new RadioButton { Content = "Menos de 18", GroupName = "intimate-age", Margin = new Thickness(0, 0, 18, 6) };
        private readonly RadioButton _unsure = new RadioButton { Content = "Não tenho certeza", GroupName = "intimate-age", Margin = new Thickness(0, 0, 18, 6) };
        private readonly StackPanel _minorHelp = new StackPanel { Visibility = Visibility.Collapsed };
        private readonly StackPanel _flow = new StackPanel { Visibility = Visibility.Collapsed, IsEnabled = false };
        private readonly TextBox _name = Ui.Input("intimate-name", "");
        private readonly TextBox _username = Ui.Input("intimate-username", "");
        private readonly TextBox _profile = Ui.Input("intimate-profile", "");
        private readonly TextBox _refPath = Ui.Input("intimate-ref-path", "");
        private readonly StackPanel _refList = new StackPanel();
        private readonly TextBox _folder = Ui.Input("intimate-folder", "");
        private readonly CheckBox _recursive = new CheckBox { Content = "Incluir subpastas", IsChecked = true };
        private readonly CheckBox _strict = new CheckBox { Content = "Modo rigoroso: menos resultados, menos alarmes falsos" };
        private readonly ProgressBar _progress = new ProgressBar { Height = 8, Minimum = 0, Maximum = 100, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 10, 0, 4) };
        private readonly TextBlock _ageStatus = new TextBlock { FontSize = 13.5, TextWrapping = TextWrapping.Wrap, Foreground = Theme.Text };
        private readonly TextBlock _status = new TextBlock { FontSize = 13.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4), Foreground = Theme.Text };
        private readonly StackPanel _results = new StackPanel();
        private readonly Button _start, _cancel, _create;
        private readonly List<string> _refs = new List<string>();
        private readonly Dictionary<string, int> _refNumber = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); // stable labels
        private int _refSeq;
        private List<string> _searchRefs = new List<string>(); // references as passed to the last search
        private bool _suppressAge;
        private readonly List<BlurredThumb> _thumbs = new List<BlurredThumb>();     // reference previews
        private readonly List<BlurredThumb> _hitThumbs = new List<BlurredThumb>();  // previews of possible copies
        private readonly List<HitUi> _hits = new List<HitUi>();
        private CancellationTokenSource _cts;

        public IntimatePanel(MainWindow main)
        {
            _main = main;
            AutomationProperties.SetAutomationId(_adult, "intimate-age-adult");
            AutomationProperties.SetAutomationId(_minor, "intimate-age-minor");
            AutomationProperties.SetAutomationId(_unsure, "intimate-age-unsure");
            AutomationProperties.SetAutomationId(_minorHelp, "intimate-minor-help");
            AutomationProperties.SetAutomationId(_flow, "intimate-flow");
            AutomationProperties.SetAutomationId(_status, "intimate-status");
            AutomationProperties.SetAutomationId(_ageStatus, "intimate-age-status");
            AutomationProperties.SetLiveSetting(_ageStatus, AutomationLiveSetting.Assertive);
            AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
            AutomationProperties.SetAutomationId(_recursive, "intimate-recursive");
            AutomationProperties.SetAutomationId(_strict, "intimate-strict");
            foreach (var r in new[] { _adult, _minor, _unsure }) { r.Checked += delegate { AgeChanged(); }; }

            _root.Children.Add(Ui.Callout(Ui.Tone.Accent, "Só neste computador",
                "Nada é enviado e nada fica salvo até você clicar em Criar caso. As prévias aparecem desfocadas e voltam a desfocar quando você sai desta tela. O Privora não reconhece pessoas: ele compara imagens."));
            _root.Children.Add(Ui.Callout(Ui.Tone.Info, "Onde esta busca procura", CoverageNotice.AdultSitesLocal));

            var ages = new WrapPanel();
            ages.Children.Add(_adult); ages.Children.Add(_minor); ages.Children.Add(_unsure);
            var ageGroup = new GroupBox { Header = "Idade de quem aparece na foto", Content = ages, Padding = new Thickness(8, 6, 8, 2), Margin = new Thickness(0, 0, 0, 6), Foreground = Theme.Text, BorderBrush = Theme.Border };
            AutomationProperties.SetName(ageGroup, "Idade de quem aparece na foto quando ela foi feita");
            _root.Children.Add(Ui.Step(1, "Quantos anos tinha quem aparece na foto quando ela foi feita?", Ui.Stack(ageGroup, _ageStatus, _minorHelp)));
            BuildMinorHelp();

            // step 2: who the case protects and the reference pictures
            var addRef = Ui.Secondary("Adicionar", "intimate-ref-add", delegate { AddReference(_refPath.Text.Trim().Trim('"')); });
            AutomationProperties.SetName(addRef, "Adicionar foto de referência pelo caminho");
            var pickRef = Ui.Secondary("Escolher fotos…", "intimate-ref-pick", delegate { PickReferences(); });
            AutomationProperties.SetName(pickRef, "Escolher fotos de referência");
            var refRow = LabeledRow("_Caminho de uma foto de referência", _refPath, addRef, pickRef);
            _flow.Children.Add(Ui.Step(2, "Para quem é o caso", Ui.Stack(
                Ui.Field("_Nome para identificar o caso", _name, "Pode ser o nome artístico. Fica só neste computador e nunca é pesquisado."),
                Ui.Field("_Usuário (opcional)", _username, null),
                Ui.Field("_Link do perfil (opcional)", _profile, null),
                Ui.Muted("Fotos de referência: suas próprias fotos, que o Privora usa para comparar. Elas não são copiadas."),
                refRow, _refList)));

            // step 3: local folder search
            var browse = Ui.Secondary("Procurar…", "intimate-folder-browse", delegate { PickFolder(); });
            AutomationProperties.SetName(browse, "Procurar pasta");
            var folderRow = LabeledRow("Pa_sta onde procurar cópias", _folder, browse);
            _start = Ui.Primary("Procurar cópias", "intimate-start", delegate { Start(); });
            _cancel = Ui.Secondary("Cancelar", "intimate-cancel", delegate { if (_cts != null) { _cts.Cancel(); SearchUi.Announce(_status, "Cancelando…"); } });
            _cancel.IsEnabled = false;
            _flow.Children.Add(Ui.Step(3, "Procure cópias nas suas pastas", Ui.Stack(
                Ui.Muted("Por exemplo, a pasta de downloads ou a de um aparelho copiado para o computador."),
                folderRow, _recursive, _strict, Ui.Row(_start, _cancel), _progress, _status, _results)));

            // step 4: create the case, then ask for removal on the official channels
            _create = Ui.Primary("Criar caso", "intimate-create", delegate { CreateCase(); });
            _create.HorizontalAlignment = HorizontalAlignment.Left;
            var removal = new StackPanel();
            foreach (var e in ResourceCatalog.IntimateRemovalChannels())
            {
                var entry = e;
                removal.Children.Add(OfficialSite(entry, "intimate-open-" + entry.Id));
                removal.Children.Add(Ui.Muted(entry.Description));
            }
            _flow.Children.Add(Ui.Step(4, "Crie o caso e peça a remoção", Ui.Stack(
                Ui.Muted("O caso guarda só o que você confirmou: nome do caso, referências das fotos (nome, local, tamanho e SHA-256) e os endereços que você informou. O título nunca usa o nome dos arquivos."),
                _create,
                Ui.Muted("Pedidos de remoção: o Privora só abre o site oficial depois do seu clique e da sua confirmação. Não anexe a imagem íntima em denúncias: o endereço exato costuma bastar para identificar o material."),
                removal)));
            _root.Children.Add(_flow);
        }

        public FrameworkElement View { get { return _root; } }

        private void BuildMinorHelp()
        {
            _minorHelp.Children.Add(Ui.Callout(Ui.Tone.Danger, "Use os canais oficiais",
                "Se quem aparece tinha menos de 18 anos, ou se você não tem certeza, o Privora não analisa a imagem. Estes serviços oficiais podem ajudar a remover e denunciar:"));
            foreach (var e in ResourceCatalog.MinorChannels())
            {
                var entry = e;
                _minorHelp.Children.Add(OfficialSite(entry, "intimate-minor-" + entry.Id));
            }
            _minorHelp.Children.Add(Ui.Muted("Em perigo agora? Ligue 190."));
        }

        /// <summary>Label above (targets the box), text box filling the row, buttons on the right in reading order.</summary>
        private static FrameworkElement LabeledRow(string label, TextBox box, params Button[] buttons)
        {
            var field = (StackPanel)Ui.Field(label, box, null);
            field.Children.Remove(box);
            var dp = new DockPanel();
            foreach (var b in buttons.Reverse()) { b.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(b, Dock.Right); dp.Children.Add(b); }
            dp.Children.Add(box);
            field.Children.Add(dp);
            field.Margin = new Thickness(0, 6, 0, 6);
            return field;
        }

        /// <summary>Service name as wrapping text, then a short button; the site opens only after the click and a confirmation.</summary>
        private FrameworkElement OfficialSite(ResourceEntry entry, string id)
        {
            var b = Ui.Secondary("Abrir site oficial (" + ResourceCatalog.Host(entry.Url) + ")", id, delegate { Program.OpenOfficialSite(_main, entry.Url, entry.Name); });
            AutomationProperties.SetName(b, "Abrir site oficial: " + entry.Name);
            b.HorizontalAlignment = HorizontalAlignment.Left;
            b.Margin = new Thickness(0, 2, 0, 6);
            var name = Ui.Strong(entry.Name);
            name.TextWrapping = TextWrapping.Wrap;
            name.Margin = new Thickness(0, 6, 0, 0);
            return Ui.Stack(name, b);
        }

        private bool HasDraft() { return _refs.Count > 0 || _hits.Count > 0 || _name.Text.Trim().Length > 0; }

        private void AgeChanged()
        {
            if (_suppressAge) return;
            bool adult = _adult.IsChecked == true;
            if (!adult && HasDraft())
            {
                // an arrow key on the options must not silently discard work
                var r = MessageBox.Show(_main, "Com essa resposta, o Privora não analisa a imagem, e as fotos e confirmações desta tela serão descartadas. Continuar?",
                    "Foto íntima", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                if (r != MessageBoxResult.Yes) { _suppressAge = true; _adult.IsChecked = true; _suppressAge = false; _adult.Focus(); return; }
            }
            if (!adult) ClearAll(); // minors: nothing picked stays in memory
            _flow.Visibility = adult ? Visibility.Visible : Visibility.Collapsed;
            _flow.IsEnabled = adult; // hidden and disabled: not reachable by keyboard or assistive technology either
            _minorHelp.Visibility = adult ? Visibility.Collapsed : Visibility.Visible;
            SearchUi.Announce(_ageStatus, adult ? "Continue nos passos abaixo. Nada sai deste computador."
                : "O Privora não analisa a imagem. Use os canais oficiais abaixo.");
        }

        /// <summary>Blurs every preview; called when the person leaves the screen or the tab, or the window loses focus.</summary>
        public void BlurAll() { foreach (var t in _thumbs.Concat(_hitThumbs)) t.Blur(); }

        public bool CanLeave()
        {
            if (_cts == null) { BlurAll(); return true; }
            var r = MessageBox.Show(_main, "A busca de cópias ainda está em andamento. Cancelar e sair?", "Foto íntima", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (r != MessageBoxResult.Yes) return false;
            _cts.Cancel();
            BlurAll();
            return true;
        }

        private void ClearAll()
        {
            if (_cts != null) _cts.Cancel();
            _refs.Clear(); _refNumber.Clear(); _searchRefs.Clear(); _refList.Children.Clear(); _thumbs.Clear(); _hitThumbs.Clear(); _hits.Clear(); _results.Children.Clear();
            _name.Text = ""; _username.Text = ""; _profile.Text = ""; _refPath.Text = ""; _folder.Text = ""; _status.Text = "";
        }

        private void PickReferences()
        {
            var ofd = new OpenFileDialog { Title = "Escolha suas fotos de referência", Filter = "Imagens|" + string.Join(";", ImageLoader.Extensions.Select(x => "*" + x)), CheckFileExists = true, Multiselect = true };
            if (ofd.ShowDialog(_main) != true) return;
            foreach (var f in ofd.FileNames) AddReference(f);
        }

        private void AddReference(string path)
        {
            if (path.Length == 0) return;
            string problem = ProtectionDraft.ReferenceProblem(path);
            if (problem != null) { MessageBox.Show(_main, problem, "Foto de referência", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            string full = Path.GetFullPath(path);
            if (_refs.Any(r => string.Equals(r, full, StringComparison.OrdinalIgnoreCase))) return;
            _refs.Add(full);
            _refPath.Text = "";
            int n = ++_refSeq; // never reused: labels and ids stay unique after a removal
            _refNumber[full] = n;
            var thumb = new BlurredThumb(full, "foto de referência " + n, "intimate-ref-reveal-" + n, 96);
            _thumbs.Add(thumb);
            var dp = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            DockPanel.SetDock(thumb.View, Dock.Left);
            dp.Children.Add(thumb.View);
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(Ui.Strong("Foto de referência " + n));
            var fileName = Ui.Muted(Path.GetFileName(full));
            info.Children.Add(fileName);
            thumb.AddCompanion(fileName); // the file name may itself be revealing: shown only with the picture
            var remove = Ui.Quiet("Remover", "intimate-ref-remove-" + n, null);
            remove.HorizontalAlignment = HorizontalAlignment.Left;
            remove.Click += delegate
            {
                _refs.Remove(full); _refNumber.Remove(full); _thumbs.Remove(thumb); _refList.Children.Remove(dp);
                _refPath.Focus(); // the removed row had the focus
                SearchUi.Announce(_status, "Foto de referência removida.");
            };
            AutomationProperties.SetName(remove, "Remover foto de referência " + n);
            info.Children.Add(remove);
            dp.Children.Add(info);
            AutomationProperties.SetAutomationId(dp, "intimate-ref-" + n);
            _refList.Children.Add(dp);
            SearchUi.Announce(_status, "Foto de referência " + n + " adicionada. A prévia está desfocada.");
        }

        private void PickFolder()
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Escolha a pasta onde procurar cópias", ShowNewFolderButton = false })
            {
                if (_folder.Text.Length > 0 && Directory.Exists(_folder.Text)) d.SelectedPath = _folder.Text;
                if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) _folder.Text = d.SelectedPath;
            }
        }

        private async void Start()
        {
            if (_adult.IsChecked != true || _cts != null) return;
            string folder = _folder.Text.Trim().Trim('"');
            if (_refs.Count == 0) { MessageBox.Show(_main, "Adicione pelo menos uma foto de referência sua.", "Foto íntima", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            if (folder.Length == 0 || !Directory.Exists(folder)) { MessageBox.Show(_main, "Escolha uma pasta que exista neste computador.", "Foto íntima", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            var refs = _refs.ToList();
            bool recursive = _recursive.IsChecked == true, strict = _strict.IsChecked == true;
            _results.Children.Clear(); _hits.Clear(); _hitThumbs.Clear();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            _searchRefs = refs;
            _start.IsEnabled = false; _cancel.IsEnabled = true;
            _cancel.Focus(); // the focused button was just disabled
            _progress.Visibility = Visibility.Visible; _progress.Value = 0;
            SearchUi.Announce(_status, "Procurando cópias na pasta…");
            var progress = new Progress<int[]>(p => { _progress.Value = p[1] == 0 ? 100 : 100.0 * p[0] / p[1]; _status.Text = "Analisando… " + (int)_progress.Value + "%"; });
            var started = DateTime.UtcNow;
            try
            {
                bool truncated = false;
                ProtectionReport rep = await Task.Run(() =>
                {
                    var files = ImageComparer.ListImages(folder, new CompareOptions { Recursive = recursive }, out truncated);
                    return ProtectionService.Search(refs, files, strict, ct, progress);
                }, ct);
                ShowReport(rep, truncated, DateTime.UtcNow - started);
            }
            catch (OperationCanceledException) { SearchUi.Announce(_status, "Busca cancelada. Nada foi guardado."); }
            catch (Exception ex) { SafeLog.Error("intimate.search", ex); SearchUi.Announce(_status, "Não foi possível terminar a busca. Confira se a pasta continua acessível e tente de novo."); }
            finally
            {
                _cts.Dispose(); _cts = null;
                _start.IsEnabled = true; _cancel.IsEnabled = false;
                _progress.Visibility = Visibility.Collapsed;
                if (_hits.Count > 0) _hits[0].Yes.Focus(); else _start.Focus();
            }
        }

        private void ShowReport(ProtectionReport r, bool truncated, TimeSpan elapsed)
        {
            int n = r.FilesScanned;
            string summary = n + (n == 1 ? " imagem analisada" : " imagens analisadas") + " em " + elapsed.TotalSeconds.ToString("F1") + " s. " +
                (r.Candidates.Count == 0 ? "Nenhuma cópia encontrada nesta pasta." :
                 r.Candidates.Count + (r.Candidates.Count == 1 ? " possível cópia" : " possíveis cópias") + ": confira cada uma.") +
                (r.Undecided.Count > 0 ? " " + r.Undecided.Count + " sem informação suficiente para decidir." : "") +
                (r.Failures.Count > 0 ? " " + r.Failures.Count + " arquivo(s) não puderam ser lidos." : "") +
                (truncated ? " Limite de 5.000 arquivos atingido: escolha uma pasta menor." : "");
            SearchUi.Announce(_status, summary);
            if (r.Candidates.Count == 0)
            {
                _results.Children.Add(Ui.Callout(Ui.Tone.Info, "Nenhuma cópia nesta pasta",
                    "Isso vale só para os arquivos desta pasta. Não quer dizer que a foto não exista em sites ou em outros aparelhos."));
                return;
            }
            _results.Children.Add(Ui.H2("É esta foto?"));
            _results.Children.Add(Ui.Muted("Só entram no caso as que você confirmar. As prévias estão desfocadas: mostre só se precisar conferir."));
            int shown = 0;
            foreach (var c in r.Candidates)
            {
                if (++shown > 200) { _results.Children.Add(Ui.Muted("Mostrando as primeiras 200 possíveis cópias.")); break; }
                _results.Children.Add(HitCard(c, shown));
            }
            var caveat = Ui.Muted(VerdictText.Caveat + " Versão da análise: " + r.AlgorithmVersion + ".");
            caveat.Margin = new Thickness(0, 8, 0, 8);
            _results.Children.Add(caveat);
        }

        private Border HitCard(ProtectionCandidate c, int n)
        {
            var h = c.Hit; var v = h.Verdict;
            string name = Path.GetFileName(h.Image.Path);
            var ui = new HitUi { Candidate = c };
            var thumb = new BlurredThumb(h.Image.Path, "possível cópia " + n, "intimate-hit-reveal-" + n, 96);
            _hitThumbs.Add(thumb);
            var dp = new DockPanel();
            DockPanel.SetDock(thumb.View, Dock.Left);
            dp.Children.Add(thumb.View);
            var sp = new StackPanel();
            string title = VerdictText.Title(v.State) + (v.NeedsReview ? " — confira" : "");
            sp.Children.Add(new TextBlock { Text = title, FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = VerdictText.Level(v.State) == 0 ? Theme.Success : Theme.Warn, TextWrapping = TextWrapping.Wrap });
            var fileName = new TextBlock { Text = name, FontSize = 13, Foreground = Theme.Text, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = h.Image.Path };
            sp.Children.Add(fileName);
            thumb.AddCompanion(fileName); // name and path only while the picture is shown
            string refLabel = c.ReferenceIndex >= 0 && c.ReferenceIndex < _searchRefs.Count && _refNumber.ContainsKey(_searchRefs[c.ReferenceIndex])
                ? " Comparada com a foto de referência " + _refNumber[_searchRefs[c.ReferenceIndex]] + "." : "";
            sp.Children.Add(Ui.Muted(VerdictText.Explain(v.State) + refLabel));
            ui.State = new TextBlock { Text = "Ainda não conferida.", FontSize = 13, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap };
            AutomationProperties.SetAutomationId(ui.State, "intimate-hit-state-" + n);
            AutomationProperties.SetLiveSetting(ui.State, AutomationLiveSetting.Polite);
            var yes = Ui.Primary("Sim, é esta foto", "intimate-hit-yes-" + n, delegate { Confirm(ui, true); });
            var no = Ui.Secondary("Não é", "intimate-hit-no-" + n, delegate { Confirm(ui, false); });
            AutomationProperties.SetName(yes, "Sim, a possível cópia " + n + " é esta foto");
            AutomationProperties.SetName(no, "Não, a possível cópia " + n + " não é esta foto");
            ui.Yes = yes;
            sp.Children.Add(Ui.Row(yes, no));
            sp.Children.Add(ui.State);

            ui.UrlBox = Ui.Input("intimate-hit-url-" + n, "");
            ui.Checked = new CheckBox { Content = "Abri o endereço e vi esta foto" };
            AutomationProperties.SetAutomationId(ui.Checked, "intimate-hit-checked-" + n);
            var add = Ui.Secondary("Adicionar endereço", "intimate-hit-url-add-" + n, delegate { AddUrl(ui); });
            ui.UrlList = new StackPanel();
            AutomationProperties.SetAutomationId(ui.UrlList, "intimate-hit-urls-" + n);
            ui.UrlArea = Ui.Stack(Ui.Field("Onde ela aparece na internet? (opcional)", ui.UrlBox, "Cole o endereço exato da página. O Privora não abre esse link."), ui.Checked, add, ui.UrlList);
            // repeated per result: names carry the number so a screen reader can tell them apart
            AutomationProperties.SetName(ui.UrlBox, "Endereço onde a possível cópia " + n + " aparece (opcional)");
            AutomationProperties.SetName(ui.Checked, "Abri o endereço e vi a possível cópia " + n);
            AutomationProperties.SetName(add, "Adicionar endereço da possível cópia " + n);
            ui.UrlArea.Visibility = Visibility.Collapsed;
            sp.Children.Add(ui.UrlArea);
            dp.Children.Add(sp);
            AutomationProperties.SetName(dp, "Possível cópia " + n + ": " + title);
            _hits.Add(ui);
            var card = Ui.Card(dp);
            card.Margin = new Thickness(0, 0, 0, 10);
            AutomationProperties.SetAutomationId(card, "intimate-hit-" + n);
            return card;
        }

        private void Confirm(HitUi ui, bool yes)
        {
            ui.Decided = true;
            if (yes)
            {
                if (ui.Record == null)
                {
                    try { ui.Record = ProtectionService.ToRecord(ui.Candidate); }
                    catch (Exception ex) { SafeLog.Error("intimate.record", ex); MessageBox.Show(_main, "Não foi possível ler esse arquivo agora. Confira se ele continua no lugar.", "Foto íntima", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
                }
                ui.Record.Confirmed = true;
                ui.Record.ConfirmedUtc = DateTime.UtcNow;
                ui.UrlArea.Visibility = Visibility.Visible;
                SearchUi.Announce(ui.State, "Confirmada: entra no caso.");
                ui.State.Foreground = Theme.Success;
            }
            else
            {
                if (ui.Record != null) ui.Record.Confirmed = false;
                ui.UrlArea.Visibility = Visibility.Collapsed;
                SearchUi.Announce(ui.State, "Descartada: não entra no caso.");
                ui.State.Foreground = Theme.Muted;
            }
        }

        private void AddUrl(HitUi ui)
        {
            if (ui.Record == null) return;
            string url = ui.UrlBox.Text.Trim();
            string problem = ui.Record.AddUrl(url, ui.Checked.IsChecked == true ? UrlKind.CheckedByPerson : UrlKind.Declared);
            if (problem != null) { MessageBox.Show(_main, problem, "Endereço", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            ui.UrlBox.Text = ""; ui.Checked.IsChecked = false;
            ui.UrlBox.Focus();
            ui.UrlList.Children.Clear();
            foreach (var s in ui.Record.Sources) ui.UrlList.Children.Add(Ui.Muted(s.Url + " — " + ProtectionDossier.KindLabel(s.Kind)));
            SearchUi.Announce(_status, "Endereço adicionado. " + ui.Record.Sources.Count + " endereço(s) para esta cópia.");
        }

        private void CreateCase()
        {
            if (_adult.IsChecked != true) return;
            var d = new ProtectionDraft
            {
                AdultConfirmed = true, Name = _name.Text, Username = _username.Text, ProfileUrl = _profile.Text, Details = "", StrictMode = _strict.IsChecked == true
            };
            d.References.AddRange(_refs);
            var errors = d.Validate();
            if (errors.Count > 0)
            {
                MessageBox.Show(_main, string.Join("\n", errors), "Criar caso", MessageBoxButton.OK, MessageBoxImage.Information);
                if (_name.Text.Trim().Length == 0) _name.Focus(); else _refPath.Focus(); // lead to the field to fix
                return;
            }
            var confirmed = _hits.Where(h => h.Record != null && h.Record.Confirmed).Select(h => h.Record).ToList();
            int pending = _hits.Count(h => !h.Decided); // discarded ones were answered: not pending
            if (confirmed.Count == 0)
            {
                var r = MessageBox.Show(_main, "Nenhuma cópia foi confirmada. Criar o caso mesmo assim, só com as fotos de referência?", "Criar caso", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                if (r != MessageBoxResult.Yes) return;
            }
            Incident inc;
            try { inc = ProtectionService.CreateIncident(d, confirmed); }
            catch (Exception ex) { SafeLog.Error("intimate.create", ex); MessageBox.Show(_main, "Não foi possível criar o caso. Confira se as fotos de referência continuam no lugar.", "Criar caso", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            _main.State.Data.Incidents.Insert(0, inc);
            if (!_main.State.Save()) { _main.State.Data.Incidents.Remove(inc); return; }
            ClearAll();
            _adult.IsChecked = false; _flow.Visibility = Visibility.Collapsed; _flow.IsEnabled = false;
            _main.OpenIncident(inc.Id, 0);
            if (pending > 0 && confirmed.Count > 0)
                MessageBox.Show(_main, pending + " possível(is) cópia(s) sem resposta ficaram de fora do caso.", "Caso criado", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
