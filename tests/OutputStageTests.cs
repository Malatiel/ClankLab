using System;

namespace ClankLab
{
    internal static class OutputStageTests
    {
        static void Check(bool ok,string message)
        {
            if(!ok) throw new InvalidOperationException("Output stage: "+message);
        }

        // A unit impulse covers every test frequency without phase/window bias.
        static double[] Response(int rate,double[] dial)
        {
            var stage=new OutputStage(rate);
            var h=new double[rate/5];
            for(int i=0;i<h.Length;++i)
            {
                if((i&15)==0) stage.Tune(dial);
                h[i]=stage.Tick(i==0?1:0);
                Check(Math.Abs(h[i])<100,"unstable impulse response at "+rate);
            }
            Check(Math.Abs(h[h.Length-1])<1e-8,"filter did not settle");
            return h;
        }

        static double Gain(double[] h,int rate,int hz)
        {
            double w=2*Math.PI*hz/rate,re=0,im=0;
            for(int i=0;i<h.Length;++i)
            {
                re+=h[i]*Math.Cos(w*i); im-=h[i]*Math.Sin(w*i);
            }
            return 10*Math.Log10(re*re+im*im);
        }

        static void Equalizer(int rate)
        {
            var d=new double[Tone.Dials.Length];
            var eq=new OutputStage(rate);
            var random=new Random(543);
            for(int k=0;k<2;k++)
            {
                d[22]=k;
                for(int i=15;i<=20;i++) d[i]=k==0 ? 12 : 0;
                eq.Tune(d);
                for(int i=0;i<256;i++)
                {
                    double x=random.NextDouble()-.5;
                    Check(eq.Tick(x)==x,"disabled or flat EQ must be transparent");
                }
            }

            int[] centers={80,250,500,1500,3000,5000};
            for(int band=0;band<centers.Length;band++)
            {
                foreach(int gain in new[]{-12,12})
                {
                    d[15+band]=gain;
                    var h=Response(rate,d);
                    bool shelf=band==0 || band==5;
                    double target=shelf ? gain*.5 : gain;
                    Check(Math.Abs(Gain(h,rate,centers[band])-target)<.01,"EQ center "+centers[band]);
                    double dc=Gain(h,rate,0),top=Gain(h,rate,rate/2);
                    Check(Math.Abs(dc-(band==0?gain:0))<.01 && Math.Abs(top-(band==5?gain:0))<.01,
                          "shelf direction/bell limits "+centers[band]);
                }
                d[15+band]=0;
            }
        }

        static void Cabinet(int rate)
        {
            var d=new double[Tone.Dials.Length];
            d[21]=1;
            var full=Response(rate,d);
            d[21]=.5;
            var half=Response(rate,d);
            Check(Gain(full,rate,31)>-4 && Gain(full,rate,75)>1,"deep bass or cabinet resonance");
            Check(Gain(full,rate,320)<-1 && Gain(full,rate,1800)>2,"cabinet mids");
            Check(Gain(full,rate,5500)>1 && Gain(full,rate,8000)<-2,"horn response");
            Check(Gain(full,rate,12000)<-4,"horn top roll-off");
            foreach(int hz in new[]{31,75,320,900,1800,3000,5500,8000,12000})
            {
                double a=Gain(full,rate,hz),b=Gain(half,rate,hz);
                Check(Math.Abs(b-.5*a)<.25,"non-monotone cabinet depth "+hz);
            }
            d[22]=1; d[18]=6;
            var both=Response(rate,d);
            Check(Math.Abs(Gain(both,rate,1500)-Gain(half,rate,1500)-6)<.01,"EQ and cabinet in series");
        }

        static void Switching(int rate)
        {
            var stage=new OutputStage(rate);
            var dial=new double[Tone.Dials.Length];
            double previous=0;
            for(int i=0;i<rate/2;i++)
            {
                if((i&15)==0)
                {
                    double target=(i/(rate/40))%2;
                    double step=1-Math.Exp(-16.0/(rate*.009));
                    dial[21]+=step*(target-dial[21]); dial[22]=1-dial[21];
                    for(int j=15;j<=20;++j) dial[j]+=step*((j%2==0?12:-12)*(2*target-1)-dial[j]);
                    stage.Tune(dial);
                }
                double y=stage.Tick(.1*Math.Sin(2*Math.PI*75*i/rate));
                Check(Math.Abs(y)<1,"unstable live change");
                Check(Math.Abs(y-previous)<200.0/rate,"step at control boundary");
                previous=y;
            }
            dial[21]=dial[22]=0;
            stage.Tune(dial);
            Check(stage.Tick(.125)==.125 && stage.Tick(0)==0,"neutral after switching");
        }

        public static void Run()
        {
            foreach(int rate in new[]{32000,44100,48000,96000,192000})
            {
                Equalizer(rate); Cabinet(rate); Switching(rate);
            }
            Console.WriteLine("PASS  Six-band EQ and 4x10 cabinet, flat bypass, depth, live changes at 32-192 kHz");
        }
    }
}
