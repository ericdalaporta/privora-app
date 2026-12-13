using System;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
using Privora.Core;

namespace Privora.App
{
    public sealed class TemplatesPage : IPage
    {
        private readonly MainWindow _main;
        private readonly StackPanel _root = new StackPanel();
        private readonly FrameworkElement _view;
        private ComboBox _incident, _template;
        private TextBox _name, _email, _recipient, _subject, _body;
        private CheckBox _representative;
        private TextBlock _whenToUse;
        private StackPanel _warnings, _output;

        public TemplatesPage(MainWindow main) { _main = main; _view = Ui.PageFrame(_root); }
        public FrameworkElement View { get { return _view; } }
        public bool CanLeave() { return true; }

        public void Refresh()
        {
            _root.Children.Clear();
            _root.Children.Add(Ui.H1("Modelos de texto"));
            _root.Children.Add(Ui.Muted("Gere um texto a partir de um caso, revise e envie você mesmo pelo canal oficial. Nome e e-mail digitados aqui não são salvos."));
            var incidents = _main.State.Data.Incidents;
            if (incidents.Count == 0)
            {
                _root.Children.Add(Ui.Callout(Ui.Tone.Info, "Crie um caso primeiro", "Os modelos usam os links, as datas e a plataforma do caso."));
                _root.Children.Add(Ui.Row(Ui.Primary("Criar um caso", "templates-new-incident", delegate { _main.StartNewIncident(); })));
                return;
            }

            _incident = Ui.Choice("template-incident", incidents, i => (i.Title.Length > 0 ? i.Title : "(sem título)") + " — " + Labels.Of(i.Status), incidents[0]);
            _template = Ui.Choice("template-kind", NoticeTemplates.All, t => t.Name, NoticeTemplates.All[0]);
            _whenToUse = Ui.Muted("");
            _template.SelectionChanged += delegate { UpdateWhen(); };
            _incident.SelectionChanged += delegate { SuggestTemplate(); };
            _name = Ui.Input("template-name", "");
            _email = Ui.Input("template-email", "");
            _recipient = Ui.Input("template-recipient", "");
            _representative = new CheckBox { Content = "Estou agindo como representante legal da pessoa retratada" };
            AutomationProperties.SetAutomationId(_representative, "template-representative");

            var form = new StackPanel();
            form.Children.Add(Ui.Field("_Caso", _incident, null));
            form.Children.Add(Ui.Field("_Modelo", _template, null));
            form.Children.Add(_whenToUse);
            var g = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var f1 = Ui.Field("Seu _nome (opcional)", _name, "Se vazio, o texto mostra um espaço para preencher.");
            var f2 = Ui.Field("Seu _e-mail de contato (opcional)", _email, null);
            Grid.SetColumn(f2, 2);
            g.Children.Add(f1); g.Children.Add(f2);
            form.Children.Add(g);
            form.Children.Add(Ui.Field("_Destinatário (opcional)", _recipient, "Se vazio, usa a plataforma do caso."));
            form.Children.Add(_representative);
            form.Children.Add(Ui.Row(Ui.Primary("Gerar texto", "template-generate", delegate { Generate(); })));
            _root.Children.Add(Ui.Card(form));

            _output = new StackPanel { Visibility = Visibility.Collapsed };
            _subject = Ui.Input("template-subject", "");
            _body = Ui.MultiInput("template-body", "", 14);
            _body.FontFamily = Theme.Mono;
            _body.FontSize = 13;
            _warnings = new StackPanel();
            _output.Children.Add(Ui.H2("Texto gerado — revise antes de enviar"));
            _output.Children.Add(_warnings);
            _output.Children.Add(Ui.Field("_Assunto", _subject, null));
            _output.Children.Add(Ui.Field("_Texto", _body, "Você pode editar livremente. Preencha os trechos entre colchetes."));
            _output.Children.Add(Ui.Row(
                Ui.Primary("Copiar texto", "template-copy", delegate { Copy(); }),
                Ui.Secondary("Salvar como .txt…", "template-save", delegate { SaveTxt(); }),
                Ui.Secondary("Registrar como pedido (rascunho)", "template-register", delegate { RegisterDraft(); })));
            _root.Children.Add(_output);
            SuggestTemplate();
            UpdateWhen();
        }

        private void SuggestTemplate()
        {
            var inc = Ui.Selected<Incident>(_incident);
            if (inc == null) return;
            string id = inc.Type == IncidentType.IntimateImageNonConsensual || inc.Type == IncidentType.FakeOrManipulatedImage ? NoticeTemplates.Art21
                : inc.Type == IncidentType.PhotoReusedWithoutPermission || inc.Type == IncidentType.ImpersonationProfile ? NoticeTemplates.Copyright
                : NoticeTemplates.PlatformReport;
            foreach (ComboBoxItem it in _template.Items) if (((NoticeTemplate)it.Tag).Id == id) _template.SelectedItem = it;
        }

        private void UpdateWhen()
        {
            var t = Ui.Selected<NoticeTemplate>(_template);
            _whenToUse.Text = t == null ? "" : "Quando usar: " + t.WhenToUse;
        }

        private void Generate()
        {
            var inc = Ui.Selected<Incident>(_incident);
            var t = Ui.Selected<NoticeTemplate>(_template);
            if (inc == null || t == null) return;
            var input = new NoticeInputs { RequesterName = _name.Text, ContactEmail = _email.Text, Recipient = _recipient.Text, ActingAsRepresentative = _representative.IsChecked == true };
            var r = NoticeTemplates.Render(t.Id, inc, input, DateTime.Today);
            _subject.Text = r.Subject;
            _body.Text = r.Body;
            _warnings.Children.Clear();
            var sb = new StringBuilder();
            foreach (var w in r.Warnings) sb.AppendLine("• " + w);
            _warnings.Children.Add(Ui.Callout(Ui.Tone.Warn, "Antes de enviar", sb.ToString().TrimEnd()));
            if (inc.Type == IncidentType.FakeOrManipulatedImage && t.Id == NoticeTemplates.Art21)
                _warnings.Children.Add(Ui.Callout(Ui.Tone.Info, null, "Imagens falsas (deepfakes) podem não se enquadrar literalmente no art. 21. Use também a denúncia da plataforma e o formulário do Google para imagens falsas."));
            _output.Visibility = Visibility.Visible;
            _body.Focus();
        }

        private void Copy()
        {
            try
            {
                string text = _subject.Text + Environment.NewLine + Environment.NewLine + _body.Text;
                SecureClipboard.SetText(text, TimeSpan.FromSeconds(120));
                MessageBox.Show(_main, "Texto copiado. Cole no formulário ou e-mail oficial.\n\nO texto não entra no histórico (Win+V) nem na sincronização de área de transferência do Windows e será apagado da área de transferência em 2 minutos.", "Privora", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { SafeLog.Error("clipboard", ex); MessageBox.Show(_main, "Não foi possível copiar. Selecione o texto e use Ctrl+C.", "Privora", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        private void SaveTxt()
        {
            var sfd = new SaveFileDialog { Title = "Salvar texto", Filter = "Texto|*.txt", FileName = "notificacao-" + DateTime.Now.ToString("yyyyMMdd") + ".txt", OverwritePrompt = true };
            if (sfd.ShowDialog(_main) != true) return;
            if (MessageBox.Show(_main, "O texto (com nome, e-mail e endereços) será salvo SEM criptografia em:\n" + sfd.FileName + "\n\nContinuar?", "Salvar texto",
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.Yes) != MessageBoxResult.Yes) return;
            try { ReportExporter.WriteFile(sfd.FileName, _subject.Text + Environment.NewLine + Environment.NewLine + _body.Text); }
            catch (Exception ex) { SafeLog.Error("template.save", ex); MessageBox.Show(_main, "Não foi possível salvar nesse local.", "Privora", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        private void RegisterDraft()
        {
            var inc = Ui.Selected<Incident>(_incident);
            var t = Ui.Selected<NoticeTemplate>(_template);
            if (inc == null || t == null) return;
            string channel = _recipient.Text.Trim().Length > 0 ? _recipient.Text.Trim() : (inc.Platform.Length > 0 ? inc.Platform : t.Name);
            inc.Requests.Add(new RemovalRequest { Channel = channel, Status = RequestStatus.Draft, Notes = "Gerado a partir do modelo: " + t.Name });
            inc.Timeline.Add(new TimelineEntry { Kind = TimelineKind.Note, Text = "Texto preparado com o modelo \"" + t.Name + "\"." });
            inc.Touch();
            if (_main.State.Save())
                MessageBox.Show(_main, "Pedido registrado como rascunho no caso. Depois de enviar, edite-o para informar data, protocolo e prazo.", "Privora", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
