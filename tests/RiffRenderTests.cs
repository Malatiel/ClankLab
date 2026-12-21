using System;
using System.Linq;

namespace ClankLab
{
    internal static class RiffRenderTests
    {
        static void Check(bool ok,string detail)
        {
            if(!ok)throw new InvalidOperationException("Riff render: "+detail);
        }

        static void Reject(Action operation)
        {
            try { operation(); }
            catch(ArgumentException) { return; }
            throw new InvalidOperationException("Invalid render input accepted");
        }

        static void CompareWithMonitor(int rate,int[] values,int delay,int length)
        {
            // Padded capture buffers may contain older audio after this take.
            var input=new float[length+64];
            input[0]=.23f;
            input[length-1]=-.18f;
            for(int i=length;i<input.Length;i++)input[i]=.9f;
            var original=(float[])input.Clone();
            int lead=rate/20;
            var live=new float[lead+length+delay];
            Array.Copy(input,0,live,lead,length);
            var reference=new float[live.Length];
            new Processor(rate,values,false).Process(live,reference,live.Length);

            var result=RiffRender.Process(input,length,rate,values);
            Check(input.SequenceEqual(original),"DI changed");
            Check(result.Length==length && result.Any(x=>x!=0),"lost take or final sample");
            Check(result.SequenceEqual(reference.Skip(lead+delay)),"monitor alignment or startup fade");
            Check(result.SequenceEqual(RiffRender.Process(input,length,rate,values)),"non-repeatable render");
        }

        static void Levels()
        {
            var dry=new[]{.7f,-.7f,.7f,-.7f};
            var soft=new[]{.04f,0,0,0};
            var loud=new[]{1f,1f,-1f,-1f};
            var noise=new[]{.00001f,0,0,0};
            var silent=new float[4];
            var tracks=new[]{dry,soft,loud,noise,silent};
            RiffRender.Match(tracks);
            double energy=dry.Sum(x=>(double)x*x);
            Check(energy>0 && tracks.Take(3).All(t=>Math.Abs(t.Sum(x=>(double)x*x)-energy)<1e-6),"equal RMS");
            Check(soft[0]>.89 && soft[0]<.892 && soft.Skip(1).All(x=>x==0),"shared peak headroom");
            Check(silent.All(x=>x==0) && noise[0]==.00001f,"boosted silence or noise floor");
            var quiet=new[]{.001f};
            RiffRender.Match(new[]{new[]{.5f},quiet});
            Check(quiet[0]>.03 && quiet[0]<=.032f,"unbounded gain");
            Reject(()=>RiffRender.Match(new[]{dry,new[]{float.NaN,0,0,0}}));
            Reject(()=>RiffRender.Match(new[]{dry,quiet}));
            Reject(()=>RiffRender.Match(new[]{dry,dry}));
        }

        internal static void Run()
        {
            foreach(var tone in Tone.Factory())
                CompareWithMonitor(48000,tone.Values,tone.Name==Tone.MachineName?11:0,257);
            var custom=Tone.Factory().Find(t=>t.Name==Tone.MachineName).Values;
            CompareWithMonitor(44100,custom,10,1);
            CompareWithMonitor(192000,custom,41,97);
            Check(new Processor(48000,custom,true).FixedDelaySamples==0,"bypass adds a delay");
            custom[9]=0;
            custom[11]=0;
            CompareWithMonitor(48000,custom,0,9);
            Reject(()=>RiffRender.Process(new float[1],2,48000,custom));
            Reject(()=>RiffRender.Process(new float[1],0,48000,custom));
            Levels();
            Console.WriteLine("PASS  Offline preset renders, DI isolation, first attack, delay, RMS and peak headroom");
        }
    }
}
