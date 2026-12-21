using System;
using System.IO;
using System.Linq;

namespace ClankLab
{
    internal static class ShapeTests
    {
        static void Check(bool success,string detail)
        {
            if(!success)throw new InvalidOperationException("Shape: "+detail);
        }

        static int[] Neutral()
        {
            var v=new Tone("neutral",0,2500,0,30,0,0,0,0,0,100,-85,0).Values;
            v[22]=1;
            return v;
        }

        static float[] Sine(int rate,int hz,double level)
        {
            float[] x=new float[rate/2];
            for(int i=0;i<x.Length;i++)x[i]=(float)(level*Math.Sin(2*Math.PI*hz*i/rate));
            return x;
        }

        static double Gain(int[] v,int rate,int hz)
        {
            float[] x=Sine(rate,hz,.01);
            float[] y=RiffRender.Process(x,x.Length,rate,v);
            double a=0,b=0;
            for(int i=rate*3/10;i<x.Length;i++){a+=x[i]*x[i];b+=y[i]*y[i];}
            return 10*Math.Log10(b/a);
        }

        static double Change(int[] v,int rate,int hz)
        {
            // Both paths retain the existing 21 Hz rumble filter in Steel.
            return Gain(v,rate,hz)-Gain(Neutral(),rate,hz);
        }

        static void Filters(int rate)
        {
            int[] v=Neutral();
            v[38]=250; v[39]=-5;
            Check(Math.Abs(Gain(v,rate,250)+5)<.02,"lower mid centre");
            v[39]=0; v[40]=750; v[41]=4;
            Check(Math.Abs(Gain(v,rate,750)-4)<.02,"upper mid centre");
            v[40]=1750;
            Check(Math.Abs(Gain(v,rate,1750)-4)<.02 && Gain(v,rate,750)<1,"swept centre");
            v[41]=0; v[42]=40; v[43]=6000;
            Check(Math.Abs(Change(v,rate,40)+3.01)<.03 && Math.Abs(Change(v,rate,6000)+3.01)<.03,"cutoff frequencies");
            Check(Change(v,rate,10)<-23 && Change(v,rate,12000)<-11 && Math.Abs(Change(v,rate,500))<.04,"filter skirts");
            v[22]=0; v[39]=7; v[41]=-8;
            Check(Math.Abs(Gain(v,rate,250))<.001,"EQ off bypasses both mids and cuts");
        }

        static void Compression(int rate)
        {
            var x=Sine(rate,750,.25);
            var v=Neutral();
            v[22]=0; v[36]=-28;
            var dry=RiffRender.Process(x,x.Length,rate,v);
            v[37]=100;
            var wet=RiffRender.Process(x,x.Length,rate,v);
            v[37]=50;
            var half=RiffRender.Process(x,x.Length,rate,v);
            for(int i=0;i<x.Length;i++)
                Check(Math.Abs(half[i]-(dry[i]+wet[i])*.5)<1e-6,"parallel compression alignment");
            Check(wet.Skip(rate/4).Max()<.12 && wet.Take(rate/500).Max()>.21,"compression preserves the initial pick");
            v[36]=-6;
            Check(dry.SequenceEqual(RiffRender.Process(x,x.Length,rate,v)),"below threshold unity");
            v[36]=-30; v[9]=0; v[22]=1; v[39]=9; v[42]=100; v[43]=3100;
            Check(x.SequenceEqual(RiffRender.Process(x,x.Length,rate,v)),"zero mix dry identity");
        }

        static void Presets(string scratch)
        {
            var factory=Tone.Factory();
            var original=factory.Find(t=>t.Name==Tone.PairIIName).Values;
            var old=original.Take(36).ToArray();
            var x=Sine(48000,180,.11);
            var y=RiffRender.Process(x,x.Length,48000,old);
            Check(y.SequenceEqual(RiffRender.Process(x,x.Length,48000,original)),"2.3 render identity");
            var punch=factory.Find(t=>t.Name==Tone.PunchName).Values;
            var edge=factory.Find(t=>t.Name==Tone.EdgeName).Values;
            foreach(var tone in new[]{punch,edge})
            {
                Check(tone[6]==0 && tone[31]==0 && tone[37]>0 && tone[22]==1 && tone[21]==0,"clean factory voicing");
                var reference=(int[])tone.Clone();
                reference[37]=0; reference[39]=reference[41]=0; reference[43]=15000;
                Check(Math.Abs(Gain(tone,48000,31)-Gain(reference,48000,31))<.2,"low B retained");
            }
            double mid=Gain(edge,48000,1500)-Gain(punch,48000,1500);
            double air=Gain(edge,48000,10000)-Gain(punch,48000,10000);
            Console.WriteLine("SHAPE  Mid Edge vs Clean Punch, held 1500 Hz {0:F2} dB, 10 kHz {1:F2} dB",mid,air);
            Check(mid>2 && air< -3,"new voicings clearly separate mids from treble");
            foreach(string name in new[]{Tone.PunchName,Tone.EdgeName})
            {
                foreach(int hz in new[]{750,1500,2800,5000})
                {
                    double gain=10*Math.Log10(VoiceTests.AttackPower(48000,hz,name)/
                        VoiceTests.AttackPower(48000,hz,Tone.VoiceName));
                    Console.WriteLine("SHAPE  {0} vs Pair, first 10 ms at {1} Hz {2:F2} dB",name,hz,gain);
                    Check(Math.Abs(gain)<12,"excessive change in attack");
                    if(name==Tone.EdgeName && hz==2800)Check(gain>0,"Mid Edge retains clank vs Pair");
                    if(name==Tone.EdgeName && hz==5000)Check(gain> -1.5,"Mid Edge retains pick transient vs Pair");
                }
            }
            string path=Path.Combine(scratch,"shape-"+Guid.NewGuid().ToString("N")+".xml");
            string source=path+".previous";
            string xml="<clank version='2.3' preset='"+Tone.PunchName+"' language='ru'><tone name='"+
                Tone.PunchName+"'>"+string.Join(",",old)+"</tone></clank>";
            try
            {
                File.WriteAllText(source,xml);
                var prefs=Preferences.LoadCurrent(path,source);
                Check(prefs.Russian && prefs.Preset==Tone.PunchName+" (1)" &&
                    prefs.Tones.Find(t=>t.Name==prefs.Preset).Values.SequenceEqual(original),"2.3 migration with name collision");
                prefs.AddTone(new Tone("custom",edge));
                prefs.Save(path);
                Check(Preferences.Load(path).Tones.Find(t=>t.Name=="custom").Values.SequenceEqual(edge) &&
                    File.ReadAllText(source)==xml,"roundtrip preserves all controls and old file");
            }
            finally { File.Delete(path); File.Delete(source); }
        }

        static void Switching(int rate)
        {
            int[] v=Neutral();
            var dsp=new Processor(rate,v,false);
            float[] x=new float[128],y=new float[x.Length];
            double previous=0;
            for(int block=0;block<160;block++)
            {
                if(block%12==0)
                {
                    bool up=block%24==0;
                    for(int i=36;i<44;i++)v[i]=up ? Tone.Dials[i].Max : Tone.Dials[i].Min;
                    v[22]=block%36==0?0:1;
                    dsp.Change(v,false);
                }
                for(int n=0;n<x.Length;n++)x[n]=(float)(.08*Math.Sin(2*Math.PI*70*(block*x.Length+n)/rate));
                dsp.Process(x,y,x.Length);
                foreach(float sample in y)
                {
                    Check(Math.Abs(sample)<.35 && Math.Abs(sample-previous)<360.0/rate,"live change discontinuity");
                    previous=sample;
                }
            }
        }

        public static void Run(string scratch)
        {
            Check(Tone.Dials.Length==58 && Tone.ValidLength(36) && Tone.ValidLength(44) && !Tone.ValidLength(43) && !Tone.ValidLength(57),"2.5 controls and legacy width");
            foreach(int rate in new[]{32000,44100,48000,96000,192000}){Filters(rate);Switching(rate);}
            foreach(int rate in new[]{44100,48000})Compression(rate);
            Presets(scratch);
            Console.WriteLine("PASS  Shape filters, parallel compression, low B and 2.3 preset compatibility");
        }
    }
}
