using System;

namespace ClankLab
{
    // First-order complementary split. The high output is the input minus Low.
    internal struct ToneSplit
    {
        readonly float coefficient;
        float state;

        public ToneSplit(double rate,double hz,double scale=1)
        {
            double g=Math.Tan(Math.PI*hz/rate)*scale;
            coefficient=(float)(g/(1+g));
            state=0;
        }

        public float Low(float sample)
        {
            float step=coefficient*(sample-state);
            float low=state+step;
            state=low+step;
            if(Math.Abs(state)<1e-25f)state=0;
            return low;
        }
    }

    internal struct DriveVoicing
    {
        ToneSplit attackCut,attackBoost,gruntCut,gruntBoost;
        public DriveVoicing(double rate)
        {
            attackBoost=new ToneSplit(rate,2200);
            attackCut=new ToneSplit(rate,2200,.5);
            gruntBoost=new ToneSplit(rate,450);
            gruntCut=new ToneSplit(rate,450,2);
        }

        // The two pole positions make Cut the reciprocal of Boost. Keep both
        // states warm during the switch ramp, leaving the Flat input untouched.
        public double Tick(double sample,double high,double low)
        {
            float bassCut=gruntCut.Low((float)sample),bassBoost=gruntBoost.Low((float)sample);
            double shaped=sample+low*(low<0 ? .5*bassCut : bassBoost);
            float edgeCut=attackCut.Low((float)shaped),edgeBoost=attackBoost.Low((float)shaped);
            return shaped+high*(high<0 ? .5*(shaped-edgeCut) : shaped-edgeBoost);
        }
    }
}
