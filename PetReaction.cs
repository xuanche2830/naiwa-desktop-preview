using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace NaiwaDesktop
{
    internal enum ReactionKind { SearchMiss,Pack,Peek,Decline,Note,BallMiss,Slip,Buffering }

    internal sealed class PetReaction
    {
        internal readonly ReactionKind Kind;
        internal readonly double Started,Duration;
        internal readonly int Direction;
        internal PetReaction(ReactionKind kind,double now,int direction=1)
        {
            Kind=kind;Started=now;Direction=direction<0?-1:1;
            switch(kind)
            {
                case ReactionKind.SearchMiss:Duration=1.65;break;
                case ReactionKind.Pack:Duration=1.8;break;
                case ReactionKind.Decline:Duration=.53;break;
                case ReactionKind.Note:Duration=2.45;break;
                case ReactionKind.BallMiss:Duration=.38;break;
                case ReactionKind.Slip:Duration=.36;break;
                case ReactionKind.Buffering:Duration=2.2;break;
                default:Duration=1.05;break;
            }
        }

        internal float Progress(double now){return (float)Math.Max(0,Math.Min(1,(now-Started)/Duration));}
        internal bool Done(double now){return now>=Started+Duration;}
        internal float Amount(double now)
        {
            float t=Progress(now);
            return (float)(ActionFeedback.Ease(t*4.5)*ActionFeedback.Ease((1-t)*4.8));
        }

        internal void Apply(Graphics g,int width,int height,double now)
        {
            float t=Progress(now),a=Amount(now);
            float angle,shape=0,shift=0;
            switch(Kind)
            {
                case ReactionKind.SearchMiss:angle=(float)Math.Sin(t*11)*5;break;
                case ReactionKind.Pack:
                    angle=(float)Math.Sin(t*18)*3.2f;shape=(float)Math.Abs(Math.Sin(t*8.4))*.032f;break;
                case ReactionKind.Peek:angle=-8;shift=-width*.055f;shape=.028f;break;
                case ReactionKind.Decline:angle=(float)Math.Sin(t*14)*5.5f;shape=.057f;break;
                case ReactionKind.Note:angle=(float)Math.Sin(t*8)*2;break;
                case ReactionKind.BallMiss:angle=13;shift=width*.035f;shape=.055f;break;
                case ReactionKind.Buffering:angle=t<.72f?6:-5;shape=t<.72f?0:.045f;break;
                default:angle=(float)Math.Sin(t*8)*14;shift=(float)Math.Sin(t*8)*width*.051f;shape=.045f;break;
            }
            g.TranslateTransform(width*.5f+shift*a*Direction,height*.95f);
            g.RotateTransform(angle*a*Direction);
            g.ScaleTransform(1+shape*a,1-shape*a);
            g.TranslateTransform(-width*.5f,-height*.95f);
        }

        internal double Frame(double now)
        {
            float t=Progress(now);
            double arc=Math.Sin(t*Math.PI);
            switch(Kind)
            {
                case ReactionKind.SearchMiss:return 170+47*ActionFeedback.Ease((t-.20)/.56);
                case ReactionKind.Pack:return 335+2.6*Math.Sin(t*15);
                case ReactionKind.Peek:return 8+5*arc;
                case ReactionKind.Decline:return 10+3*arc;
                case ReactionKind.Note:return 334+2*arc;
                case ReactionKind.BallMiss:return 209+10*arc;
                case ReactionKind.Buffering:return 10+18*ActionFeedback.Ease((t-.68)/.25);
                default:return 162+16*arc;
            }
        }

        internal void PaintProp(Graphics g,int width,int height,double now)
        {
            float opacity=Amount(now);
            if(opacity<=0)return;
            var state=g.Save();
            g.ScaleTransform(width/288f,height/368f);g.SmoothingMode=SmoothingMode.AntiAlias;
            int a=(int)(opacity*255);
            if(Kind==ReactionKind.Note)
            {
                PaintNote(g,97,150,49,a);
            }
            else if(Kind==ReactionKind.Pack)
            {
                float t=Progress(now);
                float tap=(float)Math.Sin(Math.PI*Math.Min(1,t/.7)*3);
                g.TranslateTransform(94,161+2*tap);g.ScaleTransform(2.05f,1.8f);
                ParcelPose.DrawBox(g,0,0,opacity,0);
                g.Restore(state);return;
            }
            else if(Kind==ReactionKind.Decline)
            {
                using(var puff=new Pen(Color.FromArgb(a,255,245,196),2))
                {
                    float x=99-16*Progress(now);
                    g.DrawArc(puff,x,107,13,9,30,260);g.DrawArc(puff,x-7,112,8,7,40,215);
                }
            }
            else if(Kind==ReactionKind.Buffering)
            {
                int lit=(int)(Progress(now)*23)%8;
                for(int i=0;i<8;i++)
                {
                    double angle=i*Math.PI/4;
                    float x=205+(float)Math.Cos(angle)*16,y=49+(float)Math.Sin(angle)*16;
                    using(var dot=new SolidBrush(Color.FromArgb(i==lit?a:a/4,68,123,134)))
                        g.FillEllipse(dot,x-3,y-3,6,6);
                }
            }
            else if(Kind!=ReactionKind.Peek)
            {
                string mark=Kind==ReactionKind.SearchMiss?"?":"!";
                using(var font=new Font("Segoe UI",30,FontStyle.Bold,GraphicsUnit.Pixel))
                using(var ink=new SolidBrush(Color.FromArgb(a,122,76,28)))
                    g.DrawString(mark,font,ink,189,31);
            }
            g.Restore(state);
        }

        internal static void PaintNote(Graphics g,float x,float y,float width,int alpha)
        {
            float height=width*.86f;
            using(var sheet=new SolidBrush(Color.FromArgb(alpha,255,235,160)))
            using(var edge=new Pen(Color.FromArgb(alpha,140,91,42),Math.Max(1,width*.035f)))
            {
                g.FillRectangle(sheet,x,y,width,height);g.DrawRectangle(edge,x,y,width,height);
                for(int line=0;line<3;line++)
                    g.DrawLine(edge,x+width*.18f,y+height*(.26f+line*.21f),x+width*(.8f-line*.10f),y+height*(.26f+line*.21f));
            }
        }
    }
}
