using System;

namespace NaiwaDesktop
{
    internal static class DanceScore
    {
        internal const int Beats=32,Frames=193;
        internal static double Ease(double t){t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
        internal static double Arc(double beat,double start,double stop)
        {
            double t=Math.Max(0,Math.Min(1,(beat-start)/(stop-start)));
            return 4*t*(1-t);
        }
        internal static double Bell(double beat,double start,double full,double release,double end)
        {return Ease((beat-start)/(full-start))*(1-Ease((beat-release)/(end-release)));}

        internal static double Lift(double beat){return 37*Arc(beat,19.2,20.55)+56*Arc(beat,27.85,29.2);}
        internal static double Cross(double beat)
        {return Bell(beat,20,20.65,21.25,22.1)-.62*Bell(beat,22.05,22.6,22.95,23.6);}
        internal static double Shoulder(double beat)
        {
            return 1.4*Math.Sin((beat-12.5)*Math.PI)*Bell(beat,12.3,13,14.6,15.5)
                +.5*Math.Sin(beat*Math.PI)*Bell(beat,22,22.6,24.5,25.25);
        }
        internal static double Step(double beat)
        {
            return -11*Math.Sin(beat*Math.PI/2)*Bell(beat,0,1,9,11)
                +10*Bell(beat,15.2,16.6,18.2,19.25)-14*Bell(beat,25,26.2,27.1,28.2);
        }
        internal static double FeetPhase(double beat)
        {return beat*Math.PI/2+.52*Math.PI*Cross(beat);}
        internal static double FeetAmount(double beat)
        {
            return .58*Bell(beat,0,.9,10,11.1)+.86*Bell(beat,15.3,16.2,23,24)
                +.5*Bell(beat,24.5,25.1,27,28.2);
        }
        internal static double[] Body(double beat)
        {
            double low=Bell(beat,1.1,1.7,9,10.3)*(.45+.55*Math.Abs(Math.Sin(beat*Math.PI)));
            double hip=Bell(beat,12,12.55,14.3,15.15);
            double cross=Cross(beat),shoulder=Shoulder(beat),lift=Lift(beat)/56;
            double sweep=Bell(beat,25.05,25.7,26.4,27.45);
            double bow=Bell(beat,30.15,30.75,31.2,32);
            double open=Bell(beat,15.5,16.5,17,18.35);
            double fold=Bell(beat,22,22.43,23.95,24.9);
            return new[]{
                19*low+18*hip+11*Math.Abs(cross)+18*sweep+12*bow,
                Step(beat)+10*shoulder-10*sweep,
                8*shoulder-9*low-13*sweep,
                11*low+10*hip-10*lift+9*bow,
                -13*low+14*cross+8*shoulder-26*open-17*sweep+16*fold,
                43*low-15*lift-13*open-46*sweep-29*fold,
                -8*low+9*shoulder-12*open+23*fold,
                30*low-10*lift-11*open-22*fold
            };
        }
    }
}
