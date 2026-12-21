using System;
using System.Diagnostics;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace ClankLab
{
    internal sealed partial class MainWindow
    {
        static void Verify(bool test,string description)
        { if(!test)throw new InvalidOperationException("UI: "+description); }
        static void TestVoicePanel(Preferences p,string scratch,bool preview)
        {
            using(var f=new MainWindow(p))
            {
                f.ClientSize=new Size(W,H);
                Verify(f.engine==null && f.side==1 && p.Preset==Tone.VoiceName && !f.Modified &&
                    f.page==TonePage.Voice,"open pickup and booster B without starting audio");
                Verify(f.Current.Length==58 && f.Current[35]==0 && f.Current[31]==0 && f.Current[6]==0 && f.Current[11]==-24 &&
                    f.Current[29]==1 && f.Current[30]==1,"clean voice with both modules enabled");
                if(preview) Snapshot(f,Path.Combine(scratch,"voice.png"));
                // The Drive knob is shared with the Machine panel even when Machine is off.
                f.SelectPage(TonePage.Machine);
                f.SetDial(6,45);
                var drive=f.ControlArea(6);
                f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,2,(int)(drive.X+drive.Width/2),(int)drive.Y+71,0));
                Verify(f.Current[6]==0 && !f.Modified && !f.MachineEnabled,"Pair + Booster restores clean drive");
                f.SelectPage(TonePage.Voice);
                var msg=new Message();
                for(int i=23;i<=28;++i)
                {
                    RectangleF r=DialArea(i);
                    Verify(f.Hit(new PointF(r.Left+r.Width/2,r.Top+70))==20+i,"voice hit "+i);
                    Verify(f.ProcessCmdKey(ref msg,Keys.Tab) && f.keyFocus==i,"voice tab order "+i);
                }
                f.SetDial(23,75);f.SetDial(24,66);f.SetDial(25,-1);
                f.SetDial(26,35);f.SetDial(27,2700);f.SetDial(28,-13);
                Verify(f.Current[24]==65 && f.Current[25]==0 && f.Current[27]==2500 && f.Current[28]==-12,
                    "pickup and booster limits");
                for(int i=0;i<5;++i)
                    Verify(Tone.Dials[25].Format(i).Contains("BEADG"[i].ToString()),"manual string "+i);
                int[] edited=(int[])f.Current.Clone();
                for(int id=17;id<=18;++id)
                {
                    RectangleF r=Buttons[id];
                    int x=(int)(r.Left+r.Width/2),y=(int)(r.Top+r.Height/2);
                    Verify(f.Hit(new PointF(x,y))==id,"voice switch hit "+id);
                    f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,y,0));
                    Verify(f.Current[id+12]==0,"voice switch off "+id);
                }
                Verify(f.ProcessCmdKey(ref msg,Keys.P) && f.page==TonePage.Attack && f.keyFocus<0,"P returns to attack");
                for(int id=17;id<=18;++id)
                    Verify(f.Hit(Buttons[id].Location)!=id,"hidden voice switch "+id);
                Verify(f.ProcessCmdKey(ref msg,Keys.P) && f.page==TonePage.Voice,"P opens pickups");
                Verify(f.ProcessCmdKey(ref msg,Keys.D) && f.Current[29]==1 && f.Current[30]==0,"D toggles only the pickup pair");
                Verify(f.ProcessCmdKey(ref msg,Keys.H),"H toggles the booster");
                Verify(System.Linq.Enumerable.SequenceEqual(f.Current,edited),"toggle preserves voice settings");
                Verify(f.ProcessCmdKey(ref msg,Keys.E) && f.page==TonePage.Eq,"E from pickups opens EQ");
                Verify(f.ProcessCmdKey(ref msg,Keys.E) && f.page==TonePage.Attack,"E from EQ opens attack");
                f.DoButton(7);
                Verify(p.Preset==Tone.StudioName && !f.Modified && f.Current[29]==0 && f.Current[30]==0,
                    "unchanged studio reference in A");
                f.DoButton(8);
                Verify(f.Modified && System.Linq.Enumerable.SequenceEqual(f.Current,edited),"voice B edits survive A/B");
            }
            p.Preset=Tone.StudioName;
            using(var f=new MainWindow(p))
            {
                Verify(f.side==0 && !f.Modified,"reopen studio A");
                f.DoButton(8);
                Verify(p.Preset==Tone.VoiceName && !f.Modified,"reopen voice B");
            }
        }
        internal static void TestPanel(string scratch,bool preview)
        {
            TestLanguage(scratch,preview);
            TestMachinePanel(scratch,preview);
            TestRiffPanel(scratch,preview);
            var p=new Preferences{Driver="ASIO", Input="Focusrite USB ASIO"};
            TestVoicePanel(p,scratch,preview);
            p.Preset=Tone.ClickName;
            using(var f=new MainWindow(p))
            {
                f.ClientSize=new Size(W,H);
                f.DoButton(8);
                Verify(f.engine==null && f.side==1 && p.Preset==Tone.StudioName && !f.Modified,"studio pair startup");
                Verify(f.Current.Length==58 && f.Current[35]==0 && f.Current[31]==0 && f.Current[14]==1 && f.Current[22]==1 && f.Current[6]==0 &&
                    f.Current[11]==-24,"studio route and safe output level");
                if(preview) Snapshot(f,Path.Combine(scratch,"preview.png"));
                var msg=new Message();
                Verify(f.ProcessCmdKey(ref msg,Keys.E) && f.page==TonePage.Eq,"open post EQ");
                if(preview) Snapshot(f,Path.Combine(scratch,"eq.png"));
                foreach(int i in new[]{15,16,17,18,19,20,21})
                {
                    var area=DialArea(i);
                    Verify(f.Hit(new PointF(area.X+area.Width/2,area.Y+70))==20+i,"EQ hit "+i);
                    Verify(f.ProcessCmdKey(ref msg,Keys.Tab) && f.keyFocus==i,"EQ tab order "+i);
                }
                f.SetDial(21,0);
                Verify(Tone.Dials[21].Format(f.Current[21])=="Off","cabinet off in the default language");
                f.ProcessCmdKey(ref msg,Keys.Up);
                Verify(f.Current[21]>0,"cabinet key");
                int hz=f.Current[1];
                var rail=DialArea(15);
                int x=(int)(rail.Left+rail.Width/2);
                int startGain=f.Current[15];
                f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,(int)rail.Top+5,0));
                Verify(f.Current[15]==startGain && f.drag==-1,"band labels do not jump to maximum gain");
                f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,(int)SliderTop,0));
                Verify(f.Current[15]==12,"first slider top");
                f.OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,x,(int)SliderBottom,0));
                f.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,x,(int)SliderBottom,0));
                Verify(f.Current[15]==-12 && f.Current[1]==hz,"slider 15 independent of attack graph");
                f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,2,x,(int)SliderBottom,0));
                Verify(f.Current[15]==startGain,"reset EQ fader to preset");
                f.SetDial(15,-12);
                f.ProcessCmdKey(ref msg,Keys.Q);
                f.ProcessCmdKey(ref msg,Keys.T);
                Verify(f.Current[22]==0 && f.Current[14]==0 && f.Modified,"EQ and crossover off");
                f.DoButton(7);
                Verify(f.side==0 && p.Preset==Tone.ClickName && !f.Modified,"reference A");
                Verify(f.Current.Length==58 && f.Current[35]==0 && f.Current[31]==0 && f.Current[0]==140 && f.Current[1]==2800 && f.Current[2]==100 &&
                    f.Current[3]==32 && f.Current[5]==85 && f.Current[6]==0 && f.Current[7]==85 &&
                    f.Current[11]==-24 && f.Current[12]==95 && f.Current[13]==5000,"clean click settings");
                for(int i=14;i<23;i++)Verify(f.Current[i]==0,"legacy routing "+i);
                f.DoButton(8);
                Verify(f.Current[15]==-12 && f.Current[21]>0 && f.Current[22]==0,"independent EQ values in B");
                f.DoButton(12);
                Verify(f.page==TonePage.Attack && f.keyFocus<0,"return to attack page");
                foreach(int i in new[]{0,2,12,1,3,13,4,5,6,7,8,9,10,11})
                {
                    var area=DialArea(i);
                    Verify(f.Hit(new PointF(area.X+area.Width/2,area.Y+70))==20+i,"dial hit "+i);
                    Verify(f.ProcessCmdKey(ref msg,Keys.Tab) && f.keyFocus==i,"tab order "+i);
                }
                f.SetDial(13,7000);
                f.SetHz(HzX(2500));
                Verify(f.Current[13]==6000 && f.Current[1]==2500 && f.Modified,"separate frequencies");
                f.SetDial(12,0);
                f.DoButton(7);
                f.LoadTone(p.Tones.FindIndex(t=>t.Name==Tone.DefaultName));
                Verify(f.side==0 && p.Preset==Tone.DefaultName && !f.Modified,"preserved A");
                Verify(f.Current.Length==58 && f.Current[35]==0 && f.Current[31]==0 && f.Current[0]==100 && f.Current[1]==2800 && f.Current[2]==100 &&
                    f.Current[3]==42 && f.Current[5]==25 && f.Current[6]==0 && f.Current[7]==85 &&
                    f.Current[11]==-24 && f.Current[12]==0,"clean attack settings");
                int[] a=(int[])f.Current.Clone();
                f.DoButton(8);
                Verify(f.Current[12]==0 && f.Current[13]==6000 && f.Current[1]==2500,"B edits survive toggle");
                f.LoadTone(p.Tones.FindIndex(t=>t.Name=="K5 · Ровно"));
                Verify(p.Preset=="K5 · Ровно" && f.Current[0]==0 && f.Current[7]==0 && !f.Modified,"B without emphasis");
                for(int i=0;i<Tone.Dials.Length;++i)
                    if(i!=0 && i!=7) Verify(f.Current[i]==a[i],"matching A/B dial "+i);
                Verify(f.Hit(new PointF(300,170))<0,"no hidden control over chart");
                f.SetDial(7,50);
                Verify(f.Modified && f.Current[7]==50,"adjust brightness");
                f.DoButton(7);
                Verify(f.Current[7]==85 && !f.Modified,"A independent of B");
            }
            p.Preset=Tone.ClickName;
            using(var f=new MainWindow(p))
            {
                Verify(f.side==0 && !f.Modified && f.Current[12]==95,"reopen reference A");
                f.DoButton(8);
                Verify(p.Preset==Tone.StudioName && !f.Modified,"reopen studio B");
            }
            p.Preset="K5 · Ровно";
            using(var f=new MainWindow(p))
            {
                Verify(f.side==1 && f.Current[7]==0,"reopen B without emphasis");
                f.DoButton(7);
                Verify(p.Preset==Tone.DefaultName && f.Current[0]==100 && f.Current[7]==85,"restore attack in A");
            }
            p.Preset="K5 · Сталь";
            using(var f=new MainWindow(p))
            {
                Verify(f.engine==null && f.processor==null && !f.bypass,"silent start");
                f.ClientSize=new Size(W,H);
                // A native driver can pump UI messages while the processor is still being opened.
                using(var canvas=new Bitmap(W,H))
                using(var g=Graphics.FromImage(canvas))
                {
                    f.engine=new AsioEngine();
                    f.Meters(g);
                    f.StopAudio();
                }
                Verify(f.Current[1]==2800 && f.Current[6]==0 && f.Current[7]==0,"clean steel startup");
                f.SetDial(1,3150);
                Verify(f.Modified && f.Current[1]==3150,"dial");
                f.DoButton(8);
                Verify(f.Current[1]==2150 && f.Current[6]==0 && f.Current[7]==0 && !f.Modified,"independent finger preset in B");
                f.DoButton(9); f.DoButton(7);
                Verify(f.Current[1]==2150 && f.preset==1 && !f.Modified,"copy B into A");
                f.LoadTone(0);
                f.DoButton(10); Verify(f.bypass,"bypass");
                f.DoButton(11); Verify(f.listen && !f.bypass,"solo cancels bypass");
                f.DoButton(10); Verify(f.bypass && !f.listen,"bypass cancels solo");
                f.DoButton(11); f.StopAudio();
                Verify(!f.listen,"solo does not persist across restart");
                f.DoButton(3); Verify(f.preset==p.FactoryCount-1,"previous wrap");
                f.DoButton(5); Verify(f.preset==0,"next wrap");
                f.DoButton(8); f.LoadTone(2); f.DoButton(7);
                Verify(f.preset==0 && !f.Modified,"each comparison slot keeps its own preset");
                f.DoButton(9); f.DoButton(8);
                Verify(f.preset==0 && !f.Modified,"copy includes preset name and reset values");
                f.SetHz(HzX(2025));Verify(f.Current[1]==2025,"chart roundtrip");
                f.SetDial(1,int.MaxValue);Verify(f.Current[1]==5500,"clamping");
                f.ClientSize=new Size(850,590);
                var pt=f.PointOnSurface(new Point((int)(f.LeftPad+f.Zoom*992),(int)(f.TopPad+f.Zoom*111)));
                Verify(f.Hit(pt)==10,"resized hit target");
                if(preview)Snapshot(f,Path.Combine(scratch,"small.png"));
                Verify(f.engine==null,"no input opened");
            }
            p.Preset="K5 · Пальцы";
            using(var f=new MainWindow(p)) {
                Verify(f.side==1 && f.Current[1]==2150,"reopen B with finger preset");
                f.DoButton(7);
                Verify(f.Current[1]==2800 && !f.Modified,"reopening B keeps steel on A");
            }
            using(var s=new SetupDialog(p))
            {
                foreach(Control c in s.Controls)Verify(c.Bounds.Right<=s.ClientSize.Width+1 && c.Bounds.Bottom<=s.ClientSize.Height+1,"settings bounds");
            }
            Verify(SetupDialog.Preferred(new[]{"Other","Focusrite USB ASIO"})==1,"prefer USB");
            string collision=Path.Combine(scratch,"settings-"+Guid.NewGuid().ToString("N")+".xml");
            try
            {
                string payload="50,2250,78,56,1,44,31,20,32,80,-85,-9";
                File.WriteAllText(collision,"<clank><tone name='"+p.Tones[0].Name+"'>"+payload+
                    "</tone><tone name='Мой K5'>"+payload+"</tone></clank>");
                var recovered=Preferences.Load(collision);
                Verify(recovered.Tones.Count==recovered.FactoryCount+1 &&
                    recovered.Tones[recovered.FactoryCount].Name=="Мой K5" &&
                    recovered.Tones[0].Values[0]==p.Tones[0].Values[0],
                    "one conflicting name must not hide all other presets or change factory values");
            }
            finally { if(File.Exists(collision))File.Delete(collision); }
            string v16File=collision+".16",v17File=collision+".17";
            string recent=collision+".15",previous=collision+".14",legacy=collision+".old";
            try
            {
                const string before="<clank version='1.3' input='device' buffer='256' preset='Test'><tone name='Test'>50,2250,78,56,1,44,31,20,32,80,-85,-9</tone></clank>";
                File.WriteAllText(legacy,before);
                var migrated=Preferences.LoadCurrent(collision,previous,legacy);
                Verify(migrated.Input=="device" && migrated.Buffer==256 && migrated.Preset==Tone.VoiceName &&
                    migrated.Tones[migrated.FactoryCount].Values[7]==20,"legacy input, user patch and voice default");
                const string v14="<clank version='1.4' input='device14' buffer='128'><tone name='Saved'>50,2250,78,56,1,44,31,20,32,80,-85,-9,1</tone></clank>";
                File.WriteAllText(previous,v14);
                migrated=Preferences.LoadCurrent(collision,previous,legacy);
                int[] imported=migrated.Tones.Find(t=>t.Name=="Saved").Values;
                Verify(migrated.Input=="device14" && migrated.Buffer==128 && migrated.Preset==Tone.VoiceName &&
                    imported.Length==58 && imported[35]==0 && imported[31]==0 && imported[7]==20 && imported[11]==-9 && imported[12]==0 &&
                    imported[13]==5000,"prefer 1.4 and discard its retired flag");
                const string v15="<clank version='1.5' driver='ASIO' input='device15' channel='1' buffer='256'>"+
                    "<tone name='Saved'>50,2250,78,56,1,44,31,20,32,80,-85,-9</tone>"+
                    "<tone name='K5 · Щелчок'>10,2250,78,56,1,44,31,20,32,80,-85,-9</tone></clank>";
                File.WriteAllText(recent,v15);
                migrated=Preferences.LoadCurrent(collision,recent,previous,legacy);
                Verify(migrated.Input=="device15" && migrated.Driver=="ASIO" && migrated.Channel==1 &&
                    migrated.Buffer==256 && migrated.Preset==Tone.VoiceName && migrated.Tones.Count==migrated.FactoryCount+2 &&
                    migrated.Tones.Find(t=>t.Name=="Saved").Values[12]==0 &&
                    migrated.Tones.Find(t=>t.Name==Tone.ClickName+" (1)").Values[0]==10,"1.5 migration and name collision");
                migrated.Preset="New";
                migrated.AddTone(new Tone("New",migrated.Tones.Find(t=>t.Name==Tone.ClickName).Values));
                migrated.Save(collision);
                var saved=Preferences.LoadCurrent(collision,recent,previous,legacy);
                Verify(saved.Preset=="New" && saved.Tones.Find(t=>t.Name=="New").Values[7]==85 &&
                    saved.Tones.Find(t=>t.Name=="New").Values[12]==95 && saved.Tones.Find(t=>t.Name=="New").Values[13]==5000 &&
                    saved.Tones.Find(t=>t.Name=="Saved").Values.Length==58 && File.ReadAllText(recent)==v15 &&
                    File.ReadAllText(previous)==v14 && File.ReadAllText(legacy)==before,"independent settings and click");

                const string v16="<clank version='1.6' driver='MME' input='device16' output='monitor16' "+
                    "channel='0' rate='44100' buffer='512' preset='Saved'>"+
                    "<tone name='Saved'>135,2925,78,56,1,44,31,20,32,80,-85,-9,73,4250</tone></clank>";
                File.WriteAllText(v16File,v16);
                migrated=Preferences.LoadCurrent(v17File,v16File,recent,previous,legacy);
                Verify(migrated.Driver=="MME" && migrated.Input=="device16" && migrated.Output=="monitor16" &&
                    migrated.Channel==0 && migrated.Rate==44100 && migrated.Buffer==512 &&
                    migrated.Preset==Tone.VoiceName && migrated.Tones.Count==migrated.FactoryCount+1,
                    "prefer 1.6 audio settings and start on the new B");
                int[] expected={135,2925,78,56,1,44,31,20,32,80,-85,-9,73,4250,0,0,0,0,0,0,0,0,0,60,37,2,70,1500,3,0,0,0,55,1,-6,0,-22,0,250,0,750,0,15,15000,0,0,0,0,0,0,0,0,0,0,0,60,0,0};
                Verify(System.Linq.Enumerable.SequenceEqual(migrated.Tones.Find(t=>t.Name=="Saved").Values,expected),
                    "keep all fourteen custom controls during 1.6 migration");
                const string data="135,2925,78,56,1,44,31,20,32,80,-85,-9,73,4250";
                string v17="<clank version='1.7' driver='ASIO' input='device17' channel='1' buffer='128'>"+
                    "<tone name='"+Tone.StudioName+"'>"+data+"</tone>"+
                    "<tone name='"+Tone.StudioName+" (1)'>"+data+"</tone></clank>";
                File.WriteAllText(v17File,v17);
                string v18File=collision+".18",v19File=collision+".19";
                try
                {
                    migrated=Preferences.LoadCurrent(v19File,v18File,v17File,v16File);
                    Verify(migrated.Preset==Tone.VoiceName && migrated.Input=="device17" && migrated.Tones.Count==migrated.FactoryCount+2 &&
                        System.Linq.Enumerable.SequenceEqual(migrated.Tones.Find(t=>t.Name==Tone.StudioName+" (2)").Values,expected),
                        "preserve 1.7 values and avoid collisions with factory and user names");
                    string data18=data+",1,-1,2,-3,4,-5,6,37,1";
                    string v18="<clank version='1.8' driver='ASIO' input='device18' channel='1' buffer='256'>"+
                        "<tone name='"+Tone.VoiceName+"'>"+data18+"</tone>"+
                        "<tone name='"+Tone.VoiceName+" (1)'>"+data18+"</tone></clank>";
                    File.WriteAllText(v18File,v18);
                    migrated=Preferences.LoadCurrent(v19File,v18File,v17File,v16File);
                    int[] expected18={135,2925,78,56,1,44,31,20,32,80,-85,-9,73,4250,1,-1,2,-3,4,-5,6,37,1,60,37,2,70,1500,3,0,0,0,55,1,-6,0,-22,0,250,0,750,0,15,15000,0,0,0,0,0,0,0,0,0,0,0,60,0,0};
                    Verify(migrated.Preset==Tone.VoiceName && migrated.Input=="device18" && migrated.Buffer==256 &&
                        migrated.Tones.Count==migrated.FactoryCount+2 &&
                        System.Linq.Enumerable.SequenceEqual(migrated.Tones.Find(t=>t.Name==Tone.VoiceName+" (2)").Values,expected18) &&
                        System.Linq.Enumerable.SequenceEqual(migrated.Tones.Find(t=>t.Name==Tone.VoiceName+" (1)").Values,expected18),
                        "prefer 1.8, keep all 23 values, disable new modules and avoid name collisions");
                    migrated.Preset="Saved";
                    int[] custom={135,2925,78,56,1,44,31,20,32,80,-85,-9,73,4250,1,-1,2,-3,4,-5,6,37,1,83,56,4,91,1775,-4,1,1};
                    migrated.AddTone(new Tone("Saved",custom));
                    migrated.Save(v19File);
                    saved=Preferences.LoadCurrent(v19File,v18File,v17File,v16File,recent,previous,legacy);
                    Verify(saved.Preset=="Saved" && Path.GetFileName(Preferences.FileName)=="settings-2.6.xml" &&
                        File.ReadAllText(v19File).Contains("version=\"2.6\"") && File.ReadAllText(v16File)==v16 &&
                        File.ReadAllText(v17File)==v17 && File.ReadAllText(v18File)==v18 &&
                        System.Linq.Enumerable.SequenceEqual(saved.Tones.Find(t=>t.Name=="Saved").Values,
                            System.Linq.Enumerable.Concat(custom,new[]{0,55,1,-6,0,-22,0,250,0,750,0,15,15000,0,0,0,0,0,0,0,0,0,0,0,60,0,0})),
                        "2.6 preserves all 31 controls and leaves 1.8, 1.7 and 1.6 unchanged");
                    using(var f=new MainWindow(saved))
                    {
                        Verify(f.side==1 && f.Current[21]==37 && !f.Modified,"restore custom B with cabinet");
                        f.DoButton(7);
                        Verify(saved.Preset==Tone.ClickName && f.Current[21]==0,"custom B keeps a separate reference A");
                    }
                }
                finally
                {
                    if(File.Exists(v18File))File.Delete(v18File);
                    if(File.Exists(v19File))File.Delete(v19File);
                }
            }
            finally
            {
                if(File.Exists(collision))File.Delete(collision);
                if(File.Exists(v16File))File.Delete(v16File);
                if(File.Exists(v17File))File.Delete(v17File);
                if(File.Exists(recent))File.Delete(recent);
                if(File.Exists(previous))File.Delete(previous);
                if(File.Exists(legacy))File.Delete(legacy);
            }
            Verify(SetupDialog.Preferred(new[]{"Other"})==-1,"unselected unknown interface");
            Verify(SetupDialog.Preferred(new[]{"Loopback 1+2 (Focusrite USB)","Analogue 1+2 (Focusrite USB)"})==1,
                "prefer instrument to virtual playback input");
            Verify(SetupDialog.Preferred(new[]{"Focusrite USB Loopback"})==-1,"never suggest a playback input");
            Verify(SetupDialog.AudioSelection(new[]{"Built-in mic"},"Scarlett")==-1 &&
                   SetupDialog.AudioSelection(new[]{"Built-in mic"},"")==-1,
                "never default to a different or unidentified microphone");
            Verify(SetupDialog.AudioSelection(new[]{"Scarlett 2i2"},"Scarlett Solo")==-1,
                "disconnected selected interface requires confirmation");
            Verify(SetupDialog.AudioSelection(new[]{"Mic","Mic"},"Mic")==-1 &&
                   SetupDialog.AudioSelection(new[]{"Mic","Bass"},"Bass")==1,
                "do not open the first of two identically named endpoints");
            Verify(SetupDialog.AudioSelection(new[]{"Stereo mix"},"Stereo mix")==-1,
                "ignore persisted playback capture");
            Verify(AudioRoute.IsMonitor("Стерео микшер (HD Audio)") && AudioRoute.IsMonitor("Stereo Mix") &&
                AudioRoute.IsMonitor("Focusrite Loopback 1+2") && !AudioRoute.IsMonitor("Analogue 1 + 2 (Focusrite USB)"),
                "exclude playback capture devices");
            foreach(int rate in new[]{44100,48000,88200,96000,192000})
                Verify(AsioEngine.DriverRate(rate)==rate,"follow the existing driver rate");
            foreach(double bad in new[]{0.0,Double.NaN,44100.5,384000.0})
            {
                bool refused=false;
                try {AsioEngine.DriverRate(bad);}catch(NotSupportedException){refused=true;}
                Verify(refused,"unsupported driver rate");
            }
        }
        static void Snapshot(Form f,string file)
        {
            using(var bmp=new Bitmap(f.ClientSize.Width,f.ClientSize.Height))
            using(Graphics g=Graphics.FromImage(bmp))
            {
                ((MainWindow)f).OnPaint(new PaintEventArgs(g,f.ClientRectangle));
                bmp.Save(file,ImageFormat.Png);
            }
        }
    }

    internal static class Suite
    {
        [STAThread] static int Main(string[] args)
        {
            if(args.Length<1 || !Directory.Exists(args[0]))return 2;
            try
            {
                if(args.Length==2 && args[1]=="--pedal-reference")
                {
                    SignalTests.WritePedalReference(Path.Combine(args[0],"pedal-reference.bin"));
                    return 0;
                }
                Application.EnableVisualStyles();
                AudioChecks(args[0]);
                bool preview=Array.IndexOf(args,"--preview")>=0;
                MainWindow.TestPanel(args[0],preview);
                MainWindow.TestShapeUi(args[0],preview);
                MainWindow.TestMonitorUi(args[0],preview);
                MainWindow.TestDropUi(args[0],preview);
                Console.WriteLine("PASS  Window, presets A/B, navigation, graph, DPI geometry, silent startup");
                NamFileTests.Run(args[0]);
                NamWaveNetTests.Run();
                NamComparisonTests.CheckRates();
                var model=NamComparisonTests.SyntheticModel();
                NamComparisonTests.CheckMatch(model);
                NamComparisonTests.VerifyModel(model);
                int modelArg=Array.IndexOf(args,"--nam-model");
                if(modelArg>=0)
                {
                    if(modelArg+1>=args.Length)throw new ArgumentException("Missing NAM file path.");
                    string path=args[modelArg+1];
                    NamFileTests.VerifyActual(path);
                    model=NamFile.Load(path);
                    NamComparisonTests.VerifyModel(model);
                    NamComparisonTests.Benchmark(model);
                }
                MainWindow.TestNamUi(args[0],model,preview);
                Console.WriteLine("PASS  NAM model validation, inference, sample rates and A/B controls");
                return 0;
            }
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
        static void AudioChecks(string dir)
        {
            DropTests.Run(dir);
            MonitorTests.Run(dir);
            ShapeTests.Run(dir);
            RiffTransportTests.Run();
            RiffWaveTests.Run(dir);
            RiffRenderTests.Run();
            RiffDemoTests.Run(dir);
            MachineTests.Run(dir);
            MachineAttackTests.Run();
            StudioTests.Run();
            VoiceTests.Run(dir);
            OutputStageTests.Run();
            AttackTests.Run();
            SignalTests.Run(dir);Console.WriteLine("PASS  DSP, limits, dynamics, streaming, XML presets");
            AsioTests.Run();Console.WriteLine("PASS  ASIO layout, channels, conversion, double buffers");
            WaveTests.Run();Console.WriteLine("PASS  WinMM channels, full PCM16 round trip, absent device");
            Benchmark(Tone.VoiceName);
            Benchmark(Tone.PairIIName);
            Benchmark(Tone.MachineName);
            Benchmark(Tone.PunchName);
            Benchmark(Tone.EdgeName);
            Benchmark(Tone.StageName);
            Benchmark(Tone.MonitorName);
            Benchmark(Tone.PunchDIName);
            Benchmark(Tone.PunchCleanName);
            Benchmark(Tone.BrokenMidName);
        }
        static void Benchmark(string name)
        {
            var processor=new Processor(48000,Tone.Factory().Find(t=>t.Name==name).Values,false);
            var input=new float[128];var output=new float[128];
            var rng=new Random(380);
            for(int i=0;i<128;++i)input[i]=(float)(rng.NextDouble()*.16-.08);
            processor.Process(input,output,input.Length);
            var timer=Stopwatch.StartNew();
            for(int n=0;n<3750;++n) processor.Process(input,output,input.Length);
            Console.WriteLine("BENCH {0}, 10 s of synthetic data, 48 kHz / 128, in {1} ms (DSP only)",name,timer.ElapsedMilliseconds);
        }
    }
}
