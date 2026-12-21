using System;
using System.IO;
using System.Linq;

namespace ClankLab
{
    internal static class MachineTests
    {
        static void Check(bool ok,string detail)
        {
            if(!ok)throw new InvalidOperationException("Steel Machine: "+detail);
        }

        static int[] Preset()
        {
            Tone t=Tone.Factory().Find(v=>v.Name=="K5 · Steel Machine");
            Check(t!=null && t.Values.Length==58 && t.Values[35]==0 && t.Values[31]==1,"missing independent factory route");
            return t.Values;
        }

        static float[] ToneAt(int rate,int hz,double level)
        {
            var x=new float[rate/2];
            for(int i=rate/20;i<x.Length;i++)
                x[i]=(float)(level*Math.Sin(2*Math.PI*hz*i/rate));
            return x;
        }

        static float[] Run(int rate,int[] k,float[] x,bool bypass=false,bool solo=false)
        {
            var y=new float[x.Length];
            new Processor(rate,k,bypass,solo).Process(x,y,x.Length);
            return y;
        }

        // All steady-state probes contain an integer number of cycles in 100 ms.
        static double Level(float[] y,int rate,int hz)
        {
            double c=0,s=0;
            int n=rate/10;
            for(int i=0;i<n;++i)
            {
                double f=2*Math.PI*hz*i/rate,v=y[y.Length-n+i];
                c+=Math.Cos(f)*v; s+=Math.Sin(f)*v;
            }
            return 10*Math.Log10(4*(s*s+c*c)/(n*n)+1e-24);
        }

        static void Branches(int rate)
        {
            int[] k=Preset();
            Check(k[11]==-24 && k[6]>0 && k[32]>0 && k[32]<100,"safe audition defaults");
            float[] x=ToneAt(rate,1000,.065);
            var initial=Run(rate,k,x);
            k[32]=0;
            var clean=Run(rate,k,x);
            k[6]=100; k[21]=0; k[34]=6; k[7]=0;
            Check(clean.SequenceEqual(Run(rate,k,x)),"drive path must not bleed into clean blend");
            double extra=Level(initial,rate,3000)-Level(clean,rate,3000);
            Check(extra>10,"factory drive develops upper harmonics");
            k[32]=100;
            k[6]=45;
            double hot=Level(Run(rate,k,x),rate,3000);
            k[34]=-24;
            Check(hot-Level(Run(rate,k,x),rate,3000)>12,"pre-drive trim must reduce saturation");
            k[6]=0;
            k[0]=k[12]=0;
            Check(Run(rate,k,x,false,true).All(a=>a==0),"no drive or attacks in solo");
            k[33]=0;
            var uncompressed=Run(rate,k,x);
            k[8]=100;
            Check(uncompressed.SequenceEqual(Run(rate,k,x)),"ratio off bypasses input compressor");
            x=ToneAt(rate,1000,.55);
            double before=Level(Run(rate,k,x),rate,1000);
            k[33]=1;
            Check(Level(Run(rate,k,x),rate,1000)<before-5,"input compression on strong signals");
            k[33]=0;
            k[21]=100;
            foreach(int hz in new[]{1000,5000,10000})
            {
                x=ToneAt(rate,hz,.01);
                k[21]=0;
                double direct=Level(Run(rate,k,x),rate,hz);
                k[21]=100;
                double delta=Level(Run(rate,k,x),rate,hz)-direct;
                Console.WriteLine("MACHINE  wet cab at {0} Hz / {1}: {2:F2} dB",hz,rate,delta);
                Check(hz==1000 ? Math.Abs(delta)<1 : hz==5000 ? delta<-2 && delta>-5 : delta<-20,
                    "cabinet slope "+hz);
            }
            k=Preset();
            foreach(int hz in new[]{30,60,100})
            {
                x=ToneAt(rate,hz,.18);
                k[32]=0;
                double dry=Level(Run(rate,k,x),rate,hz);
                k[32]=100;
                double wet=Level(Run(rate,k,x),rate,hz);
                Check(Math.Abs(wet-dry)<.4,"clean fundamental retained "+hz);
            }
        }

        static void Settings(string dir)
        {
            int[] old=Tone.Factory().Find(t=>t.Name==Tone.StudioName).Values.Take(31).ToArray();
            string path=Path.Combine(dir,Guid.NewGuid().ToString("N")+".xml"),previous=path+".19";
            string id="K5 · Steel Machine";
            string xml="<clank version='1.9' preset='"+id+"' language='ru'><tone name='"+id+"'>"+
                string.Join(",",old)+"</tone><tone name='"+id+" (1)'>"+string.Join(",",old)+"</tone></clank>";
            File.WriteAllText(previous,xml);
            Preferences p=Preferences.LoadCurrent(path,previous);
            Check(p.Russian && p.Preset==id+" (2)","preserve selection when importing a conflicting 1.9 name");
            int[] upgraded=p.Tones.Find(t=>t.Name==p.Preset).Values;
            Check(upgraded.Take(31).SequenceEqual(old) && upgraded[31]==0,"legacy patch values");
            float[] x=ToneAt(48000,700,.11);
            Check(Run(48000,old,x).SequenceEqual(Run(48000,upgraded,x)),"legacy signal identity");
            int[] edited=Preset();
            edited[32]=63; edited[33]=4; edited[34]=-13;
            p.AddTone(new Tone("test",edited));p.Preset="test";p.Save(path);
            var next=Preferences.Load(path);
            Check(next.Preset=="test" && next.Tones.Find(t=>t.Name=="test").Values.SequenceEqual(edited)
                && File.ReadAllText(previous)==xml,"preserve extended controls and original XML");
            File.Delete(previous);File.Delete(path);
        }

        static void Transient(int rate)
        {
            // A sustained low E-like note with a small, short string component.
            int start=rate/10;
            var x=ToneAt(rate,40,.16);
            for(int i=start;i<x.Length;i++)
            {
                double t=(i-start)/(double)rate;
                x[i]+=(float)(.006*Math.Exp(-t/.016)*Math.Sin(2*Math.PI*5000*t));
            }
            int[] k=Preset();
            var hit=Run(rate,k,x);
            k[0]=k[12]=0;
            var plain=Run(rate,k,x);
            double cr=0,ci=0,pr=0,pi=0,tail=0;
            for(int i=start;i<x.Length;++i)
            {
                if(i<start+rate/50)
                {
                    double phase=2*Math.PI*5000*(i-start)/rate;
                    double c=Math.Cos(phase),s=Math.Sin(phase);
                    cr+=hit[i]*c; ci+=hit[i]*s; pr+=plain[i]*c; pi+=plain[i]*s;
                }
                if(i>start+rate/4)tail=Math.Max(tail,Math.Abs(hit[i]-plain[i]));
            }
            double lift=10*Math.Log10((cr*cr+ci*ci)/(pr*pr+pi*pi));
            Console.WriteLine("MACHINE  5 kHz first 20 ms, accents vs off at {0} Hz: {1:F2} dB",rate,lift);
            Check(lift>3 && lift<16 && tail<1e-6,"transient follows string and decays");
            k=Preset();
            var silent=new float[rate/10];
            Check(Run(rate,k,silent).All(v=>v==0),"no generated impact");
            var dry=Run(rate,k,x,true);
            k[9]=0;
            Check(dry.SequenceEqual(Run(rate,k,x)) && Run(rate,k,x,false,true).All(a=>a==0),
                "zero mix restores bypass including timing and silences solo");
        }

        static void CompressorReset()
        {
            const int rate=48000;
            int[] k=Preset();
            k[8]=0;
            var live=new Processor(rate,k,false);
            var reference=new Processor(rate,k,false);
            var x=ToneAt(rate,100,.9);
            var zero=new float[x.Length];
            var a=new float[x.Length]; var b=new float[x.Length];
            live.Process(x,a,a.Length);
            reference.Process(zero,b,b.Length);
            // A long rest with the knob at zero must clear the detector.
            for(int i=0;i<5;i++)
            {
                live.Process(zero,a,a.Length);
                reference.Process(zero,b,b.Length);
            }
            k[8]=90;
            live.Change(k,false);reference.Change(k,false);
            x=ToneAt(rate,800,.017);
            live.Process(x,a,a.Length);reference.Process(x,b,b.Length);
            Check(a.Zip(b,(u,v)=>Math.Abs(u-v)).Max()<1e-7,"stale detector when re-enabling compression");
        }

        static void PhaseAndStreaming(int rate)
        {
            int[] k=Preset();
            k[0]=k[5]=k[6]=k[7]=k[8]=k[12]=k[21]=k[22]=0;
            k[9]=50;
            foreach(int hz in new[]{300,1500,3000,5000})
            {
                float[] probe=ToneAt(rate,hz,.01);
                double reference=Level(Run(rate,k,probe,true),rate,hz);
                k[32]=0;
                var clean=Run(rate,k,probe);
                k[32]=100;
                var parallel=Run(rate,k,probe);
                Check(Math.Abs(Level(clean,rate,hz)-reference)<.01,"aligned dry mix at "+hz);
                Check(clean.Zip(parallel,(a,b)=>Math.Abs(a-b)).Max()<1e-8,"parallel alignment at "+hz);
            }
            k=Preset();
            float[] x=ToneAt(rate,1110,.13);
            var full=Run(rate,k,x);
            var live=new Processor(rate,k,false);
            var input=new float[127]; var output=new float[127];
            for(int i=0;i<x.Length;i+=127)
            {
                int count=Math.Min(127,x.Length-i);
                Array.Copy(x,i,input,0,count);
                live.Process(input,output,count);
                for(int n=0;n<count;n++)Check(full[i+n]==output[n],"callback boundary");
            }
            int[] other=Tone.Factory().Find(t=>t.Name==Tone.StudioName).Values;
            var rng=new Random(341);
            for(int i=0;i<80;i++)
            {
                if(i%4==0)live.Change(i%8==0?other:k,false);
                for(int n=0;n<input.Length;n++)input[n]=(float)(rng.NextDouble()*2-1);
                input[7]=float.NaN; input[14]=float.PositiveInfinity;
                live.Process(input,output,input.Length);
                foreach(float sample in output)Check(Math.Abs(sample)<=.89126,"finite limited transition");
            }
        }

        static void Intermodulation()
        {
            const int rate=48000;
            var k=Preset();
            k[0]=k[5]=k[7]=k[8]=k[12]=k[22]=0;
            k[32]=100;
            // Third-order products reappear below the crossover, even though
            // both source notes reach only the mid and high bands.
            foreach(int upper in new[]{1550,1600})
            {
                var x=ToneAt(rate,800,.08);
                var y=ToneAt(rate,upper,.08);
                for(int i=0;i<x.Length;i++)x[i]+=y[i];
                var z=Run(rate,k,x);
                double spur=Level(z,rate,1600-upper)-Level(z,rate,800);
                Console.WriteLine("MACHINE  {0} Hz intermodulation {1:F1} dBc",1600-upper,spur);
                Check(spur<-40,"low-frequency products from drive");
            }
        }

        public static void Run(string dir)
        {
            Preset();
            Intermodulation();
            CompressorReset();
            foreach(int rate in new[]{44100,48000}) {Branches(rate);Transient(rate);}
            foreach(int rate in new[]{32000,44100,48000,96000,192000})PhaseAndStreaming(rate);
            Settings(dir);
            Console.WriteLine("PASS  Steel Machine routing, dynamics and migration");
        }
    }
}
