using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace NaiwaDesktop
{
    internal sealed class ParcelPose
    {
        private int selected;
        private double started,turnFrom,boxesFrom;
        private double lidStart,lidFrom,lidGoal;
        private double wobbleStart=-10;
        private float wobble;
        internal double Turn{get;private set;}
        internal double Boxes{get;private set;}
        internal double Lid{get;private set;}
        internal bool LidTarget{get{return lidGoal>0;}}
        internal int Selected{get{return selected;}}
        internal int VisibleLimit{get{return 24;}}

        internal void Select(int count,double time)
        {
            if(count==selected)return;
            if(count>=4&&count>selected)wobbleStart=time;
            Update(time);
            turnFrom=Turn;boxesFrom=Boxes;started=time;selected=count;
        }

        private static double Ease(double time)
        {
            double t=Math.Min(1,Math.Max(0,time));
            return t*t*(3-2*t);
        }

        internal void OpenLid(bool open,double time)
        {
            double goal=open?1:0;
            if(lidGoal==goal)return;
            Update(time);
            lidFrom=Lid;lidGoal=goal;lidStart=time;
        }

        internal void Update(double time)
        {
            double age=time-started;
            Turn=turnFrom+((selected>0?1:0)-turnFrom)*Ease((age-(selected==0?.18:0))/.30);
            double goal=Math.Min(VisibleLimit,selected);
            double duration=Math.Min(.48,.22+Math.Abs(goal-boxesFrom)*.033);
            double reveal=Ease((age-(goal>boxesFrom?.12*(1-turnFrom):0))/duration);
            Boxes=boxesFrom+(goal-boxesFrom)*reveal;
            Lid=lidFrom+(lidGoal-lidFrom)*Ease((time-lidStart)/.32);
            double wobbleAge=time-wobbleStart;
            wobble=wobbleAge>=0&&wobbleAge<.66?
                (float)(Math.Sin(wobbleAge*19)*Math.Sin(wobbleAge*Math.PI/.66)*10):0;
        }
        internal int WobbleKey{get{return (int)(wobble*10);}}

        internal void Paint(Graphics g)
        {
            if(Boxes<=0)return;
            GraphicsState balance=g.Save();
            g.TranslateTransform(119,191);g.RotateTransform(wobble);g.TranslateTransform(-119,-191);
            int columns=4;
            for(int i=0;i<Math.Ceiling(Boxes);i++)
            {
                int row=i<5?0:1+(i-5)/columns,column=i<5?i:(i-5)%columns;
                float proportion=(float)Math.Max(0,Math.Min(1,Boxes-i));
                float second=(float)Math.Max(0,Math.Min(1,Boxes-1));
                float left=row==0? (column==0?103-6*second:column==1?124:column==2?110:column==3?71:150):
                    85+column*26;
                float top=174-row*20+13*(1-proportion)-(i==2?22:0);
                if(i==0&&Boxes<1)left+=12*(1-proportion);
                if(i==0&&Boxes<2)
                {
                    float width=1+Math.Min(1,2-(float)Boxes)*.9f;
                    GraphicsState state=g.Save();
                    g.TranslateTransform(left,top+21);g.ScaleTransform(width,width);
                    DrawBox(g,-(width-1)*8,-21,proportion,(float)Lid);
                    g.Restore(state);
                }
                else DrawBox(g,left,top,proportion,i==0?(float)Lid:0);
            }
            g.Restore(balance);
        }

        internal void PaintCount(Graphics g)
        {
            if(Selected<=VisibleLimit||Boxes<VisibleLimit-.05)return;
            string count=Selected.ToString();
            using(var font=new Font("Segoe UI",11,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var background=new SolidBrush(Color.FromArgb(125,70,33)))
            using(var white=new SolidBrush(Color.White))
            using(var align=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
            {
                g.FillEllipse(background,163,53,40,23);
                g.DrawString(count,font,white,new RectangleF(163,53,40,23),align);
            }
        }

        internal static void DrawBox(Graphics g,float x,float y,float opacity,float opening)
        {
            int alpha=(int)Math.Round(255*opacity);
            using(var top=new SolidBrush(Color.FromArgb(alpha,255,214,139)))
            using(var face=new SolidBrush(Color.FromArgb(alpha,225,156,82)))
            using(var side=new SolidBrush(Color.FromArgb(alpha,161,96,49)))
            using(var tape=new SolidBrush(Color.FromArgb(alpha,255,234,182)))
            using(var edge=new Pen(Color.FromArgb((int)(alpha*.65),122,66,36),.9f))
            {
                PointF[] rim={new PointF(x,y+4),new PointF(x+6,y),new PointF(x+25,y),new PointF(x+19,y+4)};
                PointF[] wall={new PointF(x+19,y+4),new PointF(x+25,y),new PointF(x+25,y+15),new PointF(x+19,y+21)};
                g.FillPolygon(side,rim);g.FillPolygon(side,wall);g.FillRectangle(face,x,y+4,19,17);
                g.DrawPolygon(edge,wall);g.DrawRectangle(edge,x,y+4,19,17);
                if(opening>.025f)
                {
                    float gap=13*opening;
                    var lid=new[]{new PointF(x+opening*8,y+4-gap),rim[1],rim[2],new PointF(x+19+opening*8,y+4-gap)};
                    g.FillPolygon(top,lid);g.DrawPolygon(edge,lid);
                    float card=opening*12;
                    using(var paper=new SolidBrush(Color.FromArgb((int)(alpha*opening),255,249,222)))
                    {
                        g.FillRectangle(paper,x+5,y+2-card,9,card);
                        if(card>6)g.DrawLine(edge,x+7,y+5-card,x+12,y+5-card);
                    }
                }
                else
                {
                    g.FillPolygon(top,rim);g.DrawPolygon(edge,rim);
                    g.FillPolygon(tape,new[]{new PointF(x+8,y+8),new PointF(x+12,y+8),new PointF(x+12,y+4),
                        new PointF(x+18,y),new PointF(x+14,y),new PointF(x+8,y+4)});
                }
            }
        }

        internal static void Verify(Action<bool,string> check)
        {
            var pose=new ParcelPose();
            pose.Select(1,0);pose.Update(.22);
            check(pose.Turn>0&&pose.Turn<1&&pose.Boxes>0&&pose.Boxes<1,"selecting a file turns and lifts with intermediate animation");
            pose.Update(.8);check(pose.Turn==1&&pose.Boxes==1,"one file holds one box");
            pose.OpenLid(true,.82);pose.Update(.96);
            check(pose.Lid>0&&pose.Lid<1&&pose.Boxes==1,"the preview opens the lid gradually while keeping the box");
            pose.Update(1.2);check(pose.Lid==1,"the preview opens the lid fully");
            pose.OpenLid(false,1.21);pose.Update(1.4);
            check(pose.Lid>0&&pose.Lid<1,"dismissal animates the lid closed");
            pose.Update(1.6);check(pose.Lid==0&&pose.Boxes==1,"the closed preview restores the held box");
            pose.Select(3,1.65);pose.Update(2.2);
            check(pose.Turn==1&&pose.Boxes==3,"three selected files hold three boxes");
            pose.Select(0,2.3);pose.Update(2.47);
            check(pose.Boxes>0&&pose.Boxes<3&&pose.Turn==1,"clearing selection lowers boxes before turning away");
            pose.Update(3);check(pose.Turn==0&&pose.Boxes==0,"clearing selection returns to standing idle");
            pose.Select(100,3);pose.Update(4);
            check(pose.Boxes==24&&pose.Selected==100,"large selections keep the real count and a bounded box stack");
            pose.Select(2,4);pose.Update(4.7);
            pose.Select(6,5);pose.Update(5.20);
            check(pose.WobbleKey!=0,"a tall stack leans after adding boxes");
            pose.Update(5.8);
            check(pose.WobbleKey==0&&pose.Boxes==6,"the stack settles with the exact number of boxes");
        }
    }
}
