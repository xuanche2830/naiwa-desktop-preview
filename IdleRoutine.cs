using System;

namespace NaiwaDesktop
{
    internal sealed class IdleRoutine
    {
        internal enum Action { None,Stretch,Yawn,Doze,Wake }
        internal const double IdleDelay=135,StretchTime=1.65,YawnTime=1.75,DozeTime=9,WakeTime=.62;
        private const double Settle=.47;
        private double next=IdleDelay,started,wakeFrom;
        private bool demonstration, waking;
        internal Action Phase{get;private set;}
        internal double Amount{get;private set;}
        internal double Age{get;private set;}
        internal bool Active{get{return Phase!=Action.None;}}
        internal bool Demonstration{get{return demonstration;}}

        internal void StartDemo(double now){Start(now,true);}

        private void Start(double now,bool demo)
        {
            started=now;demonstration=demo;waking=false;
            Phase=Action.Stretch;Amount=Age=0;
        }

        internal void Cancel(double now)
        {
            next=now+IdleDelay;
            Phase=Action.None;Amount=Age=0;demonstration=waking=false;
        }

        internal bool Wake(double now)
        {
            if(Phase!=Action.Doze)return false;
            wakeFrom=Amount;started=now;waking=true;Phase=Action.Wake;Age=0;
            return true;
        }

        internal void Update(double now,bool free,bool auto)
        {
            if(!free){Cancel(now);return;}
            if(!Active)
            {
                if(!auto){next=now+IdleDelay;return;}
                if(now<next)return;
                Start(now,false);
            }
            double elapsed=Math.Max(0,now-started);
            if(waking)
            {
                if(elapsed>=WakeTime){Cancel(now);return;}
                Phase=Action.Wake;Age=elapsed;Amount=wakeFrom*(1-Ease(Age/.43));return;
            }
            if(elapsed<StretchTime)
            {
                Phase=Action.Stretch;Age=elapsed;Amount=Beat(Age,StretchTime,.42);return;
            }
            elapsed-=StretchTime;
            if(elapsed<YawnTime)
            {
                Phase=Action.Yawn;Age=elapsed;Amount=Beat(Age,YawnTime,.46);return;
            }
            double doze=demonstration?3.4:DozeTime;
            Age=elapsed-YawnTime;
            if(Age<doze)
            {
                Phase=Action.Doze;Amount=Ease(Age/Settle);return;
            }
            if(Age>=doze+WakeTime){Cancel(now);return;}
            Phase=Action.Doze;Amount=1;Wake(now);
        }

        private static double Ease(double t){t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
        private static double Beat(double time,double duration,double edge)
        {return Ease(time/edge)*Ease((duration-time)/edge);}

        internal static void Verify(System.Action<bool,string> check)
        {
            var routine=new IdleRoutine();
            routine.Update(IdleDelay-.1,true,true);
            check(!routine.Active,"idle routine waits for sustained idle time");
            routine.Update(IdleDelay,true,true);
            routine.Update(IdleDelay+.43,true,true);
            check(routine.Phase==Action.Stretch&&routine.Amount>.9,"automatic idling visibly stretches");
            routine.Update(IdleDelay+StretchTime+.55,true,true);
            check(routine.Phase==Action.Yawn&&routine.Amount>.9,"stretch transitions to a distinct yawn");
            double asleep=IdleDelay+StretchTime+YawnTime+1;
            routine.Update(asleep,true,true);
            check(routine.Phase==Action.Doze&&routine.Amount==1,"yawn settles into a closed-eye doze");
            check(routine.Wake(asleep),"clicking a sleepy pet starts the wake motion");
            routine.Update(asleep+.28,true,true);
            check(routine.Phase==Action.Wake&&routine.Amount>0&&routine.Amount<1,"waking animates progressively");
            routine.Update(asleep+1,true,true);
            check(!routine.Active,"waking restores the standing state");
            routine.Update(asleep+2,true,false);routine.Update(asleep+200,true,false);
            check(!routine.Active,"disabling automatic idling suppresses idle actions");
            routine.StartDemo(asleep+201);
            routine.Update(asleep+202,true,false);
            check(routine.Phase==Action.Stretch,"the demo can run with auto idling switched off");
            routine.Update(asleep+202.1,false,true);
            check(!routine.Active,"a higher priority action cancels the idle animation");
        }
    }
}
