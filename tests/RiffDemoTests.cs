using System;
using System.IO;
using System.Linq;

namespace ClankLab
{
    internal static class RiffDemoTests
    {
        static void Check(bool ok,string detail)
        {
            if(!ok)throw new InvalidOperationException("Riff demo: "+detail);
        }

        static void RefuseExisting(string path,float[] dry,int rate)
        {
            try { RiffDemo.Export(path,dry,rate); }
            catch(IOException) { return; }
            throw new InvalidOperationException("Export reused an existing demo folder.");
        }

        static double CheckMatchedTrack(float[] track,float[] reference)
        {
            double rms=Math.Sqrt(track.Average(x=>(double)x*x));
            double gain=rms/Math.Sqrt(reference.Average(x=>(double)x*x));
            for(int j=0;j<track.Length;j++)
                Check(Math.Abs(track[j]-gain*reference[j])<1e-6 && Math.Abs(track[j])<=.891251,
                    "wrong preset, alignment or peak headroom");
            return rms;
        }

        static void ComparePresets(string scratch,float[] dry,int rate,Action<string,float[],int> export,params string[] ids)
        {
            string path=Path.Combine(scratch,"comparison-"+Guid.NewGuid().ToString("N")+".wav");
            var original=(float[])dry.Clone();
            try
            {
                export(path,dry,rate);
                Check(dry.SequenceEqual(original),"matching presets changed the DI");
                int hz;
                var wav=RiffWave.Read(path,out hz);
                int length=dry.Length,gap=rate/2;
                Check(hz==rate && wav.Length==ids.Length*length+(ids.Length-1)*gap,"comparison WAV rate or length");
                for(int i=1;i<ids.Length;i++)
                    Check(wav.Skip(i*(length+gap)-gap).Take(gap).All(x=>x==0),"comparison WAV gap");
                var factory=Tone.Factory();
                double target=0;
                for(int i=0;i<ids.Length;i++)
                {
                    var track=wav.Skip(i*(length+gap)).Take(length).ToArray();
                    var reference=RiffRender.Process(original,length,rate,factory.Find(t=>t.Name==ids[i]).Values);
                    double rms=CheckMatchedTrack(track,reference);
                    if(i==0)target=rms;
                    Check(rms>0 && Math.Abs(target-rms)<1e-6,"unmatched comparison level for "+ids[i]);
                }
                bool refused=false;
                try { export(path,new float[64],rate); }
                catch(IOException) { refused=true; }
                Check(refused && RiffWave.Read(path,out hz).SequenceEqual(wav),"comparison WAV overwrite");
            }
            finally { if(File.Exists(path))File.Delete(path); }
        }

        internal static void Run(string scratch)
        {
            const int rate=44100;
            string path=Path.Combine(scratch,"demo-"+Guid.NewGuid().ToString("N"));
            string[] names={"01-Dry.wav","02-Contour.wav","03-Pair-Booster.wav","04-Steel-Machine.wav","05-Comparison.wav"};
            var dry=new float[4097];
            for(int i=0;i<dry.Length;i++)
                dry[i]=(float)(.22*Math.Sin(i*.012)+.09*Math.Sin(i*.74)*Math.Exp(-i/700.0));
            dry[0]=.97f;
            foreach(int hz in new[]{rate,48000,192000})
            {
                ComparePresets(scratch,dry,hz,RiffDemo.ExportPair,Tone.VoiceName,Tone.PairIIName);
                ComparePresets(scratch,dry,hz,RiffDemo.ExportShape,Tone.VoiceName,Tone.PunchName,Tone.EdgeName);
                ComparePresets(scratch,dry,hz,RiffDemo.ExportSteel,Tone.EdgeName,Tone.StageName,Tone.MonitorName);
                ComparePresets(scratch,dry,hz,RiffDemo.ExportPunch,Tone.VoiceName,Tone.PunchDIName,Tone.PunchCleanName,Tone.BrokenMidName);
            }
            var original=(float[])dry.Clone();
            try
            {
                Directory.CreateDirectory(path);
                RefuseExisting(path,dry,rate);
                Check(Directory.GetFileSystemEntries(path).Length==0,"wrote into an existing empty folder");
                Directory.Delete(path);
                RiffDemo.Export(path,dry,rate);
                Check(dry.SequenceEqual(original),"matching the demo changed the input");
                Check(Directory.GetFileSystemEntries(path).Length==5,"unexpected demo content");
                RefuseExisting(path,new float[64],rate);
                int hz;
                var combined=RiffWave.Read(Path.Combine(path,names[4]),out hz);
                Check(hz==rate && combined.Length==4*dry.Length+3*(rate/2),"comparison layout");
                var factory=Tone.Factory();
                var ids=new[]{Tone.StudioName,Tone.VoiceName,Tone.MachineName};
                double target=0;
                for(int i=0;i<4;i++)
                {
                    var track=RiffWave.Read(Path.Combine(path,names[i]),out hz);
                    Check(hz==rate && track.Length==dry.Length,"export length or rate changed");
                    int start=i*(dry.Length+rate/2);
                    Check(track.SequenceEqual(combined.Skip(start).Take(track.Length)),"comparison order");
                    var reference=i==0 ? original :
                        RiffRender.Process(original,original.Length,rate,factory.Find(t=>t.Name==ids[i-1]).Values);
                    double rms=CheckMatchedTrack(track,reference);
                    if(i==0)target=rms;
                    Check(rms>0 && Math.Abs(target-rms)<1e-6,"unmatched demo levels");
                }
            }
            finally
            {
                if(Directory.Exists(path))
                {
                    foreach(var name in names)File.Delete(Path.Combine(path,name));
                    Directory.Delete(path);
                }
            }
            Console.WriteLine("PASS  Pair, Shape, Steel and Punch comparisons and five demo WAVs, factory presets, matched levels, sequence and overwrite protection");
        }
    }
}
