using System;

namespace ClankLab
{
    // Detection and the signal being accented can follow different routes.
    internal sealed class ClickPath
    {
        public const double Q=2.3;
        readonly double rate,fastStep,slowStep,attack,release;
        Biquad cut,sense,boost;
        double center,fast,slow;
        public double Punch { get; private set; }

        public ClickPath(int hz)
        {
            rate=hz;
            cut.Set(rate,3300,.707,1);
            fastStep=1-Math.Exp(-1000/(rate*.75));
            slowStep=1-Math.Exp(-1000/(rate*10));
            attack=1-Math.Exp(-1000/(rate*.25));
            release=1-Math.Exp(-1000/(rate*11));
        }
        public void Tune(double hz)
        {
            if(hz==center)return;
            center=hz;
            sense.Set(rate,hz,Q,2);
            boost.Set(rate,hz,Q,2);
        }
        public double Tick(double input,double source,double peak,double repeat=0,double adaptive=0)
        {
            double level=Math.Abs(sense.Tick(cut.Tick(input)));
            fast+=fastStep*(level-fast);
            slow+=slowStep*(fast-slow);
            double floor=.000045+.001*peak;
            double rise=2.2*(fast-1.6*slow-floor)/(.00017+fast);
            double target=Math.Max(repeat,Math.Min(1,rise));
            // Reduce only the extra accent when the string already has a
            // strong click. Smooth the change with the same attack and release.
            double threshold=.0004+.05*peak;
            if(adaptive>0 && fast>threshold)
                target*=1-adaptive*(1-threshold/fast);
            Punch+=(target-Punch)*(target>Punch ? attack : release);
            if(Punch<.00001) Punch=0;
            // For this unity-peak band-pass H, Re(H) = |H|². With fixed g >= 0
            // the response 1 + gH cannot cut. Extra phase shifts belong only in the detector.
            return boost.Tick(source)*Punch;
        }
    }

    // Parallel upper band. Only the optional drive can generate harmonics.
    internal sealed class AttackPath
    {
        // Bilinear transform of (dc + hf*s/wp) / (1 + s/wp).
        struct Shelf
        {
            readonly double b0,b1,a1;
            double state;
            public Shelf(double rate,double pole,double dc,double hf)
            {
                double k=Math.PI*pole/rate;
                b0=(dc*k+hf)/(1+k);
                b1=(dc*k-hf)/(1+k);
                a1=(k-1)/(k+1);
                state=0;
            }
            public double Tick(double x)
            {
                double y=b0*x+state;
                state=b1*x-a1*y;
                return y;
            }
        }

        Shelf treble,lowCut,driveCoupling;
        DriveVoicing voicing;
        Biquad first,second,upper,driveFirst,driveSecond,driveUpper;
        double previous;
        public double DriveOnly { get; private set; }

        // Unity-gain Sallen-Key low pass. Cg goes to ground and Cf to the follower.
        // Match the continuous-time poles using the bilinear frequency mapping.
        static Biquad LowPass(double rate,double r1,double r2,double cf,double cg)
        {
            double tau=Math.Sqrt(r1*r2*cf*cg);
            double hz=rate/Math.PI*Math.Atan(1/(2*rate*tau));
            double q=tau/((r1+r2)*cg);
            var filter=new Biquad();
            filter.Set(rate,hz,q,0);
            return filter;
        }

        public AttackPath(int rate)
        {
            double fs=4.0*rate;
            voicing=new DriveVoicing(fs);
            // Fit to the boost/flat difference at 0.5, 1, 2, 5 and 10 kHz.
            treble=new Shelf(fs,3836,1,3836.0/1564);
            // The broadest nominal Grunt setting keeps low B in the drive input.
            lowCut=new Shelf(fs,36,0,1);
            // Block bias and fundamental bleed from the asymmetric drive only.
            driveCoupling=new Shelf(fs,300,0,1);
            first=LowPass(fs,10000,22000,1e-9,1e-9);
            second=LowPass(fs,22000,47000,2.2e-9,1e-9);
            // Keep the clean fundamental out of the return, even at high drive.
            upper.Set(rate,1000,.707,1);
            // Solo must not change the signal seen by the post-blend EQ.
            driveFirst=first; driveSecond=second; driveUpper=upper;
        }

        public double Tick(double x,double brightness,double drive,double peak,double emphasis,double attack=0,double grunt=0)
        {
            double step=(x-previous)*.25;
            double amount=drive*drive;
            double level=Math.Min(1,peak);
            double gain=(3+75*amount*drive)/(.025+level);
            // Increase the return on a real onset, without driving the clipper harder.
            double driveMix=.91*amount*level*(1+.5*emphasis);
            double y=0,isolated=0;
            for(int i=1;i<=4;++i)
            {
                double v=lowCut.Tick(treble.Tick(previous+i*step));
                double signal=1.35*brightness*v;
                double clipped=0;
                if(amount>0)
                {
                    // Smooth asymmetric transfer, with no bias at silence.
                    double u=voicing.Tick(v,attack,grunt)*gain;
                    double sat=u/Math.Sqrt(1+u*u);
                    clipped=sat*(1+.045*sat);
                }
                double driven=driveMix*driveCoupling.Tick(clipped);
                y=second.Tick(first.Tick(signal+driven));
                isolated=driveSecond.Tick(driveFirst.Tick(driven));
            }
            previous=x;
            DriveOnly=driveUpper.Tick(isolated);
            return upper.Tick(y);
        }
    }
}
