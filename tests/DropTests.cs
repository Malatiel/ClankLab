using System;
using System.IO;
using System.Linq;

namespace ClankLab
{
    internal static class DropTests
    {
        static readonly string[] Names={Tone.PunchDIName,Tone.PunchCleanName,Tone.BrokenMidName};

        static void Check(bool success,string detail)
        {
            if(!success)throw new InvalidOperationException("Drop A: "+detail);
        }

        static void Geometry()
        {
            double delay=Voice.Transit(37,5);
            Check(Math.Abs(delay-.037/(2*37*.0254*27.5))<1e-10,"low A0 transit time");
            Check(Voice.Transit(65,5)*192000<255,"fractional delay buffer");
            Check(Tone.Dials[25].Format(2)=="A" && Tone.Dials[25].Format(5)=="A0" &&
                Math.Abs(Voice.Transit(37,2)-.037/(2*35.5*.0254*55))<1e-10,"standard A remains distinct");
        }

        // The current V20 port writes before reading. For A0 at 37 mm the
        // far tap is 32 samples old. A 32-entry ring would overwrite it.
        static void PickupRing(int mm)
        {
            const int rate=44100;
            double delay=Voice.Transit(mm,5);
            int near=(int)(delay*rate);
            float fraction=(float)(delay*rate-near);
            var history=new float[64];
            Check(near+1<history.Length && (mm!=37 || near==31),"V20 tap range");
            var voice=new Voice();
            voice.Init(rate);
            voice.Tune(1500,1);
            var random=new Random(26);
            double worst=0;
            for(int i=0;i<4096;i++)
            {
                int cursor=i & 63;
                float x=(float)(random.NextDouble()-.5);
                history[cursor]=x;
                float a=history[(cursor-near)&63],b=history[(cursor-near-1)&63];
                float pair=x+.135f*(a+fraction*(b-a)-x);
                worst=Math.Max(worst,Math.Abs(pair-voice.Tick(x,delay,.45,0,0)));
            }
            Check(worst<1e-7,"V20 single-precision pickup delay");
        }

        static void Migration(string dir)
        {
            string path=Path.Combine(dir,"drop-"+Guid.NewGuid().ToString("N")+".xml");
            string old=path+".previous";
            var steel=Tone.Factory().Find(t=>t.Name==Tone.StageName).Values;
            string xml="<clank version='2.5' preset='"+Tone.PunchDIName+"' language='ru'>"+
                string.Concat(Names.Select(name=>"<tone name='"+name+"'>"+string.Join(",",steel)+"</tone>"))+
                "<tone name='"+Tone.PunchDIName+" (1)'>"+string.Join(",",steel)+"</tone></clank>";
            try
            {
                File.WriteAllText(old,xml);
                var p=Preferences.LoadCurrent(path,old);
                Check(p.Russian && p.Preset==Tone.PunchDIName+" (2)" && p.Tones.Count==p.FactoryCount+4,
                    "2.5 selection and collisions");
                foreach(string name in Names)
                {
                    string suffix=name==Tone.PunchDIName?" (2)":" (1)";
                    Check(p.Tones.Find(t=>t.Name==name+suffix).Values.SequenceEqual(steel),"preserve "+name);
                }
                p.AddTone(new Tone("custom drop",p.Tones.Find(t=>t.Name==Tone.PunchCleanName).Values));
                p.Preset="custom drop";
                p.Save(path);
                var saved=Preferences.LoadCurrent(path,old);
                Check(saved.Preset==p.Preset && saved.Tones.Find(t=>t.Name==p.Preset).Values[25]==5 &&
                    File.ReadAllText(old)==xml,"A0 round trip and old file preservation");
            }
            finally { File.Delete(path); File.Delete(old); }
        }

        static double Level(int[] v,int rate,double hz)
        {
            // 400 ms is exactly 11 cycles of low A. Measure only after settling.
            int n=rate*2/5;
            var x=new float[n+rate/5];
            for(int i=0;i<x.Length;i++)x[i]=(float)(.025*Math.Sin(2*Math.PI*hz*i/rate));
            var y=RiffRender.Process(x,x.Length,rate,v);
            double re=0,im=0;
            for(int i=x.Length-n;i<x.Length;i++)
            {
                double phase=2*Math.PI*hz*i/rate;
                re+=y[i]*Math.Cos(phase);
                im+=y[i]*Math.Sin(phase);
            }
            return 20*Math.Log10(2*Math.Sqrt(re*re+im*im)/(n*.025))-v[11];
        }

        static double Third(int[] v,int rate)
        {
            // A steady 330 Hz partial puts H3 close to the 1 kHz emphasis.
            int n=rate/10;
            var x=new float[5*n];
            for(int i=0;i<x.Length;i++)x[i]=(float)(.1*Math.Sin(2*Math.PI*330*i/rate));
            var y=RiffRender.Process(x,x.Length,rate,v);
            double f=0,g=0,h=0,k=0;
            for(int i=4*n;i<5*n;i++)
            {
                double w=2*Math.PI*330*i/rate;
                f+=y[i]*Math.Sin(w); g+=y[i]*Math.Cos(w);
                h+=y[i]*Math.Sin(3*w); k+=y[i]*Math.Cos(3*w);
            }
            return 10*Math.Log10((h*h+k*k+1e-25)/(f*f+g*g));
        }

        static void Compare(int rate)
        {
            var factory=Tone.Factory();
            var di=factory.Find(t=>t.Name==Tone.PunchDIName).Values;
            var punch=factory.Find(t=>t.Name==Tone.PunchCleanName).Values;
            var broken=factory.Find(t=>t.Name==Tone.BrokenMidName).Values;
            Check(di[6]==0 && punch[6]>0 && broken[6]>punch[6] && broken[57]==1,"drive order and Grunt");
            Check(!di.Where((value,i)=>i!=6 && value!=punch[i]).Any(),"Punch DI isolates drive");
            double dry=Third(di,rate),light=Third(punch,rate),strong=Third(broken,rate);
            Console.WriteLine("DROP26 {0} Hz, 330 Hz third harmonic relative to fundamental: {1:F1}, {2:F1}, {3:F1} dB",
                rate,dry,light,strong);
            Check(dry< -80 && light> -32 && light< -20 && strong>light+8 && strong< -8,"distinct saturation levels");
            foreach(string name in Names)
            {
                double relative=10*Math.Log10(VoiceTests.AttackPower(rate,4000,name)/VoiceTests.AttackPower(rate,4000,Tone.VoiceName));
                Console.WriteLine("DROP26 {0} {1} Hz, first 10 ms at 4 kHz vs Pair {2:F2} dB",name,rate,relative);
                Check(relative> -3 && relative<4,"retain the string transient at 4 kHz");
            }
        }

        static void Response(int rate)
        {
            var factory=Tone.Factory();
            foreach(string name in Names)
            {
                var tone=factory.Find(t=>t.Name==name);
                Check(tone!=null,"missing "+name);
                var v=tone.Values;
                Check(v[23]==45 && v[24]==37 && v[25]==5 && v[29]==1 && v[14]==1 && v[31]==0 &&
                    v[22]==1 && v[53]==1 && v[54]==1 && v[42]==15 && v[43]==5000 && v[9]==100,
                    "fixed pedal route for "+name);
                double a=Level(v,rate,27.5),octave=Level(v,rate,55);
                double mud=Level(v,rate,250),bite=Level(v,rate,1000),top=Level(v,rate,5000);
                Console.WriteLine("DROP26 {0} {1} Hz, 27.5 / 55 / 250 / 1000 / 5000 Hz: {2:F2} {3:F2} {4:F2} {5:F2} {6:F2} dB",
                    name,rate,a,octave,mud,bite,top);
                Check(Math.Abs(a)<2 && octave> -1 && octave<5,"fundamental and first overtone");
                Check(mud< -4 && bite>mud+9 && top<bite,"midrange focus");
            }
        }

        public static void Run(string dir)
        {
            Geometry();
            Migration(dir);
            foreach(int rate in new[]{44100,48000}){Response(rate);Compare(rate);}
            foreach(int mm in new[]{25,37,65})PickupRing(mm);
            Console.WriteLine("PASS  Drop A pickup, pedal voicings and 2.5 migration");
        }
    }
}
