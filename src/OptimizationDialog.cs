using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PptVideoSeparador
{
    public sealed class OptimizationDialog : Form
    {
        public BackgroundOptions Options { get; private set; }
        public List<VideoItem> SelectedVideos { get; private set; }
        public OptimizationDialog(Analysis a,IList<PicturePlan> pictures,IEnumerable<VideoItem> highlighted,int slide,int outputWidth,int outputHeight)
        {
            Text="Otimizar PPT — vídeos e imagens";Width=1080;Height=840;MinimumSize=new Size(960,740);StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",9.5f);
            var root=new TableLayoutPanel { Dock=DockStyle.Fill,Padding=new Padding(18),ColumnCount=1,RowCount=6 };
            foreach(int n in new[]{56,136,72})root.RowStyles.Add(new RowStyle(SizeType.Absolute,n));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,66));root.RowStyles.Add(new RowStyle(SizeType.Absolute,42));Controls.Add(root);
            root.Controls.Add(new Label { Dock=DockStyle.Fill,Text="Crie uma cópia mais leve, mantendo os objetos editáveis e os cortes de cada vídeo.\nConfira a saída do evento e revise o plano antes de criar a cópia. Saída informada: "+outputWidth+" × "+outputHeight+"." },0,0);
            var controls=new FlowLayoutPanel { Dock=DockStyle.Fill,WrapContents=true };
            var videos=new CheckBox { Name="optimizeVideos",Text="Otimizar vídeos em MP4/H.264",Checked=a.Videos.Any(v=>v.Available && v.Embedded),AutoSize=true,Width=265 };
            var scope=new ComboBox { Name="optimizationScope",DropDownStyle=ComboBoxStyle.DropDownList,Width=255 };scope.Items.AddRange(new object[]{"Apresentação inteira","Vídeos marcados na coluna Usar","Todos do slide atual","Linhas selecionadas"});scope.SelectedIndex=0;
            controls.Controls.Add(videos);controls.Controls.Add(scope);controls.SetFlowBreak(scope,true);
            controls.Controls.Add(new Label { Text="Qualidade:",AutoSize=true,Margin=new Padding(0,8,8,0) });
            var quality=new ComboBox { Name="optimizationQuality",DropDownStyle=ComboBoxStyle.DropDownList,Width=320 };quality.Items.AddRange(new object[]{"Design / produto — maior preservação","Equilibrado — arquivo menor"});quality.SelectedIndex=0;controls.Controls.Add(quality);
            var original=new CheckBox { Name="keepVideoResolution",Text="Manter resolução original dos vídeos",AutoSize=true };controls.Controls.Add(original);controls.SetFlowBreak(original,true);
            var shared=new CheckBox { Name="includeSharedVideos",Text="Incluir todos os usos dos mesmos vídeos em outros slides",Checked=true,AutoSize=true };controls.Controls.Add(shared);controls.SetFlowBreak(shared,true);
            var audio=new CheckBox { Name="removeMutedAudio",Text="Remover áudio apenas dos objetos sem som no PPT",Checked=true,AutoSize=true };
            var fps=new CheckBox { Name="limitPlaybackFps",Text="Limitar a 30 FPS (menor fluidez)",Checked=false,AutoSize=true };controls.Controls.Add(audio);controls.Controls.Add(fps);root.Controls.Add(controls,0,1);
            var imageControls=new FlowLayoutPanel { Dock=DockStyle.Fill,WrapContents=true };
            var images=new CheckBox { Name="optimizePictures",Text="Otimizar as imagens marcadas abaixo",Checked=pictures.Any(p=>p.Selected),AutoSize=true };
            var resize=new CheckBox { Name="resizePictures",Text="Reduzir imagens muito grandes com margem de 2× pixels",Checked=true,AutoSize=true };imageControls.Controls.Add(images);imageControls.Controls.Add(resize);imageControls.SetFlowBreak(resize,true);
            var count=new Label { Name="optimizationSummary",AutoSize=true,ForeColor=Color.DimGray };imageControls.Controls.Add(count);root.Controls.Add(imageControls,0,2);
            var tabs=new TabControl { Dock=DockStyle.Fill };var videoTab=new TabPage("Vídeos e cortes");var imageTab=new TabPage("Imagens — revisar");tabs.TabPages.Add(videoTab);tabs.TabPages.Add(imageTab);root.Controls.Add(tabs,0,3);
            var vg=Grid();videoTab.Controls.Add(vg);foreach(var pair in new[]{new[]{"slide","Slide"},new[]{"name","Vídeo"},new[]{"original","Origem"},new[]{"target","MP4 planejado"},new[]{"time","Original → trecho"},new[]{"audio","Áudio"}})vg.Columns.Add(new DataGridViewTextBoxColumn { Name=pair[0],HeaderText=pair[1],ReadOnly=true,Width=pair[0]=="name"?250:140 });vg.Columns["name"].AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;
            var ig=Grid();imageTab.Controls.Add(ig);ig.Columns.Add(new DataGridViewCheckBoxColumn { Name="use",HeaderText="Usar",Width=50 });
            foreach(var pair in new[]{new[]{"slides","Slides"},new[]{"name","Imagem"},new[]{"original","Origem"},new[]{"target","Planejado"},new[]{"size","MB"},new[]{"reason","Critério / preservação"}})ig.Columns.Add(new DataGridViewTextBoxColumn { Name=pair[0],HeaderText=pair[1],ReadOnly=true,Width=pair[0]=="reason"?300:120 });ig.Columns["name"].AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;
            foreach(var p in pictures){int i=ig.Rows.Add(p.Selected,string.Join(",",p.Slides),p.Name,p.Width+" × "+p.Height,"",(p.Bytes/1048576.0).ToString("N1"),p.Reason);ig.Rows[i].Tag=p;ig.Rows[i].Cells["reason"].ToolTipText=p.Reason;if(!p.Eligible){ig.Rows[i].Cells["use"].ReadOnly=true;ig.Rows[i].DefaultCellStyle.ForeColor=Color.Gray;}}
            root.Controls.Add(new Label { Dock=DockStyle.Fill,ForeColor=Color.DimGray,Text="PNG sem redimensionamento mantém os pixels e metadados. Redução de imagem mantém margem de 2×; perfis/gama de cor, vetores e usos incertos são preservados. Vídeos usam seus cortes e loop; os que exigem preservar transparência ou sincronização especial são mantidos.\nMuitos vídeos simultâneos ainda podem exigir um fundo único. Confira a cópia na máquina e saída do evento." },0,4);
            var buttons=new FlowLayoutPanel { Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft };var ok=new Button { Name="createPlaybackCopy",Text="Criar cópia otimizada",AutoSize=true,Height=34 };var cancel=new Button { Text="Cancelar",DialogResult=DialogResult.Cancel,AutoSize=true,Height=34 };buttons.Controls.Add(ok);buttons.Controls.Add(cancel);root.Controls.Add(buttons,0,5);AcceptButton=ok;CancelButton=cancel;
            var rows=highlighted.ToList();List<VideoItem> chosen=new List<VideoItem>();
            Action refresh=delegate
            {
                var all=a.Videos.Where(v=>v.Available && v.Embedded).ToList();chosen=scope.SelectedIndex==0?all:scope.SelectedIndex==1?all.Where(v=>v.Selected).ToList():scope.SelectedIndex==2?all.Where(v=>v.Slide==slide).ToList():rows.Where(all.Contains).ToList();
                if(shared.Checked){var parts=new HashSet<string>(chosen.Select(v=>v.MediaPart));chosen=all.Where(v=>parts.Contains(v.MediaPart)).ToList();}
                vg.Rows.Clear();foreach(var v in chosen)
                {var plan=QualityAdvisor.Calculate(a,v,outputWidth,outputHeight,true);bool protect=v.OriginalMedia!=null && v.OriginalMedia.NeedsColorPreservation;string target=protect?"Preservado (cor/alpha)":original.Checked && v.OriginalMedia!=null?v.OriginalMedia.Width+" × "+v.OriginalMedia.Height:plan==null?"Não medida":plan.Width+" × "+plan.Height;int n=vg.Rows.Add(v.Slide,v.Name,v.OriginalMedia==null?"Não medida":v.OriginalMedia.Width+" × "+v.OriginalMedia.Height,target,ClipWindow.Summary(v),!protect && audio.Checked && v.Muted?"Removido (sem som)":"Mantido");vg.Rows[n].Cells["target"].ToolTipText=protect?"Possível transparência, HDR, gama ampla ou mais de 8 bits: manter o arquivo original.":plan==null?v.QualityProbeError:plan.Reason+" "+plan.Warning;}
                foreach(DataGridViewRow row in ig.Rows){var p=(PicturePlan)row.Tag;row.Cells["target"].Value=resize.Checked && p.Resize?p.TargetWidth+" × "+p.TargetHeight:p.Format=="PNG"?"Mesmos pixels":"Preservada";}
                count.Text=(videos.Checked?chosen.Count:0)+" vídeos | "+(images.Checked?pictures.Count(p=>p.Selected):0)+" imagens selecionadas. Apenas candidatos menores substituem as mídias; o tamanho total pode variar.";
                ok.Enabled=(videos.Checked && chosen.Count>0) || (images.Checked && pictures.Any(p=>p.Selected));
            };
            foreach(var c in new[]{videos,shared,audio,original,images,resize,fps})c.CheckedChanged+=delegate{refresh();};scope.SelectedIndexChanged+=delegate{refresh();};
            ig.CurrentCellDirtyStateChanged+=delegate{if(ig.IsCurrentCellDirty)ig.CommitEdit(DataGridViewDataErrorContexts.Commit);};ig.CellValueChanged+=delegate(object sender,DataGridViewCellEventArgs e){if(e.RowIndex>=0 && e.ColumnIndex==ig.Columns["use"].Index && ig.Rows[e.RowIndex].Tag!=null){((PicturePlan)ig.Rows[e.RowIndex].Tag).Selected=Convert.ToBoolean(ig.Rows[e.RowIndex].Cells["use"].Value);refresh();}};
            ok.Click+=delegate
            {
                ig.EndEdit();SelectedVideos=videos.Checked?chosen.ToList():new List<VideoItem>();Options=new BackgroundOptions { Format="mp4",UseRecommendedResolution=true,PlaybackMode=true,KeepOnlyUsedSegment=true,OnlyIfSmaller=true,Crf=quality.SelectedIndex==0?18:20,FramesPerSecond=fps.Checked?30:60,OutputWidth=outputWidth,OutputHeight=outputHeight,RemoveAudio=false,DropMutedAudio=audio.Checked,KeepSourceResolution=original.Checked,IncludeSharedUses=shared.Checked,PicturePlans=images.Checked?pictures.Where(p=>p.Selected).ToList():new List<PicturePlan>(),ResizePictures=resize.Checked };DialogResult=DialogResult.OK;
            };refresh();
        }
        private static DataGridView Grid(){return new DataGridView { Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoGenerateColumns=false,BackgroundColor=Color.White,AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None,SelectionMode=DataGridViewSelectionMode.FullRowSelect };}
    }
    public sealed class MainVideosDialog : Form
    {
        public List<VideoItem> SelectedVideos { get; private set; }
        public int FormatIndex { get; private set; }
        public MainVideosDialog(Analysis a,int currentFormat)
        {
            Text="Extrair vídeos principais — revisar";Width=1050;Height=650;MinimumSize=new Size(930,560);StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10);
            var root=new TableLayoutPanel { Dock=DockStyle.Fill,Padding=new Padding(18),ColumnCount=1,RowCount=4 };root.RowStyles.Add(new RowStyle(SizeType.Absolute,75));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,68));root.RowStyles.Add(new RowStyle(SizeType.Absolute,42));Controls.Add(root);
            root.Controls.Add(new Label { Dock=DockStyle.Fill,Text="Revise os candidatos antes de extrair. Marcados inicialmente: vídeos que ocupam a tela, sem objetos por cima e sem loop.\nVocê pode alterar a seleção. A detecção considera as camadas salvas; animações podem mudar o que aparece durante a apresentação.\nOs arquivos serão salvos na pasta do PPT, com o nome da apresentação e o número do slide." },0,0);
            var grid=new DataGridView { Name="mainVideosGrid",Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,BackgroundColor=Color.White };grid.Columns.Add(new DataGridViewCheckBoxColumn { Name="use",HeaderText="Extrair",Width=65 });
            foreach(var pair in new[]{new[]{"slide","Slide"},new[]{"name","Vídeo"},new[]{"codec","Codec"},new[]{"ext","Extensão"},new[]{"above","Objetos acima"},new[]{"loop","Loop"}})grid.Columns.Add(new DataGridViewTextBoxColumn { Name=pair[0],HeaderText=pair[1],ReadOnly=true,Width=pair[0]=="name"?300:125 });grid.Columns["name"].AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;
            foreach(var v in a.Videos.Where(v=>v.Available && v.Embedded && (v.FullScreen || v.Coverage>=.90))){int n=grid.Rows.Add(v.MainVideoCandidate,v.Slide,v.Name,MediaDescription.Codec(v),v.Extension,v.ObjectsAbove,v.Loop?"Sim":"Não");grid.Rows[n].Tag=v;}
            root.Controls.Add(grid,0,1);var footer=new FlowLayoutPanel { Dock=DockStyle.Fill };footer.Controls.Add(new Label { Text="Converter para:",AutoSize=true,Margin=new Padding(0,8,10,0) });var format=new ComboBox { Name="mainVideoFormat",DropDownStyle=ComboBoxStyle.DropDownList,Width=285 };format.Items.AddRange(new object[]{"H.264 — .mp4","DXV3 — .mov (Normal, sem alpha)"});format.SelectedIndex=currentFormat==2?1:0;footer.Controls.Add(format);footer.Controls.Add(new Label { AutoSize=true,ForeColor=Color.DimGray,Text="Use a configuração de edições da janela principal para escolher o que aplicar." });root.Controls.Add(footer,0,2);
            var buttons=new FlowLayoutPanel { Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft };var ok=new Button { Name="exportMainVideos",Text="Exportar selecionados",AutoSize=true,Height=34 };var cancel=new Button { Text="Cancelar",DialogResult=DialogResult.Cancel,AutoSize=true,Height=34 };buttons.Controls.Add(ok);buttons.Controls.Add(cancel);root.Controls.Add(buttons,0,3);AcceptButton=ok;CancelButton=cancel;
            ok.Click+=delegate{grid.EndEdit();SelectedVideos=grid.Rows.Cast<DataGridViewRow>().Where(r=>Convert.ToBoolean(r.Cells["use"].Value)).Select(r=>(VideoItem)r.Tag).ToList();if(SelectedVideos.Count==0){MessageBox.Show(this,"Marque ao menos um vídeo para extrair.");return;}FormatIndex=format.SelectedIndex==0?1:2;DialogResult=DialogResult.OK;};
        }
    }
}
