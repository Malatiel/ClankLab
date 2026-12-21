using System;

namespace ClankLab
{
    internal struct PeakCompressor
    {
        readonly double rise,fall;
        double level;

        public PeakCompressor(int rate,double attackMs,double releaseMs)
        {
            rise=1-Math.Exp(-1000/(rate*attackMs));
            fall=1-Math.Exp(-1000/(rate*releaseMs));
            level=0;
        }

        // A power-law gain above threshold gives a constant ratio in dB.
        public double Tick(double sample,double threshold,double slope)
        {
            double peak=Math.Abs(sample);
            level+=(peak-level)*(peak>level ? rise : fall);
            if(level<=threshold || slope==0)return sample;
            return sample*Math.Pow(threshold/level,slope);
        }
    }
}
