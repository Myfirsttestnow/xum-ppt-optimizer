using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PptVideoSeparador
{
    public sealed class RenderDialog : Form
    {
        public RenderSettings Settings { get; private set; }
        public RenderDialog(RenderSettings previous)
        {
            Text="Escolher edições para o lote";Width=750;Height=700;MinimumSize=new Size(720,660);StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10);
            var current=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<RenderSettings>(Engine.Json(previous));
            var root=new TableLayoutPanel { Dock=DockStyle.Fill,Padding=new Padding(20),ColumnCount=1,RowCount=6 };
            foreach(int h in new[]{64,34})root.RowStyles.Add(new RowStyle(SizeType.Absolute,h));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,110));root.RowStyles.Add(new RowStyle(SizeType.Absolute,65));root.RowStyles.Add(new RowStyle(SizeType.Absolute,40));Controls.Add(root);
            root.Controls.Add(new Label { Text="Escolha o que deve aparecer no vídeo final.\nEstas opções valem para os vídeos marcados neste lote.",Dock=DockStyle.Fill,AutoSize=true },0,0);
            var enabled=new CheckBox { Text="Renderizar pelo PowerPoint para aplicar as opções abaixo",Checked=true,AutoSize=true,Dock=DockStyle.Fill };root.Controls.Add(enabled,0,1);
            string[] labels={"Cortes de tempo (início/fim)","Recorte da imagem (enquadramento)","Rotação e espelhamento","Correções de cor, brilho e transparência","Efeitos visuais (sombra, reflexo, suavização, 3D)","Máscaras, formato e molduras","Animações do slide/objeto","Textos, logos e imagens sobrepostos (outros vídeos ficam de fora)","Fundo do slide","Posição e tamanho no slide","Áudio do PPT (volume, mute e fades)"};
            string[] properties={"Trim","Crop","Rotation","Colors","Effects","MasksAndBorders","Animations","Overlays","Background","PositionAndSize","AudioEdits"};
            var list=new CheckedListBox { Dock=DockStyle.Fill,CheckOnClick=true,BorderStyle=BorderStyle.FixedSingle };
            for(int i=0;i<labels.Length;i++)list.Items.Add(labels[i],(bool)typeof(RenderSettings).GetProperty(properties[i]).GetValue(current,null));root.Controls.Add(list,0,2);
            var fields=new FlowLayoutPanel { Dock=DockStyle.Fill,Padding=new Padding(0,8,0,0),WrapContents=true };
            var clicks=new CheckBox { Text="Executar cliques automaticamente",Checked=current.AutoClicks,AutoSize=true,Width=280 };
            var delay=new NumericUpDown { DecimalPlaces=1,Minimum=0,Maximum=60,Increment=0.1m,Value=(decimal)current.ClickDelay,Width=65 };
            var duration=new NumericUpDown { DecimalPlaces=1,Minimum=0,Maximum=86400,Value=(decimal)current.DurationSeconds,Width=90 };
            var height=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,Width=80 };height.Items.AddRange(new object[]{720,1080,2160});height.SelectedItem=current.Height;
            var fps=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,Width=65 };fps.Items.AddRange(new object[]{24,25,30,50,60});fps.SelectedItem=current.FramesPerSecond;
            fields.Controls.Add(clicks);fields.Controls.Add(new Label { Text="Intervalo (s):",AutoSize=true,Margin=new Padding(8,5,3,0) });fields.Controls.Add(delay);
            fields.SetFlowBreak(delay,true);fields.Controls.Add(new Label { Text="Duração (s), 0 = automática:",AutoSize=true,Margin=new Padding(0,9,5,0) });fields.Controls.Add(duration);
            fields.Controls.Add(new Label { Text="Altura:",AutoSize=true,Margin=new Padding(12,9,5,0) });fields.Controls.Add(height);fields.Controls.Add(new Label { Text="FPS:",AutoSize=true,Margin=new Padding(12,9,5,0) });fields.Controls.Add(fps);root.Controls.Add(fields,0,3);
            root.Controls.Add(new Label { Text="O resultado usa o quadro do slide. Sem fundo, a área vazia será preta.\nCliques automáticos têm os intervalos escolhidos aqui. Use duração fixa para controlar loops.\nA renderização usa uma cópia e precisa do PowerPoint desktop. O cancelamento aguarda a etapa do Office.",Dock=DockStyle.Fill,Font=new Font("Segoe UI",9),ForeColor=Color.DimGray },0,4);
            var buttons=new FlowLayoutPanel { Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft };
            var ok=new Button { Text="Aplicar ao lote",AutoSize=true,Height=32 };ok.Click+=delegate
            {
                for(int i=0;i<properties.Length;i++)typeof(RenderSettings).GetProperty(properties[i]).SetValue(current,list.GetItemChecked(i),null);
                current.Enabled=enabled.Checked;current.AutoClicks=clicks.Checked;current.ClickDelay=(double)delay.Value;current.DurationSeconds=(double)duration.Value;
                current.Height=Convert.ToInt32(height.SelectedItem??1080);current.FramesPerSecond=Convert.ToInt32(fps.SelectedItem??30);Settings=current;DialogResult=DialogResult.OK;
            };
            var cancel=new Button { Text="Cancelar",DialogResult=DialogResult.Cancel,AutoSize=true,Height=32 };
            var all=new Button { Text="Marcar tudo",AutoSize=true,Height=32 };all.Click+=delegate {for(int i=0;i<list.Items.Count;i++)list.SetItemChecked(i,true);};
            var none=new Button { Text="Desmarcar tudo",AutoSize=true,Height=32 };none.Click+=delegate {for(int i=0;i<list.Items.Count;i++)list.SetItemChecked(i,false);};
            buttons.Controls.Add(ok);buttons.Controls.Add(cancel);buttons.Controls.Add(all);buttons.Controls.Add(none);root.Controls.Add(buttons,0,5);AcceptButton=ok;CancelButton=cancel;
        }
    }
}
