using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace ClankLab
{
    // Windows ASIO uses 32-bit longs and 4-byte packing even in a 64-bit process.
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct AsioBuffer
    {
        public int Input, Channel;
        public IntPtr A, B;

        public IntPtr Bank(int index) { return index == 0 ? A : B; }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4, Size = 52)]
    internal unsafe struct AsioChannel
    {
        public int Channel, Input, Active, Group, Type;
        public fixed byte Name[32];

        public void Validate()
        {
            AsioPcm.Validate(Type);
            if (Input == 0) return;
            // The driver can have a generic name but expose a playback mix as one of its inputs.
            fixed (byte* text = Name)
            {
                int length = 0;
                while (length < 32 && text[length] != 0) ++length;
                if (length != 0 && AudioRoute.IsMonitor(Marshal.PtrToStringAnsi((IntPtr)text, length)))
                    throw new InvalidOperationException(UiText.Pick("This channel carries computer playback. Select the physical bass input.", "Выбран канал возврата звука компьютера. Выберите физический вход баса."));
            }
        }
    }

    internal static unsafe class AsioPcm
    {
        // ASIO sample types 24..27 are right-aligned signed samples in int32 containers.
        static int Bits(int type)
        {
            switch (type)
            {
                case 16: case 24: return 16;
                case 17: case 27: return 24;
                case 18: return 32;
                case 25: return 18;
                case 26: return 20;
                default: throw new NotSupportedException(UiText.Pick("Unsupported ASIO sample format: ", "Формат ASIO не поддерживается: ") + type);
            }
        }

        public static void Validate(int type)
        {
            if (type != 19 && type != 20) Bits(type);
        }

        static float Safe(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return 0f;
            return v < -1f ? -1f : (v > 1f ? 1f : v);
        }

        public static void Read(IntPtr memory, int type, float[] dest)
        {
            void* p = memory.ToPointer();
            if (type == 19 || type == 20)
            {
                for (int i = 0; i < dest.Length; i++)
                    dest[i] = Safe(type == 19 ? ((float*)p)[i] : (float)((double*)p)[i]);
                return;
            }
            int shift = 32 - Bits(type);
            for (int i = 0; i < dest.Length; i++)
            {
                int value;
                if (type == 16) value = ((short*)p)[i];
                else if (type == 17)
                {
                    byte* b = (byte*)p + 3 * i;
                    value = b[0] | (b[1] << 8) | (b[2] << 16);
                }
                else value = ((int*)p)[i];
                dest[i] = (value << shift) * (1f / 2147483648f);
            }
        }

        public static void Write(IntPtr memory, int type, float[] source)
        {
            void* p = memory.ToPointer();
            if (type == 19 || type == 20)
            {
                for (int i = 0; i < source.Length; i++)
                {
                    float sample = Safe(source[i]);
                    if (type == 19) ((float*)p)[i] = sample;
                    else ((double*)p)[i] = sample;
                }
                return;
            }
            long scale = 1L << (Bits(type) - 1);
            for (int i = 0; i < source.Length; i++)
            {
                float sample = Safe(source[i]);
                int value = sample >= 1f ? (int)(scale - 1) : (int)(sample * (double)scale);
                if (type == 16) ((short*)p)[i] = (short)value;
                else if (type == 17)
                {
                    byte* b = (byte*)p + 3 * i;
                    b[0] = unchecked((byte)value);
                    b[1] = unchecked((byte)(value >> 8));
                    b[2] = unchecked((byte)(value >> 16));
                }
                else ((int*)p)[i] = value;
            }
        }
    }

    internal sealed class AsioStream
    {
        readonly AsioBuffer[] banks;
        readonly int[] types;
        readonly float[] input, output;
        readonly AudioProcess process;
        bool first = true;

        public AsioStream(AsioBuffer[] banks, int[] types, int frames, AudioProcess process)
        {
            for (int i = 0; i < banks.Length; i++)
            {
                AsioPcm.Validate(types[i]);
                if (banks[i].A == IntPtr.Zero || banks[i].B == IntPtr.Zero)
                    throw new InvalidOperationException(UiText.Pick("The ASIO driver did not allocate its buffers.", "Драйвер ASIO не выделил буферы."));
            }
            this.banks = banks;
            this.types = types;
            this.process = process;
            input = new float[frames];
            output = new float[frames];
        }

        void Send(int index)
        {
            for (int i = 1; i < banks.Length; i++)
                AsioPcm.Write(banks[i].Bank(index), types[i], output);
        }

        public void Render(int index)
        {
            // ASIO does not guarantee valid input for the first switch after Start.
            if (first)
            {
                first = false;
                Silence(index);
                return;
            }
            AsioPcm.Read(banks[0].Bank(index), types[0], input);
            process(input, output, input.Length);
            Send(index);
        }

        public void Silence(int index)
        {
            Array.Clear(output, 0, output.Length);
            Send(index);
        }
    }

    internal sealed class AsioEngine : IAudioEngine
    {
        // Use the native IASIO vtable directly. The x64 ABI passes the instance as argument one.
        delegate int Init(IntPtr self, IntPtr window);
        delegate int Command(IntPtr self);
        delegate int GetPair(IntPtr self, out int a, out int b);
        delegate int GetLimits(IntPtr self, out int min, out int max, out int preferred, out int step);
        delegate int GetRate(IntPtr self, out double rate);
        delegate int GetChannel(IntPtr self, ref AsioChannel channel);
        delegate int Create(IntPtr self, IntPtr buffers, int count, int frames, IntPtr callbacks);
        delegate void Switch(int index, int direct);
        delegate void RateChanged(double rate);
        delegate int Message(int selector, int value, IntPtr data, IntPtr opt);
        delegate IntPtr TimedSwitch(IntPtr time, int index, int direct);

        [DllImport("ole32.dll")] static extern int CoInitializeEx(IntPtr reserved, int mode);
        [DllImport("ole32.dll")] static extern void CoUninitialize();
        [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, int context, ref Guid iid, out IntPtr self);

        const string RegistryPath = @"SOFTWARE\ASIO";
        IntPtr driver;
        bool com, allocated, started;
        GCHandle buffersPin, callbacksPin;
        Delegate[] roots;
        Command ready;
        AsioStream stream;
        volatile bool running;
        volatile string fault;
        volatile int lastCallback;
        int inCallback;
        int sampleRate;
        int selectedFrames;
        public string Status
        {
            get
            {
                if (selectedFrames == 0) return null;
                return "ASIO · " + sampleRate + UiText.Pick(" Hz · ", " Гц · ") + selectedFrames + UiText.Pick(" samples", " сэмпл.");
            }
        }
        public string Error
        {
            get
            {
                if (running && fault == null && Stalled(lastCallback, Environment.TickCount))
                    fault = UiText.Pick("The ASIO driver stopped sending data. Check the interface connection and restart audio.", "Драйвер ASIO перестал передавать данные. Проверьте подключение карты и перезапустите звук.");
                return fault;
            }
        }

        internal static bool Stalled(int last, int now) { return unchecked(now - last) > 4000; }

        public static string[] Devices()
        {
            // Restricted accounts may still use the Windows audio backend.
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(RegistryPath))
                    return k == null ? new string[0] : k.GetSubKeyNames();
            }
            catch (UnauthorizedAccessException) { return new string[0]; }
            catch (System.Security.SecurityException) { return new string[0]; }
            catch (System.IO.IOException) { return new string[0]; }
        }

        T Slot<T>(int number) where T : class
        {
            IntPtr address = Marshal.ReadIntPtr(Marshal.ReadIntPtr(driver), number * IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(address, typeof(T));
        }

        static void Check(int result, string operation)
        {
            if (result != 0)
                throw new InvalidOperationException("ASIO: " + operation + " (" + result + ").");
        }

        void Open(string name, IntPtr hwnd)
        {
            if (IntPtr.Size != 8) throw new PlatformNotSupportedException(UiText.Pick("ASIO requires the x64 build.", "Для ASIO нужна сборка x64."));
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(new char[] { '\\', '/', '\0' }) >= 0)
                throw new ArgumentException(UiText.Pick("Select an ASIO driver.", "Выберите драйвер ASIO."));
            Guid id;
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(RegistryPath + "\\" + name))
                if (key == null || !Guid.TryParse(key.GetValue("CLSID") as string, out id) || id == Guid.Empty)
                    throw new InvalidOperationException(UiText.Pick("ASIO driver not found. Refresh the device list.", "Драйвер ASIO не найден. Обновите список устройств."));
            int hr = CoInitializeEx(IntPtr.Zero, 2); // Keep the COM apartment alive through driver shutdown.
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);
            com = true;
            Guid iid = id;
            hr = CoCreateInstance(ref id, IntPtr.Zero, 1, ref iid, out driver);
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);
            if (driver == IntPtr.Zero || Slot<Init>(3)(driver, hwnd) == 0)
                throw new InvalidOperationException(UiText.Pick("Could not open ASIO. Check the connection and close other audio applications.", "Не удалось открыть ASIO. Проверьте подключение и закройте другие аудиопрограммы."));
        }

        public static void ControlPanel(string device, IntPtr hwnd)
        {
            using (AsioEngine engine = new AsioEngine())
            {
                engine.Open(device, hwnd);
                Check(engine.Slot<Command>(21)(engine.driver), UiText.Pick("opening the control panel", "панель управления"));
            }
        }

        internal static int SelectFrames(int requested, int min, int max, int preferred, int step)
        {
            if (min < 1 || preferred < min || preferred > max || preferred > 65536)
                throw new InvalidOperationException(UiText.Pick("The ASIO driver reported an invalid buffer range.", "Некорректный диапазон буфера ASIO."));
            if (requested >= min && requested <= max && requested <= 65536 &&
                (step == -1 ? (requested & (requested - 1)) == 0 : step > 0 && (requested - min) % step == 0))
                return requested;
            return preferred;
        }

        internal static int DriverRate(double rate)
        {
            if (!(rate >= 32000 && rate <= 192000 && Math.Truncate(rate) == rate))
                throw new NotSupportedException(UiText.Pick("Check the interface sample rate in the ASIO control panel. Supported range is 32–192 kHz.", "Проверьте частоту карты в панели ASIO. Поддерживается 32–192 кГц."));
            return (int)rate;
        }

        public void Start(string device, int channel, int requestedRate, int frames, IntPtr hwnd, CreateProcessor createProcessor)
        {
            if (com) throw new InvalidOperationException(UiText.Pick("ASIO is already running.", "ASIO уже запущен."));
            if (createProcessor == null) throw new ArgumentNullException("createProcessor");
            if (frames <= 0 || channel < 0 || channel > 1)
                throw new ArgumentException(UiText.Pick("Check the ASIO channel, sample rate and buffer size.", "Проверьте канал, частоту и размер буфера ASIO."));
            fault = null;
            try
            {
                Open(device, hwnd);
                double current;
                Check(Slot<GetRate>(13)(driver, out current), UiText.Pick("reading the sample rate", "чтение частоты"));
                // Follow the hardware clock. Retuning it can interrupt shared Windows playback.
                sampleRate = DriverRate(current);
                AudioProcess process = createProcessor(sampleRate);
                int inputs, outputs, min, max, preferred, step;
                Check(Slot<GetPair>(9)(driver, out inputs, out outputs), UiText.Pick("reading the channel count", "число каналов"));
                if (channel >= inputs || outputs < 1)
                    throw new InvalidOperationException(UiText.Pick("The ASIO device does not support the selected input or has no output.", "Устройство ASIO не поддерживает выбранный вход или не имеет выхода."));
                Check(Slot<GetLimits>(11)(driver, out min, out max, out preferred, out step), UiText.Pick("reading the buffer size", "размер буфера"));
                int selected = SelectFrames(frames, min, max, preferred, step);
                AsioBuffer[] banks = new AsioBuffer[1 + Math.Min(2, outputs)];
                banks[0].Input = 1;
                banks[0].Channel = channel;
                if (outputs > 1) banks[2].Channel = 1;
                int[] types = new int[banks.Length];
                for (int i = 0; i < banks.Length; i++)
                {
                    AsioChannel info = new AsioChannel { Channel = banks[i].Channel, Input = banks[i].Input };
                    Check(Slot<GetChannel>(18)(driver, ref info), UiText.Pick("reading the channel format", "формат канала"));
                    info.Validate();
                    types[i] = info.Type;
                }
                roots = new Delegate[] { new Switch(OnSwitch), new RateChanged(OnRate),
                    new Message(OnMessage), new TimedSwitch(OnTimedSwitch) };
                IntPtr[] pointers = Array.ConvertAll(roots, d => Marshal.GetFunctionPointerForDelegate(d));
                callbacksPin = GCHandle.Alloc(pointers, GCHandleType.Pinned);
                buffersPin = GCHandle.Alloc(banks, GCHandleType.Pinned);
                Create create = Slot<Create>(19);
                int result = create(driver, buffersPin.AddrOfPinnedObject(), banks.Length, selected, callbacksPin.AddrOfPinnedObject());
                if (result != 0 && selected != preferred)
                {
                    selected = preferred;
                    result = create(driver, buffersPin.AddrOfPinnedObject(), banks.Length, selected, callbacksPin.AddrOfPinnedObject());
                }
                Check(result, UiText.Pick("creating buffers", "создание буферов"));
                allocated = true;
                stream = new AsioStream(banks, types, selected, process);
                stream.Silence(0);
                stream.Silence(1);
                Command notify = Slot<Command>(23);
                ready = notify(driver) == 0 ? notify : null;
                selectedFrames = selected;
                running = true;
                Check(Slot<Command>(7)(driver), UiText.Pick("starting the driver", "запуск"));
                lastCallback = Environment.TickCount;
                started = true;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        void OnRate(double rate)
        {
            if (running && rate != sampleRate) fault = UiText.Pick("The ASIO sample rate changed. Restart audio.", "Частота ASIO изменилась. Перезапустите звук.");
        }

        int OnMessage(int selector, int value, IntPtr data, IntPtr opt)
        {
            // kAsioSelectorSupported, kAsioEngineVersion, reset, buffer size, resync, latencies.
            if (selector == 1) return value >= 2 && value <= 6 ? 1 : 0;
            if (selector == 2) return 2;
            if (selector == 3 || selector == 4)
            {
                if (running) fault = UiText.Pick("The ASIO driver requires an audio restart.", "Драйвер ASIO требует перезапуска звука.");
                return 1;
            }
            return selector == 5 || selector == 6 ? 1 : 0;
        }

        IntPtr OnTimedSwitch(IntPtr time, int index, int direct)
        {
            OnSwitch(index, direct);
            return time;
        }

        void OnSwitch(int index, int direct)
        {
            Interlocked.Increment(ref inCallback);
            try
            {
                if (!running) return;
                lastCallback = Environment.TickCount;
                if ((uint)index > 1) { fault = UiText.Pick("The ASIO driver returned an invalid buffer index.", "Ошибка номера буфера ASIO."); return; }
                if (fault == null) stream.Render(index);
                else stream.Silence(index);
                if (ready != null) ready(driver);
            }
            catch (Exception ex)
            {
                // A managed exception must never cross the unmanaged callback boundary.
                fault = UiText.Pick("ASIO stream error: ", "Ошибка аудиопотока ASIO: ") + ex.Message;
                if (stream != null && (uint)index < 2) stream.Silence(index);
            }
            finally { Interlocked.Decrement(ref inCallback); }
        }

        public void Dispose()
        {
            running = false;
            if (driver != IntPtr.Zero)
            {
                if (started && Slot<Command>(8)(driver) != 0) fault = UiText.Pick("Could not stop the ASIO driver.", "Не удалось остановить драйвер ASIO.");
                started = false;
                SpinWait spin = new SpinWait();
                while (Interlocked.CompareExchange(ref inCallback, 0, 0) != 0) spin.SpinOnce();
                if (allocated && Slot<Command>(20)(driver) != 0) fault = UiText.Pick("Could not release the ASIO buffers.", "Не удалось освободить буферы ASIO.");
                allocated = false;
                Marshal.Release(driver);
                driver = IntPtr.Zero;
            }
            GC.KeepAlive(roots);
            if (callbacksPin.IsAllocated) callbacksPin.Free();
            if (buffersPin.IsAllocated) buffersPin.Free();
            roots = null;
            stream = null;
            ready = null;
            if (com) { CoUninitialize(); com = false; }
        }
    }
}
