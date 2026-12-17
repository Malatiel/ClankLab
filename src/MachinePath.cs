using System;

namespace ClankLab
{
    // Independent Windows route. The split and compressor times are our voicing,
    // not measured parameters of a particular pedal. See docs/SOUND.md.
    internal sealed class MachinePath
    {
        struct Compressor
        {
            double rise,fall,level;
            public Compressor(int rate,double attackMs,double releaseMs)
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

        // Four linearly interpolated points per input sample. Reconstruct the
        // nonlinear difference around the preceding sample with a symmetric
        // triangular decimator. The direct signal has the same one-sample delay.
        struct Drive
        {
            double previous,left;
            static double Residual(double x,double gain)
            {
                double u=x*gain;
                return x/Math.Sqrt(1+u*u)-x;
            }
            public double Tick(double input,double gain,double makeup,out double added)
            {
                double step=(input-previous)*.25;
                double a=Residual(previous+step,gain);
                double b=Residual(previous+2*step,gain);
                double c=Residual(previous+3*step,gain);
                double change=(left+3*a+2*b+c)/16;
                left=a+2*b+3*c+4*Residual(input,gain);
                double direct=previous;
                previous=input;
                added=makeup*(direct+change)-direct;
                return direct;
            }
        }

        // Linear-phase speaker roll-off. The centre tap and the other paths
        // share a delay, so partial cabinet and drive blends have no phase notch.
        sealed class Cabinet
        {
            readonly double[] taps,history;
            int position;
            public int Delay { get {return taps.Length-1;} }
            public Cabinet(int rate)
            {
                int m=(int)Math.Round(rate/4800.0);
                taps=new double[m+1];
                history=new double[2*m+1];
                double w=2*Math.PI*5950/rate;
                double sum=taps[0]=w;
                for(int n=1;n<=m;n++)
                {
                    taps[n]=Math.Sin(w*n)/n*(.5+.5*Math.Cos(Math.PI*n/m));
                    sum+=2*taps[n];
                }
                for(int n=0;n<=m;n++)taps[n]/=sum;
            }
            public double Tick(double x,double amount)
            {
                history[position]=x;
                int center=position-Delay;
                if(center<0)center+=history.Length;
                if(++position==history.Length)position=0;
                double direct=history[center],filtered=taps[0]*direct;
                int a=center,b=center;
                for(int n=1;n<taps.Length;n++)
                {
                    if(--a<0)a=history.Length-1;
                    if(++b==history.Length)b=0;
                    filtered+=taps[n]*(history[a]+history[b]);
                }
                // A small direct contribution bounds rejection on the top octave.
                return direct+.965*amount*(filtered-direct);
            }
        }

        struct Frame
        {
            public double Dry,Low,Upper,Ring,Strike,DriveDelta;
        }
        readonly StudioPath split;
        readonly ClickPath click;
        readonly ReattackDetector repeat;
        readonly Cabinet cabinet;
        readonly Frame[] history;
        int cursor;
        Compressor input,low,mid,high;
        Biquad phaseLow,phaseHigh,brightness,driveCut;
        Drive drive;
        public double Punch { get; private set; }
        public double ClickPunch { get { return click.Punch; } }

        public MachinePath(int rate)
        {
            split=new StudioPath(rate,300);
            click=new ClickPath(rate);
            repeat=new ReattackDetector(rate);
            phaseLow.Set(rate,300,Math.Sqrt(.5),3);
            phaseHigh.Set(rate,1500,Math.Sqrt(.5),3);
            brightness.Set(rate,2200,1.1,2);
            driveCut.Set(rate,300,Math.Sqrt(.5),1);
            input=new Compressor(rate,12,95);
            low=new Compressor(rate,18,145);
            mid=new Compressor(rate,10,85);
            high=new Compressor(rate,14,55);
            cabinet=new Cabinet(rate);
            history=new Frame[cabinet.Delay+2];
        }

        public void Tune(double[] p)
        {
            split.Tune(p[1]);
            click.Tune(p[13]);
            repeat.Tune(p[3]);
        }

        public double Tick(double clean,double peak,double punch,double[] p,double gate,out double solo)
        {
            double amount=p[8],slope=p[33];
            // Threshold from 1.0 to 0.04, with bounded makeup. Ratio off and
            // compression at zero are unity, including on an over-range input.
            double compressed=input.Tick(clean,1/(1+24*amount*amount),amount==0?0:slope)*(1+.55*amount*slope);
            split.Separate(compressed);
            double rawUpper=split.Mid+split.High;
            double recovery=repeat.Tick(split.High,peak);
            Punch=Math.Max(punch,recovery);
            double lower=low.Tick(split.Low,.135,.65)*p[4];
            split.Mid=mid.Tick(split.Mid,.075,.42);
            split.High=high.Tick(split.High,.045,.30);
            double ring;
            double upper=split.Shape(0,p[5],0,out ring);
            // Both accents act on the string before any saturation or speaker
            // filtering. Delay them with the clean bands, including the detector.
            double edge=click.Tick(clean,split.High,peak,repeat.Rise);
            double strike=1.2*p[0]*p[2]*Punch*ring+p[12]*edge;
            // The input pad changes the clipping threshold, not the clean level.
            double pre=rawUpper+1.6*p[7]*brightness.Tick(rawUpper);
            double gain=p[34]*p[6]*(24+180*p[6]);
            double delta;
            double direct=drive.Tick(pre,gain,1+1.45*p[6],out delta);
            // Remove DC and low difference tones created by the nonlinearity.
            // The through signal retains the LR4 phase even when Drive is zero.
            delta=driveCut.Tick(delta);
            double speaker=cabinet.Tick(direct+delta,p[21]);

            // DriveDelta already includes the decimator delay.
            int last=cursor==0 ? history.Length-1 : cursor-1;
            history[last].DriveDelta=delta;
            history[cursor].Low=lower;
            history[cursor].Upper=upper;
            history[cursor].Dry=phaseHigh.Tick(phaseLow.Tick(clean));
            history[cursor].Ring=p[0]*(1-p[2])*.48*ring;
            history[cursor].Strike=strike;
            if(++cursor==history.Length)cursor=0;
            Frame delayed=history[cursor];
            double blend=delayed.Upper+p[32]*(speaker-delayed.Upper);
            double wet=delayed.Low+blend+delayed.Ring+delayed.Strike;
            solo=p[9]*gate*(delayed.Strike+p[32]*delayed.DriveDelta);
            return (1-p[9])*delayed.Dry+p[9]*gate*wet;
        }
    }
}
