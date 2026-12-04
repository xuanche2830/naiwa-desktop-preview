using System;
using System.Drawing;

namespace NaiwaDesktop
{
    internal static class FeedPointing
    {
        // Shoulder joint and extended fingertip in ask-arm.png (288 x 368).
        internal const float PivotX=126f/288, PivotY=144f/368;
        private const float TipX=263f/288;

        internal static Point ParkBeside(Point icon,Size size,Rectangle area,Point origin,out bool mirror)
        {
            int gap=Math.Max(12,size.Width/11);
            int y=icon.Y-(int)Math.Round(size.Height*PivotY);
            // The sprite has 48 transparent pixels above its head.
            Rectangle lane=Rectangle.FromLTRB(area.Left,area.Top-size.Height*46/368,area.Right,area.Bottom);
            Point left=PetWindow.Clamp(new Point(icon.X-(int)Math.Round(size.Width*TipX)-gap,y),size,lane,0);
            Point right=PetWindow.Clamp(new Point(icon.X-(int)Math.Round(size.Width*(1-TipX))+gap,y),size,lane,0);
            double leftRating=Rating(icon,left,size,false,gap,origin);
            double rightRating=Rating(icon,right,size,true,gap,origin);
            mirror=rightRating<leftRating;
            return mirror?right:left;
        }

        private static double Rating(Point target,Point origin,Size size,bool mirror,int gap,Point start)
        {
            PointF pivot=Pivot(size,mirror);
            float reach=size.Width*(TipX-PivotX);
            float dx=(target.X-origin.X-pivot.X)*(mirror?-1:1);
            float dy=target.Y-origin.Y-pivot.Y;
            double distance=Math.Sqrt(dx*dx+dy*dy);
            return Math.Abs(distance-reach-gap)+(dx<=0?10000+Math.Abs(dx):0)
                +Math.Abs(Aim(target,origin,size,mirror))*.8+Math.Abs(origin.X-start.X)*.012;
        }

        internal static PointF Pivot(Size size,bool mirror)
        {
            return new PointF(size.Width*(mirror?1-PivotX:PivotX),size.Height*PivotY);
        }

        internal static float Aim(Point target,Point body,Size sprite,bool mirror)
        {
            PointF pivot=Pivot(sprite,mirror);
            return (float)(Math.Atan2(target.Y-body.Y-pivot.Y,
                (target.X-body.X-pivot.X)*(mirror?-1:1))*180/Math.PI);
        }

        internal static PointF Fingertip(Size sprite,bool mirror,float angle)
        {
            PointF pivot=Pivot(sprite,mirror);
            double radians=angle*Math.PI/180;
            float reach=sprite.Width*(TipX-PivotX);
            return new PointF(pivot.X+(float)Math.Cos(radians)*reach*(mirror?-1:1),
                pivot.Y+(float)Math.Sin(radians)*reach);
        }
    }
}
