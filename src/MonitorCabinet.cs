using System;

namespace ClankLab
{
    // Mono fixed-coefficient speaker model. Only the setup stage needs double
    // precision or transcendentals. The sample loop uses fixed-size float state.
    internal sealed class MonitorCabinet
    {
        internal struct Filter
        {
            readonly float b0,b1,b2,a1,a2;
            float z1,z2;

            // A bell for the enclosure or the common low-pass at the top end.
            public Filter(int rate,double hz,double q,double db,bool lowPass=false)
            {
                double w=2*Math.PI*hz/rate,c=Math.Cos(w),alpha=Math.Sin(w)/(2*q);
                double a=Math.Pow(10,db/40),n=1/(1+alpha/a);
                a1=(float)(-2*c*n);
                a2=(float)((1-alpha/a)*n);
                b0=(float)((lowPass ? .5*(1-c) : 1+alpha*a)*n);
                b1=lowPass?2*b0:a1;
                b2=lowPass?b0:(float)((1-alpha*a)*n);
                z1=z2=0;
            }

            public float Tick(float x)
            {
                float y=b0*x+z1;
                z1=b1*x-a1*y+z2;
                z2=b2*x-a2*y;
                if(Math.Abs(z1)+Math.Abs(z2)<1e-25f)z1=z2=0;
                return y;
            }
        }

        Filter body,box,cone,rolloff;
        ToneSplit crossover;

        public MonitorCabinet(int rate)
        {
            body=new Filter(rate,90,.85,1.25);
            box=new Filter(rate,375,1.1,-2);
            cone=new Filter(rate,1900,1.25,1.4);
            rolloff=new Filter(rate,7400,Math.Sqrt(.5),0,true);
            crossover=new ToneSplit(rate,3000);
        }

        public float Tick(float x,out float tweeter)
        {
            float full=rolloff.Tick(cone.Tick(box.Tick(body.Tick(x))));
            // Complementary first-order outputs. At unity the two paths sum
            // to full, with no relative sample delay or crossover notch.
            float woofer=crossover.Low(full);
            tweeter=1.35f*(full-woofer);
            return woofer;
        }
    }
}
