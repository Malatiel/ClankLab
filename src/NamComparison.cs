using System;

namespace ClankLab
{
    // One instance per audio stream. Convert both ways so the recurrent model
    // sees its training clock even when ASIO follows a different device rate.
    internal sealed class NamRateAdapter
    {
        const int ModelRate=48000;
        readonly int hostRate;
        readonly Func<float,float> model;
        readonly Filter toModel, toHost;
        int phase;

        public NamRateAdapter(int sampleRate,Func<float,float> process)
        {
            hostRate=sampleRate;
            model=process;
            if(sampleRate!=ModelRate)
            {
                toModel=new Filter(Math.Min(1.0,(double)ModelRate/sampleRate));
                toHost=new Filter(Math.Min(1.0,(double)sampleRate/ModelRate));
            }
        }

        public float Process(float x)
        {
            if(hostRate==ModelRate)return model(x);
            toModel.Push(x);
            phase+=ModelRate;
            while(phase>=hostRate)
            {
                phase-=hostRate;
                float input=toModel.Read((double)phase/ModelRate);
                toHost.Push(model(input));
            }
            return toHost.Read(1.0-(double)phase/hostRate);
        }

        sealed class Filter
        {
            const int Taps=64, Phases=256;
            readonly float[] history=new float[Taps*2];
            readonly float[] coefficients=new float[(Phases+1)*Taps];
            int newest;

            public Filter(double rateRatio)
            {
                double cutoff=.94*rateRatio;
                for(int phase=0;phase<=Phases;++phase)
                {
                    int start=phase*Taps;
                    double sum=0;
                    for(int i=0;i<Taps;++i)
                    {
                        double x=i-(Taps-1)*.5-(double)phase/Phases;
                        double angle=2*Math.PI*i/(Taps-1);
                        double window=.42-.5*Math.Cos(angle)+.08*Math.Cos(2*angle);
                        double sinc=Math.Abs(x)<1e-10?cutoff:Math.Sin(Math.PI*cutoff*x)/(Math.PI*x);
                        double weight=sinc*window;
                        coefficients[start+i]=(float)weight;
                        sum+=weight;
                    }
                    for(int i=0;i<Taps;++i)coefficients[start+i]/=(float)sum;
                }
            }

            public void Push(float value)
            {
                newest=(newest-1)&(Taps-1);
                history[newest]=history[newest+Taps]=value;
            }

            public float Read(double past)
            {
                int start=(int)(past*Phases+.5)*Taps;
                float sum=0;
                for(int i=0;i<Taps;++i)sum+=history[newest+i]*coefficients[start+i];
                return sum;
            }
        }
    }

    internal sealed class NamComparison
    {
        public readonly NamModel Model;
        public readonly NamRateAdapter Audio;
        readonly int rate;
        int signalFrames;
        double powerA,powerB;
        volatile float suggestedDb=Single.NaN;
        volatile float appliedDb, desiredGain=1;
        double gain=1;

        public NamComparison(NamModel model,int sampleRate)
        {
            Model=model;
            rate=sampleRate;
            Audio=new NamRateAdapter(sampleRate,model.CreateRuntime().Process);
        }

        public double TrimDb { get {return appliedDb;} }
        public bool Match(out double db)
        {
            float value=suggestedDb;
            if(Single.IsNaN(value)){db=appliedDb;return false;}
            appliedDb=value;
            desiredGain=(float)Math.Pow(10,value/20.0);
            db=value;
            return true;
        }

        public double ApplyGain(double sample,double slew)
        {
            gain+=(desiredGain-gain)*slew;
            return sample*gain;
        }

        // Measure the exact same played notes in both paths, before the
        // headphone trim/limiter. Only an explicit Match command changes gain.
        public void Measure(int frames,double inputEnergy,double aEnergy,double bEnergy)
        {
            if(frames==0 || inputEnergy<1e-5*frames)return;
            double blend=1-Math.Exp(-frames/(rate*1.25));
            powerA+=blend*(aEnergy/frames-powerA);
            powerB+=blend*(bEnergy/frames-powerB);
            signalFrames=Math.Min(rate,signalFrames+frames);
            if(signalFrames>=rate/2 && powerA>1e-12 && powerB>1e-12)
                suggestedDb=(float)Math.Max(-12,Math.Min(12,10*Math.Log10(powerA/powerB)));
        }
    }
}
