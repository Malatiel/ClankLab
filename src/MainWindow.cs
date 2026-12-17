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
        internal const string Version="2.1.1";
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [STAThread] static void Main(string[] args)
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Preferences pref;
            try {
                string path=Preferences.FileName,folder=Path.GetDirectoryName(path);
                pref=Preferences.LoadCurrent(path,Path.Combine(folder,"settings-1.9.xml"),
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
        enum TonePage { Attack, Eq, Voice, Machine }
        enum MatchStatus { Ready, StartAudio, PlayNotes, Applied }
        TonePage page;
        bool bypass,listen;
        readonly Tone factoryContour;
        NamModel comparisonModel;
        bool comparing, compareNam, compareBypass;
        MatchStatus matchStatus;
        Processor processor;
        int actualRate;
        IAudioEngine engine;
        int[] Current { get {return slots[side];} }
        bool MachineEnabled { get { return Current[31]==1; } }
        int[] EffectiveValues { get { return comparing ? factoryContour.Values : Current; } }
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
            int metal=prefs.Tones.FindIndex(t=>t.Name==Tone.DefaultName);
            if(initial<0)initial=voice;
            if(prefs.Tones[initial].Values[31]==1) SetPair(studio,initial,initial);
            else if(initial==studio || initial==voice) SetPair(studio,voice,initial);
            else if(initial==click) SetPair(click,studio,initial);
            else if(initial<2) SetPair(0,1,initial);
            else if(initial==metal || prefs.Preset=="K5 · Ровно") SetPair(metal,initial==metal?click:initial,initial);
            else SetPair(click,initial,initial);
            if(MachineEnabled)page=TonePage.Machine;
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
                engine.Start(device,prefs.Channel,prefs.Rate,prefs.Buffer,Handle,delegate(int hz){
                    actualRate=hz;
                    processor=new Processor(hz,EffectiveValues,EffectiveBypass,!comparing && listen);
                    if(comparing)processor.SetComparison(comparisonModel,compareNam);
                    return processor.Process;
                });
                timer.Start();Invalidate();
            }
            catch(Exception ex){StopAudio();Warn(ex.Message+UiText.Pick("\nCheck the selected device in Audio (F2).","\nПроверьте устройство в разделе «Аудио» (F2)."));}
        }
        void StopAudio()
        {
            timer.Stop();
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
        void SetComparisonMode(bool enabled)
        {
            Capture=false;drag=-1;keyFocus=-1;hover=-1;
            comparing=enabled;
            compareNam=false;
            compareBypass=false;
            matchStatus=MatchStatus.Ready;
            CommitChange();
            if(processor!=null)processor.SetComparison(enabled?comparisonModel:null,false);
        }
        void EnterComparison(NamModel model)
        {
            comparisonModel=model;
            SetComparisonMode(true);
        }
        bool LoadComparison(string path)
        {
            NamModel model;
            try { model=NamFile.Load(path); }
            catch(IOException ex){Warn(UiText.Pick("Could not load the NAM model.\n","Не удалось загрузить модель NAM.\n")+ex.Message);return false;}
            catch(InvalidDataException ex){Warn(UiText.Pick("Unsupported NAM file.\n","Файл NAM не поддерживается.\n")+ex.Message);return false;}
            catch(UnauthorizedAccessException ex){Warn(UiText.Pick("Could not read the file.\n","Не удалось прочитать файл.\n")+ex.Message);return false;}
            if(!comparing)EnterComparison(model);
            else
            {
                comparisonModel=model;
                matchStatus=MatchStatus.Ready;
                if(processor!=null)processor.SetComparison(model,compareNam);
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
            if(comparing){SetComparisonMode(false);return;}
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
            if(MachineEnabled)SelectPage(TonePage.Machine);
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
                UiText.Pick("1. Connect the bass to input 2 on a third-generation Scarlett Solo. Turn INST on, turn Direct Monitor off and lower the headphone volume.\n\n","1. Подключите бас к входу 2 Scarlett Solo 3-го поколения. Включите INST и отключите Direct Monitor. Убавьте громкость наушников.\n\n")+
                UiText.Pick("2. Open Audio, select Focusrite USB ASIO, input 2 and a 128-sample buffer. The interface supplies the sample rate. Press Start. A red input meter indicates clipping.\n\n","2. В «Аудио» выберите Focusrite USB ASIO, вход 2 и 128 сэмплов. Частота берётся с карты. Нажмите «Старт». Красный цвет входа означает перегруз.\n\n")+
                UiText.Pick("3. On first launch, compare A (K5 · Contour) and B (K5 · Pair + Booster). Pluck the same note with the same force each time. Both presets have drive off.\n\n","3. При первом запуске сравните A «K5 · Контур» и B «K5 · Пара + бустер». Ударьте по одной струне с той же силой. Перегруз в обоих пресетах выключен.\n\n")+
                UiText.Pick("4. P opens Pickups & Booster. Select the string you are playing. D switches the pickup pair and H switches the clean booster. Try them separately.\n\n","4. P открывает «Датчики и бустер». Выберите струну вручную. Модель пары работает с одним входом баса. D включает и выключает пару, H — бустер. Сравните их по отдельности.\n\n")+
                UiText.Pick("For parallel drive, select K5 · Steel Machine in the preset menu. M opens the controls. Shift+M toggles Machine. Drive blend affects the upper bands. Mix on Attack controls the whole effect.\n\n","Для параллельного перегруза выберите пресет K5 · Steel Machine. M открывает панель, Shift+M включает и выключает Machine. «Доля драйва» действует на верхние полосы, «Смесь» на панели «Атака» — на весь эффект.\n\n")+
                UiText.Pick("E switches between Attack and EQ. With Machine off, T splits at 180 Hz and 1.5 kHz. Q toggles the output EQ. Set cabinet to zero to switch it off.\n\n","E переключает «Атаку» и «Эквалайзер». При выключенном Machine клавиша T делит сигнал на 180 Гц и 1,5 кГц. Q включает общий EQ. Кабинет на нуле выключен.\n\n")+
                UiText.Pick("5. Drag the orange marker to tune the clank. Drag a knob up or down (hold Shift for finer changes), right-click to enter a value, or double-click to reset it to the preset value.\n\n","5. На графике перетащите оранжевый маркер лязга. Тяните ручки вверх или вниз, с Shift — точнее. Правая кнопка — ввод числа, двойной щелчок — сброс к пресету.\n\n")+
                UiText.Pick("Space toggles bypass. L solos the attack and the high end of the drive before the EQ and cabinet. Keep the volume low in solo mode.\n\n","Пробел — обход. L — соло атаки и верха перегруза без EQ и кабинета. Не поднимайте громкость в соло.\n\n")+
                UiText.Pick("F4 opens the NAM comparison. Press 1 for factory Contour or 2 for the loaded Dingwall Bridge model. Play a phrase and press M to match B’s level. F4 returns to your presets.\n\n","F4 открывает сравнение с NAM. 1 — заводской «Контур», 2 — загруженная модель Dingwall Bridge. Сыграйте фразу и нажмите M, чтобы выровнять громкость B. F4 возвращает к пресетам.\n\n")+
                UiText.Pick("Tab selects a control. Arrow keys adjust it. Ctrl+S saves a preset, F2 opens Audio, F3 switches languages and Esc stops monitoring. A dot beside the preset name indicates unsaved changes.","Tab и стрелки — выбор и настройка ручек. Ctrl+S — сохранить пресет. F2 — аудио. F3 — язык. Esc — остановить звук. Точка у названия означает несохранённые изменения."),
                UiText.Pick("ClankLab  /  Quick start","ClankLab  /  Быстрый старт"),MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
        void DoButton(int n)
        {
            if(n==CompareHit){ToggleComparison();return;}
            if(comparing)
            {
                switch(n)
                {
                    case CompareAHit: case CompareBHit:
                        compareNam=n==CompareBHit;
                        if(processor!=null)processor.SetComparison(comparisonModel,compareNam);
                        Invalidate();return;
                    case MatchHit: MatchLevels();return;
                    case LoadModelHit: ChooseComparisonModel();return;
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
                case 7: case 8: side=n-7;prefs.Preset=prefs.Tones[preset].Name;CommitChange();break;
                case 9: CopySlot();Invalidate();break;
                case 10: listen=false;bypass=!bypass;CommitChange();break;
                case 11: bypass=false;listen=!listen;CommitChange();break;
                case 12: SelectPage(TonePage.Attack);break;
                case 13: SelectPage(TonePage.Eq);break;
                case 16: SelectPage(TonePage.Voice);break;
                case MachineTabHit: SelectPage(TonePage.Machine);break;
                case MachineSwitchHit: SetDial(31,1-Current[31]);break;
                case 14: SetDial(14,1-Current[14]);break;
                case 15: SetDial(22,1-Current[22]);break;
                case 17: SetDial(29,1-Current[29]);break;
                case 18: SetDial(30,1-Current[30]);break;
                case LanguageHit: SwitchLanguage();break;
            }
        }
        int[] VisibleDials {get{return page==TonePage.Machine ? MachineOrder : page==TonePage.Voice ? VoiceOrder : page==TonePage.Eq ? EqOrder : DialOrder;}}
        int Hit(PointF pt)
        {
            if(LanguageButton.Contains(pt))return LanguageHit;
            if(ComparisonButton.Contains(pt))return CompareHit;
            if(comparing)
            {
                for(int i=0;i<3;i++)if(Buttons[i].Contains(pt))return i;
                if(Buttons[10].Contains(pt))return 10;
                if(LoadModelButton.Contains(pt))return LoadModelHit;
                if(MatchButton.Contains(pt))return MatchHit;
                if(CompareAButton.Contains(pt))return CompareAHit;
                if(CompareBButton.Contains(pt))return CompareBHit;
                return -1;
            }
            if(MachineTab.Contains(pt))return MachineTabHit;
            if(page==TonePage.Machine && MachineSwitch.Contains(pt))return MachineSwitchHit;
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
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);Focus();PointF pt=PointOnSurface(e.Location);int n=Hit(pt);
            if(n>=20)
            {
                int k=n-20;keyFocus=k;Dial d=Tone.Dials[k];Invalidate();
                if(e.Button==MouseButtons.Right){
                    string range=k==25?"0 = B, 1 = E, 2 = A, 3 = D, 4 = G":
                        k==33?string.Join(", ",Array.ConvertAll(new[]{0,1,2,3,4},i=>i+" = "+d.Format(i))):d.Min+" … "+d.Max+" "+d.Unit;
                    string label=DialName(k);
                    string s=PanelDialog.Prompt(this,label,label+" ("+range+")",Current[k].ToString());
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
            if(drag==GraphDrag)SetHz(pt.X);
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
                Cursor=n==14 && MachineEnabled?Cursors.Default:n>=20?Cursors.SizeNS:n==GraphHit?Cursors.SizeWE:n>=0||n<=LanguageHit?Cursors.Hand:Cursors.Default;
                Invalidate();
            }
        }
        protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)drag=-1;}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);drag=-1;Capture=false;}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=-1;Invalidate();}
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);int hit=Hit(PointOnSurface(e.Location));
            int k=hit==GraphHit?1:hit-20;
            if(k>=0)SetDial(k,Current[k]+Math.Sign(e.Delta)*Tone.Dials[k].Step);
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keys)
        {
            if(keys==Keys.F4){DoButton(CompareHit);return true;}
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
                case Keys.M:DoButton(page==TonePage.Machine?12:MachineTabHit);return true;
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
            if(hover==LanguageHit)return UiText.Pick("Switch to Russian (F3).", "Переключить интерфейс на английский (F3).");
            if(comparing)return UiText.Pick("1   Factory Contour     /     2   NAM     /     Space   Bypass     /     M   Match B level     /     F4   Back to presets",
                "1   Заводской контур     /     2   NAM     /     Пробел   Обход     /     M   Выровнять уровень B     /     F4   Назад к пресетам");
            if(hover==CompareHit)return UiText.Pick("Compare factory Contour with the Dingwall Bridge NAM model (F4).","Сравнить заводской «Контур» с моделью Dingwall Bridge NAM (F4).");
            if(listen)return UiText.Pick("FX Solo plays the clank, click and high end of the drive before the EQ and cabinet. Keep the volume low. Press L for the full signal.","Соло FX. Слышны лязг, щелчок и верх перегруза без EQ и кабинета. Не прибавляйте громкость. L вернёт полный звук.");
            if(hover==11)return UiText.Pick("Press L to hear the dynamic clank, click and high end of the drive on their own.","L выделяет динамическую часть лязга, щелчок и верх перегруза. Общая яркость в соло не слышна.");
            if(hover==7 || hover==8)return UiText.Pick("Pluck the same note again after switching A/B. Both slots stay available until you close the window.","После переключения A/B снова ударьте по струне с той же силой. Слоты сохраняются до закрытия окна.");
            if(hover==12||hover==13)return UiText.Pick("Press E to switch between Attack and EQ. The settings on both pages stay active.","Клавиша E переключает панели атаки и эквалайзера. Все настройки продолжают действовать.");
            if(hover==MachineTabHit)return UiText.Pick("M opens the Machine controls. Shift+M switches the effect on or off.","M открывает панель Machine. Shift+M включает и выключает обработку.");
            if(hover==MachineSwitchHit)return Tone.Dials[31].Help;
            if(hover==14 && MachineEnabled)return UiText.Pick("Machine fixes the crossovers at 300 Hz and 1.5 kHz. Switch it off to restore your three-band setting.","В Machine полосы разделены на 300 Гц и 1,5 кГц. Выключите Machine, чтобы вернуть настройку трёх полос.");
            if(hover==14)return UiText.Pick("T splits the signal into three bands at 180 Hz and 1.5 kHz. The EQ and cabinet have separate controls.","T включает разделение на три полосы по границам 180 Гц и 1,5 кГц. Эквалайзер и кабинет включаются отдельно.");
            if(hover==15)return UiText.Pick("Q toggles the six-band EQ after the blend. The sliders retain their settings.","Q включает шесть полос эквалайзера после смешивания. Положения ползунков сохраняются при выключении.");
            if(hover==16)return UiText.Pick("P switches between Pickups & Booster and Attack. Changing pages preserves the sound.","P открывает «Датчики и бустер» и возвращает к «Атаке». Переключение панелей не меняет звук.");
            if(hover==17 || hover==18)return Tone.Dials[hover==17?29:30].Help;
            if(drag==GraphDrag||hover==GraphHit)return UiText.Pick("Drag the orange clank marker. Use Click Freq to tune the blue click band.","Перетащите оранжевый маркер лязга. Голубую полосу щелчка настройте ручкой «Част. щелчка».");
            if(hover==9)return UiText.Pick("Copy the current settings to the other comparison slot.","Скопировать текущие настройки в соседний слот сравнения.");
            if(hover==10||bypass)return UiText.Pick("Bypass retains the output level and peak limiter. Press Space to switch.","Обход оставляет общую громкость и защитный лимитер. Переключение — пробел.");
            if(Current[9]==0)return UiText.Pick("Mix is at zero. Turn it up on the Attack page to hear the effect.","Смесь на нуле. Чтобы услышать обработку, увеличьте «Смесь» на панели «Атака».");
            int k=drag>=0?drag:hover>=20?hover-20:keyFocus;
            if(k>=32 && !MachineEnabled)return UiText.Pick("Switch Machine on with Shift+M to hear this control.","Включите Machine клавишами Shift+M, чтобы услышать эту настройку.");
            if(MachineEnabled)
            {
                if(k==4)return UiText.Pick("Level of the clean low band below 300 Hz.","Уровень чистого низа до 300 Гц.");
                if(k==8 && Current[33]==0)return UiText.Pick("The input compressor is off. Choose a ratio on the Machine page.","Входной компрессор выключен. Выберите степень сжатия на панели Machine.");
                if(k==8)return UiText.Pick("Amount of compression before the crossover. The clean bands have separate fixed compression.","Сжатие сигнала перед разделением полос. У чистых полос отдельная фиксированная компрессия.");
                if((k==6 || k==7 || k==21 || k==34) && Current[32]==0)return UiText.Pick("Drive blend is at zero. Turn it up on the Machine page to hear the parallel signal.","«Доля драйва» на нуле. Увеличьте её на панели Machine, чтобы услышать параллельный сигнал.");
                if(k==6)return UiText.Pick("Saturation in the upper bands. At zero you can still hear the 8×10 cabinet.","Насыщение верхних полос. На нуле всё ещё слышна окраска кабинета 8×10.");
                if(k==7)return UiText.Pick("Brightness of the parallel drive signal above 300 Hz.","Яркость параллельного сигнала перегруза выше 300 Гц.");
                if(k==21)return UiText.Pick("8×10 cabinet on the drive path only. Set to zero to switch it off.","Кабинет 8×10 действует только на ветвь драйва. На нуле кабинет выключен.");
            }
            if(IsSlider(k)&&Current[22]==0)return UiText.Pick("The EQ is off. Press Q to hear the slider settings.","Эквалайзер выключен. Нажмите Q, чтобы услышать изменения ползунков.");
            if(k>=23 && k<=25 && Current[29]==0)return UiText.Pick("The pickup pair is off. Turn it on to hear changes to the pickup model.","Пара выключена. Включите её, чтобы услышать настройки модели датчиков.");
            if(k>=26 && k<=28 && Current[30]==0)return UiText.Pick("The booster is off. Turn it on to hear the Character and Mid settings.","Бустер выключен. Включите его, чтобы услышать настройки характера и середины.");
            if(k>=0&&k<Tone.Dials.Length)return Tone.Dials[k].Help;
            if(engine==null)return UiText.Pick("Connect your bass, lower headphone volume, switch Direct Monitor off and press Start.","Подключите бас. Убавьте громкость наушников, отключите Direct Monitor и нажмите «Старт».");
            return UiText.Pick("Drag a knob or use the mouse wheel. Right-click for an exact value. Double-click to reset.","Потяните ручку или прокрутите колесо. Правая кнопка — точное значение. Двойной щелчок — сброс.");
        }
    }
}
