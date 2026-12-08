using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PptVideoSeparador
{
    public sealed class BackgroundDialog : Form
    {
        public BackgroundOptions Options { get; private set; }
        public List<VideoItem> SelectedVideos { get; private set; }
        public BackgroundDialog(IList<ReplacementSelection> choices,int outputWidth=1920,int outputHeight=1080)
        {
            if(choices==null || choices.Count==0)throw new InvalidOperationException("Não há vídeos incorporados disponíveis para converter.");
            Text="Converter e recolocar vídeos no PPT";Width=800;Height=720;MinimumSize=new Size(770,690);StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10);
            var root=new TableLayoutPanel { Dock=DockStyle.Fill,Padding=new Padding(22),ColumnCount=2,RowCount=12,AutoScroll=true };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,170));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(int height in new[]{54,44,60,42,42,40,36,32,32,36,110,44})root.RowStyles.Add(new RowStyle(SizeType.Absolute,height));Controls.Add(root);
            var intro=new Label { Text="Escolha quais vídeos converter e recolocar na apresentação.\nSerá salva uma cópia na pasta do PPT, mantendo posição e camadas.",Dock=DockStyle.Fill };root.Controls.Add(intro,0,0);root.SetColumnSpan(intro,2);
            // Populate Items synchronously; DataSource can defer binding until the dialog is shown.
            var scope=new ComboBox { Name="replacementScope",DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Top };
            scope.Items.AddRange(choices.Cast<object>().ToArray());scope.SelectedIndex=0;
            root.Controls.Add(new Label { Text="Quais vídeos:",AutoSize=true,Margin=new Padding(0,6,0,0) },0,1);root.Controls.Add(scope,1,1);
            var selectionInfo=new Label { Name="selectionInfo",Dock=DockStyle.Fill,ForeColor=Color.DimGray,Font=new Font("Segoe UI",9) };root.Controls.Add(selectionInfo,0,2);root.SetColumnSpan(selectionInfo,2);
            Action describe=delegate
            {
                var selection=(ReplacementSelection)scope.SelectedItem;
                var plans=selection.Videos.Where(v=>v.QualityAdvice!=null).Select(v=>v.QualityAdvice.Summary).Distinct().Take(3).ToArray();
                selectionInfo.Text=selection.Videos.Count+" vídeo(s). Slides: "+string.Join(", ",selection.Videos.Select(v=>v.Slide).Distinct().Take(12))+". Saída do PPT: "+outputWidth+" × "+outputHeight+".\n"+(plans.Length==0?"A resolução original ainda não foi medida para esta seleção.":"Sugestões: "+string.Join("; ",plans))+"\nA categoria não precisa ser Fundo. A sugestão estima nitidez, sem garantir qualidade imperceptível.";
            };scope.SelectedIndexChanged+=delegate {describe();};describe();
            var format=new ComboBox { Name="replacementFormat",DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Top };
            format.Items.AddRange(new object[]{"MP4/H.264 comprimido","GIF animado"});format.SelectedIndex=0;
            root.Controls.Add(new Label { Text="Converter para:",AutoSize=true,Margin=new Padding(0,6,0,0) },0,3);root.Controls.Add(format,1,3);
            var size=new ComboBox { Name="replacementSize",DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Top };
            size.Items.AddRange(new object[]{"Automática por vídeo (recomendada)","1080p — até 1920 x 1080","720p — até 1280 x 720","480p — até 854 x 480","360p — até 640 x 360"});size.SelectedIndex=choices[0].Videos.All(v=>v.QualityAdvice!=null && v.OriginalMedia!=null && QualityAdvisor.Rate(v.OriginalMedia.FrameRate)>0)?0:2;
            root.Controls.Add(new Label { Text="Resolução máxima:",AutoSize=true,Margin=new Padding(0,6,0,0) },0,4);root.Controls.Add(size,1,4);
            var fps=new NumericUpDown { Name="replacementFps",Minimum=1,Maximum=60,Value=24,Width=90 };root.Controls.Add(new Label { Text="Limite de FPS:",AutoSize=true,Margin=new Padding(0,6,0,0) },0,5);root.Controls.Add(fps,1,5);
            size.SelectedIndexChanged+=delegate {fps.Enabled=size.SelectedIndex!=0 || format.SelectedIndex==1;};fps.Enabled=size.SelectedIndex!=0;
            var used=new CheckBox { Name="onlyUsedSegment",Text="Manter só o trecho usado no PPT (descartar o tempo cortado)",Checked=true,AutoSize=true };root.Controls.Add(used,0,6);root.SetColumnSpan(used,2);
            var audio=new CheckBox { Name="removeAudio",Text="Remover áudio dos vídeos",Checked=false,AutoSize=true };root.Controls.Add(audio,0,7);root.SetColumnSpan(audio,2);
            var loop=new CheckBox { Name="gifLoop",Text="GIF em loop contínuo",Checked=true,Enabled=false,AutoSize=true };root.Controls.Add(loop,0,8);root.SetColumnSpan(loop,2);
            var smaller=new CheckBox { Name="onlySmaller",Text="Trocar somente vídeos que gerarem arquivos menores",Checked=true,AutoSize=true };root.Controls.Add(smaller,0,9);root.SetColumnSpan(smaller,2);
            var explanation=new Label { Dock=DockStyle.Fill,ForeColor=Color.DimGray,Font=new Font("Segoe UI",9) };root.Controls.Add(explanation,0,10);root.SetColumnSpan(explanation,2);
            Action explain=delegate
            {explanation.Text=format.SelectedIndex==0?"MP4 conserva posição, camadas, efeitos e loop do objeto. Manter só o trecho usado aplica exatamente o início e o fim salvos em Cortar Vídeo no PowerPoint. A duração varia conforme cada objeto; o corte não será aplicado duas vezes na cópia.\n\nSem cortes salvos, a mídia completa é usada. O original permanece intacto.":"Cada vídeo vira um GIF na mesma posição e camada. Com Manter só o trecho usado, é convertido apenas o intervalo salvo no PPT. GIF usa até 128 cores e não tem áudio ou controles de vídeo.\n\nGIF pode ficar maior. Muitos GIFs simultâneos também podem sobrecarregar; para isso, use Combinar vídeos em 1 fundo.";};
            format.SelectedIndexChanged+=delegate {bool gif=format.SelectedIndex==1;audio.Enabled=!gif;loop.Enabled=gif;smaller.Checked=!gif;if(size.SelectedIndex!=0)size.SelectedIndex=gif?4:2;fps.Value=gif?12:24;fps.Enabled=gif || size.SelectedIndex!=0;explain();};explain();
            var buttons=new FlowLayoutPanel { Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft };
            var ok=new Button { Name="createOptimizedCopy",Text="Criar cópia com os vídeos convertidos",AutoSize=true,Height=34 };ok.Click+=delegate
            {
                int[,] dimensions={{1920,1080},{1920,1080},{1280,720},{854,480},{640,360}};
                SelectedVideos=new List<VideoItem>(((ReplacementSelection)scope.SelectedItem).Videos);
                Options=new BackgroundOptions { Format=format.SelectedIndex==1?"gif":"mp4",MaxWidth=dimensions[size.SelectedIndex,0],MaxHeight=dimensions[size.SelectedIndex,1],FramesPerSecond=(int)fps.Value,RemoveAudio=audio.Checked,OnlyIfSmaller=smaller.Checked,LoopGif=loop.Checked,UseRecommendedResolution=size.SelectedIndex==0,OutputWidth=outputWidth,OutputHeight=outputHeight,Crf=size.SelectedIndex==0?20:26,KeepOnlyUsedSegment=used.Checked };DialogResult=DialogResult.OK;
            };
            var cancel=new Button { Text="Cancelar",AutoSize=true,Height=34,DialogResult=DialogResult.Cancel };buttons.Controls.Add(ok);buttons.Controls.Add(cancel);root.Controls.Add(buttons,0,11);root.SetColumnSpan(buttons,2);AcceptButton=ok;CancelButton=cancel;
        }
    }
}
