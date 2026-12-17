using System;

namespace ClankLab
{
    // RBJ peaking EQ and shelves, expressed as a trapezoidal state-variable filter
    // like Processor.LowShelf. See https://www.w3.org/TR/audio-eq-cookbook/
    internal sealed class OutputStage
    {
        enum Shape { Bell, LowShelf, HighShelf }

        sealed class Section
        {
            readonly Shape shape;
            readonly double corner, damping;
            double lastDb=double.NaN;
            double a1,a2,a3,direct=1,bandGain,lowGain,s1,s2;
            double directStep,bandStep,lowStep;
            int remaining;

            public Section(int rate,double hz,double q,Shape kind=Shape.Bell)
            {
                shape=kind; corner=Math.Tan(Math.PI*hz/rate); damping=1/q;
            }

            public void Tune(double db)
            {
                if(Math.Abs(s1)+Math.Abs(s2)<1e-25) s1=s2=0;
                if(db==lastDb) return;
                double a=Math.Pow(10,db/40),gain=a*a,g=corner,k=damping;
                double dry=1,band,low=0;
                if(shape==Shape.Bell)
                {
                    k/=a;
                    band=(gain-1)*k;
                }
                else if(shape==Shape.LowShelf)
                {
                    g/=Math.Sqrt(a);
                    band=(a-1)*k; low=gain-1;
                }
                else
                {
                    g*=Math.Sqrt(a);
                    dry=gain; band=(a-gain)*k; low=1-gain;
                }
                a1=1/(1+g*(g+k)); a2=g*a1; a3=g*a2;
                // Fill the 16-sample gap between Processor control updates.
                // First tune and exact unity need no interpolation.
                if(double.IsNaN(lastDb) || db==0)
                {
                    remaining=0; direct=dry; bandGain=band; lowGain=low;
                }
                else
                {
                    remaining=16;
                    directStep=(dry-direct)/remaining;
                    bandStep=(band-bandGain)/remaining;
                    lowStep=(low-lowGain)/remaining;
                }
                lastDb=db;
            }

            public double Tick(double x)
            {
                if(remaining>0)
                {
                    direct+=directStep; bandGain+=bandStep; lowGain+=lowStep;
                    --remaining;
                }
                // Keep both integrators warm at 0 dB. The output is then exactly x.
                double v=x-s2;
                double band=a1*s1+a2*v,low=s2+a2*s1+a3*v;
                s1=2*band-s1; s2=2*low-s2;
                return direct*x+bandGain*band+lowGain*low;
            }
        }

        readonly Section[] eq,cabinet;
        // Woofer and horn peaks from Basilica Audio, Crypta, modelled_4x10_horn
        // (eae56603, resources/irs/manifest.json). The crossover dip and shelves
        // are our approximation, retaining the low B. No convolution or room taps.
        static readonly double[] CabinetDb={-3,3,-2,2.5,3,-2,3,-4,-9};

        public OutputStage(int rate)
        {
            eq=new[] {
                new Section(rate,80,.70710678,Shape.LowShelf),
                new Section(rate,250,1), new Section(rate,500,1),
                new Section(rate,1500,1), new Section(rate,3000,1),
                new Section(rate,5000,.70710678,Shape.HighShelf)
            };
            cabinet=new[] {
                new Section(rate,50,.75,Shape.LowShelf),
                new Section(rate,75,1.3), new Section(rate,320,1),
                new Section(rate,900,1.3), new Section(rate,1800,2.5),
                new Section(rate,3200,1.3), new Section(rate,5500,2),
                new Section(rate,8000,3), new Section(rate,11000,.7,Shape.HighShelf)
            };
        }

        public void Tune(double[] dial)
        {
            // Processor already slews these controls. Scale the response in dB
            // instead of crossfading two copies with different phase shifts.
            for(int i=0;i<eq.Length;i++) eq[i].Tune(dial[15+i]*dial[22]);
            // Machine has its own cabinet before the parallel blend.
            double depth=dial[21]*(1-dial[31]);
            for(int i=0;i<cabinet.Length;i++) cabinet[i].Tune(CabinetDb[i]*depth);
        }

        public double Tick(double sample)
        {
            for(int i=0;i<eq.Length;i++) sample=eq[i].Tick(sample);
            for(int i=0;i<cabinet.Length;i++) sample=cabinet[i].Tick(sample);
            return sample;
        }
    }
}
