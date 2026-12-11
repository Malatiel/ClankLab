using System;
using System.Diagnostics;

namespace ClankLab
{
    internal static class NamComparisonTests
    {
        static void Check(bool ok,string message)
        {
            if(!ok) throw new InvalidOperationException("NAM comparison: "+message);
        }

        public static void CheckRates()
        {
            foreach(int hz in new[]{32000,44100,48000,88200,96000,192000})
            {
                int calls=0;
                var clock=new NamRateAdapter(hz,delegate(float x){++calls;return x;});
                double inputPower=0,outputPower=0;
                for(int i=0;i<hz/5;++i)
                {
                    float x=(float)(.1*Math.Sin(2*Math.PI*5000*i/hz));
                    float y=clock.Process(x);
                    if(hz==48000)Check(x==y,"48 kHz must be transparent");
                    if(i>=hz/10){inputPower+=x*x;outputPower+=y*y;}
                }
                Check(calls==9600,"48 kHz model clock at "+hz);
                Check(Math.Abs(10*Math.Log10(outputPower/inputPower))<.16,"5 kHz attack level at "+hz);
            }
            var down=new NamRateAdapter(96000,delegate(float x){return x;});
            double stopPower=0;
            for(int i=0;i<9600;++i)
            {
                float y=down.Process((float)Math.Sin(2*Math.PI*36000*i/96000));
                if(i>=4800) stopPower+=y*y;
            }
            Check(stopPower/4800<1e-6,"out-of-band input before model");
        }

        public static NamModel SyntheticModel()
        {
            var weights=new float[NamWaveNet.WeightCount];
            // Condition the first layer directly from the input, then read
            // its activation at the output. This fixture has no external data.
            weights[3+9*6+3]=1;
            weights[weights.Length-50+15]=1;
            weights[weights.Length-1]=1;
            return new NamModel("Synthetic pickup fixture",weights);
        }

        public static void CheckMatch(NamModel model)
        {
            foreach(double target in new[]{-20.0,-6.0,9.0,22.0})
            {
                var match=new NamComparison(model,48000);
                double rawB=.01*Math.Pow(10,-target/10);
                double db;
                for(int block=0;block<500;++block)match.Measure(128,0,.01*128,rawB*128);
                Check(!match.Match(out db),"silence must not set the match");
                for(int block=0;block<200;++block)match.Measure(128,.01*128,.01*128,rawB*128);
                Check(match.TrimDb==0,"measuring must not change playback level by itself");
                Check(match.Match(out db),"valid phrase must enable matching");
                double bounded=Math.Max(-12,Math.Min(12,target));
                Check(Math.Abs(db-bounded)<.001,"match direction and bounds");
                double applied=0;
                for(int i=0;i<2000;++i)applied=match.ApplyGain(1,.01);
                Check(Math.Abs(20*Math.Log10(applied)-bounded)<.001,"gain applied to B");
            }
        }

        public static void VerifyModel(NamModel model)
        {
            int[] contour=Tone.Factory().Find(t=>t.Name==Tone.StudioName).Values;
            const int frames=128;
            var input=new float[frames];
            var output=new float[frames];
            var refOutput=new float[frames];
            var plain=new Processor(48000,contour,false);
            var pair=new Processor(48000,contour,false);
            var reference=model.CreateRuntime();
            double trim=Math.Pow(10,contour[11]/20.0),sumError=0,divergence=0;
            pair.SetComparison(model,false);
            double db;
            Check(!pair.TryMatchComparison(out db),"no level match without a signal");
            for(int block=0;block<300;++block)
            {
                if(block==150)pair.SetComparison(model,true);
                for(int i=0;i<frames;++i)
                {
                    int n=block*frames+i;
                    input[i]=(float)(.09*Math.Sin(n*.013)+.031*Math.Sin(n*.512));
                }
                plain.Process(input,refOutput,frames);
                pair.Process(input,output,frames);
                for(int i=0;i<frames;++i)
                {
                    float nam=reference.Process(input[i]);
                    if(block<150)Check(output[i]==refOutput[i],"A reproduces factory Contour");
                    if(block>=230)
                    {
                        sumError+=Math.Abs(output[i]-nam*trim);
                        divergence+=Math.Abs(output[i]-refOutput[i]);
                    }
                    Check(Math.Abs(output[i])<=.89126,"finite, limited output");
                }
            }
            Check(sumError/(70*frames)<2e-6 && divergence/(70*frames)>1e-4,"B is the NAM on direct input, with common monitor gain");
            Check(pair.TryMatchComparison(out db) && Math.Abs(db)<=12.001,"bounded level match on audible input");
            pair.SetComparison(model,false); pair.SetComparison(model,true);
            Check(Math.Abs(pair.ComparisonTrimDb-db)<.001,"match retained when switching A/B");
            pair.Change(contour,true);
            for(int i=0;i<100;++i)pair.Process(input,output,frames);
            Check(Math.Abs(output[41]-input[41]*trim)<1e-6,"bypass uses clean input and same safe output level");
            pair.SetComparison(null,false);
            Check(!pair.TryMatchComparison(out db),"no match outside comparison");
        }

        public static void Benchmark(NamModel model)
        {
            const int rate=48000,frames=128;
            var pair=new Processor(rate,Tone.Factory().Find(t=>t.Name==Tone.StudioName).Values,false);
            pair.SetComparison(model,true);
            var input=new float[frames];
            var output=new float[frames];
            for(int i=0;i<frames;++i)input[i]=(float)(.1*Math.Sin(i*.033)+.01*Math.Sin(i*1.53));
            for(int i=0;i<100;++i)pair.Process(input,output,frames);
            var elapsed=new long[rate*10/frames];
            for(int i=0;i<elapsed.Length;++i)
            {
                long start=Stopwatch.GetTimestamp();
                pair.Process(input,output,frames);
                elapsed[i]=Stopwatch.GetTimestamp()-start;
            }
            Array.Sort(elapsed);
            long total=0;
            foreach(long ticks in elapsed)total+=ticks;
            double ms=1000.0/Stopwatch.Frequency;
            Console.WriteLine("BENCH Contour + real NAM, 10 s at 48 kHz / 128: {0:F0} ms total, p95 block {1:F3} ms, block budget {2:F3} ms (DSP only)",
                total*ms,elapsed[elapsed.Length*95/100]*ms,1000.0*frames/rate);
        }
    }
}
