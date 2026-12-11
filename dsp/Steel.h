// Compiled directly by both C# and C++. Only the math bindings and visibility
// differ. One zero-initialized Steel instance belongs to one audio channel.
#if __cplusplus
// The C++ adapter provides the C math functions before including this source.
namespace ClankLab {
struct Steel {
    static double Sin(double x) { return sin(x); }
    static double Cos(double x) { return cos(x); }
    static double Exp(double x) { return exp(x); }
#else
namespace ClankLab {
internal sealed class Steel {
    static double Sin(double x) { return System.Math.Sin(x); }
    static double Cos(double x) { return System.Math.Cos(x); }
    static double Exp(double x) { return System.Math.Exp(x); }
    public double Punch { get { return punch; } }
    public double Dry { get { return dry; } }
    public void Init(double rate) { init(rate); }
    public void Tune(double hz, double ms) { tune(hz,ms); }
    public double Tick(double input) { return tick(input); }
#endif
    struct Biquad {
        double b0,b1,b2,a1,a2,z1,z2;
#if !__cplusplus
        public
#endif
        void Set(double radians, double q, bool highPass)
        {
            double c=Cos(radians), a=Sin(radians)/(2*q), n=1/(1+a);
            a1=-2*c*n;
            a2=(1-a)*n;
            b0=highPass ? .5*(1+c)*n : a*n;
            b1=highPass ? -2*b0 : 0;
            b2=highPass ? b0 : -b0;
        }
#if !__cplusplus
        public
#endif
        double Run(double x)
        {
            double y=x*b0+z1;
            z1=x*b1-y*a1+z2;
            z2=x*b2-y*a2;
            return y;
        }
    }
#if __cplusplus
    ;
#endif
    Biquad rumble, bassCut, focus, isolate, detector;
    double radiansPerHz, msStep, fastFall, slowRise, slowFall, decay;
    double fast, slow, punch, dry, center, duration;

    void init(double rate)
    {
        radiansPerHz=6.283185307179586/rate;
        msStep=-1000/rate;
        fastFall=Exp(msStep/1.6);
        slowRise=1-Exp(msStep/9);
        slowFall=1-Exp(msStep/19);
        rumble.Set(21*radiansPerHz,.707,true);
        bassCut.Set(440*radiansPerHz,.707,true);
        detector.Set(1450*radiansPerHz,.707,true);
    }

    void tune(double hz,double ms)
    {
        if (center!=hz) {
            center=hz;
            focus.Set(hz*radiansPerHz,.85,false);
            isolate.Set(hz*radiansPerHz,.85,false);
        }
        if (duration!=ms) {
            duration=ms;
            decay=Exp(msStep/ms);
        }
    }

    // Narrow the added signal with two coincident peaks. The detector's extra
    // high-pass keeps sustained fundamentals out of the envelope comparison.
    double tick(double input)
    {
        dry=rumble.Run(input);
        double band=isolate.Run(focus.Run(bassCut.Run(dry)));
        double sense=detector.Run(band);
        if (sense<0) sense=-sense;
        fast*=fastFall;
        if (sense>fast) fast=sense;
        slow+=(fast-slow)*(fast>slow ? slowRise : slowFall);
        double onset=1.75*(fast-1.6*slow-.00005)/(.0004+fast);
        punch*=decay;
        if (onset>punch) punch=onset>1 ? 1 : onset;
        // Bound the tail even for long decay settings in solo monitoring.
        if (punch<.002) punch=0;
        return band;
    }
#if __cplusplus
};
#else
}
#endif
}
