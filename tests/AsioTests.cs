using System;
using System.Runtime.InteropServices;

namespace ClankLab
{
    internal static class AsioTests
    {
        static void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException("ASIO: " + description);
        }

        public static unsafe void Run()
        {
            LocalizedErrors();
            Check(IntPtr.Size == 8 && Marshal.SizeOf(typeof(AsioBuffer)) == 24, "buffer layout");
            Check(Marshal.SizeOf(typeof(AsioChannel)) == 52, "channel layout");
            Check((int)Marshal.OffsetOf(typeof(AsioChannel), "Type") == 16, "channel type offset");
            Check((int)Marshal.OffsetOf(typeof(AsioChannel), "Name") == 20, "native channel name offset");
            var capture = new AsioChannel { Type = 18, Channel = 1, Input = 1 };
            const string label = "Loopback 2";
            for (int i = 0; i < label.Length; ++i) capture.Name[i] = (byte)label[i];
            bool loopback = false;
            try { capture.Validate(); }
            catch (InvalidOperationException) { loopback = true; }
            Check(loopback, "loopback identified by channel name under a generic driver");
            capture.Input = 0;
            capture.Validate();
            capture.Input = 1;
            for (int i = 0; i < 32; ++i) capture.Name[i] = (byte)'A';
            capture.Validate(); // Non-terminated native names must not read beyond the struct.
            Check(AsioEngine.Stalled(1000, 6000), "loss of driver callbacks");
            Check(!AsioEngine.Stalled(int.MaxValue - 50, int.MinValue + 50), "tick count overflow");
            Check(AsioEngine.SelectFrames(128, 16, 1024, 256, -1) == 128, "power of two");
            Check(AsioEngine.SelectFrames(127, 16, 1024, 256, -1) == 256, "unsupported quantum");
            Check(AsioEngine.SelectFrames(144, 48, 768, 192, 48) == 144, "step");
            Check(AsioEngine.SelectFrames(96, 48, 768, 192, 0) == 192, "fixed buffer");

            // Hand-encoded input for both sides of the native double buffer.
            int* raw = stackalloc int[4];
            raw[0] = unchecked((int)0x80000000); raw[1] = 0x40000000;
            raw[2] = 0x20000000; raw[3] = 0;
            short* left = stackalloc short[4];
            short* right = stackalloc short[4];
            for (int i = 0; i < 4; i++) left[i] = right[i] = 42;
            AsioBuffer[] banks = {
                new AsioBuffer { A = (IntPtr)raw, B = (IntPtr)(raw + 2) },
                new AsioBuffer { A = (IntPtr)left, B = (IntPtr)(left + 2) },
                new AsioBuffer { A = (IntPtr)right, B = (IntPtr)(right + 2) }
            };
            AsioStream stream = new AsioStream(banks, new int[] {18,16,16}, 2,
                delegate(float[] input, float[] output, int count) { Array.Copy(input, output, count); });
            // A driver may supply stale data in the first bank after Start.
            stream.Render(0);
            Check(left[0] == 0 && right[1] == 0 && left[2] == 42, "first callback must discard invalid input");
            left[0] = right[0] = 42;
            stream.Render(1);
            Check(left[2] == 8192 && right[2] == 8192 && left[3] == 0 && right[3] == 0, "mono mirrored");
            Check(left[0] == 42 && right[0] == 42, "bank isolation");
            stream.Render(0);
            Check(left[0] == short.MinValue && right[1] == 16384, "signed PCM");
            stream.Silence(0);
            Check(left[0] == 0 && right[1] == 0 && left[2] == 8192, "mute on fault");
            foreach (int type in new int[] {16,17,18,19,20,24,25,26,27})
            {
                byte[] scratch = new byte[8 * 8];
                float[] test = { -2, -0.5f, 0, 0.25f, 1, 2, float.NaN, float.PositiveInfinity };
                float[] want = { -1, -0.5f, 0, 0.25f, 1, 1, 0, 0 };
                float[] roundTrip = new float[test.Length];
                fixed (byte* bytes = scratch)
                {
                    AsioPcm.Write((IntPtr)bytes, type, test);
                    AsioPcm.Read((IntPtr)bytes, type, roundTrip);
                    for (int i = 0; i < want.Length; i++)
                        Check(Math.Abs(roundTrip[i] - want[i]) < 0.00004, "PCM round trip " + type);
                    if (type == 17) Check(bytes[5] == 0xc0 && bytes[11] == 0x20, "packed PCM24 LE");
                    if (type == 27) Check(((int*)bytes)[3] == 0x200000, "24 in 32 LSB");
                }
            }
            bool rejected = false;
            using (AsioEngine engine = new AsioEngine())
            {
                try { engine.Start("", 1, 48000, 128, IntPtr.Zero, hz=>delegate { }); }
                catch (ArgumentException) { rejected = true; }
            }
            Check(rejected, "empty driver name");
            StreamingInstrument();
        }

        static void LocalizedErrors()
        {
            bool originalLanguage = UiText.Russian;
            try
            {
                foreach (bool russian in new[] { false, true })
                {
                    UiText.Russian = russian;
                    string message = null;
                    try { AsioPcm.Validate(-1); }
                    catch (NotSupportedException ex) { message = ex.Message; }
                    Check(message == (russian ? "Формат ASIO не поддерживается: -1" : "Unsupported ASIO sample format: -1"),
                        "localized format error includes the driver value");
                    Check(AudioRoute.IsMonitor("Стерео микшер") && AudioRoute.IsMonitor("Loopback 1"),
                        "driver channel names are recognized independently of the UI language");
                }
            }
            finally { UiText.Russian = originalLanguage; }
        }

        static unsafe void StreamingInstrument()
        {
            const int size=128;
            int* input=stackalloc int[size*2];
            int* left=stackalloc int[size*2];
            int* right=stackalloc int[size*2];
            var banks=new[] {
                new AsioBuffer { Input=1, Channel=1, A=(IntPtr)input, B=(IntPtr)(input+size) },
                new AsioBuffer { Channel=0, A=(IntPtr)left, B=(IntPtr)(left+size) },
                new AsioBuffer { Channel=1, A=(IntPtr)right, B=(IntPtr)(right+size) }
            };
            int[] k=Tone.Factory()[0].Values;
            // Reference level for the fixed PCM32 peak bounds below, independent
            // of the quieter headphone defaults. Also test the actual preset.
            int defaultLevel=k[11];
            k[11]=-9;
            var dsp=new Processor(48000,k,false);
            var stream=new AsioStream(banks,new[]{18,18,18},size,dsp.Process);
            int peak=0;
            for(int block=0;block<400;block++)
            {
                if(block==250)dsp.Change(k,true);
                int start=(block%2)*size;
                for(int i=start;i<start+size;i++)
                {
                    // A non-zero pattern in the destination must never feed the processor.
                    left[i]=0x12345678;right[i]=-0x12345678;
                    input[i]=block<30 ? 0 : (int)(1e8*Math.Sin(i*2*Math.PI*2250/48000));
                }
                stream.Render(block%2);
                for(int i=start;i<start+size;i++)
                {
                    Check(left[i]==right[i],"instrument signal centered in both outputs");
                    if(block<30) Check(left[i]==0,"no output data fed to a silent input");
                    if(block>=30 && block<50) peak=Math.Max(peak,Math.Abs(left[i]));
                    if(block>=380) Check(Math.Abs(left[i]-input[i]*Math.Pow(10,k[11]/20.0))<30,
                        "steady bypass includes master volume and no DSP tone");
                }
            }
            Check(peak>40000000 && peak<1900000000,"full PCM32 path reaches the attack processor");
            k[11]=defaultLevel;
            dsp.Change(k,true);
            for(int block=0;block<100;block++)stream.Render(block%2);
            for(int i=0;i<2*size;i++)
                Check(left[i]==right[i] && Math.Abs(left[i]-input[i]*Math.Pow(10,defaultLevel/20.0))<30,
                    "both PCM32 channels follow the quieter default output");
        }
    }
}
