using System;
using System.Threading;

namespace ClankLab
{
    // Only the published prefix is part of the take, even if a final audio block
    // is still in flight when the UI stops the recorder.
    internal sealed class RiffTake
    {
        public readonly float[] Samples;
        public readonly int Rate, Length;
        public readonly float[] Peaks=new float[152];
        public readonly float Peak;
        public bool Clipped { get {return Peak>=.997f;} }

        public RiffTake(float[] samples,int length,int rate)
        {
            if(rate<32000 || rate>192000)throw new ArgumentOutOfRangeException("rate");
            if(length<1 || length>samples.Length || length>rate*RiffWave.MaxSeconds)
                throw new ArgumentOutOfRangeException("length");
            Samples=samples;
            Rate=rate;
            Length=length;
            for(int i=0;i<Peaks.Length;i++)
            {
                int end=(i+1)*length/Peaks.Length;
                float high=0;
                for(int n=i*length/Peaks.Length;n<end;n++)high=Math.Max(high,Math.Abs(samples[n]));
                Peaks[i]=high;
                Peak=Math.Max(Peak,high);
            }
        }

        public float[] Slice(int start,int end)
        {
            if(start<0 || start>=end || end>Length)throw new ArgumentOutOfRangeException("start");
            var copy=new float[end-start];
            Array.Copy(Samples,start,copy,0,copy.Length);
            return copy;
        }
    }

    // One instance per open audio stream. The UI publishes a new route and the
    // callback is the sole writer of the cursor and recording data on that route.
    internal sealed class RiffTransport
    {
        sealed class Route
        {
            public readonly float[] Data;
            public readonly int Start,End,Fade;
            public readonly bool Capture;
            public volatile int Cursor;

            public Route(float[] data,int start,int end,int fade,bool capture)
            {
                Data=data; Start=Cursor=start; End=end; Fade=fade; Capture=capture;
            }
        }

        readonly Processor monitor;
        readonly int rate;
        Route route,lastLoop;
        int transition;
        float lastSample,held;
        Route Current { get {return Volatile.Read(ref route);} }
        public bool Recording { get {var r=Current;return r!=null && r.Capture;} }
        public bool Playing { get {var r=Current;return r!=null && !r.Capture;} }
        public int Position { get {var r=Current;return r==null?0:r.Cursor;} }

        public RiffTransport(int rate,Processor monitor)
        {
            this.rate=rate;
            this.monitor=monitor;
        }

        public void Record()
        {
            if(Current!=null)throw new InvalidOperationException();
            var data=new float[rate*RiffWave.MaxSeconds];
            Volatile.Write(ref route,new Route(data,0,data.Length,0,true));
        }

        public void Play(RiffTake take,int start,int end)
        {
            if(Recording)throw new InvalidOperationException();
            if(take.Rate!=rate)throw new ArgumentException("Sample rate mismatch.","take");
            if(start<0 || start>=end || end>take.Length || end-start<rate/20)
                throw new ArgumentOutOfRangeException("start");
            Volatile.Write(ref route,new Route(take.Samples,start,end,rate/500,false));
        }

        public RiffTake Stop()
        {
            var r=Interlocked.Exchange(ref route,null);
            if(r==null || !r.Capture)return null;
            int length=r.Cursor;
            return length==0?null:new RiffTake(r.Data,length,rate);
        }

        public void Process(float[] input,float[] output,int frames)
        {
            var r=Current;
            if(r!=null && r.Capture)
            {
                int start=r.Cursor, count=Math.Min(frames,r.End-start);
                for(int i=0;i<count;i++)
                {
                    float sample=input[i];
                    r.Data[start+i]=sample>=-8 && sample<=8 ? sample : 0;
                }
                r.Cursor=start+count;
            }
            else if(r!=null)
            {
                int pos=r.Cursor;
                for(int i=0;i<frames;i++)
                {
                    // Taper only the audition loop. Leave the recorded attack intact.
                    int edge=Math.Min(pos-r.Start,r.End-1-pos);
                    output[i]=r.Data[pos]*(edge<r.Fade?(float)edge/r.Fade:1);
                    if(++pos==r.End)pos=r.Start;
                }
                r.Cursor=pos;
                // Processor reads each dry sample before writing that output sample.
                input=output;
            }
            monitor.Process(input,output,frames);
            // De-click a source switch without feeding any live audio into the loop.
            // Starting or finishing a recording never switches the monitor source.
            var loop=r!=null && !r.Capture?r:null;
            if(loop!=lastLoop)
            {
                lastLoop=loop;
                held=lastSample;
                transition=rate/500;
            }
            for(int i=0;i<frames && transition>0;i++,transition--)
            {
                float mix=(float)transition/(rate/500);
                output[i]=held*mix+output[i]*(1-mix);
            }
            if(frames>0)lastSample=output[frames-1];
        }
    }
}
