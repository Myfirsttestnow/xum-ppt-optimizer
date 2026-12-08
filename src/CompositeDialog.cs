using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PptVideoSeparador
{
    public sealed class CompositeDialog : Form
    {
        public CompositePlan Plan { get; private set; }
        public CompositeSettings Settings { get; private set; }
        public CompositeDialog(Analysis a,IList<ReplacementSelection> choices,int outputWidth,int outputHeight)
        {
            Text="Combinar vídeos em um fundo MP4 (experimental)";Width=790;Height=750;MinimumSize=new Size(760,710);StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10);
            var root=new TableLayoutPanel { Dock=DockStyle.Fill,Padding=new Padding(22),ColumnCount=2,RowCount=8,AutoScroll=true };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int h in new[]{76,44,90,44,44,44,150,42})root.RowStyles.Add(new RowStyle(SizeType.Absolute,h));Controls.Add(root);
            var intro=new Label { Dock=DockStyle.Fill,Text="Troque vários vídeos simultâneos por um único fundo animado.\nO resultado será um MP4 sem áudio, em loop, numa cópia da apresentação.\nRecurso experimental: confira a cópia no PowerPoint antes do evento." };root.Controls.Add(intro,0,0);root.SetColumnSpan(intro,2);
            var scope=new ComboBox { Name="compositeScope",Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList };scope.Items.AddRange(choices.Cast<object>().ToArray());scope.SelectedIndex=0;root.Controls.Add(new Label { Text="Combinar:",AutoSize=true },0,1);root.Controls.Add(scope,1,1);
            var info=new Label { Name="compositeInfo",Dock=DockStyle.Fill };root.Controls.Add(info,0,2);root.SetColumnSpan(info,2);
            var duration=new NumericUpDown { Name="compositeDuration",DecimalPlaces=1,Minimum=.5m,Maximum=3600,Value=30,Width=120 };root.Controls.Add(new Label { Text="Duração do loop (s):",AutoSize=true },0,3);root.Controls.Add(duration,1,3);
            int height=(int)Math.Floor(Math.Min(outputHeight,outputWidth*a.SlideHeight/Math.Max(1,a.SlideWidth))/2)*2;
            var resolution=new NumericUpDown { Name="compositeHeight",Minimum=144,Maximum=4320,Value=Math.Max(144,Math.Min(4320,height)),Width=120 };root.Controls.Add(new Label { Text="Altura do vídeo (px):",AutoSize=true },0,4);root.Controls.Add(resolution,1,4);
            var fps=new NumericUpDown { Name="compositeFps",Minimum=1,Maximum=60,Value=30,Width=120 };root.Controls.Add(new Label { Text="FPS do fundo:",AutoSize=true },0,5);root.Controls.Add(fps,1,5);
            var note=new Label { Dock=DockStyle.Fill,ForeColor=Color.DimGray,Font=new Font("Segoe UI",9),Text="O PowerPoint renderiza os vídeos e as imagens/objetos nas camadas de fundo. Os objetos acima dessa camada continuam editáveis. As animações do fundo começam juntas.\n\nCada mídia usa seus cortes salvos e repete durante o período escolhido. Ao reiniciar o conjunto, pode haver uma emenda se os vídeos tiverem ciclos diferentes. A cópia pode ficar maior; esta operação prioriza menos vídeos simultâneos." };root.Controls.Add(note,0,6);root.SetColumnSpan(note,2);
            var buttons=new FlowLayoutPanel { Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft };
            var ok=new Button { Name="createComposite",Text="Criar fundo único",AutoSize=true,Height=34 };ok.Click+=delegate {Settings=new CompositeSettings { DurationSeconds=(double)duration.Value,Height=(int)resolution.Value,FramesPerSecond=(int)fps.Value };DialogResult=DialogResult.OK;};
            buttons.Controls.Add(ok);buttons.Controls.Add(new Button { Text="Cancelar",AutoSize=true,Height=34,DialogResult=DialogResult.Cancel });root.Controls.Add(buttons,0,7);root.SetColumnSpan(buttons,2);AcceptButton=ok;CancelButton=cancelButton(buttons);
            Action update=delegate
            {
                try
                {
                    Plan=CompositePlan.Create(a,((ReplacementSelection)scope.SelectedItem).Videos);int other=Plan.BakedIds.Count-Plan.Videos.Count;
                    info.ForeColor=SystemColors.ControlText;info.Text="Slide "+Plan.Slide+": "+Plan.Videos.Count+" vídeos → 1 fundo MP4.\n"+other+" imagem(ns)/objeto(s) intercalado(s) entram no fundo; "+Plan.ForegroundIds.Count+" objeto(s) da frente ficam editáveis.\nRequer PowerPoint desktop. O PPT original é preservado.";
                    var spans=Plan.Videos.Where(v=>v.OriginalMedia!=null).Select(v=>ClipWindow.From(v,v.OriginalMedia.Duration).UsedSeconds).ToList();if(spans.Count>0)duration.Value=(decimal)Math.Max(.5,Math.Min(3600,Math.Ceiling(spans.Max()*10)/10));
                    var rates=Plan.Videos.Where(v=>v.OriginalMedia!=null).Select(v=>QualityAdvisor.Rate(v.OriginalMedia.FrameRate)).ToList();if(rates.Count>0)fps.Value=(decimal)Math.Max(1,Math.Min(60,Math.Ceiling(rates.Max())));ok.Enabled=true;
                }
                catch(Exception ex){Plan=null;info.ForeColor=Color.DarkRed;info.Text=ex.Message;ok.Enabled=false;}
            };scope.SelectedIndexChanged+=delegate {update();};update();
        }
        private static Button cancelButton(FlowLayoutPanel panel){return panel.Controls.OfType<Button>().First(b=>b.DialogResult==DialogResult.Cancel);}
    }
}
