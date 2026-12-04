using System;
using System.Drawing;

namespace NaiwaDesktop
{
    internal sealed class RigPose
    {
        internal readonly bool Walking,Mirror;
        internal readonly double Progress;
        internal readonly float Width,BallOpacity;
        internal readonly PointF Ball;

        private RigPose(bool walking,double progress,bool mirror,float width,PointF ball,float opacity)
        {
            Walking=walking;Progress=progress;Mirror=mirror;Width=width;Ball=ball;BallOpacity=opacity;
        }

        private static PointF Hand(double time)
        {
            if(time<.28)return Between(87,193,69,243,time/.28);
            if(time<.43)return Between(69,243,62,277,(time-.28)/.15);
            if(time<.56)return Between(62,277,64,276,(time-.43)/.13);
            if(time<.72)return Between(64,276,67,248,(time-.56)/.16);
            if(time<.89)return Between(67,248,77,210,(time-.72)/.17);
            return Between(77,210,81,198,(time-.89)/.11);
        }

        private static PointF Between(float x,float y,float toX,float toY,double t)
        {
            float p=(float)ActionFeedback.Ease(t);
            return new PointF(x+(toX-x)*p,y+(toY-y)*p);
        }

        internal static RigPose PickUp(double progress,bool mirror,PointF floor)
        {
            if(mirror)floor.X=288-floor.X;
            PointF hand=Hand(progress);
            PointF ball=Between(floor.X,floor.Y,hand.X,hand.Y,(progress-.30)/.24);
            return new RigPose(false,progress,mirror,1,ball,1);
        }

        internal static RigPose Carry(double progress,bool pickupMirror,bool returnMirror,int distance)
        {
            double turn=ActionFeedback.Ease(progress/.21);
            float width=pickupMirror==returnMirror?1:(float)(.25+.75*Math.Abs(Math.Cos(turn*Math.PI)));
            int cycles=Math.Max(1,(int)Math.Round(distance/112d));
            double stride=ActionFeedback.Ease(progress)*cycles;
            return new RigPose(true,stride-Math.Floor(stride),turn<.5?pickupMirror:returnMirror,width,Hand(1),1);
        }

        internal static RigPose PutDown(double progress,bool mirror)
        {
            PointF hand=Hand(1-progress);
            PointF ball=Between(hand.X,hand.Y,62,332,(progress-.45)/.18);
            float opacity=(float)(1-ActionFeedback.Ease((progress-.68)/.18));
            double facing=ActionFeedback.Ease((progress-.81)/.19);
            float width=mirror?(float)(.25+.75*Math.Abs(Math.Cos(facing*Math.PI))):1;
            return new RigPose(false,1-progress,mirror&&facing<.5,width,ball,opacity);
        }
    }
}
