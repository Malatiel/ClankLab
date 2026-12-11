using System;

namespace ClankLab
{
    internal static class VoiceTests
    {
        static void Check(bool ok,string why)
        {
            if(!ok) throw new InvalidOperationException("Voice: "+why);
        }

        static double Response(int rate,double hz,double mix,double character,double booster)
        {
            var v=new Voice();
            v.Init(rate); v.Tune(1500,3);
            double transit=Voice.Transit(37,2),xx=0,yy=0;
            for(int i=0;i<rate/2;++i)
            {
                double x=Math.Sin(2*Math.PI*hz*i/rate);
                double y=v.Tick(x,transit,mix,character,booster);
                if(i>=rate/4) { xx+=x*x; yy+=y*y; }
            }
            return 10*Math.Log10(yy/xx);
        }

        static void Geometry(int rate)
        {
            double d=Voice.Transit(37,1)*rate;
            Check(Math.Abs(d/rate-.037/(2*36.25*.0254*41.203445))<1e-10,"travel time for E");
            Check(Voice.Transit(65,0)*rate<255 && Voice.Transit(25,4)*rate>1,"ring buffer bounds");
            var v=new Voice();
            v.Init(rate); v.Tune(1500,3);
            for(int i=0;i<rate/4;++i)
            {
                double y=v.Tick(i==0?1:0,d/rate,1,0,0);
                double expected=i==0?.7:.3*Math.Max(0,1-Math.Abs(d-i));
                Check(Math.Abs(y-expected)<1e-10,"unexpected signal outside the direct and delayed taps");
            }
            double min=Response(rate,.5/Voice.Transit(37,2),1,0,0);
            Check(min> -8.1 && min< -7.7,"comb depth at first minimum");
            Check(Math.Abs(Response(rate,1500,0,0,1)-3)<.03,"mid bell center");
            double bass=Response(rate,60,.6,.7,1),lowMid=Response(rate,320,.6,.7,1);
            double high=Response(rate,6000,.6,.7,1);
            Console.WriteLine("VOICE {0} Hz, 60 / 320 / 6000 Hz changes {1:F2} / {2:F2} / {3:F2} dB",rate,bass,lowMid,high);
            Check(Math.Abs(bass)<.6 && lowMid< -3 && high>1,"factory response");
        }

        static void Reference(bool model)
        {
            var settings=Tone.Factory().Find(t=>t.Name==(model ? Tone.VoiceName : Tone.StudioName)).Values;
            var desktop=new Processor(48000,settings,false);
            var pedal=new FixedVoice();
            pedal.Init(model);
            var rng=new Random(71);
            var input=new float[48]; var output=new float[48];
            double worst=0;
            for(int block=0;block<2000;++block)
            {
                bool bypass=block>=500 && block<850;
                if(block==500 || block==850) desktop.Change(settings,bypass);
                for(int i=0;i<48;++i)
                    input[i]=block%100<45?(float)((rng.NextDouble()-.5)*.8):0;
                if(block==30) { input[1]=float.NaN; input[3]=float.PositiveInfinity; input[4]=-11; }
                if(block==1330) input[8]=8;
                desktop.Process(input,output,48);
                for(int i=0;i<48;++i)
                    worst=Math.Max(worst,Math.Abs(pedal.Tick(input[i],bypass)-output[i]));
            }
            Console.WriteLine("FIXED model={0}, 96000 frames, max error {1:E3}",model,worst);
            Check(worst<.000001,"fixed preset mismatch");
        }

        static void Routing(int rate)
        {
            var b=Tone.Factory().Find(t=>t.Name==Tone.VoiceName).Values;
            int[] legacy=new int[23];
            Array.Copy(b,legacy,23);
            var old=new Processor(rate,legacy,false);
            var dry=new Processor(rate,b,true);
            var model=new Processor(rate,b,false);
            b[29]=b[30]=0;
            var off=new Processor(rate,b,false);
            var input=new float[128]; var a=new float[128]; var y=new float[128];
            var rng=new Random(93);
            for(int block=0;block<250;++block)
            {
                for(int i=0;i<input.Length;++i) input[i]=(float)(rng.NextDouble()*.4-.2);
                off.Process(input,y,128); old.Process(input,a,128);
                for(int i=0;i<128;++i) Check(a[i]==y[i],"disabled pair + booster vs 1.8");
                int extreme=block%2;
                b[24]=25+40*extreme; b[25]=4*extreme; b[27]=250+2250*extreme;
                b[28]=24*extreme-12; b[29]=extreme; b[30]=1;
                model.Change(b,false); model.Process(input,y,128);
                foreach(float sample in y) Check(Math.Abs(sample)<=.89126,"automation instability");
            }
            b[9]=0; b[29]=1;
            var zero=new Processor(rate,b,false);
            dry.Process(input,a,128); zero.Process(input,y,128);
            for(int i=0;i<128;++i) Check(a[i]==y[i],"dry blend");
        }

        // Measure the first 10 ms after a weak upper partial appears over a sustained low tone.
        static double AttackPower(int rate,int hz,string name)
        {
            int start=rate/10,n=rate/100;
            var x=new float[start+n]; var y=new float[x.Length];
            for(int i=0;i<x.Length;++i)
            {
                x[i]=(float)(.2*Math.Min(1,20.0*i/rate)*Math.Sin(2*Math.PI*100*i/rate));
                if(i>=start) x[i]+=(float)(.006324555*Math.Min(1,500.0*(i-start)/rate)*Math.Sin(2*Math.PI*hz*(i-start)/rate));
            }
            var p=new Processor(rate,Tone.Factory().Find(t=>t.Name==name).Values,false);
            p.Process(x,y,x.Length);
            Check(p.Reduction==0,"limiter changed attack measurement");
            double re=0,im=0;
            for(int j=0;j<n;++j)
            {
                double v=y[start+j]*(1-Math.Cos(2*Math.PI*j/n)),phase=2*Math.PI*hz*j/rate;
                re+=v*Math.Cos(phase); im-=v*Math.Sin(phase);
            }
            return re*re+im*im;
        }

        public static void Run()
        {
            foreach(int rate in new[]{32000,44100,48000,96000,192000}) { Geometry(rate); Routing(rate); }
            Reference(false); Reference(true);
            var b=Tone.Factory().Find(t=>t.Name==Tone.VoiceName).Values;
            double d=Voice.Transit(b[24],b[25]);
            foreach(int hz in new[]{2800,5000})
                Check(Math.Cos(2*Math.PI*hz*d)>.5,"pair phase opposes attack at "+hz);
            foreach(int rate in new[]{44100,48000})
            foreach(int hz in new[]{2800,4000,5000,5500})
            {
                double delta=10*Math.Log10(AttackPower(rate,hz,Tone.VoiceName)/AttackPower(rate,hz,Tone.StudioName));
                Console.WriteLine("VOICE attack {0} Hz, B/A at {1} Hz = {2:F2} dB",rate,hz,delta);
                Check(delta<4 && delta>(hz==4000?-3:1),"attack balance at "+hz);
            }
            Console.WriteLine("PASS  Pickup geometry, clean booster, bypass, fixed presets and first 10 ms of attack");
        }
    }
}
