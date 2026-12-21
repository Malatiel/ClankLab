using System;

namespace ClankLab
{
    internal static class RiffTransportTests
    {
        static void Check(bool ok,string label)
        {
            if(!ok)throw new InvalidOperationException("DI: "+label);
        }

        public static void Run()
        {
            const int rate=48000;
            var pair=Tone.Factory().Find(t=>t.Name==Tone.VoiceName).Values;
            var monitor=new Processor(rate,pair,false);
            var expected=new Processor(rate,pair,false);
            var stream=new RiffTransport(rate,monitor);
            var input=new float[127];
            var output=new float[127];
            var reference=new float[127];
            var original=new float[127*24];
            var random=new Random(61);
            Check(!stream.Recording && !stream.Playing && stream.Stop()==null,"starts live");
            stream.Record();
            for(int j=0;j<24;j++)
            {
                for(int i=0;i<input.Length;i++)input[i]=(float)(random.NextDouble()*.65-.32);
                if(j==6)input[7]=1;
                Array.Copy(input,0,original,127*j,127);
                expected.Process(input,reference,127);
                stream.Process(input,output,127);
                for(int i=0;i<127;i++)
                    Check(output[i]==reference[i],"Pair + Booster monitoring must be sample identical");
            }
            var take=stream.Stop();
            Check(take!=null && take.Length==original.Length && take.Rate==rate && take.Clipped,"length and clip");
            for(int i=0;i<take.Length;i++)Check(take.Samples[i]==original[i],"unprocessed DI");
            Check(!stream.Recording && stream.Stop()==null,"stop preserves only one capture");
            var loop=new RiffTransport(rate,new Processor(rate,pair,false));
            var other=new RiffTransport(rate,new Processor(rate,pair,false));
            loop.Play(take,43,2623);
            other.Play(take,43,2623);
            var silence=new float[127];
            bool audible=false;
            for(int j=0;j<50;j++)
            {
                loop.Process(input,output,127);
                other.Process(silence,reference,127);
                for(int i=0;i<127;i++)
                {
                    Check(output[i]==reference[i],"live input excluded during loop");
                    if(Math.Abs(output[i])>.0001)audible=true;
                }
            }
            Check(audible && loop.Playing && loop.Position==43+50*127%2580,"loop length across partial blocks");
            float previous=output[126];
            Check(loop.Stop()==null && !loop.Playing,"stop playback");
            loop.Process(input,output,input.Length);
            Check(output[0]==previous,"switch to live without a step");
            for(int i=0;i<take.Length;i++)Check(take.Samples[i]==original[i],"playback never rewrites DI");
            bool rejected=false;
            try { new RiffTransport(44100,monitor).Play(take,0,take.Length); }
            catch(ArgumentException) { rejected=true; }
            Check(rejected,"rate mismatch");
            rejected=false;
            try {loop.Play(take,30,30);}catch(ArgumentOutOfRangeException){rejected=true;}
            Check(rejected,"invalid selection");
            stream.Record();
            Check(stream.Stop()==null,"empty take");
            stream.Record();
            input[0]=float.NaN;
            stream.Process(input,output,3);
            var shortTake=stream.Stop();
            Check(shortTake.Length==3 && shortTake.Samples[0]==0,"partial blocks and invalid driver samples");
            rejected=false;
            try {stream.Play(shortTake,0,3);}catch(ArgumentOutOfRangeException){rejected=true;}
            Check(rejected,"refuse to loop an isolated sample");
            stream.Record();
            var large=new float[4051];
            var wet=new float[large.Length];
            int limit=rate*60;
            for(int offset=0;offset<limit+large.Length;offset+=large.Length)
            {
                if(offset<=limit-1 && offset+large.Length>limit-1)large[limit-1-offset]=.75f;
                stream.Process(large,wet,large.Length);
            }
            Check(stream.Position==limit,"stop writing on the exact sample limit");
            var full=stream.Stop();
            Check(full.Length==limit && full.Samples[limit-1]==.75f,"last partial block at 60 seconds");
            Console.WriteLine("PASS  Dry capture, live Pair + Booster, exact samples, clip detection, isolated loop, rate and region checks");
        }
    }
}
