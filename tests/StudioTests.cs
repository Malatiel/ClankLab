using System;

namespace ClankLab
{
    internal static class StudioTests
    {
        static void Check(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException("Studio: "+message);
        }

        static float[] ToneProbe(int rate,int frequency)
        {
            var x=new float[rate/4];
            for(int i=0;i<x.Length;i++)
                x[i]=(float)(.06*Math.Sin(2*Math.PI*frequency*i/rate));
            return x;
        }

        static float[] Process(int rate,int[] k,float[] x,bool bypass=false,bool solo=false)
        {
            var y=new float[x.Length];
            new Processor(rate,k,bypass,solo).Process(x,y,x.Length);
            return y;
        }

        static double Level(float[] y,int offset,int count)
        {
            double e=0;
            for(int i=offset;i<offset+count;++i)e+=y[i]*y[i];
            return 10*Math.Log10(e/count+1e-30);
        }

        static double Gain(int rate,int[] k,int hz)
        {
            float[] x=ToneProbe(rate,hz);
            int start=rate/8, n=rate/10;
            return Level(Process(rate,k,x),start,n)-Level(Process(rate,k,x,true),start,n);
        }

        static void BrightReturn()
        {
            var a=Tone.Factory().Find(t=>t.Name==Tone.ClickName).Values;
            var b=Tone.Factory().Find(t=>t.Name==Tone.StudioName).Values;
            Check(a[14]==0 && b[14]==1 && b[6]==0 && b[21]==0 && b[22]==1 && a[11]==b[11],"comparison defaults");
            foreach(int rate in new[]{44100,48000})
            {
                double old=Gain(rate,a,6000), upper=Gain(rate,b,6000);
                Console.WriteLine("SPLIT {0} Hz, 6 kHz sustain A {1:F2} dB, B {2:F2} dB",rate,old,upper);
                Check(old < -3 && upper > -.5 && upper < 6,"high-frequency cancellation on B");
                Check(Math.Abs(Gain(rate,b,100)-Gain(rate,a,100))<.75,"bass level vs A");
                var off=(int[])b.Clone(); off[7]=0;
                foreach(int hz in new[]{1500,2800,4000,5000,6000,7500})
                    Check(Gain(rate,b,hz)>=Gain(rate,off,hz)-.2,"brightness cancels at "+hz);
            }
        }

        static void Reconstruction(int rate)
        {
            var split=new StudioPath(rate);
            int n=rate/4;
            var sum=new double[n];
            for(int i=0;i<n;++i)
            {
                split.Separate(i==0?1:0);
                sum[i]=split.Aligned;
            }
            // Magnitude, not sample equality: a Linkwitz-Riley sum is all-pass.
            foreach(int hz in new[]{31,80,120,160,180,200,250,450,750,1200,1500,1800,2800,5000,10000,15000})
            {
                double re=0,im=0;
                for(int i=0;i<n;++i)
                {
                    double phase=2*Math.PI*hz*i/rate;
                    re+=Math.Cos(phase)*sum[i]; im-=Math.Sin(phase)*sum[i];
                }
                Check(Math.Abs(10*Math.Log10(re*re+im*im))<.001,"three-way sum at "+hz+" / "+rate);
            }
        }

        static void Attack(int rate)
        {
            int start=rate/10, n=rate/50;
            var x=ToneProbe(rate,100);
            for(int i=0;i<x.Length;++i)x[i]*=3;
            // A weak, decaying upper band over a sustained low carrier.
            int[] partials={2200,2800,3400,4000,4500,5000,5600,6500};
            for(int j=0;j<partials.Length;j++)
            for(int i=start;i<x.Length;i++)
            {
                double t=(i-start)/(double)rate;
                double env=Math.Min(1,t/.002)*Math.Exp(-t/.018);
                x[i]+=(float)(.002*env*Math.Sin(2*Math.PI*partials[j]*t+1.93*j));
            }
            var a=Tone.Factory().Find(t=>t.Name==Tone.ClickName).Values;
            var b=Tone.Factory().Find(t=>t.Name==Tone.StudioName).Values;
            double gain=10*Math.Log10(AttackPower(Process(rate,b,x),rate,start,n)/AttackPower(Process(rate,a,x),rate,start,n));
            Console.WriteLine("ATTACK 1.8 B/A {0} Hz, 4-5.6 kHz in 20 ms {1:F2} dB",rate,gain);
            Check(gain>2 && gain<9,"upper attack vs previous click");
            b[21]=100;
            var off=Process(rate,b,x,true);
            b[9]=0;
            var dry=Process(rate,b,x);
            var quiet=Process(rate,b,x,false,true);
            for(int i=0;i<x.Length;i++)
                Check(dry[i]==off[i] && quiet[i]==0,"mix zero must disable EQ, cabinet and solo");
        }

        static double AttackPower(float[] x,int rate,int start,int length)
        {
            double power=0;
            foreach(int hz in new[]{4000,4500,5000,5600})
            {
                double re=0,im=0;
                for(int j=0;j<length;j++)
                {
                    double v=x[start+j]*(1-Math.Cos(2*Math.PI*j/length));
                    double w=2*Math.PI*hz*j/rate;
                    re+=v*Math.Cos(w); im-=v*Math.Sin(w);
                }
                power+=re*re+im*im;
            }
            return power;
        }

        static void Routing()
        {
            var a=Tone.Factory().Find(t=>t.Name==Tone.ClickName).Values;
            var b=Tone.Factory().Find(t=>t.Name==Tone.StudioName).Values;
            var old=new int[14];
            Array.Copy(a,old,14);
            var x=ToneProbe(48000,5000);
            var legacy=Process(48000,old,x);
            var current=Process(48000,a,x);
            for(int i=0;i<x.Length;++i) Check(legacy[i]==current[i],"14-dial compatibility");
            var neutral=(int[])b.Clone();
            neutral[0]=neutral[5]=neutral[7]=neutral[12]=neutral[22]=0;
            foreach(int mix in new[]{1,25,50,75,100})
            {
                neutral[9]=mix;
                foreach(int hz in new[]{180,500,1500,6000})
                    Check(Math.Abs(Gain(48000,neutral,hz))<.02,"dry/wet phase at "+hz+" mix "+mix);
            }
            var p=new Processor(48000,a,false);
            var silence=new float[128]; var output=new float[128];
            for(int n=0;n<100;n++)
            {
                p.Change(n%2==0?b:a,n%7==0,n%3==0);
                p.Process(silence,output,128);
                foreach(float sample in output) Check(sample==0,"switch must not generate audio");
            }
            b[21]=100;
            for(int i=15;i<=20;i++)b[i]=12;
            var input=new float[128];
            for(int n=0;n<240;n++)
            {
                for(int i=0;i<128;++i)input[i]=(float)(.35*Math.Sin(.027*(n*128+i)));
                if(n%12==0)p.Change(n%24==0?b:a,false);
                p.Process(input,output,128);
                foreach(float sample in output)Check(Math.Abs(sample)<=.89126,"invalid switch peak");
            }
        }

        public static void Run()
        {
            BrightReturn();
            foreach(int rate in new[]{32000,44100,48000,96000,192000})Reconstruction(rate);
            Attack(44100); Attack(48000); Routing();
            Console.WriteLine("PASS  LR4 sum, aligned blend, attack, silent switching and legacy routing");
        }
    }
}
