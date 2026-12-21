using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ClankLab
{
    internal sealed partial class MainWindow
    {
        static void CheckMonitorTarget(MainWindow f,RectangleF r,int hit)
        {
            Verify(r.Left>=28 && r.Right<=1092 && r.Top>=368 && r.Bottom<=725 &&
                f.Hit(r.Location)==hit && f.Hit(new PointF(r.Right-1,r.Bottom-1))==hit &&
                f.Hit(new PointF(r.Left-1,r.Top))!=hit && f.Hit(new PointF(r.Right,r.Bottom-1))!=hit,
                "visible Monitor/EQ target and boundaries "+hit);
        }

        static void ClickMonitorControl(MainWindow f,RectangleF r)
        {
            f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,(int)(r.X+r.Width/2),(int)(r.Y+r.Height/2),0));
        }

        internal static void TestMonitorUi(string dir,bool preview)
        {
            var prefs=new Preferences { Driver="ASIO", Input="Bass DI", Preset=Tone.MonitorName };
            string path=Path.Combine(dir,"monitor-ui.xml");
            var msg=new Message();
            using(var f=new MainWindow(prefs,path))
            {
                f.ClientSize=new Size(W,H);
                Verify(f.engine==null && f.side==1 && f.page==TonePage.Monitor && !f.Modified &&
                    f.Current[54]==2 && f.NineBands && prefs.Preset==Tone.MonitorName,"Steel Phones opens silently in B");
                foreach(bool ru in new[]{false,true})
                {
                    prefs.Russian=ru;f.ApplyLanguage();
                    string suffix=ru?"-ru.png":".png";
                    Verify(Tone.Dials[54].Format(2)==(ru?"Наушники":"Headphones") &&
                        Tone.Dials[56].Format(1)==(ru?"Подъём":"Boost") &&
                        Tone.Dials[57].Format(-1)==(ru?"Срез":"Cut"),"translated monitoring options");
                    CheckMonitorTarget(f,MonitorTab,MonitorTabHit);
                    for(int i=0;i<9;i++)CheckMonitorTarget(f,MonitorOptions[i],MonitorOptionHit-i);
                    Verify(f.Hit(SixBandButton.Location)!=SixBandHit && f.Hit(NineBandButton.Location)!=NineBandHit,
                        "EQ selectors hidden on Monitor");
                    if(preview)Snapshot(f,Path.Combine(dir,"monitor"+suffix));
                    Verify(f.ProcessCmdKey(ref msg,Keys.C) && f.page==TonePage.Eq && !f.Modified,"C returns to EQ");
                    CheckMonitorTarget(f,MonitorTab,MonitorTabHit);
                    CheckMonitorTarget(f,SixBandButton,SixBandHit);
                    CheckMonitorTarget(f,NineBandButton,NineBandHit);
                    Verify(f.DialName(51)==(ru?"3,5 кГц":"3.5 kHz"),"localized 3.5 kHz label");
                    if(preview)Snapshot(f,Path.Combine(dir,"eq9"+suffix));
                    for(int k=44;k<=52;k++)
                    {
                        RectangleF r=DialArea(k);
                        CheckMonitorTarget(f,r,20+k);
                        Verify(f.ProcessCmdKey(ref msg,Keys.Tab) && f.keyFocus==k,"nine-band tab order "+k);
                    }
                    f.ProcessCmdKey(ref msg,Keys.Tab);
                    Verify(f.keyFocus==55 && f.Hit(DialArea(21).Location)==75,"tweeter replaces original EQ cabinet");
                    ClickMonitorControl(f,MonitorTab);
                    Verify(f.page==TonePage.Monitor && f.keyFocus<0,"visible button opens Monitor");
                }
                prefs.Russian=false;f.ApplyLanguage();
                f.ProcessCmdKey(ref msg,Keys.Tab);
                Verify(f.keyFocus==54,"output mode is keyboard accessible");
                f.ProcessCmdKey(ref msg,Keys.Left);
                Verify(f.Current[54]==1 && Array.IndexOf(f.VisibleDials,55)<0 &&
                    Array.IndexOf(f.VisibleDials,21)<0,"Pedal hides both cabinet dials");
                f.ProcessCmdKey(ref msg,Keys.Tab);
                Verify(f.keyFocus==56,"Pedal skips hidden knobs");
                for(int i=0;i<9;i++)
                {
                    ClickMonitorControl(f,MonitorOptions[i]);
                    int k=i<3?54:i<6?56:57;
                    Verify(f.Current[k]==(i<3?i:i%3-1) && f.keyFocus==k,"three-way selection "+i);
                }
                f.SetDial(6,0);
                Verify(f.HelpText().Contains("Drive"),"zero-drive hint for pre-drive settings");
                f.ProcessCmdKey(ref msg,Keys.E);
                Verify(f.page==TonePage.Eq && f.NineBands,"E opens the selected EQ");
                RectangleF band=DialArea(52);
                int x=(int)(band.X+band.Width/2);
                f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,SliderTop,0));
                Verify(f.Current[52]==12,"ninth band reaches +12 dB");
                f.OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,x,SliderBottom,0));
                f.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,x,SliderBottom,0));
                Verify(f.Current[52]==-12,"ninth band reaches -12 dB");
                f.ProcessCmdKey(ref msg,Keys.Q);
                Verify(f.Current[22]==0 && f.NineBands && f.HelpText().Contains("Press Q"),"Q bypasses nine bands");
                ClickMonitorControl(f,SixBandButton);
                Verify(!f.NineBands && f.Current[22]==0 && f.keyFocus<0,"changing EQ keeps bypass and clears hidden focus");
                f.SetDial(15,7);
                f.ProcessCmdKey(ref msg,Keys.Q);
                ClickMonitorControl(f,NineBandButton);
                Verify(f.Current[22]==1 && f.NineBands && f.Current[52]==-12,"return to edited nine-band EQ");
                f.ProcessCmdKey(ref msg,Keys.D6);
                Verify(!f.NineBands && f.Current[15]==7,"six-band values retained");
                f.ProcessCmdKey(ref msg,Keys.NumPad9);
                Verify(f.NineBands && f.Current[52]==-12,"keypad selects nine bands");
                f.DoButton(7);
                Verify(prefs.Preset==Tone.EdgeName && f.OriginalOutput && !f.NineBands && !f.Modified,
                    "Mid Edge stays in A with its original EQ and cabinet");
                f.DoButton(8);
                Verify(f.Current[15]==7 && f.Current[52]==-12 && f.Current[56]==1 && f.Current[57]==1,
                    "independent EQ and drive settings survive A/B");

                f.LoadTone(prefs.Tones.FindIndex(t=>t.Name==Tone.MachineName));
                f.SetDial(21,46);
                RectangleF cabinet=f.ControlArea(21);
                Verify(f.Hit(cabinet.Location)==41,"original Machine cabinet available");
                foreach(int mode in new[]{1,2,0})
                {
                    f.ProcessCmdKey(ref msg,Keys.C);
                    ClickMonitorControl(f,MonitorOptions[mode]);
                    f.ProcessCmdKey(ref msg,Keys.M);
                    Verify(f.MachineEnabled && f.Current[21]==46 && (f.Hit(cabinet.Location)==41)==(mode==0) &&
                        (Array.IndexOf(f.VisibleDials,21)>=0)==(mode==0),"Machine retains its hidden cabinet "+mode);
                }
                f.LoadTone(prefs.Tones.FindIndex(t=>t.Name==Tone.StageName));
                Verify(f.page==TonePage.Monitor && f.Current[54]==1 && !f.Modified,"Steel Pedal opens Monitor");
                f.ProcessCmdKey(ref msg,Keys.C);
                Verify(f.Hit(DialArea(21).Location)<0,"no hidden cabinet in Pedal EQ");
                f.LoadTone(prefs.Tones.FindIndex(t=>t.Name==Tone.MonitorName));
                Verify(f.page==TonePage.Monitor && f.Current[54]==2 && !f.Modified,"Steel Phones opens Monitor");
            }
            prefs.Preset=Tone.StageName;
            using(var f=new MainWindow(prefs,path))
            {
                Verify(f.side==1 && f.page==TonePage.Monitor && prefs.Preset==Tone.StageName && !f.Modified,
                    "Steel Pedal opens in B");
                f.DoButton(7);
                Verify(prefs.Preset==Tone.EdgeName && !f.Modified,"Mid Edge is ready in A with Steel Pedal");
            }
            Console.WriteLine("PASS  Monitor routes, bilingual controls, six/nine bands, A/B and cabinet recall");
        }
    }
}
