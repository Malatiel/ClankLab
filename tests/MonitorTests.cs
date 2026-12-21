using System;
using System.IO;
using System.Linq;

namespace ClankLab
{
    internal static class MonitorTests
    {
        static void Check(bool success,string detail)
        {
            if(!success)throw new InvalidOperationException("Monitor: "+detail);
        }

        static int[] Neutral()
        {
            var v=new Tone("neutral",0,2500,0,30,0,0,0,0,0,100,-85,0).Values;
            v[22]=1; v[53]=1; v[54]=1;
            return v;
        }

        static float[] ToneAt(int rate,int hz)
        {
            var x=new float[rate/2];
            for(int i=0;i<x.Length;i++)x[i]=(float)(.025*Math.Sin(2*Math.PI*hz*i/rate));
            return x;
        }

        static float[] Render(int[] v,int rate,float[] x)
        {
            return RiffRender.Process(x,x.Length,rate,v);
        }

        static double Delta(int[] v,int[] reference,int rate,int hz)
        {
            var x=ToneAt(rate,hz);
            var a=Render(v,rate,x);
            var b=Render(reference,rate,x);
            double pa=0,pb=0;
            for(int i=rate/4;i<x.Length;i++){pa+=a[i]*a[i];pb+=b[i]*b[i];}
            return 10*Math.Log10(pa/pb);
        }

        static void GraphicEq(int rate)
        {
            var v=Neutral();
            int[] frequencies={32,65,125,250,500,1000,2000,3500,5000};
            Check(Tone.Eq9Hz.SequenceEqual(frequencies),"EQ9 centre list");
            for(int i=0;i<frequencies.Length;i++)
            {
                v[44+i]=(i%2==0?6:-6);
                double gain=Delta(v,Neutral(),rate,frequencies[i]);
                Check(Math.Abs(gain-v[44+i])<.06,"wrong gain at "+frequencies[i]+" Hz, "+rate+" Hz sample rate");
                v[44+i]=0;
            }
            v[46]=8; v[22]=0;
            var signal=ToneAt(rate,125);
            var flat=Render(Neutral(),rate,signal);
            Check(Render(v,rate,signal).SequenceEqual(flat),"Q bypasses nine bands");
            v[22]=1; v[53]=0;
            Check(Render(v,rate,signal).SequenceEqual(flat),"six-band mode ignores stored nine-band settings");
            v[46]=0; v[53]=1; v[15]=10;
            Check(Render(v,rate,signal).SequenceEqual(flat),"nine-band mode ignores stored six-band settings");
        }

        static void Cabinets(int rate)
        {
            var pedal=Neutral();
            var phones=Neutral(); phones[54]=2;
            var woofer=(int[])phones.Clone(); woofer[55]=0;
            var bright=(int[])phones.Clone(); bright[55]=100;
            double body=Delta(phones,pedal,rate,32);
            double tweeter=Delta(bright,woofer,rate,5000);
            double top=Delta(phones,pedal,rate,12000);
            Console.WriteLine("MONITOR  {0} Hz, 32 Hz {1:F2} dB, tweeter span at 5 kHz {2:F2} dB, 12 kHz {3:F2} dB",rate,body,tweeter,top);
            Check(Math.Abs(body)<.6 && top< -8,"protect fundamental and roll off top");
            Check(tweeter>6 && Math.Abs(Delta(bright,woofer,rate,80))<.04,"separate tweeter contribution");
            var x=ToneAt(rate,8000);
            foreach(int machine in new[]{0,1})
            {
                foreach(int destination in new[]{1,2})
                {
                    var v=Neutral();
                    v[54]=destination; v[31]=machine; v[32]=100;
                    var expected=Render(v,rate,x);
                    v[21]=100;
                    Check(Render(v,rate,x).SequenceEqual(expected),"stacked cabinets");
                    if(destination==1){v[55]=100;Check(Render(v,rate,x).SequenceEqual(expected),"tweeter in Pedal");}
                    v[9]=0;
                    Check(Render(v,rate,x).SequenceEqual(x),"dry mix identity");
                }
            }
        }

        static double ThirdHarmonic(float[] y,int rate,int hz)
        {
            double re=0,im=0;
            for(int i=y.Length-rate/10;i<y.Length;i++)
            {
                double w=6*Math.PI*hz*i/rate;
                re+=y[i]*Math.Cos(w); im+=y[i]*Math.Sin(w);
            }
            return 10*Math.Log10(re*re+im*im+1e-22);
        }

        static void Voicing(int rate)
        {
            var boostStage=new DriveVoicing(rate);
            var cutStage=new DriveVoicing(rate);
            foreach(float sample in ToneAt(rate,1100))
            {
                double restored=cutStage.Tick(boostStage.Tick(sample,1,1),-1,-1);
                Check(Math.Abs(restored-sample)<1e-6,"Cut and Boost must be reciprocal");
            }
            foreach(int machine in new[]{0,1})
            foreach(int control in new[]{56,57})
            {
                int hz=control==56?3000:400;
                var x=ToneAt(rate,hz);
                var v=Neutral();
                v[14]=1; v[31]=machine; v[32]=100; v[34]=-12; v[11]=-18;
                var clean=Render(v,rate,x);
                v[control]=1;
                Check(clean.SequenceEqual(Render(v,rate,x)),"pre-drive switch bleeds into clean path");
                v[6]=35;
                double boost=ThirdHarmonic(Render(v,rate,x),rate,hz);
                v[control]=-1;
                double cut=ThirdHarmonic(Render(v,rate,x),rate,hz);
                Check(boost-cut>3,"pre-drive harmonic response "+control+" machine "+machine);
                if(machine==1)
                {
                    v[32]=0;
                    var noDrive=Render(v,rate,x);
                    v[control]=1;
                    Check(noDrive.SequenceEqual(Render(v,rate,x)),"pre-drive bleeds into clean Machine blend");
                }
            }
        }

        static float[] Transition(int[] a,int[] b,int hz)
        {
            const int rate=44100;
            var dsp=new Processor(rate,a,false);
            float[] x=ToneAt(rate,hz),y=new float[x.Length];
            dsp.Process(x,y,x.Length);
            dsp.Change(b,false);
            dsp.Process(x,y,x.Length);
            return y;
        }

        static void HiddenControls()
        {
            var a=Neutral();
            var b=Neutral();
            a[53]=0;
            var flat=Transition(a,b,500);
            a[48]=12; b[17]=12;
            Check(flat.SequenceEqual(Transition(a,b,500)),"inactive EQ leaked during A/B");
            a=Neutral(); b=Neutral();
            a[55]=0; b[54]=2; b[55]=0;
            var dark=Transition(a,b,5000);
            a[55]=100;
            Check(dark.SequenceEqual(Transition(a,b,5000)),"Pedal tweeter leaked during A/B");
        }

        static void Transients(int rate)
        {
            foreach(int hz in new[]{2800,3500,5000,10000})
            {
                double pair=VoiceTests.AttackPower(rate,hz,Tone.VoiceName);
                double stage=10*Math.Log10(VoiceTests.AttackPower(rate,hz,Tone.StageName)/pair);
                double phones=10*Math.Log10(VoiceTests.AttackPower(rate,hz,Tone.MonitorName)/pair);
                Console.WriteLine("STEEL25  {0} Hz rate, first 10 ms at {1} Hz vs Pair, Pedal {2:F2} dB, Phones {3:F2} dB",
                    rate,hz,stage,phones);
                if(hz==10000)Check(phones<stage-5,"cabinet top roll-off");
                else
                {
                    double minimum=hz==3500?3:1;
                    Check(Math.Min(stage,phones)>minimum && Math.Max(stage,phones)<8,"clean attack emphasis at "+hz);
                }
            }
        }

        static void Switching(int rate)
        {
            var v=Neutral();
            var dsp=new Processor(rate,v,false);
            float[] x=new float[64],y=new float[64];
            double previous=0;
            for(int block=0;block<300;block++)
            {
                if(block%25==0)
                {
                    v[53]=1-v[53]; v[54]=(v[54]+1)%3; v[55]=v[53]*100;
                    v[21]=100; v[15]=3; v[45]=-3;
                    dsp.Change(v,false);
                }
                for(int i=0;i<x.Length;i++)x[i]=(float)(.08*Math.Sin(2*Math.PI*70*(block*x.Length+i)/rate));
                dsp.Process(x,y,x.Length);
                foreach(float sample in y)
                {
                    Check(Math.Abs(sample)<.35 && Math.Abs(sample-previous)<360.0/rate,"output switch continuity");
                    previous=sample;
                }
            }
        }

        static void Settings(string scratch)
        {
            var original=Tone.Factory().Find(t=>t.Name==Tone.EdgeName).Values;
            var old=original.Take(44).ToArray();
            string path=Path.Combine(scratch,"monitor-"+Guid.NewGuid().ToString("N")+".xml");
            string source=path+".previous";
            string xml="<clank version='2.4' language='ru' preset='"+Tone.MonitorName+"'><tone name='"+
                Tone.MonitorName+"'>"+string.Join(",",old)+"</tone></clank>";
            try
            {
                File.WriteAllText(source,xml);
                var p=Preferences.LoadCurrent(path,source);
                Check(p.Russian && p.Preset==Tone.MonitorName+" (1)" &&
                    p.Tones.Find(t=>t.Name==p.Preset).Values.SequenceEqual(original),"2.4 name collision and defaults");
                var x=ToneAt(44100,2500);
                Check(Render(old,44100,x).SequenceEqual(Render(original,44100,x)),"2.4 raw value compatibility");
                var custom=new Tone("custom output",p.Tones.Find(t=>t.Name==Tone.MonitorName).Values);
                int[] v=custom.Values;
                v[44]=-5;v[52]=11;v[55]=17;v[56]=1;v[57]=-1;
                p.AddTone(custom);
                p.Preset=custom.Name;
                p.Save(path);
                var saved=Preferences.LoadCurrent(path,source);
                Check(saved.Preset==custom.Name && saved.Tones.Find(t=>t.Name==custom.Name).Values.SequenceEqual(v)
                    && File.ReadAllText(source)==xml,"2.5 round trip and source preservation");
            }
            finally { File.Delete(path); File.Delete(source); }
        }

        // Port check for the 65 and 125 Hz bands. Near DC the rounded biquad
        // coefficients lose precision. Keep the two integrators from OutputStage
        // instead, with four fixed coefficients and no per-sample control math.
        struct LowBell
        {
            readonly float a1,a2,a3,gain;
            float s1,s2;

            public LowBell(int rate,int hz,int db)
            {
                double g=Math.Tan(Math.PI*hz/rate),a=Math.Pow(10,db/40.0),k=1/(1.4*a);
                double n=1/(1+g*(g+k));
                a1=(float)n; a2=(float)(n*g); a3=(float)(n*g*g);
                gain=(float)((a*a-1)*k);
                s1=s2=0;
            }

            public float Tick(float x)
            {
                float v=x-s2,band=a1*s1+a2*v,low=s2+a2*s1+a3*v;
                s1=2*band-s1;
                s2=2*low-s2;
                return x+gain*band;
            }
        }

        // Check only the fixed output section here, without firmware.
        static void FixedOutput(int rate,int[] v,float[] x,bool useLowBells)
        {
            bool phones=v[54]==2;
            bool lowPass=v[43]<Tone.Dials[43].Max;
            var reference=new OutputStage(rate);
            reference.Tune(Array.ConvertAll(v,n=>(double)n),0,lowPass?1:0);
            var cabinet=new MonitorCabinet(rate);
            var filters=new MonitorCabinet.Filter[2+Tone.Eq9Hz.Length+1];
            var bass=new LowBell[3];
            int k=0,bands=0;
            if(v[39]!=0)filters[k++]=new MonitorCabinet.Filter(rate,v[38],1,v[39]);
            if(v[41]!=0)filters[k++]=new MonitorCabinet.Filter(rate,v[40],1,v[41]);
            int midCount=k;
            for(int i=0;i<Tone.Eq9Hz.Length;i++)
            {
                int db=v[44+i],hz=Tone.Eq9Hz[i];
                if(db==0)continue;
                if(useLowBells && hz<=125)bass[bands++]=new LowBell(rate,hz,db);
                else filters[k++]=new MonitorCabinet.Filter(rate,hz,1.4,db);
            }
            if(lowPass)filters[k++]=new MonitorCabinet.Filter(rate,v[43],Math.Sqrt(.5),0,true);
            double error=0,energy=0;
            foreach(float sample in x)
            {
                float y=sample;
                if(phones)
                {
                    float tweeter;
                    y=cabinet.Tick(sample,out tweeter)+v[55]*.01f*tweeter;
                }
                for(int i=0;i<midCount;i++)y=filters[i].Tick(y);
                for(int i=0;i<bands;i++)y=bass[i].Tick(y);
                for(int i=midCount;i<k;i++)y=filters[i].Tick(y);
                double target=reference.Tick(sample,phones?1:0,phones?v[55]*.01:0);
                energy+=target*target;
                error+=(y-target)*(y-target);
            }
            double residual=10*Math.Log10(error/energy);
            Console.WriteLine("MONITOR  {0} biquads, {1} low bells, phones {2}, float residual {3:F2} dB",k,bands,phones,residual);
            Check(energy>0 && residual< -60,"single-precision output filters");
        }

        static void MonoBlocks()
        {
            const int rate=44100,frames=64;
            var x=new float[frames*320];
            var dropA=new float[x.Length];
            var noise=new Random(25);
            for(int i=0;i<x.Length;i++)
            {
                x[i]=(float)(.09*Math.Sin(2*Math.PI*31*i/rate)+.05*Math.Sin(2*Math.PI*65*i/rate)
                    +.04*(noise.NextDouble()-.5)*Math.Exp(-(i%4000)/600.0));
                double phase=2*Math.PI*27.5*i/rate;
                dropA[i]=(float)(.21*Math.Sin(phase)+.08*Math.Sin(2*phase)
                    +(.05*Math.Sin(12*phase)+.02*Math.Sin(145*phase))*Math.Exp(-(i%4000)/600.0));
            }
            var factory=Tone.Factory();
            var pedal=factory.Find(t=>t.Name==Tone.StageName).Values;
            var phones=factory.Find(t=>t.Name==Tone.MonitorName).Values;
            Check(pedal[54]==1 && phones[54]==2 && pedal[6]==0 && pedal[53]==1 &&
                !pedal.Where((n,i)=>i!=54 && n!=phones[i]).Any(),"only the speaker differs");
            foreach(string name in new[]{Tone.StageName,Tone.MonitorName,Tone.PunchDIName,Tone.PunchCleanName,Tone.BrokenMidName})
            {
                var v=factory.Find(t=>t.Name==name).Values;
                bool drop=v[25]==5;
                var signal=drop?dropA:x;
                FixedOutput(rate,v,signal,drop);
                var once=new float[signal.Length];
                new Processor(rate,v,false).Process(signal,once,signal.Length);
                var dsp=new Processor(rate,v,false);
                var input=new float[frames];
                var output=new float[frames];
                for(int offset=0;offset<signal.Length;offset+=frames)
                {
                    Array.Copy(signal,offset,input,0,frames);
                    dsp.Process(input,output,frames);
                    for(int i=0;i<frames;i++)Check(output[i]==once[offset+i] && Math.Abs(output[i])<.89,"mono block continuity");
                }
                Check(dsp.OutputPeak>.001 && dsp.Reduction==0 && !dsp.Clip,"mono level");
            }
        }

        public static void Run(string scratch)
        {
            Settings(scratch);
            MonoBlocks();
            HiddenControls();
            foreach(int rate in new[]{32000,44100,48000,96000,192000})Switching(rate);
            foreach(int rate in new[]{44100,48000}){Transients(rate);Voicing(rate);GraphicEq(rate);Cabinets(rate);}
            Console.WriteLine("PASS  Nine-band EQ and cabinet selection");
        }
    }
}
