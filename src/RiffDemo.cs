using System;
using System.IO;

namespace ClankLab
{
    internal static class RiffDemo
    {
        static void Validate(float[] dry,int rate)
        {
            if(rate<32000 || rate>192000)throw new ArgumentOutOfRangeException("rate");
            if(dry==null || dry.Length==0 || dry.Length>rate*RiffWave.MaxSeconds)
                throw new ArgumentException("dry");
        }

        static float[][] MatchedTracks(float[] dry,int rate,params string[] ids)
        {
            var factory=Tone.Factory();
            var tracks=new float[ids.Length+1][];
            // Match adjusts gain in place, including the dry reference.
            tracks[0]=(float[])dry.Clone();
            for(int i=0;i<ids.Length;i++)
            {
                var tone=factory.Find(t=>t.Name==ids[i]);
                tracks[i+1]=RiffRender.Process(dry,dry.Length,rate,tone.Values);
            }
            RiffRender.Match(tracks);
            return tracks;
        }

        static void ExportComparison(string path,float[] dry,int rate,params string[] ids)
        {
            Validate(dry,rate);
            var tracks=MatchedTracks(dry,rate,ids);
            // The DI sets the matching level but is omitted from preset comparisons.
            var presets=new float[ids.Length][];
            Array.Copy(tracks,1,presets,0,ids.Length);
            RiffWave.WriteComparison(path,presets,rate);
        }

        internal static void ExportPair(string path,float[] dry,int rate)
        {
            ExportComparison(path,dry,rate,Tone.VoiceName,Tone.PairIIName);
        }

        internal static void ExportShape(string path,float[] dry,int rate)
        {
            ExportComparison(path,dry,rate,Tone.VoiceName,Tone.PunchName,Tone.EdgeName);
        }

        internal static void ExportSteel(string path,float[] dry,int rate)
        {
            ExportComparison(path,dry,rate,Tone.EdgeName,Tone.StageName,Tone.MonitorName);
        }

        internal static void ExportPunch(string path,float[] dry,int rate)
        {
            ExportComparison(path,dry,rate,Tone.VoiceName,Tone.PunchDIName,Tone.PunchCleanName,Tone.BrokenMidName);
        }

        internal static void Export(string directory,float[] dry,int rate)
        {
            Validate(dry,rate);
            directory=Path.GetFullPath(directory);
            if(Directory.Exists(directory) || File.Exists(directory))
                throw new IOException(UiText.Pick("Choose a new demo folder.","Выберите новую папку для демо."));
            if(!Directory.Exists(Path.GetDirectoryName(directory)))throw new DirectoryNotFoundException();

            var tracks=MatchedTracks(dry,rate,Tone.StudioName,Tone.VoiceName,Tone.MachineName);
            var names=new[]{"01-Dry.wav","02-Contour.wav","03-Pair-Booster.wav","04-Steel-Machine.wav"};
            Directory.CreateDirectory(directory);
            try
            {
                for(int i=0;i<tracks.Length;i++)
                    RiffWave.Write(Path.Combine(directory,names[i]),tracks[i],dry.Length,rate);
                RiffWave.WriteComparison(Path.Combine(directory,"05-Comparison.wav"),tracks,rate);
            }
            catch(IOException ex) { throw Incomplete(ex); }
            catch(UnauthorizedAccessException ex) { throw Incomplete(ex); }
        }

        static IOException Incomplete(Exception error)
        {
            return new IOException(UiText.Pick("Demo export incomplete. Existing files were kept.\n",
                "Экспорт демо не завершён. Уже записанные файлы сохранены.\n")+error.Message,error);
        }
    }
}
