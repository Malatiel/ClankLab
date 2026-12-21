using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

namespace ClankLab
{
    // The WinMM path is for devices without ASIO. Only this worker owns native
    // audio buffers. The UI can request shutdown even if a driver stops responding.
    internal sealed unsafe class WaveEngine : IAudioEngine
    {
        private const uint CallbackEvent = 0x50000, Done = 1, InQueue = 0x10;
        private const int Slots = 6;
        private readonly int outputIndex;
        private Thread worker;
        private volatile bool stopping;
        private volatile string statusEnglish = "Windows MME", statusRussian = "Windows MME";
        private volatile string error;
        public string Status { get { return UiText.Pick(statusEnglish, statusRussian); } }
        public string Error { get { return error; } }

        public WaveEngine(int outputIndex)
        {
            if (outputIndex < 0) throw new ArgumentOutOfRangeException("outputIndex");
            this.outputIndex = outputIndex;
        }

        public static string[] Inputs() { return Names(true); }
        public static string[] Outputs() { return Names(false); }

        private static string[] Names(bool input)
        {
            int count = input ? waveInGetNumDevs() : waveOutGetNumDevs();
            string[] devices = new string[count];
            for (int i = 0; i < count; i++)
            {
                Caps caps;
                // WAVEOUTCAPSW ends with dwSupport, WAVEINCAPSW omits it.
                int rc = input ? waveInGetDevCapsW((IntPtr)i, out caps, 80)
                               : waveOutGetDevCapsW((IntPtr)i, out caps, 84);
                devices[i] = rc == 0 ? caps.Name : UiText.Pick("Unavailable (", "Недоступно (") + (i + 1) + ")";
            }
            return devices;
        }

        public void Start(string device, int channel, int sampleRate, int frames, IntPtr hwnd, CreateProcessor createProcessor)
        {
            if (stopping) throw new ObjectDisposedException("WaveEngine");
            if (worker != null) throw new InvalidOperationException(UiText.Pick("The Windows MME stream is already running.", "Поток Windows MME уже запущен."));
            int index;
            if (!int.TryParse(device, NumberStyles.None, CultureInfo.InvariantCulture, out index) || index < 0)
                throw new ArgumentException(UiText.Pick("Select an audio input.", "Выберите аудиовход."), "device");
            if (channel < 0 || channel > 1) throw new ArgumentOutOfRangeException("channel");
            if (sampleRate < 8000 || sampleRate > 192000) throw new ArgumentOutOfRangeException("sampleRate");
            if (frames < 1 || frames > 8192) throw new ArgumentOutOfRangeException("frames");
            if (createProcessor == null) throw new ArgumentNullException("createProcessor");
            AudioProcess process = createProcessor(sampleRate);

            // MME often delivers an entire ~10 ms driver period at once.
            int block = Math.Max(frames, sampleRate / 100);
            statusEnglish = "Windows MME • starting…";
            statusRussian = "Windows MME • запуск…";
            worker = new Thread(new ThreadStart(delegate { Run(index, channel, sampleRate, block, process); }));
            worker.Name = "ClankLab MME";
            worker.IsBackground = true;
            worker.Priority = ThreadPriority.AboveNormal;
            worker.Start();
        }

        public void Dispose()
        {
            stopping = true;
            if (worker != null && worker != Thread.CurrentThread && worker.IsAlive) worker.Join(100);
        }

        private void Run(int index, int channel, int rate, int block, AudioProcess process)
        {
            Port capture = new Port(true);
            Port playback = new Port(false);
            using (var ready = new AutoResetEvent(false))
            {
                bool eventHeld = false;
                try
                {
                    if (stopping) return;
                    if (index >= waveInGetNumDevs() || outputIndex >= waveOutGetNumDevs())
                        throw new InvalidOperationException(UiText.Pick("Device disconnected. Refresh the device list.", "Устройство отключено. Обновите список устройств."));
                    ready.SafeWaitHandle.DangerousAddRef(ref eventHeld);
                    capture.Open(index, rate, block, ready.SafeWaitHandle.DangerousGetHandle(), channel == 0);
                    if (stopping) return;
                    playback.Open(outputIndex, rate, block, IntPtr.Zero, false);
                    if (stopping) return;
                    Check(waveInStart(capture.Handle), "start input", "запуск входа");
                    statusEnglish = "Windows MME • " + rate + " Hz • " + block + " samples";
                    statusRussian = "Windows MME • " + rate + " Гц • " + block + " сэмпл.";
                    Pump(capture, playback, ready, channel, block, process);
                }
                catch (Exception ex)
                {
                    // This is the worker boundary, including the caller's DSP callback.
                    if (!stopping) error = ex.Message;
                }
                finally
                {
                    int inputError = capture.Close();
                    int outputError = playback.Close();
                    // A broken driver that refused to close may still signal its event.
                    if (eventHeld && capture.Handle == IntPtr.Zero) ready.SafeWaitHandle.DangerousRelease();
                    if (error == null && (inputError != 0 || outputError != 0))
                        error = UiText.Pick("Could not release the Windows MME device (", "Не удалось освободить устройство Windows MME (") + inputError + "/" + outputError + ").";
                }
            }
        }

        private void Pump(Port input, Port output, AutoResetEvent ready, int channel, int block, AudioProcess process)
        {
            var dry = new float[block];
            var wet = new float[block];
            int read = 0, write = 0;
            int lastInput = Environment.TickCount, lastOutput = lastInput;
            bool prime = true;
            while (!stopping)
            {
                ready.WaitOne(20);
                while (!stopping && (input.Buffers[read]->Flags & Done) != 0)
                {
                    Header* src = input.Buffers[read];
                    int count = (int)Math.Min(src->Recorded, src->Length) / (input.Channels * 2);
                    if (count > 0) Decode((short*)src->Data, count, input.Channels, channel, dry);
                    src->Recorded = 0;
                    Check(waveInAddBuffer(input.Handle, src, sizeof(Header)), "requeue input buffer", "повторное чтение");
                    read = (read + 1) % Slots;
                    if (count == 0) break;
                    lastInput = Environment.TickCount;
                    if (prime)
                    {
                        // One silent block keeps the output fed between input callbacks.
                        output.Write(write, wet, block);
                        write++;
                        prime = false;
                    }
                    if (!ProcessBlock(process, dry, wet, count, output.Buffers[write]->Flags)) break;
                    if (stopping) return;
                    output.Write(write, wet, count);
                    write = (write + 1) % Slots;
                    lastOutput = Environment.TickCount;
                }
                int now = Environment.TickCount;
                if (unchecked(now - lastInput) > 2500 || unchecked(now - lastOutput) > 2500)
                    throw new InvalidOperationException(UiText.Pick("The Windows MME device is not responding. Check its connection.", "Нет ответа от аудиоустройства Windows MME. Проверьте подключение."));
            }
        }

        internal static bool ProcessBlock(AudioProcess process, float[] dry, float[] wet, int count, uint outputFlags)
        {
            // The input clock drives recording. A busy output can only skip monitoring.
            process(dry, wet, count);
            return (outputFlags & InQueue) == 0;
        }

        internal static void Decode(short* pcm, int count, int channels, int channel, float[] mono)
        {
            for (int i = 0; i < count; i++) mono[i] = pcm[i * channels + channel] / 32768f;
        }

        internal static void Encode(float[] mono, int count, short* pcm)
        {
            for (int i = 0; i < count; i++)
            {
                float v = mono[i];
                short sample = float.IsNaN(v) || float.IsInfinity(v) ? (short)0 :
                    v >= 1 ? short.MaxValue : v <= -1 ? short.MinValue :
                    (short)Math.Min(32767, (int)(v * 32768f + (v >= 0 ? 0.5f : -0.5f)));
                pcm[i * 2] = pcm[i * 2 + 1] = sample;
            }
        }

        private static void Check(int rc, string taskEnglish, string taskRussian)
        {
            if (rc == 0) return;
            string reason = rc == 4 ? UiText.Pick("The device is busy.", "Устройство занято.") :
                rc == 32 ? UiText.Pick("Unsupported format. Check the channel and sample rate.", "Формат не поддерживается. Проверьте канал и частоту.") :
                rc == 2 ? UiText.Pick("Device disconnected.", "Устройство отключено.") : UiText.Pick("Check the device and Windows permissions.", "Проверьте устройство и разрешения Windows.");
            throw new InvalidOperationException("Windows MME (" + UiText.Pick(taskEnglish, taskRussian) + ", " + rc + "). " + reason);
        }

        private sealed class Port
        {
            private readonly bool input;
            public readonly Header*[] Buffers = new Header*[Slots];
            public IntPtr Handle;
            public int Channels = 2;

            public Port(bool input) { this.input = input; }

            public void Open(int index, int rate, int block, IntPtr signal, bool allowMono)
            {
                Format format = new Format(rate, Channels);
                IntPtr handle;
                if (input)
                {
                    int result = waveInOpen(out handle, index, ref format, signal, IntPtr.Zero, CallbackEvent);
                    if (result == 32 && allowMono)
                    {
                        Channels = 1;
                        format = new Format(rate, Channels);
                        result = waveInOpen(out handle, index, ref format, signal, IntPtr.Zero, CallbackEvent);
                    }
                    Check(result, "open input", "вход");
                }
                else Check(waveOutOpen(out handle, index, ref format, IntPtr.Zero, IntPtr.Zero, 0), "open output", "выход");
                Handle = handle;

                int bytes = block * Channels * 2;
                for (int i = 0; i < Slots; i++)
                {
                    Header* p = (Header*)Marshal.AllocHGlobal(sizeof(Header) + bytes);
                    Buffers[i] = p;
                    *p = new Header { Data = (IntPtr)(p + 1), Length = (uint)bytes };
                    if (input)
                    {
                        Check(waveInPrepareHeader(Handle, p, sizeof(Header)), "prepare input buffer", "подготовка входа");
                        Check(waveInAddBuffer(Handle, p, sizeof(Header)), "queue input buffer", "чтение");
                    }
                    else Check(waveOutPrepareHeader(Handle, p, sizeof(Header)), "prepare output buffer", "подготовка выхода");
                }
            }

            public void Write(int slot, float[] samples, int count)
            {
                Header* p = Buffers[slot];
                Encode(samples, count, (short*)p->Data);
                p->Length = (uint)(count * 4);
                Check(waveOutWrite(Handle, p, sizeof(Header)), "write output", "вывод");
            }

            public int Close()
            {
                if (Handle == IntPtr.Zero) return 0;
                int error = input ? waveInReset(Handle) : waveOutReset(Handle);
                foreach (Header* p in Buffers)
                {
                    if (p == null) continue;
                    int result = input ? waveInUnprepareHeader(Handle, p, sizeof(Header))
                                       : waveOutUnprepareHeader(Handle, p, sizeof(Header));
                    if (result == 0) Marshal.FreeHGlobal((IntPtr)p);
                    else if (error == 0) error = result; // Native memory may still be in use.
                }
                int closed = input ? waveInClose(Handle) : waveOutClose(Handle);
                if (closed == 0) Handle = IntPtr.Zero;
                return closed == 0 ? error : closed;
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Caps
        {
            public ushort Manufacturer, Product;
            public uint Version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            public uint Formats;
            public ushort Channels, Reserved;
            public uint Support;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        private struct Format
        {
            public ushort Tag, Channels;
            public uint Rate, BytesPerSecond;
            public ushort Align, Bits, Extra;
            public Format(int rate, int channels)
            {
                Tag = 1;
                Channels = (ushort)channels;
                Rate = (uint)rate;
                Align = (ushort)(2 * channels);
                BytesPerSecond = Rate * Align;
                Bits = 16;
                Extra = 0;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Header
        {
            public IntPtr Data;
            public uint Length, Recorded;
            public IntPtr User;
            public volatile uint Flags;
            public uint Loops;
            public IntPtr Next, Reserved;
        }

        private const string Winmm = "winmm.dll";
        [DllImport(Winmm)] private static extern int waveInGetNumDevs();
        [DllImport(Winmm)] private static extern int waveOutGetNumDevs();
        [DllImport(Winmm, ExactSpelling = true)] private static extern int waveInGetDevCapsW(IntPtr id, out Caps caps, int size);
        [DllImport(Winmm, ExactSpelling = true)] private static extern int waveOutGetDevCapsW(IntPtr id, out Caps caps, int size);
        [DllImport(Winmm)] private static extern int waveInOpen(out IntPtr device, int id, ref Format format, IntPtr signal, IntPtr instance, uint mode);
        [DllImport(Winmm)] private static extern int waveOutOpen(out IntPtr device, int id, ref Format format, IntPtr signal, IntPtr instance, uint mode);
        [DllImport(Winmm)] private static extern int waveInPrepareHeader(IntPtr device, Header* header, int size);
        [DllImport(Winmm)] private static extern int waveOutPrepareHeader(IntPtr device, Header* header, int size);
        [DllImport(Winmm)] private static extern int waveInUnprepareHeader(IntPtr device, Header* header, int size);
        [DllImport(Winmm)] private static extern int waveOutUnprepareHeader(IntPtr device, Header* header, int size);
        [DllImport(Winmm)] private static extern int waveInAddBuffer(IntPtr device, Header* header, int size);
        [DllImport(Winmm)] private static extern int waveOutWrite(IntPtr device, Header* header, int size);
        [DllImport(Winmm)] private static extern int waveInStart(IntPtr device);
        [DllImport(Winmm)] private static extern int waveInReset(IntPtr device);
        [DllImport(Winmm)] private static extern int waveOutReset(IntPtr device);
        [DllImport(Winmm)] private static extern int waveInClose(IntPtr device);
        [DllImport(Winmm)] private static extern int waveOutClose(IntPtr device);
    }
}
