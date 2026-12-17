using System;

namespace ClankLab
{
    // Each LR4 pair sums to a second-order all-pass. The low band must also
    // see the phase of the second split or the two crossovers will not sum flat.
    // See Rane Note 160 and the three-way reconstruction test in Crypta.
    internal sealed class StudioPath
    {
        internal const double FocusQ=1.1;
        struct Split
        {
            Biquad low1,low2,phase;
            public void Init(int rate,int hz)
            {
                double q=Math.Sqrt(.5);
                low1.Set(rate,hz,q,0);
                low2=low1;
                phase.Set(rate,hz,q,3);
            }
            public double Tick(double input,out double low)
            {
                low=low2.Tick(low1.Tick(input));
                // The all-pass minus the two cascaded Butterworth LPs equals
                // the matching fourth-order high-pass, with identical phase.
                return phase.Tick(input)-low;
            }
        }

        Split bass,treble;
        Biquad match,focus,presence,growl,box;
        readonly int rate;
        double center;
        public double Low,Mid,High;
        public double Aligned {get{return Low+Mid+High;}}

        public StudioPath(int sampleRate,int lowHz=180)
        {
            rate=sampleRate;
            bass.Init(rate,lowHz);
            treble.Init(rate,1500);
            match.Set(rate,1500,Math.Sqrt(.5),3);
            growl.Set(rate,980,.88,2);
            box.Set(rate,405,.9,2);
            presence.Set(rate,2200,1.55,2);
        }

        public void Tune(double hz)
        {
            if(center==hz)return;
            center=hz;
            focus.Set(rate,hz,FocusQ,2);
        }

        public void Separate(double clean)
        {
            double low;
            double rest=bass.Tick(clean,out low);
            Low=match.Tick(low);
            High=treble.Tick(rest,out Mid);
        }

        public double Shape(double bassGain,double midGain,double brightness,out double ring)
        {
            double mids=midGain*(1.65*growl.Tick(Mid)-.55*box.Tick(Mid));
            // Unity-peak returns on the phase-aligned top band, never a delayed
            // copy of the clean signal through the oversampled drive filters.
            ring=1.25*focus.Tick(High);
            return bassGain*Low+Mid+mids+High+1.6*brightness*presence.Tick(High);
        }
    }
}
