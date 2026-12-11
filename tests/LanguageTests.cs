using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ClankLab
{
    internal sealed partial class MainWindow
    {
        static void TestLanguage(string scratch,bool preview)
        {
            string path=Path.Combine(scratch,"language-test.xml");
            string oldPath=Path.Combine(scratch,"language-legacy.xml");
            File.WriteAllText(oldPath,"<clank version='1.9' preset='K5 · Контур'/>");
            var oldPrefs=Preferences.Load(oldPath);
            Verify(!oldPrefs.Russian && oldPrefs.Preset==Tone.StudioName,"old XML defaults to English without changing the preset ID");
            File.WriteAllText(oldPath,"<clank language='unknown'/>");
            Verify(!Preferences.Load(oldPath).Russian,"unknown language falls back to English");
            var prefs=new Preferences { Driver="ASIO", Input="Test instrument" };
            const string userLabel="K5 · Pair + Booster";
            var userTone=new Tone(userLabel,prefs.Tones[0].Values);
            prefs.AddTone(userTone);
            using(var form=new MainWindow(prefs,path))
            using(var audio=new AsioEngine())
            {
                Verify(form.Text.Contains("Bass"), "English is the default interface language");
                Verify(prefs.Tones[form.preset].DisplayName==userLabel && Tone.Dials[21].Format(0)=="Off","English factory labels and units");
                form.ClientSize=new Size(W,H);
                var button=new Point((int)(LanguageButton.X+LanguageButton.Width/2),(int)(LanguageButton.Y+LanguageButton.Height/2));
                Verify(form.Hit(button)==LanguageHit,"language button has a dedicated hit target");
                foreach(var rect in Buttons)Verify(!rect.IntersectsWith(LanguageButton),"language button does not overlap another button");
                var values=form.Current;
                string presetId=prefs.Preset;
                form.engine=audio;
                try
                {
                    var message=new Message();
                    Verify(form.ProcessCmdKey(ref message,Keys.F3) && form.Text.Contains("Басовый"),"F3 changes the running interface");
                    Verify(prefs.Russian && Preferences.Load(path).Russian,"language is saved immediately");
                    Verify(ReferenceEquals(form.engine,audio) && ReferenceEquals(values,form.Current) && prefs.Preset==presetId,"changing language preserves audio, A/B values and preset identity");
                    Verify(prefs.Tones[form.preset].DisplayName==Tone.VoiceName && Tone.Dials[21].Format(0)=="Выкл.","existing tone and dial switch to Russian");
                    Verify(userTone.DisplayName==userLabel && Preferences.Load(path).Tones.Exists(t=>t.Name==userLabel),"custom names survive display translation and XML round trip");
                    form.OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,button.X,button.Y,120));
                    form.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,button.X,button.Y,0));
                    Verify(!prefs.Russian && !Preferences.Load(path).Russian && form.Text.Contains("Bass"),"click switches back to English and saves it");
                    Verify(form.engine==audio && prefs.Tones[form.preset].DisplayName==userLabel,"changing back preserves the engine and the selected tone");
                }
                finally { form.engine=null; }
            }
            prefs.Russian=true;
            prefs.Save(path);
            using(var reopened=new MainWindow(Preferences.Load(path),path))
            {
                Verify(reopened.Text.Contains("Басовый") && UiText.Russian,"the language survives restart");
                if(preview)
                {
                    reopened.ClientSize=new Size(W,H);
                    Snapshot(reopened,Path.Combine(scratch,"voice-ru.png"));
                }
            }
            UiText.Russian=false;
            Console.WriteLine("PASS  English and Russian UI, keyboard and mouse switching, preference migration, preset identities and audio continuity");
        }
    }
}
