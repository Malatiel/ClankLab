using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ClankLab
{
    internal sealed partial class MainWindow
    {
        internal static void TestShapeUi(string dir,bool preview)
        {
            var prefs=new Preferences { Driver="ASIO", Input="Bass DI", Preset=Tone.PunchName };
            string path=Path.Combine(dir,"shape-ui.xml");
            using(var f=new MainWindow(prefs,path))
            {
                f.ClientSize=new Size(W,H);
                Verify(f.engine==null && f.page==TonePage.Shape && !f.Modified && f.side==0 &&
                    prefs.Preset==Tone.PunchName,"Clean Punch opens in A on Shape without starting audio");
                Verify(f.DialName(36)=="Comp threshold" && f.DialName(43)=="High cut","English Shape controls");
                if(preview)Snapshot(f,Path.Combine(dir,"shape.png"));
                f.DoButton(8);
                Verify(f.side==1 && prefs.Preset==Tone.EdgeName && !f.Modified,"Mid Edge is ready in B");
                prefs.Russian=true;f.ApplyLanguage();
                Verify(f.DialName(36)=="Порог сжатия" && f.DialName(43)=="Срез ВЧ","Russian Shape controls");
                if(preview)Snapshot(f,Path.Combine(dir,"shape-ru.png"));
                f.hover=ShapeTabHit;
                Verify(f.HelpText().Contains("Тембр"),"Russian S hint");
                prefs.Russian=false;f.ApplyLanguage();
                Verify(f.HelpText().Contains("Shape"),"English S hint");
                f.DoButton(7);

                var row=new[]{Buttons[12],Buttons[13],Buttons[16],MachineTab,ShapeTab,
                    f.ComparisonButton,PairCompareButton,Buttons[14],Buttons[15]};
                int[] hits={12,13,16,MachineTabHit,ShapeTabHit,CompareHit,PairCompareHit,14,15};
                for(int i=0;i<row.Length;i++)
                    Verify((i==0 || row[i-1].Right<row[i].Left) && f.Hit(row[i].Location)==hits[i],
                        "separate tone bar targets "+i);
                var msg=new Message();
                Verify(f.ProcessCmdKey(ref msg,Keys.S) && f.page==TonePage.Attack,"S returns to Attack");
                f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,(int)ShapeTab.X+25,(int)ShapeTab.Y+16,0));
                Verify(f.page==TonePage.Shape && !f.Modified,"clicking Shape only changes the page");
                for(int k=36;k<=43;k++)
                {
                    RectangleF r=f.ControlArea(k);
                    Verify(f.Hit(new PointF(r.Left+r.Width/2,r.Top+71))==20+k,"Shape knob hit "+k);
                    Verify(f.ProcessCmdKey(ref msg,Keys.Tab) && f.keyFocus==k,"Shape tab order "+k);
                    Verify(f.HelpText()==Tone.Dials[k].Help,"Shape needs no Machine switch "+k);
                }
                f.ProcessCmdKey(ref msg,Keys.Q);
                Verify(f.Current[22]==0 && f.HelpText().Contains("Press Q"),"EQ bypass also bypasses cuts");
                f.ProcessCmdKey(ref msg,Keys.Tab);
                Verify(f.keyFocus==36 && f.HelpText()==Tone.Dials[36].Help,"compression independent of EQ");
                f.ProcessCmdKey(ref msg,Keys.Tab);
                int blend=f.Current[37];
                f.ProcessCmdKey(ref msg,Keys.Right);
                Verify(f.Current[37]==blend+1,"compressor blend keyboard step");
                f.DoButton(8);
                Verify(!f.Modified && f.Current[22]==1,"B retains its own EQ");
                f.DoButton(7);
                Verify(f.Current[37]==blend+1 && f.Current[22]==0,"A retains Shape edits");
                f.ProcessCmdKey(ref msg,Keys.M);
                Verify(f.ProcessCmdKey(ref msg,Keys.S) && f.page==TonePage.Shape && f.keyFocus<0 &&
                    f.Current[37]==blend+1,"S opens Shape without changing settings");
                foreach(string name in new[]{Tone.PunchName,Tone.EdgeName})
                {
                    f.DoButton(13);
                    f.LoadTone(prefs.Tones.FindIndex(t=>t.Name==name));
                    Verify(f.page==TonePage.Shape && !f.Modified && prefs.Preset==name,"open Shape for "+name);
                }
            }
            prefs.Preset=Tone.EdgeName;
            using(var f=new MainWindow(prefs,path))
            {
                Verify(f.page==TonePage.Shape && f.side==1 && prefs.Preset==Tone.EdgeName && !f.Modified,
                    "Mid Edge opens in B on Shape");
                f.DoButton(7);
                Verify(prefs.Preset==Tone.PunchName && !f.Modified,"Clean Punch ready in A after reopening Mid Edge");
            }
            Console.WriteLine("PASS  Shape panel, bilingual controls, S, A/B startup and independent EQ bypass");
        }
    }
}
