using System;
using System.Runtime.CompilerServices;

namespace ClankLab
{
    // Per-stream state for the 48 kHz mono NAM A2-Lite topology.
    // Tensor order and residual/head semantics follow NeuralAmpModelerCore's A2 specification:
    // https://github.com/sdatkinson/NeuralAmpModelerCore/blob/c52bc01c510fefeb466b674a6f4441719f690177/NAM/wavenet/a2_fast.cpp
    internal sealed class NamWaveNet
    {
        internal const int WeightCount = 1871;
        const int HeadTaps = 16;
        static readonly int[] Dilations = { 1,3,7,17,41,101,239, 1,3,7,17,41,101,239, 1,13, 1,3,7,17,41,101,239 };

        struct Channels
        {
            public float A, B, C;
            public Channels(float a, float b, float c) { A = a; B = b; C = c; }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void AddScaled(ref Channels vector, float scale)
            {
                A += vector.A * scale;
                B += vector.B * scale;
                C += vector.C * scale;
            }
        }

        // Each column holds three outgoing weights from one incoming channel.
        struct Matrix
        {
            public Channels FromA, FromB, FromC;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void Accumulate(ref Channels value, ref Channels result)
            {
                result.AddScaled(ref FromA, value.A);
                result.AddScaled(ref FromB, value.B);
                result.AddScaled(ref FromC, value.C);
            }
        }

        // The serialized tensor has dimensions [output, input, tap].
        static Matrix ReadTap(float[] weights, int start, int stride)
        {
            return new Matrix {
                FromA = new Channels(weights[start], weights[start + 3*stride], weights[start + 6*stride]),
                FromB = new Channels(weights[start + stride], weights[start + 4*stride], weights[start + 7*stride]),
                FromC = new Channels(weights[start + 2*stride], weights[start + 5*stride], weights[start + 8*stride])
            };
        }

        static Channels ReadChannels(float[] weights, ref int offset)
        {
            Channels value = new Channels(weights[offset], weights[offset+1], weights[offset+2]);
            offset += 3;
            return value;
        }

        sealed class Layer
        {
            readonly int dilation, lookback, mask;
            readonly Matrix[] taps;
            Matrix residual;
            Channels bias, mix, residualBias;
            readonly Channels[] history;
            int write;

            internal Layer(float[] weights, ref int offset, int kernel, int dilation)
            {
                this.dilation = dilation;
                lookback = (kernel - 1) * dilation;
                int length = 1;
                while (length <= lookback) length *= 2;
                mask = length - 1;
                history = new Channels[length];
                taps = new Matrix[kernel];
                for (int k = 0; k < kernel; k++)
                    taps[k] = ReadTap(weights, offset+k, kernel);
                offset += 9 * kernel;
                bias = ReadChannels(weights, ref offset);
                mix = ReadChannels(weights, ref offset);
                residual = ReadTap(weights, offset, 1);
                offset += 9;
                residualBias = ReadChannels(weights, ref offset);
            }

            internal void Prime(Channels input)
            {
                for (int i = 0; i < history.Length; i++) history[i] = input;
                write = 0;
            }

            internal void Step(float input, ref Channels signal, ref Channels head)
            {
                history[write] = signal;
                int read = write - lookback;
                write = (write + 1) & mask;
                Channels active = bias;
                for (int k = 0; k < taps.Length; k++, read += dilation)
                    taps[k].Accumulate(ref history[read & mask], ref active);
                active.AddScaled(ref mix, input);
                if (active.A < 0) active.A *= 0.01f;
                if (active.B < 0) active.B *= 0.01f;
                if (active.C < 0) active.C *= 0.01f;
                head.A += active.A;
                head.B += active.B;
                head.C += active.C;
                Channels update = residualBias;
                residual.Accumulate(ref active, ref update);
                signal.A += update.A;
                signal.B += update.B;
                signal.C += update.C;
            }
        }

        readonly Layer[] layers = new Layer[Dilations.Length];
        readonly Channels inputWeights;
        readonly Channels[] headWeights = new Channels[HeadTaps];
        readonly Channels[] headHistory = new Channels[HeadTaps];
        readonly float headBias, headScale;
        int headWrite;

        public NamWaveNet(float[] weights)
        {
            if (weights == null || weights.Length != WeightCount)
                throw new ArgumentException("Expected 1871 A2-Lite weights.", "weights");
            for (int i = 0; i < weights.Length; ++i)
                if (float.IsNaN(weights[i]) || float.IsInfinity(weights[i]))
                    throw new ArgumentException("A2-Lite weights must be finite.", "weights");
            int offset = 0;
            inputWeights = ReadChannels(weights, ref offset);
            for (int i = 0; i < layers.Length; i++)
                layers[i] = new Layer(weights, ref offset, (i == 14 || i == 15) ? 15 : 6, Dilations[i]);
            for (int k = 0; k < HeadTaps; k++)
                headWeights[k] = new Channels(weights[offset+k], weights[offset+HeadTaps+k], weights[offset+2*HeadTaps+k]);
            headBias = weights[offset+3*HeadTaps];
            headScale = weights[offset+3*HeadTaps+1];
            Reset();
        }

        public void Reset()
        {
            // Fill each history with the constant input it would see after arbitrarily long silence.
            // Biases in a trained layer can make that input nonzero even when the instrument is silent.
            Channels signal = new Channels(), head = new Channels();
            foreach (Layer layer in layers)
            {
                layer.Prime(signal);
                layer.Step(0, ref signal, ref head);
            }
            for (int k = 0; k < HeadTaps; k++) headHistory[k] = head;
            headWrite = 0;
        }

        public float Process(float input)
        {
            if (float.IsNaN(input) || float.IsInfinity(input)) input = 0;
            Channels signal = new Channels(inputWeights.A * input, inputWeights.B * input, inputWeights.C * input);
            Channels sum = new Channels();
            for (int i = 0; i < layers.Length; i++)
                layers[i].Step(input, ref signal, ref sum);
            headHistory[headWrite] = sum;
            headWrite = (headWrite + 1) & (HeadTaps - 1);
            float output = headBias;
            for (int k = 0; k < HeadTaps; k++)
            {
                Channels h = headHistory[(headWrite+k) & (HeadTaps-1)];
                Channels w = headWeights[k];
                output += h.A*w.A + h.B*w.B + h.C*w.C;
            }
            return headScale * output;
        }
    }
}
