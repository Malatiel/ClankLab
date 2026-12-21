using System;

namespace ClankLab
{
    internal static class MachineAttackTests
    {
        static float[] Bass(int rate)
        {
            var x=new float[rate/4];
            for(int i=rate/20;i<x.Length;i++)
                x[i]=(float)(.16*Math.Sin(2*Math.PI*40*i/rate));
            return x;
        }

        static void Hit(float[] x,int rate,int start,int hz,double peak,double decay)
        {
            for(int i=start;i<x.Length;i++)
            {
                double t=(i-start)/(double)rate;
                x[i]+=(float)(peak*Math.Exp(-t/decay)*Math.Sin(2*Math.PI*hz*t));
            }
        }

        static float[] Render(int rate,int[] settings,float[] input)
        {
            var output=new float[input.Length];
            new Processor(rate,settings,false).Process(input,output,input.Length);
            return output;
        }

        // A 20 ms window contains less than one cycle at 40 Hz. Subtract the
        // same preset's no-hit render before measuring the selected partial.
        static double Level(float[] y,float[] reference,int rate,int start,int count,int hz)
        {
            double re=0,im=0;
            for(int i=0;i<count;i++)
            {
                double v=y[start+i];
                if(reference!=null)v-=reference[start+i];
                double angle=2*Math.PI*hz*i/rate;
                re+=v*Math.Cos(angle);
                im+=v*Math.Sin(angle);
            }
            return 10*Math.Log10(4*(re*re+im*im)/(count*count)+1e-24);
        }

        static double Attack(int rate,int[] settings,float[] x,float[] bass,int hz)
        {
            int start=rate/10;
            double low=Level(bass,null,rate,start,rate/10,40);
            return Level(Render(rate,settings,x),bass,rate,start,rate/50,hz)-low;
        }

        static double Repeat(int rate,int[] machine,bool ringing,int offset=0)
        {
            int start=rate/10+offset,second=start+(int)Math.Round(.075*rate);
            var first=Bass(rate);
            if(ringing)
            {
                for(int i=rate/20;i<first.Length;i++)
                    first[i]+=(float)(.008*Math.Sin(2*Math.PI*400*i/rate));
                for(int i=start;i<second;i++)
                {
                    double phase=Math.PI*Math.Min(1,(second-i)/(.008*rate));
                    first[i]+=(float)(.012*(1-Math.Cos(phase))*Math.Sin(2*Math.PI*5000*(i-start)/rate));
                }
            }
            else Hit(first,rate,start,5000,.024,.008);
            var both=(float[])first.Clone();
            Hit(both,rate,second,5000,.006,.008);
            var off=(int[])machine.Clone();
            off[0]=off[12]=0;
            // Keep the first strike and the ringing bass in both renders, so
            // the measurement isolates the response to the weaker second hit.
            double on=Level(Render(rate,machine,both),Render(rate,machine,first),rate,second,rate/50,5000);
            double plain=Level(Render(rate,off,both),Render(rate,off,first),rate,second,rate/50,5000);
            Console.WriteLine("{0}  weak repeat at {1} Hz, ringing={2}, shift {3}, accents vs off {4:F2} dB",
                machine[31]==1?"MACHINE":machine[35]==1?"PAIR II":"PAIR",rate,ringing,offset,on-plain);
            return on-plain;
        }

        static double[] Accent(int rate,int[] k,float[] x)
        {
            var on=Render(rate,k,x);
            var off=(int[])k.Clone();
            off[0]=off[12]=0;
            var plain=Render(rate,off,x);
            var delta=new double[x.Length];
            for(int i=0;i<x.Length;i++)delta[i]=on[i]-plain[i];
            return delta;
        }

        static void CleanReturn(int rate,int[] machine)
        {
            var x=Bass(rate);
            Hit(x,rate,rate/10,4200,.032,.016);
            var k=(int[])machine.Clone();
            k[32]=0;
            var clean=Accent(rate,k,x);
            k[32]=100; k[6]=100; k[34]=6; k[21]=100;
            var driven=Accent(rate,k,x);
            for(int i=0;i<x.Length;i++)
                if(Math.Abs(clean[i]-driven[i])>1e-7)
                    throw new InvalidOperationException("Steel Machine: drive or cabinet leaks into attack return");
        }

        static void SustainedPartials(int rate,int[] machine)
        {
            // Two ringing partials beat at the difference frequency. Their
            // periodic nulls must not keep re-opening the attack path.
            foreach(int spacing in new[]{20,40,60,80,100})
            {
                var x=new float[rate/2];
                for(int i=rate/20;i<x.Length;i++)
                {
                    double phase=2*Math.PI*i/rate;
                    x[i]=(float)(.16*Math.Sin(40*phase)+.008*(Math.Sin(3600*phase)+Math.Sin((3600+spacing)*phase)));
                }
                var accent=Accent(rate,machine,x);
                for(int i=3*rate/10;i<x.Length;i++)
                    if(Math.Abs(accent[i])>1e-6)
                        throw new InvalidOperationException("Steel Machine: false repeat on sustained partials at "+spacing+" Hz spacing");
            }
        }

        static void ModulatedSustain(int rate)
        {
            // Three sustained partials can make a deeper null than two. The
            // supplemental detector must not lock onto each modulation cycle.
            foreach(int spacing in new[]{20,30,40,80,120,160})
            {
                var detector=new ReattackDetector(rate);
                detector.Tune(20);
                for(int i=0;i<rate/2;i++)
                {
                    double phase=2*Math.PI*i/rate;
                    double high=.016*(1+Math.Cos(spacing*phase))*Math.Sin(3600*phase);
                    detector.Tick(high,.16);
                    if(i>rate/5 && detector.Rise>0)
                        throw new InvalidOperationException("Steel Machine: recurring accent on "+spacing+" Hz modulation");
                }
            }
        }

        public static void Run()
        {
            var tones=Tone.Factory();
            int[] contour=tones.Find(t=>t.Name==Tone.StudioName).Values;
            int[] machine=tones.Find(t=>t.Name==Tone.MachineName).Values;
            int[] original=tones.Find(t=>t.Name==Tone.VoiceName).Values;
            int[] pair=tones.Find(t=>t.Name==Tone.PairIIName).Values;
            double worst=double.PositiveInfinity,weakest=double.PositiveInfinity;
            foreach(int rate in new[]{44100,48000})
            {
                weakest=Math.Min(weakest,Repeat(rate,machine,false));
                double before=Repeat(rate,original,true);
                if(Repeat(rate,pair,false)<12)throw new InvalidOperationException("Pair II: isolated attack lost");
                for(int j=0;j<4;j++)
                {
                    double recovered=Repeat(rate,pair,true,(int)Math.Round(j*rate/8000.0));
                    if(!(recovered>before+3 && recovered>=6))
                        throw new InvalidOperationException("Pair II: weak repeated attack lost under a ringing note");
                }
                for(int j=0;j<4;j++)
                    weakest=Math.Min(weakest,Repeat(rate,machine,true,(int)Math.Round(j*rate/8000.0)));
                var bass=Bass(rate);
                var a=Render(rate,contour,bass);
                var b=Render(rate,machine,bass);
                foreach(int hz in new[]{2800,4000,5000})
                {
                    var x=(float[])bass.Clone();
                    Hit(x,rate,rate/10,hz,.006,.016);
                    double delta=Attack(rate,machine,x,b,hz)-Attack(rate,contour,x,a,hz);
                    Console.WriteLine("MACHINE  {0} Hz attack relative to bass vs Contour at {1} Hz: {2:F2} dB",hz,rate,delta);
                    worst=Math.Min(worst,delta);
                }
            }
            if(!(worst>=-3.5))
                throw new InvalidOperationException("Steel Machine: attack relative to bass falls more than 3.5 dB below Contour");
            if(!(weakest>=6))
                throw new InvalidOperationException("Steel Machine: weak second hit needs 2x amplitude with accents");
            foreach(int rate in new[]{44100,48000})
            {
                CleanReturn(rate,machine);
                SustainedPartials(rate,machine);
                SustainedPartials(rate,pair);
                ModulatedSustain(rate);
            }
        }
    }
}
