using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PptFontes
{
    public sealed class MainForm : Form
    {
        readonly Color navy = Color.FromArgb(22, 41, 56), teal = Color.FromArgb(0, 119, 107);
        FontReport report;
        Catalog catalog;
        readonly IFontHttp http = new FontHttp();
        readonly HashSet<string> selected = new HashSet<string>();
        CancellationTokenSource cancellation;
        bool busy, filling;
        string lastFolder;
        TextBox pathBox, filter, details;
        DataGridView grid;
        Label summary, status, catalogStatus, slideInfo;
        ComboBox slideChoice;
        string slideFont;
        CheckBox showDeclared, onlineSearch;
        Button choose, search, refresh, download, export, cancel, openFolder, web, adobe, microsoft, recheckInstalled, packLocal, diagnostics, showSlide, previousSlide, nextSlide, markAll, markMissing;
        ProgressBar progress;
        public MainForm(string initialPath)
        {
            Text = "PPT Fontes 1.4 | Lucas Pagliuso";
            ClientSize = new Size(1240, 885); MinimumSize = new Size(1050, 780);
            StartPosition = FormStartPosition.CenterScreen; Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Font; BackColor = Color.FromArgb(244, 247, 248); AllowDrop = true;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22, 16, 22, 12), RowCount = 9, ColumnCount = 1 };
            foreach (float height in new[] { 69f, 49f, 50f, 32f, 38f }) root.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            foreach (float height in new[] { 190f, 48f, 27f }) root.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); Controls.Add(root);
            var header = new Panel { Dock = DockStyle.Fill };
            header.Controls.Add(new Label { Text = "PPT FONTES", AutoSize = true, Location = new Point(0, 0), Font = new Font("Segoe UI", 23, FontStyle.Bold), ForeColor = navy });
            header.Controls.Add(new Label { Text = "As fontes da sua apresentação, prontas para conferir e baixar.", AutoSize = true, Location = new Point(2, 45), ForeColor = Color.FromArgb(75, 93, 106) });
            root.Controls.Add(header, 0, 0);
            var fileRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
            fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 195)); fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 163));
            pathBox = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, Margin = new Padding(0, 9, 12, 0), Text = "Escolha ou arraste uma apresentação .PPTX" };
            choose = MakeButton("Escolher PPT", async delegate { using (var d = new OpenFileDialog { Filter = "PowerPoint|*.pptx;*.pptm;*.ppsx;*.ppsm;*.potx;*.potm;*.ppt;*.pps;*.pot", Title = "Escolha a apresentação" }) if (d.ShowDialog(this) == DialogResult.OK) await Analyze(d.FileName); }, true);
            onlineSearch = new CheckBox { Text = "Consultar catálogos online", AutoSize = true, Checked = true, Margin = new Padding(0, 10, 8, 0) };
            choose.Dock = DockStyle.Top; fileRow.Controls.Add(pathBox, 0, 0); fileRow.Controls.Add(onlineSearch, 1, 0); fileRow.Controls.Add(choose, 2, 0); root.Controls.Add(fileRow, 0, 1);
            var actions = Flow();
            search = MakeButton("Buscar fontes", async delegate { await Search(false); }, false);
            refresh = MakeButton("Atualizar catálogos", async delegate { await Search(true); }, false);
            export = MakeButton("Salvar relatório", delegate { Export(); }, false);
            packLocal = MakeButton("Criar ZIP das fontes locais", async delegate { await PackLocal(); }, true);
            cancel = MakeButton("Cancelar", delegate { if (cancellation != null) cancellation.Cancel(); }, false); cancel.Enabled = false;
            actions.Controls.AddRange(new Control[] { search, refresh, export, packLocal, cancel });
            progress = new ProgressBar { Width = 155, Height = 22, Margin = new Padding(10, 9, 0, 0), Visible = false, Style = ProgressBarStyle.Marquee };
            actions.Controls.Add(progress); root.Controls.Add(actions, 0, 2);
            var catalogRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            catalogRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            catalogRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); catalogRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            catalogStatus = new Label { Dock = DockStyle.Fill, Text = "Catálogos ainda não consultados. O ZIP local funciona sem internet.", AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.FromArgb(75, 93, 106) };
            diagnostics = MakeButton("Ver diagnóstico", delegate { if (catalog != null) MessageBox.Show(this, catalog.Diagnostics, "Resultado das consultas", MessageBoxButtons.OK, catalog.Complete ? MessageBoxIcon.Information : MessageBoxIcon.Warning); }, false);
            diagnostics.MinimumSize = new Size(120, 27); diagnostics.Height = 27; diagnostics.Dock = DockStyle.Fill; diagnostics.Margin = new Padding(0);
            catalogRow.Controls.Add(catalogStatus, 0, 0); catalogRow.Controls.Add(diagnostics, 1, 0); root.Controls.Add(catalogRow, 0, 3);
            summary = new Label { Dock = DockStyle.Fill, ForeColor = navy, Font = new Font("Segoe UI", 10, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, Text = "Busca: Google Fonts, Fontsource e Fontshare. Adobe Fonts: consulta e ativação com sua conta." };
            root.Controls.Add(summary, 0, 4);
            grid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AutoGenerateColumns = false, BackgroundColor = Color.White, BorderStyle = BorderStyle.None, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = true, AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None, EnableHeadersVisualStyles = false };
            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = navy, ForeColor = Color.White, Font = new Font("Segoe UI", 9, FontStyle.Bold), Padding = new Padding(4) };
            grid.ColumnHeadersHeight = 37; grid.RowTemplate.Height = 32;
            grid.DefaultCellStyle = new DataGridViewCellStyle { ForeColor = navy, SelectionBackColor = Color.FromArgb(219, 238, 235), SelectionForeColor = navy, Padding = new Padding(3) };
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(247, 249, 250);
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Pick", HeaderText = "Usar", Width = 58 });
            AddColumn("Name", "Fonte no PPT", 175); AddColumn("Usage", "Uso", 95);
            grid.Columns.Add(new DataGridViewLinkColumn { Name = "Slides", HeaderText = "Slides", Width = 105, ReadOnly = true, LinkBehavior = LinkBehavior.HoverUnderline, TrackVisitedState = false });
            AddColumn("Installed", "Instalada", 80); AddColumn("Source", "Catálogo", 170); AddColumn("Status", "Situação", 235);
            grid.Columns["Status"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns.Add(new DataGridViewLinkColumn { Name = "Adobe", HeaderText = "Adobe Fonts", Width = 108, ReadOnly = true, LinkBehavior = LinkBehavior.HoverUnderline, TrackVisitedState = false });
            grid.Columns.Add(new DataGridViewLinkColumn { Name = "Microsoft", HeaderText = "Microsoft", Width = 100, ReadOnly = true, LinkBehavior = LinkBehavior.HoverUnderline, TrackVisitedState = false });
            grid.CellContentClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == grid.Columns["Adobe"].Index && !busy)
                    OpenAdobe((FontUse)grid.Rows[e.RowIndex].Tag);
                else if (e.RowIndex >= 0 && e.ColumnIndex == grid.Columns["Slides"].Index && !busy) ShowCurrentSlide();
                else if (e.RowIndex >= 0 && e.ColumnIndex == grid.Columns["Microsoft"].Index && !busy) OpenMicrosoft((FontUse)grid.Rows[e.RowIndex].Tag);
            };
            grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e) { if (e.RowIndex >= 0 && e.ColumnIndex > 0 && e.ColumnIndex != grid.Columns["Adobe"].Index && e.ColumnIndex != grid.Columns["Microsoft"].Index && !busy) ShowCurrentSlide(); };
            grid.CellValueChanged += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (filling || e.RowIndex < 0 || e.ColumnIndex != 0) return;
                var f = grid.Rows[e.RowIndex].Tag as FontUse; if (f == null) return;
                bool value = Convert.ToBoolean(grid.Rows[e.RowIndex].Cells[0].Value);
                if (value && !f.Found) { filling = true; grid.Rows[e.RowIndex].Cells[0].Value = false; filling = false; status.Text = f.MicrosoftDownloadUrl != null ? "Para esta fonte, use Baixar na Microsoft e conclua o download no site oficial." : "Esta fonte ainda não tem um download confirmado nos catálogos."; return; }
                if (value) selected.Add(Names.Key(f.Name)); else selected.Remove(Names.Key(f.Name)); UpdateControls();
            };
            grid.CurrentCellDirtyStateChanged += delegate { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.SelectionChanged += delegate { ShowDetails(); };
            root.Controls.Add(grid, 0, 5);
            var below = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Margin = new Padding(0, 7, 0, 0) };
            below.RowStyles.Add(new RowStyle(SizeType.Absolute, 38)); below.RowStyles.Add(new RowStyle(SizeType.Absolute, 38)); below.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var filters = Flow();
            showDeclared = new CheckBox { Text = "Mostrar fontes apenas declaradas / tema", AutoSize = true, Margin = new Padding(0, 6, 16, 0) };
            showDeclared.CheckedChanged += delegate { FillGrid(); };
            filter = new TextBox { Width = 185, Margin = new Padding(0, 3, 8, 0) }; filter.TextChanged += delegate { FillGrid(); };
            filters.Controls.Add(showDeclared); filters.Controls.Add(new Label { Text = "Filtrar:", AutoSize = true, Margin = new Padding(0, 6, 5, 0) }); filters.Controls.Add(filter);
            markMissing = MakeButton("Marcar faltantes", delegate { Mark(true); }, false); markAll = MakeButton("Marcar disponíveis", delegate { Mark(false); }, false);
            markMissing.Height = markAll.Height = 30; markMissing.Font = markAll.Font = new Font("Segoe UI", 9);
            filters.Controls.Add(markMissing); filters.Controls.Add(markAll); below.Controls.Add(filters, 0, 0);
            var slideRow = Flow();
            slideRow.Controls.Add(new Label { Text = "Ocorrências:", AutoSize = true, Margin = new Padding(0, 8, 8, 0) });
            slideChoice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 115, Margin = new Padding(0, 4, 9, 0) };
            slideChoice.SelectedIndexChanged += delegate { UpdateSlideControls(); };
            showSlide = MakeButton("Ver slide no PowerPoint", delegate { ShowCurrentSlide(); }, false);
            previousSlide = MakeButton("Anterior", delegate { MoveSlide(-1); }, false);
            nextSlide = MakeButton("Próximo", delegate { MoveSlide(1); }, false);
            foreach (var button in new[] { showSlide, previousSlide, nextSlide }) { button.MinimumSize = new Size(80, 30); button.Height = 30; }
            slideInfo = new Label { AutoSize = true, ForeColor = Color.FromArgb(75, 93, 106), Margin = new Padding(3, 8, 0, 0) };
            slideRow.Controls.AddRange(new Control[] { slideChoice, showSlide, previousSlide, nextSlide, slideInfo }); below.Controls.Add(slideRow, 0, 1);
            details = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Text = "Selecione uma fonte para ver os estilos, os locais de uso e os detalhes da busca.\r\nFontes identificadas em temas ficam disponíveis no filtro acima." };
            below.Controls.Add(details, 0, 2); root.Controls.Add(below, 0, 6);
            var footer = Flow();
            download = MakeButton("Baixar marcadas", async delegate { await Download(); }, true);
            openFolder = MakeButton("Abrir pasta", delegate { if (lastFolder != null && Directory.Exists(lastFolder)) Process.Start(new ProcessStartInfo(lastFolder) { UseShellExecute = true }); }, false);
            web = MakeButton("Pesquisar fonte na web", delegate { OpenWeb(); }, false);
            adobe = MakeButton("Adobe Fonts", delegate { if (grid.CurrentRow != null) OpenAdobe((FontUse)grid.CurrentRow.Tag); }, false);
            microsoft = MakeButton("Baixar na Microsoft", delegate { if (grid.CurrentRow != null) OpenMicrosoft((FontUse)grid.CurrentRow.Tag); }, false);
            recheckInstalled = MakeButton("Verificar instaladas", async delegate { await RecheckInstalled(); }, false);
            footer.Controls.AddRange(new Control[] { download, openFolder, adobe, microsoft, recheckInstalled, web }); root.Controls.Add(footer, 0, 7);
            status = new Label { Dock = DockStyle.Fill, ForeColor = Color.FromArgb(75, 93, 106), AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, Text = "Pronto. O arquivo original permanece intacto." }; root.Controls.Add(status, 0, 8);
            DragEnter += delegate(object s, DragEventArgs e) { if (!busy && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += delegate(object s, DragEventArgs e)
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length == 0 || busy) return;
                string path = files[0];
                // Leave the OLE drag/drop callback before starting asynchronous UI work.
                BeginInvoke((Action)(async delegate { if (!IsDisposed) await Analyze(path); }));
            };
            FormClosing += delegate(object s, FormClosingEventArgs e) { if (busy) { e.Cancel = true; if (cancellation != null) cancellation.Cancel(); status.Text = "Cancelando a operação. Feche novamente quando terminar."; } };
            Shown += async delegate { if (!string.IsNullOrEmpty(initialPath)) await Analyze(initialPath); };
            UpdateControls();
        }
        Func<string,Task> sharedLoader;
        public bool IsWorking { get { return busy; } }
        public FontReport LoadedReport { get { return report; } }
        public bool SearchOnLoad { get { return onlineSearch.Checked; } }
        public event EventHandler WorkStateChanged;
        public void RequestCancellation(){if(cancellation!=null)cancellation.Cancel();}
        public Task SearchWorkspaceAsync(){return Search(false);}
        public Task PackWorkspaceFontsAsync(){return PackLocal();}
        public void ClearWorkspace(){ResetForAnalysis("");summary.Text="Escolha uma apresentação para começar.";status.Text="Pronto.";}
        public void AcceptReport(FontReport found)
        {
            if(found==null)throw new ArgumentNullException("found");ResetForAnalysis(found.Presentation);report=found;FillGrid();
            status.Text="Análise local concluída. Use o ZIP local ou Buscar fontes para consultar os catálogos.";
        }
        public void ConfigureWorkspace(Func<string,Task> loader)
        {
            sharedLoader=loader;TopLevel=false;FormBorderStyle=FormBorderStyle.None;MinimumSize=Size.Empty;Dock=DockStyle.Fill;
            var root=(TableLayoutPanel)Controls[0];root.Padding=new Padding(14,8,14,12);
            for(int row=0;row<2;row++){root.GetControlFromPosition(0,row).Visible=false;root.RowStyles[row].SizeType=SizeType.Absolute;root.RowStyles[row].Height=0;}
            onlineSearch.Checked=false;onlineSearch.Parent.Controls.Remove(onlineSearch);root.GetControlFromPosition(0,2).Controls.Add(onlineSearch);
        }
        void AddColumn(string name, string title, int width) { grid.Columns.Add(new DataGridViewTextBoxColumn { Name = name, HeaderText = title, Width = width, ReadOnly = true, SortMode = DataGridViewColumnSortMode.Automatic }); }
        FlowLayoutPanel Flow() { return new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = Padding.Empty }; }
        Button MakeButton(string text, EventHandler handler, bool accent)
        {
            var button = new Button { Text = text, AutoSize = true, Height = 36, MinimumSize = new Size(105, 36), FlatStyle = FlatStyle.Flat, Padding = new Padding(8, 0, 8, 0), Margin = new Padding(0, 3, 9, 3), BackColor = accent ? teal : Color.White, ForeColor = accent ? Color.White : navy, UseVisualStyleBackColor = false };
            button.FlatAppearance.BorderColor = accent ? teal : Color.FromArgb(202, 213, 219); button.Click += handler; return button;
        }
        void SetBusy(bool value)
        {
            busy = value; progress.Visible = value;
            if (value) { if (cancellation != null) cancellation.Dispose(); cancellation = new CancellationTokenSource(); }
            UpdateControls();if(WorkStateChanged!=null)WorkStateChanged(this,EventArgs.Empty);
        }
        void UpdateControls()
        {
            if (choose == null || grid == null || download == null) return;
            choose.Enabled = !busy; search.Enabled = refresh.Enabled = report != null && !busy;
            packLocal.Enabled = report != null && !busy; onlineSearch.Enabled = !busy;
            diagnostics.Enabled = catalog != null && !busy;
            export.Enabled = report != null && !busy; cancel.Enabled = busy;
            download.Enabled = report != null && catalog != null && selected.Count > 0 && !busy;
            download.Text = "Baixar marcadas" + (selected.Count > 0 ? " (" + selected.Count + ")" : "");
            openFolder.Enabled = !busy && lastFolder != null;
            markAll.Enabled = markMissing.Enabled = report != null && catalog != null && !busy;
            web.Enabled = adobe.Enabled = recheckInstalled.Enabled = report != null && !busy; grid.Enabled = !busy; showDeclared.Enabled = filter.Enabled = !busy;
            var currentFont = grid.CurrentRow == null ? null : grid.CurrentRow.Tag as FontUse;
            microsoft.Enabled = !busy && report != null && currentFont != null && currentFont.MicrosoftDownloadUrl != null;
            UpdateSlideControls();
        }
        void Tell(string message)
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke((Action)delegate { if (!IsDisposed) status.Text = message; });
        }
        async Task Analyze(string path)
        {
            if(sharedLoader!=null){await sharedLoader(path);return;}
            if (busy) return;
            SetBusy(true);
            try
            {
                ResetForAnalysis(path);
                status.Text = "Lendo slides, temas, layouts e fontes incorporadas…";
                report = await Task.Run(() => Scanner.Scan(path, cancellation.Token)); FillGrid();
                if (onlineSearch.Checked) await SearchCore(false);
                else status.Text = "Análise local concluída. Use Criar ZIP das fontes locais ou Buscar fontes para consultar a internet.";
            }
            catch (OperationCanceledException) { status.Text = "Análise / busca cancelada. Os resultados já lidos foram preservados."; }
            catch (Exception ex) { Error(ex); }
            finally { SetBusy(false); }
        }
        void ResetForAnalysis(string path)
        {
            filling = true; grid.SuspendLayout();
            try
            {
                // Clearing rows raises SelectionChanged while CurrentRow may still refer to
                // the old deck. Suppress those callbacks before dropping its report.
                grid.EndEdit(); grid.Rows.Clear();
                report = null; catalog = null; selected.Clear(); slideFont = null;
                slideChoice.Items.Clear(); filter.Clear(); details.Clear();
                pathBox.Text = path; lastFolder = null;
                summary.Text = "Lendo a nova apresentação…";
                catalogStatus.Text = "Catálogos ainda não consultados.";
            }
            finally { filling = false; grid.ResumeLayout(); UpdateControls(); }
        }
        async Task Search(bool force)
        {
            if (busy || report == null) return; SetBusy(true);
            try { await SearchCore(force); }
            catch (OperationCanceledException) { status.Text = "Busca cancelada. Clique em Buscar fontes para tentar novamente."; }
            catch (Exception ex) { Error(ex); }
            finally { SetBusy(false); }
        }
        async Task SearchCore(bool force)
        {
            catalog = new Catalog(http, Program.CacheFolder);
            await Task.Run(delegate { catalog.Load(cancellation.Token, Tell, force); catalog.Resolve(report, cancellation.Token); });
            selected.Clear(); foreach (var f in report.Fonts.Where(x => x.Found && x.UsedInText && !x.Installed)) selected.Add(Names.Key(f.Name));
            FillGrid();
            catalogStatus.Text = catalog.Summary;
            int unresolved = report.Fonts.Count(x => x.UsedInText && !x.Found && x.MicrosoftDownloadUrl == null);
            status.Text = catalog.Complete ? "Busca concluída em 3 catálogos. " + unresolved + " fonte(s) de texto sem download online. As instaladas continuam disponíveis no PC." : "Um catálogo não foi concluído. Veja qual falhou na linha acima e use Ver diagnóstico para o motivo.";
            if (catalog.Warnings.Count > 0) details.Text = string.Join("\r\n\r\n", catalog.Warnings) + "\r\n\r\nA análise local continua disponível. Uma falha de consulta não significa que a fonte não existe.";
        }
        void FillGrid()
        {
            if (report == null || grid == null) return;
            string prior = grid.CurrentRow != null && grid.CurrentRow.Tag is FontUse ? ((FontUse)grid.CurrentRow.Tag).Name : null;
            filling = true; grid.Rows.Clear();
            foreach (var f in report.Fonts.Where(x => (showDeclared.Checked || x.UsedInText || x.Embedded) && (filter.Text.Length == 0 || (x.Name + " " + x.Status + " " + x.Source).IndexOf(filter.Text, StringComparison.CurrentCultureIgnoreCase) >= 0)))
            {
                string slideList = f.Slides.Count == 0 ? "—" : string.Join(", ", f.Slides);
                int row = grid.Rows.Add(selected.Contains(Names.Key(f.Name)), f.Name, f.Usage, slideList, f.Installed ? "Sim" : "Não", f.Source, f.Status, f.AdobeLinkLabel, f.MicrosoftLinkLabel);
                grid.Rows[row].Tag = f; grid.Rows[row].Cells["Slides"].ToolTipText = slideList;
                grid.Rows[row].Cells["Status"].ToolTipText = f.Detail;
                grid.Rows[row].Cells["Name"].ToolTipText = f.Name;
                grid.Rows[row].Cells["Microsoft"].ToolTipText = f.MicrosoftStatus;
                if (!f.Found && !f.Installed && f.Status != "Aguardando busca") grid.Rows[row].Cells["Status"].Style.ForeColor = Color.FromArgb(157, 71, 31);
                if (f.Status.StartsWith("Baixada") || f.MicrosoftDownloadUrl != null) grid.Rows[row].Cells["Status"].Style.ForeColor = teal;
                if (f.Name == prior) grid.CurrentCell = grid.Rows[row].Cells["Name"];
            }
            filling = false;
            summary.Text = report.SlideCount + " slides  •  " + report.Fonts.Count(x => x.UsedInText) + " fontes de texto  •  " + report.Fonts.Count(x => !x.UsedInText) + " apenas declaradas  •  " + report.Fonts.Count(x => x.UsedInText && x.Installed) + " instaladas  •  " + report.Fonts.Count(x => x.Found || x.MicrosoftDownloadUrl != null) + " com download  •  " + report.Fonts.Count(x => x.UsedInText && !x.Installed) + " faltam no PC";
            ShowDetails(); UpdateControls();
        }
        void ShowDetails()
        {
            if (filling || details == null) return;
            if (report == null || grid.CurrentRow == null)
            {
                slideFont = null; if (slideChoice != null) slideChoice.Items.Clear(); if (microsoft != null) microsoft.Enabled = false; UpdateSlideControls(); return;
            }
            var f = grid.CurrentRow.Tag as FontUse; if (f == null || !report.Fonts.Contains(f)) return;
            SetSlideFont(f);
            microsoft.Enabled = !busy && f.MicrosoftDownloadUrl != null;
            details.Text = f.Name + (f.Embedded ? "  •  incorporada no PPT" : "") + "\r\n" + f.Status + " | " + f.Source + "\r\n" + (f.MatchNote ?? "") + " " + f.Detail + (f.MicrosoftDownloadUrl == null ? "" : "\r\nMicrosoft: " + f.MicrosoftDownloadUrl + "\r\n" + f.MicrosoftStatus) + "\r\nAdobe Fonts: " + f.AdobeStatus + "\r\nEstilos: " + string.Join(", ", f.Styles) + "\r\nLocais: " + string.Join("; ", f.Locations) + "\r\n\r\n" + string.Join("\r\n", report.Warnings);
        }
        void Mark(bool missing)
        {
            if (report == null) return; selected.Clear();
            foreach (DataGridViewRow row in grid.Rows)
            {
                var f = (FontUse)row.Tag;
                if (f.Found && (!missing || !f.Installed)) selected.Add(Names.Key(f.Name));
            }
            FillGrid();
        }
        async Task Download()
        {
            if (busy || report == null || catalog == null) return;
            var list = report.Fonts.Where(x => selected.Contains(Names.Key(x.Name)) && x.Found).ToList(); if (list.Count == 0) return;
            string parent;
            using (var d = new FolderBrowserDialog { Description = "Escolha onde salvar as fontes. Será criada uma pasta própria para este PPT.", ShowNewFolderButton = true })
            { if (d.ShowDialog(this) != DialogResult.OK) return; parent = d.SelectedPath; }
            SetBusy(true);
            try
            {
                lastFolder = Downloads.NewFolder(parent, report.Presentation);
                await Task.Run(() => new Downloads(http, catalog).Download(report, list, lastFolder, cancellation.Token, Tell));
                int done = list.Count(x => x.Status == "Baixada"), failed = list.Count - done;
                status.Text = done + " família(s) baixada(s). " + failed + " com pendência. Use Abrir pasta para acessar fontes e relatório.";
                FillGrid();
                MessageBox.Show(this, done + " família(s) concluída(s).\r\n" + failed + " com pendência.\r\n\r\n" + lastFolder + "\r\n\r\nOs downloads não instalam nem substituem fontes automaticamente. Após instalar pelo Windows, reabra o PowerPoint.", "Download concluído", MessageBoxButtons.OK, failed == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (OperationCanceledException) { status.Text = "Download cancelado. Os arquivos concluídos e o relatório foram preservados."; FillGrid(); }
            catch (Exception ex) { Error(ex); FillGrid(); }
            finally { SetBusy(false); }
        }
        void Export()
        {
            if (report == null) return;
            using (var d = new FolderBrowserDialog { Description = "Escolha onde salvar o relatório TXT, CSV e JSON." })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { lastFolder = Downloads.NewFolder(d.SelectedPath, report.Presentation); Reports.Save(report, lastFolder); status.Text = "Relatório salvo em " + lastFolder; UpdateControls(); }
                catch (Exception ex) { Error(ex); }
            }
        }
        void OpenWeb()
        {
            if (grid.CurrentRow == null) return;
            var f = (FontUse)grid.CurrentRow.Tag;
            string url = f.GoogleId != null ? "https://fonts.google.com/specimen/" + Uri.EscapeDataString(f.MatchedFamily ?? f.Name) : f.FontsourceId != null ? "https://fontsource.org/fonts/" + Uri.EscapeDataString(f.FontsourceId) : f.FontshareId != null ? "https://www.fontshare.com/fonts/" + Uri.EscapeDataString(f.FontshareId) : "https://www.google.com/search?q=" + Uri.EscapeDataString("\"" + f.Name + "\" fonte font");
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception ex) { Error(ex); }
        }
        void OpenAdobe(FontUse f)
        {
            try
            {
                Process.Start(new ProcessStartInfo(f.AdobeSearchUrl) { UseShellExecute = true });
                status.Text = f.AdobeStatus;
            }
            catch (Exception ex) { Error(ex); }
        }
        void OpenMicrosoft(FontUse f)
        {
            if (f == null || f.MicrosoftDownloadUrl == null) return;
            try
            {
                Process.Start(new ProcessStartInfo(f.MicrosoftDownloadUrl) { UseShellExecute = true });
                status.Text = "No site da Microsoft, baixe o ZIP da Aptos e instale as fontes. Depois use Verificar instaladas e reabra o PowerPoint.";
            }
            catch (Exception ex) { Error(ex); }
        }
        async Task RecheckInstalled()
        {
            if (busy || report == null) return;
            SetBusy(true);
            try
            {
                await Task.Run(() => Scanner.RefreshInstalled(report));
                foreach (var font in report.Fonts)
                {
                    if (font.Installed) selected.Remove(Names.Key(font.Name));
                    if (catalog != null && !font.Status.StartsWith("Baixada")) catalog.ResolveOne(font);
                }
                FillGrid();
                status.Text = "Instalação conferida no Windows. Reabra o PowerPoint para atualizar a lista de fontes.";
            }
            catch (Exception ex) { Error(ex); }
            finally { SetBusy(false); }
        }
        async Task PackLocal()
        {
            if (busy || report == null) return;
            SetBusy(true);
            try
            {
                var result = await Task.Run(delegate
                {
                    var inventory = LocalFontInventory.Discover(cancellation.Token, Tell);
                    return LocalFontBundle.Create(report, inventory, cancellation.Token, Tell);
                });
                lastFolder = Path.GetDirectoryName(result.ArchivePath);
                status.Text = "ZIP criado ao lado do PPT: " + Path.GetFileName(result.ArchivePath) + " • " + result.FilesPacked + " arquivo(s), " + result.FontsPending + " pendência(s).";
                MessageBox.Show(this, "ZIP criado na pasta da apresentação:\r\n\r\n" + result.ArchivePath + "\r\n\r\n" + result.FilesPacked + " arquivo(s) de fonte incluído(s).\r\n" + result.FontsPending + " referência(s) com pendência.\r\n\r\nO relatório dentro do ZIP informa o que foi incluído e o que ficou faltando. Fontes gerenciadas pelo Adobe Fonts precisam ser ativadas na máquina de destino.", "Fontes locais empacotadas", MessageBoxButtons.OK, result.FontsPending > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            }
            catch (OperationCanceledException) { status.Text = "Empacotamento cancelado. Nenhum ZIP incompleto foi mantido."; }
            catch (Exception ex) { Error(ex); }
            finally { SetBusy(false); }
        }
        void SetSlideFont(FontUse font)
        {
            if (slideChoice == null || slideFont == font.Name) return;
            slideFont = font.Name; slideChoice.Items.Clear();
            foreach (int slide in font.Slides.Distinct().OrderBy(x => x)) slideChoice.Items.Add(slide);
            if (slideChoice.Items.Count > 0) slideChoice.SelectedIndex = 0;
            UpdateSlideControls();
        }
        void UpdateSlideControls()
        {
            if (showSlide == null || slideChoice == null || previousSlide == null || nextSlide == null || slideInfo == null) return;
            int index = slideChoice.SelectedIndex, count = slideChoice.Items.Count;
            slideChoice.Enabled = !busy && count > 0; showSlide.Enabled = !busy && index >= 0;
            previousSlide.Enabled = !busy && index > 0; nextSlide.Enabled = !busy && index >= 0 && index + 1 < count;
            slideInfo.Text = count > 0 ? (index + 1) + " de " + count + " ocorrências" : "Sem slide associado (tema / mestre / layout)";
        }
        void MoveSlide(int delta)
        {
            int index = slideChoice.SelectedIndex + delta;
            if (index < 0 || index >= slideChoice.Items.Count || busy) return;
            slideChoice.SelectedIndex = index; ShowCurrentSlide();
        }
        void ShowCurrentSlide()
        {
            if (busy || report == null || slideChoice.SelectedItem == null) return;
            try
            {
                int slide = (int)slideChoice.SelectedItem;
                PowerPointSlideNavigator.Show(report.Presentation, slide);
                status.Text = "Slide " + slide + " aberto no PowerPoint para conferir a fonte " + slideFont + ".";
            }
            catch (Exception ex) { Error(ex); }
        }
        void Error(Exception ex) { status.Text = ex.Message; MessageBox.Show(this, ex.Message, "PPT Fontes", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}
