// Shared by the Windows processor and the fixed 48 kHz Seed preset.
// C++ callers supply <math.h> and zero-initialize each instance.
#if __cplusplus
namespace ClankLab {
struct VoiceFilter {
    static double Sin(double x) { return sin(x); }
    static double Cos(double x) { return cos(x); }
    static double Sqrt(double x) { return sqrt(x); }
    static double Gain(double db) { return pow(10.0,db/40); }
#else
namespace ClankLab {
internal struct VoiceFilter {
    static double Sin(double x) { return System.Math.Sin(x); }
    static double Cos(double x) { return System.Math.Cos(x); }
    static double Sqrt(double x) { return System.Math.Sqrt(x); }
    static double Gain(double db) { return System.Math.Pow(10,db/40); }
#endif
    // Normalized RBJ sections, transposed direct form II.
    double b0,b1,b2,a1,a2,z1,z2;
    void Set(double rate,double hz,double q,int kind)
    {
        double w=6.283185307179586*hz/rate,c=Cos(w),a=Sin(w)/(2*q),n=1/(1+a);
        a1=-2*c*n; a2=(1-a)*n;
        if(kind==0) { b0=(1-c)*.5*n; b1=2*b0; b2=b0; }
        else if(kind==1) { b0=(1+c)*.5*n; b1=-2*b0; b2=b0; }
        else if(kind==2) { b0=a*n; b1=0; b2=-b0; }
        else { b0=a2; b1=a1; b2=1; }
    }
#if !__cplusplus
    public
#endif
    void Low(double rate,double hz,double q) { Set(rate,hz,q,0); }
#if !__cplusplus
    public
#endif
    void High(double rate,double hz,double q) { Set(rate,hz,q,1); }
#if !__cplusplus
    public
#endif
    void Band(double rate,double hz,double q) { Set(rate,hz,q,2); }
#if !__cplusplus
    public
#endif
    void AllPass(double rate,double hz,double q) { Set(rate,hz,q,3); }
#if !__cplusplus
    public
#endif
    void Bell(double rate,double hz,double q,double db)
    {
        double w=6.283185307179586*hz/rate,a=Sin(w)/(2*q),g=Gain(db),n=1/(1+a/g);
        b0=(1+a*g)*n; b1=-2*Cos(w)*n; b2=(1-a*g)*n;
        a1=b1; a2=(1-a/g)*n;
    }
#if !__cplusplus
    public
#endif
    void Shelf(double rate,double hz,double db)
    {
        double w=6.283185307179586*hz/rate,c=Cos(w),a=Gain(db),s=Sin(w)*Sqrt(2*a);
        double p=a+1,m=a-1,n=1/(p-m*c+s);
        b0=a*(p+m*c+s)*n; b1=-2*a*(m+p*c)*n; b2=a*(p+m*c-s)*n;
        a1=2*(m-p*c)*n; a2=(p-m*c-s)*n;
    }
#if !__cplusplus
    public
#endif
    double Tick(double x)
    {
        double y=b0*x+z1;
        z1=b1*x-a1*y+z2; z2=b2*x-a2*y;
        return y;
    }
#if __cplusplus
};
struct Voice {
    float history[256];
#else
}
internal sealed class Voice {
    readonly float[] history=new float[256];
#endif
    int cursor;
    VoiceFilter body,detail,scoop,air,mid;
    double rate,center,gain;

    // Travelling-wave approximation: v = 2 L f0. String choice is manual.
    // Drop A uses the longest string. Even 65 mm at 192 kHz fits in 242 samples.
#if !__cplusplus
    public
#endif
    static double Transit(double mm,double index)
    {
        if(index==5)return .001*mm/(2*.0254*37*27.5);
        double hz=index==0?30.867706:index==1?41.203445:index==2?55.0:index==3?73.416192:97.998859;
        return .001*mm/(2*.0254*(37-.75*index)*hz);
    }
#if !__cplusplus
    public
#endif
    void Init(double sampleRate)
    {
        rate=sampleRate;
        // ClankLab voicing. These are design choices, not measured HB gains.
        body.Bell(rate,320,1.4,-6);
        detail.Bell(rate,426,2,2.5);
        scoop.Bell(rate,685,1.1,-4);
        air.Shelf(rate,5000,6);
    }
#if !__cplusplus
    public
#endif
    void Tune(double hz,double db)
    {
        if(hz==center && db==gain) return;
        center=hz; gain=db;
        mid.Bell(rate,hz,1,db);
    }
#if !__cplusplus
    public
#endif
    double Tick(double x,double seconds,double depth,double character,double booster)
    {
        // Keep both paths warm for smooth A/B changes. Unequal weights retain
        // a direct component even at the strongest comb minimum.
        history[cursor]=(float)x;
        double d=seconds*rate;
        int n=(int)d, tap=(cursor+256-n)&255;
        double delayed=history[tap]+(d-n)*(history[(tap+255)&255]-history[tap]);
        cursor=(cursor+1)&255;
        double pair=x+.30*depth*(delayed-x);
        double contour=air.Tick(scoop.Tick(detail.Tick(body.Tick(pair))));
        double eq=mid.Tick(pair+character*(contour-pair));
        return pair+booster*(eq-pair);
    }
#if __cplusplus
};
#else
}
#endif
}
