using System;

namespace ClankLab
{
    internal delegate void AudioProcess(float[] input, float[] output, int frames);
    internal delegate AudioProcess CreateProcessor(int actualRate);

    internal static class AudioRoute
    {
        // The driver can expose the Windows playback mix as if it were a microphone.
        public static bool IsMonitor(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string key = name.ToLowerInvariant().Replace(" ", "").Replace("-", "").Replace("_", "");
            return key.Contains("loopback") || key.Contains("stereomix") || key.Contains("стереомикшер") ||
                   key.Contains("whatyouhear") || key.Contains("whatuhear") || key.Contains("waveoutmix");
        }
    }

    internal interface IAudioEngine : IDisposable
    {
        void Start(string device, int channel, int requestedRate, int frames, IntPtr hwnd, CreateProcessor createProcessor);
        string Status { get; }
        string Error { get; }
    }
}
