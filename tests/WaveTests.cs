using System;
using System.Threading;

namespace ClankLab
{
    internal static unsafe class WaveTests
    {
        private static void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException("Wave: " + message);
        }

        public static void Run()
        {
            var transport=new RiffTransport(48000,new Processor(48000,Tone.Factory()[0].Values,false));
            var input=new[]{.3f,.4f};
            var output=new float[2];
            transport.Record();
            Check(!WaveEngine.ProcessBlock(transport.Process,input,output,2,0x10),"do not overwrite queued audio");
            Check(WaveEngine.ProcessBlock(transport.Process,input,output,1,0),"free output accepts the next block");
            var take=transport.Stop();
            Check(take.Length==3 && take.Samples[1]==.4f && take.Samples[2]==.3f,
                "a busy output does not drop the recorded input block");

            // Different left/right data makes an accidental stereo sum easy to detect.
            short[] stereo = { 16384, -32768, 0, 32767, -16384, 0 };
            float[] mono = { 0, 0, 0.25f };
            fixed (short* p = stereo)
            {
                WaveEngine.Decode(p, 2, 2, 1, mono);
                Check(mono[0] == -1 && mono[1] == 32767f / 32768 && mono[2] == 0.25f, "channel 2, short block");
                WaveEngine.Decode(p, 3, 2, 0, mono);
                Check(mono[0] == 0.5f && mono[1] == 0 && mono[2] == -0.5f, "channel 1");
                short[] otherChannel = { 32767, 0, -32768, 0, 1010, 0 };
                fixed(short* q=otherChannel) WaveEngine.Decode(q,3,2,1,mono);
                var guitarOut = new float[3];
                new Processor(48000,Tone.Factory()[0].Values,false).Process(mono,guitarOut,3);
                Check(mono[0]==0 && mono[1]==0 && mono[2]==0 && guitarOut[0]==0 && guitarOut[1]==0 && guitarOut[2]==0,
                    "channel 1 cannot leak into processed instrument input 2");
                WaveEngine.Decode(p, 3, 1, 0, mono);
                Check(mono[0] == 0.5f && mono[1] == -1 && mono[2] == 0, "mono");

                WaveEngine.Encode(new float[] { 0.5f, -0.5f, 0.125f }, 2, p);
                Check(stereo[0] == 16384 && stereo[1] == 16384 && stereo[2] == -16384 &&
                    stereo[3] == -16384 && stereo[4] == -16384, "dual mono, no write past end");
                WaveEngine.Encode(new float[] { 2, -2, 1 }, 3, p);
                Check(stereo[0] == 32767 && stereo[2] == -32768 && stereo[5] == 32767, "clamping");
                WaveEngine.Encode(new float[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity }, 3, p);
                foreach (short sample in stereo) Check(sample == 0, "non-finite sample");
            }

            // Round-trip every possible PCM16 bit pattern, including both rails.
            short[] data = new short[65536 * 2];
            float[] decoded = new float[65536];
            for (int i = 0; i < decoded.Length; i++) data[i] = (short)(i + short.MinValue);
            fixed (short* p = data)
            {
                WaveEngine.Decode(p, decoded.Length, 1, 0, decoded);
                WaveEngine.Encode(decoded, decoded.Length, p);
            }
            for (int i = 0; i < decoded.Length; i++)
                Check(data[i * 2] == i + short.MinValue && data[i * 2] == data[i * 2 + 1], "PCM16 round trip");

            bool invalidOutput = false;
            try { new WaveEngine(-1); }
            catch (ArgumentOutOfRangeException) { invalidOutput = true; }
            Check(invalidOutput, "refuse default output");

            using (var engine = new WaveEngine(0))
            {
                bool badDevice = false;
                try { engine.Start("-1", 0, 48000, 256, IntPtr.Zero, hz=>delegate { }); }
                catch (ArgumentException) { badDevice = true; }
                Check(badDevice, "refuse WAVE_MAPPER");
                bool badChannel = false;
                try { engine.Start("0", 2, 48000, 256, IntPtr.Zero, hz=>delegate { }); }
                catch (ArgumentException) { badChannel = true; }
                Check(badChannel, "reject channel 3");
                engine.Dispose();
                bool closed = false;
                try { engine.Start("0", 0, 48000, 256, IntPtr.Zero, hz=>delegate { }); }
                catch (ObjectDisposedException) { closed = true; }
                Check(closed, "do not reopen disposed stream");
            }

            bool originalLanguage = UiText.Russian;
            try
            {
                UiText.Russian = false;
                CheckMissingDevice("Device disconnected. Refresh the device list.");
                UiText.Russian = true;
                CheckMissingDevice("Устройство отключено. Обновите список устройств.");
            }
            finally { UiText.Russian = originalLanguage; }
        }

        private static void CheckMissingDevice(string expectedError)
        {
            // An impossible explicit index must fail before any device is opened.
            using (var missing = new WaveEngine(int.MaxValue))
            {
                bool called = false;
                missing.Start("2147483647", 1, 48000, 256, IntPtr.Zero, hz=>delegate { called = true; });
                Check(SpinWait.SpinUntil(delegate { return missing.Error != null; }, 3000), "worker error propagation");
                Check(!called && missing.Error == expectedError, "missing device never starts audio; localized error");
            }
        }
    }
}
