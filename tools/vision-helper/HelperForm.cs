using System;
using Privora.Core;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Privora.NetProbe;

namespace Privora.VisionHelper
{
    internal sealed class ResultRow { public string Group = "", Kind = "", Copy = "", Title = "", Url = ""; }

    /// <summary>
    /// Virtual list of result URLs: only visible rows are built, so hundreds of links never freeze the window (the old
    /// panel with one LinkLabel per URL stayed on "Pesquisando…" with the 705 URLs of the real batch). Double-click or
    /// Enter opens an http(s) address in the default browser; the context menu copies it.
    /// </summary>
    internal sealed class ResultList : ListView
    {
        private List<ResultRow> _rows = new List<ResultRow>();

        public ResultList(string name, string accessible, string firstColumn)
        {
            Name = name; AccessibleName = accessible;
            View = View.Details; VirtualMode = true; FullRowSelect = true; MultiSelect = false; HideSelection = false; GridLines = true;
            Width = 800; Height = 300;
            Columns.Add(firstColumn, 120); Columns.Add("Tipo", 70); Columns.Add("Cópia", 75); Columns.Add("Título", 200); Columns.Add("Endereço (duplo clique ou Enter abre)", 420);
            RetrieveVirtualItem += (s, e) =>
            {
                var r = _rows[e.ItemIndex];
                var it = new ListViewItem(new[] { r.Group, r.Kind, r.Copy, r.Title, r.Url });
                if (HelperCore.IsClickable(r.Url)) it.ForeColor = Color.FromArgb(0, 70, 160); else it.SubItems[4].Text = r.Url + " (não clicável)";
                e.Item = it;
            };
            ItemActivate += delegate { var r = Selected(); if (r != null) HelperForm.OpenUrl(r.Url); };
            KeyDown += (s, e) => { if (e.Control && e.KeyCode == Keys.C) { Copy(); e.Handled = true; } };
            var menu = new ContextMenuStrip();
            menu.Items.Add("Abrir no navegador", null, delegate { var r = Selected(); if (r != null) HelperForm.OpenUrl(r.Url); });
            menu.Items.Add("Copiar endereço", null, delegate { Copy(); });
            ContextMenuStrip = menu;
        }

        public int Count { get { return _rows.Count; } }

        public void SetRows(List<ResultRow> rows)
        {
            BeginUpdate();
            _rows = rows ?? new List<ResultRow>();
            VirtualListSize = _rows.Count;
            EndUpdate();
        }

        private ResultRow Selected() { return SelectedIndices.Count == 1 && SelectedIndices[0] < _rows.Count ? _rows[SelectedIndices[0]] : null; }

        private void Copy()
        {
            var r = Selected();
            if (r == null || !HelperCore.IsClickable(r.Url)) return;
            try { Clipboard.SetText(r.Url); } catch (System.Runtime.InteropServices.ExternalException) { }
        }
    }

    /// <summary>Virtual list of merged multi-source results: sources, page/file, strongest match, title, URL, evidence.</summary>
    internal sealed class MultiResultList : ListView
    {
        private List<MergedHit> _rows = new List<MergedHit>();

        public MultiResultList()
        {
            Name = "multiResults"; AccessibleName = "Endereços encontrados pela multibusca";
            View = View.Details; VirtualMode = true; FullRowSelect = true; MultiSelect = false; HideSelection = false; GridLines = true;
            Width = 800; Height = 300;
            Columns.Add("Fontes", 150); Columns.Add("Tipo", 80); Columns.Add("Correspondência", 120); Columns.Add("Título", 150);
            Columns.Add("Endereço (duplo clique ou Enter abre)", 330); Columns.Add("Evidência", 300);
            RetrieveVirtualItem += (s, e) =>
            {
                var r = _rows[e.ItemIndex];
                var it = new ListViewItem(new[] { string.Join(" + ", r.Sources), r.Kinds, HitMerger.MatchLabel(r.Best), r.Title, r.Url, string.Join(" | ", r.Evidence) });
                if (HelperCore.IsClickable(r.Url)) it.ForeColor = Color.FromArgb(0, 70, 160); else it.SubItems[4].Text = r.Url + " (não clicável)";
                e.Item = it;
            };
            ItemActivate += delegate { var r = Selected(); if (r != null) HelperForm.OpenUrl(r.Url); };
            KeyDown += (s, e) => { if (e.Control && e.KeyCode == Keys.C) { Copy(); e.Handled = true; } };
            var menu = new ContextMenuStrip();
            menu.Items.Add("Abrir no navegador", null, delegate { var r = Selected(); if (r != null) HelperForm.OpenUrl(r.Url); });
            menu.Items.Add("Copiar endereço", null, delegate { Copy(); });
            ContextMenuStrip = menu;
        }

        public void SetRows(List<MergedHit> rows)
        {
            BeginUpdate();
            _rows = rows ?? new List<MergedHit>();
            VirtualListSize = _rows.Count;
            EndUpdate();
        }

        private MergedHit Selected() { return SelectedIndices.Count == 1 && SelectedIndices[0] < _rows.Count ? _rows[SelectedIndices[0]] : null; }

        private void Copy()
        {
            var r = Selected();
            if (r == null || !HelperCore.IsClickable(r.Url)) return;
            try { Clipboard.SetText(r.Url); } catch (System.Runtime.InteropServices.ExternalException) { }
        }
    }

    /// <summary>
    /// Window of the helper: Configuração (key), Testar controles públicos, Buscar foto própria. Opens on "Buscar foto
    /// própria" when the key already exists. The photo is sent only after the person picks it, ticks the authorization
    /// and confirms the send dialog; nothing is written to disk for it.
    /// </summary>
    internal sealed class HelperForm : Form
    {
        public readonly TabControl Tabs = new TabControl { Dock = DockStyle.Fill, Name = "tabs" };
        public readonly ResultList ControlsList = new ResultList("controlsResults", "Endereços encontrados nos controles públicos", "Controle");
        private readonly Func<string, bool> _keyExists;
        private readonly TextBox _keyBox = new TextBox { Name = "keyBox", UseSystemPasswordChar = true, Width = 460, AccessibleName = "Chave da API do Google Vision" };
        private readonly Label _keyStatus = Lbl("", "keyStatus");
        private readonly Label _saveMsg = Lbl("", "saveMessage");
        private readonly Button _testControls = Btn("Testar controles públicos (8 imagens públicas)", "testControls");
        private readonly Label _controlsStatus = Lbl("Nenhum teste feito nesta sessão.", "controlsStatus");
        private readonly ListBox _controlsSummary = new ListBox { Name = "controlsSummary", AccessibleName = "Resumo por controle", Width = 800, Height = 120, HorizontalScrollbar = true };
        private readonly Button _pick = Btn("Escolher foto…", "pickPhoto");
        private readonly Label _photoLabel = Lbl("Nenhuma foto escolhida.", "photoLabel");
        private readonly Button _search = Btn("Buscar na internet", "searchPhoto");
        private readonly Label _photoStatus = Lbl("", "photoStatus");
        private readonly Label _budget = Lbl("", "budgetUsed");
        private readonly Label _linksNote = Lbl("", "linksNote");
        private readonly Button _photoToApp = Btn("Levar ao Privora…", "photoToApp");
        private readonly Button _multiToApp = Btn("Levar ao Privora…", "multiToApp");
        private readonly Label _photoBridgeStatus = Lbl("", "photoBridgeStatus");
        private readonly Label _multiBridgeStatus = Lbl("", "multiBridgeStatus");
        private List<Privora.Core.BridgeItem> _photoBridge = new List<Privora.Core.BridgeItem>();
        private List<Privora.Core.BridgeItem> _multiBridge = new List<Privora.Core.BridgeItem>();
        private readonly ResultList _photoList = new ResultList("photoResults", "Endereços encontrados para a foto", "Nº");
        private string _photoPath;

        public string ControlsStatusText { get { return _controlsStatus.Text; } }

        public readonly MultiResultList MultiList = new MultiResultList();
        private readonly Button _mPick = Btn("Escolher foto…", "multiPick");
        private readonly Label _mPhotoLabel = Lbl("Nenhuma foto escolhida.", "multiPhotoLabel");
        private readonly Dictionary<string, CheckBox> _src = new Dictionary<string, CheckBox>();
        private readonly CheckBox _strict = new CheckBox { Name = "strictMode", AutoSize = true, Checked = true, MaximumSize = new Size(780, 0),
            Text = "Modo estrito R$0 (padrão): usar só fontes sem possibilidade de cobrança" };
        private readonly CheckBox _billing = new CheckBox { Name = "visionBilling", AutoSize = true, Enabled = false, MaximumSize = new Size(780, 0),
            Text = "Aceito usar o Google Cloud Vision com faturamento ativo; entendo que o limite local de 900 tentativas não garante gratuidade" };
        private readonly CheckBox _public = new CheckBox { Name = "publicAuth", AutoSize = true, MaximumSize = new Size(780, 0),
            Text = "A imagem já é pública e autorizada (exigido para as fontes Wikimedia; não use para fotos privadas)" };
        private readonly TextBox _contactBox = new TextBox { Name = "contactBox", Width = 420, AccessibleName = "Contato do operador para a Wikimedia (e-mail, URL https ou usuário wiki)" };
        private readonly Label _contactStatus = Lbl("", "contactStatus");
        private readonly Button _mSearch = Btn("Buscar nas fontes marcadas", "multiSearch");
        private readonly Label _mStatus = Lbl("", "multiStatus");
        private readonly ListBox _sourceStatus = new ListBox { Name = "sourceStatus", AccessibleName = "Situação por fonte", Width = 800, Height = 90, HorizontalScrollbar = true };
        private string _mPhotoPath;

        /// <summary>Age question, ownership declaration and minor-help panel of one tab ("photo" or "multi").</summary>
        private sealed class DeclarationUi
        {
            public RadioButton Adult, Minor, Unsure;
            public CheckBox Owner;
            public FlowLayoutPanel MinorHelp;
            public bool HelpShown;
        }
        private readonly Dictionary<string, DeclarationUi> _decl = new Dictionary<string, DeclarationUi>();
        private readonly Dictionary<string, bool> _sending = new Dictionary<string, bool> { { "photo", false }, { "multi", false } };
        private readonly Dictionary<string, SendDeclaration> _stamp = new Dictionary<string, SendDeclaration>(); // file size and time at choice

        public HelperForm(Func<string, bool> keyExists) : this(keyExists, null) { }

        public HelperForm(Func<string, bool> keyExists, string initialTab)
        {
            _keyExists = keyExists;
            Text = "Privora — Buscar na internet (Google Cloud Vision)";
            Name = "visionHelper";
            Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(880, 680);
            MinimumSize = new Size(720, 560);
            StartPosition = FormStartPosition.CenterScreen;

            Tabs.TabPages.Add(ConfigTab());
            Tabs.TabPages.Add(ControlsTab());
            Tabs.TabPages.Add(PhotoTab());
            Tabs.TabPages.Add(MultiTab());
            Controls.Add(Tabs);
            RefreshKeyStatus();
            Tabs.SelectedTab = Tabs.TabPages[initialTab == "multibusca" ? "tabMulti" : keyExists(HelperCore.Target) ? "tabPhoto" : "tabConfig"];
            UpdateSearchEnabled();
            RefreshBudget();
            FormClosing += delegate { _keyBox.Clear(); };
        }

        // ------------------------------------------------------------------------------------------ building blocks

        private static Label Lbl(string text, string name) { return new Label { Text = text, Name = name, AutoSize = true, MaximumSize = new Size(800, 0), Margin = new Padding(3, 4, 3, 8) }; }

        private static Button Btn(string text, string name) { return new Button { Text = text, Name = name, AutoSize = true, Padding = new Padding(8, 3, 8, 3), Margin = new Padding(3, 4, 8, 8) }; }

        private static FlowLayoutPanel Column()
        {
            return new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(16) };
        }

        private static FlowLayoutPanel Row(params Control[] cs)
        {
            var r = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            r.Controls.AddRange(cs);
            return r;
        }

        /// <summary>Age first, then ownership. "Menos de 18" or "Não tenho certeza" shows only the official channels.</summary>
        private Control DeclarationBlock(string prefix, Action changed)
        {
            var ui = new DeclarationUi();
            var box = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 4) };
            box.Controls.Add(Lbl("Quantos anos tinha quem aparece na foto quando ela foi feita?", prefix + "-age-question"));
            var group = new FlowLayoutPanel { Name = prefix + "-age", FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = true, MaximumSize = new Size(800, 0) };
            ui.Adult = new RadioButton { Name = prefix + "-age-adult", Text = "18 anos ou mais", AutoSize = true };
            ui.Minor = new RadioButton { Name = prefix + "-age-minor", Text = "Menos de 18", AutoSize = true };
            ui.Unsure = new RadioButton { Name = prefix + "-age-unsure", Text = "Não tenho certeza", AutoSize = true };
            group.Controls.AddRange(new Control[] { ui.Adult, ui.Minor, ui.Unsure });
            box.Controls.Add(group);

            ui.MinorHelp = new FlowLayoutPanel { Name = prefix + "-minor-help", FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Visible = false };
            ui.MinorHelp.Controls.Add(Lbl(Safeguards.MinorText(), prefix + "-minor-text"));
            foreach (var ch in Safeguards.MinorChannels())
            {
                var entry = ch;
                var link = new LinkLabel { Text = entry.Name + " (" + entry.Organization + ")", Name = prefix + "-minor-" + entry.Id, AutoSize = true, Margin = new Padding(3, 0, 3, 6) };
                link.LinkClicked += delegate { OpenUrl(entry.Url); };
                ui.MinorHelp.Controls.Add(link);
            }
            box.Controls.Add(ui.MinorHelp);

            ui.Owner = new CheckBox { Name = prefix + "-owner", AutoSize = true, MaximumSize = new Size(780, 0),
                Text = "Sou eu nesta foto, ou tenho autorização documentada da pessoa que aparece. Vale só para esta foto e este envio." };
            box.Controls.Add(ui.Owner);

            EventHandler update = delegate
            {
                ui.HelpShown = ui.Minor.Checked || ui.Unsure.Checked;
                ui.MinorHelp.Visible = ui.HelpShown;
                changed();
            };
            ui.Adult.CheckedChanged += update; ui.Minor.CheckedChanged += update; ui.Unsure.CheckedChanged += update; ui.Owner.CheckedChanged += update;
            _decl[prefix] = ui;
            return box;
        }

        private bool DeclarationReady(string prefix)
        {
            DeclarationUi ui;
            return _decl.TryGetValue(prefix, out ui) && ui.Adult.Checked && ui.Owner.Checked;
        }

        private SendDeclaration DeclarationFor(string prefix, string path)
        {
            var ui = _decl[prefix];
            var age = ui.Adult.Checked ? AgeAnswer.Adult : ui.Minor.Checked ? AgeAnswer.Under18 : ui.Unsure.Checked ? AgeAnswer.NotSure : AgeAnswer.NotAnswered;
            var d = new SendDeclaration { Age = age, OwnerOrAuthorized = ui.Owner.Checked, PhotoPath = path ?? "" };
            SendDeclaration st;
            if (_stamp.TryGetValue(prefix, out st) && string.Equals(st.PhotoPath, d.PhotoPath, StringComparison.OrdinalIgnoreCase))
            { d.PhotoLength = st.PhotoLength; d.PhotoWriteTicks = st.PhotoWriteTicks; }
            return d;
        }

        /// <summary>Records the file as it is when chosen; a later change on disk makes the send refuse.</summary>
        private void ChoosePhoto(string prefix, string path)
        {
            var st = new SendDeclaration { PhotoPath = path };
            Safeguards.Stamp(st, path);
            _stamp[prefix] = st;
            if (prefix == "photo") _photoPath = path; else _mPhotoPath = path;
        }

        /// <summary>
        /// Takes the declaration for this send, clears it on screen and locks the tab until the result arrives, so no
        /// second send can start from the same answers or from options changed meanwhile.
        /// </summary>
        internal SendDeclaration BeginSend(string prefix)
        {
            if (_sending[prefix]) return null;
            var d = DeclarationFor(prefix, prefix == "photo" ? _photoPath : _mPhotoPath);
            ResetDeclaration(prefix);
            SetSending(prefix, true);
            return d;
        }

        internal void EndSend(string prefix)
        {
            SetSending(prefix, false);
            ResetDeclaration(prefix);
        }

        private void SetSending(string prefix, bool on)
        {
            _sending[prefix] = on;
            var ui = _decl[prefix];
            foreach (Control c in new Control[] { ui.Adult, ui.Minor, ui.Unsure, ui.Owner }) c.Enabled = !on;
            if (prefix == "photo") { _pick.Enabled = !on; _search.Enabled = false; }
            else
            {
                _mPick.Enabled = !on; _mSearch.Enabled = false;
                foreach (var c in _src.Values) c.Enabled = !on;
                _strict.Enabled = !on; _public.Enabled = !on; _billing.Enabled = !on;
                if (!on) ApplyStrict(); // restores the strict-mode locks on Vision and billing
            }
            UseWaitCursor = _sending["photo"] || _sending["multi"];
            if (prefix == "photo") UpdateSearchEnabled(); else UpdateMultiEnabled();
        }

        internal bool MinorHelpShown(string prefix) { return _decl[prefix].HelpShown; }

        /// <summary>A declaration covers one photo and one send: cleared after every send and when the photo changes.</summary>
        internal void ResetDeclaration(string prefix)
        {
            var ui = _decl[prefix];
            ui.Adult.Checked = false; ui.Minor.Checked = false; ui.Unsure.Checked = false; ui.Owner.Checked = false;
            ui.HelpShown = false; ui.MinorHelp.Visible = false;
            if (prefix == "photo") UpdateSearchEnabled(); else UpdateMultiEnabled();
        }

        /// <summary>Offline tests: choose a photo path without the file dialog (the file is not read).</summary>
        internal void SetPhotoForTest(string prefix, string path)
        {
            ChoosePhoto(prefix, path);
            if (prefix == "photo") UpdateSearchEnabled(); else UpdateMultiEnabled();
        }

        private TabPage ConfigTab()
        {
            var tab = new TabPage("Configuração") { Name = "tabConfig" };
            var col = Column();
            col.Controls.Add(Lbl("A busca na internet usa o Google Cloud Vision (detecção na web). Crie uma chave de API no projeto do Google Cloud " +
                                 "e cole aqui. A chave fica só no Gerenciador de Credenciais do Windows (Privora/GoogleVision).", "configIntro"));
            var link = new LinkLabel { Text = "Abrir a página de credenciais do Google Cloud", Name = "consoleLink", AutoSize = true, Margin = new Padding(3, 0, 3, 10) };
            link.LinkClicked += delegate { OpenUrl("https://console.cloud.google.com/apis/credentials"); };
            col.Controls.Add(link);
            col.Controls.Add(Lbl("Chave da API (o texto fica oculto):", "keyLabel"));
            var save = Btn("Salvar chave", "saveKey");
            var remove = Btn("Remover chave", "removeKey");
            save.Click += delegate
            {
                var r = HelperCore.SaveKey(_keyBox.Text, CredentialStore.Write);
                _keyBox.Clear();
                _saveMsg.Text = r.Message;
                RefreshKeyStatus();
                if (r.Ok) Tabs.SelectedTab = Tabs.TabPages["tabPhoto"];
            };
            remove.Click += delegate
            {
                if (!_keyExists(HelperCore.Target)) { _saveMsg.Text = "Não há chave salva para remover."; return; }
                if (MessageBox.Show(this, "Remover a chave do Google deste Windows? A busca na internet deixará de funcionar até salvar outra.", "Remover chave",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                _saveMsg.Text = CredentialStore.Delete(HelperCore.Target) ? "Chave removida." : "O Windows não conseguiu remover a chave.";
                RefreshKeyStatus();
            };
            AcceptButton = save;
            col.Controls.Add(Row(_keyBox, save, remove));
            col.Controls.Add(_saveMsg);
            col.Controls.Add(_keyStatus);
            col.Controls.Add(Lbl(HelperCore.BillingNote, "budgetNote"));
            tab.Controls.Add(col);
            return tab;
        }

        private TabPage ControlsTab()
        {
            var tab = new TabPage("Testar controles públicos") { Name = "tabControls" };
            var col = Column();
            col.Controls.Add(Lbl("Confere se a busca funciona com 8 imagens públicas de origem conhecida (4 originais do Wikimedia Commons, 3 variantes " +
                                 "e 1 imagem sintética nunca publicada). Usa 8 tentativas. Nenhuma foto sua é enviada.", "controlsIntro"));
            _testControls.Click += delegate { RunControls(); };
            col.Controls.Add(_testControls);
            col.Controls.Add(_controlsStatus);
            col.Controls.Add(_controlsSummary);
            col.Controls.Add(ControlsList);
            tab.Controls.Add(col);
            return tab;
        }

        private TabPage PhotoTab()
        {
            var tab = new TabPage("Buscar foto própria") { Name = "tabPhoto" };
            var col = Column();
            col.Controls.Add(Lbl("Escolha uma foto sua (JPEG, PNG, GIF, BMP ou WEBP, até 7 MB). Ela só é enviada ao Google depois da sua confirmação, " +
                                 "e não fica gravada pelo Privora. Nada dos seus casos é enviado automaticamente.", "photoIntro"));
            col.Controls.Add(Lbl(CoverageNotice.AdultSitesWeb, "adultNotePhoto"));
            _pick.Click += delegate
            {
                using (var d = new OpenFileDialog { Title = "Escolher foto", Filter = "Imagens|*.jpg;*.jpeg;*.png;*.gif;*.webp;*.bmp|Todos os arquivos|*.*" })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    ChoosePhoto("photo", d.FileName);
                    _photoLabel.Text = "Foto escolhida: " + Path.GetFileName(_photoPath) + " (" + (new FileInfo(_photoPath).Length / 1024) + " KB)";
                    _photoStatus.Text = "";
                    _linksNote.Text = "";
                    _photoList.SetRows(null);
                    ResetDeclaration("photo"); // the declaration belongs to one photo
                }
            };
            _search.Click += delegate { SearchPhoto(); };
            col.Controls.Add(Row(_pick, _photoLabel));
            col.Controls.Add(DeclarationBlock("photo", UpdateSearchEnabled));
            col.Controls.Add(_search);
            col.Controls.Add(_budget);
            col.Controls.Add(_photoStatus);
            col.Controls.Add(_linksNote);
            col.Controls.Add(_photoList);
            _photoToApp.AccessibleName = "Levar os endereços encontrados para a foto ao Privora";
            _photoToApp.Enabled = false;
            _photoToApp.Click += delegate { SendToApp(_photoBridge, _photoBridgeStatus); };
            col.Controls.Add(Row(_photoToApp, _photoBridgeStatus));
            tab.Controls.Add(col);
            return tab;
        }

        private TabPage MultiTab()
        {
            var tab = new TabPage("Multibusca") { Name = "tabMulti" };
            var col = Column();
            col.Controls.Add(Lbl("Procure cópias de uma imagem sua ou autorizada em várias fontes de uma vez. Nada é enviado antes da sua confirmação, " +
                                 "que lista cada destino e o que ele recebe. Nada é publicado e nada fica gravado.", "multiIntro"));
            col.Controls.Add(Lbl(CoverageNotice.AdultSitesWeb, "adultNoteMulti"));
            _mPick.Click += delegate
            {
                using (var d = new OpenFileDialog { Title = "Escolher foto", Filter = "Imagens|*.jpg;*.jpeg;*.png;*.gif;*.webp;*.bmp|Todos os arquivos|*.*" })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    ChoosePhoto("multi", d.FileName);
                    _mPhotoLabel.Text = "Foto escolhida: " + Path.GetFileName(_mPhotoPath) + " (" + (new FileInfo(_mPhotoPath).Length / 1024) + " KB; o nome não é enviado)";
                    _mStatus.Text = ""; _sourceStatus.Items.Clear(); MultiList.SetRows(null);
                    ResetDeclaration("multi"); // the declaration belongs to one photo
                }
            };
            col.Controls.Add(Row(_mPick, _mPhotoLabel));
            col.Controls.Add(DeclarationBlock("multi", UpdateMultiEnabled));

            col.Controls.Add(Lbl("Fontes:", "sourcesLabel"));
            AddSource(col, "vision", "Google Cloud Vision: envia a foto inteira; busca visual no índice web do Google; exige faturamento ativo (pode cobrar)", false);
            AddSource(col, "commons", "Wikimedia Commons: envia só o SHA-1; cópias exatas e páginas Wikimedia que usam o arquivo (GlobalUsage)", true);
            AddSource(col, "ptwiki", "Wikipédia PT, acervo local: envia só o SHA-1; cópias exatas e páginas que usam o arquivo (imageusage)", false);
            AddSource(col, "enwiki", "Wikipédia EN, acervo local: envia só o SHA-1; cópias exatas e páginas que usam o arquivo (imageusage)", false);
            col.Controls.Add(Lbl("Commons, Wikipédia PT e Wikipédia EN são acervos diferentes da mesma rede Wikimedia e só acham cópias exatas (mesmos bytes), " +
                                 "não imagens parecidas.", "wikiNote"));
            col.Controls.Add(Lbl("TinEye, Bing, Yandex e StopNCII: não implementados (sem API gratuita permitida). Veja docs/MULTIBUSCA.md.", "notImplemented"));

            _strict.CheckedChanged += delegate { ApplyStrict(); };
            col.Controls.Add(_strict);
            col.Controls.Add(_billing);
            col.Controls.Add(_public);

            col.Controls.Add(Lbl("Contato do operador para a Wikimedia (exigido pela política de User-Agent; enviado só às fontes Wikimedia):", "contactLabel"));
            var saveC = Btn("Salvar contato", "saveContact");
            var clearC = Btn("Limpar contato", "clearContact");
            saveC.Click += delegate { SaveContact(); };
            clearC.Click += delegate { ClearContact(); };
            col.Controls.Add(Row(_contactBox, saveC, clearC));
            col.Controls.Add(_contactStatus);

            _mSearch.Click += delegate { RunMulti(); };
            col.Controls.Add(_mSearch);
            col.Controls.Add(_mStatus);
            col.Controls.Add(_sourceStatus);
            col.Controls.Add(MultiList);
            _multiToApp.AccessibleName = "Levar os endereços da Multibusca ao Privora";
            _multiToApp.Enabled = false;
            _multiToApp.Click += delegate { SendToApp(_multiBridge, _multiBridgeStatus); };
            col.Controls.Add(Row(_multiToApp, _multiBridgeStatus));

            string saved = ContactStore.Load(ContactStore.CurrentPath);
            if (saved != null) { Http.Contact = saved; _contactBox.Text = saved; }
            RefreshContactStatus();
            ApplyStrict();
            tab.Controls.Add(col);
            return tab;
        }

internal void SaveContact()
        {
            string c = _contactBox.Text.Trim();
            if (!Http.IsValidContact(c)) { _contactStatus.Text = "Contato inválido: use um e-mail, uma URL https ou \"wikipedia:pt; User:Nome\". Nada foi salvo."; return; }
            if (!ContactStore.Save(ContactStore.CurrentPath, c)) { _contactStatus.Text = "Não foi possível salvar o contato neste Windows."; return; }
            Http.Contact = c;
            RefreshContactStatus();
        }

        internal void ClearContact()
        {
            ContactStore.Clear(ContactStore.CurrentPath);
            Http.Contact = null;
            _contactBox.Clear();
            RefreshContactStatus();
        }

        private void AddSource(FlowLayoutPanel col, string id, string text, bool on)
        {
            var c = new CheckBox { Name = "src-" + id, Text = text, Checked = on, AutoSize = true, MaximumSize = new Size(780, 0) };
            c.CheckedChanged += delegate { UpdateMultiEnabled(); };
            _src[id] = c;
            col.Controls.Add(c);
        }

        private void ApplyStrict()
        {
            bool strict = _strict.Checked;
            _billing.Enabled = !strict;
            _src["vision"].Enabled = !strict;
            if (strict) { _billing.Checked = false; _src["vision"].Checked = false; }
            UpdateMultiEnabled();
        }

        private void RefreshContactStatus()
        {
            _contactStatus.Text = Http.Contact != null
                ? "Contato ativo: usado só no User-Agent das consultas à Wikimedia; fica salvo cifrado neste usuário do Windows."
                : "Sem contato: as fontes Wikimedia ficam indisponíveis. Preencha e salve o contato acima, ou defina a variável PRIVORA_NETPROBE_CONTACT.";
        }

        private void UpdateMultiEnabled()
        {
            bool any = false;
            foreach (var c in _src.Values) any |= c.Checked;
            _mSearch.Enabled = !_sending["multi"] && _mPhotoPath != null && any && DeclarationReady("multi");
        }

        private void RunMulti()
        {
            if (_mPhotoPath == null) return;
            string path = _mPhotoPath;
            var req = new SearchRequest { FileName = Path.GetFileName(path), PublicAuthorized = _public.Checked, StrictZeroCost = _strict.Checked, VisionBillingAccepted = _billing.Checked };
            var ids = new HashSet<string>();
            foreach (var kv in _src) if (kv.Value.Checked) ids.Add(kv.Key);
            var decl = BeginSend("multi"); // options above are read before the tab locks
            if (decl == null) return;
            _mStatus.Text = "Pesquisando…";
            _sourceStatus.Items.Clear(); MultiList.SetRows(null);
            var t = new Thread(() =>
            {
                MultiOutcome o;
                try { o = MultiSearch.RunDeclared(decl, path, File.ReadAllBytes, req, MultiSearch.DefaultSources(), ids, text => AskSafe(text, "Confirmar envio às fontes"), TimeSpan.FromSeconds(90)); }
                catch (Exception ex)
                {
                    o = new MultiOutcome();
                    o.Sources.Add(new SourceResult { SourceName = "Multibusca", State = SourceState.LocalFailure, Detail = ex.GetType().Name });
                }
                Post(() => ShowMultiResults(o));
            }) { IsBackground = true };
            t.Start();
        }

        /// <summary>Status per source first, then the merged virtual list: constant time whatever the number of URLs.</summary>
        internal void ShowMultiResults(MultiOutcome o)
        {
            EndSend("multi"); // one declaration, one send
            _sourceStatus.BeginUpdate();
            _sourceStatus.Items.Clear();
            foreach (var s in o.Sources)
                _sourceStatus.Items.Add(s.SourceName + ": " + MultiSearch.StateLabel(s.State) + (s.Hits.Count > 0 ? " (" + s.Hits.Count + " endereço(s))" : "") + (s.Detail != "" ? " — " + s.Detail : ""));
            _sourceStatus.EndUpdate();
            bool anySearched = o.Sources.Exists(s => s.State == SourceState.Found || s.State == SourceState.NoMatches);
            _mStatus.Text = o.Hits.Count > 0
                ? o.Hits.Count + " endereço(s) únicos. Duplo clique ou Enter abre no navegador; botão direito copia. São páginas de terceiros."
                : anySearched ? "Nenhuma correspondência nas fontes pesquisadas. Isso não prova que a imagem não esteja na internet. " + CoverageNotice.AdultSitesWeb
                : "Nenhuma fonte foi pesquisada; veja a situação de cada uma.";
            MultiList.SetRows(o.Hits);
            _multiBridge = HelperCore.BridgeItems(o);
            _multiToApp.Enabled = _multiBridge.Count > 0;
            _multiBridgeStatus.Text = "";
            RefreshBudget();
        }

        /// <summary>"Levar ao Privora": asks first, then writes the local encrypted hand-off (ADR-0014).</summary>
        private void SendToApp(List<Privora.Core.BridgeItem> items, Label status)
        {
            var r = HelperCore.SendToApp(BridgeSend.DataDir, items, DateTime.UtcNow,
                t => MessageBox.Show(this, t, "Levar ao Privora", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes);
            status.Text = r.Message;
            status.ForeColor = r.Ok ? SystemColors.ControlText : Color.DarkRed;
        }

        // ------------------------------------------------------------------------------------------ thread-safe UI

        /// <summary>Queues work on the UI thread; false (and no exception) when the window is closing or closed.</summary>
        internal bool Post(Action a)
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return false;
            try { BeginInvoke(a); return true; }
            catch (InvalidOperationException) { return false; }
        }

        /// <summary>Asks on the UI thread; a closed window counts as "No", so nothing is sent.</summary>
        internal bool AskSafe(string text, string title)
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return false;
            bool yes = false;
            MethodInvoker ask = delegate
            {
                if (IsDisposed) return;
                yes = MessageBox.Show(this, text, title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
            };
            try { if (InvokeRequired) Invoke(ask); else ask(); }
            catch (InvalidOperationException) { return false; }
            return yes;
        }

        // ------------------------------------------------------------------------------------------ behaviour

        private void RefreshKeyStatus() { _keyStatus.Text = HelperCore.KeyStatus(_keyExists); }

        private void RefreshBudget()
        {
            _budget.Text = "Limite local: " + HelperCore.BudgetUsed(HelperCore.BudgetPath, DateTime.UtcNow) + " de 900 tentativas usadas nos últimos 32 dias. " +
                           "Com faturamento ativo, uso acima das 1.000 unidades grátis do mês pode ser cobrado pelo Google.";
        }

        private void UpdateSearchEnabled() { _search.Enabled = !_sending["photo"] && _photoPath != null && DeclarationReady("photo"); }

        private void Busy(bool on, Label status)
        {
            _testControls.Enabled = !on;
            if (on) { status.Text = "Pesquisando…"; status.ForeColor = SystemColors.ControlText; }
            UseWaitCursor = on || _sending["photo"] || _sending["multi"];
        }

        /// <summary>Status first, then the virtual list: constant time whatever the number of URLs.</summary>
        internal void ShowControlsResults(ControlsOutcome o)
        {
            Busy(false, _controlsStatus);
            _controlsStatus.Text = HelperCore.ControlsMessage(o) + (o.Links.Count > 0 ? " " + o.Links.Count + " endereço(s) abaixo; são páginas de terceiros." : "");
            _controlsStatus.ForeColor = HelperCore.IsError(o.State) ? Color.DarkRed : SystemColors.ControlText;
            _controlsSummary.BeginUpdate();
            _controlsSummary.Items.Clear();
            foreach (var r in o.Rows) _controlsSummary.Items.Add(r);
            _controlsSummary.EndUpdate();
            var rows = new List<ResultRow>(o.Links.Count);
            foreach (var l in o.Links) rows.Add(new ResultRow { Group = l.Id, Kind = l.Kind == "pagina" ? "Página" : "Arquivo", Copy = l.Copy, Title = l.Title, Url = l.Url });
            ControlsList.SetRows(rows);
            RefreshBudget();
        }

        internal void ShowPhotoResults(SearchOutcome o)
        {
            EndSend("photo"); // one declaration, one send
            _photoStatus.Text = HelperCore.Message(o);
            _photoStatus.ForeColor = HelperCore.IsError(o.State) ? Color.DarkRed : SystemColors.ControlText;
            var rows = new List<ResultRow>();
            foreach (var h in o.Result.Pages) rows.Add(new ResultRow { Group = (rows.Count + 1).ToString(), Kind = "Página", Copy = h.FullMatch ? "completa" : "parcial", Title = h.Title, Url = h.Url });
            foreach (var h in o.Result.Files) rows.Add(new ResultRow { Group = (rows.Count + 1).ToString(), Kind = "Arquivo", Copy = h.FullMatch ? "completa" : "parcial", Title = "", Url = h.Url });
            _linksNote.Text = rows.Count == 0 ? "" :
                "Duplo clique ou Enter abre o endereço no navegador padrão; botão direito copia. São páginas de terceiros e podem mostrar conteúdo explícito.";
            _photoList.SetRows(rows);
            _photoBridge = HelperCore.BridgeItems(o);
            _photoToApp.Enabled = _photoBridge.Count > 0;
            _photoBridgeStatus.Text = "";
            RefreshBudget();
        }

        private void RunControls()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string outDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Privora-Local", "vision-controles", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Busy(true, _controlsStatus);
            _controlsSummary.Items.Clear();
            ControlsList.SetRows(null);
            var t = new Thread(() =>
            {
                ControlsOutcome o;
                try
                {
                    o = HelperCore.RunControls(baseDir, outDir, () => AskSafe("Enviar as 8 imagens públicas de teste ao Google Cloud Vision? Usa 8 tentativas. " +
                        "Com faturamento ativo, uso acima das 1.000 unidades grátis do mês pode ser cobrado. Nenhuma foto sua é enviada.", "Testar controles públicos"));
                }
                catch (Exception ex) { o = new ControlsOutcome { State = SearchState.LocalFailure, Detail = ex.GetType().Name }; }
                Post(() => ShowControlsResults(o));
            }) { IsBackground = true };
            t.Start();
        }

        private void SearchPhoto()
        {
            if (_photoPath == null) return;
            string path = _photoPath, name = Path.GetFileName(path);
            var decl = BeginSend("photo");
            if (decl == null) return;
            int kb;
            try { kb = (int)(new FileInfo(path).Length / 1024); } catch (IOException) { kb = 0; }
            int used = HelperCore.BudgetUsed(HelperCore.BudgetPath, DateTime.UtcNow);
            _photoStatus.Text = "Pesquisando…"; _photoStatus.ForeColor = SystemColors.ControlText;
            _linksNote.Text = "";
            _photoList.SetRows(null);
            var t = new Thread(() =>
            {
                SearchOutcome o;
                try
                {
                    o = HelperCore.SearchDeclaredPhoto(decl, path, File.ReadAllBytes,
                        () => AskSafe(HelperCore.OwnPhotoConfirmation(name, kb, used), "Confirmar envio ao Google"));
                }
                catch (Exception ex) { o = new SearchOutcome { State = SearchState.LocalFailure, Detail = ex.GetType().Name }; }
                Post(() => ShowPhotoResults(o));
            }) { IsBackground = true };
            t.Start();
        }

        internal static void OpenUrl(string url)
        {
            if (!HelperCore.IsClickable(url) || Environment.GetEnvironmentVariable("PRIVORA_TEST_NO_BROWSER") == "1") return;
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception) { MessageBox.Show("Não foi possível abrir o navegador padrão. Copie o endereço com o botão direito.", "Abrir endereço"); }
        }
    }
}
