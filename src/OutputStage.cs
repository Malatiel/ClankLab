using System;

namespace ClankLab
{
    // RBJ peaking EQ and shelves, expressed as a trapezoidal state-variable filter
    // like Processor.LowShelf. See https://www.w3.org/TR/audio-eq-cookbook/
    internal sealed class OutputStage
    {
        enum Shape { Bell, LowShelf, HighShelf, HighPass, LowPass }

        sealed class Section
        {
            readonly Shape shape;
            readonly double radians, damping;
            double corner,frequency,lastSetting=double.NaN;
            double a1,a2,a3,direct=1,bandGain,lowGain,s1,s2;
            double directStep,bandStep,lowStep;
            int remaining;

            public Section(int rate,double hz,double q,Shape kind=Shape.Bell)
            {
                shape=kind; radians=Math.PI/rate; damping=1/q;
                frequency=hz; corner=Math.Tan(radians*hz);
            }

            // Bells and shelves use dB. The two cuts use a 0..1 bypass ramp.
            public void Tune(double setting,double hz=0)
            {
                if(Math.Abs(s1)+Math.Abs(s2)<1e-25) s1=s2=0;
                if(hz>0 && hz!=frequency)
                {
                    frequency=hz; corner=Math.Tan(radians*hz);
                }
                else if(setting==lastSetting)return;
                double g=corner,k=damping;
                double dry=1,band,low=0;
                if(shape==Shape.HighPass)
                {
                    band=-k*setting; low=-setting;
                }
                else if(shape==Shape.LowPass)
                {
                    dry=1-setting; band=0; low=setting;
                }
                else
                {
                    double a=Math.Pow(10,setting/40),gain=a*a;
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
                }
                a1=1/(1+g*(g+k)); a2=g*a1; a3=g*a2;
                // Fill the 16-sample gap between Processor control updates.
                // First tune and exact unity need no interpolation.
                if(double.IsNaN(lastSetting) || setting==0)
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
                lastSetting=setting;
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

        readonly Section[] eq,cabinet,graphic;
        readonly MonitorCabinet phones;
        readonly Section lowMid,highMid,lowCut,highCut;
        // Woofer and horn peaks from Basilica Audio, Crypta, modelled_4x10_horn
        // (eae56603, resources/irs/manifest.json). The crossover dip and shelves
        // are our approximation, retaining the low B. No convolution or room taps.
        static readonly double[] CabinetDb={-3,3,-2,2.5,3,-2,3,-4,-9};

        public OutputStage(int rate)
        {
            phones=new MonitorCabinet(rate);
            graphic=new Section[Tone.Eq9Hz.Length];
            for(int i=0;i<graphic.Length;i++)graphic[i]=new Section(rate,Tone.Eq9Hz[i],1.4);
            lowMid=new Section(rate,250,1);
            highMid=new Section(rate,750,1);
            lowCut=new Section(rate,20,Math.Sqrt(.5),Shape.HighPass);
            highCut=new Section(rate,8400,Math.Sqrt(.5),Shape.LowPass);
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

        public void Tune(double[] dial,double hpMix=0,double lpMix=0)
        {
            // Processor already slews these controls. Scale the response in dB
            // instead of crossfading two copies with different phase shifts.
            for(int i=0;i<eq.Length;i++)eq[i].Tune(dial[15+i]*dial[22]);
            for(int i=0;i<graphic.Length;i++)graphic[i].Tune(dial[44+i]*dial[22]);
            lowMid.Tune(dial[39]*dial[22],dial[38]);
            highMid.Tune(dial[41]*dial[22],dial[40]);
            lowCut.Tune(hpMix*dial[22],dial[42]);
            highCut.Tune(lpMix*dial[22],dial[43]);
            // Machine has its own cabinet before the parallel blend.
            double depth=dial[21]*(1-dial[31]);
            for(int i=0;i<cabinet.Length;i++) cabinet[i].Tune(CabinetDb[i]*depth);
        }

        public double Tick(double sample,double phonesMix=0,double tweeterMix=0)
        {
            // Both gains already include the destination and Mix, before smoothing.
            float tweeter;
            double woofer=phones.Tick((float)sample,out tweeter);
            sample+=phonesMix*(woofer-sample)+tweeterMix*tweeter;
            for(int i=0;i<eq.Length;i++) sample=eq[i].Tick(sample);
            sample=highMid.Tick(lowMid.Tick(sample));
            for(int i=0;i<cabinet.Length;i++) sample=cabinet[i].Tick(sample);
            for(int i=0;i<graphic.Length;i++)sample=graphic[i].Tick(sample);
            return highCut.Tick(lowCut.Tick(sample));
        }
    }
}
