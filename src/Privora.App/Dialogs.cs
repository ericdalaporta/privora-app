using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Privora.Core;

namespace Privora.App
{
    /// <summary>Base modal dialog: content area plus OK/Cancel, Enter/Esc wired, focus on first input.</summary>
    public class FormDialog : Window
    {
        protected readonly StackPanel Body = new StackPanel();
        protected readonly Button OkButton;

        public FormDialog(string title, string okText)
        {
            Title = title;
            Width = 520;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            FontFamily = Theme.Font;
            FontSize = 14;
            Background = Theme.Page;
            AutomationProperties.SetIsDialog(this, true);

            var root = new DockPanel { Margin = new Thickness(24, 20, 24, 20) };
            OkButton = Ui.Primary(okText, "dialog-ok", delegate { if (Validate()) { DialogResult = true; } });
            OkButton.IsDefault = true;
            var cancel = Ui.Secondary("Cancelar", "dialog-cancel", null);
            cancel.IsCancel = true;
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(OkButton);
            buttons.Children.Add(cancel);
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(buttons);
            var header = Ui.H1(title);
            header.FontSize = 20;
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);
            // scrolls instead of pushing the buttons off screen at 200% scale or large text
            root.Children.Add(new ScrollViewer { Content = Body, Focusable = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MaxHeight = Math.Max(240, SystemParameters.WorkArea.Height - 200) });
            MaxWidth = SystemParameters.WorkArea.Width;
            Content = root;
            Loaded += delegate { MoveFocus(new TraversalRequest(FocusNavigationDirection.First)); };
        }

        protected virtual bool Validate() { return true; }
    }

    public sealed class TypeToConfirmDialog : FormDialog
    {
        private readonly TextBox _input = Ui.Input("confirm-input", "");
        private readonly string _expected;

        public TypeToConfirmDialog(string title, string message, string expected) : base(title, "Confirmar")
        {
            _expected = expected;
            Body.Children.Add(Ui.P(message));
            Body.Children.Add(Ui.Field("_Confirmação", _input, null));
            OkButton.IsEnabled = false;
            _input.TextChanged += delegate { OkButton.IsEnabled = string.Equals(_input.Text.Trim(), _expected, StringComparison.Ordinal); };
        }

        protected override bool Validate() { return string.Equals(_input.Text.Trim(), _expected, StringComparison.Ordinal); }
    }

    public sealed class RequestDialog : FormDialog
    {
        private readonly TextBox _channel, _protocol, _notes;
        private readonly DatePicker _sent = new DatePicker(), _due = new DatePicker();
        private readonly ComboBox _status;
        public RemovalRequest Result { get; private set; }

        public RequestDialog(RemovalRequest existing, bool asNew = false) : base(existing == null || asNew ? "Novo pedido de remoção" : "Editar pedido de remoção", "Salvar pedido")
        {
            var r = existing ?? new RemovalRequest { Status = RequestStatus.Draft };
            Result = r;
            _channel = Ui.Input("request-channel", r.Channel);
            _protocol = Ui.Input("request-protocol", r.Protocol);
            _notes = Ui.MultiInput("request-notes", r.Notes, 3);
            _sent.SelectedDate = r.SubmittedOn;
            _due.SelectedDate = r.DueOn;
            AutomationProperties.SetAutomationId(_sent, "request-sent");
            AutomationProperties.SetAutomationId(_due, "request-due");
            _status = Ui.Choice("request-status", Enum.GetValues(typeof(RequestStatus)).Cast<RequestStatus>(), s => Labels.Of(s), r.Status);
            Body.Children.Add(Ui.Field("_Canal ou destinatário", _channel, "Ex.: formulário de denúncia da plataforma, e-mail do provedor, Google Busca."));
            var dates = new Grid();
            dates.ColumnDefinitions.Add(new ColumnDefinition());
            dates.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            dates.ColumnDefinitions.Add(new ColumnDefinition());
            var f1 = Ui.Field("_Enviado em", _sent, null);
            var f2 = Ui.Field("_Prazo para resposta", _due, "Defina um prazo para acompanhar.");
            Grid.SetColumn(f2, 2);
            dates.Children.Add(f1);
            dates.Children.Add(f2);
            Body.Children.Add(dates);
            Body.Children.Add(Ui.Field("Nº de _protocolo", _protocol, null));
            Body.Children.Add(Ui.Field("_Situação", _status, null));
            Body.Children.Add(Ui.Field("_Observações", _notes, null));
        }

        protected override bool Validate()
        {
            if (_channel.Text.Trim().Length == 0)
            {
                MessageBox.Show(this, "Informe o canal ou destinatário do pedido.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
                _channel.Focus();
                return false;
            }
            if (_sent.SelectedDate.HasValue && _due.SelectedDate.HasValue && _due.SelectedDate < _sent.SelectedDate)
            {
                MessageBox.Show(this, "O prazo não pode ser anterior à data de envio.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
                _due.Focus();
                return false;
            }
            Result.Channel = _channel.Text.Trim();
            Result.Protocol = _protocol.Text.Trim();
            Result.Notes = _notes.Text;
            Result.SubmittedOn = _sent.SelectedDate;
            Result.DueOn = _due.SelectedDate;
            Result.Status = Ui.Selected<RequestStatus>(_status);
            return true;
        }
    }

    /// <summary>What the person wants the lawyer to know. Used only to build the file; never stored by Privora.</summary>
    public sealed class DossierDialog : FormDialog
    {
        private readonly TextBox _person = Ui.Input("dossier-name", ""), _contact = Ui.Input("dossier-contact", "");
        private readonly TextBox _notes = Ui.MultiInput("dossier-notes", "", 3);
        private readonly CheckBox _removal = new CheckBox { Content = "Remover o conteúdo e impedir novas publicações", Margin = new Thickness(0, 0, 0, 4) };
        private readonly CheckBox _criminal = new CheckBox { Content = "Responsabilizar criminalmente quem divulgou", Margin = new Thickness(0, 0, 0, 4) };
        private readonly CheckBox _compensation = new CheckBox { Content = "Avaliar indenização", Margin = new Thickness(0, 0, 0, 4) };
        private readonly CheckBox _guidance = new CheckBox { Content = "Receber orientação sobre os próximos passos", Margin = new Thickness(0, 0, 0, 4) };
        public DossierInputs Result { get; private set; }

        public DossierDialog() : base("Dossiê para advogado", "Gerar dossiê")
        {
            AutomationProperties.SetAutomationId(this, "dossier-dialog");
            AutomationProperties.SetAutomationId(_removal, "dossier-wants-removal");
            AutomationProperties.SetAutomationId(_criminal, "dossier-wants-criminal");
            AutomationProperties.SetAutomationId(_compensation, "dossier-wants-compensation");
            AutomationProperties.SetAutomationId(_guidance, "dossier-wants-guidance");
            Body.Children.Add(Ui.Muted("Organiza o caso para um advogado: relato, fatos com data, endereços, pedidos, provas registradas e normas para análise. Não inclui imagens nem caminhos de arquivos. Não é parecer jurídico."));
            Body.Children.Add(Ui.Field("_Seu nome (opcional)", _person, "Deixe em branco se preferir informar pessoalmente."));
            Body.Children.Add(Ui.Field("_Contato (opcional)", _contact, null));
            var wants = Ui.Stack(_removal, _criminal, _compensation, _guidance);
            AutomationProperties.SetName(wants, "O que você deseja");
            Body.Children.Add(new Label { Content = "O que você deseja", Padding = new Thickness(0, 0, 0, 4), FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text });
            Body.Children.Add(wants);
            Body.Children.Add(Ui.Field("_Observações para o advogado (opcional)", _notes, null));
            Body.Children.Add(Ui.Muted("Nada deste formulário é guardado pelo Privora. O arquivo gerado fica sem criptografia onde você escolher."));
        }

        protected override bool Validate()
        {
            Result = new DossierInputs
            {
                PersonName = _person.Text, Contact = _contact.Text, Notes = _notes.Text,
                WantsRemoval = _removal.IsChecked == true, WantsCriminal = _criminal.IsChecked == true,
                WantsCompensation = _compensation.IsChecked == true, WantsGuidance = _guidance.IsChecked == true
            };
            return true;
        }
    }

    public sealed class TimelineDialog : FormDialog
    {
        private readonly DatePicker _date = new DatePicker { SelectedDate = DateTime.Today };
        private readonly ComboBox _kind;
        private readonly TextBox _text = Ui.MultiInput("timeline-text", "", 4);
        public TimelineEntry Result { get; private set; }

        public TimelineDialog() : base("Novo registro na linha do tempo", "Adicionar")
        {
            _kind = Ui.Choice("timeline-kind", Enum.GetValues(typeof(TimelineKind)).Cast<TimelineKind>(), k => Labels.Of(k), TimelineKind.Note);
            AutomationProperties.SetAutomationId(_date, "timeline-date");
            Body.Children.Add(Ui.Field("_Data", _date, null));
            Body.Children.Add(Ui.Field("_Tipo", _kind, null));
            Body.Children.Add(Ui.Field("_Registro", _text, "O que aconteceu, quem contatou, o que foi respondido. Evite colar dados de terceiros desnecessários."));
        }

        protected override bool Validate()
        {
            if (_text.Text.Trim().Length == 0)
            {
                MessageBox.Show(this, "Escreva o registro.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
                _text.Focus();
                return false;
            }
            Result = new TimelineEntry { Date = (_date.SelectedDate ?? DateTime.Today).Date, Kind = Ui.Selected<TimelineKind>(_kind), Text = _text.Text.Trim() };
            return true;
        }
    }

    /// <summary>ADR-0014: choose which helper addresses enter the case. Nothing marked by default.</summary>
    public sealed class BridgeImportDialog : FormDialog
    {
        private readonly List<KeyValuePair<CheckBox, BridgeItem>> _boxes = new List<KeyValuePair<CheckBox, BridgeItem>>();
        public List<BridgeItem> Chosen { get; private set; }
        public bool Discarded { get; private set; }

        public BridgeImportDialog(BridgeReadResult r, string caseTitle) : base("Importar do auxiliar", "Importar marcados")
        {
            AutomationProperties.SetAutomationId(this, "bridge-dialog");
            Chosen = new List<BridgeItem>();
            Body.Children.Add(Ui.P(r.Items.Count + " endereço(s) encontrados pelo auxiliar em " + Labels.LocalDateTime(r.CreatedUtc) + ". Marque os que quer guardar no caso \"" + caseTitle + "\"."));
            Body.Children.Add(Ui.Muted("Eles entram como \"a conferir\": são resultados de terceiros, que o Privora não abre. Os não marcados são descartados. Cancelar guarda todos para depois, até 24 horas depois da busca."));
            var list = new StackPanel();
            int n = 0;
            foreach (var it in r.Items)
            {
                n++;
                string kind = it.Kind == BridgeKind.File ? "arquivo" : "página";
                string meta = kind + (it.Source.Length > 0 ? " · " + it.Source : "") + (it.Title.Length > 0 ? " · " + it.Title : "");
                var text = new StackPanel();
                text.Children.Add(new TextBlock { Text = it.Url, FontFamily = Theme.Mono, FontSize = 12.5, Foreground = Theme.Text, TextWrapping = TextWrapping.Wrap });
                text.Children.Add(new TextBlock { Text = meta, FontSize = 12, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap });
                var cb = new CheckBox { Content = text, IsChecked = false, Margin = new Thickness(0, 4, 0, 4) };
                AutomationProperties.SetAutomationId(cb, "bridge-item-" + n);
                AutomationProperties.SetName(cb, "Endereço " + n + ": " + it.Url + ", " + meta);
                _boxes.Add(new KeyValuePair<CheckBox, BridgeItem>(cb, it));
                list.Children.Add(cb);
            }
            var all = Ui.Quiet("Marcar todos", "bridge-check-all", delegate { foreach (var b in _boxes) b.Key.IsChecked = true; });
            var none = Ui.Quiet("Desmarcar todos", "bridge-check-none", delegate { foreach (var b in _boxes) b.Key.IsChecked = false; });
            Body.Children.Add(Ui.Row(all, none));
            Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
            var discard = Ui.DangerBtn("Descartar todos", "bridge-discard", delegate { Discarded = true; DialogResult = false; });
            discard.HorizontalAlignment = HorizontalAlignment.Left;
            discard.Margin = new Thickness(0, 10, 0, 0);
            Body.Children.Add(discard);
        }

        protected override bool Validate()
        {
            Chosen = _boxes.Where(b => b.Key.IsChecked == true).Select(b => b.Value).ToList();
            if (Chosen.Count > 0) return true;
            MessageBox.Show(this, "Marque pelo menos um endereço, ou use Cancelar para guardar para depois.", "Importar do auxiliar", MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }
    }

    /// <summary>Etapa 6: asks for the current password, a new one (typed twice) and/or a single password.</summary>
    public sealed class PasswordDialog : FormDialog
    {
        private readonly PasswordBox _current, _new, _confirm, _single;
        private readonly CheckBox _ack, _option;
        private readonly Func<string, bool> _checkCurrent;
        private readonly Func<string, string> _problem;
        public string NewPassword { get; private set; }
        public string SinglePassword { get; private set; }
        public bool OptionChecked { get { return _option != null && _option.IsChecked == true; } }

        private static PasswordBox Box(string id) { var b = new PasswordBox(); AutomationProperties.SetAutomationId(b, id); return b; }

        public PasswordDialog(string title, string okText, string intro, Func<string, bool> checkCurrent, bool askNew, string ackText, string singleLabel,
            Func<string, string> problem = null, string optionText = null)
            : base(title, okText)
        {
            AutomationProperties.SetAutomationId(this, "password-dialog");
            _checkCurrent = checkCurrent;
            _problem = problem ?? PasswordCrypto.PasswordProblem;
            if (intro != null) Body.Children.Add(Ui.P(intro));
            if (checkCurrent != null) { _current = Box("password-current"); Body.Children.Add(Ui.Field("Senha _atual", _current, null)); }
            if (askNew)
            {
                _new = Box("password-new"); _confirm = Box("password-confirm");
                Body.Children.Add(Ui.Field("_Nova senha", _new, "Pelo menos " + PasswordCrypto.MinLength + " caracteres. Uma frase curta que só você saiba é mais fácil de lembrar."));
                Body.Children.Add(Ui.Field("_Repita a nova senha", _confirm, null));
            }
            if (singleLabel != null) { _single = Box("password-single"); Body.Children.Add(Ui.Field(singleLabel, _single, null)); }
            if (optionText != null)
            {
                _option = new CheckBox { Content = new TextBlock { Text = optionText, TextWrapping = TextWrapping.Wrap }, Margin = new Thickness(0, 4, 0, 4) };
                AutomationProperties.SetAutomationId(_option, "password-option");
                AutomationProperties.SetName(_option, optionText);
                Body.Children.Add(_option);
            }
            if (ackText != null)
            {
                _ack = new CheckBox { Content = new TextBlock { Text = ackText, TextWrapping = TextWrapping.Wrap }, Margin = new Thickness(0, 4, 0, 4) };
                AutomationProperties.SetAutomationId(_ack, "password-ack");
                AutomationProperties.SetName(_ack, ackText);
                Body.Children.Add(_ack);
            }
        }

        private bool Fail(string msg, Control focus)
        {
            MessageBox.Show(this, msg, "Confira os dados", MessageBoxButton.OK, MessageBoxImage.Information);
            if (focus != null) focus.Focus();
            return false;
        }

        protected override bool Validate()
        {
            if (_current != null && !_checkCurrent(_current.Password)) return Fail("A senha atual não confere.", _current);
            if (_new != null)
            {
                string p = _problem(_new.Password);
                if (p != null) return Fail(p, _new);
                if (_new.Password != _confirm.Password) return Fail("As duas senhas não são iguais.", _confirm);
                NewPassword = _new.Password;
            }
            if (_single != null)
            {
                if (_single.Password.Length == 0) return Fail("Digite a senha.", _single);
                SinglePassword = _single.Password;
            }
            if (_ack != null && _ack.IsChecked != true) return Fail("Marque a caixa para confirmar que entendeu.", _ack);
            return true;
        }
    }

    /// <summary>Etapa 6: shown before the main window when the data is password-protected.</summary>
    public sealed class UnlockDialog : FormDialog
    {
        private readonly SecureStore _store;
        private readonly PasswordBox _pwd = new PasswordBox();
        private readonly TextBlock _error = new TextBlock { Foreground = Theme.Danger, TextWrapping = TextWrapping.Wrap, FontSize = 13.5 };
        private int _failures;
        public AppData Data { get; private set; }

        public UnlockDialog(SecureStore store) : base("Abrir o Privora", "Abrir")
        {
            _store = store;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            AutomationProperties.SetAutomationId(this, "unlock-dialog");
            AutomationProperties.SetAutomationId(_pwd, "unlock-password");
            AutomationProperties.SetAutomationId(_error, "unlock-error");
            AutomationProperties.SetLiveSetting(_error, AutomationLiveSetting.Assertive);
            Body.Children.Add(Ui.P("Seus dados estão protegidos por senha. Digite a senha para abrir."));
            Body.Children.Add(Ui.Field("_Senha do Privora", _pwd, null));
            Body.Children.Add(_error);
            var forgot = Ui.Quiet("Esqueci a senha…", "unlock-forgot", delegate { Forgot(); });
            forgot.HorizontalAlignment = HorizontalAlignment.Left;
            Body.Children.Add(forgot);
        }

        protected override bool Validate()
        {
            Mouse.OverrideCursor = Cursors.Wait;
            try { Data = _store.Unlock(_pwd.Password); return true; }
            catch (StoreException ex)
            {
                if (ex.Code != StoreErrorCode.WrongPassword) { SafeLog.Error("store.unlock", ex); MessageBox.Show(this, ex.Message, "Privora", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }
                _failures++;
                _pwd.Clear();
                _pwd.Focus();
                SearchUi.Announce(_error, "Senha incorreta." + (_failures >= 3 ? " Aguarde alguns segundos para tentar de novo." : ""));
                if (_failures >= 3)
                {
                    OkButton.IsEnabled = false;
                    var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Min(30, 5 * (_failures - 2))) };
                    t.Tick += delegate { t.Stop(); OkButton.IsEnabled = true; _pwd.Focus(); };
                    t.Start();
                }
                return false;
            }
            finally { Mouse.OverrideCursor = null; }
        }

        private void Forgot()
        {
            var r = MessageBox.Show(this, "Sem a senha, ninguém consegue abrir esses dados, nem o Privora.\n\nVocê pode guardar o arquivo protegido à parte e começar com dados vazios. Ele não é apagado: se lembrar a senha depois, recupere os casos em Mais > Privacidade e dados. Fazer isso agora?",
                "Esqueci a senha", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (r != MessageBoxResult.Yes) return;
            try
            {
                _store.ParkForgotten();
                Data = new AppData();
                Data.Settings.OnboardingCompleted = true;
                DialogResult = true;
            }
            catch (Exception ex) { SafeLog.Error("store.forgot", ex); MessageBox.Show(this, "Não foi possível guardar o arquivo à parte. Nada foi alterado.", "Privora", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }
    }

    public sealed class OnboardingWindow : Window
    {
        private int _step;
        private readonly ContentControl _content = new ContentControl { Focusable = false };
        private readonly Button _back, _next;
        private readonly TextBlock _progress = new TextBlock();

        private static readonly string[][] Steps =
        {
            new[] { "Bem-vindo(a) ao Privora",
                "O Privora ajuda você a organizar e responder a situações de exposição indevida na internet: registrar o que aconteceu, gerar pedidos de remoção, acompanhar prazos e encontrar canais oficiais de ajuda.",
                "Você não está sozinho(a). Se estiver em perigo imediato, ligue 190. Para violência contra a mulher, Ligue 180." },
            new[] { "Seus dados ficam com você",
                "Tudo é salvo somente neste computador, cifrado com a proteção da sua conta do Windows. O Privora não tem conta, nuvem nem conexões de rede.",
                "Proteja sua conta do Windows com senha: quem usa a sua sessão pode abrir o Privora." },
            new[] { "O que esperar",
                "O Privora não monitora a internet e não garante remoções. Ele prepara textos e organiza o caso para que você use os canais oficiais das plataformas e de organizações de apoio.",
                "Foto íntima: use Buscar por imagem > Foto íntima. Ela procura cópias só nas suas pastas, com prévia desfocada, e não envia nada. Fotos de quando a pessoa tinha menos de 18 anos: use o Take It Down e a SaferNet, em Mais > Canais de ajuda." }
        };

        public OnboardingWindow()
        {
            Title = "Introdução ao Privora";
            Width = 620;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            FontFamily = Theme.Font;
            FontSize = 14;
            Background = Theme.Page;
            AutomationProperties.SetAutomationId(this, "onboarding");
            AutomationProperties.SetIsDialog(this, true);

            var root = new DockPanel { Margin = new Thickness(32, 28, 32, 24) };
            _back = Ui.Secondary("Voltar", "onboarding-back", delegate { Show(_step - 1); });
            _next = Ui.Primary("Próximo", "onboarding-next", delegate { if (_step < Steps.Length - 1) Show(_step + 1); else Close(); });
            _next.IsDefault = true;
            _progress.Foreground = Theme.Muted;
            _progress.VerticalAlignment = VerticalAlignment.Center;
            var bar = new DockPanel { Margin = new Thickness(0, 20, 0, 0) };
            var right = new StackPanel { Orientation = Orientation.Horizontal };
            right.Children.Add(_back);
            right.Children.Add(_next);
            DockPanel.SetDock(right, Dock.Right);
            bar.Children.Add(right);
            bar.Children.Add(_progress);
            DockPanel.SetDock(bar, Dock.Bottom);
            root.Children.Add(bar);
            root.Children.Add(_content);
            Content = root;
            Show(0);
            Loaded += delegate { _next.Focus(); };
        }

        private void Show(int step)
        {
            if (step < 0 || step >= Steps.Length) return;
            _step = step;
            var s = Steps[step];
            var sp = new StackPanel();
            sp.Children.Add(Ui.H1(s[0]));
            sp.Children.Add(Ui.P(s[1]));
            sp.Children.Add(Ui.Callout(step == 2 ? Ui.Tone.Warn : Ui.Tone.Accent, null, s[2]));
            _content.Content = sp;
            _progress.Text = "Passo " + (step + 1) + " de " + Steps.Length;
            AutomationProperties.SetLiveSetting(_progress, AutomationLiveSetting.Polite);
            if (_back.IsKeyboardFocused && step == 0) _next.Focus(); // Voltar is about to be disabled
            _back.IsEnabled = step > 0;
            _next.Content = step == Steps.Length - 1 ? "Começar" : "Próximo";
            AutomationProperties.SetName(_next, (string)_next.Content);
            if (IsLoaded) SearchUi.Announce(_progress, _progress.Text + ": " + s[0]);
            AutomationProperties.SetAutomationId(_next, step == Steps.Length - 1 ? "onboarding-start" : "onboarding-next");
        }
    }
}
