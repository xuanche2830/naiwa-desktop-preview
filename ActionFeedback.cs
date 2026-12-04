using System;

namespace NaiwaDesktop
{
    internal sealed class ActionFeedback
    {
        internal const double LaughOffset=.36,LaughLength=1.28;
        private double ending=-1;
        private string previous;
        internal bool Ending{get{return ending>=0;}}
        internal double Elapsed(double now){return Math.Max(0,now-ending);}
        internal float Weight(double now)
        {
            double t=Elapsed(now);
            return (float)(Ease(t/.14)*Ease((LaughLength-t)/.26));
        }
        internal void End(double now)
        {
            ending=now;previous=null;
        }
        internal bool Cancel()
        {
            bool wasEnding=Ending||previous!=null;
            ending=-1;previous=null;
            return wasEnding;
        }
        internal void Update(double now)
        {
            if(Ending&&Elapsed(now)>=LaughLength)Cancel();
        }
        internal bool Cue(string marker)
        {
            if(previous==marker)return false;
            previous=marker;
            return marker!=null&&!Ending;
        }
        internal static double Ease(double t)
        {
            t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);
        }
    }
}
