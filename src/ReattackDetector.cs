using System;

namespace ClankLab
{
    // A quieter pick can be hidden by the slow envelope of the previous note.
    // Look for a short dip followed by renewed energy. Only the sidechain is
    // windowed, so this adds no audio latency.
    internal sealed class ReattackDetector
    {
        // Compare 12 ms of history, a 1.5 ms dip and a 1.5 ms rise. Advance
        // by one sample so a short pick cannot fall between detector frames.
        const int ReferenceWindows=8;
        sealed class Band
        {
            readonly double[] energy;
            readonly int window;
            Biquad filter;
            double sum,lastCycle;

            public Band(int rate,double hz,int width)
            {
                window=width;
                energy=new double[(ReferenceWindows+2)*window];
                filter.Set(rate,hz,1.8,2);
            }

            double Prefix(int index)
            {
                return index<0 ? energy[index+energy.Length] : lastCycle+energy[index];
            }

            public double Tick(double x,int cursor,double floor)
            {
                // Rebase the cumulative sum once per revolution. The slot we
                // overwrite still contains the prefix from one revolution ago.
                if(cursor==0){lastCycle=sum;sum=0;}
                double v=filter.Tick(x);
                sum+=v*v;
                double end=lastCycle+sum;
                double middle=Prefix(cursor-window);
                double start=Prefix(cursor-2*window);
                double previous=(start-energy[cursor])/ReferenceWindows;
                energy[cursor]=sum;
                // A smooth beat can cross a deep null. Require the rise to be
                // steeper than the recovery of two sustained partials.
                // Ignore tiny fluctuations at the bottom of a deep amplitude
                // modulation, even when the valley itself is nearly silent.
                double baseline=Math.Max(floor+Math.Max(0,middle-start),.0015*previous);
                double ratio=Math.Min(end-middle,previous)/baseline;
                return Math.Min(1,Math.Max(0,(ratio-18)/10));
            }
        }

        readonly Band lower,middle,upper;
        readonly int window,holdTime;
        readonly double attack,msStep;
        double duration,release,punch;
        int cursor,hold;
        public double Rise { get; private set; }

        public ReattackDetector(int rate)
        {
            window=(int)Math.Round(rate*.0015);
            holdTime=(int)Math.Round(rate*.040);
            lower=new Band(rate,1400,window);
            middle=new Band(rate,2500,window);
            upper=new Band(rate,4500,window);
            msStep=-1000.0/rate;
            attack=1-Math.Exp(msStep/.25);
        }

        public void Tune(double ms)
        {
            if(ms==duration)return;
            duration=ms;
            release=Math.Exp(msStep/ms);
        }

        public double Tick(double high,double peak)
        {
            double noise=.000012+.00004*peak;
            double floor=noise*noise*window;
            double a=lower.Tick(high,cursor,floor);
            double b=middle.Tick(high,cursor,floor);
            double c=upper.Tick(high,cursor,floor);
            // Median requires corroboration in at least two bands.
            double rise=Math.Max(Math.Min(a,b),Math.Min(Math.Max(a,b),c));
            if(++cursor==(ReferenceWindows+2)*window)cursor=0;
            // A train of dips less than 40 ms apart is more likely to be
            // modulation within one note. Only suppress the extra detector.
            if(rise>0)
            {
                if(hold==0 || Rise>0)Rise=rise;
                hold=holdTime;
            }
            else
            {
                Rise=0;
                if(hold>0)--hold;
            }
            if(Rise>punch)punch+=attack*(Rise-punch);
            else punch*=release;
            if(punch<.002)punch=0;
            return punch;
        }
    }
}
