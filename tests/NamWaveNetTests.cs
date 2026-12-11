using System;

namespace ClankLab
{
    internal static class NamWaveNetTests
    {
        static void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException("NAM A2-Lite: " + description);
        }

        // Send the middle input channel through a delayed tap in layer seven.
        // Its activation feeds a different channel through the residual path.
        // The last layer reads that channel. Independent paths mix at the head.
        public static void Run()
        {
            var weights = new float[1871];
            weights[1] = 1.0f;
            int offset = 3;
            for (int layer = 0; layer < 23; layer++)
            {
                int taps = (layer == 14 || layer == 15) ? 15 : 6;
                int conv = offset, residual = conv + 9 * taps + 6;
                if (layer == 6)
                {
                    weights[conv + taps + taps - 2] = 1.0f; // out 0, input 1, delay 239
                    weights[residual + 6] = 2.0f;           // residual output 2 takes activation 0
                }
                if (layer == 22)
                    weights[conv + 8 * taps + taps - 1] = 1.0f; // out 2 from current input 2
                offset += 9 * taps + 18;
            }
            weights[offset + 14] = 3.0f;      // channel 0, one sample ago
            weights[offset + 2 * 16 + 15] = 5.0f;
            weights[offset + 48] = 0.125f;   // head bias
            weights[offset + 49] = 0.5f;     // head scale
            var model = new NamWaveNet(weights);
            var expected = new float[1800];
            float previous = 0.0f;
            for (int i = 0; i < expected.Length; ++i)
            {
                float x = i == 239 ? 1f : i == 240 ? -1f : 0f;
                float activation = x >= 0 ? x : x * 0.01f;
                float residual = 2 * activation;
                float last = residual >= 0 ? residual : residual * 0.01f;
                expected[i] = (0.125f + 3 * previous + 5 * last) * 0.5f;
                previous = activation;
            }
            for (int pass = 0; pass < 2; ++pass)
            {
                model.Reset();
                for (int i = 0; i < expected.Length; ++i)
                {
                    float input = i == 0 ? 1 : i == 1 ? -1 : 0;
                    Check(Math.Abs(model.Process(input) - expected[i]) < 0.000002f, "causal convolution, residual or head at sample " + i);
                }
            }
            model.Process(1f);
            model.Reset();
            for (int i = 0; i <= 240; i++)
                Check(model.Process(0f) == 0.0625f, "reset clears the pending delayed impulse");

            // Steady-state silence already contains the learned layer and head biases.
            weights[3 + 9 * 6] = 1.25f;
            model = new NamWaveNet(weights);
            float first = model.Process(0);
            Check(Math.Abs(first - 1.9375f) < 0.000002f, "prewarmed bias");
            for (int i = 0; i < 8192; ++i) Check(model.Process(0) == first, "stable bias");
            Check(model.Process(float.NaN) == first && model.Process(float.PositiveInfinity) == first, "non-finite sample");
            Check(NamWaveNet.WeightCount == 1871, "weight count");
            bool rejected = false;
            try { new NamWaveNet(new float[1870]); } catch (ArgumentException) { rejected = true; }
            Check(rejected, "reject short weight array");
            weights[51] = float.PositiveInfinity;
            rejected = false;
            try { new NamWaveNet(weights); } catch (ArgumentException) { rejected = true; }
            Check(rejected, "reject non-finite weight");

            // With zero input rechannel weights, only the condition mixin can admit the bass.
            Array.Clear(weights, 0, weights.Length);
            int layer14 = 3 + 14 * (9 * 6 + 18);
            int layer15 = layer14 + 9 * 15 + 18;
            weights[layer14 + 9 * 15 + 3 + 2] = 2f; // instrument feeds hidden channel 2
            weights[layer14 + 9 * 15 + 6 + 2] = 1f; // residual input to channel 0
            weights[layer15 + 3 * 15] = 3f;         // first tap: channel 0 to hidden 1
            weights[offset + 16 + 15] = 1f;         // head reads current channel 1
            weights[offset + 49] = 1f;
            model = new NamWaveNet(weights);
            for (int i = 0; i <= 183; i++)
                Check(model.Process(i == 0 ? 1f : 0f) == (i == 182 ? 6f : 0f),
                      "condition input and 15-tap layer at dilation 13");
        }
    }
}
