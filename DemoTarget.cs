using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace NaiwaDesktop
{
    internal sealed class DemoTarget:Form
    {
        private readonly LayeredSurface surface=new LayeredSurface();

        internal DemoTarget(Point center,Bitmap document,string label)
        {
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
            StartPosition=FormStartPosition.Manual;
            ClientSize=new Size(100,59);
            Location=new Point(center.X-50,center.Y-19);
            using(var frame=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb))
            {
                using(Graphics g=Graphics.FromImage(frame))
                {
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    using(var fill=new SolidBrush(Color.FromArgb(255,250,231)))g.FillEllipse(fill,33,2,34,34);
                    using(var ring=new Pen(Color.FromArgb(191,148,63),1.5f))g.DrawEllipse(ring,33,2,34,34);
                    g.DrawImageUnscaled(document,38,7);
                    using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                    using(var font=new Font("Microsoft YaHei UI",11,FontStyle.Regular,GraphicsUnit.Pixel))
                    using(var ink=new SolidBrush(Color.White))
                    using(var shadow=new SolidBrush(Color.FromArgb(215,67,48,26)))
                    {
                        g.FillRectangle(shadow,15,39,70,17);
                        g.DrawString(label,font,ink,new RectangleF(15,39,70,17),format);
                    }
                }
                surface.Update(Handle,frame,Location);
            }
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p=base.CreateParams;
                p.ExStyle|=0x80000|0x80|0x08000000|0x20;
                return p;
            }
        }

        internal static Bitmap MakeDocument()
        {
            var icon=new Bitmap(24,24,PixelFormat.Format32bppPArgb);
            using(Graphics g=Graphics.FromImage(icon))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                Point[] page={new Point(5,2),new Point(15,2),new Point(20,7),
                    new Point(20,22),new Point(5,22)};
                using(var paper=new SolidBrush(Color.FromArgb(255,249,223)))g.FillPolygon(paper,page);
                using(var border=new Pen(Color.FromArgb(158,109,35),1.25f))
                {
                    g.DrawPolygon(border,page);g.DrawLines(border,new[]{new Point(15,2),new Point(15,7),new Point(20,7)});
                }
                using(var line=new Pen(Color.FromArgb(205,141,53),1.25f))
                {
                    g.DrawLine(line,8,11,17,11);g.DrawLine(line,8,15,17,15);g.DrawLine(line,8,18,14,18);
                }
            }
            return icon;
        }

        protected override void Dispose(bool disposing){if(disposing)surface.Dispose();base.Dispose(disposing);}
    }
}
