using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace XumPptOptimizer
{
    public sealed class SuiteForm : Form
    {
        readonly PptVideoSeparador.MainForm media;
        readonly PptFontes.MainForm fonts;
        readonly UpdateService updates;
        readonly Panel view=new Panel {Dock=DockStyle.Fill};
        readonly List<Button> navigation=new List<Button>();
        readonly List<Control> pages=new List<Control>();
        readonly CancellationTokenSource lifetime=new CancellationTokenSource();
        CancellationTokenSource analysisCancellation;
        PresentationWorkspace workspace;
        bool loading,checking,restartAfterUpdate;
        readonly bool interactiveErrors;
        int generation;
        string lastCopy;
        TextBox filePath,releaseNotes;
        Label status,deckName,deckCaption,slideValue,videoValue,imageValue,fontValue,fontPending,updateStatus,currentVersion,lastCopyLabel,warnings;
        Button choose,useOpen,reanalyze,cancel,installUpdate,checkUpdate,analyzeCopy,optimizeCard,extractCard,fontCard,repairCard,packCard;
        CheckBox automatic;
        ProgressBar progress;
        PictureBox logo;
        public PresentationWorkspace Workspace {get{return workspace;}}
        public PptVideoSeparador.MainForm MediaPanel {get{return media;}}
        public PptFontes.MainForm FontsPanel {get{return fonts;}}
        public bool IsWorking {get{return loading || media.IsWorking || fonts.IsWorking;}}
        public string LastError {get;private set;}
        public SuiteForm(string initialPath=null,bool checkOnStartup=true,UpdateService updateService=null,bool showErrors=true)
        {
            interactiveErrors=showErrors;
            updates=updateService??new UpdateService();
            Text=Product.Name+" | "+Product.Publisher;Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Font;BackColor=Theme.Background;StartPosition=FormStartPosition.CenterScreen;AllowDrop=true;
            var area=Screen.PrimaryScreen.WorkingArea;ClientSize=new Size(Math.Min(1480,area.Width-40),Math.Min(910,area.Height-60));MinimumSize=new Size(Math.Min(1270,area.Width-20),Math.Min(790,area.Height-20));
            Icon=Product.LoadIcon();
            media=new PptVideoSeparador.MainForm(null);fonts=new PptFontes.MainForm(null);
            media.ConfigureWorkspace(LoadPresentationAsync);fonts.ConfigureWorkspace(LoadPresentationAsync);
            media.WorkStateChanged+=delegate{RefreshWorkspace();};fonts.WorkStateChanged+=delegate{RefreshWorkspace();};media.CopyCreated+=delegate(string path){lastCopy=path;RefreshWorkspace();};
            var root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,200));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(root);
            var sidebar=CreateSidebar();root.Controls.Add(sidebar,0,0);
            var content=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(22,12,22,12),Margin=Padding.Empty};content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute,83));content.RowStyles.Add(new RowStyle(SizeType.Absolute,76));content.RowStyles.Add(new RowStyle(SizeType.Percent,100));content.RowStyles.Add(new RowStyle(SizeType.Absolute,34));root.Controls.Add(content,1,0);
            var header=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,110));
            var heading=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Margin=Padding.Empty};heading.Controls.Add(Theme.Label(Product.Name,25,FontStyle.Bold));var subtitle=Theme.Label("Fontes, vídeos e imagens. Tudo pronto para a sua apresentação.",10);subtitle.ForeColor=Theme.Muted;heading.Controls.Add(subtitle);header.Controls.Add(heading,0,0);
            var version=Theme.Label("v"+Product.Version,10,FontStyle.Bold);version.ForeColor=Theme.Teal;version.Dock=DockStyle.Fill;version.TextAlign=ContentAlignment.MiddleRight;header.Controls.Add(version,1,0);content.Controls.Add(header,0,0);
            var fileCard=new CardPanel {Dock=DockStyle.Fill,Padding=new Padding(13,10,13,10),Margin=new Padding(0,0,0,8),Radius=12};var row=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,BackColor=Color.Transparent};row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int width in new[]{145,147,135})row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,width));
            filePath=new TextBox {Name="sharedPresentationPath",Dock=DockStyle.Fill,ReadOnly=true,BorderStyle=BorderStyle.None,BackColor=Color.White,Text="Escolha ou arraste uma apresentação",Margin=new Padding(4,10,14,0)};row.Controls.Add(filePath,0,0);
            choose=Theme.Button("Escolher PPT",async delegate{await ChoosePresentation();},true);useOpen=Theme.Button("Usar PPT aberto",async delegate{await UseOpenPresentation();});reanalyze=Theme.Button("Analisar de novo",async delegate{if(!string.IsNullOrEmpty(filePath.Text) && File.Exists(filePath.Text))await LoadPresentationAsync(filePath.Text);});row.Controls.Add(choose,1,0);row.Controls.Add(useOpen,2,0);row.Controls.Add(reanalyze,3,0);fileCard.Controls.Add(row);content.Controls.Add(fileCard,0,1);
            foreach(var button in new[]{choose,useOpen,reanalyze}){button.AutoSize=false;button.Font=new Font("Segoe UI",9);button.Padding=new Padding(6,0,6,0);button.MinimumSize=new Size(100,38);}
            content.Controls.Add(view,0,2);
            var overview=CreateOverview();var updatePage=CreateUpdatePage();pages.Add(overview);pages.Add(media);pages.Add(fonts);pages.Add(updatePage);foreach(var page in pages){page.Dock=DockStyle.Fill;view.Controls.Add(page);page.Visible=false;}media.Show();fonts.Show();
            var footer=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,125));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,140));
            status=new Label {Dock=DockStyle.Fill,Text="Pronto. O arquivo original será preservado.",AutoEllipsis=true,ForeColor=Theme.Muted,TextAlign=ContentAlignment.MiddleLeft};progress=new ProgressBar {Dock=DockStyle.Fill,Margin=new Padding(8,8,0,6)};cancel=Theme.Button("Cancelar",delegate{RequestCancellation();});cancel.MinimumSize=new Size(100,27);cancel.Height=27;cancel.Font=new Font("Segoe UI",9);footer.Controls.Add(status,0,0);footer.Controls.Add(cancel,1,0);footer.Controls.Add(progress,2,0);content.Controls.Add(footer,0,3);
            DragEnter+=delegate(object sender,DragEventArgs e){if(!IsWorking && e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
            DragDrop+=delegate(object sender,DragEventArgs e){var files=e.Data.GetData(DataFormats.FileDrop) as string[];if(files!=null && files.Length>0 && !IsWorking){string path=files[0];BeginInvoke((Action)(async delegate{if(!IsDisposed)await LoadPresentationAsync(path);}));}};
            FormClosing+=OnClosingWorkspace;FormClosed+=delegate{lifetime.Cancel();if(analysisCancellation!=null)analysisCancellation.Dispose();lifetime.Dispose();if(logo.Image!=null)logo.Image.Dispose();};
            Shown+=async delegate{if(!string.IsNullOrEmpty(initialPath))await LoadPresentationAsync(initialPath);if(checkOnStartup)await CheckUpdates(false);};
            SelectPage(0);RefreshWorkspace();
        }
        Panel CreateSidebar()
        {
            var panel=new Panel {Dock=DockStyle.Fill,BackColor=Theme.Navy,Padding=new Padding(16,21,16,16)};
            var layout=new TableLayoutPanel {Dock=DockStyle.Fill,RowCount=9,ColumnCount=1,BackColor=Theme.Navy};layout.RowStyles.Add(new RowStyle(SizeType.Absolute,142));for(int i=0;i<4;i++)layout.RowStyles.Add(new RowStyle(SizeType.Absolute,48));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,68));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,48));panel.Controls.Add(layout);
            var brand=new Panel {Dock=DockStyle.Fill};logo=new PictureBox {Image=Product.LoadLogo(),SizeMode=PictureBoxSizeMode.Zoom,Location=new Point(3,0),Size=new Size(78,78)};brand.Controls.Add(logo);var name=Theme.Label("XumWorks",17,FontStyle.Bold);name.ForeColor=Color.White;name.Location=new Point(5,84);brand.Controls.Add(name);var type=Theme.Label("PRESENTATION TOOLS",8,FontStyle.Bold);type.ForeColor=Color.FromArgb(118,174,188);type.Location=new Point(6,115);brand.Controls.Add(type);layout.Controls.Add(brand,0,0);
            string[] labels={"Visão geral","Vídeos e imagens","Fontes","Atualizações"};for(int i=0;i<labels.Length;i++){int index=i;var button=Theme.Button(labels[i],delegate{SelectPage(index);});button.AutoSize=false;button.Dock=DockStyle.Fill;button.Margin=new Padding(0,3,0,3);button.TextAlign=ContentAlignment.MiddleLeft;button.FlatAppearance.BorderSize=0;navigation.Add(button);layout.Controls.Add(button,0,i+1);}
            var support=Theme.Button("Dúvidas? WhatsApp\n(11) 98761-4884",delegate{OpenLink(Product.WhatsApp);},true);support.AutoSize=false;support.Dock=DockStyle.Fill;support.Font=new Font("Segoe UI",9,FontStyle.Bold);layout.Controls.Add(support,0,6);
            var git=Theme.Button("Código no GitHub",delegate{OpenLink(Product.GitHubUrl);});git.AutoSize=false;git.Dock=DockStyle.Fill;git.Font=new Font("Segoe UI",9);git.BackColor=Theme.Navy;git.ForeColor=Color.FromArgb(174,199,211);git.FlatAppearance.BorderSize=0;layout.Controls.Add(git,0,7);
            var signature=new Label {Text="Desenvolvido pela XumWorks\nv"+Product.Version,Dock=DockStyle.Fill,ForeColor=Color.FromArgb(133,164,181),Font=new Font("Segoe UI",8),TextAlign=ContentAlignment.BottomLeft};layout.Controls.Add(signature,0,8);return panel;
        }
        Control CreateOverview()
        {
            var page=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Margin=Padding.Empty};page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(float h in new[]{72f,89f,168f})page.RowStyles.Add(new RowStyle(SizeType.Absolute,h));page.RowStyles.Add(new RowStyle(SizeType.Percent,100));page.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
            var welcome=new Panel {Dock=DockStyle.Fill};deckName=Theme.Label("Sua apresentação, pronta para o palco.",18,FontStyle.Bold);deckName.AutoEllipsis=true;deckName.AutoSize=false;deckName.Dock=DockStyle.Top;deckName.Height=34;welcome.Controls.Add(deckName);deckCaption=new Label {Text="Escolha um PPT para conferir fontes, peso e mídias em uma única análise.",Dock=DockStyle.Bottom,Height=37,ForeColor=Theme.Muted};welcome.Controls.Add(deckCaption);page.Controls.Add(welcome,0,0);
            var stats=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=Padding.Empty};for(int i=0;i<4;i++)stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));stats.Controls.Add(Stat("SLIDES",out slideValue),0,0);stats.Controls.Add(Stat("VÍDEOS",out videoValue),1,0);stats.Controls.Add(Stat("IMAGENS",out imageValue),2,0);stats.Controls.Add(Stat("FONTES DE TEXTO",out fontValue),3,0);page.Controls.Add(stats,0,1);
            var actions=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0,8,0,0)};for(int i=0;i<3;i++)actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/3));
            actions.Controls.Add(ActionCard("Uma cópia mais leve","Revisar vídeos, imagens e os trechos usados no slide.","Otimizar apresentação",async delegate{SelectPage(1);await media.OptimizeWorkspaceAsync();},out optimizeCard),0,0);
            actions.Controls.Add(ActionCard("Vídeos para o seu show","Revisar os vídeos principais e extrair em H.264 ou DXV3.","Revisar e extrair",async delegate{SelectPage(1);await media.ExtractWorkspaceVideosAsync();},out extractCard),1,0);
            actions.Controls.Add(ActionCard("Tipografia sob controle","Conferir faltantes, buscar fontes e montar o ZIP local.","Conferir fontes",delegate{SelectPage(2);},out fontCard),2,0);page.Controls.Add(actions,0,2);
            var info=new CardPanel {Dock=DockStyle.Fill,Margin=new Padding(0,12,0,8)};var rows=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,BackColor=Color.Transparent};rows.RowStyles.Add(new RowStyle(SizeType.Absolute,28));rows.RowStyles.Add(new RowStyle(SizeType.Absolute,32));rows.RowStyles.Add(new RowStyle(SizeType.Percent,100));rows.RowStyles.Add(new RowStyle(SizeType.Absolute,25));rows.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
            rows.Controls.Add(Theme.Label("Conferência da apresentação",13,FontStyle.Bold),0,0);fontPending=Theme.Label("As fontes faltantes aparecem depois da análise.");fontPending.ForeColor=Theme.Muted;rows.Controls.Add(fontPending,0,1);warnings=new Label {Dock=DockStyle.Fill,ForeColor=Theme.Muted,AutoEllipsis=true};rows.Controls.Add(warnings,0,2);lastCopyLabel=new Label {Dock=DockStyle.Fill,ForeColor=Theme.Teal,AutoEllipsis=true};rows.Controls.Add(lastCopyLabel,0,3);var buttons=new FlowLayoutPanel {Dock=DockStyle.Fill,BackColor=Color.Transparent,WrapContents=false,Margin=Padding.Empty};repairCard=Theme.Button("Corrigir cópia já otimizada",async delegate{await media.RepairWorkspaceAsync();});packCard=Theme.Button("ZIP das fontes locais",async delegate{await fonts.PackWorkspaceFontsAsync();});analyzeCopy=Theme.Button("Analisar última cópia",async delegate{if(lastCopy!=null)await LoadPresentationAsync(lastCopy);});buttons.Controls.AddRange(new Control[]{repairCard,packCard,analyzeCopy});rows.Controls.Add(buttons,0,4);info.Controls.Add(rows);page.Controls.Add(info,0,3);
            var hint=new Label {Dock=DockStyle.Fill,ForeColor=Theme.Muted,Text="O original é preservado. Classificação de vídeos e fontes disponíveis para download são revisadas antes de exportar.",Padding=new Padding(4,9,0,0)};page.Controls.Add(hint,0,4);return page;
        }
        Control Stat(string caption,out Label value)
        {
            var card=new CardPanel {Dock=DockStyle.Fill,Margin=new Padding(0,0,9,0),Padding=new Padding(16,10,16,10)};var title=Theme.Label(caption,8,FontStyle.Bold);title.ForeColor=Theme.Muted;title.Dock=DockStyle.Top;value=Theme.Label("-",22,FontStyle.Bold);value.AutoSize=false;value.Height=40;value.Dock=DockStyle.Bottom;card.Controls.Add(title);card.Controls.Add(value);return card;
        }
        Control ActionCard(string title,string description,string button,EventHandler action,out Button command)
        {
            var card=new CardPanel {Dock=DockStyle.Fill,Margin=new Padding(0,0,9,0),Padding=new Padding(16)};var text=Theme.Label(title,12,FontStyle.Bold);text.AutoSize=false;text.Dock=DockStyle.Top;text.Height=31;card.Controls.Add(text);var detail=new Label {Text=description,ForeColor=Theme.Muted,Location=new Point(18,55),Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top,Width=250,Height=39,BackColor=Color.Transparent};card.Resize+=delegate{detail.Width=Math.Max(80,card.ClientSize.Width-36);};card.Controls.Add(detail);command=Theme.Button(button,action,true);command.Dock=DockStyle.Bottom;command.AutoSize=false;card.Controls.Add(command);return card;
        }
        Control CreateUpdatePage()
        {
            var card=new CardPanel {Dock=DockStyle.Fill,Padding=new Padding(25)};var rows=new TableLayoutPanel {Dock=DockStyle.Fill,RowCount=7,ColumnCount=1,BackColor=Color.Transparent};rows.RowStyles.Add(new RowStyle(SizeType.Absolute,44));rows.RowStyles.Add(new RowStyle(SizeType.Absolute,33));rows.RowStyles.Add(new RowStyle(SizeType.Absolute,39));rows.RowStyles.Add(new RowStyle(SizeType.Absolute,54));rows.RowStyles.Add(new RowStyle(SizeType.Absolute,53));rows.RowStyles.Add(new RowStyle(SizeType.Percent,100));rows.RowStyles.Add(new RowStyle(SizeType.Absolute,45));
            rows.Controls.Add(Theme.Label("Sempre com a versão mais recente",20,FontStyle.Bold),0,0);currentVersion=Theme.Label("Xum PPT Optimizer "+Product.Version+" · XumWorks");rows.Controls.Add(currentVersion,0,1);
            automatic=new CheckBox {Text="Procurar e baixar atualizações automaticamente",Checked=updates.Preferences.Automatic,AutoSize=true,ForeColor=Theme.Navy};automatic.CheckedChanged+=delegate{updates.Preferences.Automatic=automatic.Checked;try{updates.SavePreferences();}catch(Exception ex){updateStatus.Text=ex.Message;}};rows.Controls.Add(automatic,0,2);
            rows.Controls.Add(new Label {Text="As versões vêm do GitHub da XumWorks. O pacote é conferido antes de ser preparado e é aplicado ao fechar o programa. Durante uma conversão, nada é substituído.",Dock=DockStyle.Fill,ForeColor=Theme.Muted},0,3);
            var actions=new FlowLayoutPanel {Dock=DockStyle.Fill,BackColor=Color.Transparent,WrapContents=false};checkUpdate=Theme.Button("Verificar agora",async delegate{await CheckUpdates(true);},true);installUpdate=Theme.Button("Atualizar e reiniciar",delegate{if(updates.Pending!=null && !IsWorking){restartAfterUpdate=true;Close();}});actions.Controls.Add(checkUpdate);actions.Controls.Add(installUpdate);actions.Controls.Add(Theme.Button("Ver versões no GitHub",delegate{OpenLink(Product.GitHubUrl+"/releases");}));rows.Controls.Add(actions,0,4);
            releaseNotes=new TextBox {Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,BackColor=Color.White,ForeColor=Theme.Muted,Text="A primeira versão será publicada junto do aplicativo. Nas próximas atualizações, as novidades aparecerão aqui."};rows.Controls.Add(releaseNotes,0,5);updateStatus=new Label {Dock=DockStyle.Fill,ForeColor=Theme.Teal,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};rows.Controls.Add(updateStatus,0,6);card.Controls.Add(rows);return card;
        }
        public void SelectPage(int index)
        {
            if(index<0 || index>=pages.Count)return;
            for(int i=0;i<pages.Count;i++){pages[i].Visible=i==index;if(i==index)pages[i].BringToFront();navigation[i].BackColor=i==index?Color.FromArgb(35,75,88):Theme.Navy;navigation[i].ForeColor=i==index?Color.FromArgb(112,230,215):Color.FromArgb(184,203,216);}
        }
        public async Task LoadPresentationAsync(string path)
        {
            if(IsWorking || string.IsNullOrWhiteSpace(path))return;loading=true;LastError=null;int request=++generation;analysisCancellation=new CancellationTokenSource();workspace=null;lastCopy=null;media.ClearWorkspace();fonts.ClearWorkspace();filePath.Text=path;RefreshWorkspace();Report(0,"Analisando fontes e mídias da apresentação");
            try
            {
                var found=await Task.Run(()=>UnifiedScanner.Scan(path,1920,1080,analysisCancellation.Token,Report));
                if(IsDisposed || request!=generation)return;found.EnsureUnchanged();fonts.AcceptReport(found.Fonts);await media.AcceptAnalysisAsync(found.Media);workspace=found;filePath.Text=found.Source;
                status.Text="Análise concluída. Revise as mídias e as fontes nas áreas ao lado.";
                if(fonts.SearchOnLoad)await fonts.SearchWorkspaceAsync();
            }
            catch(OperationCanceledException){status.Text="Análise cancelada. Escolha um PPT para continuar.";}
            catch(Exception ex){workspace=null;LastError=ex.Message;media.ClearWorkspace();fonts.ClearWorkspace();status.Text="Não foi possível analisar: "+ex.Message;if(interactiveErrors)MessageBox.Show(this,ex.Message,Product.Name,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            finally{loading=false;analysisCancellation.Dispose();analysisCancellation=null;RefreshWorkspace();}
        }
        public void Report(int percent,string text)
        {if(IsDisposed || !IsHandleCreated)return;BeginInvoke((Action)delegate{if(IsDisposed)return;progress.Value=Math.Max(0,Math.Min(100,percent));status.Text=text;});}
        public void RequestCancellation(){if(analysisCancellation!=null)analysisCancellation.Cancel();media.RequestCancellation();fonts.RequestCancellation();status.Text="Cancelando a operação…";}
        async Task ChoosePresentation()
        {if(IsWorking)return;using(var dialog=new OpenFileDialog {Title="Escolha a apresentação",Filter="Apresentações PowerPoint|*.pptx;*.pptm;*.ppsx;*.ppsm;*.potx;*.potm",CheckFileExists=true})if(dialog.ShowDialog(this)==DialogResult.OK)await LoadPresentationAsync(dialog.FileName);}
        async Task UseOpenPresentation()
        {
            if(IsWorking)return;object app=null,pres=null;
            try{app=Marshal.GetActiveObject("PowerPoint.Application");dynamic p=app;pres=p.ActivePresentation;dynamic active=pres;string path=active.FullName;if(string.IsNullOrWhiteSpace((string)active.Path) || !File.Exists(path))throw new InvalidOperationException("Salve a apresentação em uma pasta local antes de analisar.");if((int)active.Saved==0)throw new InvalidOperationException("Salve as alterações no PowerPoint com Ctrl+S e tente novamente.");await LoadPresentationAsync(path);}
            catch(Exception ex){MessageBox.Show(this,ex is COMException?"Não consegui acessar o PowerPoint aberto. Você pode escolher o arquivo pela pasta.":ex.Message,Product.Name,MessageBoxButtons.OK,MessageBoxIcon.Information);}
            finally{if(pres!=null && Marshal.IsComObject(pres))Marshal.ReleaseComObject(pres);if(app!=null && Marshal.IsComObject(app))Marshal.ReleaseComObject(app);}
        }
        void RefreshWorkspace()
        {
            if(status==null)return;bool work=IsWorking,loaded=workspace!=null;choose.Enabled=useOpen.Enabled=!work;reanalyze.Enabled=!work && loaded;cancel.Enabled=work;media.Enabled=fonts.Enabled=!loading;
            optimizeCard.Enabled=extractCard.Enabled=fontCard.Enabled=repairCard.Enabled=packCard.Enabled=loaded && !work;analyzeCopy.Enabled=!work && lastCopy!=null && File.Exists(lastCopy);installUpdate.Enabled=updates.Pending!=null && !work;checkUpdate.Enabled=!checking;
            slideValue.Text=loaded?workspace.Media.SlideCount.ToString():"—";videoValue.Text=loaded?workspace.Media.Videos.Count.ToString():"—";imageValue.Text=loaded?workspace.Media.Pictures.Select(x=>x.MediaPart).Distinct().Count().ToString():"—";fontValue.Text=loaded?workspace.Fonts.Fonts.Count(x=>x.UsedInText).ToString():"—";
            deckName.Text=loaded?Path.GetFileName(workspace.Source):loading?"Preparando a análise…":"Sua apresentação, pronta para o palco.";
            deckCaption.Text=loaded?FormatBytes(workspace.Media.SourceBytes)+" · "+Path.GetDirectoryName(workspace.Source):"Escolha um PPT para conferir fontes, peso e mídias em uma única análise.";
            int missing=loaded?workspace.Fonts.Fonts.Count(x=>x.UsedInText && !x.Installed):0;fontPending.Text=loaded?(missing==0?"Todas as fontes de texto identificadas estão instaladas neste PC.":missing+" fonte(s) de texto faltam neste PC. Confira a área Fontes."):"As fontes faltantes aparecem depois da análise.";
            warnings.Text=loaded?string.Join(Environment.NewLine,workspace.Media.Warnings.Concat(workspace.Fonts.Warnings).Distinct().Take(4)):"Otimização cria uma cópia. Downloads e ZIPs de fontes ficam separados para você conferir.";
            lastCopyLabel.Text=lastCopy==null?"":"Última cópia: "+Path.GetFileName(lastCopy);
            if(updates.Pending!=null)updateStatus.Text="Versão "+updates.Pending.Version+" pronta para aplicar ao fechar.";
        }
        static string FormatBytes(long bytes){return bytes>=1000000000?(bytes/1000000000.0).ToString("N2")+" GB":(bytes/1000000.0).ToString("N1")+" MB";}
        async Task CheckUpdates(bool force)
        {
            if(checking || !updates.Due(force))return;checking=true;RefreshWorkspace();
            try
            {
                var release=await Task.Run(()=>updates.CheckAndDownload(force,lifetime.Token,delegate(int pct,string text){if(!IsDisposed && IsHandleCreated)BeginInvoke((Action)delegate{if(!IsDisposed)updateStatus.Text=text;});}));
                if(release!=null)releaseNotes.Text=release.Notes;
            }
            catch(OperationCanceledException){}
            catch(Exception ex){updateStatus.Text=ex is System.Net.WebException?"Não foi possível consultar o GitHub agora. Você pode continuar trabalhando e tentar novamente depois.":"Atualização não preparada: "+ex.Message;}
            finally{checking=false;if(!IsDisposed)RefreshWorkspace();}
        }
        void OnClosingWorkspace(object sender,FormClosingEventArgs e)
        {
            if(IsWorking){e.Cancel=true;RequestCancellation();status.Text="Cancelando. Feche novamente quando a operação terminar.";return;}
            lifetime.Cancel();if(updates.Pending!=null)try{updates.LaunchInstaller(restartAfterUpdate);}catch(Exception ex){MessageBox.Show(this,"A atualização ficou para depois: "+ex.Message,Product.Name,MessageBoxButtons.OK,MessageBoxIcon.Information);}
        }
        static void OpenLink(string url){try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(ex.Message,Product.Name,MessageBoxButtons.OK,MessageBoxIcon.Information);}}
    }
}
