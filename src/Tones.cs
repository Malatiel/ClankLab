using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

namespace ClankLab
{
    internal enum DialDisplay { Number, Toggle, OffAtMinimum, StringNote, Ratio }

    internal sealed class Dial
    {
        readonly string englishName, russianName, unit, englishHelp, russianHelp;
        readonly DialDisplay display;
        public readonly int Min, Max, Step;

        public Dial(string englishName, string russianName, int min, int max, int step, string unit,
                    string englishHelp, string russianHelp, DialDisplay display = DialDisplay.Number)
        {
            this.englishName = englishName;
            this.russianName = russianName;
            this.unit = unit;
            this.englishHelp = englishHelp;
            this.russianHelp = russianHelp;
            this.display = display;
            Min = min; Max = max; Step = step;
        }

        public string Name { get { return UiText.Pick(englishName, russianName); } }
        public string Help { get { return UiText.Pick(englishHelp, russianHelp); } }
        public string Unit
        {
            get
            {
                if (!UiText.Russian) return unit;
                switch (unit)
                {
                    case "Hz": return "Гц";
                    case "ms": return "мс";
                    case "mm": return "мм";
                    case "dB": return "дБ";
                    default: return unit;
                }
            }
        }

        public int Clamp(int x) { return Math.Min(Max, Math.Max(Min, x)); }
        public string Format(int x)
        {
            if (display == DialDisplay.StringNote) return "BEADG"[Clamp(x)].ToString();
            if (display == DialDisplay.Ratio)
                return x==0 ? UiText.Pick("Off","Выкл.") : Tone.Ratio(Clamp(x))+":1";
            if ((display == DialDisplay.Toggle && x == 0) || (display == DialDisplay.OffAtMinimum && x == Min))
                return UiText.Pick("Off", "Выкл.");
            if (display == DialDisplay.Toggle) return UiText.Pick("On", "Вкл.");
            return (Min < 0 && x > 0 ? "+" : "") + x + (unit == "%" ? "" : " ") + Unit;
        }
    }

    internal sealed class Tone
    {
        public const string DefaultName = "K5 · Металл";
        public const string ClickName = "K5 · Щелчок";
        public const string StudioName = "K5 · Контур";
        public const string VoiceName = "K5 · Пара + бустер";
        public const string MachineName = "K5 · Steel Machine";
        static readonly int[] Ratios={1,4,8,12,20};
        public static int Ratio(int step) { return Ratios[step]; }
        public static bool ValidLength(int n)
        {
            return n==12 || n==14 || n==23 || n==31 || n==Dials.Length;
        }
        public const int ClickHz = 5000;
        public static readonly Dial[] Dials = {
            new Dial("Clank", "Лязг", 0, 150, 1, "%",
                "Level of the string ring, up to 150%. Use 140% to match the K5 · Click preset.",
                "Уровень звона струны до 150%. Для сравнения с «K5 · Щелчок» установите 140%."),
            new Dial("Clank freq.", "Част. лязга", 1000, 5500, 25, "Hz",
                "Center frequency of the ringing string. Start at 2800 Hz on a K5. Click frequency is adjustable separately.",
                "Центр звона струны. Для K5 начните с 2800 Гц. Частота щелчка регулируется отдельно."),
            new Dial("Attack", "Атака", 0, 100, 1, "%",
                "How much of the clank follows the start of each note. At zero, the ring gets a constant boost. Click has its own detector.",
                "Доля лязга в начале ноты. На нуле звон усиливается постоянно. На щелчок эта ручка не влияет."),
            new Dial("Decay", "Спад", 10, 220, 1, "ms",
                "How quickly the extra string ring fades after a hit.",
                "Как быстро после удара затухает акцент на звоне струны."),
            new Dial("Low", "Низ", -9, 9, 1, "dB",
                "Level of the low band below 180 Hz.",
                "Уровень нижней полосы до 180 Гц."),
            new Dial("Growl", "Рык", 0, 100, 1, "%",
                "Emphasizes the region around 1 kHz with a gentle cut near 400 Hz.",
                "Акцент около 1 кГц с лёгким вырезом в районе 400 Гц."),
            new Dial("Drive", "Перегруз", 0, 100, 1, "%",
                "Adds saturation. At zero, the attack stays clean.",
                "Добавляет насыщение. На нуле перегруз выключен, атака остаётся чистой."),
            new Dial("Brightness", "Яркость", 0, 100, 1, "%",
                "Emphasizes upper mids with Drive off. In the 1.7 signal path this blends in a separate clean branch.",
                "Подчёркивает верхнюю середину без перегруза. В тракте 1.7 подмешивает отдельную чистую ветвь."),
            new Dial("Compression", "Компрессия", 0, 100, 1, "%",
                "Tames low-band peaks while preserving the start of the note.",
                "Выравнивает пики нижней полосы, оставляя начало ноты."),
            new Dial("Mix", "Смесь", 0, 100, 1, "%",
                "Blend between the clean bass at 0% and the effect at 100%.",
                "Доля обработки. 0% — чистый бас, 100% — только эффект."),
            new Dial("Threshold", "Порог", -85, -25, 1, "dB",
                "The gate affects the processed signal. Set Mix to 100% to gate the entire output.",
                "Шумодав действует на обработанную ветвь. Для полного подавления поставьте «Смесь» на 100%.", DialDisplay.OffAtMinimum),
            new Dial("Output", "Выход", -42, 6, 1, "dB",
                "Master level before the peak limiter, including in bypass.",
                "Общая громкость перед защитным ограничителем, включая обход."),
            new Dial("Click", "Щелчок", 0, 100, 1, "%",
                "Accents the start of the note. Machine takes this sound from the clean string. Zero turns it off.",
                "Подчёркивает начало ноты. В Machine щелчок берётся с чистой струны. На нуле он выключен."),
            new Dial("Click freq.", "Част. щелчка", 4000, 6000, 50, "Hz",
                "Center frequency of the short attack. Start at 5000 Hz. Clank frequency is adjustable separately.",
                "Центр короткой атаки. Начните с 5000 Гц. Настройка не сдвигает частоту лязга."),
            new Dial("Three bands", "Три полосы", 0, 1, 1, "",
                "Splits the signal at 180 Hz and 1.5 kHz. EQ and cabinet can be switched independently.",
                "Границы полос — 180 Гц и 1,5 кГц. Эквалайзер и кабинет работают независимо от этого переключателя.", DialDisplay.Toggle),
            new Dial("80 Hz", "80 Гц", -12, 12, 1, "dB",
                "Low end. Adjust the weight of the bass after blending.",
                "Низкие частоты. Подстройте плотность баса после смешивания."),
            new Dial("250 Hz", "250 Гц", -12, 12, 1, "dB",
                "Low mids. Reduce the gain if the bass sounds boomy.",
                "Нижняя середина. Уменьшите усиление, если в звуке слишком много гула."),
            new Dial("500 Hz", "500 Гц", -12, 12, 1, "dB",
                "Midrange. A small cut can tame a nasal tone.",
                "Середина. Небольшой срез помогает убрать гнусавый призвук."),
            new Dial("1.5 kHz", "1,5 кГц", -12, 12, 1, "dB",
                "Upper mids. Brings out articulation and string tone.",
                "Верхняя середина. Подчёркивает разборчивость и характер струны."),
            new Dial("3 kHz", "3 кГц", -12, 12, 1, "dB",
                "String ring. This also shapes the sustained part of the note.",
                "Звон струны. Меняет тембр и после окончания атаки."),
            new Dial("5 kHz", "5 кГц", -12, 12, 1, "dB",
                "Treble. Reduce the gain if the click sounds too sharp.",
                "Верхние частоты. Уменьшите усиление, если щелчок слишком резкий."),
            new Dial("4×10 cabinet", "Кабинет 4×10", 0, 100, 1, "%",
                "Amount of 4×10 cabinet coloration. Set to zero to turn it off.",
                "Степень окраски звука кабинетом 4×10. На нуле кабинет выключен.", DialDisplay.OffAtMinimum),
            new Dial("Equalizer", "Эквалайзер", 0, 1, 1, "",
                "Enables all six bands after blending. Switching the EQ off retains the band settings.",
                "Включает все шесть полос после смешивания. При выключении сохраняет настройки полос.", DialDisplay.Toggle),
            new Dial("Depth", "Глубина", 0, 100, 1, "%",
                "Contribution of the second pickup position. At full depth its share is 30%, so individual harmonics cannot cancel completely.",
                "Вклад второй точки съёма. На 100% её доля равна 30%, чтобы не гасить отдельные гармоники полностью."),
            new Dial("Spacing", "Расстояние", 25, 65, 1, "mm",
                "Distance between pickup centers along the string. The 37 mm estimate comes from a photo of an NG3-5.",
                "Шаг между центрами датчиков вдоль струны. 37 мм — оценка по фотографии NG3-5."),
            new Dial("String", "Струна", 0, 4, 1, "",
                "Reference string in standard tuning. Switch manually when you want to model a different string.",
                "Выберите расчётную струну в стандартном строе. При переходе между струнами модель сама не переключается.", DialDisplay.StringNote),
            new Dial("Character", "Характер", 0, 100, 1, "%",
                "Blends the original tone with the clean booster contour. Press H to bypass the entire booster.",
                "Смешивает исходный тембр с контуром чистого бустера. Для полного отключения бустера нажмите H."),
            new Dial("Mid freq.", "Част. середины", 250, 2500, 25, "Hz",
                "Center frequency of the adjustable booster mid band before attack processing.",
                "Центр регулируемой полосы бустера перед обработкой атаки."),
            new Dial("Mid gain", "Середина", -12, 12, 1, "dB",
                "Boost or cut at the selected mid frequency. Works even with Character at zero.",
                "Усиление или срез выбранной частоты. Действует и при нулевом «Характере»."),
            new Dial("Pickup pair", "Пара", 0, 1, 1, "",
                "Models two pickup positions. Start with just the K5 bridge pickup for comparison.",
                "Модель двух точек съёма. Для сравнения начните с бриджевого датчика K5.", DialDisplay.Toggle),
            new Dial("Booster", "Бустер", 0, 1, 1, "",
                "Clean voicing and adjustable mids without clipping or synthesized pulses.",
                "Чистый контур и регулируемая середина. Без клиппинга и добавленных импульсов.", DialDisplay.Toggle),
            new Dial("Steel Machine","Steel Machine",0,1,1,"",
                "Parallel upper-band drive and cabinet with an independent clean low band.",
                "Параллельная обработка середины и верха. Низ остаётся чистым.",DialDisplay.Toggle),
            new Dial("Drive blend","Доля драйва",0,100,1,"%",
                "Crossfade the clean and driven upper bands. The compressed lows stay in both.",
                "Баланс чистого и обработанного верха. Низ сохраняется в обоих положениях."),
            new Dial("Ratio","Степень",0,4,1,"",
                "Input compression ratio. Off leaves only the clean branch’s multiband compression.",
                "Коэффициент входной компрессии. При выключении остаётся многополосная компрессия чистой ветки.",DialDisplay.Ratio),
            new Dial("Pre-drive trim","До перегруза",-24,6,1,"dB",
                "Lower the level entering the saturator for hot pickups. Clean signal and output trim are unchanged.",
                "Снизьте уровень перед перегрузом для мощных датчиков. Чистая ветка и ручка выхода не меняются.")
        };
        public readonly string Name;
        readonly string englishFactoryName;
        public string DisplayName { get { return englishFactoryName == null ? Name : UiText.Pick(englishFactoryName, Name); } }
        public readonly int[] Values;
        public Tone(string name, params int[] values)
        {
            if (values == null || !ValidLength(values.Length))
                throw new ArgumentException(UiText.Pick("Incorrect number of preset parameters.", "Неверное число параметров."));
            Name = name; Values = new int[Dials.Length];
            Values[13]=ClickHz;
            Values[23]=60; Values[24]=37; Values[25]=2;
            Values[26]=70; Values[27]=1500; Values[28]=3;
            Values[32]=55; Values[33]=1; Values[34]=-6;
            for (int i = 0; i < values.Length; ++i) Values[i] = Dials[i].Clamp(values[i]);
        }
        Tone(string name, string englishName, params int[] values) : this(name, values)
        {
            englishFactoryName = englishName;
        }

        public static List<Tone> Factory()
        {
            return new List<Tone> {
                new Tone("K5 · Сталь", "K5 · Steel", 96,2800,100,18, 0,0,0,0, 0,100,-85,-24),
                new Tone("K5 · Пальцы", "K5 · Fingerstyle", 100,2150,100,30, 0,0,0,0, 0,100,-85,-24),
                new Tone("K5 · Металлическая атака", "K5 · Metallic Attack", 66,2250,78,56, 1,44,31,20, 32,80,-85,-24),
                new Tone("K5 · Стальной рык", "K5 · Steel Growl", 100,2800,78,56, 1,44,85,20, 32,100,-85,-24),
                new Tone(DefaultName, "K5 · Metal", 100,2800,100,42, 0,25,0,85, 0,100,-85,-24),
                new Tone(ClickName, "K5 · Click", 140,2800,100,32, 0,85,0,85, 0,100,-85,-24, 95,ClickHz),
                new Tone("K5 · Ровно", "K5 · Flat", 0,2800,100,42, 0,25,0,0, 0,100,-85,-24),
                new Tone(StudioName, "K5 · Contour", 140,2800,100,32, 0,85,0,85, 0,100,-85,-24, 95,ClickHz,
                    1, 0,0,-2,2,2,1, 0,1),
                new Tone(VoiceName, "K5 · Pair + Booster", 140,2800,100,32, 0,85,0,85, 0,100,-85,-24, 95,ClickHz,
                    1, 0,0,-2,2,2,1, 0,1, 60,37,2,70,1500,3,1,1),
                new Tone(MachineName, 150,3400,100,20, 0,75,35,73, 35,100,-85,-24, 100,4700,
                    1, 1,-2,-4,2,4,3, 85,1, 60,37,2,70,1500,3,0,0, 1,35,1,-12)
            };
        }
    }

    internal sealed class Preferences
    {
        public string Driver = "", Input = "", Output = "", Preset = Tone.VoiceName;
        public bool Russian;
        public int Rate = 48000, Buffer = 128, Channel = 1;
        public readonly List<Tone> Tones = Tone.Factory();
        public readonly int FactoryCount;
        // 1.2 allowed 128 total presets including seven factory entries.
        const int CustomLimit=121;
        public Preferences() { FactoryCount = Tones.Count; }
        public static string FileName
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClankLab", "settings-2.0.xml"); }
        }
        public static Preferences LoadCurrent(string path,params string[] previous)
        {
            if (File.Exists(path)) return Load(path);
            string source=Array.Find(previous,File.Exists);
            return source==null ? new Preferences() : Load(source,true);
        }
        public void AddTone(Tone tone)
        {
            int k = Tones.FindIndex(t => string.Equals(t.Name, tone.Name, StringComparison.OrdinalIgnoreCase));
            if (k >= 0 && k < FactoryCount) throw new InvalidOperationException(UiText.Pick("Choose another name. Factory presets are protected.", "Выберите другое имя. Заводские пресеты защищены."));
            if (k < 0 && Tones.Count-FactoryCount >= CustomLimit) throw new InvalidOperationException(UiText.Pick("The preset list is full. Replace an existing user preset.", "Места для новых пресетов нет. Замените существующий."));
            if (k < 0) Tones.Add(tone); else Tones[k] = tone;
        }
        public static Preferences Load(string path,bool migrating=false)
        {
            Preferences p = new Preferences();
            if (!File.Exists(path)) return p;
            XmlDocument d = new XmlDocument { XmlResolver = null };
            using (XmlReader reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 128000, XmlResolver = null }))
                d.Load(reader);
            var el = d.DocumentElement;
            if (el == null || el.Name != "clank") throw new InvalidDataException(UiText.Pick("Invalid settings file.", "Неверный формат настроек."));
            p.Russian = el.GetAttribute("language") == "ru";
            p.Driver = el.GetAttribute("driver"); p.Input = el.GetAttribute("input");
            p.Output = el.GetAttribute("output"); p.Preset = el.GetAttribute("preset");
            if (!el.HasAttribute("version") && (p.Preset=="K5 · Металлическая атака" || p.Preset=="K5 · Стальной рык"))
                p.Preset=p.Tones[0].Name;
            p.Rate = el.GetAttribute("rate") == "44100" ? 44100 : 48000;
            p.Channel = el.GetAttribute("channel") == "0" ? 0 : 1;
            int frames;
            if (int.TryParse(el.GetAttribute("buffer"), out frames) && Array.IndexOf(new[]{64,128,256,512,1024},frames)>=0) p.Buffer = frames;
            XmlNodeList saved=el.SelectNodes("tone");
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(XmlElement e in saved) names.Add(e.GetAttribute("name").Trim());
            foreach (XmlElement e in saved)
            {
                string name = e.GetAttribute("name").Trim();
                string[] s = e.InnerText.Split(',');
                // 1.4's thirteenth value was the retired impact switch, never a click level.
                bool preClick=s.Length==12 || s.Length==13;
                if (name.Length < 1 || name.Length > 42 || (!preClick && !Tone.ValidLength(s.Length))) continue;
                int[] v = new int[preClick ? 12 : s.Length];
                bool ok = true;
                for (int i = 0; i < v.Length; ++i)
                    if (!int.TryParse(s[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out v[i])) ok = false;
                if(!ok) continue;
                // Preserve custom names that became factory names in a newer release.
                string conflict = null;
                if(preClick && string.Equals(name,Tone.ClickName,StringComparison.OrdinalIgnoreCase)) conflict=Tone.ClickName;
                if(s.Length<=14 && string.Equals(name,Tone.StudioName,StringComparison.OrdinalIgnoreCase)) conflict=Tone.StudioName;
                if(s.Length<=23 && string.Equals(name,Tone.VoiceName,StringComparison.OrdinalIgnoreCase)) conflict=Tone.VoiceName;
                if(s.Length<=31 && string.Equals(name,Tone.MachineName,StringComparison.OrdinalIgnoreCase)) conflict=Tone.MachineName;
                if(conflict!=null)
                {
                    bool selected=string.Equals(p.Preset,name,StringComparison.OrdinalIgnoreCase);
                    int suffix=1;
                    do { name=conflict+" ("+(suffix++)+")"; }
                    while(!names.Add(name));
                    if(selected)p.Preset=name;
                }
                if (p.Tones.FindIndex(0,p.FactoryCount,
                    t=>string.Equals(t.Name,name,StringComparison.OrdinalIgnoreCase))>=0) continue;
                if (p.Tones.Count-p.FactoryCount>=CustomLimit) break;
                p.AddTone(new Tone(name,v));
            }
            if(migrating && el.GetAttribute("version")!="1.9")p.Preset=Tone.VoiceName;
            return p;
        }
        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".new";
            try {
                using (var w = XmlWriter.Create(temp, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true }))
                {
                    w.WriteStartElement("clank");
                    w.WriteAttributeString("version","2.0");
                    w.WriteAttributeString("language", Russian ? "ru" : "en");
                    w.WriteAttributeString("driver",Driver); w.WriteAttributeString("input",Input);
                    w.WriteAttributeString("output",Output); w.WriteAttributeString("preset",Preset);
                    w.WriteAttributeString("rate",Rate.ToString(CultureInfo.InvariantCulture));
                    w.WriteAttributeString("channel",Channel.ToString(CultureInfo.InvariantCulture));
                    w.WriteAttributeString("buffer",Buffer.ToString(CultureInfo.InvariantCulture));
                    for (int i=FactoryCount;i<Tones.Count;++i)
                    {
                        w.WriteStartElement("tone"); w.WriteAttributeString("name",Tones[i].Name);
                        w.WriteString(string.Join(",", Array.ConvertAll(Tones[i].Values,v=>v.ToString(CultureInfo.InvariantCulture))));
                        w.WriteEndElement();
                    }
                    w.WriteEndElement();
                }
                if (File.Exists(path)) File.Replace(temp,path,null); else File.Move(temp,path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
