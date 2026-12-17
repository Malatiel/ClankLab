using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ClankLab
{
    internal sealed partial class MainWindow
    {
        internal static void TestMachinePanel(string scratch,bool preview)
        {
            var prefs=new Preferences { Driver="ASIO", Input="Bass DI", Preset=Tone.MachineName };
            using(var f=new MainWindow(prefs,Path.Combine(scratch,"machine-ui.xml")))
            {
                f.ClientSize=new Size(W,H);
                var version=typeof(MainWindow).Assembly.GetName().Version;
                Verify(version==new Version(2,1,1,0) && f.Text.Contains(version.ToString(3)),
                    "Windows assembly and title match the release");
                Verify(f.engine==null && f.side==1 && !f.Modified &&
                    f.MachineEnabled && f.page==TonePage.Machine,"Machine B opens silently on its own page");
                Verify(f.Hit(MachineTab.Location)==MachineTabHit && f.Hit(MachineSwitch.Location)==MachineSwitchHit,
                    "separate Machine page and effect targets");
                Verify(f.DialName(21)=="8×10 cabinet" && Tone.Dials[33].Format(0)=="Off" &&
                    Tone.Dials[33].Format(4)=="20:1","Machine cabinet and ratio labels");
                if(preview)Snapshot(f,Path.Combine(scratch,"machine.png"));
                prefs.Russian=true;f.ApplyLanguage();
                Verify(f.DialName(21)=="Кабинет 8×10" && Tone.Dials[33].Format(0)=="Выкл.",
                    "Russian Machine controls");
                if(preview)Snapshot(f,Path.Combine(scratch,"machine-ru.png"));
                prefs.Russian=false;f.ApplyLanguage();

                var msg=new Message();
                foreach(int k in new[]{8,33,34,6,7,21,32})
                {
                    RectangleF r=f.ControlArea(k);
                    Verify(f.Hit(new PointF(r.Left+r.Width/2,r.Top+71))==20+k,"Machine knob hit "+k);
                    Verify(f.ProcessCmdKey(ref msg,Keys.Tab) && f.keyFocus==k,"Machine tab order "+k);
                }
                f.SetDial(32,50);
                f.ProcessCmdKey(ref msg,Keys.Left);
                Verify(f.Current[32]==49,"Machine blend keyboard step");
                f.SetDial(33,8);
                f.SetDial(34,-25);
                Verify(f.Current[33]==4 && f.Current[34]==-24,"ratio and pre-drive limits");
                RectangleF trim=f.ControlArea(34);
                int x=(int)(trim.X+trim.Width/2),y=(int)(trim.Y+71);
                f.OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,x,y,120));
                Verify(f.Current[34]==-23,"pre-drive mouse wheel step");
                f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,2,x,y,0));
                Verify(f.Current[34]==prefs.Tones[f.preset].Values[34],"pre-drive double click restores preset");
                f.SetDial(21,46);
                int[] edited=(int[])f.Current.Clone();
                f.ProcessCmdKey(ref msg,Keys.E);
                Verify(f.page==TonePage.Eq && f.DialName(21)=="8×10 cabinet" && f.Current[21]==46 &&
                    f.Hit(MachineSwitch.Location)!=MachineSwitchHit,"shared cabinet on EQ and no hidden switch");
                f.ProcessCmdKey(ref msg,Keys.M);
                Verify(f.page==TonePage.Machine && f.keyFocus<0 && f.MachineEnabled,"M changes page only");
                f.ProcessCmdKey(ref msg,Keys.M);
                Verify(f.page==TonePage.Attack && f.MachineEnabled,"M leaves effect running");

                f.DoButton(7);
                Verify(prefs.Preset==Tone.StudioName && !f.MachineEnabled && !f.Modified,"Contour in A");
                f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,(int)MachineTab.X+25,(int)MachineTab.Y+16,0));
                Verify(f.page==TonePage.Machine && !f.MachineEnabled && !f.Modified,"tab preserves Contour");
                f.ProcessCmdKey(ref msg,Keys.T);
                Verify(f.Current[14]==0,"legacy crossover can be turned off");
                f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,(int)MachineSwitch.X+30,(int)MachineSwitch.Y+18,0));
                Verify(f.MachineEnabled && f.Current[14]==0,"Machine leaves remembered two-band setting intact");
                f.ProcessCmdKey(ref msg,Keys.T);
                Verify(f.Current[14]==0,"T cannot change the remembered crossover in Machine");
                f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,(int)Buttons[14].X+30,(int)Buttons[14].Y+15,0));
                Verify(f.Current[14]==0,"mouse cannot change the fixed crossover");
                f.ProcessCmdKey(ref msg,Keys.Shift|Keys.M);
                Verify(!f.MachineEnabled && f.DialName(21)=="4×10 cabinet" && f.Current[14]==0,
                    "Shift+M restores the regular cabinet and crossover");
                f.DoButton(8);
                Verify(f.Modified && System.Linq.Enumerable.SequenceEqual(edited,f.Current),"Machine edits survive A/B");

                f.comparisonModel=NamComparisonTests.SyntheticModel();
                f.ProcessCmdKey(ref msg,Keys.F4);
                f.ProcessCmdKey(ref msg,Keys.M);
                f.ProcessCmdKey(ref msg,Keys.Shift|Keys.M);
                Verify(f.comparing && f.matchStatus==MatchStatus.StartAudio && f.EffectiveValues[31]==0 &&
                    f.page==TonePage.Machine && f.MachineEnabled,"NAM uses factory Contour and retains M for matching");
                f.ProcessCmdKey(ref msg,Keys.F4);
                Verify(!f.comparing && f.side==1 && System.Linq.Enumerable.SequenceEqual(edited,f.Current),
                    "comparison restores Machine edits");
                f.ProcessCmdKey(ref msg,Keys.E);
                f.ProcessCmdKey(ref msg,Keys.Tab);
                f.LoadTone(prefs.Tones.FindIndex(t=>t.Name==Tone.MachineName));
                Verify(f.page==TonePage.Machine && f.keyFocus<0 && !f.Modified,"loading Machine opens its controls and clears focus");
            }
            Console.WriteLine("PASS  Machine panel, A/B, crossover lock, cabinet, bilingual controls and NAM isolation");
        }
    }
}
