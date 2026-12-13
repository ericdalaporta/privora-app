using System;
using System.Windows.Input;
using Microsoft.Win32;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Privora.Core;
using Privora.Core.Imaging;

namespace Privora.App
{
    public sealed class HomePage : IPage
    {
        private readonly MainWindow _main;
        private readonly StackPanel _root = new StackPanel();
        private readonly FrameworkElement _view;

        public HomePage(MainWindow main) { _main = main; _view = Ui.PageFrame(_root); }
        public FrameworkElement View { get { return _view; } }
        public bool CanLeave() { return true; }

        public void Refresh()
        {
            _root.Children.Clear();
            var data = _main.State.Data;
            var deadlines = Deadlines.Compute(data, DateTime.Today, data.Settings.UpcomingDeadlineDays);
            int active = data.Incidents.Count(i => i.IsActive);
            int overdue = deadlines.Count(d => d.State == DeadlineState.Overdue);
            int soon = deadlines.Count(d => d.State == DeadlineState.DueToday || d.State == DeadlineState.Upcoming);

            _root.Children.Add(Ui.H1("O que você precisa agora?"));
            _root.Children.Add(Ui.Muted("Escolha um caminho. O que você registra fica cifrado neste computador."));

            var grid = Ui.EqualColumns(3);
            grid.Margin = new Thickness(0, 18, 0, 0);

            var search = Ui.Tile("Buscar por imagem", "Veja se uma foto sua aparece em outros sites ou ache cópias dela nas suas pastas.",
                "Começar uma busca", Theme.Accent, "home-search", delegate { _main.Navigate("search"); });
            string casesStatus = active == 0 ? "Nenhum caso aberto" : active == 1 ? "1 caso aberto" : active + " casos abertos";
            var cases = Ui.Tile("Meus casos", "Guarde o que aconteceu, os links e os pedidos de remoção em um só lugar.",
                casesStatus, Theme.Text, "home-cases", "home-active", "Casos abertos: " + active, delegate { _main.Navigate("incidents"); });
            string dlStatus; Brush dlBrush;
            if (overdue > 0) { dlStatus = overdue == 1 ? "1 prazo vencido" : overdue + " prazos vencidos"; dlBrush = Theme.Danger; }
            else if (soon > 0) { dlStatus = soon == 1 ? "1 vence em breve" : soon + " vencem em breve"; dlBrush = Theme.Warn; }
            else { dlStatus = "Nada vencendo"; dlBrush = Theme.Success; }
            var dl = Ui.Tile("Prazos", "Acompanhe as datas-limite dos pedidos que você enviou.",
                dlStatus, dlBrush, "home-deadlines", "home-overdue", "Prazos vencidos: " + overdue, delegate { _main.Navigate("deadlines"); });
            Grid.SetColumn(cases, 2); Grid.SetColumn(dl, 4);
            grid.Children.Add(search); grid.Children.Add(cases); grid.Children.Add(dl);
            _root.Children.Add(grid);
            var soonText = new TextBlock { Visibility = Visibility.Collapsed };
            AutomationProperties.SetAutomationId(soonText, "home-soon");
            AutomationProperties.SetName(soonText, "Vencem em breve: " + soon);
            _root.Children.Add(soonText);

            // next steps: only what needs attention
            var next = deadlines.Where(d => d.State != DeadlineState.Later).Take(3).ToList();
            _root.Children.Add(Ui.H2("Próximos passos"));
            if (data.Incidents.Count == 0)
            {
                _root.Children.Add(Ui.P("Ainda não há nada registrado. Se encontrou uma foto sua em algum site, crie um caso e cole os links. Se quer descobrir onde ela aparece, comece pela busca."));
                _root.Children.Add(Ui.Row(Ui.Primary("Criar meu primeiro caso", "home-new-incident", delegate { _main.StartNewIncident(); }),
                                          Ui.Secondary("Buscar uma foto", null, delegate { _main.Navigate("search"); })));
            }
            else if (next.Count == 0)
            {
                _root.Children.Add(Ui.P("Nenhum prazo precisa de atenção agora. Quando receber uma resposta de uma plataforma, registre-a no caso."));
                _root.Children.Add(Ui.Row(Ui.Secondary("Novo caso", "home-new-incident", delegate { _main.StartNewIncident(); })));
            }
            else
            {
                foreach (var d in next)
                {
                    string incId = d.Incident.Id;
                    var open = Ui.Secondary("Abrir caso", null, delegate { _main.OpenIncident(incId); });
                    AutomationProperties.SetName(open, "Abrir caso " + d.Incident.Title);
                    var dp = new DockPanel();
                    DockPanel.SetDock(open, Dock.Right);
                    dp.Children.Add(open);
                    var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    txt.Children.Add(Ui.Strong(Deadlines.Describe(d) + ": " + (d.Request.Channel.Length > 0 ? d.Request.Channel : "pedido sem canal")));
                    txt.Children.Add(Ui.Muted(d.State == DeadlineState.Overdue
                        ? "Caso \"" + d.Incident.Title + "\". Envie um acompanhamento (Mais > Modelos de texto) ou registre a resposta."
                        : "Caso \"" + d.Incident.Title + "\". Prazo em " + Labels.Date(d.DueOn) + "."));
                    dp.Children.Add(txt);
                    _root.Children.Add(Ui.Card(dp));
                }
            }
            int paused = Deadlines.PausedByClosedCases(data);
            if (paused > 0)
                _root.Children.Add(Ui.Muted(paused + (paused == 1 ? " pedido pendente está" : " pedidos pendentes estão") + " em casos encerrados e não gera alertas."));

            var foot = Ui.Muted("O Privora não vigia a internet, não envia nada por você e não garante remoções. Ele ajuda você a agir e a não perder prazos.");
            foot.Margin = new Thickness(0, 28, 0, 0);
            _root.Children.Add(foot);
        }
    }

    public sealed class DeadlinesPage : IPage
    {
        private readonly MainWindow _main;
        private readonly StackPanel _root = new StackPanel();
        private readonly FrameworkElement _view;

        public DeadlinesPage(MainWindow main) { _main = main; _view = Ui.PageFrame(_root); }
        public FrameworkElement View { get { return _view; } }
        public bool CanLeave() { return true; }

        public void Refresh()
        {
            _root.Children.Clear();
            _root.Children.Add(Ui.H1("Prazos"));
            _root.Children.Add(Ui.Muted("Datas-limite que você registrou nos pedidos de remoção. O Privora não consulta as plataformas."));
            var data = _main.State.Data;
            var remind = new CheckBox { Content = "Lembrar dos prazos ao abrir o Privora (uma vez por dia, só com a quantidade)", IsChecked = !data.Settings.RemindersOff, Margin = new Thickness(0, 8, 0, 0) };
            AutomationProperties.SetAutomationId(remind, "deadlines-remind");
            remind.Click += delegate { data.Settings.RemindersOff = remind.IsChecked != true; _main.State.Save(); };
            _root.Children.Add(remind);
            var list = Deadlines.Compute(data, DateTime.Today, data.Settings.UpcomingDeadlineDays);
            int paused = Deadlines.PausedByClosedCases(data);
            if (list.Count == 0)
            {
                _root.Children.Add(Ui.Empty("Nenhum prazo para acompanhar",
                    "Quando você enviar um pedido de remoção, registre-o no caso com a data-limite. Ele aparece aqui, do mais urgente para o menos urgente.",
                    Ui.Primary("Abrir Meus casos", "deadlines-open-cases", delegate { _main.Navigate("incidents"); })));
            }
            else
            {
                var lb = new ListBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, Margin = new Thickness(0, 12, 0, 0) };
                ScrollViewer.SetHorizontalScrollBarVisibility(lb, ScrollBarVisibility.Disabled);
                AutomationProperties.SetName(lb, "Lista de prazos, do mais urgente ao menos urgente");
                AutomationProperties.SetAutomationId(lb, "deadlines-list");
                foreach (var d in list)
                {
                    Brush fg = d.State == DeadlineState.Overdue ? Theme.Danger : (d.State == DeadlineState.Later ? Theme.Muted : Theme.Warn);
                    Brush bg = d.State == DeadlineState.Overdue ? Theme.DangerSoft : (d.State == DeadlineState.Later ? Theme.Page : Theme.WarnSoft);
                    string status = Deadlines.Describe(d);
                    var row = new DockPanel();
                    string incId = d.Incident.Id;
                    var open = Ui.Secondary("Abrir caso", null, delegate { _main.OpenIncident(incId); });
                    AutomationProperties.SetName(open, "Abrir caso " + d.Incident.Title);
                    DockPanel.SetDock(open, Dock.Right);
                    row.Children.Add(open);
                    open.VerticalAlignment = VerticalAlignment.Center;
                    var info = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
                    var top = new StackPanel { Orientation = Orientation.Horizontal };
                    top.Children.Add(Ui.Badge(status, fg, bg));
                    top.Children.Add(Ui.Strong((d.Request.Channel.Length > 0 ? d.Request.Channel : "Pedido sem canal") + ", prazo " + Labels.Date(d.DueOn)));
                    info.Children.Add(top);
                    info.Children.Add(Ui.Muted("Caso: " + (d.Incident.Title.Length > 0 ? d.Incident.Title : "(sem nome)") + ". Situação do pedido: " + Labels.Of(d.Request.Status) + (d.Request.Protocol.Length > 0 ? ". Protocolo " + d.Request.Protocol : "") + "."));
                    if (d.State == DeadlineState.Overdue)
                        info.Children.Add(Ui.Muted("Próximo passo: envie um acompanhamento ou procure apoio em Canais de ajuda."));
                    row.Children.Add(info);
                    lb.Items.Add(Ui.ListItem(status + ", " + d.Request.Channel + ", caso " + d.Incident.Title, Ui.Card(row), d));
                }
                _root.Children.Add(lb);
            }
            if (paused > 0)
            {
                var c = Ui.Callout(Ui.Tone.Info, paused + (paused == 1 ? " pedido de caso encerrado não gera alerta" : " pedidos de casos encerrados não geram alerta"), Deadlines.ClosedCaseNote);
                AutomationProperties.SetAutomationId(c, "deadlines-paused");
                _root.Children.Add(c);
            }
        }
    }

    /// <summary>Everything that is not one of the three main jobs, in one calm place.</summary>
    public sealed class MorePage : IPage
    {
        private readonly MainWindow _main;
        private readonly StackPanel _root = new StackPanel();
        private readonly FrameworkElement _view;

        public MorePage(MainWindow main) { _main = main; _view = Ui.PageFrame(_root); }
        public FrameworkElement View { get { return _view; } }
        public bool CanLeave() { return true; }

        public void Refresh()
        {
            if (_root.Children.Count > 0) return;
            _root.Children.Add(Ui.H1("Mais"));
            var grid = Ui.EqualColumns(3);
            grid.Margin = new Thickness(0, 14, 0, 0);
            var t = Ui.Tile("Modelos de texto", "Textos prontos para pedir remoção ou cobrar resposta. Você revisa e envia.", null, null, "nav-templates", delegate { _main.Navigate("templates"); });
            var r = Ui.Tile("Canais de ajuda", "Telefones e sites oficiais: emergência, apoio, denúncia e remoção.", null, null, "nav-resources", delegate { _main.Navigate("resources"); });
            var p = Ui.Tile("Privacidade e dados", "Onde seus dados ficam, o que o Privora não faz e como apagar tudo.", null, null, "nav-privacy", delegate { _main.Navigate("privacy"); });
            var g = Ui.Tile("Como guardar provas", "O que registrar antes de denunciar e como guardar sem perder valor.", null, null, "nav-evidence-guide", delegate { _main.Navigate("evidence-guide"); });
            grid.Children.Add(t); grid.Children.Add(r); grid.Children.Add(p); grid.Children.Add(g);
            _root.Children.Add(grid);
            var again = Ui.Quiet("Ver a introdução de novo", "privacy-onboarding", delegate { _main.ShowOnboarding(); });
            again.HorizontalAlignment = HorizontalAlignment.Left;
            again.Margin = new Thickness(0, 18, 0, 0);
            _root.Children.Add(again);
            _root.Children.Add(Ui.Muted("Privora " + AppInfo.Version + ". Atalhos: Ctrl+1 Início, Ctrl+2 Buscar por imagem, Ctrl+3 Meus casos, Ctrl+4 Prazos, Ctrl+5 Mais."));
        }
    }

    /// <summary>"Como guardar provas": plain-language guide from EvidenceGuide. Not legal advice.</summary>
    public sealed class EvidenceGuidePage : IPage
    {
        private readonly MainWindow _main;
        private readonly StackPanel _root = new StackPanel();
        private readonly FrameworkElement _view;

        public EvidenceGuidePage(MainWindow main) { _main = main; _view = Ui.PageFrame(_root); }
        public FrameworkElement View { get { return _view; } }
        public bool CanLeave() { return true; }

        public void Refresh()
        {
            if (_root.Children.Count > 0) return; // static content
            _root.Children.Add(Ui.H1("Como guardar provas"));
            _root.Children.Add(Ui.Muted("Orientações gerais, não são aconselhamento jurídico. Em caso de dúvida, procure um advogado ou a Defensoria Pública."));
            foreach (var sec in EvidenceGuide.Sections)
            {
                _root.Children.Add(Ui.H2(sec.Title));
                var list = new StackPanel();
                foreach (var item in sec.Items)
                {
                    var t = Ui.P("• " + item);
                    t.Margin = new Thickness(0, 0, 0, 6);
                    list.Children.Add(t);
                }
                AutomationProperties.SetName(list, sec.Title);
                _root.Children.Add(Ui.Card(list));
            }
            _root.Children.Add(Ui.Row(
                Ui.Secondary("Abrir Meus casos", "guide-open-cases", delegate { _main.Navigate("incidents"); }),
                Ui.Secondary("Ver canais de ajuda", "guide-open-resources", delegate { _main.Navigate("resources"); })));
        }
    }

    public sealed class ResourcesPage : IPage
    {
        private readonly MainWindow _main;
        private readonly StackPanel _root = new StackPanel();
        private readonly FrameworkElement _view;

        public ResourcesPage(MainWindow main) { _main = main; _view = Ui.PageFrame(_root); }
        public FrameworkElement View { get { return _view; } }
        public bool CanLeave() { return true; }

        public void Refresh()
        {
            if (_root.Children.Count > 0) return; // static content
            _root.Children.Add(Ui.H1("Canais de ajuda"));
            _root.Children.Add(Ui.Muted("Canais oficiais conferidos na data indicada. O Privora só abre o site no seu navegador, depois que você confirma, e não envia nenhuma informação."));
            _root.Children.Add(Ui.Callout(Ui.Tone.Warn, "Imagens íntimas", "Para procurar cópias de uma foto íntima sua nas suas pastas, use Buscar por imagem > Foto íntima: nada é enviado e as prévias ficam desfocadas. Não envie a imagem íntima a buscadores da internet. Para impedir novas publicações em plataformas participantes, use o StopNCII.org (adultos) ou o Take It Down (fotos de quando a pessoa tinha menos de 18 anos). Eles geram a impressão digital no seu próprio aparelho."));
            foreach (ResourceCategory cat in new[] { ResourceCategory.Emergency, ResourceCategory.Support, ResourceCategory.Reporting, ResourceCategory.Prevention, ResourceCategory.Removal })
            {
                var entries = ResourceCatalog.Entries.Where(e => e.Category == cat).ToList();
                if (entries.Count == 0) continue;
                _root.Children.Add(Ui.H2(ResourceCatalog.Label(cat)));
                foreach (var e in entries) _root.Children.Add(Card(e));
            }
        }

        private Border Card(ResourceEntry e)
        {
            var sp = new StackPanel();
            var title = new StackPanel { Orientation = Orientation.Horizontal };
            title.Children.Add(new TextBlock { Text = e.Name, FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
            if (e.Phone != null) title.Children.Add(Ui.Badge("Ligue " + e.Phone, Theme.Accent, Theme.AccentSoft));
            sp.Children.Add(title);
            sp.Children.Add(Ui.Muted(e.Organization));
            sp.Children.Add(Ui.P(e.Description));
            sp.Children.Add(Detail("Quem pode usar", e.WhoCanUse));
            sp.Children.Add(Detail("O que o serviço recebe", e.WhatItReceives));
            sp.Children.Add(Ui.Muted(e.Cost + ". " + e.Language + ". Conferido em " + DateTime.Parse(e.VerifiedOn, System.Globalization.CultureInfo.InvariantCulture).ToString("dd/MM/yyyy") + " (" + e.Evidence + ")."));
            if (e.Url != null)
            {
                string url = e.Url, name = e.Name;
                var b = Ui.Secondary("Abrir site oficial (" + ResourceCatalog.Host(url) + ")", "open-" + e.Id, delegate { Program.OpenOfficialSite(_main, url, name); });
                b.HorizontalAlignment = HorizontalAlignment.Left;
                b.Margin = new Thickness(0, 6, 0, 0);
                sp.Children.Add(b);
            }
            var card = Ui.Card(sp);
            AutomationProperties.SetName(card, e.Name);
            return card;
        }

        private static TextBlock Detail(string label, string value)
        {
            var t = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13.5, Foreground = Theme.Text, Margin = new Thickness(0, 0, 0, 4) };
            t.Inlines.Add(new System.Windows.Documents.Run(label + ": ") { FontWeight = FontWeights.SemiBold });
            t.Inlines.Add(new System.Windows.Documents.Run(value));
            return t;
        }
    }

    public sealed class PrivacyPage : IPage
    {
        private readonly MainWindow _main;
        private readonly StackPanel _root = new StackPanel();
        private readonly FrameworkElement _view;

        public PrivacyPage(MainWindow main) { _main = main; _view = Ui.PageFrame(_root); }
        public FrameworkElement View { get { return _view; } }
        public bool CanLeave() { return true; }

        public void Refresh()
        {
            _root.Children.Clear();
            var store = _main.State.Store;
            _root.Children.Add(Ui.H1("Privacidade e dados"));
            _root.Children.Add(Ui.P("Seus casos ficam em um único arquivo cifrado com a proteção de dados do Windows, ligada à sua conta. Outra conta ou outro computador não consegue abri-lo." +
                (store.HasPassword ? " Além disso, o arquivo está protegido pela senha do Privora." : "")));
            var path = new TextBox { Text = store.DataDir, IsReadOnly = true, FontFamily = Theme.Mono, BorderThickness = new Thickness(1) };
            _root.Children.Add(Ui.Field("Pasta de dados", path, null));
            long size = store.Exists ? new FileInfo(store.FilePath).Length : 0;
            _root.Children.Add(Ui.Muted(store.Exists ? "Arquivo de dados: " + Labels.Size(size) + ", " + _main.State.Data.Incidents.Count + " caso(s)." : "Nenhum dado salvo ainda."));
            _root.Children.Add(Ui.Row(Ui.Secondary("Abrir pasta de dados", "privacy-open-folder", delegate { Directory.CreateDirectory(store.DataDir); Program.ShowInFolder(store.DataDir); })));

            BuildPasswordAndBackup(store);

            _root.Children.Add(Ui.H2("Limites desta proteção"));
            _root.Children.Add(Ui.Callout(Ui.Tone.Warn, null,
                (store.HasPassword
                    ? "Com a senha do Privora, quem usa a sua conta do Windows não abre seus casos sem ela. Ela não protege enquanto o Privora está aberto, nem contra um programa malicioso que capture o que você digita."
                    : "Quem usa a sua conta do Windows (ou um programa malicioso nela) pode abrir o Privora e ver seus dados. Use senha no Windows e não compartilhe a conta. A senha opcional do Privora (abaixo) acrescenta uma camada.") +
                " Relatórios exportados são salvos sem criptografia onde você escolher. Em SSDs, o apagamento seguro não é garantido: cópias antigas do arquivo de dados podem continuar no disco. As janelas de abrir e salvar arquivo são do Windows e podem lembrar nomes de arquivos recentes."));

            _root.Children.Add(Ui.H2("O que o Privora guarda"));
            _root.Children.Add(Ui.P("Guarda: o que você digita nos casos, datas, links, pedidos e a referência das evidências (nome, local, tamanho e SHA-256).\n" +
                "Não guarda: cópias de arquivos, fotos buscadas ou comparadas, resultados de busca, nem nome e e-mail digitados nos modelos.\n" +
                "Foto íntima: só ao clicar em Criar caso, guarda o nome do caso, a referência das fotos de referência e das cópias que você confirmou (nome, local, tamanho e SHA-256) e os endereços que você informou. Nunca guarda as imagens.\n" +
                "Busca na internet: a cópia sem dados ocultos fica numa pasta temporária do Privora e é apagada ao fechar o programa ou ao escolher outra foto. O envio ao buscador é feito por você, no site dele.\n" +
                "Erros: um registro local guarda só a data, a área do programa e o tipo técnico do erro, sem conteúdo seu.\n" +
                "Backups: só quando você cria, no lugar que escolher, cifrados com a senha do backup."));

            _root.Children.Add(Ui.H2("Conexões com serviços externos"));
            _root.Children.Add(Ui.P("O Privora não faz conexões de rede. Estes serviços existem, mas nenhum oferece integração automática gratuita e autorizada para um aplicativo como este:"));
            foreach (var i in IntegrationStatus.All)
            {
                var t = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13.5, Foreground = Theme.Text, Margin = new Thickness(0, 0, 0, 6) };
                t.Inlines.Add(new System.Windows.Documents.Run(i.Name + " (" + IntegrationStatus.Label(i.Mode) + "): ") { FontWeight = FontWeights.SemiBold });
                t.Inlines.Add(new System.Windows.Documents.Run(i.Explanation));
                _root.Children.Add(t);
            }

            _root.Children.Add(Ui.H2("Apagar tudo"));
            _root.Children.Add(Ui.P("Remove de vez todos os casos, configurações e registros de erro deste computador. Seus arquivos originais e os relatórios exportados não são afetados."));
            _root.Children.Add(Ui.Row(Ui.DangerBtn("Apagar todos os dados…", "privacy-wipe", delegate { Wipe(); })));

            _root.Children.Add(Ui.H2("Sobre e licenças"));
            _root.Children.Add(Ui.P("Privora " + AppInfo.Version + ". Copyright (c) 2026 Privora contributors. O Privora é software livre: você pode redistribuí-lo e modificá-lo nos termos da Licença Pública Geral GNU (GPL), versão 3. Ele é distribuído SEM NENHUMA GARANTIA, nem de adequação a um uso específico. Texto completo em LICENSE.txt na pasta do programa. Quem distribuir o Privora deve oferecer também o código-fonte."));
            _root.Children.Add(Ui.P("Inclui um porte do algoritmo PDQ (Meta Platforms, Inc. e afiliadas, licença BSD). Texto completo em THIRD_PARTY_NOTICES.txt na pasta do programa."));
            var licenseLink = Ui.Quiet("Ver a licença (GPL-3.0)", "privacy-license", delegate { ShowLicense(); });
            licenseLink.HorizontalAlignment = HorizontalAlignment.Left;
            _root.Children.Add(licenseLink);
            string notices = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "THIRD_PARTY_NOTICES.txt");
            if (File.Exists(notices))
            {
                var tb = new TextBox { Text = File.ReadAllText(notices), IsReadOnly = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 200, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = Theme.Mono, FontSize = 12 };
                _root.Children.Add(Ui.Field("Avisos de terceiros", tb, null));
            }
        }

        private void BuildPasswordAndBackup(SecureStore store)
        {
            _root.Children.Add(Ui.H2("Senha do Privora (opcional)"));
            var status = Ui.P(store.HasPassword
                ? "Ativada: o Privora pede a senha ao abrir. Quem usa a sua conta do Windows não abre seus casos sem ela. Não protege enquanto o Privora está aberto, nem contra programas que capturam o que você digita. Backups e relatórios já salvos não mudam."
                : "Desativada: seus dados estão protegidos pela sua conta do Windows. Uma senha acrescenta uma camada para quem usa a mesma conta.");
            AutomationProperties.SetAutomationId(status, "privacy-password-status");
            _root.Children.Add(status);
            _root.Children.Add(Ui.Callout(Ui.Tone.Warn, null, "Não existe recuperação de senha. Se você esquecer, ninguém consegue abrir esses dados, nem o Privora. Anote a senha num lugar seguro ou crie um backup."));
            if (!store.HasPassword)
                _root.Children.Add(Ui.Row(Ui.Secondary("Proteger com senha…", "privacy-password-set", delegate { SetPassword(); })));
            else
                _root.Children.Add(Ui.Row(Ui.Secondary("Trocar senha…", "privacy-password-change", delegate { SetPassword(); }),
                                          Ui.Secondary("Remover senha…", "privacy-password-remove", delegate { RemovePassword(); })));

            var parked = store.ParkedFiles();
            if (parked.Count > 0)
            {
                _root.Children.Add(Ui.H2("Dados guardados à parte"));
                _root.Children.Add(Ui.Callout(Ui.Tone.Warn, null,
                    "Estes arquivos foram guardados com \"Esqueci a senha\". Com a senha antiga, você recupera os casos. Se não foi você, alguém com acesso à sua conta do Windows pode ter feito isso."));
                int n = 0;
                foreach (var path in parked)
                {
                    string p = path;
                    n++;
                    DateTime when = File.GetLastWriteTime(p);
                    _root.Children.Add(Ui.Muted("Arquivo guardado " + n + ", última gravação em " + when.ToString("dd/MM/yyyy HH:mm")));
                    _root.Children.Add(Ui.Row(Ui.Secondary("Recuperar casos…", "privacy-parked-recover-" + n, delegate { RecoverParked(p); }),
                                              Ui.Quiet("Apagar este arquivo…", "privacy-parked-delete-" + n, delegate { DeleteParked(p); })));
                }
            }

            _root.Children.Add(Ui.H2("Backup cifrado"));
            _root.Children.Add(Ui.P("Um arquivo com todos os seus casos, cifrado com uma senha de backup. Ele abre em outro computador ou outra conta do Windows com essa senha. Leva títulos, descrições, links, pedidos, prazos, nomes e perfis informados na aba Foto íntima, e nome, tamanho e SHA-256 dos arquivos registrados. As pastas onde os arquivos estão ficam de fora, a menos que você marque. Restaurar só acrescenta casos que não estão aqui: nada é apagado ou sobrescrito."));
            _root.Children.Add(Ui.Row(Ui.Secondary("Criar backup…", "privacy-backup", delegate { CreateBackup(); }),
                                      Ui.Secondary("Restaurar backup…", "privacy-restore", delegate { RestoreBackup(); })));
        }

        private bool RunWithWait(Action a, string area, string failure)
        {
            Mouse.OverrideCursor = Cursors.Wait;
            try { a(); return true; }
            catch (Exception ex) { SafeLog.Error(area, ex); MessageBox.Show(_main, failure, "Privora", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }
            finally { Mouse.OverrideCursor = null; }
        }

        private void SetPassword()
        {
            var store = _main.State.Store;
            var dlg = new PasswordDialog(store.HasPassword ? "Trocar senha" : "Proteger com senha", "Salvar senha",
                "O Privora vai pedir esta senha toda vez que abrir.", store.HasPassword ? new Func<string, bool>(store.CheckPassword) : null, true,
                "Entendo que, se eu esquecer a senha, ninguém consegue recuperar meus dados.", null) { Owner = _main };
            if (dlg.ShowDialog() != true) return;
            if (RunWithWait(() => store.SetPassword(_main.State.Data, dlg.NewPassword), "password.set", "Não foi possível salvar com a nova senha. Nada foi alterado."))
                MessageBox.Show(_main, "Senha salva. O Privora vai pedi-la na próxima vez que abrir.", "Senha do Privora", MessageBoxButton.OK, MessageBoxImage.Information);
            Refresh();
        }

        private void RemovePassword()
        {
            var store = _main.State.Store;
            var dlg = new PasswordDialog("Remover senha", "Remover senha", "Seus dados continuam cifrados pela sua conta do Windows, mas o Privora deixa de pedir senha ao abrir.",
                store.CheckPassword, false, null, null) { Owner = _main };
            if (dlg.ShowDialog() != true) return;
            if (RunWithWait(() => store.RemovePassword(_main.State.Data), "password.remove", "Não foi possível remover a senha. Nada foi alterado."))
                MessageBox.Show(_main, "Senha removida.", "Senha do Privora", MessageBoxButton.OK, MessageBoxImage.Information);
            Refresh();
        }

        private void CreateBackup()
        {
            var store = _main.State.Store;
            var dlg = new PasswordDialog("Criar backup", "Criar backup",
                "Quem tiver o arquivo e a senha do backup vê todos os casos. Use uma senha diferente da senha do Privora, com pelo menos " + PasswordCrypto.BackupMinLength + " caracteres, e guarde o arquivo e a senha em lugares diferentes.",
                store.HasPassword ? new Func<string, bool>(store.CheckPassword) : null, true, "Entendo que, sem esta senha, o backup não pode ser aberto.", null,
                PasswordCrypto.BackupPasswordProblem, "Incluir as pastas onde os arquivos estão (útil só para restaurar neste computador; podem mostrar seu nome de usuário)") { Owner = _main };
            if (dlg.ShowDialog() != true) return;
            string name = Backup.FileName(DateTime.Now), path;
            if (Program.TestExportDir != null) path = Path.Combine(Program.TestExportDir, name);
            else
            {
                var sfd = new SaveFileDialog { Title = "Salvar backup cifrado", Filter = "Backup do Privora|*" + Backup.Extension, FileName = name, AddExtension = true, OverwritePrompt = true };
                if (sfd.ShowDialog(_main) != true) return;
                path = sfd.FileName;
            }
            if (RunWithWait(() => File.WriteAllBytes(path, Backup.Export(_main.State.Data, dlg.NewPassword, PasswordCrypto.DefaultIterations, dlg.OptionChecked)), "backup.create", "Não foi possível criar o backup. Escolha outra pasta e tente de novo."))
                MessageBox.Show(_main, "Backup criado com " + _main.State.Data.Incidents.Count + " caso(s). Guarde o arquivo e a senha em lugares diferentes.", "Backup criado", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void RestoreBackup()
        {
            string path;
            if (Program.TestExportDir != null) path = Directory.GetFiles(Program.TestExportDir, "*" + Backup.Extension).FirstOrDefault();
            else
            {
                var ofd = new OpenFileDialog { Title = "Escolher backup do Privora", Filter = "Backup do Privora|*" + Backup.Extension, CheckFileExists = true };
                path = ofd.ShowDialog(_main) == true ? ofd.FileName : null;
            }
            if (path == null) return;
            var dlg = new PasswordDialog("Restaurar backup", "Restaurar", "Os casos do backup que ainda não estão aqui serão acrescentados. Nada é apagado ou sobrescrito.",
                null, false, null, "_Senha do backup") { Owner = _main };
            if (dlg.ShowDialog() != true) return;
            AppData source = null;
            string problem = null;
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                if (new FileInfo(path).Length > Backup.MaxBytes) throw new InvalidDataException("Arquivo grande demais para ser um backup do Privora.");
                source = Backup.Import(File.ReadAllBytes(path), dlg.SinglePassword);
            }
            catch (System.Security.Cryptography.CryptographicException) { problem = "Senha incorreta ou arquivo alterado. Nada foi restaurado."; }
            catch (InvalidDataException ex) { problem = ex.Message + " Nada foi restaurado."; }
            catch (Exception ex) { SafeLog.Error("backup.restore", ex); problem = "Não foi possível ler o backup. Nada foi restaurado."; }
            finally { Mouse.OverrideCursor = null; }
            if (problem != null) { MessageBox.Show(_main, problem, "Restaurar backup", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var r = Backup.Merge(_main.State.Data, source);
            if (r.Added > 0) _main.State.Save();
            MessageBox.Show(_main, r.Added + " caso(s) restaurado(s). " + r.Skipped + " já estavam aqui e ficaram como estão.", "Restaurar backup", MessageBoxButton.OK, MessageBoxImage.Information);
            Refresh();
        }

        private void RecoverParked(string path)
        {
            var store = _main.State.Store;
            var dlg = new PasswordDialog("Recuperar casos", "Recuperar", "Digite a senha que protegia estes dados. Os casos que ainda não estão aqui serão acrescentados; nada é apagado ou sobrescrito.",
                null, false, null, "_Senha antiga do Privora") { Owner = _main };
            if (dlg.ShowDialog() != true) return;
            AppData source = null;
            string problem = null;
            Mouse.OverrideCursor = Cursors.Wait;
            try { source = store.OpenParked(path, dlg.SinglePassword); }
            catch (StoreException ex) { if (ex.Code != StoreErrorCode.WrongPassword) SafeLog.Error("parked.recover", ex); problem = ex.Code == StoreErrorCode.WrongPassword ? "Senha incorreta. Nada foi recuperado." : "Não foi possível abrir o arquivo guardado. Nada foi recuperado."; }
            catch (Exception ex) { SafeLog.Error("parked.recover", ex); problem = "Não foi possível abrir o arquivo guardado. Nada foi recuperado."; }
            finally { Mouse.OverrideCursor = null; }
            if (problem != null) { MessageBox.Show(_main, problem, "Recuperar casos", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var r = Backup.Merge(_main.State.Data, source);
            if (r.Added > 0) _main.State.Save();
            var del = MessageBox.Show(_main, r.Added + " caso(s) recuperado(s). " + r.Skipped + " já estavam aqui.\n\nApagar agora o arquivo guardado? Os casos recuperados ficam no Privora.",
                "Recuperar casos", MessageBoxButton.YesNo, MessageBoxImage.Information, MessageBoxResult.No);
            if (del == MessageBoxResult.Yes) RunWithWait(() => store.DiscardParked(path), "parked.delete", "Não foi possível apagar o arquivo guardado.");
            Refresh();
        }

        private void DeleteParked(string path)
        {
            var r = MessageBox.Show(_main, "Apagar este arquivo guardado? Os casos que estão nele serão perdidos de vez, a menos que você os tenha recuperado.",
                "Apagar arquivo guardado", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (r != MessageBoxResult.Yes) return;
            RunWithWait(() => _main.State.Store.DiscardParked(path), "parked.delete", "Não foi possível apagar o arquivo guardado.");
            Refresh();
        }

        private void ShowLicense()
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LICENSE.txt");
            string text = File.Exists(path) ? File.ReadAllText(path) : "Licença Pública Geral GNU, versão 3: https://www.gnu.org/licenses/gpl-3.0.html";
            var tb = new TextBox { Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = Theme.Mono, FontSize = 12, Padding = new Thickness(8) };
            AutomationProperties.SetName(tb, "Texto da Licença Pública Geral GNU, versão 3");
            AutomationProperties.SetAutomationId(tb, "license-text");
            var w = new Window { Title = "Licença do Privora (GPL-3.0)", Owner = _main, Width = 720, Height = 560, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = tb, ShowInTaskbar = false };
            AutomationProperties.SetAutomationId(w, "license-window");
            w.KeyDown += (s, e) => { if (e.Key == Key.Escape) w.Close(); };
            w.ShowDialog();
        }

        private void Wipe()
        {
            var dlg = new TypeToConfirmDialog("Apagar todos os dados",
                "Isto não pode ser desfeito. Todos os casos, prazos e configurações serão apagados deste computador, inclusive dados guardados com \"Esqueci a senha\". Backups e relatórios salvos em outros lugares não são afetados.\n\nPara confirmar, digite APAGAR:", "APAGAR") { Owner = _main };
            if (dlg.ShowDialog() != true) return;
            try
            {
                try { _main.State.Store.WipeAll(); }
                finally { PhotoPrep.CleanupWorkDir(); SecureClipboard.ClearIfOwned(); } // temporary copies go even if the data wipe fails
                var fresh = new AppData();
                fresh.Settings.OnboardingCompleted = true;
                _main.State.ReplaceData(fresh);
                MessageBox.Show(_main, "Todos os dados do Privora foram apagados deste computador.", "Dados apagados", MessageBoxButton.OK, MessageBoxImage.Information);
                Refresh();
            }
            catch (Exception ex)
            {
                SafeLog.Error("wipe", ex);
                MessageBox.Show(_main, "Não foi possível apagar tudo. Feche outros programas que usem a pasta de dados e tente de novo.", "Privora", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}
