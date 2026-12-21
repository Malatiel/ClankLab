using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ClankLab
{
    internal sealed partial class MainWindow
    {
        internal static void TestNamUi(string scratch, NamModel model, bool preview=false)
        {
            string path=Path.Combine(scratch,"comparison-ui.xml");
            const string input="Bass DI";
            var settings=new Preferences { Driver="ASIO", Input=input, Preset=Tone.VoiceName };
            using(var form=new MainWindow(settings,path))
            {
                form.ClientSize=new Size(W,H);
                Verify(form.engine==null && !form.comparing,"monitor and NAM comparison start off");
                Verify(!form.OpenInstalledComparison(Path.Combine(scratch,"no-installed-model.nam")) && !form.comparing,"--compare falls back silently to the editor when the model is missing");
                form.DoButton(7);
                form.SetDial(0,40);
                form.DoButton(8);
                form.SetDial(1,3125);
                form.DoButton(11);
                var normalPage=form.page;
                string normalPreset=settings.Preset;
                Verify(form.Hit(new Point(575,335))==CompareHit,"the editor exposes the NAM comparison");
                form.EnterComparison(model);
                Verify(form.comparing && !form.compareSecond && !form.compareBypass && form.engine==null,"entering while stopped selects A and leaves monitoring stopped");
                form.DoButton(PairCompareHit);
                Verify(!form.ComparingPair && form.comparing,"F6 cannot overwrite a NAM comparison");
                Verify(form.comparisonModel==model && form.EffectiveValues[0]!=40 && form.EffectiveValues[11]==-24,"A uses the factory Contour with its output level");
                var msg=new Message();
                form.ProcessCmdKey(ref msg,Keys.D2);
                Verify(form.compareSecond && ReferenceEquals(form.comparisonModel,model),"2 selects the external model");
                if(preview)Snapshot(form,Path.Combine(scratch,"nam-comparison.png"));
                form.ProcessCmdKey(ref msg,Keys.Space);
                Verify(form.compareBypass && !form.bypass && form.listen,"comparison bypass preserves the editor's bypass and solo");
                form.ProcessCmdKey(ref msg,Keys.M);
                Verify(form.matchStatus==MatchStatus.StartAudio,"level matching requires a running stream");
                form.ProcessCmdKey(ref msg,Keys.D1);
                Verify(!form.compareSecond && form.compareBypass,"switching sides retains bypass");
                form.DoButton(CompareBHit);
                form.ProcessCmdKey(ref msg,Keys.P);
                form.ProcessCmdKey(ref msg,Keys.Right);
                form.OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,500,500,120));
                Verify(form.slots[0][0]==40 && form.slots[1][1]==3125 && form.page==normalPage,"comparison controls cannot edit hidden presets");
                Verify(form.Hit(new Point(50,210))==-1 && form.Hit(new Point(650,430))==CompareBHit,"compare surface hides editor gestures and exposes model selection");
                form.ProcessCmdKey(ref msg,Keys.F3);
                Verify(settings.Russian && form.comparing && form.compareSecond,"language can change without altering the model selection");
                if(preview)
                {
                    form.DoButton(10);
                    form.matchStatus=MatchStatus.Ready;
                    Snapshot(form,Path.Combine(scratch,"nam-comparison-ru.png"));
                }
                form.ProcessCmdKey(ref msg,Keys.F4);
                Verify(!form.comparing && form.side==1 && form.listen && settings.Preset==normalPreset && settings.Input==input,"leaving restores the editor and device selection");
                form.ProcessCmdKey(ref msg,Keys.F4);
                Verify(form.comparing && !form.compareBypass && !form.compareSecond && form.comparisonModel==model,"reopening selects A with the same model");
                form.engine=new RiffTestEngine();
                var callback=form.CreateStream(48000);
                var samples=new float[4800];
                for(int i=0;i<samples.Length;i++)samples[i]=(float)(.1*Math.Sin(.05*i));
                form.SetTake(new RiffTake(samples,samples.Length,48000),false);
                form.ProcessCmdKey(ref msg,Keys.F5);
                form.ProcessCmdKey(ref msg,Keys.D2);
                callback(new float[4800],new float[4800],4800);
                Verify(form.Playing && form.compareSecond && form.processor.InputPeak>.05 && form.processor.OutputPeak>0,
                    "recorded DI can feed the optional comparison");
                form.ProcessCmdKey(ref msg,Keys.F4);
                Verify(form.Playing && !form.comparing,"loop survives leaving the comparison");
                UiText.Russian=false;
            }
            Console.WriteLine("PASS  NAM comparison controls, editor state, bilingual navigation and silent startup");
        }
    }
}
