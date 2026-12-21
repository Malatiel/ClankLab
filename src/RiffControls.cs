using System;
using System.IO;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ClankLab
{
    internal sealed partial class MainWindow
    {
        const int RecordHit=-11, LoopHit=-12, OpenRiffHit=-13, SaveRiffHit=-14, ExportHit=-15, WaveHit=-16;
        RiffTransport transport;
        RiffTake take;
        bool takeDirty,exporting;
        int from,to,anchor;
        bool Recording { get {return transport!=null && transport.Recording;} }
        bool Playing { get {return transport!=null && transport.Playing;} }

        void SetTake(RiffTake next,bool dirty)
        {
            take=next;
            takeDirty=dirty;
            from=0;to=take.Length;
            Invalidate();
        }

        void FinishTransport()
        {
            if(transport==null)return;
            var recorded=transport.Stop();
            if(recorded!=null)SetTake(recorded,true);
            Invalidate();
        }

        bool CanReplaceTake()
        {
            if(!takeDirty)return true;
            var result=MessageBox.Show(this,UiText.Pick(
                "Save the full clean recording before discarding it? Choose Cancel to keep it open.",
                "Сохранить полную чистую запись перед удалением из памяти? Для возврата нажмите «Отмена»."),
                UiText.Pick("Unsaved DI","Несохранённая запись DI"),
                MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button1);
            return result==DialogResult.No || (result==DialogResult.Yes && SaveDry());
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if(e.Cancel)return;
            if(exporting)
            {
                e.Cancel=true;
                Warn(UiText.Pick("Please wait for the WAV export to finish.","Дождитесь окончания экспорта WAV."));
                return;
            }
            FinishTransport();
            if(!CanReplaceTake())e.Cancel=true;
        }

        void RiffAction(int id)
        {
            if(drag==WaveHit || id==WaveHit)return;
            if((id==RecordHit && Recording) || (id==LoopHit && Playing)){FinishTransport();return;}
            if(Recording || (exporting && id!=LoopHit))return;
            if(id==OpenRiffHit){OpenRiff();return;}
            if(id==RecordHit)
            {
                if(transport==null || Playing)return;
                // A device can disconnect while a save prompt is open.
                if(!CanReplaceTake() || transport==null)return;
                transport.Record();
                Invalidate();
                return;
            }
            if(take==null)return;
            if(id==SaveRiffHit)SaveDry();
            if(id==ExportHit)ExportMenu();
            if(id==LoopHit && transport!=null)
            {
                if(to-from<take.Rate/20)
                {
                    Warn(UiText.Pick("Record at least 50 ms to loop a take.","Для повтора нужна запись длиной не менее 50 мс."));
                    return;
                }
                if(actualRate!=take.Rate)
                {
                    Warn(UiText.Pick("Set the device sample rate to ","Установите частоту устройства ")+take.Rate+
                        UiText.Pick(" Hz and restart audio. WAV export works at the original rate."," Гц и перезапустите звук. Для экспорта менять частоту не нужно."));
                    return;
                }
                transport.Play(take,from,to);
                Invalidate();
            }
        }

        int SampleAt(float x)
        {
            return (int)Math.Round(Math.Min(1,Math.Max(0,(x-WaveArea.Left)/WaveArea.Width))*(double)take.Length);
        }

        void BeginSelection(float x,int clicks)
        {
            if(take==null || Recording)return;
            if(clicks>=2)
            {
                from=0;to=take.Length;
                EndSelection();
                return;
            }
            anchor=SampleAt(x);
            drag=WaveHit;
            Capture=true;
        }
        void UpdateSelection(float x)
        {
            int end=SampleAt(x);
            if(Math.Abs(end-anchor)<take.Rate/20)return;
            from=Math.Min(anchor,end);
            to=Math.Max(anchor,end);
            Invalidate(RegionAt(RecorderArea));
        }
        void EndSelection()
        {
            if(Playing)transport.Play(take,from,to);
            Invalidate();
        }

        void OpenRiff()
        {
            using(var dialog=new OpenFileDialog())
            {
                dialog.Title=UiText.Pick("Open mono DI (up to 60 seconds)","Открыть моно DI до 60 секунд");
                dialog.Filter="WAV (*.wav)|*.wav";
                dialog.RestoreDirectory=true;
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                try
                {
                    int rate;
                    float[] data=RiffWave.Read(dialog.FileName,out rate);
                    if(!CanReplaceTake())return;
                    FinishTransport();
                    SetTake(new RiffTake(data,data.Length,rate),false);
                }
                catch(InvalidDataException ex){Warn(ex.Message);}
                catch(IOException ex){Warn(ex.Message);}
                catch(UnauthorizedAccessException ex){Warn(ex.Message);}
            }
        }

        string ChooseWav(string title,string name)
        {
            using(var dialog=new SaveFileDialog())
            {
                dialog.Title=title;
                dialog.Filter="WAV (*.wav)|*.wav";
                dialog.DefaultExt="wav";
                dialog.FileName="ClankLab-"+name+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".wav";
                dialog.RestoreDirectory=true;
                dialog.OverwritePrompt=false;
                dialog.FileOk+=(sender,args)=>{
                    if(!File.Exists(dialog.FileName) && string.Equals(Path.GetExtension(dialog.FileName),".wav",StringComparison.OrdinalIgnoreCase))return;
                    args.Cancel=true;
                    Warn(UiText.Pick("Choose a new .wav file name.","Укажите новое имя файла .wav."));
                };
                return dialog.ShowDialog(this)==DialogResult.OK?dialog.FileName:null;
            }
        }

        bool SaveDry()
        {
            string path=ChooseWav(UiText.Pick("Save full clean take","Сохранить полную чистую запись"),"DI");
            if(path==null)return false;
            try
            {
                RiffWave.Write(path,take.Samples,take.Length,take.Rate);
                takeDirty=false;
                Invalidate();
                return true;
            }
            catch(IOException ex){Warn(ex.Message);}
            catch(UnauthorizedAccessException ex){Warn(ex.Message);}
            catch(InvalidDataException ex){Warn(ex.Message);}
            return false;
        }

        enum RiffExport { Current, Pair, Shape, Steel, Punch, Demo }

        void ExportMenu()
        {
            var menu=new ContextMenuStrip {Font=new Font("Segoe UI",10)};
            if(!comparing)
            {
                string name=prefs.Tones[preset].DisplayName.Replace("&","&&");
                menu.Items.Add(UiText.Pick("Current preset WAV   /   ","WAV текущего пресета   /   ")+name+"…",null,(s,e)=>Export(RiffExport.Current));
            }
            menu.Items.Add(UiText.Pick("Pair + Booster vs II   /   RMS-matched WAV…",
                "Сравнить «Пара + бустер» и II   /   WAV с равным RMS…"),null,(s,e)=>Export(RiffExport.Pair));
            menu.Items.Add(UiText.Pick("Pair + Booster → Clean Punch → Mid Edge   /   RMS-matched WAV…",
                "Пара + бустер → Clean Punch → Mid Edge   /   WAV с равным RMS…"),null,(s,e)=>Export(RiffExport.Shape));
            menu.Items.Add(UiText.Pick("Mid Edge → Steel Pedal → Steel Phones   /   RMS-matched WAV…",
                "Mid Edge → Steel Pedal → Steel Phones   /   WAV с равным RMS…"),null,(s,e)=>Export(RiffExport.Steel));
            menu.Items.Add(UiText.Pick("Pair + Booster → Punch DI → Punch Clean → Broken Mid   /   RMS-matched WAV…",
                "Пара + бустер → Punch DI → Punch Clean → Broken Mid   /   WAV с равным RMS…"),null,(s,e)=>Export(RiffExport.Punch));
            menu.Items.Add(UiText.Pick("Demo set   /   DI + 3 factory presets + comparison…",
                "Демо   /   DI + 3 заводских пресета + сравнение…"),null,(s,e)=>Export(RiffExport.Demo));
            menu.Closed+=(s,e)=>BeginInvoke(new Action(menu.Dispose));
            menu.Show(this,RegionAt(ExportButton).Location,ToolStripDropDownDirection.AboveLeft);
        }

        async void Export(RiffExport kind)
        {
            if(exporting || Recording || take==null)return;
            string path;
            if(kind==RiffExport.Demo)
            {
                using(var dialog=new FolderBrowserDialog())
                {
                    dialog.Description=UiText.Pick("Choose a parent folder for a new ClankLab demo set. The four versions are matched by RMS.",
                        "Выберите папку для нового набора демо ClankLab. Уровни четырёх вариантов выровнены по RMS.");
                    if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                    path=Path.Combine(dialog.SelectedPath,"ClankLab-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
                }
            }
            else
            {
                if(kind==RiffExport.Pair)
                    path=ChooseWav(UiText.Pick("Factory Pair + Booster followed by II","Заводские пресеты «Пара + бустер» и «Пара + бустер II» по очереди"),"Pair-vs-II");
                else if(kind==RiffExport.Current)
                    path=ChooseWav(UiText.Pick("Export the selected preset","Экспорт выбранного пресета"),"FX");
                else
                {
                    string name=kind==RiffExport.Punch?"Pair-PunchDI-PunchClean-BrokenMid":
                        kind==RiffExport.Steel?"Edge-Pedal-Phones":"Pair-Punch-Edge";
                    path=ChooseWav(UiText.Pick("Factory presets at matched levels","Заводские пресеты с равным RMS"),name);
                }
                if(path==null)return;
            }
            var source=take;
            int start=from,end=to;
            var values=(int[])Current.Clone();
            exporting=true;
            Invalidate();
            try
            {
                await Task.Run(delegate {
                    var dry=source.Slice(start,end);
                    if(kind==RiffExport.Demo)RiffDemo.Export(path,dry,source.Rate);
                    else if(kind==RiffExport.Pair)RiffDemo.ExportPair(path,dry,source.Rate);
                    else if(kind==RiffExport.Shape)RiffDemo.ExportShape(path,dry,source.Rate);
                    else if(kind==RiffExport.Steel)RiffDemo.ExportSteel(path,dry,source.Rate);
                    else if(kind==RiffExport.Punch)RiffDemo.ExportPunch(path,dry,source.Rate);
                    else
                    {
                        var wet=RiffRender.Process(dry,dry.Length,source.Rate,values);
                        RiffWave.Write(path,wet,wet.Length,source.Rate);
                    }
                });
                MessageBox.Show(this,UiText.Pick("Saved to\n","Сохранено в\n")+path,"ClankLab",MessageBoxButtons.OK,MessageBoxIcon.Information);
            }
            catch(IOException ex){Warn(ex.Message);}
            catch(UnauthorizedAccessException ex){Warn(ex.Message);}
            catch(InvalidDataException ex){Warn(ex.Message);}
            finally {exporting=false;Invalidate();}
        }
    }
}
