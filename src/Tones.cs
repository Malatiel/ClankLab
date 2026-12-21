using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

namespace ClankLab
{
    internal enum DialDisplay { Number, Toggle, OffAtMinimum, OffAtMaximum, StringNote, Ratio, OutputMode, PreDrive }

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
            if(display==DialDisplay.OutputMode)
                return x==1 ? UiText.Pick("Pedal","Педаль") : x==2 ? UiText.Pick("Headphones","Наушники") : UiText.Pick("Original","Исходный");
            if(display==DialDisplay.PreDrive)
                return x<0 ? UiText.Pick("Cut","Срез") : x>0 ? UiText.Pick("Boost","Подъём") : UiText.Pick("Flat","Ровно");
            if (display == DialDisplay.StringNote) return Clamp(x)==5 ? "A0" : "BEADG"[Clamp(x)].ToString();
            if (display == DialDisplay.Ratio)
                return x==0 ? UiText.Pick("Off","Выкл.") : Tone.Ratio(Clamp(x))+":1";
            if ((display == DialDisplay.Toggle && x == 0) || (display == DialDisplay.OffAtMinimum && x == Min)
                || (display == DialDisplay.OffAtMaximum && x == Max))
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
        public const string PairIIName = "K5 · Пара + бустер II";
        public const string PunchName = "K5 · Clean Punch";
        public const string EdgeName = "K5 · Mid Edge";
        public const string MonitorName = "K5 · Steel Phones";
        public const string StageName = "K5 · Steel Pedal";
        public const string PunchDIName = "K5 · Punch DI";
        public const string PunchCleanName = "K5 · Punch Clean";
        public const string BrokenMidName = "K5 · Broken Mid";
        public static readonly int[] Eq9Hz={32,65,125,250,500,1000,2000,3500,5000};
        static Dial GraphicBand(int hz)
        {
            string value=(hz<1000 ? hz : hz/1000.0).ToString("0.#",CultureInfo.InvariantCulture);
            return new Dial(value+(hz<1000?" Hz":" kHz"),value.Replace('.',',')+(hz<1000?" Гц":" кГц"),-12,12,1,"dB",
                "Adjust this band of the nine-band EQ after the cabinet. Double-click to restore the preset value.",
                "Полоса девятиполосного EQ после кабинета. Двойной щелчок вернёт значение пресета.");
        }
        public const string MachineName = "K5 · Steel Machine";
        static readonly int[] Ratios={1,4,8,12,20};
        public static int Ratio(int step) { return Ratios[step]; }
        public static bool ValidLength(int n)
        {
            return n==12 || n==14 || n==23 || n==31 || n==35 || n==36 || n==44 || n==Dials.Length;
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
                "Enables the selected EQ, swept mids and cut filters after blending.",
                "Включает выбранный EQ, регулируемую середину и фильтры среза после смешивания.", DialDisplay.Toggle),
            new Dial("Depth", "Глубина", 0, 100, 1, "%",
                "Contribution of the second pickup position. At full depth its share is 30%, so individual harmonics cannot cancel completely.",
                "Вклад второй точки съёма. На 100% её доля равна 30%, чтобы не гасить отдельные гармоники полностью."),
            new Dial("Spacing", "Расстояние", 25, 65, 1, "mm",
                "Distance between pickup centers along the string. The 37 mm estimate comes from a photo of an NG3-5.",
                "Шаг между центрами датчиков вдоль струны. 37 мм — оценка по фотографии NG3-5."),
            new Dial("String", "Струна", 0, 5, 1, "",
                "A0 models the lowest string in Drop A (27.5 Hz). A is the standard 55 Hz string. Select manually.",
                "A0 — пятая струна в Drop A (27,5 Гц). A — обычная ля (55 Гц). Выбирайте вручную.", DialDisplay.StringNote),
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
                "Снизьте уровень перед перегрузом для мощных датчиков. Чистая ветка и ручка выхода не меняются."),
            new Dial("Adaptive attack","Адаптивная атака",0,1,1,"",
                "In three-band mode, ease pickup depth during attacks, recover softer repeats and tame sharp clicks.",
                "В трёх полосах уменьшает глубину пары на атаке, выделяет тихие повторы и смягчает резкие щелчки.",DialDisplay.Toggle),
            new Dial("Comp threshold","Порог сжатия",-42,-6,1,"dB",
                "Threshold of the parallel 4:1 compressor. Lower it to compress more of the note.",
                "Порог параллельного компрессора 4:1. Чем ниже порог, тем большая часть ноты будет сжата."),
            new Dial("Comp blend","Доля сжатия",0,100,1,"%",
                "Blend compression into the pickup signal before the attack and drive stages. Zero bypasses it.",
                "Подмешивает сжатый сигнал до обработки атаки и перегруза. Ноль выключает компрессор."),
            new Dial("Low mid freq.","Низ. середина",150,1000,25,"Hz",
                "Sweep the lower midrange. Try 250 Hz to control boom without losing low B.",
                "Частота нижней середины. Попробуйте 250 Гц, чтобы убрать гул и сохранить низкую си."),
            new Dial("Low mid gain","Уровень НС",-12,12,1,"dB",
                "Boost or cut the selected lower mids after blending. Q switches the EQ on and off.",
                "Усиление или срез нижней середины после смешивания. Клавиша Q включает и выключает EQ."),
            new Dial("High mid freq.","Верх. середина",650,3500,25,"Hz",
                "Try 750 Hz for body or 1500 Hz for pick definition.",
                "Попробуйте 750 Гц для плотности или 1500 Гц для разборчивости медиатора."),
            new Dial("High mid gain","Уровень ВС",-12,12,1,"dB",
                "Boost or cut the upper midrange after blending. Start with a small boost.",
                "Усиление или срез верхней середины после смешивания. Начните с небольшого подъёма."),
            new Dial("Low cut","Срез НЧ",15,120,1,"Hz",
                "Extra 12 dB/octave high-pass after the fixed 21 Hz input filter. Turn fully left to preserve low B.",
                "Дополнительный срез низов на 12 дБ/окт. На входе уже есть фильтр 21 Гц. Для низкой си оставьте ручку слева.",DialDisplay.OffAtMinimum),
            new Dial("High cut","Срез ВЧ",3000,15000,100,"Hz",
                "12 dB/octave low-pass after the attack and cabinet. Turn fully right to bypass.",
                "Срез верхов на 12 дБ/окт после атаки и кабинета. Крайнее правое положение выключает фильтр.",DialDisplay.OffAtMaximum),
            GraphicBand(Eq9Hz[0]),GraphicBand(Eq9Hz[1]),GraphicBand(Eq9Hz[2]),
            GraphicBand(Eq9Hz[3]),GraphicBand(Eq9Hz[4]),GraphicBand(Eq9Hz[5]),
            GraphicBand(Eq9Hz[6]),GraphicBand(Eq9Hz[7]),GraphicBand(Eq9Hz[8]),
            new Dial("Nine bands","Девять полос",0,1,1,"",
                "Choose six or nine fixed bands. Both sets of values are kept.",
                "Выберите шесть или девять полос. Настройки обоих наборов сохраняются.",DialDisplay.Toggle),
            new Dial("Output mode","Режим выхода",0,2,1,"",
                "Original uses the preset cabinet. Pedal bypasses cabinet models. Headphones uses the two-way cabinet.",
                "Исходный режим сохраняет кабинет пресета. Педаль отключает кабинеты. Наушники включают двухполосную модель.",DialDisplay.OutputMode),
            new Dial("Tweeter","Твитер",0,100,1,"%",
                "Adjust the high-frequency speaker in Headphones mode. At zero you hear only the woofer.",
                "Уровень высокочастотного динамика в режиме наушников. На нуле звучит только основной динамик."),
            new Dial("Attack","Attack", -1,1,1,"",
                "Shape the highs feeding the saturator. At zero Drive the switch has no effect.",
                "Меняет верх перед насыщением. При нулевом перегрузе не влияет на звук.",DialDisplay.PreDrive),
            new Dial("Grunt","Grunt",-1,1,1,"",
                "Shape the low frequencies feeding the saturator. The separate clean low band stays intact.",
                "Меняет низ перед насыщением. Отдельная чистая нижняя полоса сохраняется.",DialDisplay.PreDrive)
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
            Values[36]=-22; Values[38]=250; Values[40]=750;
            Values[42]=Dials[42].Min; Values[43]=Dials[43].Max;
            Values[55]=60;
            for (int i = 0; i < values.Length; ++i) Values[i] = Dials[i].Clamp(values[i]);
        }
        Tone(string name, string englishName, params int[] values) : this(name, values)
        {
            englishFactoryName = englishName;
        }

        static Tone SteelOutput(bool phones)
        {
            // Same DI processing for the two destinations. Only the speaker changes.
            return new Tone(phones?MonitorName:StageName,
                150,2800,100,25, 0,68,0,70, 0,100,-85,-24, 98,4900,
                1, 0,0,0,0,0,0, 0,1, 60,37,2,60,1050,2,1,1, 0,55,1,-6,1,
                -21,20,250,-3,1500,2,15,15000,
                0,1,0,0,-2,1,2,5,3, 1,phones?2:1,70,0,0);
        }

        static Tone PunchOutput(bool drive)
        {
            // Same voicing for a clean external pedal feed and a light internal drive.
            // Leave the second high-pass off. The input already rolls off below 21 Hz.
            return new Tone(drive?PunchCleanName:PunchDIName,
                150,3350,100,26, 0,18,drive?28:0,68, 0,100,-85,-24, 100,4000,
                1, 0,0,0,0,0,0, 0,1, 45,37,5,50,1500,1,1,1, 0,55,1,-6,1,
                -18,100,250,0,1500,0,15,5000,
                0,3,3,-8,-4,7,-4,1,-4, 1,1,70,0,0);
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
                    1, 1,-2,-4,2,4,3, 85,1, 60,37,2,70,1500,3,0,0, 1,35,1,-12),
                new Tone(PairIIName, "K5 · Pair + Booster II", 140,2400,100,32, 0,85,0,85, 0,100,-85,-24, 85,ClickHz,
                    1, 0,0,-2,2,2,1, 0,1, 60,37,2,70,1100,3,1,1, 0,55,1,-6,1),
                new Tone(PunchName, 131,2525,100,32, 0,52,0,64, 0,100,-85,-24, 98,4900,
                    1, 1,0,0,1,2,1, 0,1, 60,37,2,60,1200,2,1,1, 0,55,1,-6,1,
                    -22,36,250,-3,750,2,15,8400),
                new Tone(EdgeName, 150,2825,100,24, 0,68,0,70, 0,100,-85,-24, 100,5000,
                    1, 1,0,0,0,4,1, 0,1, 60,37,2,60,1050,2,1,1, 0,55,1,-6,1,
                    -21,20,325,-5,1500,4,15,6000),
                SteelOutput(false),SteelOutput(true),
                PunchOutput(false),PunchOutput(true),
                new Tone(BrokenMidName,
                    150,3350,100,26, 1,25,46,68, 0,100,-85,-24, 100,4000,
                    1, 0,0,0,0,0,0, 0,1, 45,37,5,50,1500,3,1,1, 0,55,1,-6,1,
                    -18,100,250,0,1500,0,15,5000,
                    0,0,0,-12,-4,6,-5,-2,-5, 1,1,70,0,1)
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
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClankLab", "settings-2.6.xml"); }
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
            string version=el.GetAttribute("version");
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
                if(s.Length<=35 && string.Equals(name,Tone.PairIIName,StringComparison.OrdinalIgnoreCase)) conflict=Tone.PairIIName;
                if(s.Length<=36 && string.Equals(name,Tone.PunchName,StringComparison.OrdinalIgnoreCase)) conflict=Tone.PunchName;
                if(s.Length<=36 && string.Equals(name,Tone.EdgeName,StringComparison.OrdinalIgnoreCase)) conflict=Tone.EdgeName;
                if(s.Length<=44 && string.Equals(name,Tone.StageName,StringComparison.OrdinalIgnoreCase)) conflict=Tone.StageName;
                if(s.Length<=44 && string.Equals(name,Tone.MonitorName,StringComparison.OrdinalIgnoreCase)) conflict=Tone.MonitorName;
                // 2.5 and 2.6 share the same control count. Use the file version
                // to retain 2.5 user tones that now have a factory name.
                if(version!="2.6")
                {
                    if(string.Equals(name,Tone.PunchDIName,StringComparison.OrdinalIgnoreCase)) conflict=Tone.PunchDIName;
                    if(string.Equals(name,Tone.PunchCleanName,StringComparison.OrdinalIgnoreCase)) conflict=Tone.PunchCleanName;
                    if(string.Equals(name,Tone.BrokenMidName,StringComparison.OrdinalIgnoreCase)) conflict=Tone.BrokenMidName;
                }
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
            if(migrating && version!="1.9" && version!="2.0" && version!="2.3" && version!="2.4" && version!="2.5")p.Preset=Tone.VoiceName;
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
                    w.WriteAttributeString("version","2.6");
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
