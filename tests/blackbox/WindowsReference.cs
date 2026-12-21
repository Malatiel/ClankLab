// Compile with src/*.cs, dsp/Steel.h and dsp/Voice.h, using
// /main:ClankLab.WindowsReference and the compiler options from build.ps1.
using System;
using System.IO;

namespace ClankLab
{
    internal static class WindowsReference
    {
        const int Rate=44100, Block=64, Frames=3000*Block;

        static void Note(float[] data,double start,double hz,double level)
        {
            int offset=(int)Math.Round(start*Rate);
            for(int i=0;i<Rate/2;i++)
            {
                double t=(double)i/Rate, phase=2*Math.PI*t;
                double stringTone=Math.Sin(hz*phase)+.35*Math.Sin(2*hz*phase)+.17*Math.Sin(5*hz*phase);
                double attack=.19*Math.Sin(2750*phase)+.075*Math.Sin(5000*phase);
                double envelope=Math.Min(1,t/.0008)*Math.Min(1,(.5-t)/.015);
                data[offset+i]+=(float)(level*envelope*(stringTone*Math.Exp(-9*t)+attack*Math.Exp(-130*t)));
            }
        }

        static float[] Riff()
        {
            var data=new float[Frames];
            // Exercise the initial fade, a sustained low A, repeated accents and softer notes.
            Note(data,.008,55,.07);
            Note(data,.35,27.5,.32);
            Note(data,.87,41.203,.19);
            Note(data,.98,41.203,.075);
            Note(data,1.10,55,.26);
            Note(data,1.25,73.416,.11);
            Note(data,1.41,110,.28);
            Note(data,1.49,110,.055);
            Note(data,1.64,30.868,.21);

            // A one-second logarithmic sweep through both crossovers and the high cut.
            double slope=Math.Log(10000.0/25);
            for(int i=0;i<Rate;i++)
            {
                double t=(double)i/Rate;
                double phase=2*Math.PI*25*(Math.Exp(slope*t)-1)/slope;
                double fade=Math.Min(1,Math.Min(t,1-t)*100);
                data[2*Rate+Rate/4+i]=(float)(.09*fade*Math.Sin(phase));
            }
            // Isolated transients of both polarities with silence between them and at the end.
            data[7*Rate/2]=.46f;
            data[15*Rate/4]=-.33f;
            data[4*Rate]=.012f;
            return data;
        }

        static int Main(string[] args)
        {
            if(args.Length!=1)
            {
                Console.Error.WriteLine("Usage: WindowsReference.exe <new reference file>");
                return 2;
            }
            var factory=Tone.Factory();
            string[] names={Tone.StudioName,Tone.StudioName,Tone.VoiceName,Tone.StageName,
                            Tone.PunchDIName,Tone.PunchCleanName,Tone.BrokenMidName};
            var riff=Riff();
            var input=new float[Block];
            var output=new float[Block];
            using(var writer=new BinaryWriter(new FileStream(args[0],FileMode.CreateNew,FileAccess.Write)))
            {
                // Little-endian header, then mono float32 input and outputs in slot order.
                writer.Write(System.Text.Encoding.ASCII.GetBytes("CL26"));
                writer.Write(Rate);
                writer.Write(Frames);
                writer.Write(names.Length);
                foreach(float sample in riff)writer.Write(sample);
                for(int slot=0;slot<names.Length;slot++)
                {
                    var tone=factory.Find(t=>t.Name==names[slot]);
                    if(tone==null || tone.Values[11]!=-24)
                        throw new InvalidOperationException("Missing preset or unexpected output trim for "+names[slot]);
                    var processor=new Processor(Rate,tone.Values,slot==0);
                    for(int i=0;i<Frames;i+=Block)
                    {
                        Array.Copy(riff,i,input,0,Block);
                        processor.Process(input,output,Block);
                        foreach(float sample in output)writer.Write(sample);
                    }
                }
            }
            return 0;
        }
    }
}
