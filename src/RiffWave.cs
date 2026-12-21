using System;
using System.IO;
using System.Text;

namespace ClankLab
{
    // File I/O is only for finished takes. The audio callback never touches a stream.
    internal static class RiffWave
    {
        internal const int MaxSeconds=60;
        const int BlockFrames=16384;

        static InvalidDataException Invalid()
        {
            return new InvalidDataException(UiText.Pick(
                "Choose a valid mono WAV up to 60 seconds long (16/24-bit PCM or 32-bit float, 32–192 kHz).",
                "Выберите корректный монофайл WAV до 60 секунд (PCM 16/24 бита или float 32 бита, 32–192 кГц)."));
        }

        static void ValidateSamples(float[] samples,int length)
        {
            for(int i=0;i<length;i++)
                if(float.IsNaN(samples[i]) || float.IsInfinity(samples[i]))
                    throw new InvalidDataException(UiText.Pick("Invalid audio sample.","Недопустимое значение аудиосигнала."));
        }

        internal static void Write(string path,float[] samples,int length,int rate)
        {
            WriteFile(path,new[]{samples},rate,length);
        }

        internal static void WriteComparison(string path,float[][] tracks,int rate)
        {
            WriteFile(path,tracks,rate,null);
        }

        static void WriteFile(string path,float[][] tracks,int rate,int? singleLength)
        {
            if(rate<32000 || rate>192000)throw new ArgumentOutOfRangeException("rate");
            if(tracks==null || tracks.Length<1 || tracks.Length>4)throw new ArgumentException("tracks");
            int gap=rate/2, frames=gap*(tracks.Length-1);
            foreach(float[] track in tracks)
            {
                if(track==null)throw new ArgumentNullException("track");
                int count=singleLength ?? track.Length;
                if(count<=0 || count>track.Length || count>rate*MaxSeconds)
                    throw new ArgumentOutOfRangeException("length");
                ValidateSamples(track,count);
                frames+=count;
            }

            using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var writer=new BinaryWriter(file))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(50+frames*4);
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(18);
                writer.Write((short)3); // WAVE_FORMAT_IEEE_FLOAT
                writer.Write((short)1);
                writer.Write(rate);
                writer.Write(rate*4);
                writer.Write((short)4);
                writer.Write((short)32);
                writer.Write((short)0);
                writer.Write(Encoding.ASCII.GetBytes("fact"));
                writer.Write(4);
                writer.Write(frames);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(frames*4);

                var block=new byte[BlockFrames*4];
                byte[] silence=tracks.Length>1 ? new byte[gap*4] : null;
                for(int i=0;i<tracks.Length;i++)
                {
                    if(i!=0)writer.Write(silence);
                    int count=singleLength ?? tracks[i].Length;
                    for(int offset=0;offset<count;offset+=BlockFrames)
                    {
                        int bytes=Math.Min(BlockFrames,count-offset)*4;
                        Buffer.BlockCopy(tracks[i],offset*4,block,0,bytes);
                        writer.Write(block,0,bytes);
                    }
                }
            }
        }

        internal static float[] Read(string path,out int rate)
        {
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var reader=new BinaryReader(file))
            {
                if(file.Length<12 || reader.ReadUInt32()!=0x46464952 || reader.ReadUInt32()!=file.Length-8 ||
                    reader.ReadUInt32()!=0x45564157)throw Invalid(); // RIFF ... WAVE
                int width=0, chunks=0;
                rate=0;
                long offset=0, bytes=0;
                while(file.Position<file.Length)
                {
                    if(file.Length-file.Position<8 || ++chunks>4096)throw Invalid();
                    string id=Encoding.ASCII.GetString(reader.ReadBytes(4));
                    long size=reader.ReadUInt32();
                    long end=file.Position+size;
                    if(end>file.Length)throw Invalid();
                    if(id=="fmt ")
                    {
                        if(width!=0 || size<16)throw Invalid();
                        int format=reader.ReadUInt16();
                        if(reader.ReadUInt16()!=1)throw Invalid();
                        rate=reader.ReadInt32();
                        int speed=reader.ReadInt32();
                        width=reader.ReadUInt16();
                        int bits=reader.ReadUInt16();
                        if(rate<32000 || rate>192000 || width*8!=bits)throw Invalid();
                        bool pcm=format==1 && (bits==16 || bits==24);
                        if(!pcm && !(format==3 && bits==32))throw Invalid();
                        if(speed!=rate*width)throw Invalid();
                    }
                    else if(id=="data")
                    {
                        if(offset!=0 || size==0)throw Invalid();
                        offset=file.Position;
                        bytes=size;
                    }
                    // Skip optional metadata and word padding. Some writers omit the last pad.
                    file.Position=end==file.Length ? end : end+(size&1);
                }
                if(width==0 || offset==0 || bytes%width!=0 || bytes/width>rate*MaxSeconds)throw Invalid();
                file.Position=offset;
                var samples=new float[bytes/width];
                var block=new byte[BlockFrames*width];
                for(int i=0;i<samples.Length;i+=BlockFrames)
                {
                    int count=Math.Min(BlockFrames,samples.Length-i)*width;
                    int read=0;
                    while(read<count)
                    {
                        int n=reader.Read(block,read,count-read);
                        if(n==0)throw Invalid();
                        read+=n;
                    }
                    if(width==4)Buffer.BlockCopy(block,0,samples,i*4,count);
                    else for(int j=0;j<count;j+=width)
                    {
                        // Sign-extend the high byte of little-endian PCM24.
                        samples[i+j/width]=width==2 ? BitConverter.ToInt16(block,j)/32768f :
                            (block[j] | block[j+1]<<8 | (sbyte)block[j+2]<<16)/8388608f;
                    }
                }
                if(width==4)ValidateSamples(samples,samples.Length);
                return samples;
            }
        }
    }
}
