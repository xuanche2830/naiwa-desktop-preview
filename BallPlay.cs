using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace NaiwaDesktop
{
    internal sealed class BallPlay
    {
        internal const double Flight=.98, Pickup=.86, Release=.83;
        internal readonly Point Home;
        internal readonly Point Ready;
        private readonly Rectangle area;
        private readonly Size pet;
        internal readonly int Ground;
        internal readonly double Opened;
        internal Point PickupSpot{get;private set;}
        internal Point MissSpot{get;private set;}
        internal bool Slippery{get;private set;}
        internal double Launched{get;private set;}
        internal double ChaseTime{get;private set;}
        internal double ReturnTime{get;private set;}
        internal bool Thrown{get;private set;}
        private readonly int inward;
        private int landingX;

        internal BallPlay(Point home,Size pet,Rectangle area,double now)
        {
            Home=home;this.area=area;this.pet=pet;Opened=now;
            int middle=home.X+pet.Width/2;
            inward=middle>=area.Left+area.Width/2?-1:1;
            Ground=Math.Max(area.Top+75,Math.Min(area.Bottom-8,home.Y+(int)(pet.Height*.948)));
            Ready=new Point(LimitX(middle+inward*(pet.Width/2+31)),Ground-16);
        }

        private int LimitX(int x){return Math.Max(area.Left+24,Math.Min(area.Right-24,x));}
        internal void Throw(int dx,double now,bool forceSlip=false)
        {
            if(Thrown)return;
            int direction=Math.Abs(dx)<10?inward:Math.Sign(dx);
            int distance=Math.Min(Math.Max(area.Width/3,95),130+Math.Abs(dx)*2);
            int aimed=LimitX(Ready.X+direction*distance);
            if(Math.Abs(aimed-Ready.X)<45)aimed=LimitX(Ready.X-direction*distance);
            landingX=aimed;
            // The ball stops just in front of the approaching frog.
            int side=landingX>=Home.X+pet.Width/2?1:-1;
            int left=landingX-pet.Width/2-side*(int)(pet.Width*.30);
            PickupSpot=PetWindow.Clamp(new Point(left,Home.Y),pet,area,0);
            MissSpot=new Point(Home.X+(int)((PickupSpot.X-Home.X)*.28),Home.Y);
            Slippery=forceSlip||Math.Abs(dx)>=115;
            ChaseTime=Math.Max(.43,Math.Min(1.15,.29+Math.Abs(PickupSpot.X-Home.X)/620.0));
            ReturnTime=ChaseTime+.10;
            Launched=now;Thrown=true;
        }

        internal Point BallAt(double seconds)
        {
            double t=Math.Max(0,Math.Min(Flight,seconds));
            double travel=1-Math.Pow(1-t/Flight,1.7);
            double height=t<.58?Arc(t/.58,82):t<.88?Arc((t-.58)/.30,27):0;
            return new Point((int)Math.Round(Ready.X+(landingX-Ready.X)*travel),Ground-16-(int)Math.Round(height));
        }

        private static double Arc(double t,int height){return 4*t*(1-t)*height;}

        internal static void Paint(Graphics g,float x,float y,float radius,float opacity)
        {
            if(opacity<=0||radius<=0)return;
            int a=(int)(255*Math.Min(1,opacity));
            SmoothingMode previous=g.SmoothingMode;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var rect=new RectangleF(x-radius,y-radius,radius*2,radius*2);
            using(var fill=new LinearGradientBrush(rect,Color.FromArgb(a,88,217,200),Color.FromArgb(a,15,125,138),65))
            using(var outline=new Pen(Color.FromArgb(a,12,104,120),Math.Max(1,radius*.09f)))
            using(var stripe=new Pen(Color.FromArgb(a,255,210,110),radius*.30f))
            using(var shine=new SolidBrush(Color.FromArgb(a*2/3,255,255,255)))
            {
                g.FillEllipse(fill,rect);
                g.DrawEllipse(outline,rect);
                g.DrawArc(stripe,x-radius*.62f,y-radius*.74f,radius*1.28f,radius*1.53f,55,112);
                g.FillEllipse(shine,x-radius*.53f,y-radius*.54f,radius*.46f,radius*.30f);
            }
            g.SmoothingMode=previous;
        }
    }

    internal sealed class BallWindow:Form
    {
        private readonly LayeredSurface surface=new LayeredSurface();
        private readonly Action<int> toss;
        private bool ready=true,pressed;
        private int startX;
        private Point lastCenter;
        private int lastAim=int.MaxValue;
        private readonly Point origin;

        internal BallWindow(Point origin,Action<int> toss)
        {
            this.toss=toss;this.origin=origin;
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
            StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
            Cursor=Cursors.Hand;ClientSize=new Size(184,64);
            DrawBall(origin,0);
        }

        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams
        {
            get{CreateParams p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x08000000;return p;}
        }

        protected override void WndProc(ref Message message)
        {
            if(message.Msg==0x84&&!pressed)
            {
                long screen=message.LParam.ToInt64();
                Point p=PointToClient(new Point((short)screen,(short)(screen>>16)));
                message.Result=new IntPtr(ready&&surface.Hit(p.X,p.Y)?1:-1);
                return;
            }
            if(message.Msg==0x21){message.Result=new IntPtr(3);return;}
            base.WndProc(ref message);
        }

        protected override void OnMouseDown(MouseEventArgs args)
        {
            base.OnMouseDown(args);
            if(!ready||args.Button!=MouseButtons.Left)return;
            startX=PointToScreen(args.Location).X;
            pressed=true;Capture=true;
        }
        protected override void OnMouseMove(MouseEventArgs args)
        {
            base.OnMouseMove(args);
            if(pressed)DrawBall(origin,Math.Sign(PointToScreen(args.Location).X-startX));
        }
        protected override void OnMouseUp(MouseEventArgs args)
        {
            base.OnMouseUp(args);
            if(!pressed||args.Button!=MouseButtons.Left)return;
            int dx=PointToScreen(args.Location).X-startX;
            pressed=ready=false;Capture=false;lastAim=int.MaxValue;
            toss(dx);
        }
        protected override void OnMouseCaptureChanged(EventArgs args)
        {
            base.OnMouseCaptureChanged(args);
            if(pressed&&!Capture)
            {
                pressed=false;
                if(!Disposing)DrawBall(origin,0);
            }
        }

        internal void DrawBall(Point center,int aim=0)
        {
            if(center==lastCenter&&aim==lastAim)return;
            using(var frame=new Bitmap(184,64,PixelFormat.Format32bppPArgb))
            {
                using(Graphics g=Graphics.FromImage(frame))
                {
                    BallPlay.Paint(g,92,45,15,1);
                    if(ready)
                    {
                        using(var bg=new SolidBrush(Color.FromArgb(232,24,68,70)))
                        using(var ink=new SolidBrush(Color.White))
                        using(var font=new Font("Microsoft YaHei UI",13,GraphicsUnit.Pixel))
                        using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                        {
                            g.FillRectangle(bg,10,2,164,23);
                            string label=aim<0?"← 松手抛球":aim>0?"松手抛球 →":"拖动小球，松手抛出";
                            g.DrawString(label,font,ink,new RectangleF(10,2,164,23),format);
                        }
                    }
                }
                surface.Update(Handle,frame,new Point(center.X-92,center.Y-45));
            }
            lastCenter=center;lastAim=aim;
        }

        protected override void Dispose(bool disposing)
        {
            if(disposing){pressed=ready=false;Capture=false;surface.Dispose();}
            base.Dispose(disposing);
        }
    }
}
