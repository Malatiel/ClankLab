using System;

namespace ClankLab
{
    internal struct Biquad
    {
        double b0,b1,b2,a1,a2,z1,z2;
        public void Set(double rate, double hz, double q, int kind)
        {
            double w = (2 * Math.PI / rate) * hz, c = Math.Cos(w), a = Math.Sin(w)/(2*q), n = 1/(1+a);
            a1 = -2*c*n; a2 = (1-a)*n;
            if (kind == 0) { b0 = (1-c)*0.5*n; b1 = 2*b0; b2 = b0; }
            else if (kind == 1) { b0 = (1+c)*0.5*n; b1 = -2*b0; b2 = b0; }
            else if (kind == 3) { b0 = a2; b1 = a1; b2 = 1; } // all-pass
            else { b0 = a*n; b1 = 0; b2 = -b0; }
        }
        public double Tick(double x)
        {
            double y = x*b0+z1;
            z1 = x*b1-y*a1+z2; z2 = x*b2-y*a2;
            return y;
        }
    }

    // One writer on the audio thread. The UI publishes immutable parameter snapshots.
    internal sealed class Processor
    {
        // With gain G, the band term sqrt(G)-1 prevents a cut from turning into
        // a boost on the other side of a crossover when mixed back into dry audio.
        private struct LowShelf
        {
            const double Damping=1.414213562373095;
            readonly double corner;
            double s1,s2;
            public LowShelf(double rate,double hz)
            {
                corner=Math.Tan(Math.PI*hz/rate);
                s1=s2=0;
            }
            public double Contribution(double input,double gain)
            {
                double root=Math.Sqrt(gain);
                double g=corner/Math.Sqrt(root);
                double v1=(s1+g*(input-s2))/(1+g*(Damping+g));
                double low=s2+g*v1;
                s1=2*v1-s1; s2=2*low-s2;
                return (gain-1)*low+(root-1)*Damping*v1;
            }
        }

        private sealed class Patch
        {
            public readonly double[] V = new double[Tone.Dials.Length];
            public readonly double Enabled, Listen, LowCut, HighCut;
            public Patch(int[] value, bool bypass, bool listen)
            {
                // Legacy arrays have twelve dials and possibly the obsolete 1.4 switch.
                if(value==null) throw new ArgumentNullException("value");
                if(value.Length!=13 && !Tone.ValidLength(value.Length))
                    throw new ArgumentException(UiText.Pick("Incorrect number of parameters.", "Неверное число параметров."),"value");
                int count=value.Length==13 ? 12 : value.Length;
                V[13]=Tone.ClickHz;
                V[24]=37; V[25]=2; V[27]=1500;
                V[36]=-22; V[38]=250; V[40]=750;
                V[42]=Tone.Dials[42].Min; V[43]=Tone.Dials[43].Max;
                V[55]=60;
                for (int i=0;i<count;++i) V[i] = Tone.Dials[i].Clamp(value[i]);
                V[0] *= .032; V[2] *= .01; V[4] = Db(V[4]); V[5] *= .01;
                V[6] *= .01; V[7] *= .01; V[8] *= .01; V[9] *= .01;
                V[10] = V[10] <= -85 ? 0 : Db(V[10]); V[11] = Db(V[11]);
                V[12] *= .025;
                // Zero mix restores the unfiltered input, including its phase.
                if(V[9]==0)V[14]=V[31]=0;
                // Resolve the destination before smoothing. Both modern destinations
                // replace the legacy 4x10 and the drive-only Machine cabinet.
                V[21]*=V[54]==0 ? .01*V[9] : 0;
                V[54]=V[54]==2 ? V[9] : 0;
                V[55]*=.01*V[54];
                V[22]*=V[9];
                // Interpolate active bands only. Hidden boosts must not sweep
                // through the output when switching banks or A/B slots.
                if(V[53]==1 || V[22]==0)Array.Clear(V,15,6);
                if(V[53]==0 || V[22]==0)Array.Clear(V,44,Tone.Eq9Hz.Length);
                V[23]*=.01; V[26]*=.01;
                V[24]=Voice.Transit(V[24],V[25]);
                V[29]*=V[9]; V[30]*=V[9];
                V[32]*=.01;
                V[33]=1-1.0/Tone.Ratio((int)V[33]);
                V[34]=Db(V[34]);
                // Adaptive attack belongs only to the clean three-band path.
                V[35]*=V[14]*(1-V[31])*V[9];
                V[36]=Db(V[36]); V[37]*=.01*V[9];
                LowCut=V[42]>Tone.Dials[42].Min ? 1 : 0;
                HighCut=V[43]<Tone.Dials[43].Max ? 1 : 0;
                Enabled = bypass ? 0 : 1;
                Listen = listen && !bypass ? 1 : 0;
            }
        }

        private readonly double rate, slowRelease, open, close, lowAttack, lowRelease, protect, slew, fadeStep;
        private readonly Steel steel = new Steel();
        private readonly Steel depthSense = new Steel();
        private readonly ReattackDetector pairRepeat;
        private readonly double depthRise;
        private double attackDepth;
        private readonly Voice voice = new Voice();
        private readonly AttackPath presence;
        private readonly ClickPath click;
        private readonly StudioPath studio;
        private readonly MachinePath machine;
        private readonly OutputStage post;
        private PeakCompressor parallelComp;
        private double hpMix,lpMix;
        private Biquad bottom, growl, box;
        private LowShelf body;
        private double solo,envelope,gate=1,bassEnv,limit=1,fade,enabled;
        private readonly double[] p = new double[Tone.Dials.Length];
        private volatile Patch target;
        // Control thread publishes the route as a single snapshot. Only the
        // audio thread advances the filters, model history and crossfade.
        sealed class ComparisonRoute
        {
            public readonly NamComparison Stream;
            public readonly bool SelectB;
            public ComparisonRoute(NamComparison stream,bool selectB){Stream=stream;SelectB=selectB;}
        }
        volatile ComparisonRoute comparison;
        NamComparison activeComparison;
        double modelMix;
        private int update;
        public volatile float InputPeak, OutputPeak, AttackPeak, ClickBoost, Reduction;
        public volatile bool Clip;
        private static double Db(double v) { return Math.Pow(10, v/20); }
        private double Coeff(double ms) { return Math.Exp(-1000/(ms*rate)); }
        private static double Abs(double a) { return a < 0 ? -a : a; }
        public Processor(int hz, int[] values, bool bypass, bool listen=false)
        {
            if (hz < 32000 || hz > 192000) throw new ArgumentOutOfRangeException("hz");
            rate=hz; Change(values,bypass,listen);
            presence=new AttackPath(hz);
            click=new ClickPath(hz);
            studio=new StudioPath(hz);
            machine=new MachinePath(hz);
            pairRepeat=new ReattackDetector(hz);
            depthSense.Init(hz);
            depthRise=1-Coeff(.4);
            post=new OutputStage(hz);
            parallelComp=new PeakCompressor(hz,14,105);
            hpMix=target.LowCut; lpMix=target.HighCut;
            Array.Copy(target.V,p,p.Length); enabled=target.Enabled; solo=target.Listen;
            steel.Init(rate); slowRelease=Coeff(60);
            voice.Init(rate);
            open=Coeff(.65); close=Coeff(85); lowAttack=Coeff(18); lowRelease=Coeff(125);
            protect=Coeff(70); slew=1-Coeff(9); fadeStep=1/(.035*rate);
            bottom.Set(rate,180,.707,0);
            body=new LowShelf(rate,180);
            growl.Set(rate,980,.88,2); box.Set(rate,405,.9,2);
        }
        public void Change(int[] values, bool bypass, bool listen=false) { target = new Patch(values,bypass,listen); }

        // Fixed transport delay of a preset rendered without live crossfades.
        public int FixedDelaySamples
        {
            get
            {
                Patch patch=target;
                return patch.Enabled>0 && patch.V[31]>0 ? machine.FixedDelaySamples : 0;
            }
        }

        public void SetComparison(NamModel model,bool useNam)
        {
            if(model==null){comparison=null;return;}
            ComparisonRoute previous=comparison;
            if(previous!=null && previous.Stream.Model==model && previous.SelectB==useNam)return;
            NamComparison stream=previous!=null && previous.Stream.Model==model
                ? previous.Stream : new NamComparison(model,(int)rate);
            comparison=new ComparisonRoute(stream,useNam);
        }

        public double ComparisonTrimDb
        {
            get { ComparisonRoute route=comparison;return route==null?0:route.Stream.TrimDb; }
        }

        public bool TryMatchComparison(out double trimDb)
        {
            ComparisonRoute route=comparison;
            if(route!=null)return route.Stream.Match(out trimDb);
            trimDb=0;
            return false;
        }

        // All scratch storage is allocated before the driver starts. No I/O, locks or heap allocation here.
        public void Process(float[] input, float[] output, int frames)
        {
            double maxIn=0,maxOut=0,maxPunch=0,maxClick=0,minLimit=1;
            Patch next=target;
            ComparisonRoute route=comparison;
            if(route!=null && route.Stream!=activeComparison)
            {
                activeComparison=route.Stream;
                modelMix=0;
            }
            NamComparison model=activeComparison;
            double targetMix=route!=null && route.SelectB?1:0;
            double inputEnergy=0,aEnergy=0,bEnergy=0;
            for (int i=0;i<frames;++i)
            {
                for (int k=0;k<p.Length;++k)
                {
                    double delta=next.V[k]-p[k];
                    p[k]=Abs(delta)<1e-12 ? next.V[k] : p[k]+delta*slew;
                }
                enabled+=(next.Enabled-enabled)*slew;
                solo+=(next.Listen-solo)*slew;
                hpMix+=(next.LowCut-hpMix)*slew;
                lpMix+=(next.HighCut-lpMix)*slew;
                if(hpMix<1e-12)hpMix=0;
                if(lpMix<1e-12)lpMix=0;
                if (update==0)
                {
                    steel.Tune(p[1],p[3]); click.Tune(p[13]);
                    studio.Tune(p[1]); machine.Tune(p); post.Tune(p,hpMix,lpMix);
                    voice.Tune(p[27],p[28]);
                    depthSense.Tune(p[1],p[3]);
                    pairRepeat.Tune(p[3]);
                }
                update=(update+1)&15;
                double x=input[i];
                if (!(x>=-8 && x<=8)) x=0;
                double a=Abs(x);
                if (a>maxIn) maxIn=a;
                // The gate listens to dry input so distortion cannot hold it open.
                envelope=Math.Max(a,envelope*slowRelease);
                double g=p[10]<.000001 ? 1 : Math.Min(1,envelope/p[10]);
                g=g*g*(3-2*g);
                gate=g+(gate-g)*(g>gate ? open : close);

                // Listen before the pickup comb so a change of depth cannot
                // trigger another accent. Leave the sustained note at full depth.
                depthSense.Tick(x);
                attackDepth+=depthRise*(depthSense.Punch-attackDepth);
                double depth=p[23]*p[29]*(1-.5*p[35]*attackDepth);
                double voiced=voice.Tick(x,p[24],depth,p[26],p[30]);
                // Feed the same pickup signal into both paths. The dry DI,
                // gate and depth detector stay upstream of this compressor.
                double squeezed=parallelComp.Tick(voiced,p[36],p[37]>0 ? .75 : 0);
                voiced+=p[37]*(squeezed-voiced);
                double ring=steel.Tick(voiced);
                double clean=steel.Dry;
                double mode=p[14];
                studio.Separate(clean);
                double e=(1-mode)*Abs(bottom.Tick(clean))+mode*Abs(studio.Low);
                bassEnv=e+(bassEnv-e)*(e>bassEnv ? lowAttack : lowRelease);
                double squash=bassEnv>.096 ? .096/bassEnv : 1;
                double bassGain=p[4]*(1-p[8]*.82*(1-squash));
                double bass=body.Contribution(clean,bassGain);

                double recovery=pairRepeat.Tick(studio.High,envelope);
                double punch=Math.Max(steel.Punch,p[35]*recovery);
                double emphasis=p[0]*p[2]*punch;
                double mids=p[5]*(1.05*growl.Tick(clean)-.55*box.Tick(clean));
                double splitRing;
                double shaped=studio.Shape(bassGain,p[5],p[7],out splitRing);
                ring+=(splitRing-ring)*mode;
                double strike=emphasis*ring;
                double baseTone=(1-mode)*(clean+bass+mids)+mode*shaped+p[0]*(1-p[2])*.48*ring;
                // In three-band mode the low band never enters the optional drive.
                double driveInput=(1-mode)*clean+mode*(studio.Mid+studio.High);
                double upper=presence.Tick(driveInput,p[7],p[6],envelope,emphasis,p[56],p[57]);
                upper=(1-mode)*upper+mode*presence.DriveOnly;
                double dry=(1-mode)*x+mode*studio.Aligned;
                double blend=(1-p[9])*dry+p[9]*(baseTone+strike+upper)*gate;
                double isolated=p[9]*(strike+presence.DriveOnly)*gate;
                // Each route keeps its own attack history during A/B crossfades.
                double clickAmount=p[12]*p[9]*gate;
                double edge=click.Tick(clean,blend,envelope,p[35]*pairRepeat.Rise,p[35])*clickAmount;
                double machineSolo;
                double parallel=machine.Tick(clean,envelope,steel.Punch,p,gate,out machineSolo);
                blend=(1-p[31])*(blend+edge)+p[31]*parallel;
                isolated=(1-p[31])*(isolated+edge)+p[31]*machineSolo;
                punch+=p[31]*(machine.Punch-punch);
                double clickPunch=click.Punch+p[31]*(machine.ClickPunch-click.Punch);
                if(p[0]>0) maxPunch=Math.Max(maxPunch,punch*p[2]*p[9]*gate*enabled);
                maxClick=Math.Max(maxClick,clickPunch*clickAmount*enabled);
                double full=post.Tick(blend,p[54],p[55]);
                double fx=(1-solo)*full+solo*isolated;
                if(model!=null)
                {
                    double b=model.Audio.Process((float)x);
                    inputEnergy+=x*x;
                    aEnergy+=fx*fx;
                    bEnergy+=b*b;
                    modelMix+=(targetMix-modelMix)*slew;
                    fx+=(model.ApplyGain(b,slew)-fx)*modelMix;
                }
                double y=(x+(fx-x)*enabled)*p[11];
                if (fade<1) fade=Math.Min(1,fade+fadeStep);
                y*=fade;
                double desired=Abs(y)>.89125 ? .89125/Abs(y) : 1;
                limit=Math.Min(desired,1+(limit-1)*protect);
                minLimit=Math.Min(minLimit,limit);
                y*=limit;
                maxOut=Math.Max(maxOut,Abs(y));
                output[i]=(float)y;
            }
            if(route!=null)model.Measure(frames,inputEnergy,aEnergy,bEnergy);
            else if(model!=null && modelMix<1e-6){activeComparison=null;modelMix=0;}
            double fall=Math.Exp(-frames/(rate*.23));
            InputPeak=(float)Math.Max(maxIn,InputPeak*fall);
            OutputPeak=(float)Math.Max(maxOut,OutputPeak*fall);
            AttackPeak=(float)Math.Max(maxPunch,AttackPeak*fall);
            ClickBoost=(float)Math.Max(maxClick,ClickBoost*fall);
            Reduction=(float)Math.Max(1-minLimit,Reduction*fall);
            if (maxIn>=.997) Clip=true;
        }
    }
}
