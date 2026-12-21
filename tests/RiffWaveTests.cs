using System;
using System.IO;
using System.Text;

namespace ClankLab
{
    internal static class RiffWaveTests
    {
        static void Check(bool ok,string reason)
        {
            if(!ok)throw new InvalidOperationException("Riff WAV: "+reason);
        }

        static void Reject(string path)
        {
            int rate;
            try { RiffWave.Read(path,out rate); }
            catch(InvalidDataException) { return; }
            throw new InvalidOperationException("Riff WAV accepted a malformed file.");
        }

        static void Pcm(string path,int bits,byte[] samples)
        {
            using(var file=new BinaryWriter(File.Create(path)))
            {
                int width=bits/8;
                file.Write(Encoding.ASCII.GetBytes("RIFF"));
                file.Write(46+samples.Length+(samples.Length&1));
                file.Write(Encoding.ASCII.GetBytes("WAVEJUNK"));
                file.Write(1);
                file.Write((short)0); // Odd-sized metadata chunk with a pad byte.
                file.Write(Encoding.ASCII.GetBytes("fmt "));
                file.Write(16);
                file.Write((short)1);
                file.Write((short)1);
                file.Write(44100);
                file.Write(44100*width);
                file.Write((short)width);
                file.Write((short)bits);
                file.Write(Encoding.ASCII.GetBytes("data"));
                file.Write(samples.Length);
                file.Write(samples);
                if((samples.Length&1)!=0)file.Write((byte)0);
            }
        }

        internal static void Run(string scratch)
        {
            string path=Path.Combine(scratch,"riff-"+Guid.NewGuid().ToString("N")+".wav");
            try
            {
                int rate;
                bool refused=false;
                try { RiffWave.Write(path,new[]{float.PositiveInfinity},1,48000); }
                catch(InvalidDataException) { refused=true; }
                Check(refused && !File.Exists(path),"refuse non-finite data before creating a file");
                refused=false;
                try { RiffWave.Write(path,new[]{1f},2,48000); }
                catch(ArgumentOutOfRangeException) { refused=true; }
                Check(refused && !File.Exists(path),"refuse a length outside the take");

                var input=new float[32772];
                for(int i=0;i<input.Length;i++)input[i]=(float)Math.Sin(i*0.25);
                input[0]=-1.125f;
                input[input.Length-1]=float.NaN;
                int count=input.Length-1;
                RiffWave.Write(path,input,count,192000);
                refused=false;
                try { RiffWave.Write(path,input,1,48000); }
                catch(IOException) { refused=true; }
                Check(refused,"prevent overwriting an existing take");
                float[] output=RiffWave.Read(path,out rate);
                Check(rate==192000 && output.Length==count,"preserve rate and recorded span");
                for(int i=0;i<count;i++)Check(output[i]==input[i],"lossless float round trip");
                byte[] wav=File.ReadAllBytes(path);
                Check(BitConverter.ToInt32(wav,4)==wav.Length-8 && BitConverter.ToInt16(wav,20)==3 &&
                    BitConverter.ToInt16(wav,22)==1 && BitConverter.ToInt16(wav,34)==32 &&
                    Encoding.ASCII.GetString(wav,38,4)=="fact" && BitConverter.ToInt32(wav,46)==count,
                    "mono IEEE float with correct RIFF and fact sizes");
                foreach(int offset in new[]{0,8,16,22,24,28,32,34,54})
                {
                    wav[offset]^=0xff;
                    File.WriteAllBytes(path,wav);
                    Reject(path);
                    wav[offset]^=0xff;
                }
                BitConverter.GetBytes(float.NaN).CopyTo(wav,wav.Length-4);
                File.WriteAllBytes(path,wav);
                Reject(path);
                File.WriteAllBytes(path,new byte[9]);
                Reject(path);

                Pcm(path,16,new byte[]{0,128,255,127});
                output=RiffWave.Read(path,out rate);
                Check(rate==44100 && output.Length==2 && output[0]==-1 && output[1]==32767/32768f,"PCM16");
                Pcm(path,24,new byte[]{0,0,128,255,255,255,255,255,127});
                output=RiffWave.Read(path,out rate);
                Check(output.Length==3 && output[0]==-1 && output[1]==-1/8388608f &&
                    output[2]==8388607/8388608f,"PCM24 sign and padding");
                Pcm(path,24,new byte[4]);
                Reject(path);
                Pcm(path,16,new byte[2*44100*60]);
                Check(RiffWave.Read(path,out rate).Length==44100*60,"accept a full minute");
                Pcm(path,16,new byte[2*(44100*60+1)]);
                Reject(path);
                File.Delete(path);
                RiffWave.WriteComparison(path,new[]{new[]{1f,0.5f},new[]{0.2f},new[]{-0.8f},new[]{-1f}},32000);
                output=RiffWave.Read(path,out rate);
                Check(rate==32000 && output.Length==48005 && output[0]==1 && output[1]==0.5f &&
                    output[16002]==0.2f && output[32003]==-0.8f && output[48004]==-1f,
                    "comparison order, half-second gaps and no trailing gap");
                for(int i=2;i<16002;i++)Check(output[i]==0,"silent comparison gap");
            }
            finally { if(File.Exists(path))File.Delete(path); }
            Console.WriteLine("PASS  Riff WAV lossless DI, PCM import, file bounds and overwrite protection");
        }
    }
}
