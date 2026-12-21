using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ClankLab
{
    internal sealed partial class MainWindow
    {
        internal static void TestDropUi(string dir,bool preview)
        {
            string path=Path.Combine(dir,"drop-ui.xml");
            var msg=new Message();
            foreach(string name in new[]{Tone.PunchDIName,Tone.PunchCleanName,Tone.BrokenMidName})
            {
                var prefs=new Preferences { Driver="ASIO", Input="Bass DI", Preset=name };
                using(var f=new MainWindow(prefs,path))
                {
                    f.ClientSize=new Size(W,H);
                    Verify(f.engine==null && f.side==1 && prefs.Preset==name && !f.Modified &&
                        f.page==TonePage.Eq && f.NineBands && f.Current[22]==1,"open nine-band EQ for "+name);
                    Verify(f.Current[14]==1 && !f.MachineEnabled && f.Current[54]==1 &&
                        f.VisibleDials.Length==9 && f.Hit(DialArea(21).Location)<0,"three bands and pedal output for "+name);
                    Verify(f.Current[25]==5 && Tone.Dials[25].Format(5)=="A0","Drop A string for "+name);
                    foreach(bool ru in new[]{false,true})
                    {
                        prefs.Russian=ru;f.ApplyLanguage();
                        Verify(DialRange(25)=="0 = B, 1 = E, 2 = A, 3 = D, 4 = G, 5 = A0","string prompt includes Drop A");
                        f.hover=4;
                        Verify(f.HelpText().Contains(ru?"Наушники":"Headphones"),"localized cabinet hint for "+name);
                        f.hover=-1;
                        if(preview && name==Tone.PunchCleanName)
                            Snapshot(f,Path.Combine(dir,ru?"drop-ru.png":"drop.png"));
                    }
                    prefs.Russian=false;f.ApplyLanguage();
                    f.DoButton(7);
                    Verify(f.side==0 && prefs.Preset==Tone.VoiceName && !f.Modified && !f.NineBands,
                        "Pair + Booster in A with "+name);
                    f.SetDial(15,7);
                    f.DoButton(8);
                    Verify(prefs.Preset==name && f.NineBands && !f.Modified,"independent B settings for "+name);
                    f.LoadTone(prefs.Tones.FindIndex(t=>t.Name==Tone.MachineName));
                    f.ProcessCmdKey(ref msg,Keys.Tab);
                    Verify(f.page==TonePage.Machine && f.keyFocus>=0,"Machine controls before preset change");
                    f.LoadTone(prefs.Tones.FindIndex(t=>t.Name==name));
                    Verify(f.page==TonePage.Eq && f.keyFocus<0 && f.NineBands && !f.MachineEnabled &&
                        f.side==1 && prefs.Preset==name && !f.Modified,"loading "+name+" resets focus and opens EQ");
                    f.ProcessCmdKey(ref msg,Keys.S);
                    Verify(f.page==TonePage.Shape && !f.Modified,"Shape available for "+name);
                    f.DoButton(7);
                    Verify(prefs.Preset==Tone.VoiceName && f.Current[15]==7,"loading B preserves A edits");
                }
            }
            Console.WriteLine("PASS  Drop preset startup, EQ, Shape, bilingual hints and Pair + Booster reference");
        }
    }
}
