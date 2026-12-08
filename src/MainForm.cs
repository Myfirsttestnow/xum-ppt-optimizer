using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PptVideoSeparador
{
    public sealed class MainForm : Form
    {
        private Analysis analysis;
        private bool busy;
        private TextBox pathBox, details;
        private DataGridView grid;
        private Label summary, status, posterLabel, destination;
        private PictureBox poster;
        private ProgressBar progress;
        private CheckBox folders;
        private CheckBox applyEdits;
        private RenderSettings renderSettings=new RenderSettings();
        private Button renderButton;
        private Label renderMode;
        private ComboBox bulkCategory;
        private ComboBox exportFormat;
        private ComboBox outputPreset,bulkScope;
        private NumericUpDown outputWidth,outputHeight;
        private bool changingOutput,selectingSlide;
        private Button cancelButton;
        private Button optimizeButton;
        private Button combineButton;
        private Button playbackButton,mainVideosButton,repairButton;
        private CancellationTokenSource exportCancellation;
        private Button exportButton, openFolder, playButton, slideButton;
        private FlowLayoutPanel actions, bulk;
        private Image currentImage;
        private string previewDirectory;
        private int previewGeneration;
        public MainForm(string initialPath)
        {
            Text="PPT Mídias | Otimizar e Extrair 2.0.1";Width=1280;Height=950;MinimumSize=new Size(1160,830);
            StartPosition=FormStartPosition.CenterScreen;Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Font;
            BackColor=Color.FromArgb(243,245,248);AllowDrop=true;
            var root=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(20) };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(int height in new[]{72,55,44,42})root.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
            root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,218));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,138));root.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
            Controls.Add(root);
            var heading=new Panel { Dock=DockStyle.Fill };
            heading.Controls.Add(new Label { Text="OTIMIZAR E EXTRAIR",Font=new Font("Segoe UI",20,FontStyle.Bold),AutoSize=true,Location=new Point(0,0),ForeColor=Color.FromArgb(25,40,60) });
            heading.Controls.Add(new Label { Text="Crie uma cópia mais leve. Revise e extraia vídeos em H.264 ou DXV3, com apresentação e slide no nome.",AutoSize=true,Location=new Point(2,43),ForeColor=Color.FromArgb(83,96,115) });
            root.Controls.Add(heading,0,0);
            var fileRow=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=2,RowCount=1 };
            fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));
            pathBox=new TextBox { Dock=DockStyle.Fill,ReadOnly=true };
            pathBox.Margin=new Padding(0,9,12,0);fileRow.Controls.Add(pathBox,0,0);
            var choose=Button("Escolher PPT…",async delegate { await ChooseFile(); });choose.Dock=DockStyle.Top;fileRow.Controls.Add(choose,1,0);root.Controls.Add(fileRow,0,1);
            actions=Flow();actions.Controls.Add(Button("Usar PPT aberto",async delegate { await UseOpenPresentation(); }));
            actions.Controls.Add(Button("Analisar novamente",async delegate { if(!string.IsNullOrEmpty(pathBox.Text))await Analyze(pathBox.Text); }));
            mainVideosButton=Button("Vídeos principais…",async delegate { await ExtractMainVideos(); });actions.Controls.Add(mainVideosButton);
            actions.Controls.Add(new Label { Text="Saída do PPT:",AutoSize=true,Margin=new Padding(12,7,6,0) });
            outputPreset=new ComboBox { Name="presentationOutput",DropDownStyle=ComboBoxStyle.DropDownList,Width=190 };outputPreset.Items.AddRange(new object[]{"Full HD (1920 × 1080)","4K (3840 × 2160)","Personalizada / LED"});outputPreset.SelectedIndex=0;actions.Controls.Add(outputPreset);
            outputWidth=new NumericUpDown { Name="outputWidth",Minimum=320,Maximum=32768,Value=1920,Width=76 };outputHeight=new NumericUpDown { Name="outputHeight",Minimum=180,Maximum=32768,Value=1080,Width=76 };
            actions.Controls.Add(outputWidth);actions.Controls.Add(new Label { Text="×",AutoSize=true,Margin=new Padding(2,7,2,0) });actions.Controls.Add(outputHeight);
            outputPreset.SelectedIndexChanged+=delegate {if(outputPreset.SelectedIndex<2){changingOutput=true;outputWidth.Value=outputPreset.SelectedIndex==0?1920:3840;outputHeight.Value=outputPreset.SelectedIndex==0?1080:2160;changingOutput=false;RefreshAdvice();}};
            EventHandler outputChanged=delegate {if(!changingOutput){changingOutput=true;outputPreset.SelectedIndex=2;changingOutput=false;RefreshAdvice();}};outputWidth.ValueChanged+=outputChanged;outputHeight.ValueChanged+=outputChanged;
            root.Controls.Add(actions,0,2);
            summary=new Label { Text="Escolha uma apresentação para começar.",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Font=new Font(Font,FontStyle.Bold) };root.Controls.Add(summary,0,3);
            grid=new DataGridView { Dock=DockStyle.Fill,AutoGenerateColumns=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
                RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=true,
                BackgroundColor=Color.White,BorderStyle=BorderStyle.None,AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None,
                RowTemplate={Height=34},EnableHeadersVisualStyles=false,EditMode=DataGridViewEditMode.EditOnEnter };
            grid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(30,48,69);grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;grid.ColumnHeadersHeight=38;
            grid.DefaultCellStyle.SelectionBackColor=Color.FromArgb(217,236,244);grid.DefaultCellStyle.SelectionForeColor=Color.FromArgb(25,40,60);
            grid.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(248,250,252);
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name="export",HeaderText="Usar",Width=75,ToolTipText="Marcar para exportar ou converter e recolocar no PPT" });
            AddColumn("slide","Slide",70);AddColumn("name","Objeto / vídeo",190);AddColumn("suggestion","Sugestão",130);
            var classification=new DataGridViewComboBoxColumn { Name="category",HeaderText="Sua classificação",Width=160,DataSource=Engine.Categories,FlatStyle=FlatStyle.Flat };
            grid.Columns.Add(classification);AddColumn("codec","Codec",110);AddColumn("extension","Extensão",80);AddColumn("time","Original → trecho",150);AddColumn("quality","Resolução sugerida",175);AddColumn("size","Tamanho",95);AddColumn("source","Disponibilidade",130);
            grid.Columns["name"].AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns["name"].MinimumWidth=160;
            grid.Columns["export"].Width=50;grid.Columns["slide"].Width=55;grid.Columns["suggestion"].Width=100;grid.Columns["category"].Width=140;grid.Columns["time"].Width=135;grid.Columns["quality"].Width=165;grid.Columns["size"].Width=80;grid.Columns["source"].Width=108;
            grid.CurrentCellDirtyStateChanged+=delegate { if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged+=delegate(object sender,DataGridViewCellEventArgs e)
            {
                if(e.RowIndex<0)return;var row=grid.Rows[e.RowIndex];var v=row.Tag as VideoItem;if(v==null)return;
                v.Selected=Convert.ToBoolean(row.Cells["export"].Value);v.Category=Convert.ToString(row.Cells["category"].Value);UpdateSummary();
            };
            grid.CellBeginEdit+=delegate(object sender,DataGridViewCellCancelEventArgs e)
            { var v=grid.Rows[e.RowIndex].Tag as VideoItem;if(v!=null && !v.Available && grid.Columns[e.ColumnIndex].Name=="export")e.Cancel=true; };
            grid.SelectionChanged+=async delegate { if(!selectingSlide)await ShowDetails(); };
            grid.DataError+=delegate(object sender,DataGridViewDataErrorEventArgs e){e.ThrowException=false;};root.Controls.Add(grid,0,4);
            var lower=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Padding=new Padding(0,12,0,0) };
            lower.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,300));lower.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            var posterPanel=new TableLayoutPanel { Dock=DockStyle.Fill,RowCount=2,ColumnCount=1 };
            posterPanel.RowStyles.Add(new RowStyle(SizeType.Percent,100));posterPanel.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
            poster=new PictureBox { Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(226,231,238) };
            posterLabel=new Label { Text="Miniatura do vídeo",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,Font=new Font("Segoe UI",9) };
            posterPanel.Controls.Add(poster,0,0);posterPanel.Controls.Add(posterLabel,0,1);lower.Controls.Add(posterPanel,0,0);
            var info=new TableLayoutPanel { Dock=DockStyle.Fill,RowCount=3,ColumnCount=1,Padding=new Padding(16,0,0,0) };
            info.RowStyles.Add(new RowStyle(SizeType.Percent,100));info.RowStyles.Add(new RowStyle(SizeType.Absolute,40));info.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
            details=new TextBox { Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,BackColor=BackColor,Text="A classificação é manual. A sugestão usa tamanho, camadas e reprodução do PPT." };
            info.Controls.Add(details,0,0);
            bulk=Flow();bulk.Controls.Add(new Label { Text="Aplicar a:",AutoSize=true,Margin=new Padding(0,8,8,0) });
            bulkScope=new ComboBox { Name="classificationScope",DropDownStyle=ComboBoxStyle.DropDownList,Width=178 };bulkScope.Items.AddRange(new object[]{"Linhas selecionadas","Caixas marcadas (Usar)","Todos do slide atual"});bulkScope.SelectedIndex=0;bulk.Controls.Add(bulkScope);
            bulkCategory=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,Width=145 };bulkCategory.Items.AddRange(Engine.Categories.Skip(1).Cast<object>().ToArray());bulkCategory.SelectedIndex=0;bulk.Controls.Add(bulkCategory);
            bulk.Controls.Add(Button("Aplicar",delegate { ApplyCategory(false); }));bulk.Controls.Add(Button("Aceitar sugestões",delegate { ApplyCategory(true); }));info.Controls.Add(bulk,0,1);
            var previewActions=Flow();playButton=Button("Assistir vídeo",async delegate { await PlayVideo(); });slideButton=Button("Ver slide no PPT",delegate { GoToSlide(); });
            previewActions.Controls.Add(playButton);previewActions.Controls.Add(slideButton);previewActions.Controls.Add(Button("Selecionar slide",async delegate { await SelectCurrentSlide(); }));previewActions.Controls.Add(Button("Marcar todos",delegate { SelectAll(true); }));previewActions.Controls.Add(Button("Desmarcar todos",delegate { SelectAll(false); }));info.Controls.Add(previewActions,0,2);
            lower.Controls.Add(info,1,0);root.Controls.Add(lower,0,5);
            var footer=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=3,RowCount=4 };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,155));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));
            footer.RowStyles.Add(new RowStyle(SizeType.Absolute,38));footer.RowStyles.Add(new RowStyle(SizeType.Absolute,34));footer.RowStyles.Add(new RowStyle(SizeType.Absolute,38));footer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var formatRow=Flow();formatRow.Controls.Add(new Label { Text="Formato de saída:",AutoSize=true,Margin=new Padding(0,6,10,0) });
            exportFormat=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,Width=290 };exportFormat.Items.AddRange(new object[]{"Original (sem converter)","H.264 - .mp4","DXV3 - .mov (Normal, sem alpha)"});exportFormat.SelectedIndex=0;formatRow.Controls.Add(exportFormat);
            var codecHelp=new Label { Text="",AutoSize=true,Margin=new Padding(12,6,0,0),Font=new Font("Segoe UI",9),ForeColor=Color.FromArgb(83,96,115) };
            formatRow.Controls.Add(codecHelp);
            exportFormat.SelectedIndexChanged+=delegate { codecHelp.Text=exportFormat.SelectedIndex==1?"Alta qualidade (CRF 18), áudio AAC. Sem transparência.":exportFormat.SelectedIndex==2?"DXV3 Normal, áudio PCM. Sem transparência.":"Cópia do vídeo completo, sem recodificar.";if(applyEdits!=null)applyEdits.Enabled=!busy && exportFormat.SelectedIndex!=0 && !renderSettings.Enabled;if(renderButton!=null)renderButton.Enabled=!busy && exportFormat.SelectedIndex!=0; };
            codecHelp.Text="Cópia do vídeo completo, sem recodificar.";footer.Controls.Add(formatRow,0,0);footer.SetColumnSpan(formatRow,3);
            var editRow=Flow();applyEdits=new CheckBox { Text="Modo direto: aplicar cortes e recorte",Checked=true,Enabled=false,AutoSize=true,Margin=new Padding(0,5,14,0) };editRow.Controls.Add(applyEdits);
            renderButton=Button("Escolher outras edições…",delegate
            {
                using(var dialog=new RenderDialog(renderSettings))if(dialog.ShowDialog(this)==DialogResult.OK)
                {renderSettings=dialog.Settings;renderMode.Text=renderSettings.Enabled?"Modo: renderização pelo PowerPoint":"Modo: conversão direta";applyEdits.Enabled=!renderSettings.Enabled && exportFormat.SelectedIndex!=0;}
            });renderButton.Enabled=false;editRow.Controls.Add(renderButton);
            renderMode=new Label { Text="Modo: conversão direta",AutoSize=true,Margin=new Padding(10,6,0,0),Font=new Font("Segoe UI",9),ForeColor=Color.FromArgb(83,96,115) };formatRow.Controls.Add(renderMode);
            playbackButton=Button("Otimizar PPT…",async delegate { await OptimizePlayback(); });playbackButton.Enabled=false;playbackButton.BackColor=Color.FromArgb(219,242,231);editRow.Controls.Add(playbackButton);
            combineButton=Button("Combinar vídeos em 1 fundo…",async delegate { await CombineBackgrounds(); });combineButton.Enabled=false;editRow.Controls.Add(combineButton);
            footer.Controls.Add(editRow,0,1);footer.SetColumnSpan(editRow,3);
            var outputOptions=Flow();folders=new CheckBox { Text="Criar subpastas por tipo",AutoSize=true,Margin=new Padding(0,6,16,0) };outputOptions.Controls.Add(folders);
            cancelButton=Button("Cancelar",delegate { if(exportCancellation!=null){exportCancellation.Cancel();cancelButton.Enabled=false;status.Text="Cancelando a conversão atual…";} });cancelButton.Enabled=false;outputOptions.Controls.Add(cancelButton);footer.Controls.Add(outputOptions,0,2);
            optimizeButton=Button("Converter e recolocar no PPT…",async delegate { await OptimizeBackgrounds(); });optimizeButton.Enabled=false;outputOptions.Controls.Add(optimizeButton);
            repairButton=Button("Corrigir cópia...",async delegate { await RepairCopy(); });repairButton.Enabled=false;outputOptions.Controls.Add(repairButton);
            openFolder=Button("Abrir pasta",delegate { if(analysis!=null)OpenPath(Path.GetDirectoryName(analysis.Source)); });footer.Controls.Add(openFolder,1,2);
            exportButton=Button("Exportar marcados",async delegate { await Export(); });exportButton.BackColor=Color.FromArgb(0,113,128);exportButton.ForeColor=Color.White;footer.Controls.Add(exportButton,2,2);
            destination=new Label { Text="Os vídeos serão salvos na mesma pasta do PPT. A apresentação permanece intacta.",Dock=DockStyle.Fill,AutoEllipsis=true,Font=new Font("Segoe UI",9),ForeColor=Color.FromArgb(83,96,115) };footer.Controls.Add(destination,0,3);footer.SetColumnSpan(destination,3);root.Controls.Add(footer,0,6);
            var statusRow=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=2 };
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,180));
            status=new Label { Text="Pronto",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Segoe UI",9) };
            progress=new ProgressBar { Dock=DockStyle.Fill,Margin=new Padding(0,5,0,3) };statusRow.Controls.Add(status,0,0);statusRow.Controls.Add(progress,1,0);root.Controls.Add(statusRow,0,7);
            DragEnter+=delegate(object sender,DragEventArgs e){ if(!busy && e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy; };
            DragDrop+=delegate(object sender,DragEventArgs e){var paths=e.Data.GetData(DataFormats.FileDrop) as string[];if(paths!=null && paths.Length>0 && !busy){string path=paths[0];BeginInvoke((Action)(async delegate{if(!IsDisposed)await Analyze(path);}));}};
            FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy){e.Cancel=true;MessageBox.Show(this,"Aguarde a operação terminar antes de fechar.","Operação em andamento");}};
            FormClosed+=delegate { if(currentImage!=null)currentImage.Dispose(); };
            Shown+=async delegate { UpdateSummary();if(!string.IsNullOrEmpty(initialPath))await Analyze(initialPath); };
        }
        private Func<string,Task> sharedLoader;
        public bool IsWorking { get { return busy; } }
        public Analysis LoadedAnalysis { get { return analysis; } }
        public event EventHandler WorkStateChanged;
        public event Action<string> CopyCreated;
        public void RequestCancellation(){if(exportCancellation!=null)exportCancellation.Cancel();}
        public Task OptimizeWorkspaceAsync(){return OptimizePlayback();}
        public Task ExtractWorkspaceVideosAsync(){return ExtractMainVideos();}
        public Task RepairWorkspaceAsync(){return RepairCopy();}
        public void ConfigureWorkspace(Func<string,Task> loader)
        {
            sharedLoader=loader;TopLevel=false;FormBorderStyle=FormBorderStyle.None;MinimumSize=Size.Empty;Dock=DockStyle.Fill;
            var root=(TableLayoutPanel)Controls[0];root.Padding=new Padding(14,8,14,12);
            for(int row=0;row<2;row++){root.GetControlFromPosition(0,row).Visible=false;root.RowStyles[row].SizeType=SizeType.Absolute;root.RowStyles[row].Height=0;}
            foreach(var button in actions.Controls.OfType<Button>().Take(2))button.Visible=false;
        }
        public void ClearWorkspace()
        {
            selectingSlide=true;
            try
            {
                ++previewGeneration;grid.EndEdit();grid.Rows.Clear();analysis=null;pathBox.Clear();destination.Text="";details.Clear();
                poster.Image=null;if(currentImage!=null){currentImage.Dispose();currentImage=null;}
                summary.Text="Escolha uma apresentação para começar.";status.Text="Pronto.";UpdateSummary();
            }
            finally{selectingSlide=false;}
        }
        public async Task AcceptAnalysisAsync(Analysis found,bool showWarnings=false)
        {
            if(found==null)throw new ArgumentNullException("found");
ClearWorkspace();analysis=found;pathBox.Text=found.Source;
                foreach(var v in found.Videos)
                {
                    int n=grid.Rows.Add(v.Selected,v.Slide.ToString("D3")+(v.HiddenSlide?" (oculto)":""),v.Name,v.SuggestedCategory,v.Category,MediaDescription.Codec(v),MediaDescription.Extension(v),ClipWindow.Summary(v),v.QualityAdvice==null?"Não medida":v.QualityAdvice.Summary,FormatSize(v.Bytes),v.Available?"Incorporado":v.Embedded?"Ausente":"Vinculado/online");
                    var row=grid.Rows[n];row.Tag=v;row.Cells["suggestion"].ToolTipText=v.Reason;
                    row.Cells["quality"].ToolTipText=QualityAdvisor.Describe(v);
                    row.Cells["time"].ToolTipText=ClipWindow.Describe(v);
                    row.Cells["codec"].ToolTipText=MediaDescription.Describe(v);row.Cells["extension"].ToolTipText="Extensão da mídia armazenada no PPT. O codec é medido separadamente.";row.Cells["name"].ToolTipText=v.Name;
                    if(!v.Available)row.DefaultCellStyle.ForeColor=Color.Gray;
                    row.Cells["category"].Style.BackColor=Color.FromArgb(255,246,219);
                }
                destination.Text="Destino: "+Path.GetDirectoryName(found.Source);
                status.Text=found.Videos.Count==0?"Nenhum vídeo encontrado.":"Escolha Sua classificação em cada linha marcada. Ctrl/Shift seleciona várias linhas.";
                if(showWarnings && found.Warnings.Count>0)MessageBox.Show(this,string.Join("\n\n",found.Warnings),"Observações da análise",MessageBoxButtons.OK,MessageBoxIcon.Information);
                await ShowDetails();
        }
        private static FlowLayoutPanel Flow() { return new FlowLayoutPanel { Dock=DockStyle.Fill,WrapContents=false,Margin=new Padding(0) }; }
        private Button Button(string text,EventHandler action)
        {
            var b=new Button { Text=text,AutoSize=true,Height=32,MinimumSize=new Size(0,32),FlatStyle=FlatStyle.Flat,BackColor=Color.White,Margin=new Padding(0,0,8,0),Padding=new Padding(7,0,7,0) };
            b.FlatAppearance.BorderColor=Color.FromArgb(204,213,224);b.Click+=action;return b;
        }
        private void AddColumn(string name,string title,int width)
        { grid.Columns.Add(new DataGridViewTextBoxColumn { Name=name,HeaderText=title,Width=width,ReadOnly=true,SortMode=DataGridViewColumnSortMode.NotSortable }); }
        private VideoItem Current { get { return grid.CurrentRow==null?null:grid.CurrentRow.Tag as VideoItem; } }
        private void SetBusy(bool value)
        { busy=value;actions.Enabled=!value;bulk.Enabled=!value;grid.Enabled=!value;folders.Enabled=!value;exportFormat.Enabled=!value;applyEdits.Enabled=!value && exportFormat.SelectedIndex!=0 && !renderSettings.Enabled;renderButton.Enabled=!value && exportFormat.SelectedIndex!=0;UpdateSummary();if(WorkStateChanged!=null)WorkStateChanged(this,EventArgs.Empty); }
        private void UpdateSummary()
        {
            if(exportButton==null)return;
            var videos=analysis==null?new List<VideoItem>():analysis.Videos;int selected=videos.Count(v=>v.Selected),pending=videos.Count(v=>v.Selected && v.Category==Engine.Unclassified);
            if(analysis!=null)summary.Text=analysis.SlideCount+" slides  •  "+videos.Count+" vídeos  •  "+analysis.Pictures.Select(p=>p.MediaPart).Distinct().Count()+" imagens  •  "+selected+" marcados  •  "+pending+" a classificar";
            exportButton.Enabled=!busy && selected>0;openFolder.Enabled=!busy && analysis!=null;
            if(optimizeButton!=null)optimizeButton.Enabled=!busy && videos.Any(v=>v.Available && v.Embedded);
            if(playbackButton!=null)playbackButton.Enabled=!busy && analysis!=null && (analysis.Pictures.Count>0 || videos.Any(v=>v.Available && v.Embedded));
            if(mainVideosButton!=null)mainVideosButton.Enabled=!busy && videos.Any(v=>v.Available && v.Embedded);
            if(repairButton!=null)repairButton.Enabled=!busy && analysis!=null;
            if(combineButton!=null)combineButton.Enabled=!busy && Current!=null && videos.Count(v=>v.Slide==Current.Slide && v.Available && v.Embedded)>1;
            playButton.Enabled=!busy && Current!=null && Current.Available;slideButton.Enabled=!busy && Current!=null;
        }
        private void Report(int percent,string message)
        { if(IsDisposed)return;BeginInvoke((Action)delegate { if(IsDisposed)return;progress.Value=Math.Max(0,Math.Min(100,percent));status.Text=message; }); }
        private async Task ChooseFile()
        {
            if(busy)return;
            using(var dialog=new OpenFileDialog { Title="Escolha a apresentação",Filter="Apresentações PowerPoint|*.pptx;*.pptm;*.ppsx;*.ppsm;*.potx;*.potm|Todos os arquivos|*.*",CheckFileExists=true })
                if(dialog.ShowDialog(this)==DialogResult.OK)await Analyze(dialog.FileName);
        }
        private async Task Analyze(string path)
        {
            if(sharedLoader!=null){await sharedLoader(path);return;}
            if(busy)return;SetBusy(true);status.Text="Lendo a apresentação…";progress.Value=0;
            try
            {
                int targetWidth=(int)outputWidth.Value,targetHeight=(int)outputHeight.Value;
                var found=await Task.Run(delegate {var item=Engine.Analyze(path,(p,s)=>Report(p*60/100,s));QualityAdvisor.Inspect(item,(p,s)=>Report(60+p*40/100,s));QualityAdvisor.Recalculate(item,targetWidth,targetHeight);return item;});await AcceptAnalysisAsync(found,true);
            }
            catch(Exception ex){ShowError(ex);}
            finally{SetBusy(false);}
        }
        private async Task UseOpenPresentation()
        {
            if(busy)return;object app=null,presentation=null;
            try
            {
                app=Marshal.GetActiveObject("PowerPoint.Application");dynamic ppt=app;presentation=ppt.ActivePresentation;dynamic p=presentation;
                string dir=p.Path;string path=p.FullName;
                if(string.IsNullOrWhiteSpace(dir) || !File.Exists(path))throw new InvalidOperationException("Salve a apresentação em uma pasta local antes de analisar.");
                if((int)p.Saved==0)throw new InvalidOperationException("Há alterações não salvas. Use Ctrl+S no PowerPoint e clique em Usar PPT aberto novamente.");
                await Analyze(path);
            }
            catch(COMException){ShowError(new InvalidOperationException("Não consegui acessar uma apresentação aberta. Use Escolher PPT ou abra o PowerPoint no mesmo usuário e sem Executar como administrador."));}
            catch(Exception ex){ShowError(ex);}
            finally{Release(presentation);Release(app);}
        }
        private static void Release(object obj){if(obj!=null && Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
        private static string FormatSize(long bytes){return bytes>=1024*1024*1024?(bytes/(1024.0*1024*1024)).ToString("N2")+" GB":(bytes/(1024.0*1024)).ToString("N1")+" MB";}
        private async Task ShowDetails()
        {
            var v=Current;var a=analysis;if(v==null || a==null)return;int generation=++previewGeneration;
            details.Text="SLIDE "+v.Slide+"  |  "+v.Name+"  |  "+v.Origin+(v.HiddenSlide?"  |  slide oculto":"")+Environment.NewLine+
                MediaDescription.Describe(v)+Environment.NewLine+ClipWindow.Describe(v)+Environment.NewLine+QualityAdvisor.Describe(v)+Environment.NewLine+
                "Sugestão: "+v.SuggestedCategory+". "+v.Reason+Environment.NewLine+
                "Área do slide: "+v.Coverage.ToString("P0")+"  •  Objetos acima: "+v.ObjectsAbove+"  •  Loop: "+(v.Loop?"sim":"não indicado")+"  •  Sem som: "+(v.Muted?"sim":"não indicado")+Environment.NewLine+
                "Tempo removido: início "+v.TrimStartMs+" ms; final "+v.TrimEndMs+" ms. Recorte retangular: "+(v.Edits!=null && v.Edits.HasCrop?"sim":"não")+". Ao converter, use Aplicar cortes e recorte do PPT."+
                (v.Edits!=null && v.Edits.RequiresRendering.Count>0?Environment.NewLine+"Exige renderização pelo PowerPoint: "+string.Join(", ",v.Edits.RequiresRendering):"");
            UpdateSummary();Image decoded=null;
            try
            {
                var data=await Task.Run(()=>Engine.ReadPoster(a,v));
                if(data!=null)using(var m=new MemoryStream(data))using(var im=Image.FromStream(m))decoded=new Bitmap(im);
            }
            catch(Exception){}
            if(generation!=previewGeneration || IsDisposed){if(decoded!=null)decoded.Dispose();return;}
            poster.Image=decoded;var old=currentImage;currentImage=decoded;if(old!=null)old.Dispose();
            posterLabel.Text=decoded==null?"Sem miniatura. Use Assistir vídeo.":"Miniatura do vídeo (não é o slide completo)";
        }
        private void ApplyCategory(bool suggestions)
        {
            grid.EndEdit();int slide=Current==null?0:Current.Slide;
            var rows=grid.Rows.Cast<DataGridViewRow>().Where(row=>row.Tag is VideoItem && (bulkScope.SelectedIndex==1?((VideoItem)row.Tag).Selected:bulkScope.SelectedIndex==2?((VideoItem)row.Tag).Slide==slide:row.Selected)).ToList();
            foreach(DataGridViewRow row in rows)
            {var v=row.Tag as VideoItem;if(v!=null)row.Cells["category"].Value=suggestions?v.SuggestedCategory:Convert.ToString(bulkCategory.SelectedItem);}
            UpdateSummary();status.Text="Classificação aplicada a "+rows.Count+" vídeo(s).";
        }
        private async Task SelectCurrentSlide()
        {
            if(Current==null || busy)return;int slide=Current.Slide;selectingSlide=true;
            try{grid.ClearSelection();foreach(DataGridViewRow row in grid.Rows)if(((VideoItem)row.Tag).Slide==slide)row.Selected=true;bulkScope.SelectedIndex=0;}
            finally{selectingSlide=false;}await ShowDetails();
        }
        private async void RefreshAdvice()
        {
            if(analysis==null || grid==null)return;
            QualityAdvisor.Recalculate(analysis,(int)outputWidth.Value,(int)outputHeight.Value);
            foreach(DataGridViewRow row in grid.Rows){var v=row.Tag as VideoItem;if(v==null)continue;row.Cells["quality"].Value=v.QualityAdvice==null?"Não medida":v.QualityAdvice.Summary;row.Cells["quality"].ToolTipText=QualityAdvisor.Describe(v);}
            await ShowDetails();
        }
        private void SelectAll(bool value)
        {grid.EndEdit();foreach(DataGridViewRow row in grid.Rows){var v=row.Tag as VideoItem;if(v!=null && v.Available)row.Cells["export"].Value=value;}UpdateSummary();}
        private async Task Export()
        {
            if(busy || analysis==null)return;grid.EndEdit();
            var pending=analysis.Videos.FirstOrDefault(v=>v.Selected && v.Category==Engine.Unclassified);
            if(pending!=null){MessageBox.Show(this,"Classifique o vídeo do slide "+pending.Slide+" na coluna Sua classificação, ou desmarque Exportar.\n\nVocê também pode selecionar várias linhas e usar Aplicar.","Falta classificar",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
            var options=new ExportOptions { Subfolders=folders.Checked,Format=exportFormat.SelectedIndex==1?"h264":exportFormat.SelectedIndex==2?"dxv3":"original",ApplyPowerPointEdits=exportFormat.SelectedIndex!=0 && applyEdits.Checked,Render=renderSettings };
            SetBusy(true);exportCancellation=new CancellationTokenSource();cancelButton.Enabled=true;
            try
            {
                var result=await Task.Run(()=>Engine.Export(analysis,options,Report,exportCancellation.Token));
                string message=(result.Canceled?"Operação cancelada.\n\n":"")+result.Exported+" vídeo(s) exportado(s) em "+options.Description+" para:\n"+result.Folder+"\n\nOs arquivos existentes foram preservados.";
                int warnings=analysis.Videos.Count(v=>v.Output!=null && v.ConversionWarnings.Count>0);
                if(warnings>0)message+="\n\n"+warnings+" vídeo(s) com observações de conversão. Consulte o relatório CSV.";
                if(result.Errors.Count>0)message+="\n\nOcorrências:\n"+string.Join("\n",result.Errors.Take(6))+(result.Errors.Count>6?"\nOutras ocorrências no relatório.":"");
                MessageBox.Show(this,message,"Exportação",MessageBoxButtons.OK,result.Errors.Count>0?MessageBoxIcon.Warning:MessageBoxIcon.Information);
                status.Text=(result.Canceled?"Cancelado. ":"")+result.Exported+" vídeo(s) exportado(s). Use Abrir pasta para conferir.";
            }
            catch(OperationCanceledException){status.Text="Exportação cancelada.";}
            catch(Exception ex){ShowError(ex);}finally{cancelButton.Enabled=false;exportCancellation.Dispose();exportCancellation=null;SetBusy(false);}
        }
        private async Task OptimizeBackgrounds()
        {
            if(busy || analysis==null)return;grid.EndEdit();BackgroundOptions options;List<VideoItem> selectedVideos;
            try
            {
                var highlighted=grid.SelectedRows.Cast<DataGridViewRow>().Select(r=>r.Tag as VideoItem).Where(v=>v!=null).ToList();
                var choices=ReplacementSelection.Choices(analysis,highlighted,Current==null?0:Current.Slide);
                using(var dialog=new BackgroundDialog(choices,(int)outputWidth.Value,(int)outputHeight.Value))
                {if(dialog.ShowDialog(this)!=DialogResult.OK)return;options=dialog.Options;selectedVideos=dialog.SelectedVideos;}
            }
            catch(Exception ex){ShowError(ex);return;}
            await RunOptimization(selectedVideos,options);
        }
        private async Task RunOptimization(List<VideoItem> selectedVideos,BackgroundOptions options)
        {
            SetBusy(true);exportCancellation=new CancellationTokenSource();cancelButton.Enabled=true;
            try
            {
                var result=await Task.Run(()=>BackgroundOptimizer.OptimizeSelected(analysis,selectedVideos,options,Report,exportCancellation.Token));
                if(result.Output!=null && CopyCreated!=null)CopyCreated(result.Output);
                string text=result.Canceled?"Otimização cancelada. O PPT original permanece intacto.":result.Output==null?"Não foi criada uma cópia otimizada.":
                    "Cópia criada:\n"+result.Output+"\n\nVídeos substituídos: "+result.ReplacedObjects+" | Imagens: "+result.ReplacedPictures+"\nAntes: "+FormatSize(result.OriginalBytes)+" | Depois: "+FormatSize(result.OutputBytes)+"\n"+(result.OutputBytes<result.OriginalBytes?"Redução: "+((1-result.OutputBytes/(double)result.OriginalBytes)*100).ToString("N1"):"Aumento: "+((result.OutputBytes/(double)result.OriginalBytes-1)*100).ToString("N1"))+"%.";
                var larger=result.Changes.Where(c=>c.Status=="Mantido" && c.NewBytes>=c.OriginalBytes && c.NewBytes>0).ToList();
                if(larger.Count>0)text+="\n\n"+larger.Count+" conversão(ões) ficaram maiores e não foram reinseridas:\n"+string.Join("\n",larger.Take(5).Select(c=>"Slide "+string.Join(",",c.Slides)+": original "+FormatSize(c.OriginalBytes)+" → "+(options.Format=="gif"?"GIF ":"MP4 ")+FormatSize(c.NewBytes)))+"\nPara gerar a cópia mesmo assim, desmarque Trocar somente vídeos que gerarem arquivos menores. Para diminuir o peso, tente MP4 e Manter só o trecho usado.";
                var cut=result.Changes.Where(c=>c.TimeWindow!=null && c.TimeWindow.Applied).ToList();
                if(cut.Count>0)text+="\n\nTrechos usados:\n"+string.Join("\n",cut.Take(5).Select(c=>"Slide "+string.Join(",",c.Slides)+": "+ClipWindow.Time(c.TimeWindow.SourceSeconds)+" → "+ClipWindow.Time(c.TimeWindow.UsedSeconds)));
                if(result.Warnings.Count>0)text+="\n\nObservações:\n"+string.Join("\n",result.Warnings.Distinct().Take(6));
                if(result.Errors.Count>0)text+="\n\nOcorrências:\n"+string.Join("\n",result.Errors.Take(6));
                text+="\n\nRelatório: "+result.Report;
                MessageBox.Show(this,text,"Converter e recolocar no PPT",MessageBoxButtons.OK,result.Errors.Count>0?MessageBoxIcon.Warning:MessageBoxIcon.Information);
                status.Text=result.Output==null?"O PPT original foi preservado. Consulte o relatório.":"Cópia com as conversões salva. Use Abrir pasta para conferir no PowerPoint.";
            }
            catch(Exception ex){ShowError(ex);}
            finally{cancelButton.Enabled=false;exportCancellation.Dispose();exportCancellation=null;SetBusy(false);}
        }
        private async Task RepairCopy()
        {
            if(busy || analysis==null)return;SetBusy(true);exportCancellation=new CancellationTokenSource();cancelButton.Enabled=true;
            try
            {
                var result=await Task.Run(()=>PresentationRepair.CreateCopy(analysis,null,Report,exportCancellation.Token));
                if(result.Output!=null && CopyCreated!=null)CopyCreated(result.Output);
                string message=result.Canceled?"Correção cancelada. O PPT foi preservado.":result.Output==null?"Não encontrei controles vazios de vídeo de conversões anteriores. Nenhum arquivo foi alterado.":"Cópia criada:\n"+result.Output+"\n\nCorrigidos controles vazios em "+result.ModifiedParts.Count+" parte(s) da apresentação. Vídeos, imagens e demais objetos foram preservados, sem recodificação.\n\nAbra a cópia no PowerPoint para conferir.";
                MessageBox.Show(this,message,"Corrigir cópia",MessageBoxButtons.OK,MessageBoxIcon.Information);status.Text=result.Output==null?"Nenhum arquivo alterado.":"Cópia corrigida salva. Use Abrir pasta para conferir.";
            }
            catch(Exception ex){ShowError(ex);}finally{cancelButton.Enabled=false;exportCancellation.Dispose();exportCancellation=null;SetBusy(false);}
        }
        private async Task OptimizePlayback()
        {
            if(busy || analysis==null)return;grid.EndEdit();var a=analysis;List<PicturePlan> pictures;int width=(int)outputWidth.Value,height=(int)outputHeight.Value;
            SetBusy(true);exportCancellation=new CancellationTokenSource();cancelButton.Enabled=true;
            try{pictures=await Task.Run(()=>PictureOptimizer.Inspect(a,width,height,exportCancellation.Token,Report));}
            catch(OperationCanceledException){status.Text="Análise de imagens cancelada. O PPT foi preservado.";return;}
            catch(Exception ex){ShowError(ex);return;}finally{cancelButton.Enabled=false;exportCancellation.Dispose();exportCancellation=null;SetBusy(false);}
            var highlighted=grid.SelectedRows.Cast<DataGridViewRow>().Select(r=>r.Tag as VideoItem).Where(v=>v!=null).ToList();
            using(var dialog=new OptimizationDialog(a,pictures,highlighted,Current==null?0:Current.Slide,(int)outputWidth.Value,(int)outputHeight.Value))
            {if(dialog.ShowDialog(this)!=DialogResult.OK)return;await RunOptimization(dialog.SelectedVideos,dialog.Options);}
        }
        private async Task ExtractMainVideos()
        {
            if(busy || analysis==null)return;List<VideoItem> chosen;int format;
            using(var dialog=new MainVideosDialog(analysis,exportFormat.SelectedIndex)){if(dialog.ShowDialog(this)!=DialogResult.OK)return;chosen=dialog.SelectedVideos;format=dialog.FormatIndex;}
            selectingSlide=true;
            try
            {
                grid.EndEdit();grid.ClearSelection();
                foreach(DataGridViewRow row in grid.Rows){var v=(VideoItem)row.Tag;bool use=chosen.Contains(v);v.Selected=use;row.Cells["export"].Value=use;if(use){v.Category="Tela cheia";row.Cells["category"].Value=v.Category;row.Selected=true;}}
                exportFormat.SelectedIndex=format;
            }
            finally{selectingSlide=false;}UpdateSummary();await Export();
        }
        private async Task PlayVideo()
        {
            await PlayOriginalVideo();
        }
        private async Task CombineBackgrounds()
        {
            if(busy || analysis==null || Current==null)return;grid.EndEdit();CompositePlan plan;CompositeSettings settings;
            try
            {
                var rows=grid.SelectedRows.Cast<DataGridViewRow>().Select(r=>r.Tag as VideoItem).Where(v=>v!=null).ToList();
                var choices=ReplacementSelection.Choices(analysis,rows,Current.Slide).Where(c=>c.Videos.Count>1 && c.Videos.Select(v=>v.Slide).Distinct().Count()==1).ToList();
                if(choices.Count==0)throw new InvalidOperationException("Selecione dois ou mais vídeos do mesmo slide.");
                using(var dialog=new CompositeDialog(analysis,choices,(int)outputWidth.Value,(int)outputHeight.Value)){if(dialog.ShowDialog(this)!=DialogResult.OK)return;plan=dialog.Plan;settings=dialog.Settings;}
            }
            catch(Exception ex){ShowError(ex);return;}
            SetBusy(true);exportCancellation=new CancellationTokenSource();cancelButton.Enabled=true;
            try
            {
                var result=await Task.Run(()=>CompositeBackground.Export(analysis,plan,settings,Report,exportCancellation.Token));
                if(result.Output!=null && CopyCreated!=null)CopyCreated(result.Output);
                string message=result.Canceled?"Combinação cancelada. O PPT original foi preservado.":"Cópia criada:\n"+result.Output+"\n\nSlide "+result.Slide+": "+result.VideosBefore+" vídeos → "+result.VideosAfter+" fundo MP4 em loop.\nDuração: "+ClipWindow.Time(settings.DurationSeconds)+". Sem áudio.\nAntes: "+FormatSize(result.SourceBytes)+" | Depois: "+FormatSize(result.OutputBytes);
                if(result.Warnings.Count>0)message+="\n\n"+string.Join("\n\n",result.Warnings);if(result.Report!=null)message+="\n\nRelatório: "+result.Report;
                MessageBox.Show(this,message,"Fundo combinado",MessageBoxButtons.OK,MessageBoxIcon.Information);status.Text=result.Canceled?"Combinação cancelada.":"Fundo único criado. Confira a composição e a emenda do loop no PowerPoint.";
            }
            catch(Exception ex){ShowError(ex);}finally{cancelButton.Enabled=false;exportCancellation.Dispose();exportCancellation=null;SetBusy(false);}
        }
        private async Task PlayOriginalVideo()
        {
            var v=Current;var a=analysis;if(busy || v==null || a==null || !v.Available)return;SetBusy(true);
            try
            {
                Engine.EnsureUnchanged(a);
                if(previewDirectory==null){previewDirectory=Path.Combine(Path.GetTempPath(),"PptVideoSeparador-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(previewDirectory);}
                string preview=Path.Combine(previewDirectory,"slide_"+v.Slide+"_video_"+v.VideoNumber+"_"+Guid.NewGuid().ToString("N")+v.Extension);
                await Task.Run(delegate
                {
                    using(var f=new FileStream(a.Source,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var z=new ZipArchive(f,ZipArchiveMode.Read))
                    {var e=z.GetEntry(v.MediaPart);if(e==null)throw new IOException("Vídeo não encontrado.");using(var s=e.Open())using(var d=new FileStream(preview,FileMode.CreateNew,FileAccess.Write))s.CopyTo(d);}
                });
                OpenPath(preview);status.Text="Prévia aberta no reprodutor do Windows. O vídeo completo está na pasta temporária.";
            }
            catch(Exception ex){ShowError(ex);}finally{SetBusy(false);}
        }
        private void GoToSlide()
        {
            if(analysis==null || Current==null)return;object app=null,pres=null,windows=null,win=null,view=null;
            try
            {
                app=Marshal.GetActiveObject("PowerPoint.Application");dynamic p=app;pres=p.ActivePresentation;dynamic active=pres;
                if(!string.Equals(Path.GetFullPath((string)active.FullName),analysis.Source,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Ative no PowerPoint a mesma apresentação que você analisou e tente novamente.");
                windows=active.Windows;dynamic ws=windows;win=ws[1];dynamic window=win;window.Activate();view=window.View;dynamic slideView=view;slideView.GotoSlide(Current.Slide);
            }
            catch(Exception){MessageBox.Show(this,"Abra e ative esta apresentação no PowerPoint, no modo Normal:\n"+analysis.Source+"\n\nDepois volte e clique em Ver slide no PPT.","Localizar slide",MessageBoxButtons.OK,MessageBoxIcon.Information);}
            finally{Release(view);Release(win);Release(windows);Release(pres);Release(app);}
        }
        private static void OpenPath(string path){Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
        private void ShowError(Exception ex)
        { status.Text="Não foi possível concluir.";MessageBox.Show(this,ex is InvalidDataException?"Não consegui ler a apresentação. Use uma cópia .pptx/.pptm sem senha e totalmente baixada no computador.\n\n"+ex.Message:ex.Message,"PPT Vídeos",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
    }
}
