using System;

namespace ClankLab
{
    internal static class RiffRender
    {
        internal static float[] Process(float[] input,int length,int rate,int[] values)
        {
            if(input==null)throw new ArgumentNullException("input");
            if(length<1 || length>input.Length)throw new ArgumentOutOfRangeException("length");
            var processor=new Processor(rate,values,false);
            // Let the monitor's 35 ms fade finish before the first note.
            var silence=new float[rate/20];
            var scratch=new float[silence.Length];
            processor.Process(silence,scratch,silence.Length);
            var output=new float[length];
            processor.Process(input,output,length);
            int delay=processor.FixedDelaySamples;
            if(delay>0)
            {
                processor.Process(silence,scratch,delay);
                int tail=Math.Min(length,delay);
                if(length>delay)Array.Copy(output,delay,output,0,length-delay);
                Array.Copy(scratch,delay-tail,output,length-tail,tail);
            }
            return output;
        }

        // Compare equal-length copies of the same performance. Start at the dry
        // track's RMS and lower the common level to keep each peak below -1 dBFS.
        internal static void Match(float[][] tracks)
        {
            if(tracks==null)throw new ArgumentNullException("tracks");
            const double floor=.0001, ceiling=.89125;
            var rms=new double[tracks.Length];
            double target=ceiling;
            for(int i=0;i<tracks.Length;i++)
            {
                var track=tracks[i];
                if(track==null || track.Length==0 || track.Length!=tracks[0].Length || Array.IndexOf(tracks,track,0,i)>=0)
                    throw new ArgumentException("Expected separate equal-length audio tracks.","tracks");
                double peak=0,power=0;
                foreach(double x in track)
                {
                    power+=x*x;
                    peak=Math.Max(peak,Math.Abs(x));
                }
                if(double.IsNaN(power) || double.IsInfinity(power))
                    throw new ArgumentException("Invalid audio sample.","tracks");
                rms[i]=Math.Sqrt(power/track.Length);
                if(rms[i]<=floor)continue;
                double maxGain=i==0 || rms[0]<=floor ? 1 : 32;
                target=Math.Min(target,rms[i]*Math.Min(maxGain,ceiling/peak));
            }
            for(int i=0;i<tracks.Length;i++)
            {
                if(rms[i]<=floor)continue;
                double gain=target/rms[i];
                var track=tracks[i];
                for(int n=0;n<track.Length;n++)track[n]=(float)(track[n]*gain);
            }
        }
    }
}
