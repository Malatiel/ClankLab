// Fixed 48 kHz factory paths. The C++ adapter includes Steel.h and Voice.h
// first. The desktop tests compile this same source as C#.
namespace ClankLab {
#if __cplusplus
struct FixedVoice {
    static double Decay(double ms) { return exp(-1000/(48000*ms)); }
#else
internal sealed class FixedVoice {
    static double Decay(double ms) { return System.Math.Exp(-1000/(48000*ms)); }
#endif
    Steel steel;
#if !CLANKLAB_CONTOUR
    Voice voice;
    bool useModel;
    double transit;
#endif
    VoiceFilter low1,low2,lowPhase,match,mid1,mid2,midPhase;
    VoiceFilter growl,box,presence,focus,cut,sense,boost;
    VoiceFilter eq500,eq1500,eq3000,eq5000;
    double fastStep,slowStep,attack,release,peakFall,slew,recovery;
    double fast,slow,click,peak,fade,wet,limit;

#if !__cplusplus
    public
#endif
    void Init(bool model)
    {
        const double rate=48000, q=.7071067811865476;
#if __cplusplus
        *this=FixedVoice{};
#else
        steel=new Steel();
        low1=low2=lowPhase=match=mid1=mid2=midPhase=new VoiceFilter();
        growl=box=presence=focus=cut=sense=boost=new VoiceFilter();
        eq500=eq1500=eq3000=eq5000=new VoiceFilter();
        fast=slow=click=peak=fade=0;
#endif
#if !CLANKLAB_CONTOUR
        useModel=model;
        if(model) {
#if __cplusplus
            transit=Voice::Transit(37,2);
#else
            voice=new Voice();
            transit=Voice.Transit(37,2);
#endif
            voice.Init(rate);
            voice.Tune(1500,3);
        }
#else
#if __cplusplus
        (void)model;
#endif
#endif
#if __cplusplus
        steel.init(rate);
        steel.tune(2800,32);
#else
        steel.Init(rate);
        steel.Tune(2800,32);
#endif
        low1.Low(rate,180,q);
        low2=low1;
        lowPhase.AllPass(rate,180,q);
        mid1.Low(rate,1500,q);
        mid2=mid1;
        midPhase.AllPass(rate,1500,q);
        match=midPhase;
        growl.Band(rate,980,.88);
        box.Band(rate,405,.9);
        presence.Band(rate,2200,1.55);
        focus.Band(rate,2800,1.1);
        cut.High(rate,3300,.707);
        sense.Band(rate,5000,2.3);
        boost=sense;
        eq500.Bell(rate,500,1,-2);
        eq1500.Bell(rate,1500,1,2);
        eq3000.Bell(rate,3000,1,2);
        eq5000.Shelf(rate,5000,1);
        fastStep=1-Decay(.75);
        slowStep=1-Decay(10);
        attack=1-Decay(.25);
        release=1-Decay(11);
        peakFall=Decay(60);
        slew=1-Decay(9);
        recovery=Decay(70);
        wet=limit=1;
    }

    // ClickPath detects on the unprocessed high band and boosts the blend.
    double Click(double clean,double blend)
    {
        double level=sense.Tick(cut.Tick(clean));
        if(level<0) level=-level;
        fast+=fastStep*(level-fast);
        slow+=slowStep*(fast-slow);
        double floor=.000045+.001*peak;
        double rise=2.2*(fast-1.6*slow-floor)/(.00017+fast);
        double target=rise<0 ? 0 : (rise>1 ? 1 : rise);
        click+=(target-click)*(target>click ? attack : release);
        if(click<.00001) click=0;
        return boost.Tick(blend)*click*(95*.025);
    }

#if !__cplusplus
    public
#endif
    double Tick(double input,bool bypass)
    {
        double x=(input>=-8 && input<=8) ? input : 0;
        double a=x<0 ? -x : x;
        peak*=peakFall;
        if(a>peak) peak=a;
        double source=x;
#if !CLANKLAB_CONTOUR
        if(useModel) source=voice.Tick(source,transit,.6,.7,1);
#endif
#if __cplusplus
        steel.tick(source);
        double clean=steel.dry, punch=steel.punch;
#else
        steel.Tick(source);
        double clean=steel.Dry, punch=steel.Punch;
#endif
        // StudioPath: the low band also traverses the second split's phase.
        double bottom=low2.Tick(low1.Tick(clean));
        double rest=lowPhase.Tick(clean)-bottom;
        double low=match.Tick(bottom);
        double mid=mid2.Tick(mid1.Tick(rest));
        double high=midPhase.Tick(rest)-mid;
        double mids=.85*(1.65*growl.Tick(mid)-.55*box.Tick(mid));
        double shaped=low+mid+mids+high+1.6*.85*presence.Tick(high);
        double ring=1.25*focus.Tick(high);
        double blend=shaped+(.032*140)*punch*ring;
        double y=blend+Click(clean,blend);
        y=eq5000.Tick(eq3000.Tick(eq1500.Tick(eq500.Tick(y))));

        wet+=((bypass ? 0 : 1)-wet)*slew;
        if(fade<1) {
            fade+=1/(.035*48000);
            if(fade>1) fade=1;
        }
        y=(x+(y-x)*wet)*.06309573444801933*fade;
        double magnitude=y<0 ? -y : y;
        double desired=magnitude>.89125 ? .89125/magnitude : 1;
        limit=1+(limit-1)*recovery;
        if(limit>desired) limit=desired;
        return y*limit;
    }
#if __cplusplus
};
#else
}
#endif
}
