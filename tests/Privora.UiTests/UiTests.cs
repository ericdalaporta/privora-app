// End-to-end tests driving the real Privora.exe through Windows UI Automation (ADR-0006).
// Uses an isolated temporary data directory and synthetic data only.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Privora.UiTests
{
    public static class Program
    {
        private static string _exe;
        private static string _dataDir;
        private static string _exportDir;
        private static int _pass, _fail;
        private const string Title = "Caso sintetico UIA QX7";

        [STAThread]
        public static int Main(string[] args)
        {
            _exe = args.Length > 0 ? args[0] : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Privora.exe");
            _dataDir = Path.Combine(Path.GetTempPath(), "privora-uia-" + Guid.NewGuid().ToString("N"));
            _exportDir = Path.Combine(Path.GetTempPath(), "privora-uia-export-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_exportDir);
            string imgDir = Path.Combine(Path.GetTempPath(), "privora-uia-img-" + Guid.NewGuid().ToString("N"));
            Process p = null;
            try
            {
                MakeImages(imgDir);
                p = Launch();
                var main = WaitWindow(p, "privora-main");
                Step("Onboarding aparece no primeiro uso e pode ser concluído", () => CompleteOnboarding(p));
                Step("Navegação: 5 abas, subpáginas de Mais e Ctrl+5", () => NavigateAll(main));
                Step("Botão Buscar na internet abre o auxiliar separado (em teste só avisa)", () => { Invoke(Find(main, "open-vision-helper")); PressOk(p, "Buscar na internet"); });
                Step("Estados vazios com próximo passo", () => EmptyStates(main));
                Step("Nome com 220 caracteres: aviso claro, sem cortar", () => TitleTooLong(p, main));
                Step("Criar e salvar caso", () => CreateIncident(main));
                Step("Alterações não salvas (Ctrl+1): Cancelar mantém, Não descarta", () => UnsavedChanges(p, main));
                Step("Editar plataforma e salvar", () => EditPlatform(main));
                Step("Excluir caso: Não mantém, Sim exclui", () => CreateAndDelete(p, main));
                Step("Registrar pedido com prazo vencido", () => AddOverdueRequest(p, main));
                Step("Prazo vencido aparece em Prazos e no Início", () => CheckDeadlines(main));
                Step("Caso encerrado: alerta pausado e explicado; reabrir volta", () => CloseAndReopen(p, main));
                Step("Gerar modelo de texto com dados do caso", () => GenerateTemplate(main));
                Step("Busca na internet: prévia, dados ocultos, consentimento e cópia limpa", () => WebSearch(p, main, imgDir));
                Step("Busca na internet: criar caso com os links encontrados", () => WebCreateCase(main));
                Step("Busca nas pastas: girada achada, imagem lisa explicada", () => CompareImages(main, imgDir));
                Step("Foto de referência com análise detalhada: recorte girado achado e explicado", () => CompareDeep(main, imgDir));
                Step("Foto íntima: menos de 18 bloqueia e mostra só canais oficiais", () => IntimateMinor(main));
                Step("Foto íntima: prévia desfocada, busca local, é esta foto?, nada salvo antes de criar", () => IntimateFlow(p, main, imgDir));
                Step("Dossiê para advogado: cópias pelo SHA-256, sem nomes, caminhos ou imagens", () => DossierExport(p, main, imgDir));
                Step("Importar do auxiliar: nada marcado, Cancelar guarda, importados ficam a conferir", () => BridgeImport(p, main));
                Step("Checklist de remoção: site só com confirmação, passo vira pedido", () => RemovalChecklistSteps(p, main));
                Step("Como guardar provas em Mais", () => EvidenceGuidePage(main));
                Step("Senha opcional e backup cifrado: criar, restaurar sem duplicar, senha errada recusada", () => PasswordAndBackup(p, main));
                Step("Fechar o aplicativo sem erro", () => CloseApp(p, main));
                Step("Cópia temporária da busca apagada ao fechar", () => Assert(!Directory.Exists(Path.Combine(_dataDir, "busca-temporaria")) ||
                    Directory.GetFiles(Path.Combine(_dataDir, "busca-temporaria"), "*", SearchOption.AllDirectories).Length == 0, "cópia temporária ficou no disco"));

                p = Launch();
                Step("Reabrir com senha: janela só depois da senha, errada recusada", () => UnlockAtStart(p));
                main = WaitWindow(p, "privora-main");
                Step("Lembrete de prazos ao abrir: só contagens, desligável", () => ReminderOnOpen(p, main));
                Step("Reabrir: sem onboarding e caso persistido", () => CheckPersisted(p, main));
                Step("Arquivo de dados cifrado no disco", CheckEncrypted);
                Step("Apagar todos os dados: Cancelar mantém, APAGAR apaga", () => WipeAll(p, main));
                Step("Fechar após apagar", () => CloseApp(p, main));
                Step("Dados removidos do disco", () => Assert(!File.Exists(Path.Combine(_dataDir, "privora.dat")), "privora.dat ainda existe"));

                Step("Esqueci a senha: guarda à parte, avisa ao abrir e recupera com a senha", ForgotAndRecover);
            }
            catch (Exception ex)
            {
                _fail++;
                Console.WriteLine("ABORTADO: " + ex.GetType().Name + ": " + ex.Message);
            }
            finally
            {
                if (p != null && !p.HasExited) { try { p.Kill(); } catch { } }
                TryDelete(_dataDir);
                TryDelete(imgDir);
                TryDelete(_exportDir);
            }
            Console.WriteLine();
            Console.WriteLine("UI: " + _pass + " passaram, " + _fail + " falharam");
            return _fail == 0 ? 0 : 1;
        }

        // ---------- steps ----------

        private static void CompleteOnboarding(Process p)
        {
            var dlg = WaitWindow(p, "onboarding");
            Invoke(Find(dlg, "onboarding-next"));
            Thread.Sleep(300);
            Invoke(Find(dlg, "onboarding-next"));
            Thread.Sleep(300);
            Invoke(Find(dlg, "onboarding-start"));
            WaitGone(p, "onboarding");
        }

        private static void NavigateAll(AutomationElement main)
        {
            Select(Find(main, "nav-search")); Find(main, "web-pick");
            Select(Find(main, "nav-incidents")); Find(main, "incident-new");
            Select(Find(main, "nav-deadlines")); WaitText(main, "Prazos");
            Select(Find(main, "nav-more"));
            Invoke(Find(main, "nav-templates")); WaitText(main, "Modelos de texto");
            Invoke(Find(main, "back-more"));
            Invoke(Find(main, "nav-resources")); WaitText(main, "StopNCII.org");
            CtrlDigit(Find(main, "back-more"), 5); // Ctrl+5 from a sub-page returns to "Mais"
            Invoke(Find(main, "nav-privacy")); WaitText(main, "Conexões com serviços externos");
            Invoke(Find(main, "back-more"));
            Select(Find(main, "nav-home")); WaitText(main, "O que você precisa agora?");
        }

        private static void EmptyStates(AutomationElement main)
        {
            Find(main, "home-new-incident");
            Select(Find(main, "nav-incidents")); Find(main, "incident-empty-new"); WaitText(main, "Nenhum caso ainda");
            Select(Find(main, "nav-deadlines")); Find(main, "deadlines-open-cases");
        }

        private static void TitleTooLong(Process p, AutomationElement main)
        {
            Select(Find(main, "nav-incidents"));
            Invoke(Find(main, "incident-new"));
            string longTitle = new string('x', 220);
            SetValue(Find(main, "incident-title"), longTitle); // automation and paste bypass MaxLength: the save must refuse it
            Invoke(Find(main, "incident-save"));
            var box = WaitWindowByName(p, "Nome do caso");
            Assert(box.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty,
                "O nome do caso tem 220 caracteres. O limite é 200. Encurte o nome e tente de novo.")) != null, "mensagem sobre o limite não encontrada");
            PressOk(p, "Nome do caso");
            Assert(GetValue(Find(main, "incident-title")).Length == 220, "o texto não pode ser cortado em silêncio");
        }

        private static void CreateIncident(AutomationElement main)
        {
            SetValue(Find(main, "incident-title"), Title);
            SetValue(Find(main, "incident-platform"), "Rede Exemplo");
            SetValue(Find(main, "incident-links"), "https://exemplo.invalid/post/1\r\nhttps://exemplo.invalid/post/2");
            Invoke(Find(main, "incident-save"));
            var list = Find(main, "incident-list");
            WaitUntil(() => list.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>().Any(e => e.Current.Name.StartsWith(Title)), "caso na lista");
        }

        private static void SelectIncident(AutomationElement main, string title)
        {
            var list = Find(main, "incident-list");
            var item = WaitUntilFound(() => list.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>().FirstOrDefault(e => e.Current.Name.StartsWith(title)), "item " + title);
            Select(item);
        }

        private static void PressMessageBoxButton(Process p, string windowName, string buttonId)
        {
            var box = WaitWindowByName(p, windowName);
            var btn = WaitUntilFound(() => box.FindFirst(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button), new PropertyCondition(AutomationElement.AutomationIdProperty, buttonId))), "botão " + buttonId);
            Invoke(btn);
            WaitGoneByName(p, windowName);
        }

        private static void PressOk(Process p, string windowName)
        {
            var box = WaitWindowByName(p, windowName);
            var ok = WaitUntilFound(() => box.FindFirst(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button), new PropertyCondition(AutomationElement.NameProperty, "OK"))), "botão OK");
            Invoke(ok);
            WaitGoneByName(p, windowName);
        }

        private static void UnsavedChanges(Process p, AutomationElement main)
        {
            SetValue(Find(main, "incident-title"), "Titulo temporario");
            CtrlDigit(Find(main, "incident-title"), 1);
            PressMessageBoxButton(p, "Alterações não salvas", "2"); // IDCANCEL
            Assert(GetValue(Find(main, "incident-title")) == "Titulo temporario", "Cancelar deveria manter a edição");
            CtrlDigit(Find(main, "incident-title"), 1);
            PressMessageBoxButton(p, "Alterações não salvas", "7"); // IDNO
            WaitUntil(() => Find(main, "home-active") != null, "foi para o Início");
            Select(Find(main, "nav-incidents"));
            SelectIncident(main, Title);
            WaitUntil(() => GetValue(Find(main, "incident-title")) == Title, "edição descartada");
        }

        private static void EditPlatform(AutomationElement main)
        {
            SetValue(Find(main, "incident-platform"), "Rede Exemplo Editada");
            Invoke(Find(main, "incident-save"));
            WaitUntil(() => GetValue(Find(main, "incident-platform")) == "Rede Exemplo Editada", "plataforma salva");
        }

        private static void CreateAndDelete(Process p, AutomationElement main)
        {
            Invoke(Find(main, "incident-new"));
            SetValue(Find(main, "incident-title"), "Para excluir ZZ");
            Invoke(Find(main, "incident-save"));
            SelectIncident(main, "Para excluir ZZ");
            var list = Find(main, "incident-list");
            Invoke(Find(main, "incident-delete"));
            PressMessageBoxButton(p, "Excluir caso", "7"); // IDNO keeps it
            Assert(list.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>().Any(e => e.Current.Name.StartsWith("Para excluir")), "Não deveria manter o caso");
            Invoke(Find(main, "incident-delete"));
            PressMessageBoxButton(p, "Excluir caso", "6"); // IDYES
            WaitUntil(() => !list.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>().Any(e => e.Current.Name.StartsWith("Para excluir")), "item excluído");
            SelectIncident(main, Title);
        }

        private static AutomationElement TabNamed(AutomationElement main, string prefix)
        {
            return WaitUntilFound(() => main.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem))
                .Cast<AutomationElement>().FirstOrDefault(e => e.Current.Name.StartsWith(prefix)), "aba " + prefix);
        }

        private static void ChooseInCombo(AutomationElement combo, string name)
        {
            ((ExpandCollapsePattern)combo.GetCurrentPattern(ExpandCollapsePattern.Pattern)).Expand();
            Thread.Sleep(300);
            var item = WaitUntilFound(() => combo.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, name)), "opção " + name);
            Select(item);
            try { ((ExpandCollapsePattern)combo.GetCurrentPattern(ExpandCollapsePattern.Pattern)).Collapse(); } catch (InvalidOperationException) { }
        }

        private static void AddOverdueRequest(Process p, AutomationElement main)
        {
            Select(TabNamed(main, "Pedidos"));
            Invoke(Find(main, "request-add"));
            var dlg = WaitWindowByName(p, "Novo pedido de remoção");
            SetValue(Find(dlg, "request-channel"), "Formulário da Rede Exemplo");
            SetValue(Find(dlg, "request-protocol"), "PROTO-123");
            var due = Find(dlg, "request-due");
            var dueText = due.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
            SetValue(dueText, "01/01/2020");
            ChooseInCombo(Find(dlg, "request-status"), "Enviado");
            Invoke(Find(dlg, "dialog-ok"));
            WaitGoneByName(p, "Novo pedido de remoção");
            var list = Find(main, "request-list");
            WaitUntil(() => list.FindAll(TreeScope.Children, Condition.TrueCondition).Count == 1, "pedido na lista");
        }

        private static void CheckDeadlines(AutomationElement main)
        {
            Select(Find(main, "nav-deadlines"));
            var list = Find(main, "deadlines-list");
            WaitUntil(() => list.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>().Any(e => e.Current.Name.StartsWith("Vencido")), "item vencido");
            Select(Find(main, "nav-home"));
            WaitUntil(() => Find(main, "home-overdue").Current.Name.EndsWith(": 1"), "contador de vencidos = 1");
        }

        private static void CloseAndReopen(Process p, AutomationElement main)
        {
            Select(Find(main, "nav-incidents"));
            SelectIncident(main, Title);
            Select(TabNamed(main, "Detalhes"));
            ChooseInCombo(Find(main, "incident-status"), "Encerrado");
            Invoke(Find(main, "incident-save"));
            PressOk(p, "Caso encerrado");
            Find(main, "incident-closed-note");
            Select(Find(main, "nav-deadlines"));
            Find(main, "deadlines-paused");
            Select(Find(main, "nav-home"));
            WaitUntil(() => Find(main, "home-overdue").Current.Name.EndsWith(": 0"), "caso encerrado não conta como vencido");
            Select(Find(main, "nav-incidents"));
            SelectIncident(main, Title);
            Select(TabNamed(main, "Detalhes"));
            ChooseInCombo(Find(main, "incident-status"), "Aberto");
            Invoke(Find(main, "incident-save"));
            Select(Find(main, "nav-home"));
            WaitUntil(() => Find(main, "home-overdue").Current.Name.EndsWith(": 1"), "reaberto volta a alertar");
        }

        private static void GenerateTemplate(AutomationElement main)
        {
            Select(Find(main, "nav-more"));
            Invoke(Find(main, "nav-templates"));
            SetValue(Find(main, "template-name"), "Pessoa Sintetica");
            Invoke(Find(main, "template-generate"));
            WaitUntil(() =>
            {
                string body = GetValue(Find(main, "template-body"));
                return body.Contains("https://exemplo.invalid/post/1") && body.Contains("Pessoa Sintetica") && body.Contains("Rede Exemplo Editada");
            }, "texto com links, nome e plataforma");
            WaitText(main, "Antes de enviar");
        }

        private static void WebSearch(Process p, AutomationElement main, string imgDir)
        {
            Select(Find(main, "nav-search"));
            Select(Find(main, "search-tab-web"));
            var google = Find(main, "web-engine-google");
            Assert(!google.Current.IsEnabled, "buscador não pode abrir antes de escolher a foto");
            SetValue(Find(main, "web-path"), Path.Combine(imgDir, "web", "foto-com-dados.jpg"));
            Invoke(Find(main, "web-path-use"));
            WaitUntil(() => Find(main, "web-photo-name").Current.Name == "foto-com-dados.jpg", "prévia com nome do arquivo");
            string hidden = Find(main, "web-hidden-data").Current.Name;
            Assert(hidden.Contains("localização") && hidden.Contains("câmera") && hidden.Contains("data"), "dados ocultos não informados: " + hidden);
            Assert(!google.Current.IsEnabled, "buscador não pode abrir sem a confirmação");
            ((TogglePattern)Find(main, "web-confirm").GetCurrentPattern(TogglePattern.Pattern)).Toggle();
            WaitUntil(() => google.Current.IsEnabled, "buscador habilitado após confirmar");

            Invoke(google);
            PressMessageBoxButton(p, "Abrir Google Lens", "7"); // IDNO: nothing opens
            WaitUntil(() => Find(main, "web-status").Current.Name == "Nada foi aberto.", "recusa anunciada");

            Invoke(google);
            PressMessageBoxButton(p, "Abrir Google Lens", "6"); // IDYES (test mode: no real browser)
            WaitUntil(() => Find(main, "web-status").Current.Name.Contains("1 de 4"), "cobertura anunciada");
            var copies = Directory.GetFiles(Path.Combine(_dataDir, "busca-temporaria"), "foto-para-busca.jpg", SearchOption.AllDirectories);
            Assert(copies.Length == 1, "esperada 1 cópia limpa, achadas " + copies.Length);
            string raw = Encoding.ASCII.GetString(File.ReadAllBytes(copies[0]));
            Assert(!raw.Contains("CameraSinteticaZZ") && !raw.Contains("2026:01:02"), "cópia limpa ainda tem metadados");
            Assert(File.ReadAllBytes(Path.Combine(imgDir, "web", "foto-com-dados.jpg")).Length > 0 &&
                   Encoding.ASCII.GetString(File.ReadAllBytes(Path.Combine(imgDir, "web", "foto-com-dados.jpg"))).Contains("CameraSinteticaZZ"), "o original não pode ser alterado");
        }

        private static void WebCreateCase(AutomationElement main)
        {
            SetValue(Find(main, "web-found-links"), "https://exemplo.invalid/foto/9\r\nhttps://exemplo.invalid/foto/9");
            Invoke(Find(main, "web-create-case"));
            var list = Find(main, "incident-list");
            WaitUntil(() => list.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>().Any(e => e.Current.Name.StartsWith("Foto encontrada na internet: foto-com-dados.jpg")), "caso criado pela busca");
            WaitUntil(() => GetValue(Find(main, "incident-links")) == "https://exemplo.invalid/foto/9", "link único no caso");
        }

        private static void CompareImages(AutomationElement main, string imgDir)
        {
            Select(Find(main, "nav-search"));
            Select(Find(main, "search-tab-folder"));
            SetValue(Find(main, "compare-folder"), Path.Combine(imgDir, "pasta"));
            var chk = Find(main, "compare-confirm");
            ((TogglePattern)chk.GetCurrentPattern(TogglePattern.Pattern)).Toggle();
            Invoke(Find(main, "compare-start"));
            WaitUntil(() => Find(main, "compare-status").Current.Name.Contains("analisadas"), "comparação concluída", 60000);
            string status = Find(main, "compare-status").Current.Name;
            Console.WriteLine("      status: " + status);
            Assert(status.StartsWith("6 imagens analisadas") && status.Contains(" 1 grupo de fotos"), "esperado 6 imagens e 1 grupo: " + status);
            Find(main, "compare-lowinfo");
            WaitText(main, "a-girada.png");
            Assert(((TogglePattern)chk.GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState == ToggleState.Off, "confirmação deve ser pedida a cada busca");
        }

        private static void CompareDeep(AutomationElement main, string imgDir)
        {
            Select(Find(main, "nav-search"));
            Select(Find(main, "search-tab-folder"));
            SetValue(Find(main, "compare-folder"), Path.Combine(imgDir, "pasta-ref"));
            SetValue(Find(main, "compare-reference"), Path.Combine(imgDir, "ref", "referencia.jpg"));
            var deep = Find(main, "compare-deep");
            Assert(((TogglePattern)deep.GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState == ToggleState.On, "análise detalhada ligada por padrão");
            ((TogglePattern)Find(main, "compare-confirm").GetCurrentPattern(TogglePattern.Pattern)).Toggle();
            Invoke(Find(main, "compare-start"));
            WaitUntil(() => Find(main, "compare-status").Current.Name.Contains("analisadas"), "análise detalhada concluída", 180000);
            string status = Find(main, "compare-status").Current.Name;
            Console.WriteLine("      status: " + status);
            Assert(status.StartsWith("5 imagens analisadas") && status.Contains("2 cópias encontradas"), "esperado 5 imagens e 2 cópias: " + status);
            Assert(status.Contains("1 sem informação suficiente"), "imagem lisa separada como indecisa: " + status);
            WaitText(main, "recorte-girado.jpg");
            Assert(Find(main, "compare-hit-state-1").Current.Name.StartsWith("Cópia quase certa"), "primeira é a recomprimida: " + Find(main, "compare-hit-state-1").Current.Name);
            Assert(Find(main, "compare-hit-state-2").Current.Name.EndsWith("confira"), "recorte girado pede conferência: " + Find(main, "compare-hit-state-2").Current.Name);
            Find(main, "compare-hit-why-2");
            Find(main, "compare-undecided");
            Assert(Find(main, "compare-caveat").Current.Name.Contains("não reconhece pessoas"), "aviso de limites");
        }

        private const string IntimateCase = "Caso intimo sintetico QZ7";

        private static void IntimateMinor(AutomationElement main)
        {
            Select(Find(main, "nav-search"));
            Select(Find(main, "search-tab-intimate"));
            Find(main, "intimate-age-adult");
            Assert(main.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text)).Cast<AutomationElement>()
                .Any(e => e.Current.Name.Contains("sites adultos") && e.Current.Name.Contains("não procura")), "aviso: a busca local não procura em sites adultos");
            Assert(Unreachable(main, "intimate-name") && Unreachable(main, "intimate-start"), "o fluxo só aparece depois da idade");
            Select(Find(main, "intimate-age-minor"));
            Find(main, "intimate-minor-take-it-down"); Find(main, "intimate-minor-safernet-denuncie"); Find(main, "intimate-minor-safernet-helpline");
            Thread.Sleep(300);
            Assert(Unreachable(main, "intimate-ref-path") && Unreachable(main, "intimate-start") && Unreachable(main, "intimate-create"), "menor: nada de foto nem busca");
            Select(Find(main, "intimate-age-unsure"));
            Find(main, "intimate-minor-take-it-down");
        }

        /// <summary>Absent, or hidden (offscreen) and disabled: neither visible nor usable.</summary>
        private static bool Unreachable(AutomationElement root, string id)
        {
            var e = root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id));
            return e == null || (e.Current.IsOffscreen && !e.Current.IsEnabled);
        }

        private static void IntimateFlow(Process p, AutomationElement main, string imgDir)
        {
            string dat = Path.Combine(_dataDir, "privora.dat");
            DateTime before = File.GetLastWriteTimeUtc(dat);
            Select(Find(main, "intimate-age-adult"));
            SetValue(Find(main, "intimate-name"), IntimateCase);
            SetValue(Find(main, "intimate-ref-path"), Path.Combine(imgDir, "ref", "referencia.jpg"));
            Invoke(Find(main, "intimate-ref-add"));
            var reveal = Find(main, "intimate-ref-reveal-1");
            Assert(reveal.Current.Name.StartsWith("Mostrar"), "prévia desfocada por padrão: " + reveal.Current.Name);
            Invoke(reveal);
            WaitUntil(() => Find(main, "intimate-ref-reveal-1").Current.Name.StartsWith("Desfocar"), "prévia mostrada a pedido");
            Select(Find(main, "nav-home"));
            Select(Find(main, "nav-search"));
            WaitUntil(() => Find(main, "intimate-ref-reveal-1").Current.Name.StartsWith("Mostrar"), "prévia desfocada de novo ao sair e voltar");

            // changing the age by mistake asks before discarding; "Não" keeps everything
            Find(main, "intimate-age-unsure").SetFocus(); // keyboard path: a UIA Select would block on the modal box
            Thread.Sleep(200);
            keybd_event(0x20, 0, 0, UIntPtr.Zero); keybd_event(0x20, 0, 2, UIntPtr.Zero); // Space
            PressMessageBoxButton(p, "Foto íntima", "7"); // IDNO
            WaitUntil(() => ((SelectionItemPattern)Find(main, "intimate-age-adult").GetCurrentPattern(SelectionItemPattern.Pattern)).Current.IsSelected, "idade mantida");
            Find(main, "intimate-ref-reveal-1"); // the reference is still there

            // numbers are never reused after a removal
            SetValue(Find(main, "intimate-ref-path"), Path.Combine(imgDir, "pasta-ref", "outra.jpg"));
            Invoke(Find(main, "intimate-ref-add"));
            Invoke(Find(main, "intimate-ref-remove-2"));
            WaitUntil(() => Unreachable(main, "intimate-ref-reveal-2"), "referência 2 removida");
            SetValue(Find(main, "intimate-ref-path"), Path.Combine(imgDir, "pasta-ref", "outra.jpg"));
            Invoke(Find(main, "intimate-ref-add"));
            Find(main, "intimate-ref-reveal-3");
            Invoke(Find(main, "intimate-ref-remove-3"));
            WaitUntil(() => Unreachable(main, "intimate-ref-reveal-3"), "referência 3 removida");

            SetValue(Find(main, "intimate-folder"), Path.Combine(imgDir, "pasta-ref"));
            Invoke(Find(main, "intimate-start"));
            WaitUntil(() => Find(main, "intimate-status").Current.Name.Contains("analisadas"), "busca local concluída", 180000);
            string status = Find(main, "intimate-status").Current.Name;
            Console.WriteLine("      status: " + status);
            Assert(status.StartsWith("4 imagens analisadas") && status.Contains("2 possíveis cópias") && status.Contains("1 sem informação suficiente"), "esperado 4 imagens da pasta (sem a referência) e 2 possíveis cópias: " + status);
            Assert(Find(main, "intimate-hit-reveal-1").Current.Name.StartsWith("Mostrar"), "resultados também desfocados");
            var unnamed = Find(main, "search-tab-intimate").FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.IsKeyboardFocusableProperty, true))
                .Cast<AutomationElement>().Where(e => string.IsNullOrWhiteSpace(e.Current.Name)).Select(e => e.Current.AutomationId + "/" + e.Current.ControlType.ProgrammaticName).ToList();
            Assert(unnamed.Count == 0, "controles focáveis sem nome acessível: " + string.Join(", ", unnamed));
            Assert(Find(main, "search-tab-intimate").FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, "intimate-hit-yes-2")) != null, "a busca de nomes percorreu os resultados");

            Invoke(Find(main, "intimate-hit-yes-1"));
            WaitUntil(() => Find(main, "intimate-hit-state-1").Current.Name.StartsWith("Confirmada"), "cópia 1 confirmada");
            SetValue(Find(main, "intimate-hit-url-1"), "https://exemplo.invalid/vazamento/qz7");
            ((TogglePattern)Find(main, "intimate-hit-checked-1").GetCurrentPattern(TogglePattern.Pattern)).Toggle();
            Invoke(Find(main, "intimate-hit-url-add-1"));
            WaitText(main, "https://exemplo.invalid/vazamento/qz7 — conferido pela pessoa (abriu o link e viu a imagem)");
            Invoke(Find(main, "intimate-hit-no-2"));
            WaitUntil(() => Find(main, "intimate-hit-state-2").Current.Name.StartsWith("Descartada"), "cópia 2 descartada");
            Assert(File.GetLastWriteTimeUtc(dat) == before, "nada pode ser salvo antes de Criar caso");

            Invoke(Find(main, "intimate-open-google-ncei"));
            PressMessageBoxButton(p, "Abrir site externo", "7"); // IDNO: opened only after the click and the confirmation
            Invoke(Find(main, "intimate-create"));
            // both copies were answered (one confirmed, one discarded): no "sem resposta" warning
            var list = Find(main, "incident-list");
            WaitUntil(() => list.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>().Any(e => e.Current.Name.StartsWith("Proteção de foto: " + IntimateCase)), "caso de proteção criado");
            Assert(!list.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>().Any(e => e.Current.Name.StartsWith("Proteção de foto") && e.Current.Name.Contains(".jpg")), "título do caso de proteção sem nome de arquivo");
            Find(main, "incident-protection");
            Assert(File.GetLastWriteTimeUtc(dat) != before, "caso salvo ao criar");
        }

        private static void DossierExport(Process p, AutomationElement main, string imgDir)
        {
            Invoke(Find(main, "incident-dossier"));
            var esc = WaitWindow(p, "dossier-dialog");
            Find(esc, "dossier-name").SetFocus();
            Thread.Sleep(200);
            keybd_event(0x1B, 0, 0, UIntPtr.Zero); keybd_event(0x1B, 0, 2, UIntPtr.Zero); // Esc cancels
            WaitGone(p, "dossier-dialog");
            Assert(Directory.GetFiles(_exportDir).Length == 0, "Esc não pode gerar arquivo");
            Invoke(Find(main, "incident-dossier"));
            var dlg = WaitWindow(p, "dossier-dialog");
            SetValue(Find(dlg, "dossier-name"), "Pessoa Sintetica QZ7");
            ((TogglePattern)Find(dlg, "dossier-wants-removal").GetCurrentPattern(TogglePattern.Pattern)).Toggle();
            Invoke(Find(dlg, "dialog-ok"));
            PressMessageBoxButton(p, "Exportar dossiê", "6"); // IDYES
            PressOk(p, "Dossiê salvo");
            var files = Directory.GetFiles(_exportDir, "dossie-caso-*.html");
            Assert(files.Length == 1, "esperado 1 dossiê, achados " + files.Length);
            string html = File.ReadAllText(files[0]);
            Assert(html.Contains("Dossiê do caso para advogado") && html.Contains("Pessoa Sintetica QZ7") && html.Contains("Remover o conteúdo"), "dados do formulário no dossiê");
            Assert(html.Contains("Cópias confirmadas pela pessoa") && html.Contains("https://exemplo.invalid/vazamento/qz7"), "cópia confirmada e endereço");
            Assert(!html.Contains("recomprimida") && !html.Contains("recorte-girado") && !html.Contains("referencia.jpg") && !html.Contains(imgDir) && !html.Contains("<img"), "sem nomes, caminhos ou imagens");
            Assert(!Path.GetFileName(files[0]).Contains("QZ7"), "nome do arquivo sem o título do caso");
        }

        private static void BridgeImport(Process p, AutomationElement main)
        {
            // synthetic hand-off, written the way the helper does it (same Windows account, same format)
            var items = new[]
            {
                new Privora.Core.BridgeItem { Url = "https://exemplo.invalid/ponte/pagina-1", Kind = Privora.Core.BridgeKind.Page, Source = "Google Cloud Vision", Title = "Página sintética" },
                new Privora.Core.BridgeItem { Url = "https://exemplo.invalid/ponte/arquivo-2.jpg", Kind = Privora.Core.BridgeKind.File, Source = "Google Cloud Vision" },
                new Privora.Core.BridgeItem { Url = "https://exemplo.invalid/ponte/pagina-3", Kind = Privora.Core.BridgeKind.Page, Source = "Wikimedia Commons" },
            };
            Assert(Privora.Core.ResultBridge.Write(_dataDir, items, DateTime.UtcNow) == 3, "ponte sintética gravada");
            Select(Find(main, "nav-home"));
            Select(Find(main, "nav-incidents"));
            Find(main, "incident-bridge-hint");

            Invoke(Find(main, "incident-import-bridge"));
            var dlg = WaitWindow(p, "bridge-dialog");
            var first = Find(dlg, "bridge-item-1");
            Assert(((TogglePattern)first.GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState == ToggleState.Off, "nada marcado por padrão");
            Assert(first.Current.Name.Contains("pagina-1") && first.Current.Name.Contains("Google Cloud Vision"), "nome acessível com endereço e fonte: " + first.Current.Name);
            Invoke(Find(dlg, "dialog-cancel"));
            WaitGone(p, "bridge-dialog");
            Assert(Privora.Core.ResultBridge.Exists(_dataDir), "Cancelar guarda para depois");

            Invoke(Find(main, "incident-import-bridge"));
            dlg = WaitWindow(p, "bridge-dialog");
            ((TogglePattern)Find(dlg, "bridge-item-1").GetCurrentPattern(TogglePattern.Pattern)).Toggle();
            ((TogglePattern)Find(dlg, "bridge-item-2").GetCurrentPattern(TogglePattern.Pattern)).Toggle();
            Invoke(Find(dlg, "dialog-ok"));
            PressOk(p, "Importar do auxiliar");
            Assert(!Privora.Core.ResultBridge.Exists(_dataDir), "arquivo da ponte apagado depois da importação");
            var list = Find(main, "incident-unchecked-list");
            WaitUntil(() => list.FindAll(TreeScope.Children, Condition.TrueCondition).Count == 2, "dois endereços a conferir");
            Assert(!Find(main, "incident-links").Current.Name.Contains("ponte") && !((ValuePattern)Find(main, "incident-links").GetCurrentPattern(ValuePattern.Pattern)).Current.Value.Contains("ponte"),
                "importados não entram nos endereços do caso");

            var item = list.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>().First(e => e.Current.Name.Contains("pagina-1"));
            ((SelectionItemPattern)item.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
            Invoke(Find(main, "incident-unchecked-ok"));
            PressMessageBoxButton(p, "Confirmar", "6"); // IDYES
            WaitUntil(() => ((ValuePattern)Find(main, "incident-links").GetCurrentPattern(ValuePattern.Pattern)).Current.Value.Contains("https://exemplo.invalid/ponte/pagina-1"), "conferido passa aos endereços do caso");
            WaitUntil(() => Find(main, "incident-unchecked-list").FindAll(TreeScope.Children, Condition.TrueCondition).Count == 1, "um ainda a conferir");
        }

        private static void RemovalChecklistSteps(Process p, AutomationElement main)
        {
            Select(TabNamed(main, "Pedidos"));
            WaitUntil(() => Find(main, "checklist-progress").Current.Name.StartsWith("Checklist de remoção: 0 de 5"), "checklist com 5 passos");
            Find(main, "checklist-open-google-ncei"); Find(main, "checklist-open-safernet-denuncie"); Find(main, "checklist-template-art21");
            Assert(Unreachable(main, "checklist-open-plataforma") && Unreachable(main, "checklist-open-art21"), "sem link inventado para plataforma e art. 21");
            Invoke(Find(main, "checklist-open-stopncii"));
            PressMessageBoxButton(p, "Abrir site externo", "7"); // IDNO: nothing opens without the confirmation
            Invoke(Find(main, "checklist-register-google-ncei"));
            var dlg = WaitWindowByName(p, "Novo pedido de remoção");
            string channel = ((ValuePattern)Find(dlg, "request-channel").GetCurrentPattern(ValuePattern.Pattern)).Current.Value;
            Assert(channel.StartsWith("Google"), "canal preenchido pelo passo: " + channel);
            Invoke(Find(dlg, "dialog-ok"));
            WaitGoneByName(p, "Novo pedido de remoção");
            WaitUntil(() => Find(main, "checklist-progress").Current.Name.StartsWith("Checklist de remoção: 1 de 5"), "um passo registrado");
            Assert(Find(main, "checklist-state-google-ncei").Current.Name.StartsWith("Registrado"), "passo marcado como registrado");
            Assert(Unreachable(main, "checklist-register-google-ncei"), "passo registrado não pede de novo");
            WaitUntil(() => Find(main, "request-list").FindAll(TreeScope.Children, Condition.TrueCondition).Count == 1, "pedido na lista");
        }

        private static void EvidenceGuidePage(AutomationElement main)
        {
            Select(Find(main, "nav-more"));
            Invoke(Find(main, "nav-evidence-guide"));
            WaitText(main, "Antes de denunciar, registre");
            WaitText(main, "Prova mais forte");
            Invoke(Find(main, "back-more"));
        }

        private const string TestPwd = "senha-sintetica-E2E-QW9";

        private static void PasswordAndBackup(Process p, AutomationElement main)
        {
            Select(Find(main, "nav-more"));
            Invoke(Find(main, "nav-privacy"));
            Invoke(Find(main, "privacy-license"));
            var lic = WaitWindow(p, "license-window");
            string licText = GetValue(Find(lic, "license-text"));
            Assert(licText.Contains("GNU GENERAL PUBLIC LICENSE") && licText.Contains("Version 3, 29 June 2007"), "texto da GPL-3.0 instalado e exibido");
            ((WindowPattern)lic.GetCurrentPattern(WindowPattern.Pattern)).Close();
            WaitGone(p, "license-window");
            Invoke(Find(main, "privacy-password-set"));
            var dlg = WaitWindow(p, "password-dialog");
            SetValue(Find(dlg, "password-new"), TestPwd);
            SetValue(Find(dlg, "password-confirm"), TestPwd);
            ((TogglePattern)Find(dlg, "password-ack").GetCurrentPattern(TogglePattern.Pattern)).Toggle();
            Invoke(Find(dlg, "dialog-ok"));
            PressOk(p, "Senha do Privora");
            Find(main, "privacy-password-change");
            WaitUntil(() => Find(main, "privacy-password-status").Current.Name.StartsWith("Ativada"), "senha ativada");
            byte[] head = File.ReadAllBytes(Path.Combine(_dataDir, "privora.dat")).Take(4).ToArray();
            Assert(Encoding.ASCII.GetString(head) == "PRV2", "arquivo gravado no formato com senha");

            Invoke(Find(main, "privacy-backup"));
            dlg = WaitWindow(p, "password-dialog");
            SetValue(Find(dlg, "password-current"), "senha-errada-QW9");
            SetValue(Find(dlg, "password-new"), "backup-sintetico-QW9");
            SetValue(Find(dlg, "password-confirm"), "backup-sintetico-QW9");
            ((TogglePattern)Find(dlg, "password-ack").GetCurrentPattern(TogglePattern.Pattern)).Toggle();
            Invoke(Find(dlg, "dialog-ok"));
            PressOk(p, "Confira os dados"); // "A senha atual não confere."
            Assert(Directory.GetFiles(_exportDir, "privora-backup-*.prvbak").Length == 0, "sem a senha atual, nenhum backup");
            SetValue(Find(dlg, "password-current"), TestPwd);
            Assert(((TogglePattern)Find(dlg, "password-option").GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState == ToggleState.Off, "pastas de fora por padrão");
            SetValue(Find(dlg, "password-new"), "backup-sintetico-QW9");
            SetValue(Find(dlg, "password-confirm"), "backup-sintetico-QW9");
            Invoke(Find(dlg, "dialog-ok"));
            PressOk(p, "Backup criado");
            var baks = Directory.GetFiles(_exportDir, "privora-backup-*.prvbak");
            Assert(baks.Length == 1, "um backup no diretório de teste");
            string raw = Encoding.UTF8.GetString(File.ReadAllBytes(baks[0]));
            Assert(!raw.Contains("QX7") && !raw.Contains("QZ7") && !raw.Contains("exemplo.invalid"), "backup cifrado");

            Invoke(Find(main, "privacy-restore"));
            dlg = WaitWindow(p, "password-dialog");
            SetValue(Find(dlg, "password-single"), "senha-errada-QW9");
            Invoke(Find(dlg, "dialog-ok"));
            WaitGone(p, "password-dialog");
            PressOk(p, "Restaurar backup"); // "Senha incorreta ou arquivo alterado. Nada foi restaurado."

            Invoke(Find(main, "privacy-restore"));
            dlg = WaitWindow(p, "password-dialog");
            SetValue(Find(dlg, "password-single"), "backup-sintetico-QW9");
            Invoke(Find(dlg, "dialog-ok"));
            WaitGone(p, "password-dialog");
            var box = WaitWindowByName(p, "Restaurar backup");
            string text = string.Join(" ", box.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text)).Cast<AutomationElement>().Select(e => e.Current.Name));
            Assert(text.StartsWith("0 caso(s) restaurado(s)"), "nada duplicado: " + text);
            PressOk(p, "Restaurar backup");
        }

        private static void ForgotAndRecover()
        {
            var seed = new Privora.Core.AppData();
            seed.Settings.OnboardingCompleted = true;
            seed.Incidents.Add(new Privora.Core.Incident { Title = "Caso guardado sintético QF7" });
            new Privora.Core.SecureStore(_dataDir).SetPassword(seed, TestPwd);

            var p = Launch();
            try
            {
                var dlg = WaitWindow(p, "unlock-dialog");
                Invoke(Find(dlg, "unlock-forgot"));
                PressMessageBoxButton(p, "Esqueci a senha", "6"); // IDYES: set the file aside, start empty
                var main = WaitWindow(p, "privora-main");
                Assert(new Privora.Core.SecureStore(_dataDir).ParkedFiles().Count == 1, "arquivo guardado, não apagado");
                PressMessageBoxButton(p, "Dados guardados à parte", "6"); // warning at opening; Yes opens Privacidade
                Invoke(Find(main, "privacy-parked-recover-1"));
                var pw = WaitWindow(p, "password-dialog");
                SetValue(Find(pw, "password-single"), TestPwd);
                Invoke(Find(pw, "dialog-ok"));
                WaitGone(p, "password-dialog");
                PressMessageBoxButton(p, "Recuperar casos", "6"); // recovered; Yes deletes the parked file
                WaitUntil(() => new Privora.Core.SecureStore(_dataDir).ParkedFiles().Count == 0, "arquivo guardado apagado depois de recuperar");
                Select(Find(main, "nav-incidents"));
                var list = Find(main, "incident-list");
                WaitUntil(() => list.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>().Any(e => e.Current.Name.StartsWith("Caso guardado sintético QF7")), "caso recuperado");
                CloseApp(p, main);
            }
            finally { if (!p.HasExited) p.Kill(); }
        }

        private static void UnlockAtStart(Process p)
        {
            var dlg = WaitWindow(p, "unlock-dialog");
            Assert(FindWindow(p, "privora-main") == null, "a janela principal só abre depois da senha");
            SetValue(Find(dlg, "unlock-password"), "senha-errada-QW9");
            Invoke(Find(dlg, "dialog-ok"));
            WaitUntil(() => Find(dlg, "unlock-error").Current.Name.StartsWith("Senha incorreta"), "senha errada recusada");
            Assert(FindWindow(p, "privora-main") == null, "senha errada não abre");
            SetValue(Find(dlg, "unlock-password"), TestPwd);
            Invoke(Find(dlg, "dialog-ok"));
            WaitGone(p, "unlock-dialog");
        }

        private static void ReminderOnOpen(Process p, AutomationElement main)
        {
            var box = WaitWindowByName(p, "Lembrete de prazos");
            string text = string.Join(" ", box.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text)).Cast<AutomationElement>().Select(e => e.Current.Name));
            Assert(text.Contains("prazo vencido"), "contagem de vencidos: " + text);
            Assert(!text.Contains(Title) && !text.Contains("PROTO") && !text.Contains("Formulário da Rede"), "sem título de caso nem canal");
            PressMessageBoxButton(p, "Lembrete de prazos", "7"); // IDNO
            Select(Find(main, "nav-deadlines"));
            Assert(((TogglePattern)Find(main, "deadlines-remind").GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState == ToggleState.On, "lembrete ligado por padrão e desligável");
        }

        private static void CheckPersisted(Process p, AutomationElement main)
        {
            Thread.Sleep(800);
            Assert(FindWindow(p, "onboarding") == null, "onboarding não deveria reaparecer");
            Select(Find(main, "nav-incidents"));
            var list = Find(main, "incident-list");
            WaitUntil(() => list.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>().Any(e => e.Current.Name.StartsWith(Title)), "incidente persistido");
            Assert(!list.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>().Any(e => e.Current.Name.StartsWith("Para excluir")), "excluído não deve voltar");
            SelectIncident(main, Title);
            WaitUntil(() => GetValue(Find(main, "incident-platform")) == "Rede Exemplo Editada", "edição persistida");
        }

        private static void CheckEncrypted()
        {
            byte[] raw = File.ReadAllBytes(Path.Combine(_dataDir, "privora.dat"));
            string s = Encoding.UTF8.GetString(raw) + Encoding.Unicode.GetString(raw);
            Assert(!s.Contains("QX7") && !s.Contains("QZ7") && !s.Contains("exemplo.invalid") && !s.Contains("PROTO-123") && !s.Contains("referencia.jpg"), "texto claro encontrado no arquivo de dados");
        }

        private static void WipeAll(Process p, AutomationElement main)
        {
            Select(Find(main, "nav-more"));
            Invoke(Find(main, "nav-privacy"));
            Invoke(Find(main, "privacy-wipe"));
            var cancelDlg = WaitWindowByName(p, "Apagar todos os dados");
            Invoke(Find(cancelDlg, "dialog-cancel"));
            WaitGoneByName(p, "Apagar todos os dados");
            Assert(File.Exists(Path.Combine(_dataDir, "privora.dat")), "Cancelar não pode apagar");
            Invoke(Find(main, "privacy-wipe"));
            var dlg = WaitWindowByName(p, "Apagar todos os dados");
            var ok = Find(dlg, "dialog-ok");
            Assert(!ok.Current.IsEnabled, "confirmar deve estar desabilitado antes de digitar");
            SetValue(Find(dlg, "confirm-input"), "APAGAR");
            WaitUntil(() => ok.Current.IsEnabled, "confirmar habilitado");
            Invoke(ok);
            var box = WaitWindowByName(p, "Dados apagados");
            var okBtn = box.FindFirst(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button), new PropertyCondition(AutomationElement.NameProperty, "OK")));
            Invoke(okBtn);
            WaitGoneByName(p, "Dados apagados");
        }

        private static void CloseApp(Process p, AutomationElement main)
        {
            ((WindowPattern)main.GetCurrentPattern(WindowPattern.Pattern)).Close();
            Assert(p.WaitForExit(10000), "processo não encerrou");
            Assert(p.ExitCode == 0, "código de saída " + p.ExitCode);
        }

        // ---------- infrastructure ----------

        private static Process Launch()
        {
            var psi = new ProcessStartInfo(_exe) { UseShellExecute = false };
            psi.EnvironmentVariables["PRIVORA_DATA_DIR"] = _dataDir;
            psi.EnvironmentVariables["PRIVORA_TEST_MODE"] = "1";
            psi.EnvironmentVariables["PRIVORA_TEST_NO_BROWSER"] = "1"; // never open a real browser, Explorer or clipboard
            psi.EnvironmentVariables["PRIVORA_TEST_EXPORT_DIR"] = _exportDir; // exports skip the Windows save dialog
            var p = Process.Start(psi);
            p.WaitForInputIdle(15000);
            return p;
        }

        private static void Step(string name, Action a)
        {
            var sw = Stopwatch.StartNew();
            try { a(); _pass++; Console.WriteLine("PASS  " + name + "  (" + sw.ElapsedMilliseconds + " ms)"); }
            catch (Exception ex) { _fail++; Console.WriteLine("FAIL  " + name + "  -> " + ex.Message); throw; }
        }

        private static void Assert(bool c, string msg) { if (!c) throw new Exception(msg); }

        // Searches only inside the app's own top-level windows. A Descendants search from the desktop root walks every
        // open program and took ~12 s per attempt on a busy desktop, which made waits time out.
        private static AutomationElement FindInProcess(Process p, Condition cond)
        {
            var tops = AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, p.Id));
            foreach (AutomationElement top in tops)
            {
                var hit = top.FindFirst(TreeScope.Element | TreeScope.Descendants, cond);
                if (hit != null) return hit;
            }
            return null;
        }

        private static AutomationElement FindWindow(Process p, string automationId)
        {
            return FindInProcess(p, new PropertyCondition(AutomationElement.AutomationIdProperty, automationId));
        }

        private static AutomationElement FindWindowByName(Process p, string name)
        {
            return FindInProcess(p, new AndCondition(new PropertyCondition(AutomationElement.NameProperty, name),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Window)));
        }

        private static AutomationElement WaitWindow(Process p, string id)
        {
            try { return WaitUntilFound(() => FindWindow(p, id), "janela " + id); }
            catch (TimeoutException) { Console.WriteLine(DescribeWindows(p)); throw; }
        }

        // Diagnostic only: which top-level windows the app shows when an expected one is missing.
        private static string DescribeWindows(Process p)
        {
            var sb = new System.Text.StringBuilder();
            try
            {
                p.Refresh();
                sb.Append("      diagnóstico: processo " + (p.HasExited ? "encerrado (código " + p.ExitCode + ")" : "ativo"));
                if (!p.HasExited)
                {
                    var ws = AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, p.Id));
                    sb.Append(", " + ws.Count + " janela(s)");
                    foreach (AutomationElement w in ws)
                    {
                        sb.Append(Environment.NewLine + "        janela '" + w.Current.Name + "' id='" + w.Current.AutomationId + "'");
                        var texts = w.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text));
                        int n = 0;
                        foreach (AutomationElement t in texts) { if (n++ >= 6) break; sb.Append(Environment.NewLine + "          texto: " + t.Current.Name); }
                    }
                }
            }
            catch (Exception ex) { sb.Append(" (falha no diagnóstico: " + ex.GetType().Name + ")"); }
            return sb.ToString();
        }
        private static AutomationElement WaitWindowByName(Process p, string name) { return WaitUntilFound(() => FindWindowByName(p, name), "janela " + name); }
        private static void WaitGone(Process p, string id) { WaitUntil(() => FindWindow(p, id) == null, "fechar " + id); }
        private static void WaitGoneByName(Process p, string name) { WaitUntil(() => FindWindowByName(p, name) == null, "fechar " + name); }

        private static AutomationElement Find(AutomationElement root, string id)
        {
            return WaitUntilFound(() => root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id)), "elemento " + id);
        }

        private static void WaitText(AutomationElement root, string text)
        {
            WaitUntilFound(() => root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, text)), "texto \"" + text + "\"");
        }

        private static AutomationElement WaitUntilFound(Func<AutomationElement> f, string what)
        {
            AutomationElement e = null;
            WaitUntil(() => (e = f()) != null, what);
            return e;
        }

        private static void WaitUntil(Func<bool> cond, string what, int timeoutMs = 10000)
        {
            var sw = Stopwatch.StartNew();
            Exception last = null;
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                try { if (cond()) return; }
                catch (ElementNotAvailableException ex) { last = ex; }
                catch (InvalidOperationException ex) { last = ex; }
                Thread.Sleep(150);
            }
            throw new TimeoutException("Tempo esgotado aguardando: " + what + (last != null ? " (" + last.GetType().Name + ")" : ""));
        }

        private static void Invoke(AutomationElement e) { ((InvokePattern)e.GetCurrentPattern(InvokePattern.Pattern)).Invoke(); Thread.Sleep(250); }
        private static void Select(AutomationElement e) { ((SelectionItemPattern)e.GetCurrentPattern(SelectionItemPattern.Pattern)).Select(); Thread.Sleep(250); }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

        /// <summary>WPF runs SelectionItemPattern.Select synchronously; if it opens a modal box, the whole UIA provider
        /// is blocked until the box closes. Navigation that may open a modal is therefore triggered with the real
        /// keyboard shortcut (Ctrl+digit) on the focused element.</summary>
        private static void CtrlDigit(AutomationElement focusTarget, int digit)
        {
            focusTarget.SetFocus();
            Thread.Sleep(200);
            const uint Up = 2;
            byte vk = (byte)(0x30 + digit);
            keybd_event(0x11, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, Up, UIntPtr.Zero);
            keybd_event(0x11, 0, Up, UIntPtr.Zero);
        }
        private static void SetValue(AutomationElement e, string v) { ((ValuePattern)e.GetCurrentPattern(ValuePattern.Pattern)).SetValue(v); Thread.Sleep(100); }
        private static string GetValue(AutomationElement e) { return ((ValuePattern)e.GetCurrentPattern(ValuePattern.Pattern)).Current.Value; }

        private static void MakeImages(string dir)
        {
            string folder = Path.Combine(dir, "pasta"), web = Path.Combine(dir, "web");
            Directory.CreateDirectory(folder);
            Directory.CreateDirectory(web);
            var a = Render(1); var b = Render(2);
            File.WriteAllBytes(Path.Combine(folder, "a.png"), Png(a));
            File.WriteAllBytes(Path.Combine(folder, "a-copia.png"), Png(a));
            File.WriteAllBytes(Path.Combine(folder, "a-menor.png"), Png(new TransformedBitmap(a, new ScaleTransform(0.5, 0.5))));
            File.WriteAllBytes(Path.Combine(folder, "a-girada.png"), Png(new TransformedBitmap(a, new RotateTransform(90))));
            File.WriteAllBytes(Path.Combine(folder, "b.png"), Png(b));
            File.WriteAllBytes(Path.Combine(folder, "lisa.png"), Png(Flat()));
            // reference search with the detailed analysis: a textured synthetic scene and modified versions of it
            string refDir = Path.Combine(dir, "ref"), refFolder = Path.Combine(dir, "pasta-ref");
            Directory.CreateDirectory(refDir);
            Directory.CreateDirectory(refFolder);
            var t = Textured(41, 800, 600);
            File.WriteAllBytes(Path.Combine(refDir, "referencia.jpg"), Jpeg(t, 92));
            File.WriteAllBytes(Path.Combine(refFolder, "recomprimida.jpg"), Jpeg(new TransformedBitmap(t, new ScaleTransform(0.7, 0.7)), 45));
            File.WriteAllBytes(Path.Combine(refFolder, "recorte-girado.jpg"), Jpeg(RotateFree(new CroppedBitmap(t, new Int32Rect(160, 120, 440, 330)), 20), 85));
            File.WriteAllBytes(Path.Combine(refFolder, "outra.jpg"), Jpeg(Textured(999, 800, 600), 90));
            File.WriteAllBytes(Path.Combine(refFolder, "lisa.png"), Png(Flat()));
            // synthetic photo with fake EXIF (camera, GPS, date) for the web search flow
            var md = new BitmapMetadata("jpg");
            md.SetQuery("/app1/ifd/{ushort=271}", "CameraSinteticaZZ");
            md.SetQuery("/app1/ifd/gps/{ushort=1}", "S");
            md.SetQuery("/app1/ifd/exif/{ushort=36867}", "2026:01:02 10:00:00");
            var enc = new JpegBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(Render(3), null, md, null));
            using (var fs = File.Create(Path.Combine(web, "foto-com-dados.jpg"))) enc.Save(fs);
        }

        private static byte[] Jpeg(BitmapSource s, int q)
        {
            var enc = new JpegBitmapEncoder { QualityLevel = q };
            enc.Frames.Add(BitmapFrame.Create(s));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }

        private static BitmapSource RotateFree(BitmapSource s, double degrees)
        {
            int w = s.PixelWidth, h = s.PixelHeight;
            double r = degrees * Math.PI / 180, cw = Math.Abs(w * Math.Cos(r)) + Math.Abs(h * Math.Sin(r)), ch = Math.Abs(w * Math.Sin(r)) + Math.Abs(h * Math.Cos(r));
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, cw, ch));
                dc.PushTransform(new RotateTransform(degrees, cw / 2, ch / 2));
                dc.DrawImage(s, new Rect((cw - w) / 2, (ch - h) / 2, w, h));
                dc.Pop();
            }
            var rtb = new RenderTargetBitmap((int)Math.Ceiling(cw), (int)Math.Ceiling(ch), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            return rtb;
        }

        /// <summary>Shapes over a smooth random texture (same recipe as the unit tests): enough detail for local features.</summary>
        private static BitmapSource Textured(int seed, int width, int height)
        {
            var rnd = new Random(seed ^ 0x5bd1e995);
            int gs = 12, gw = width / gs + 2, gh = height / gs + 2;
            var grid = new double[gw * gh];
            for (int i = 0; i < grid.Length; i++) grid[i] = rnd.NextDouble();
            var px = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    double gx = (double)x / gs, gy = (double)y / gs;
                    int ix = (int)gx, iy = (int)gy;
                    double fx = gx - ix, fy = gy - iy;
                    double n = (grid[iy * gw + ix] * (1 - fx) + grid[iy * gw + ix + 1] * fx) * (1 - fy) + (grid[(iy + 1) * gw + ix] * (1 - fx) + grid[(iy + 1) * gw + ix + 1] * fx) * fy;
                    int p = (y * width + x) * 4;
                    byte v = (byte)(40 + 170 * n);
                    px[p] = v; px[p + 1] = (byte)(255 - v); px[p + 2] = (byte)(v / 2 + 60); px[p + 3] = 255;
                }
            var bg = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, px, width * 4);
            var shapes = new Random(seed);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawImage(bg, new Rect(0, 0, width, height));
                dc.PushOpacity(0.55);
                dc.DrawRectangle(new LinearGradientBrush(RandomColor(shapes), RandomColor(shapes), shapes.Next(360)), null, new Rect(0, 0, width, height));
                for (int i = 0; i < 18; i++)
                {
                    var brush = new SolidColorBrush(RandomColor(shapes));
                    double x = shapes.NextDouble() * width, y = shapes.NextDouble() * height;
                    double w = (0.05 + shapes.NextDouble() * 0.3) * width, h = (0.05 + shapes.NextDouble() * 0.3) * height;
                    if (shapes.Next(2) == 0) dc.DrawRectangle(brush, null, new Rect(x - w / 2, y - h / 2, w, h));
                    else dc.DrawEllipse(brush, null, new Point(x, y), w / 2, h / 2);
                }
                dc.Pop();
            }
            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            return rtb;
        }

        private static Color RandomColor(Random r) { return Color.FromRgb((byte)r.Next(256), (byte)r.Next(256), (byte)r.Next(256)); }

        private static BitmapSource Flat()
        {
            var px = new byte[64 * 48 * 3];
            for (int i = 0; i < px.Length; i += 3) { px[i] = 180; px[i + 1] = 120; px[i + 2] = 60; }
            return BitmapSource.Create(64, 48, 96, 96, PixelFormats.Bgr24, null, px, 64 * 3);
        }

        private static BitmapSource Render(int seed)
        {
            var rnd = new Random(seed);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb((byte)rnd.Next(256), (byte)rnd.Next(256), (byte)rnd.Next(256))), null, new Rect(0, 0, 400, 300));
                for (int i = 0; i < 15; i++)
                    dc.DrawEllipse(new SolidColorBrush(Color.FromRgb((byte)rnd.Next(256), (byte)rnd.Next(256), (byte)rnd.Next(256))), null,
                        new Point(rnd.Next(400), rnd.Next(300)), 10 + rnd.Next(80), 10 + rnd.Next(60));
            }
            var rtb = new RenderTargetBitmap(400, 300, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            return rtb;
        }

        private static byte[] Png(BitmapSource s)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(s));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }

        private static void TryDelete(string d) { try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch { } }
    }
}
