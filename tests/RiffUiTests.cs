using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ClankLab
{
    internal sealed partial class MainWindow
    {
        sealed class RiffTestEngine : IAudioEngine
        {
            public string Error { get; set; }
            public string Status { get {return UiText.Pick("Test signal · 48000 Hz","Тестовый сигнал · 48000 Гц");} }
            public void Start(string device,int channel,int requestedRate,int frames,IntPtr hwnd,CreateProcessor createProcessor)
            {
                throw new InvalidOperationException("The DI fixture must never open a device.");
            }
            public void Dispose() {}
        }

        static void VerifyPairOutput(MainWindow f,AudioProcess callback,string factoryName)
        {
            int length=f.to-f.from;
            var input=new float[length];
            var heard=new float[length];
            var expected=new float[length];
            var controls=Tone.Factory().Find(t=>t.Name==factoryName).Values;
            var reference=new RiffTransport(48000,new Processor(48000,controls,false));
            reference.Play(f.take,f.from,f.to);
            callback(input,heard,f.to-f.transport.Position);
            // Compare a settled loop after the edit slew, not the switch itself.
            for(int cycle=0;cycle<2;cycle++)
            {
                callback(input,heard,length);
                reference.Process(input,expected,length);
            }
            for(int i=0;i<length;i++)
                Verify(Math.Abs(heard[i]-expected[i])<.000001,"F6 audible signal must match the selected factory preset");
        }

        static void TestRiffPanel(string scratch,bool preview)
        {
            var settings=new Preferences { Driver="ASIO", Input="Bass DI" };
            using(var f=new MainWindow(settings,Path.Combine(scratch,"riff-ui.xml")))
            {
                f.ClientSize=new Size(W,H);
                var msg=new Message();
                Verify(f.Hit(PairCompareButton.Location)==PairCompareHit && f.Hit(AdaptiveButton.Location)==AdaptiveHit,
                    "separate Pair comparison and adaptive attack buttons");
                f.DoButton(AdaptiveHit);
                Verify(f.Modified && f.Current[35]==1,"enable adaptive attack without changing presets");
                f.ProcessCmdKey(ref msg,Keys.Shift|Keys.P);
                Verify(!f.Modified && f.Current[35]==0,"adaptive attack is optional");
                Verify(f.Hit(RecordButton.Location)==RecordHit && f.Hit(LoopButton.Location)==LoopHit,"visible DI transport");
                f.ProcessCmdKey(ref msg,Keys.R);
                Verify(!f.Recording && f.engine==null,"no recording before Start");
                f.engine=new RiffTestEngine();
                AudioProcess callback=f.CreateStream(48000);
                Verify(f.side==1 && f.prefs.Preset==Tone.VoiceName,"fresh session monitors Pair + Booster");
                f.ProcessCmdKey(ref msg,Keys.R);
                Verify(f.Recording && !f.Playing,"explicit record");
                var repeat=Message.Create(IntPtr.Zero,0x100,(IntPtr)Keys.R,new IntPtr(1<<30));
                f.ProcessCmdKey(ref repeat,Keys.R);
                Verify(f.Recording,"held R does not end a take");
                var block=new float[480];
                var wet=new float[480];
                var dry=new float[48000];
                for(int n=0;n<100;n++)
                {
                    for(int i=0;i<480;i++)
                    {
                        double t=(480*n+i)/48000.0;
                        block[i]=(float)((.3*Math.Sin(t*440)+.016*Math.Sin(t*2*Math.PI*900)+
                            .004*Math.Sin(t*2*Math.PI*5000))*Math.Exp(-7*(t%.25)));
                    }
                    Array.Copy(block,0,dry,n*480,480);
                    callback(block,wet,480);
                    if(n==40)f.DoButton(7);
                    if(n==60)f.DoButton(8);
                }
                if(preview)Snapshot(f,Path.Combine(scratch,"recording.png"));
                f.DoButton(RecordHit);
                Verify(!f.Recording && f.takeDirty && f.take.Length==48000,"finish records the full riff");
                for(int i=0;i<dry.Length;i++)Verify(f.take.Samples[i]==dry[i],"monitor settings cannot color the recording");
                f.ProcessCmdKey(ref msg,Keys.F5);
                Verify(f.Playing && !f.Recording,"loop");
                f.ProcessCmdKey(ref msg,Keys.R);
                Verify(f.Playing && !f.Recording,"no recording over a loop");
                for(int j=0;j<32;j++)callback(block,wet,480);
                if(preview)
                {
                    Snapshot(f,Path.Combine(scratch,"reamp.png"));
                    f.ProcessCmdKey(ref msg,Keys.F3);
                    Snapshot(f,Path.Combine(scratch,"reamp-ru.png"));
                    f.ProcessCmdKey(ref msg,Keys.F3);
                }
                f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,(int)WaveArea.X+35,(int)WaveArea.Y+10,0));
                f.OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,(int)WaveArea.Right-25,(int)WaveArea.Y+10,0));
                f.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,(int)WaveArea.Right-25,(int)WaveArea.Y+10,0));
                Verify(f.from>0 && f.to<48000 && f.to>f.from && f.Playing,"trimmed loop");
                var region=f.take.Slice(f.from,f.to);
                Verify(region.Length==f.to-f.from && region[0]==dry[f.from] && region[region.Length-1]==dry[f.to-1],
                    "section export selects exactly the loop region");
                f.SetDial(27,1275);
                f.DoButton(11);
                var previous=f.Current;
                var originalTake=f.take;
                int first=f.from,end=f.to;
                callback(block,wet,480);
                int playhead=f.transport.Position;
                f.ProcessCmdKey(ref msg,Keys.F6);
                Verify(f.comparing && f.EffectiveValues[27]==1500 && f.EffectiveValues[35]==0 &&
                    !f.EffectiveBypass && f.Playing && f.transport.Position==playhead,"F6 selects factory Pair on the current loop");
                f.ProcessCmdKey(ref repeat,Keys.F6);
                Verify(f.comparing,"held F6 cannot close the comparison");
                f.ProcessCmdKey(ref msg,Keys.D2);
                Verify(f.comparing && f.EffectiveValues[35]==1 && f.EffectiveValues[27]==1100 &&
                    f.EffectiveValues[6]==0 && f.transport.Position==playhead,"Pair II preserves loop position");
                Verify(f.Hit(MatchButton.Location)!=MatchHit && f.Hit(LoadModelButton.Location)!=LoadModelHit,
                    "no NAM controls in the pair comparison");
                callback(block,wet,480);
                Verify(f.transport.Position==playhead+480,"comparison keeps playing without rewind");
                if(preview)Snapshot(f,Path.Combine(scratch,"pair-ii.png"));
                f.ProcessCmdKey(ref msg,Keys.F3);
                if(preview)Snapshot(f,Path.Combine(scratch,"pair-ii-ru.png"));
                f.ProcessCmdKey(ref msg,Keys.F3);
                VerifyPairOutput(f,callback,Tone.PairIIName);
                f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,(int)CompareAButton.X+25,(int)CompareAButton.Y+20,0));
                VerifyPairOutput(f,callback,Tone.VoiceName);
                f.DoButton(CompareBHit);
                f.ProcessCmdKey(ref msg,Keys.Space);
                f.ProcessCmdKey(ref msg,Keys.D1);
                Verify(f.EffectiveBypass && f.EffectiveValues[35]==0,"independent comparison bypass");
                f.ProcessCmdKey(ref msg,Keys.F6);
                Verify(!f.comparing && f.listen && !f.bypass && f.side==1 && f.Modified &&
                    ReferenceEquals(f.Current,previous) && f.Current[27]==1275 && f.prefs.Preset==Tone.VoiceName &&
                    f.Playing && f.takeDirty && ReferenceEquals(f.take,originalTake) && f.from==first && f.to==end,
                    "F6 restores edited slots, solo, take and selection");
                f.DoButton(11);
                f.DoButton(7);
                f.LoadTone(settings.Tones.FindIndex(t=>t.Name==Tone.MachineName));
                Verify(f.Playing && f.MachineEnabled && f.take.Length==48000,"switch preset in loop");
                var silent=new float[480];
                for(int n=0;n<40;n++)callback(silent,wet,480);
                Verify(f.processor.InputPeak>.05 && f.processor.OutputPeak>.0001,"machine replays DI with silent live input");
                f.ProcessCmdKey(ref msg,Keys.Space);
                Verify(f.Playing && f.bypass,"bypass uses recorded DI while looping");
                f.ProcessCmdKey(ref msg,Keys.Space);
                f.ProcessCmdKey(ref msg,Keys.F3);
                if(preview)Snapshot(f,Path.Combine(scratch,"region-ru.png"));
                f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,2,(int)WaveArea.X+20,(int)WaveArea.Y+5,0));
                Verify(f.from==0 && f.to==48000,"reset selection");
                f.DoButton(LoopHit);
                Verify(!f.Playing && !f.Recording && f.takeDirty,"return to live");
                f.StopAudio();
                Verify(f.take.Length==dry.Length && f.takeDirty,"stop retains take");
                f.takeDirty=false;
                f.engine=new RiffTestEngine();
                callback=f.CreateStream(44100);
                f.DoButton(RecordHit);
                callback(block,wet,251);
                f.ProcessCmdKey(ref msg,Keys.Escape);
                Verify(f.take.Length==251 && f.take.Rate==44100 && f.takeDirty && !f.Recording,"Esc finalizes partial takes at actual rate");
            }
            UiText.Russian=false;
            Console.WriteLine("PASS  Recorder UI, monitor through presets, waveform selection, loop, bilingual controls and device stop");
        }
    }
}
