using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace XumPptOptimizer
{
    public static class Theme
    {
        public static readonly Color Navy=Color.FromArgb(18,36,56),Teal=Color.FromArgb(0,142,129),Mint=Color.FromArgb(222,246,240),Orange=Color.FromArgb(255,155,87),Background=Color.FromArgb(242,246,250),Muted=Color.FromArgb(99,115,133),Border=Color.FromArgb(219,228,236);
        public static Button Button(string text,EventHandler action,bool primary=false)
        {
            var b=new Button {Text=text,AutoSize=true,MinimumSize=new Size(110,38),Height=38,FlatStyle=FlatStyle.Flat,BackColor=primary?Teal:Color.White,ForeColor=primary?Color.White:Navy,Padding=new Padding(12,0,12,0),Margin=new Padding(0,4,9,4),Cursor=Cursors.Hand};
            b.FlatAppearance.BorderColor=primary?Teal:Border;b.Click+=action;return b;
        }
        public static Label Label(string text,float size=10,FontStyle style=FontStyle.Regular)
        {return new Label {Text=text,AutoSize=true,Font=new Font("Segoe UI",size,style),ForeColor=Navy,BackColor=Color.Transparent};}
    }
    public sealed class CardPanel : Panel
    {
        public int Radius {get;set;}
        public CardPanel(){Radius=16;DoubleBuffered=true;BackColor=Theme.Background;Padding=new Padding(20);}
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;int d=Math.Min(Radius*2,Math.Min(Width-2,Height-2));if(d<2)return;
            var bounds=new Rectangle(1,1,Width-3,Height-3);using(var path=new GraphicsPath())
            {
                path.AddArc(bounds.Left,bounds.Top,d,d,180,90);path.AddArc(bounds.Right-d,bounds.Top,d,d,270,90);path.AddArc(bounds.Right-d,bounds.Bottom-d,d,d,0,90);path.AddArc(bounds.Left,bounds.Bottom-d,d,d,90,90);path.CloseFigure();
                using(var fill=new SolidBrush(Color.White))e.Graphics.FillPath(fill,path);using(var pen=new Pen(Theme.Border))e.Graphics.DrawPath(pen,path);
            }
            base.OnPaint(e);
        }
    }
}
