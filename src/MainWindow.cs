using System;
using System.Drawing;
using System.IO;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("ClankLab")]
[assembly: System.Reflection.AssemblyProduct("ClankLab")]
[assembly: System.Reflection.AssemblyVersion(ClankLab.Program.Version+".0")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace ClankLab
{
    internal static class Program
    {
        internal const string Version="2.6.0";
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [STAThread] static void Main(string[] args)
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Preferences pref;
            try {
                string path=Preferences.FileName,folder=Path.GetDirectoryName(path);
                pref=Preferences.LoadCurrent(path,Path.Combine(folder,"settings-2.5.xml"),
                    Path.Combine(folder,"settings-2.4.xml"),Path.Combine(folder,"settings-2.3.xml"),
                    Path.Combine(folder,"settings-2.0.xml"),Path.Combine(folder,"settings-1.9.xml"),
                    Path.Combine(folder,"settings-1.8.xml"),Path.Combine(folder,"settings-1.7.xml"),
                    Path.Combine(folder,"settings-1.6.xml"),Path.Combine(folder,"settings-1.5.xml"),
                    Path.Combine(folder,"settings-1.4.xml"),Path.Combine(folder,"settings.xml"));
            }
            catch(Exception ex)
            {
                MessageBox.Show(UiText.Pick("Could not read the settings. Using factory presets.\n", "Не удалось прочитать настройки. Запуск с заводскими пресетами.\n")+ex.Message,
                    "ClankLab",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                pref=new Preferences();
            }
            using(var window=new MainWindow(pref))
            {
                if(Array.IndexOf(args,"--compare")>=0)window.OpenInstalledComparison();
                Application.Run(window);
            }
        }
    }

    internal sealed partial class MainWindow : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int id,ref int value,int size);
        readonly Preferences prefs;
        readonly string settingsPath;
        readonly Timer timer=new Timer { Interval=40 };
        readonly int[][] slots=new int[2][];
        readonly int[] presetIds=new int[2];
        int preset { get {return presetIds[side];} set {presetIds[side]=value;} }
        int side,hover=-1,drag=-1,dragY,original,keyFocus=-1,clipTicks;
        const int GraphHit=19, GraphDrag=-2, LanguageHit=-3;
        const int CompareHit=-4, LoadModelHit=-5, CompareAHit=-6, CompareBHit=-7, MatchHit=-8;
        const int MachineTabHit=-9, MachineSwitchHit=-10;
        const int PairCompareHit=-17, AdaptiveHit=-18, ShapeTabHit=-19;
        const int MonitorTabHit=-20, SixBandHit=-21, NineBandHit=-22, MonitorOptionHit=-23;
        enum TonePage { Attack, Eq, Voice, Machine, Shape, Monitor }
        enum ComparisonMode { Editor, Nam, Pair }
        enum MatchStatus { Ready, StartAudio, PlayNotes, Applied }
        TonePage page;
        bool bypass,listen;
        readonly Tone factoryContour, factoryPair, factoryPairII;
        NamModel comparisonModel;
        ComparisonMode comparison;
        bool comparing { get {return comparison!=ComparisonMode.Editor;} }
        bool ComparingPair { get {return comparison==ComparisonMode.Pair;} }
        bool compareSecond, compareBypass;
        MatchStatus matchStatus;
        Processor processor;
        int actualRate;
        IAudioEngine engine;
        int[] Current { get {return slots[side];} }
        bool MachineEnabled { get { return Current[31]==1; } }
        bool OriginalOutput { get { return Current[54]==0; } }
        bool NineBands { get { return Current[53]==1; } }
        bool MonitorPreset { get { return prefs.Preset==Tone.MonitorName || prefs.Preset==Tone.StageName; } }
        bool DropPreset { get { return prefs.Preset==Tone.PunchDIName || prefs.Preset==Tone.PunchCleanName || prefs.Preset==Tone.BrokenMidName; } }
        int[] EffectiveValues { get {
            if(ComparingPair)return (compareSecond?factoryPairII:factoryPair).Values;
            return comparing ? factoryContour.Values : Current;
        } }
        bool EffectiveBypass { get { return comparing ? compareBypass : bypass; } }
        bool Modified
        {
            get {
                for(int i=0;i<Current.Length;++i)if(Current[i]!=prefs.Tones[preset].Values[i])return true;
                return false;
            }
        }
        float Zoom {get{return Math.Max(.01f,Math.Min(ClientSize.Width/(float)W,ClientSize.Height/(float)H));}}
        float LeftPad {get{return (ClientSize.Width-W*Zoom)/2;}}
        float TopPad {get{return (ClientSize.Height-H*Zoom)/2;}}
        PointF PointOnSurface(Point p) {return new PointF((p.X-LeftPad)/Zoom,(p.Y-TopPad)/Zoom);}
        Rectangle RegionAt(RectangleF r)
        {
            var a=Rectangle.Ceiling(R(LeftPad+r.X*Zoom,TopPad+r.Y*Zoom,r.Width*Zoom,r.Height*Zoom));
            a.Inflate(3,3);return a;
        }
        public MainWindow(Preferences settings, string settingsPath = null)
        {
            prefs=settings;
            this.settingsPath=settingsPath ?? Preferences.FileName;
            ApplyLanguage();
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            DoubleBuffered=true; ResizeRedraw=true; KeyPreview=true; BackColor=Bg;
            StartPosition=FormStartPosition.CenterScreen;
            Rectangle work=Screen.FromPoint(Cursor.Position).WorkingArea;
            float scale;
            using(Graphics g=CreateGraphics())scale=Math.Min(g.DpiX/96f,Math.Min((work.Width-40f)/W,(work.Height-65f)/H));
            ClientSize=new Size((int)(W*scale),(int)(H*scale));
            MinimumSize=new Size(Math.Min(800,Width),Math.Min(580,Height));
            if(string.IsNullOrEmpty(prefs.Driver))
            {
                var drivers=AsioEngine.Devices(); int ix=SetupDialog.Preferred(drivers);
                if(ix>=0){ prefs.Driver="ASIO";prefs.Input=drivers[ix]; }
            }
            int initial=prefs.Tones.FindIndex(t=>t.Name==prefs.Preset);
            int click=prefs.Tones.FindIndex(t=>t.Name==Tone.ClickName);
            int studio=prefs.Tones.FindIndex(t=>t.Name==Tone.StudioName);
            factoryContour=prefs.Tones[studio];
            int voice=prefs.Tones.FindIndex(t=>t.Name==Tone.VoiceName);
            factoryPair=prefs.Tones[voice];
            factoryPairII=prefs.Tones.Find(t=>t.Name==Tone.PairIIName);
            int metal=prefs.Tones.FindIndex(t=>t.Name==Tone.DefaultName);
            int punch=prefs.Tones.FindIndex(t=>t.Name==Tone.PunchName);
            int edge=prefs.Tones.FindIndex(t=>t.Name==Tone.EdgeName);
            if(initial<0)initial=voice;
            bool shape=initial==punch || initial==edge;
            if(DropPreset) SetPair(voice,initial,initial);
            else if(MonitorPreset) SetPair(edge,initial,initial);
            else if(shape) SetPair(punch,edge,initial);
            else if(prefs.Tones[initial].Values[31]==1) SetPair(studio,initial,initial);
            else if(prefs.Tones[initial]==factoryPairII) SetPair(voice,initial,initial);
            else if(initial==studio || initial==voice) SetPair(studio,voice,initial);
            else if(initial==click) SetPair(click,studio,initial);
            else if(initial<2) SetPair(0,1,initial);
            else if(initial==metal || prefs.Preset=="K5 · Ровно") SetPair(metal,initial==metal?click:initial,initial);
            else SetPair(click,initial,initial);
            if(DropPreset)page=TonePage.Eq;
            else if(MonitorPreset)page=TonePage.Monitor;
            else if(shape)page=TonePage.Shape;
            else if(MachineEnabled)page=TonePage.Machine;
            else if(initial==voice || initial==studio || Current[29]==1 || Current[30]==1)page=TonePage.Voice;
            timer.Tick+=UpdateLevels;
        }
        void SetPair(int a,int b,int selected)
        {
            presetIds[0]=a;
            presetIds[1]=b;
            side=selected==a ? 0 : 1;
            prefs.Preset=prefs.Tones[selected].Name;
            for(int i=0;i<2;i++)slots[i]=(int[])prefs.Tones[presetIds[i]].Values.Clone();
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e); int on=1;
            if(Environment.OSVersion.Version.Major>=6) DwmSetWindowAttribute(Handle,20,ref on,4);
        }
        void UpdateLevels(object sender,EventArgs e)
        {
            if(engine==null || processor==null)return;
            if(engine.Error!=null) { string reason=engine.Error;StopAudio(); Warn(reason);return; }
            if(Recording && transport.Position>=actualRate*RiffWave.MaxSeconds)FinishTransport();
            if(Recording || Playing)Invalidate(RegionAt(RecorderArea));
            if(processor.Clip){clipTicks=36;processor.Clip=false;} else if(clipTicks>0)--clipTicks;
            Invalidate(RegionAt(R(698,149,394,160))); Invalidate(RegionAt(R(428,16,317,49)));
        }
        void Warn(string message){MessageBox.Show(this,message,"ClankLab",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        void ApplyLanguage()
        {
            UiText.Russian=prefs.Russian;
            Text="ClankLab "+Program.Version+"  /  "+UiText.Pick("Bass processor", "Басовый процессор");
            Invalidate();
        }
        void SwitchLanguage()
        {
            prefs.Russian=!prefs.Russian;
            ApplyLanguage();
            if(!Persist())
            {
                prefs.Russian=!prefs.Russian;
                ApplyLanguage();
            }
        }
        bool Persist()
        {
            try {prefs.Save(settingsPath);return true;}
            catch(Exception ex){Warn(UiText.Pick("Could not save your settings.\n","Настройки не записаны.\n")+ex.Message);return false;}
        }
        bool Configure()
        {
            bool restart=engine!=null;
            StopAudio();
            bool accepted=false;
            try {using(var dialog=new SetupDialog(prefs))accepted=dialog.ShowDialog(this)==DialogResult.OK;}
            catch(Exception ex){Warn(UiText.Pick("Could not list audio devices.\n","Не удалось получить список устройств.\n")+ex.Message);}
            if(accepted)Persist();
            Invalidate();
            if(restart)StartAudio();
            return accepted;
        }
        void StartAudio()
        {
            if(engine!=null)return;
            if(string.IsNullOrEmpty(prefs.Input) && !Configure())return;
            try
            {
                string device=prefs.Input;
                if(AudioRoute.IsMonitor(device))
                    throw new InvalidOperationException(UiText.Pick("Select a physical bass input. System loopback recording is disabled.","Нужен физический вход баса. Запись системного микса отключена."));
                if(prefs.Driver=="ASIO") engine=new AsioEngine();
                else
                {
                    int i=SetupDialog.AudioSelection(WaveEngine.Inputs(),device);
                    int o=string.IsNullOrEmpty(prefs.Output)?-1:SetupDialog.AudioSelection(WaveEngine.Outputs(),prefs.Output);
                    if(i<0||o<0)throw new InvalidOperationException(UiText.Pick("The device is disconnected or its name is ambiguous. Select an identifiable input and output.","Устройство отключено или имена совпадают. Выберите уникальные вход и выход."));
                    device=i.ToString(CultureInfo.InvariantCulture);
                    engine=new WaveEngine(o);
                }
                engine.Start(device,prefs.Channel,prefs.Rate,prefs.Buffer,Handle,CreateStream);
                timer.Start();Invalidate();
            }
            catch(Exception ex){StopAudio();Warn(ex.Message+UiText.Pick("\nCheck the selected device in Audio (F2).","\nПроверьте устройство в разделе «Аудио» (F2)."));}
        }
        AudioProcess CreateStream(int hz)
        {
            actualRate=hz;
            processor=new Processor(hz,EffectiveValues,EffectiveBypass,!comparing && listen);
            if(comparison==ComparisonMode.Nam)processor.SetComparison(comparisonModel,compareSecond);
            transport=new RiffTransport(hz,processor);
            return transport.Process;
        }
        void StopAudio()
        {
            timer.Stop();
            FinishTransport();
            transport=null;
            IAudioEngine closing=engine;
            engine=null;
            if(closing!=null)closing.Dispose();
            processor=null;clipTicks=0;matchStatus=MatchStatus.Ready;
            if(!comparing)listen=false;
            Invalidate();
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing){ StopAudio();timer.Dispose(); }
            base.Dispose(disposing);
        }
        void CommitChange()
        {
            if(processor!=null)processor.Change(EffectiveValues,EffectiveBypass,!comparing && listen);
            Invalidate();
        }
        void SetComparisonMode(ComparisonMode mode)
        {
            Capture=false;drag=-1;keyFocus=-1;hover=-1;
            comparison=mode;
            compareSecond=false;
            compareBypass=false;
            matchStatus=MatchStatus.Ready;
            CommitChange();
            if(processor!=null)processor.SetComparison(mode==ComparisonMode.Nam?comparisonModel:null,false);
        }
        void EnterComparison(NamModel model)
        {
            comparisonModel=model;
            SetComparisonMode(ComparisonMode.Nam);
        }
        bool LoadComparison(string path)
        {
            NamModel model;
            try { model=NamFile.Load(path); }
            catch(IOException ex){Warn(UiText.Pick("Could not load the NAM model.\n","Не удалось загрузить модель NAM.\n")+ex.Message);return false;}
            catch(InvalidDataException ex){Warn(UiText.Pick("Unsupported NAM file.\n","Файл NAM не поддерживается.\n")+ex.Message);return false;}
            catch(UnauthorizedAccessException ex){Warn(UiText.Pick("Could not read the file.\n","Не удалось прочитать файл.\n")+ex.Message);return false;}
            if(comparison!=ComparisonMode.Nam)EnterComparison(model);
            else
            {
                comparisonModel=model;
                matchStatus=MatchStatus.Ready;
                if(processor!=null)processor.SetComparison(model,compareSecond);
                Invalidate();
            }
            return true;
        }
        void ChooseComparisonModel()
        {
            using(var dialog=new OpenFileDialog())
            {
                dialog.Title=UiText.Pick("Open Dingwall Bridge NAM","Открыть Dingwall Bridge NAM");
                dialog.Filter=UiText.Pick("NAM model (*.nam)|*.nam","Модель NAM (*.nam)|*.nam");
                dialog.RestoreDirectory=true;
                if(dialog.ShowDialog(this)==DialogResult.OK)LoadComparison(dialog.FileName);
            }
        }
        internal bool OpenInstalledComparison(string path=null)
        {
            if(path==null)path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClankLab","Models","Dingwall Bridge.nam");
            return File.Exists(path) && LoadComparison(path);
        }
        void ToggleComparison()
        {
            if(comparing){SetComparisonMode(ComparisonMode.Editor);return;}
            if(comparisonModel!=null){EnterComparison(comparisonModel);return;}
            if(!OpenInstalledComparison())ChooseComparisonModel();
        }
        void MatchLevels()
        {
            double trim;
            matchStatus=processor==null ? MatchStatus.StartAudio :
                processor.TryMatchComparison(out trim) ? MatchStatus.Applied : MatchStatus.PlayNotes;
            Invalidate();
        }
        void SelectPage(TonePage target)
        {
            Capture=false;drag=-1;keyFocus=-1;hover=-1;
            page=target;
            Invalidate();
        }
        void LoadTone(int n)
        {
            preset=n; prefs.Preset=prefs.Tones[n].Name;
            slots[side]=(int[])prefs.Tones[n].Values.Clone();
            if(DropPreset)SelectPage(TonePage.Eq);
            else if(MonitorPreset)SelectPage(TonePage.Monitor);
            else if(prefs.Preset==Tone.PunchName || prefs.Preset==Tone.EdgeName)SelectPage(TonePage.Shape);
            else if(MachineEnabled)SelectPage(TonePage.Machine);
            else SelectPage(page);
            CommitChange();
        }
        void CopySlot()
        {
            slots[1-side]=(int[])Current.Clone();
            presetIds[1-side]=preset;
        }
        void SaveTone()
        {
            string name=PanelDialog.Prompt(this,UiText.Pick("Save preset","Сохранить пресет"),UiText.Pick("Preset name","Название пресета"),preset<prefs.FactoryCount?UiText.Pick("My tone","Мой звук"):prefs.Tones[preset].Name);
            if(string.IsNullOrEmpty(name))return;
            int k=prefs.Tones.FindIndex(t=>string.Equals(t.Name,name,StringComparison.OrdinalIgnoreCase));
            if(k>=0 && k<prefs.FactoryCount){Warn(UiText.Pick("Factory preset names are reserved. Choose another name.","У заводского пресета должно остаться своё имя. Выберите другое."));return;}
            if(k>=0 && MessageBox.Show(this,string.Format(UiText.Pick("Replace preset “{0}”?", "Заменить пресет «{0}»?"),prefs.Tones[k].Name),"ClankLab",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            Tone old=k>=0?prefs.Tones[k]:null; string previous=prefs.Preset;
            try {prefs.AddTone(new Tone(name,Current));}
            catch(InvalidOperationException ex){Warn(ex.Message);return;}
            prefs.Preset=name;
            if(!Persist())
            {
                if(k>=0)prefs.Tones[k]=old; else prefs.Tones.RemoveAt(prefs.Tones.Count-1);
                prefs.Preset=previous;return;
            }
            preset=k>=0?k:prefs.Tones.Count-1;Invalidate();
        }
        void Choose()
        {
            var menu=new ContextMenuStrip{Font=new Font("Segoe UI",10),ShowCheckMargin=true,ShowImageMargin=false};
            for(int i=0;i<prefs.Tones.Count;++i)
            {
                if(i==prefs.FactoryCount)menu.Items.Add(new ToolStripSeparator());
                int n=i;
                var item=new ToolStripMenuItem(prefs.Tones[i].DisplayName.Replace("&","&&")){Checked=i==preset};
                item.Click+=(s,e)=>LoadTone(n);menu.Items.Add(item);
            }
            menu.Closed+=(s,e)=>BeginInvoke(new Action(menu.Dispose));
            menu.Show(this,RegionAt(Buttons[4]).Location+new Size(0,RegionAt(Buttons[4]).Height));
        }
        void Guide()
        {
            MessageBox.Show(this,
                UiText.Pick("1. Connect your bass, turn direct monitoring off and lower the headphone volume.\n\n","1. Подключите бас, отключите прямой мониторинг и убавьте громкость наушников.\n\n")+
                UiText.Pick("2. In Audio select your driver and instrument input. Start with 128 samples for ASIO. Press Start. A red input meter means clipping.\n\n","2. В «Аудио» выберите драйвер и вход баса. Для ASIO начните со 128 сэмплов. Нажмите «Старт». Красный цвет входа означает перегруз.\n\n")+
                UiText.Pick("R records clean DI while you hear the preset. Press R again to finish. F5 loops the take. Drag on the waveform to select a region, double-click to reset. Save DI keeps the full take.\n\n","R записывает чистый вход, в наушниках звучит пресет. Ещё раз R завершает запись. F5 повторяет её по кругу. Выделите фрагмент мышью, двойной щелчок вернёт весь рифф. «Сохранить DI» сохраняет полный дубль.\n\n")+
                UiText.Pick("3. Press F6 to compare Pair + Booster (1) with Pair + Booster II (2). F6 returns to your A/B slots. Export can save both sounds in one level-matched WAV.\n\n","3. F6 открывает сравнение «Пара + бустер» (1) и «Пара + бустер II» (2). Повторное нажатие F6 вернёт ваши слоты A/B. В «Экспорте» можно сохранить оба варианта в одном WAV с равным RMS.\n\n")+
                UiText.Pick("4. P opens Pickups & Booster. Select the string you are playing. D switches the pickup pair and H switches the clean booster. Try them separately.\n\n","4. P открывает «Датчики и бустер». Выберите струну вручную. Модель пары работает с одним входом баса. D включает и выключает пару, H — бустер. Сравните их по отдельности.\n\n")+
                UiText.Pick("For parallel drive, select K5 · Steel Machine in the preset menu. M opens the controls. Shift+M toggles Machine. Drive blend affects the upper bands. Mix on Attack controls the whole effect.\n\n","Для параллельного перегруза выберите пресет K5 · Steel Machine. M открывает панель, Shift+M включает и выключает Machine. «Доля драйва» действует на верхние полосы, «Смесь» на панели «Атака» — на весь эффект.\n\n")+
                UiText.Pick("E opens EQ. Press 6 or 9 there to select the band count. S opens Shape. Q toggles the selected EQ, mids and cuts. C opens Monitor for cabinet modes, tweeter and pre-drive settings. With Machine off, T splits at 180 Hz and 1.5 kHz.\n\n","E открывает EQ. На этой панели нажмите 6 или 9 для выбора числа полос. S открывает «Тембр». Q включает выбранный EQ, середину и срезы. C открывает «Мониторинг» с режимами кабинета, твитером и настройками перед перегрузом. При выключенном Machine клавиша T делит сигнал на 180 Гц и 1,5 кГц.\n\n")+
                UiText.Pick("5. Drag the orange marker to tune the clank. Drag a knob up or down (hold Shift for finer changes), right-click to enter a value, or double-click to reset it to the preset value.\n\n","5. На графике перетащите оранжевый маркер лязга. Тяните ручки вверх или вниз, с Shift — точнее. Правая кнопка — ввод числа, двойной щелчок — сброс к пресету.\n\n")+
                UiText.Pick("Space toggles bypass. L solos the attack and the high end of the drive before the EQ and cabinet. Keep the volume low in solo mode.\n\n","Пробел — обход. L — соло атаки и верха перегруза без EQ и кабинета. Не поднимайте громкость в соло.\n\n")+
                UiText.Pick("F4 opens the NAM comparison. Press 1 for factory Contour or 2 for the loaded Dingwall Bridge model. Play a phrase and press M to match B’s level. F4 returns to your presets.\n\n","F4 открывает сравнение с NAM. 1 — заводской «Контур», 2 — загруженная модель Dingwall Bridge. Сыграйте фразу и нажмите M, чтобы выровнять громкость B. F4 возвращает к пресетам.\n\n")+
                UiText.Pick("Tab selects a control. Arrow keys adjust it. Ctrl+S saves a preset, F2 opens Audio, F3 switches languages and Esc stops monitoring. A dot beside the preset name indicates unsaved changes.","Tab и стрелки — выбор и настройка ручек. Ctrl+S — сохранить пресет. F2 — аудио. F3 — язык. Esc — остановить звук. Точка у названия означает несохранённые изменения."),
                UiText.Pick("ClankLab  /  Quick start","ClankLab  /  Быстрый старт"),MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
        void DoButton(int n)
        {
            if(n<=RecordHit && n>=WaveHit){RiffAction(n);return;}
            if(n==PairCompareHit)
            {
                if(comparison!=ComparisonMode.Nam)
                    SetComparisonMode(ComparingPair?ComparisonMode.Editor:ComparisonMode.Pair);
                return;
            }
            if(n==CompareHit){ToggleComparison();return;}
            if(comparing)
            {
                switch(n)
                {
                    case CompareAHit: case CompareBHit:
                        compareSecond=n==CompareBHit;
                        if(ComparingPair){CommitChange();return;}
                        if(processor!=null)processor.SetComparison(comparisonModel,compareSecond);
                        Invalidate();return;
                    case MatchHit: if(!ComparingPair)MatchLevels();return;
                    case LoadModelHit: if(!ComparingPair)ChooseComparisonModel();return;
                    case 10: compareBypass=!compareBypass;CommitChange();return;
                }
                if(n!=LanguageHit && n!=0 && n!=1 && n!=2)return;
            }
            switch(n){
                case 0: if(engine==null)StartAudio();else StopAudio();break;
                case 1: Configure();break;
                case 2: Guide();break;
                case 3: LoadTone((preset+prefs.Tones.Count-1)%prefs.Tones.Count);break;
                case 4: Choose();break;
                case 5: LoadTone((preset+1)%prefs.Tones.Count);break;
                case 6: SaveTone();break;
                case 7: case 8: side=n-7;prefs.Preset=prefs.Tones[preset].Name;SelectPage(page);CommitChange();break;
                case 9: CopySlot();Invalidate();break;
                case 10: listen=false;bypass=!bypass;CommitChange();break;
                case 11: bypass=false;listen=!listen;CommitChange();break;
                case 12: SelectPage(TonePage.Attack);break;
                case 13: SelectPage(TonePage.Eq);break;
                case 16: SelectPage(TonePage.Voice);break;
                case MachineTabHit: SelectPage(TonePage.Machine);break;
                case ShapeTabHit: SelectPage(TonePage.Shape);break;
                case MonitorTabHit: SelectPage(page==TonePage.Monitor?TonePage.Eq:TonePage.Monitor);break;
                case SixBandHit: case NineBandHit:
                    SetDial(53,n==NineBandHit?1:0);
                    SelectPage(TonePage.Eq);
                    break;
                case MachineSwitchHit: SetDial(31,1-Current[31]);break;
                case AdaptiveHit: SetDial(35,1-Current[35]);break;
                case 14: SetDial(14,1-Current[14]);break;
                case 15: SetDial(22,1-Current[22]);break;
                case 17: SetDial(29,1-Current[29]);break;
                case 18: SetDial(30,1-Current[30]);break;
                case LanguageHit: SwitchLanguage();break;
                default:
                    int option=MonitorOptionHit-n;
                    if(page==TonePage.Monitor && option>=0 && option<MonitorOptions.Length)
                    {
                        keyFocus=OptionDial(option);
                        SetDial(keyFocus,Tone.Dials[keyFocus].Min+option%3);
                    }
                    break;
            }
        }
        int[] VisibleDials
        {
            get
            {
                switch(page)
                {
                    case TonePage.Shape: return ShapeOrder;
                    case TonePage.Voice: return VoiceOrder;
                    case TonePage.Machine: return OriginalOutput?MachineOrder:MachineNoCab;
                    case TonePage.Eq: return NineBands?EqNineOrders[Current[54]]:EqOrders[Current[54]];
                    case TonePage.Monitor: return MonitorOrders[Current[54]];
                    default: return DialOrder;
                }
            }
        }
        int Hit(PointF pt)
        {
            if(RecorderArea.Contains(pt))return RiffHit(pt);
            if(LanguageButton.Contains(pt))return LanguageHit;
            if(ComparisonButton.Contains(pt))return CompareHit;
            if(comparing)
            {
                for(int i=0;i<3;i++)if(Buttons[i].Contains(pt))return i;
                if(Buttons[10].Contains(pt))return 10;
                if(!ComparingPair && LoadModelButton.Contains(pt))return LoadModelHit;
                if(!ComparingPair && MatchButton.Contains(pt))return MatchHit;
                if(CompareAButton.Contains(pt))return CompareAHit;
                if(CompareBButton.Contains(pt))return CompareBHit;
                return -1;
            }
            if(MachineTab.Contains(pt))return MachineTabHit;
            if(ShapeTab.Contains(pt))return ShapeTabHit;
            if(PairCompareButton.Contains(pt))return PairCompareHit;
            if(page==TonePage.Voice && AdaptiveButton.Contains(pt))return AdaptiveHit;
            if(page==TonePage.Machine && MachineSwitch.Contains(pt))return MachineSwitchHit;
            if(page==TonePage.Eq || page==TonePage.Monitor)
            {
                if(MonitorTab.Contains(pt))return MonitorTabHit;
                if(page==TonePage.Eq)
                {
                    if(SixBandButton.Contains(pt))return SixBandHit;
                    if(NineBandButton.Contains(pt))return NineBandHit;
                }
                else for(int i=0;i<MonitorOptions.Length;i++)
                    if(MonitorOptions[i].Contains(pt))return MonitorOptionHit-i;
            }
            int count=page==TonePage.Voice?Buttons.Length:17;
            for(int i=0;i<count;++i)if(Buttons[i].Contains(pt))return i;
            foreach(int i in VisibleDials)if(ControlArea(i).Contains(pt))return 20+i;
            return Graph.Contains(pt)?GraphHit:-1;
        }
        void SetDial(int k,int val)
        {
            if(k==14 && MachineEnabled)return;
            Dial d=Tone.Dials[k];
            int safe=d.Clamp(val);
            if(Current[k]!=safe){Current[k]=safe;CommitChange();}
        }
        void SetHz(float x){SetDial(1,(int)Math.Round(XHz(Math.Max(Graph.Left,Math.Min(Graph.Right,x)))/25)*25);}
        void SetSlider(int k,float y)
        {
            Dial d=Tone.Dials[k];
            SetDial(k,d.Max-(int)Math.Round((y-SliderTop)*(d.Max-d.Min)/(SliderBottom-SliderTop)));
        }
        static string DialRange(int k)
        {
            Dial d=Tone.Dials[k];
            if(k!=25 && k!=33)return d.Min+" … "+d.Max+" "+d.Unit;
            var options=new string[d.Max-d.Min+1];
            for(int i=d.Min;i<=d.Max;i++)options[i-d.Min]=i+" = "+d.Format(i);
            return string.Join(", ",options);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);Focus();PointF pt=PointOnSurface(e.Location);int n=Hit(pt);
            if(n==WaveHit && e.Button==MouseButtons.Left){BeginSelection(pt.X,e.Clicks);return;}
            if(n>=20)
            {
                int k=n-20;keyFocus=k;Dial d=Tone.Dials[k];Invalidate();
                if(e.Button==MouseButtons.Right){
                    string label=DialName(k);
                    string s=PanelDialog.Prompt(this,label,label+" ("+DialRange(k)+")",Current[k].ToString());
                    int value; if(s==null)return;
                    if(int.TryParse(s,out value)&&value>=d.Min&&value<=d.Max)SetDial(k,value);
                    else Warn(UiText.Pick("Enter a whole number within the displayed range.","Введите целое число в указанном диапазоне."));
                } else if(e.Button==MouseButtons.Left) {
                    if(e.Clicks==2){SetDial(k,prefs.Tones[preset].Values[k]);return;}
                    if(IsSlider(k) && (pt.Y<SliderTop-8 || pt.Y>SliderBottom+8))return;
                    drag=k;original=Current[k];dragY=e.Y;Capture=true;
                    if(IsSlider(k))SetSlider(k,pt.Y);
                }
            }
            else if(e.Button==MouseButtons.Left)
            {
                keyFocus=-1;
                if(n==GraphHit){drag=GraphDrag;Capture=true;SetHz(pt.X);}
                else if(n>=0 || n<=LanguageHit)DoButton(n);
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);PointF pt=PointOnSurface(e.Location);
            if(drag==WaveHit)UpdateSelection(pt.X);
            else if(drag==GraphDrag)SetHz(pt.X);
            else if(IsSlider(drag))SetSlider(drag,pt.Y);
            else if(drag>=0)
            {
                Dial d=Tone.Dials[drag]; double pixels=(ModifierKeys&Keys.Shift)!=0?720:150;
                double change=(dragY-e.Y)*(d.Max-d.Min)/(pixels*Zoom);
                SetDial(drag,original+(int)Math.Round(change/d.Step)*d.Step);
            }
            else
            {
                int n=Hit(pt);if(n==hover)return;hover=n;
                Cursor=n==14 && MachineEnabled?Cursors.Default:n>=20?Cursors.SizeNS:
                    n==GraphHit || n==WaveHit?Cursors.SizeWE:n>=0||n<=LanguageHit?Cursors.Hand:Cursors.Default;
                Invalidate();
            }
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if(Capture)return;
            if(drag==WaveHit)EndSelection();
            drag=-1;
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if(drag==WaveHit)EndSelection();
            drag=-1;Capture=false;
        }
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=-1;Invalidate();}
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);int hit=Hit(PointOnSurface(e.Location));
            int k=hit==GraphHit?1:hit-20;
            if(k>=0)SetDial(k,Current[k]+Math.Sign(e.Delta)*Tone.Dials[k].Step);
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keys)
        {
            if(keys==Keys.R || keys==Keys.F5)
            {
                if((msg.LParam.ToInt64() & (1L<<30))==0)DoButton(keys==Keys.R?RecordHit:LoopHit);
                return true;
            }
            if(keys==Keys.F6)
            {
                if((msg.LParam.ToInt64() & (1L<<30))==0)DoButton(PairCompareHit);
                return true;
            }
            if(keys==Keys.F4 && !ComparingPair){DoButton(CompareHit);return true;}
            if(comparing)
            {
                switch(keys)
                {
                    case Keys.D1:case Keys.NumPad1:DoButton(CompareAHit);return true;
                    case Keys.D2:case Keys.NumPad2:DoButton(CompareBHit);return true;
                    case Keys.M:DoButton(MatchHit);return true;
                    case Keys.Control|Keys.O:DoButton(LoadModelHit);return true;
                    case Keys.Space:case Keys.F1:case Keys.F2:case Keys.F3:case Keys.Escape:break;
                    default:return base.ProcessCmdKey(ref msg,keys);
                }
            }
            switch(keys)
            {
                case Keys.Space:DoButton(10);return true;
                case Keys.L:DoButton(11);return true;
                case Keys.E:DoButton(page==TonePage.Eq?12:13);return true;
                case Keys.P:DoButton(page==TonePage.Voice?12:16);return true;
                case Keys.Shift|Keys.P:DoButton(AdaptiveHit);return true;
                case Keys.M:DoButton(page==TonePage.Machine?12:MachineTabHit);return true;
                case Keys.S:DoButton(page==TonePage.Shape?12:ShapeTabHit);return true;
                case Keys.C:DoButton(MonitorTabHit);return true;
                case Keys.D6:case Keys.NumPad6:case Keys.D9:case Keys.NumPad9:
                    if(page!=TonePage.Eq)return base.ProcessCmdKey(ref msg,keys);
                    DoButton(keys==Keys.D6 || keys==Keys.NumPad6?SixBandHit:NineBandHit);return true;
                case Keys.Shift|Keys.M:DoButton(MachineSwitchHit);return true;
                case Keys.D:DoButton(17);return true;
                case Keys.H:DoButton(18);return true;
                case Keys.T:DoButton(14);return true;
                case Keys.Q:DoButton(15);return true;
                case Keys.F1:Guide();return true;
                case Keys.F2:Configure();return true;
                case Keys.F3:DoButton(LanguageHit);return true;
                case Keys.Escape:StopAudio();return true;
                case Keys.Control|Keys.S:SaveTone();return true;
                case Keys.Tab:case Keys.Shift|Keys.Tab:
                    int[] order=VisibleDials;
                    int pos=Array.IndexOf(order,keyFocus);
                    if(keys==Keys.Tab)pos=(pos+1)%order.Length;
                    else pos=pos<=0?order.Length-1:pos-1;
                    keyFocus=order[pos];Invalidate();return true;
                case Keys.Left:case Keys.Right:case Keys.Up:case Keys.Down:
                    if(keyFocus<0)keyFocus=VisibleDials[0];
                    SetDial(keyFocus,Current[keyFocus]+((keys==Keys.Left||keys==Keys.Down)?-1:1)*Tone.Dials[keyFocus].Step);
                    return true;
            }
            return base.ProcessCmdKey(ref msg,keys);
        }
        string HelpText()
        {
            if((hover<=RecordHit && hover>=WaveHit) || drag==WaveHit)return RiffHelp();
            if(hover==LanguageHit)return UiText.Pick("Switch to Russian (F3).", "Переключить интерфейс на английский (F3).");
            if(ComparingPair)return UiText.Pick("1   Original     /     2   Pair + Booster II     /     Space   Bypass     /     F5   Loop DI     /     F6   Back to presets",
                "1   Оригинал     /     2   Пара + бустер II     /     Пробел   Обход     /     F5   Повтор DI     /     F6   Назад к пресетам");
            if(hover==PairCompareHit)return UiText.Pick("Compare both factory Pair + Booster presets without changing your slots (F6).",
                "Сравнить два заводских варианта «Пара + бустер», сохранив настройки слотов (F6).");
            if(hover==AdaptiveHit)return "Shift+P   /   "+Tone.Dials[35].Help;
            if(comparing)return UiText.Pick("1   Factory Contour     /     2   NAM     /     Space   Bypass     /     M   Match B level     /     F4   Back to presets",
                "1   Заводской контур     /     2   NAM     /     Пробел   Обход     /     M   Выровнять уровень B     /     F4   Назад к пресетам");
            if(hover==CompareHit)return UiText.Pick("Compare factory Contour with the Dingwall Bridge NAM model (F4).","Сравнить заводской «Контур» с моделью Dingwall Bridge NAM (F4).");
            if(listen)return UiText.Pick("FX Solo plays the clank, click and high end of the drive before the EQ and cabinet. Keep the volume low. Press L for the full signal.","Соло FX. Слышны лязг, щелчок и верх перегруза без EQ и кабинета. Не прибавляйте громкость. L вернёт полный звук.");
            if(hover==11)return UiText.Pick("Press L to hear the dynamic clank, click and high end of the drive on their own.","L выделяет динамическую часть лязга, щелчок и верх перегруза. Общая яркость в соло не слышна.");
            if(hover==4 && DropPreset && Current[54]==1)return UiText.Pick("Pedal mode bypasses the cabinet. Press C to choose Headphones or S to adjust mids and cuts.","В режиме «Педаль» кабинет выключен. Нажмите C, чтобы выбрать «Наушники», или S для настройки середины и срезов.");
            if(hover==7 || hover==8)return UiText.Pick("Switch slots while playing or looping a riff. Ctrl+S saves your preset.","Меняйте слот во время игры или повтора риффа. Ctrl+S сохраняет пресет.");
            if(hover==12||hover==13)return UiText.Pick("E switches between Attack and EQ. C opens Monitor for cabinet modes, tweeter and pre-drive settings.","E переключает «Атаку» и EQ. C открывает «Мониторинг» с режимами кабинета, твитером и настройками перед перегрузом.");
            if(hover==MonitorTabHit)return UiText.Pick("C switches between Monitor and EQ. Output mode changes the bass tone only.","C переключает «Мониторинг» и EQ. Режим выхода меняет только звук баса.");
            if(hover==SixBandHit || hover==NineBandHit)return UiText.Pick("Press 6 or 9 on this page to switch EQs. Both keep their settings. Q bypasses the selected EQ, mids and cuts.","На этой панели клавиши 6 и 9 меняют число полос. Оба EQ сохраняют настройки. Q отключает выбранный EQ, середину и срезы.");
            if(hover==MachineTabHit)return UiText.Pick("M opens the Machine controls. Shift+M switches the effect on or off.","M открывает панель Machine. Shift+M включает и выключает обработку.");
            if(hover==ShapeTabHit)return UiText.Pick("S opens Shape. Adjust parallel compression at the input, then mids and cuts at the output.","S открывает «Тембр». Настройте параллельное сжатие на входе, середину и срезы на выходе.");
            if(hover==MachineSwitchHit)return Tone.Dials[31].Help;
            if(hover==14 && MachineEnabled)return UiText.Pick("Machine fixes the crossovers at 300 Hz and 1.5 kHz. Switch it off to restore your three-band setting.","В Machine полосы разделены на 300 Гц и 1,5 кГц. Выключите Machine, чтобы вернуть настройку трёх полос.");
            if(hover==14)return UiText.Pick("T splits the signal into three bands at 180 Hz and 1.5 kHz. The EQ and cabinet have separate controls.","T включает разделение на три полосы по границам 180 Гц и 1,5 кГц. Эквалайзер и кабинет включаются отдельно.");
            if(hover==15)return UiText.Pick("Q toggles the selected EQ, parametric mids and cuts. The input compressor stays independent.","Q включает выбранный EQ, параметрическую середину и срезы. Входной компрессор работает отдельно.");
            if(hover==16)return UiText.Pick("P switches between Pickups & Booster and Attack. Changing pages preserves the sound.","P открывает «Датчики и бустер» и возвращает к «Атаке». Переключение панелей не меняет звук.");
            if(hover==17 || hover==18)return Tone.Dials[hover==17?29:30].Help;
            if(drag==GraphDrag||hover==GraphHit)return UiText.Pick("Drag the orange clank marker. Use Click Freq to tune the blue click band.","Перетащите оранжевый маркер лязга. Голубую полосу щелчка настройте ручкой «Част. щелчка».");
            if(hover==9)return UiText.Pick("Copy the current settings to the other comparison slot.","Скопировать текущие настройки в соседний слот сравнения.");
            if(hover==10||bypass)return UiText.Pick("Bypass retains the output level and peak limiter. Press Space to switch.","Обход оставляет общую громкость и защитный лимитер. Переключение — пробел.");
            if(Current[9]==0)return UiText.Pick("Mix is at zero. Turn it up on the Attack page to hear the effect.","Смесь на нуле. Чтобы услышать обработку, увеличьте «Смесь» на панели «Атака».");
            int k=drag>=0?drag:hover>=20?hover-20:keyFocus;
            if(hover<=MonitorOptionHit && MonitorOptionHit-hover<MonitorOptions.Length)k=OptionDial(MonitorOptionHit-hover);
            if(k==56 || k==57)
            {
                if(Current[6]==0)return UiText.Pick("Turn up Drive on the Attack page to hear the pre-drive settings.","Увеличьте перегруз на панели «Атака», чтобы услышать настройки перед перегрузом.");
                if(MachineEnabled && Current[32]==0)return UiText.Pick("Turn up Drive blend on the Machine page to hear these settings.","Увеличьте «Долю драйва» на панели Machine, чтобы услышать эти настройки.");
            }
            if(k>=32 && k<=34 && !MachineEnabled)return UiText.Pick("Switch Machine on with Shift+M to hear this control.","Включите Machine клавишами Shift+M, чтобы услышать эту настройку.");
            if(k>=38 && k<=43 && Current[22]==0)return UiText.Pick("The EQ is off. Press Q to hear the mids and cuts.","Эквалайзер выключен. Нажмите Q, чтобы услышать середину и срезы.");
            if(MachineEnabled)
            {
                if(k==4)return UiText.Pick("Level of the clean low band below 300 Hz.","Уровень чистого низа до 300 Гц.");
                if(k==8 && Current[33]==0)return UiText.Pick("The input compressor is off. Choose a ratio on the Machine page.","Входной компрессор выключен. Выберите степень сжатия на панели Machine.");
                if(k==8)return UiText.Pick("Amount of compression before the crossover. The clean bands have separate fixed compression.","Сжатие сигнала перед разделением полос. У чистых полос отдельная фиксированная компрессия.");
                if((k==6 || k==7 || k==21 || k==34) && Current[32]==0)return UiText.Pick("Drive blend is at zero. Turn it up on the Machine page to hear the parallel signal.","«Доля драйва» на нуле. Увеличьте её на панели Machine, чтобы услышать параллельный сигнал.");
                if(k==6)return OriginalOutput?UiText.Pick("Saturation in the upper bands. At zero you can still hear the 8×10 cabinet.","Насыщение верхних полос. На нуле всё ещё слышна окраска кабинета 8×10."):
                    UiText.Pick("Saturation in the upper bands. C opens Monitor for output mode and pre-drive settings.","Насыщение верхних полос. C открывает «Мониторинг» с режимом выхода и настройками перед перегрузом.");
                if(k==7)return UiText.Pick("Brightness of the parallel drive signal above 300 Hz.","Яркость параллельного сигнала перегруза выше 300 Гц.");
                if(k==21)return UiText.Pick("8×10 cabinet on the drive path only. Set to zero to switch it off.","Кабинет 8×10 действует только на ветвь драйва. На нуле кабинет выключен.");
            }
            if(IsSlider(k)&&Current[22]==0)return UiText.Pick("The EQ is off. Press Q to hear the slider settings.","Эквалайзер выключен. Нажмите Q, чтобы услышать изменения ползунков.");
            if(k>=23 && k<=25 && Current[29]==0)return UiText.Pick("The pickup pair is off. Turn it on to hear changes to the pickup model.","Пара выключена. Включите её, чтобы услышать настройки модели датчиков.");
            if(k>=26 && k<=28 && Current[30]==0)return UiText.Pick("The booster is off. Turn it on to hear the Character and Mid settings.","Бустер выключен. Включите его, чтобы услышать настройки характера и середины.");
            if(k>=0&&k<Tone.Dials.Length)return Tone.Dials[k].Help;
            if(engine==null)return UiText.Pick("Connect your bass, lower headphone volume, switch Direct Monitor off and press Start.","Подключите бас. Убавьте громкость наушников, отключите Direct Monitor и нажмите «Старт».");
            if(Recording)return UiText.Pick("Recording clean DI. Press R to finish. Changing a preset affects monitoring only.",
                "Идёт запись чистого входа. Нажмите R для завершения. Смена пресета влияет только на мониторинг.");
            if(Playing)return UiText.Pick("Press F6 to compare Pair + Booster I and II. Space toggles bypass. F5 returns to live input.",
                "F6 — сравнить «Пара + бустер» и II. Пробел — обход. F5 — вернуться к игре.");
            if(take!=null)return UiText.Pick("F5 loops the take. Drag on the waveform to select a region. Save DI keeps the complete original.",
                "F5 — повтор. Выделите фрагмент на графике записи. «Сохранить DI» сохраняет полный исходник.");
            return UiText.Pick("Drag a knob or use the mouse wheel. Right-click for an exact value. Double-click to reset.","Потяните ручку или прокрутите колесо. Правая кнопка — точное значение. Двойной щелчок — сброс.");
        }
    }
}
