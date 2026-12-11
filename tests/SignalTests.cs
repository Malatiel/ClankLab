using System;
using System.IO;
using System.Xml;

namespace ClankLab
{
    internal static class SignalTests
    {
        private static void Check(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException("Signal: " + detail);
        }

        private static int[] Neutral()
        {
            return new[] { 0, 2000, 0, 40, 0, 0, 0, 0, 0, 100, -85, 0 };
        }

        // The silent lead-in lets the safety fade finish before measurements.
        private static float[] Probe(int hz, double peak, int samples)
        {
            float[] x = new float[samples];
            for (int i = 2400; i < samples; i++)
                x[i] = (float)(peak * Math.Sin((i - 2400) * (2 * Math.PI * hz / 48000)));
            return x;
        }

        private static float[] Render(int[] knobs, float[] x, bool bypass = false)
        {
            var y = new float[x.Length];
            new Processor(48000, knobs, bypass).Process(x, y, x.Length);
            return y;
        }

        private static double Rms(float[] x, int first, int count)
        {
            double sum = 0;
            for (int i = first; i < first + count; i++) sum += x[i] * x[i];
            return Math.Sqrt(sum / count);
        }

        private static void Dynamics()
        {
            var k = Neutral();
            var x = Probe(2000, .06, 14400);
            k[0] = 100;
            var dry = Render(k, x, true);
            for (int i = 0; i < x.Length; i++) Check(dry[i] == x[i], "unity bypass");
            k[11] = -6;
            var attenuated = Render(k, x, true);
            Check(Math.Abs(Rms(attenuated, 3000, 2400) / Rms(x, 3000, 2400) -
                Math.Pow(10, -6.0 / 20)) < .00001, "master volume in bypass");

            k[11] = 0;
            var tuned = Render(k, x);
            k[1] = 5000;
            var offCenter = Render(k, x);
            Check(Rms(tuned, 6000, 2400) > 1.5 * Rms(offCenter, 6000, 2400), "frequency selectivity");
            k[1] = 2000;
            k[2] = 100;
            k[3] = 10;
            var shortDecay = Render(k, x);
            k[3] = 220;
            var longDecay = Render(k, x);
            Check(Rms(shortDecay, 2448, 144) > 2 * Rms(shortDecay, 7200, 144), "onset accent");
            Check(Rms(longDecay, 7200, 480) > 1.7 * Rms(shortDecay, 7200, 480), "decay control");

            k = Neutral();
            var quiet = Probe(500, .0002, 48000);
            var ungated = Render(k, quiet);
            k[10] = -40;
            var gated = Render(k, quiet);
            Check(Rms(gated, 45600, 2400) < .01 * Rms(ungated, 45600, 2400), "gate closes on quiet input");
            var gate = new Processor(48000, k, false);
            gate.Process(quiet, gated, quiet.Length);
            gate.Process(x, gated, x.Length);
            Check(Rms(gated, 2640, 480) > .95 * Rms(x, 2640, 480), "gate reopens on attack");
            k[9] = 0;
            var dryMix = Render(k, quiet);
            Check(Rms(dryMix, 45600, 2400) == Rms(quiet, 45600, 2400), "0% wet leaves the dry path ungated");
        }

        private static double GainAt(int[] k, int hz, double amplitude)
        {
            var x = Probe(hz, amplitude, 24000);
            var y = Render(k, x);
            return 20 * Math.Log10(Rms(y, 12000, 12000) / Rms(x, 12000, 12000));
        }

        private static void LowEnd()
        {
            var k = Neutral();
            foreach (int hz in new[] { 40, 100, 150, 180, 250, 400, 800 })
            {
                k[4] = -9;
                double cut = GainAt(k, hz, .01);
                k[4] = 9;
                double boost = GainAt(k, hz, .01);
                Check(cut <= .05 && boost >= -.05, "low shelf reverses direction at " + hz);
                if (hz == 180)
                    Check(Math.Abs(boost - 4.5) < .15 && Math.Abs(cut + 4.5) < .15, "shelf midpoint");
            }
            k = Neutral();
            k[6] = 100;
            foreach (int hz in new[] { 40, 60, 100, 150 })
                foreach (double amp in new[] { .01, .25 })
                    Check(Math.Abs(GainAt(k, hz, amp) - GainAt(Neutral(), hz, amp)) < .8, "drive changes clean bass at " + hz);
            Check(GainAt(k, 1500, .01) > 5, "high drive must still add presence");
            k = Neutral();
            k[8] = 100;
            Check(GainAt(k, 180, .4) < -1, "low compressor must attenuate at crossover");
        }

        // All windows contain whole cycles. Inspect generated harmonics separately
        // from the low fundamental so a simple increase in volume cannot pass.
        private static double BandPower(float[] x, int start, int count, int from, int to)
        {
            double power = 0;
            for (int f = from; f <= to; f += 48000 / count)
            {
                double re = 0, im = 0;
                for (int i = 0; i < count; ++i)
                {
                    double phase = 2 * Math.PI * f * i / 48000;
                    re += x[start + i] * Math.Cos(phase);
                    im += x[start + i] * Math.Sin(phase);
                }
                power += re * re + im * im;
            }
            return 4 * power / (count * count);
        }

        // A faint, exponentially decaying upper partial on an already ringing string.
        // The analysis window contains whole cycles of both the bass and the probe.
        private static void SteelAttack()
        {
            var clean = new[] {96,2800,100,18,0,0,0,0,0,100,-85,-24};
            double minGain = 99, maxTail = 0, minFirst = 99;
            foreach (int hz in new[] {80,160,320})
            foreach (double phase in new[] {0.0, .25, .5, .75})
            {
                var input = new float[26400];
                for (int i = 2400; i < input.Length; ++i)
                {
                    input[i] = (float)(.22 * Math.Sin(2*Math.PI*(hz*(i-2400)/48000.0 + phase)));
                    if (i >= 12000) {
                        double t = (i-12000)/48000.0;
                        input[i] += (float)((.00015 + .004*Math.Exp(-t/.009))*Math.Sin(2*Math.PI*2800*t));
                    }
                }
                var processed = Render(clean, input);
                var dry = Render(clean, input, true);
                double gain = 10*Math.Log10(BandPower(processed,12000,600,2800,2800) /
                                           BandPower(dry,12000,600,2800,2800));
                minGain = Math.Min(minGain,gain);
                Check(Math.Abs(10*Math.Log10(BandPower(processed,21600,4800,hz,hz) /
                    BandPower(dry,21600,4800,hz,hz))) < .2, "clean steel preserves bass");
            }
            var test = Probe(80,.22,21600);
            for(int i=2400;i<test.Length;++i)
            {
                double t=(i-2400)/48000.0;
                test[i]+=(float)((.0008+.016*Math.Exp(-t/.009))*Math.Sin(2*Math.PI*2800*t));
            }
            foreach(var tone in Tone.Factory().GetRange(0,2))
            {
                var y = Render(tone.Values,test);
                var dry = Render(tone.Values,test,true);
                maxTail = Math.Max(maxTail, Math.Abs(10*Math.Log10(BandPower(y,12000,4800,2800,2800) /
                                                                  BandPower(dry,12000,4800,2800,2800))));
                minFirst = Math.Min(minFirst, 10*Math.Log10(BandPower(y,2400,600,2800,2800) /
                                                           BandPower(dry,2400,600,2800,2800)));
            }
            Console.WriteLine("STEEL weak hit min {0:F2} dB, A/B first min {1:F2} dB, tail max {2:F2} dB",
                minGain,minFirst,maxTail);
            Check(minGain>6, "a sustained fundamental masks a quiet steel attack");
            Check(minFirst>5 && maxTail<.3, "clean A/B must accent only the onset");
            var isolated=new float[test.Length];
            new Processor(48000,clean,false,true).Process(test,isolated,test.Length);
            Check(Rms(isolated,2400,600)>.0001 && Rms(isolated,12000,4800)<.000001,
                "solo must expose the transient with drive off and fade to silence");
            foreach(var tone in Tone.Factory().GetRange(0,2))
            {
                var held=Render(tone.Values,Probe(80,.22,21600));
                Check(BandPower(held,12000,4800,480,4800)<1e-10*BandPower(held,12000,4800,80,80),
                    "clean preset must not generate a sustained fuzz spectrum");
            }
        }

        private static void RepeatHits()
        {
            foreach(int rate in new[] {44100,48000,96000})
            foreach(int gapMs in new[] {50,100})
            {
                int gap=rate*gapMs/1000, first=rate/20, second=first+gap;
                int window=rate/40;
                var input=new float[second+window];
                for(int i=first;i<input.Length;++i)
                {
                    double t=(i-first)/(double)rate;
                    double age=i<second ? t : (i-second)/(double)rate;
                    double burst=(i<second ? .016 : .004)*Math.Exp(-age/.009);
                    input[i]=(float)(.22*Math.Sin(2*Math.PI*80*t)+burst*Math.Sin(2*Math.PI*2800*t));
                }
                var output=new float[input.Length];
                new Processor(rate,Tone.Factory()[0].Values,false,true).Process(input,output,input.Length);
                double ratio=Rms(output,second,window)/Rms(output,first,window);
                Check(ratio>.15 && ratio<.4,"weak repeated hit lost or exaggerated at "+rate+" Hz, "+gapMs+" ms");
            }
        }

        // Raw little-endian pairs for the optional native parity test.
        public static void WritePedalReference(string path)
        {
            var tone=Tone.Factory().Find(t=>t.Name==Tone.VoiceName).Values;
            var processor=new Processor(48000,tone,false);
            var random=new Random(948);
            var input=new float[128];
            var output=new float[128];
            using(var writer=new BinaryWriter(File.Create(path)))
            {
                for(int start=0; start<48000; start+=128)
                {
                    if(start==16384 || start==24576) processor.Change(tone,start==16384);
                    for(int i=0;i<input.Length;++i)
                    {
                        int frame=start+i;
                        double probe=.2*Math.Sin(2*Math.PI*80*frame/48000);
                        double burst=.06*(random.NextDouble()-.5)*Math.Exp(-(frame%4700)/150.0);
                        input[i]=(float)(probe+burst);
                    }
                    if(start==0) { input[0]=float.NaN; input[1]=float.PositiveInfinity; }
                    if(start==32768) input[8]=8;
                    processor.Process(input,output,input.Length);
                    for(int i=0;i<input.Length;++i) {
                        writer.Write(input[i]); writer.Write(output[i]);
                    }
                }
            }
        }

        private static void DarkInput()
        {
            var tones = Tone.Factory();
            var a = tones.Find(t=>t.Name=="K5 · Металлическая атака").Values;
            var b = tones.Find(t=>t.Name=="K5 · Стальной рык").Values;
            Check(a[11] == -24 && b[11] == a[11] && b[6] == 85, "matched K5 comparison pair");
            foreach (double amplitude in new[] {.08,.32})
            {
                var x = new float[14400];
                for (int i = 2400; i < x.Length; ++i)
                {
                    double t = (i - 2400) / 48000.0, phase = 2 * Math.PI * 80 * t;
                    x[i] = (float)(amplitude * (Math.Sin(phase) + .2 * Math.Sin(2 * phase) +
                        .09 * Math.Sin(3 * phase) + .007 * Math.Exp(-t / .014) * Math.Sin(35 * phase)));
                }
                var mild = Render(a, x);
                var strong = Render(b, x);
                double root = BandPower(strong, 9600, 4800, 80, 80);
                double ratio = root / BandPower(mild, 9600, 4800, 80, 80);
                Check(Math.Abs(10 * Math.Log10(ratio)) < 1, "preserve low fundamental in A/B");
                double grit = BandPower(strong, 9600, 4800, 480, 4800);
                Check(grit > .003 * root && grit < .25 * root, "drive must develop controlled upper harmonics on dark input");
                Check(grit > 10 * BandPower(mild, 9600, 4800, 480, 4800), "drive contrast at equal output");
                double attack = BandPower(strong, 2400, 1200, 1600, 4000);
                Check(attack > 6 * BandPower(mild, 2400, 1200, 1600, 4000), "attack contrast on dark input");
                Check(attack > 2 * BandPower(strong, 12000, 1200, 1600, 4000), "attack must recede on sustained bass");
            }
            // Near the open B of a five-string. A 125 ms window fits four cycles.
            foreach (double amplitude in new[] {.08,.32})
            {
                var low = Probe(32, amplitude, 24000);
                var original = Render(a, low);
                var driven = Render(b, low);
                double root = BandPower(driven,18000,6000,32,32);
                double reference = BandPower(original,18000,6000,32,32);
                double grit = BandPower(driven,18000,6000,480,4800);
                Check(Math.Abs(10*Math.Log10(root/reference)) < 1, "low B fundamental in A/B");
                Check(grit > .0003*root && grit < .1*root, "low B adds upper partials without overpowering bass");
            }
            var silent = Render(b, new float[48000]);
            Check(Rms(silent,0,silent.Length) == 0, "no synthetic sound at rest");
        }

        private static void Listen()
        {
            var x = Probe(80, .16, 24000);
            var k = Tone.Factory().Find(t=>t.Name=="K5 · Стальной рык").Values;
            var processor = new Processor(48000, k, false);
            var y = new float[x.Length];
            processor.Change(k, false, true);
            processor.Process(x, y, x.Length);
            double root = BandPower(y,12000,12000,80,80);
            double grit = BandPower(y,12000,12000,480,4800);
            Check(grit > 1e-8 && root < .001*grit, "solo isolates added upper harmonics");
            k[6] = 0;
            processor.Change(k, false, true);
            processor.Process(x, y, x.Length);
            Check(Rms(y,20000,4000) < 1e-8, "solo must mute when drive reaches zero");
            k[6] = 85;
            k[9] = 0;
            processor.Change(k, false, true);
            processor.Process(x, y, x.Length);
            Check(Rms(y,20000,4000) < 1e-8, "solo must respect zero wet mix");
            k[9] = 100;
            k[10] = -25;
            processor.Change(k, false, true);
            var quiet = Probe(80,.0001,96000);
            var quietOut = new float[quiet.Length];
            processor.Process(quiet,quietOut,quiet.Length);
            Check(Rms(quietOut,90000,6000) < 1e-8, "solo respects the noise gate");
            k[10] = -85;
            processor.Change(k, true, false);
            processor.Process(x,y,x.Length);
            Check(Math.Abs(Rms(y,20000,4000)/Rms(x,20000,4000)-Math.Pow(10,-24.0/20))<.00001,
                "dry monitoring restored after solo");
        }

        private static void Streaming()
        {
            // A change aligned to sample 0 must still ramp over individual samples.
            int[] level = Neutral();
            var ramp = new Processor(48000, level, true);
            var constant = new float[2048];
            var result = new float[2048];
            for (int i = 0; i < constant.Length; i++) constant[i] = .25f;
            ramp.Process(constant, result, constant.Length);
            level[11] = -42;
            ramp.Change(level, true);
            ramp.Process(constant, result, constant.Length);
            Check(.25f - result[0] < .001f && result[0] > result[1] && result[2047] < .01f,
                "gain adjustment must be smooth at audio rate");
            var tones = Tone.Factory();
            var x = Probe(1100, .23, 10001);
            var expected = Render(tones[0].Values, x);
            foreach (int block in new[] { 1, 63, 128, 256, 512, 1024 })
            {
                var proc = new Processor(48000, tones[0].Values, false);
                var input = new float[block];
                var output = new float[block + 1];
                for (int i = 0; i < x.Length; i += block)
                {
                    int count = Math.Min(block, x.Length - i);
                    Array.Copy(x, i, input, 0, count);
                    output[count] = 3;
                    proc.Process(input, output, count);
                    Check(output[count] == 3, "write past frame count");
                    for (int j = 0; j < count; j++)
                        Check(Math.Abs(output[j] - expected[i + j]) < .000001, "block boundary");
                }
            }

            var abnormal = new float[] { float.NaN, float.NegativeInfinity, float.PositiveInfinity, 99 };
            foreach (int rate in new[] { 32000, 44100, 48000, 96000, 192000 })
            {
                var proc = new Processor(rate, Neutral(), true);
                var output = new float[x.Length];
                proc.Process(abnormal, output, abnormal.Length);
                for (int i = 0; i < abnormal.Length; i++) Check(output[i] == 0, "invalid input");
                x[9000] = 4;
                proc.Process(x, output, x.Length);
                Check(proc.Clip && proc.Reduction > 0 && output[9000] > .89f, "limiter and clip indicator");
                foreach (var t in tones)
                {
                    proc.Change(t.Values, false);
                    proc.Process(x, output, x.Length);
                    foreach (float y in output) Check(Math.Abs(y) <= .89126f, "non-finite sample or unsafe peak");
                    Check(proc.InputPeak > 0 && proc.OutputPeak > 0 && proc.AttackPeak > 0, "meter values");
                }
            }
            bool rejected = false;
            try { new Processor(0, Neutral(), false); }
            catch (ArgumentOutOfRangeException) { rejected = true; }
            Check(rejected, "invalid sample rate");
        }

        private static void Settings(string scratch)
        {
            string path = Path.Combine(scratch, Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                var p = new Preferences { Driver = "ASIO", Input = "A&B", Output = "Out",
                    Channel = 0, Rate = 44100, Buffer = 256, Preset = "Тест <1>" };
                p.AddTone(new Tone(p.Preset, Neutral()));
                p.Save(path);
                int[] next = Neutral();
                next[1] = 2800;
                p.AddTone(new Tone(p.Preset, next));
                p.Save(path);
                var q = Preferences.Load(path);
                Check(q.Driver == p.Driver && q.Input == p.Input && q.Output == p.Output &&
                    q.Channel == 0 && q.Rate == 44100 && q.Buffer == 256 && q.Preset == p.Preset, "audio settings");
                Check(q.Tones.Count == q.FactoryCount + 1 && q.Tones[q.FactoryCount].Name == p.Preset &&
                    q.Tones[q.FactoryCount].Values[1] == 2800, "preset replacement and XML escaping");
                bool locked = false;
                try { q.AddTone(new Tone(q.Tones[0].Name, next)); }
                catch (InvalidOperationException) { locked = true; }
                Check(locked, "factory preset protection");

                File.WriteAllText(path,"<clank preset='K5 · Стальной рык'/>");
                var upgraded=Preferences.Load(path);
                Check(upgraded.Preset=="K5 · Сталь","upgrade opens clean K5 pair");
                upgraded.Preset="K5 · Стальной рык";
                for(int i=0;i<121;i++) upgraded.AddTone(new Tone("user "+i,Neutral()));
                upgraded.Save(path);
                var restored=Preferences.Load(path);
                Check(restored.Preset==upgraded.Preset && restored.Tones.Count-restored.FactoryCount==121,
                    "keep explicitly selected legacy tone and full custom bank");

                File.WriteAllText(path, "<clank rate='0' buffer='-1' channel='88'>" +
                    "<tone name='bad'>1,2</tone><tone name='bad2'>x,0,0,0,0,0,0,0,0,0,0,0</tone>" +
                    "<tone name='bounded'>-1,9999,0,50,0,0,0,0,0,100,-85,123</tone></clank>");
                q = Preferences.Load(path);
                Check(q.Rate == 48000 && q.Buffer == 128 && q.Channel == 1, "invalid device settings");
                int[] v = q.Tones[q.FactoryCount].Values;
                Check(q.Tones.Count == q.FactoryCount + 1 && v[0] == 0 && v[1] == 5500 && v[11] == 6,
                    "invalid presets and limits");
                File.WriteAllText(path, "<!DOCTYPE clank [<!ENTITY a 'blocked'>]><clank>&a;</clank>");
                bool denied = false;
                try { Preferences.Load(path); }
                catch (XmlException) { denied = true; }
                Check(denied, "prohibit DTD processing");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        public static void Run(string scratch)
        {
            SteelAttack();
            RepeatHits();
            LowEnd();
            DarkInput();
            Listen();
            Dynamics();
            Streaming();
            Settings(scratch);
        }
    }
}
