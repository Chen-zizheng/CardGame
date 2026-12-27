using System;

// 表芯、警示和时间牌使用不同的泛音和包络。无资源依赖，首次使用时生成一次。
public enum WatchCue { Tick, Tock, Alert, Parry, Freeze, Rewind, Copy, Surge, Opening, Toll, Ratchet, Press, Cast }

public static class WatchChime
{
    public const int Rate = 24000;
    private static double Sin(double cycles) => Math.Sin(2*Math.PI*cycles);

    private static double Bell(double t,double f,double decay)
    {
        if (t <= 0) return 0;
        return Math.Min(1,t*900)*(.49*Sin(t*f)*Math.Exp(-decay*t)
            + .26*Sin(t*f*2.013)*Math.Exp(-decay*t*1.7)
            + .15*Sin(t*f*3.94)*Math.Exp(-decay*t*2.3));
    }

    public static float[] Samples(WatchCue cue)
    {
        double seconds=cue==WatchCue.Toll ? 2.45 : cue<=WatchCue.Tock ? .11 : cue==WatchCue.Alert ? .36 : .78;
        float[] wave=new float[(int)(Rate*seconds)];
        var rng=new Random(2114+(int)cue);
        double previous=0;
        for(int i=0;i<wave.Length;i++)
        {
            double t=(double)i/Rate;
            double n=rng.NextDouble()*2-1;
            double grit=(n-previous)*.5;
            previous=n;
            double sample;
            switch(cue)
            {
                case WatchCue.Tick:
                case WatchCue.Tock:
                    sample=Bell(t,cue==WatchCue.Tick ? 1430 : 930,88)*.62+grit*.43*Math.Exp(-240*t);
                    break;
                case WatchCue.Toll:
                    // Two knocks, then the inharmonic partials of the watch bell.
                    sample=.31*Bell(t,122,17)+.29*Bell(t-.19,108,19)
                        +.46*Bell(t-.31,146.83,1.85)+.32*Bell(t-.315,220.3,2.1)
                        +.21*Bell(t-.316,431.3,2.7)+.15*Bell(t-.32,813.6,3.8)
                        +.09*grit*Math.Exp(-55*Math.Abs(t-.31));
                    break;
                // Hydraulic ram: pressure release, piston impact, then two loose steel plates.
                case WatchCue.Press:
                    double thump=Sin(51*t+3.1*(1-Math.Exp(-57*t)));
                    sample=.94*thump*Math.Exp(-7*t)+n*.73*Math.Exp(-23*t)
                        +.6*Bell(t-.014,157,12)+.43*Bell(t-.043,321,7)
                        +.24*Bell(t-.101,716,8)+grit*.12*Math.Exp(-5*t);
                    break;
                case WatchCue.Ratchet:
                    double pull=Math.Max(0,1-t/.32);
                    sample=.3*Sin(65*t+420*t*t)*pull+.28*grit*pull*(.4+.6*Sin(18*t+32*t*t))
                        +.54*Bell(t-.185,723,15)+.43*Bell(t-.233,1081,10);
                    break;
                case WatchCue.Cast:
                    sample=.4*Bell(t,124,14)+.46*Bell(t-.041,248,10)+.47*Bell(t-.113,513,10)
                        +grit*.38*Math.Exp(-13*t);
                    break;
                case WatchCue.Alert:
                    sample=.58*Bell(t,660,17)+.45*Bell(t-.115,494,21);
                    break;
                case WatchCue.Parry:
                    sample=.67*Bell(t,1030,11)+.34*Bell(t-.021,721,9)+grit*.35*Math.Exp(-80*t);
                    break;
                case WatchCue.Freeze:
                    sample=.32*Bell(t,1319,5)+.28*Bell(t-.076,1760,6)+.19*Bell(t-.161,1976,6)
                        +grit*.13*Math.Exp(-6*t);
                    break;
                case WatchCue.Rewind:
                    double left=.50-t;
                    sample=.35*Bell(left,880,6)+.24*Bell(left-.12,587,8)+.53*Bell(t-.49,440,20)
                        +.16*Sin(910*t-530*t*t)*Math.Exp(-90*(t-.32)*(t-.32));
                    break;
                case WatchCue.Copy:
                    sample=.50*Bell(t,349,12)+.36*Bell(t-.16,349,10)+.25*Bell(t-.31,523,9)
                        +.1*grit*Math.Exp(-11*t);
                    break;
                case WatchCue.Surge:
                    sample=.47*Bell(t,392,17)+.45*Bell(t-.07,587,15)+.37*Bell(t-.13,784,10);
                    break;
                default:
                    sample=.42*Bell(t,440,12)+.55*Bell(t-.091,659,8);
                    break;
            }
            wave[i]=(float)(Math.Tanh(sample)*Math.Min(1,i/10.0)*Math.Min(1,(wave.Length-1-i)/480.0));
        }
        return wave;
    }
}
