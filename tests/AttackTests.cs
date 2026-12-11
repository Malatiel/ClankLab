using System;

namespace ClankLab
{
    internal static class AttackTests
    {
        static void Check(bool ok,string detail)
        {
            if(!ok) throw new InvalidOperationException("Attack: "+detail);
        }

        static double Rms(float[] data,int start,int length)
        {
            double power=0;
            for(int i=start;i<start+length;i++) power+=data[i]*data[i];
            return Math.Sqrt(power/length);
        }

        static float[] Render(int rate,float[] input,int[] settings,bool solo=false,bool bypass=false)
        {
            var output=new float[input.Length];
            new Processor(rate,settings,bypass,solo).Process(input,output,input.Length);
            return output;
        }

        static void Burst(float[] x,int rate,int start,int length,double hz,double level)
        {
            for(int i=0;i<length;i++)
                x[start+i]=(float)(level*Math.Min(1,500.0*Math.Min(i,length-i)/rate)*Math.Sin(2*Math.PI*hz*i/rate));
        }

        static double Level(float[] y,int start,int count,int hz)
        {
            double re=0,im=0;
            for(int i=0;i<count;i++)
            {
                double phase=2*Math.PI*hz*i/48000;
                re+=y[start+i]*Math.Cos(phase);
                im+=y[start+i]*Math.Sin(phase);
            }
            return 2*Math.Sqrt(re*re+im*im)/count;
        }

        // Even a raw 1.4 patch with its old contact flag must not initiate an impact.
        static void NoAddedClicks()
        {
            int[] k={86,2650,100,28,0,58,0,0,0,100,-85,0,1};
            double worst=0;
            foreach(int rate in new[]{32000,44100,48000,96000,192000})
            foreach(int hz in new[]{31,41,80,160})
            {
                int start=rate/20;
                float[] x=new float[rate/2];
                Burst(x,rate,start,rate/4,hz,.22);
                Burst(x,rate,rate*4/10,rate/12,hz,.05);
                var solo=Render(rate,x,k,true);
                Check(Rms(solo,0,start)==0,"activity before input");
                double ratio=Rms(solo,start,rate/40)/Rms(x,start,rate/40);
                worst=Math.Max(worst,ratio);
                Check(Rms(solo,start+rate/5,rate/40)<1e-7,"buzz after the accent has decayed");
                double soft=Rms(solo,rate*4/10,rate/40);
                Check(soft<.00025,"click on softer low note "+rate+"/"+hz+" rms="+soft+" first ratio="+ratio);
            }
            Console.WriteLine("CLEAN  maximum false attack {0:F2}% RMS on low-only signal",100*worst);
            Check(worst<.006,"impulsive sound on a dark input");
        }

        static void RealEdge(int[] settings)
        {
            var x=new float[24000];
            Burst(x,48000,2400,20300,80,.22);
            // A second, weaker high-frequency component arrives over the sustained low tone.
            for(int i=2400;i<x.Length;i++)
            {
                double age=(i<12000 ? i-2400 : i-12000)/48000.0;
                x[i]+=(float)((i<12000 ? .012 : .004)*Math.Exp(-age/.009)*Math.Sin(2*Math.PI*2800*age));
            }
            var output=Render(48000,x,settings);
            var solo=Render(48000,x,settings,true);
            var dry=Render(48000,x,settings,false,true);
            double gain=20*Math.Log10(Level(output,2400,600,2800)/Level(dry,2400,600,2800));
            double repeat=20*Math.Log10(Level(output,12000,600,2800)/Level(dry,12000,600,2800));
            double low=20*Math.Log10(Level(output,6000,4800,80)/Level(dry,6000,4800,80));
            Console.WriteLine("ATTACK  2.8 kHz first {0:F2} dB, repeat {1:F2} dB, 80 Hz sustain {2:F2} dB",gain,repeat,low);
            Check(gain>9 && repeat>8 && Math.Abs(low)<.3,"retain fundamental and accent both attacks");
            Check(Rms(solo,2400,600)>.003 && Rms(solo,12000,600)>.001,"missing edge in solo");
            Check(Rms(solo,20400,1200)<1e-6,"held bass leaks into solo");
            foreach(int knob in new[]{0,2,9}) {
                int[] muted=(int[])settings.Clone(); muted[knob]=0;
                var quiet=Render(48000,x,muted,true);
                Check(Rms(quiet,0,quiet.Length)<1e-8,"mute leak "+knob);
            }
            int[] dark=(int[])settings.Clone(); dark[1]=1100;
            Check(Rms(Render(48000,x,dark,true),2400,600)<.55*Rms(solo,2400,600),"frequency control");
            int[] brief=(int[])settings.Clone(); brief[3]=10;
            Check(Rms(Render(48000,x,brief,true),3000,600)<.55*Rms(solo,3000,600),"decay control");
            // Same stream in uneven blocks, including the middle of an impact.
            var split=new Processor(48000,settings,false);
            float[] b=new float[127],y=new float[127];
            for(int i=0;i<x.Length;i+=b.Length)
            {
                int n=Math.Min(b.Length,x.Length-i);
                Array.Copy(x,i,b,0,n);
                split.Process(b,y,n);
                for(int k=0;k<n;++k)Check(y[k]==output[i+k],"block boundary");
            }
        }

        static void Brightness(int[] settings)
        {
            // With drive and dynamic emphasis off, the parallel path must be linear.
            int[] k=(int[])settings.Clone(); k[0]=k[5]=0;
            foreach(int hz in new[]{80,160,500,580,700,1500,2800,5000,10000})
            {
                var x=new float[16800];
                Burst(x,48000,2400,14400,hz,.04);
                var a=Render(48000,x,k);
                double gain=20*Math.Log10(Level(a,4800,9600,hz)/.04);
                Console.WriteLine("BRIGHT {0} Hz, {1:F2} dB",hz,gain);
                if(hz<200) Check(Math.Abs(gain)<.35,"clean low end");
                if(hz>=500 && hz<=700) Check(gain> -2,"cancellation in the low mids");
                if(hz==1500 || hz==2800) Check(gain>3,"upper-mid presence");
                if(hz==10000) Check(gain<1,"harsh high end");
                for(int i=0;i<x.Length;i++) x[i]*=3;
                var b=Render(48000,x,k);
                for(int i=0;i<x.Length;i++) Check(Math.Abs(b[i]-3*a[i])<2e-6,"nonlinear clean branch");
            }
        }

        // Compare the isolated return with the continuous-time reference, excluding
        // dry summation and the dynamic accent. Check only below Nyquist/4.
        static void ReferenceResponse()
        {
            int[] frequencies={500,1000,2000,5000,10000};
            // Nominal Attack boost relative to flat, plus both analog low passes.
            double[] expectedDb={.32-.04,1.19-.17,3.18-1.04,6.20-10.06,7.29-25.25};
            const int rate=96000;
            for(int j=0;j<frequencies.Length;j++)
            {
                var path=new AttackPath(rate);
                int hz=frequencies[j];
                double power=0;
                for(int i=0;i<9600;i++)
                {
                    double y=path.Tick(Math.Sin(2*Math.PI*hz*i/rate),1,0,1,0);
                    if(i>=4800)power+=y*y;
                }
                double hp=1/Math.Sqrt(1+Math.Pow(1000.0/hz,4));
                double expected=expectedDb[j]+20*Math.Log10(1.35*hp);
                double db=10*Math.Log10(power/2400);
                Check(Math.Abs(db-expected)<.6,"reference frequency response at "+hz+" Hz");
            }
        }

        static double Compare(int[] a,int[] b,int hz,bool onset)
        {
            int start=2400;
            var x=new float[12000];
            for(int i=start;i<x.Length;++i)
            {
                double t=(i-start)/48000.0;
                x[i]=(float)(.02*Math.Sin(2*Math.PI*hz*t)*(onset?Math.Exp(-t/.010):1));
            }
            int offset=onset ? start : 7200,count=onset ? 480 : 4800;
            double db=20*Math.Log10(Rms(Render(48000,x,b),offset,count)/Rms(Render(48000,x,a),offset,count));
            Console.WriteLine("B/A  {0} Hz {1}, {2:F2} dB",hz,onset?"first 10 ms":"held",db);
            return db;
        }

        static void SplitAttack()
        {
            var tones=Tone.Factory();
            var a=tones.Find(t=>t.Name==Tone.DefaultName).Values;
            var next=tones.Find(t=>t.Name==Tone.ClickName);
            Check(next!=null,"missing separate click preset");
            var b=next.Values;
            Check(a[12]==0 && b[12]>0 && b[13]==5000 && b[6]==0 && a[11]==b[11],"matched clean presets");
            foreach(int hz in new[]{40,80,120,160})
                Check(Math.Abs(Compare(a,b,hz,false))<(hz<=80?.2:.6),"bass changed at "+hz);
            foreach(int hz in new[]{800,1000})
                Check(Compare(a,b,hz,false)>2,"insufficient midrange");
            Check(Compare(a,b,2800,true)>1.5,"weak 2.8 kHz ring");
            Check(Compare(a,b,5000,true)>5,"missing attack contrast");
            Check(Math.Abs(Compare(a,b,5000,false))<1,"continuous treble boost");

            var only=(int[])b.Clone();
            only[0]=only[5]=only[7]=0; only[11]=0;
            foreach(int rate in new[]{32000,44100,48000,96000,192000})
            {
                int first=rate/20,second=first+rate/20,n=rate/100;
                var x=new float[rate/4];
                foreach(int hz in new[]{31,41,80,160})
                {
                    Burst(x,rate,first,x.Length-first,hz,.22);
                    foreach(int center in new[]{4000,5000,6000})
                    {
                        var tuned=(int[])only.Clone(); tuned[13]=center;
                        var quiet=Render(rate,x,tuned,true);
                        Check(Rms(quiet,0,first)==0 && Rms(quiet,first,n)<.0001,
                              "false click on "+hz+" Hz at "+rate+" Hz, RMS "+Rms(quiet,first,n));
                    }
                }
                Burst(x,rate,first,x.Length-first,80,.22);
                for(int i=first;i<x.Length;++i)
                    x[i]+=(float)(.012*Math.Sin(2*Math.PI*5000*(i-first)/rate));
                var edge=Render(rate,x,only,true);
                Check(Rms(edge,first,n)>.012 && Rms(edge,second-n,n)<.001,"click must be brief");
                // A weaker attack over the same uninterrupted low fundamental.
                Burst(x,rate,first,x.Length-first,80,.22);
                for(int i=first;i<x.Length;++i)
                {
                    double t=(i-(i<second?first:second))/(double)rate;
                    x[i]+=(float)((i<second?.012:.003)*Math.Sin(2*Math.PI*5000*t)*Math.Exp(-t/.008));
                }
                edge=Render(rate,x,only,true);
                Check(Rms(edge,second,n)>.002 && Rms(edge,x.Length-2*n,n)<1e-7,"missing repeat or stuck accent");
                var changed=(int[])only.Clone();
                changed[1]=1000; changed[2]=0; changed[3]=220;
                var independent=Render(rate,x,changed,true);
                for(int i=0;i<edge.Length;++i) Check(edge[i]==independent[i],"ring parameters affect click");
                changed[13]=4000;
                Check(Rms(Render(rate,x,changed,true),first,n)<.85*Rms(edge,first,n),"untuned click band");
                changed[9]=0;
                Check(Rms(Render(rate,x,changed,true),0,x.Length)==0,"click leaks through zero mix");
                var bypass=Render(rate,x,only,false,true);
                for(int i=0;i<x.Length;++i)Check(bypass[i]==x[i],"click leaks through bypass");
                var proc=new Processor(rate,b,false);
                var whole=Render(rate,x,b);
                var block=new float[127];
                for(int i=0;i<x.Length;i+=block.Length)
                {
                    int count=Math.Min(block.Length,x.Length-i);
                    Array.Copy(x,i,block,0,count);
                    proc.Process(block,block,count);
                    for(int j=0;j<count;++j)Check(block[j]==whole[i+j],"click changes at block boundary");
                }
            }
            foreach(int length in new[]{-1,0,11,15})
            {
                bool refused=false;
                try { new Processor(48000,length<0 ? null : new int[length],false); }
                catch(ArgumentException) { refused=true; }
                Check(refused,"invalid dial count "+length);
            }
        }

        // Hann projection on the attack only. Keep the low carrier running while
        // measuring the added gain of the click control, independently of A/B.
        static double Partial(float[] x,int rate,int start,int length,int hz)
        {
            double re=0,im=0;
            for(int j=0;j<length;++j)
            {
                double w=1-Math.Cos(2*Math.PI*j/length),phase=2*Math.PI*hz*j/rate;
                re+=w*x[start+j]*Math.Cos(phase);
                im+=w*x[start+j]*Math.Sin(phase);
            }
            return Math.Sqrt(re*re+im*im);
        }

        static float[] OnBass(int rate,int hz,int riseMs,double relativeDb)
        {
            int start=rate/5;
            var x=new float[start+rate/20];
            double amplitude=.2*Math.Pow(10,relativeDb/20);
            for(int i=0;i<x.Length;++i)
            {
                double t=(i-start)/(double)rate;
                double v=.2*Math.Min(1,20.0*i/rate)*Math.Sin(2*Math.PI*100*i/rate);
                if(i>=start) {
                    double ms=t*1000;
                    double level=ms<riseMs ? ms/riseMs : Math.Exp(-(ms-riseMs)/10);
                    v+=amplitude*level*Math.Sin(2*Math.PI*hz*t);
                }
                x[i]=(float)v;
            }
            return x;
        }

        static void ClickResponse()
        {
            var b=Tone.Factory().Find(t=>t.Name==Tone.ClickName).Values;
            var off=(int[])b.Clone(); off[12]=0;
            foreach(int rate in new[]{44100,48000,96000})
            {
                int start=rate/5,n=rate/100;
                double weakest=100,peak=0;
                foreach(int hz in new[]{4000,4500,5000,5500,6000})
                foreach(int rise in new[]{2,5})
                foreach(int level in new[]{-30,-40})
                {
                    var x=OnBass(rate,hz,rise,level);
                    var a=Render(rate,x,off);
                    var y=Render(rate,x,b);
                    double gain=20*Math.Log10(Partial(y,rate,start,n,hz)/Partial(a,rate,start,n,hz));
                    if(rate==48000 && rise==2 && level==-30)
                        Console.WriteLine("CLICK  {0} Hz, first 10 ms, {1:F2} dB vs off",hz,gain);
                    Check(gain>(level==-30 ? 4 : 2),"click lost at "+rate+"/"+hz+", "+level+" dB, rise "+rise+" ms, gain "+gain);
                    weakest=Math.Min(weakest,gain);peak=Math.Max(peak,gain);
                    double bass=20*Math.Log10(Partial(y,rate,start,n,100)/Partial(a,rate,start,n,100));
                    Check(Math.Abs(bass)<.2,"click shifts the low carrier");
                }
                Console.WriteLine("CLICK  {0} Hz: {1:F2} to {2:F2} dB, weak/strong and slow/fast onsets",rate,weakest,peak);
            }
        }

        static void ClickMix()
        {
            const int rate=48000;
            var x=OnBass(rate,4500,2,-36);
            var k=Tone.Factory().Find(t=>t.Name==Tone.ClickName).Values;
            foreach(int mix in new[]{0,50,100})
            {
                k[9]=mix;
                var off=(int[])k.Clone(); off[12]=0;
                var plain=Render(rate,x,off);
                var soloOff=Render(rate,x,off,true);
                var active=Render(rate,x,k);
                var soloOn=Render(rate,x,k,true);
                for(int i=0;i<x.Length;++i)
                    Check(Math.Abs((active[i]-plain[i])-(soloOn[i]-soloOff[i]))<1e-7,"solo changes the click return");
                double gain=20*Math.Log10(Partial(active,rate,9600,480,4500)/Partial(plain,rate,9600,480,4500));
                Check(mix==0 ? gain==0 : gain>2,"click at partial mix "+mix);
            }
            // Different phases and components arrive within the same contact.
            var rng=new Random(71);
            foreach(int hz in new[]{2400,2800,3700,4150,4800,5500,5920,7100})
            {
                double phase=rng.NextDouble()*2*Math.PI;
                for(int i=9600;i<x.Length;++i)
                {
                    double t=(i-9600)/(double)rate;
                    x[i]+=(float)(.0015*Math.Sin(phase+2*Math.PI*hz*t)*Math.Min(1,1000*t)*Math.Exp(-t/.012));
                }
            }
            var muted=(int[])k.Clone();muted[12]=0;
            var before=Render(rate,x,muted);
            var after=Render(rate,x,k);
            double p1=0,p2=0;
            for(int hz=4000;hz<=6000;hz+=100)
            {
                p1+=Math.Pow(Partial(before,rate,9600,960,hz),2);
                p2+=Math.Pow(Partial(after,rate,9600,960,hz),2);
            }
            double db=10*Math.Log10(p2/p1);
            Console.WriteLine("BAND  4-6 kHz, multi-frequency onset 20 ms, {0:F2} dB vs off",db);
            Check(db>4 && db<12,"composite transient gain");
            foreach(bool bypass in new[]{true,false})
            foreach(int[] setting in new[]{muted,k})
            {
                var p=new Processor(rate,setting,bypass);
                p.Process(x,after,x.Length);
                Check(!bypass && setting[12]>0 ? p.ClickBoost>1 && p.ClickBoost<=2.5 :
                      p.ClickBoost==0,"meter must show the applied boost only");
            }
        }

        public static void Run()
        {
            ClickResponse();
            ClickMix();
            SplitAttack();
            NoAddedClicks();
            ReferenceResponse();
            int[] k=Tone.Factory().Find(t=>t.Name==Tone.DefaultName).Values;
            k[11]=0; // Refer all measurements to unity output gain.
            RealEdge(k);
            Brightness(k);
        }
    }
}
