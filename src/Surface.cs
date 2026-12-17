using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ClankLab
{
    internal sealed partial class MainWindow
    {
        const int W=1120,H=790;
        static readonly Color Bg=C(0x101419), Card=C(0x191f26), Border=C(0x303943), Light=C(0xf0f4f7), Faint=C(0x9caab9),
            Mint=C(0x77edc6), Amber=C(0xffae6d), Sky=C(0x77ccff), Violet=C(0xafaaff), Danger=C(0xff797d);
        static readonly Color[] Ink={Amber,Mint,Violet};
        static readonly string[] GroupsEnglish={"String attack","Character","Dynamics and output"};
        static readonly string[] GroupsRussian={"Атака струны","Характер","Динамика и выход"};
        static Color C(int rgb) { return Color.FromArgb(255,Color.FromArgb(rgb)); }
        static RectangleF R(float x,float y,float w,float h){return new RectangleF(x,y,w,h);}
        static GraphicsPath Round(RectangleF r,float radius)
        {
            var path=new GraphicsPath(); float d=2*radius;
            path.AddArc(r.Left,r.Top,d,d,180,90); path.AddArc(r.Right-d,r.Top,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            path.CloseFigure(); return path;
        }
        static void Box(Graphics g,RectangleF r,Color fill,Color edge,float radius)
        {
            using(var path=Round(r,radius))
            using(var b=new SolidBrush(fill))
            using(var pen=new Pen(edge)){g.FillPath(b,path);g.DrawPath(pen,path);}
        }
        static void Line(Graphics g,Color c,float width,float x,float y,float x2,float y2)
        {
            using(var pen=new Pen(c,width)){g.DrawLine(pen,x,y,x2,y2);}
        }
        static void Dot(Graphics g,Color c,float x,float y,float radius)
        {
            using(var b=new SolidBrush(c))g.FillEllipse(b,x-radius,y-radius,radius*2,radius*2);
        }
        static void Txt(Graphics g,string s,float x,float y,float w,float h,float size,Color c,bool bold=false,int alignment=0)
        {
            using(var font=new Font(bold?"Segoe UI Semibold":"Segoe UI",size,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(c))
            using(var fmt=new StringFormat(StringFormatFlags.NoWrap))
            {
                fmt.Alignment=alignment==0?StringAlignment.Near:alignment==1?StringAlignment.Center:StringAlignment.Far;
                fmt.LineAlignment=StringAlignment.Center; fmt.Trimming=StringTrimming.EllipsisCharacter;
                g.DrawString(s,font,brush,R(x,y,w,h),fmt);
            }
        }
        static void Mark(Graphics g,float x,float y,float scale)
        {
            float[] heights={10,24,36,19,29,12};
            using(var pen=new Pen(Mint,3.8f*scale))
            {
                pen.StartCap=pen.EndCap=LineCap.Round;
                for(int i=0;i<heights.Length;++i)
                {
                    float t=heights[i]*scale*.5f;
                    g.DrawLine(pen,x+i*6*scale,y-t,x+i*6*scale,y+t);
                }
            }
        }
        static readonly RectangleF LanguageButton=R(648,19,92,43);
        RectangleF ComparisonButton { get {return comparing?R(697,92,215,38):R(549,321,164,34);} }
        static readonly RectangleF MachineTab=R(424,321,119,34), MachineSwitch=R(884,381,188,36);
        static readonly RectangleF LoadModelButton=R(467,92,216,38), MatchButton=R(54,606,238,44),
            CompareAButton=R(28,328,524,183), CompareBButton=R(568,328,524,183);
        static readonly RectangleF[] Buttons={
            R(941,19,151,43),R(807,19,122,43),R(752,19,43,43),
            R(28,92,42,38),R(76,92,339,38),R(421,92,42,38),R(475,92,119,38),
            R(725,92,45,38),R(773,92,45,38),R(825,92,87,38),R(925,92,167,38),R(606,92,107,38),
            R(28,321,83,34),R(117,321,114,34),R(730,321,224,34),R(962,321,130,34),
            R(237,321,181,34),R(362,380,172,36),R(902,380,172,36)
        };
        static readonly RectangleF[] Panels={R(28,368,428,357),R(472,368,302,357),R(790,368,302,357)};
        static readonly int[] DialOrder={0,2,12,1,3,13, 4,5,6,7, 8,9,10,11};
        static readonly int[] EqOrder={15,16,17,18,19,20,21};
        static readonly int[] VoiceOrder={23,24,25,26,27,28};
        static readonly int[] MachineOrder={8,33,34,6,7,21,32};
        static readonly RectangleF[] VoicePanels={R(28,368,524,357),R(568,368,524,357)};
        const int SliderTop=462, SliderBottom=654;
        static bool IsSlider(int k){return k>=15 && k<=20;}
        RectangleF ControlArea(int k)
        {
            if(page!=TonePage.Machine)return DialArea(k);
            return R(42+148*Array.IndexOf(MachineOrder,k),480,148,143);
        }
        string DialName(int k)
        {
            return k==21 && MachineEnabled ? UiText.Pick("8×10 cabinet","Кабинет 8×10") : Tone.Dials[k].Name;
        }
        static RectangleF DialArea(int k)
        {
            if(IsSlider(k))return R(85+(k-15)*112,421,112,292);
            if(k==21)return R(835,446,212,143);
            if(k>=23 && k<=28)
            {
                RectangleF card=VoicePanels[(k-23)/3];
                float span=(card.Width-20)/3;
                return R(card.X+10+(k-23)%3*span,468,span,143);
            }
            int panel=k>=12?0:k/4, columns=panel==0?3:2;
            int pos=panel==0?Array.IndexOf(DialOrder,k):k%4;
            RectangleF r=Panels[panel];
            float width=(r.Width-20)/columns;
            return R(r.X+10+(pos%columns)*width,417+(pos/columns)*148,width,143);
        }
        static readonly RectangleF Graph=R(48,198,614,76);
        void Chip(Graphics g,int id,string text,bool active=false)
        {
            RectangleF r=id==LanguageHit?LanguageButton:id==CompareHit?ComparisonButton:
                id==MachineTabHit?MachineTab:id==MachineSwitchHit?MachineSwitch:
                id==LoadModelHit?LoadModelButton:id==MatchHit?MatchButton:Buttons[id];
            bool accent=id==0 || active;
            Color color=(id==0 && engine!=null)?Danger:id==10?Amber:id==11?Violet:Mint;
            Color face=accent?color:(hover==id?C(0x35424f):C(0x202731));
            if(accent && hover==id)face=ControlPaint.Light(face,.2f);
            Box(g,r,face,accent?face:Border,8);
            float left=id==4?11:0;
            Txt(g,text,r.X+left,r.Y-1,r.Width-left*3,r.Height,id==2?19:id==3||id==5?25:15,accent?Bg:Light,true,id==4?0:1);
            if(id==4)
            {
                Line(g,Faint,1.8f,r.Right-25,r.Y+17,r.Right-20,r.Y+22);
                Line(g,Faint,1.8f,r.Right-20,r.Y+22,r.Right-15,r.Y+17);
            }
        }
        void Header(Graphics g)
        {
            Mark(g,31,40,1);
            Txt(g,"ClankLab",72,10,147,55,31,Light,true);
            Line(g,Border,1,223,26,223,55);
            Txt(g,UiText.Pick("BASS PROCESSOR","БАСОВЫЙ ПРОЦЕССОР"),234,21,132,20,11,Faint,true);
            Txt(g,UiText.Pick("STANDALONE","ПРИЛОЖЕНИЕ")+"    /    "+Program.Version,234,41,132,17,10,Faint);
            bool playing=engine!=null;
            Dot(g,playing?Mint:Faint,371,40,4);
            string status=playing?(engine.Status??UiText.Pick("Starting…","Запуск…")):
                string.IsNullOrEmpty(prefs.Input)?UiText.Pick("Choose an audio device","Выберите аудиоустройство"):UiText.Pick("Audio off","Звук выключен");
            Txt(g,status,382,26,262,27,13,playing?Mint:Faint,true);
            Chip(g,LanguageHit,UiText.Pick("Русский","English"));
            Chip(g,0,playing?UiText.Pick("■   Stop","■   Стоп"):UiText.Pick("▶   Start","▶   Старт"));
            Chip(g,1,UiText.Pick("Audio","Аудио")); Chip(g,2,"?");
            Line(g,Border,1,28,78,1092,78);
            if(comparing)
            {
                Txt(g,UiText.Pick("NAM comparison","Сравнение с NAM"),28,89,424,43,23,Light,true);
                Chip(g,LoadModelHit,UiText.Pick("Open .nam…","Открыть .nam…"));
                Chip(g,CompareHit,UiText.Pick("Back to presets   F4","Назад к пресетам   F4"));
                Chip(g,10,compareBypass?UiText.Pick("Bypass on","Обход включён"):UiText.Pick("Bypass","Обход"),compareBypass);
                return;
            }
            Chip(g,3,"‹"); Chip(g,4,prefs.Tones[preset].DisplayName+(Modified?"  •":"")); Chip(g,5,"›");
            Chip(g,6,UiText.Pick("Save","Сохранить")); Chip(g,11,UiText.Pick("Solo FX","Соло FX"),listen);
            Chip(g,7,"A",side==0); Chip(g,8,"B",side==1); Chip(g,9,side==0?"A → B":"B → A");
            Chip(g,10,bypass?UiText.Pick("Bypass on","Обход включён"):UiText.Pick("Bypass","Обход"),bypass);
        }
        static float HzX(double hz){return Graph.Left+(float)(Graph.Width*Math.Log(hz/40.0)/Math.Log(300));}
        static double XHz(float x){return 40.0*Math.Pow(300,(x-Graph.X)/Graph.Width);}
        void FocusChart(Graphics g)
        {
            Box(g,R(28,150,654,158),Card,Border,12);
            Txt(g,UiText.Pick("ATTACK BANDS","ПОЛОСЫ АТАКИ"),46,159,137,28,12,Light,true);
            bool driven=Current[6]>0 && (!MachineEnabled || Current[32]>0);
            Txt(g,driven?UiText.Pick("Drive on","С перегрузом"):UiText.Pick("Drive off","Без перегруза"),185,159,129,28,14,driven?Faint:Mint);
            Dot(g,Current[0]>0?Amber:Faint,330,173,4);
            Txt(g,Tone.Dials[0].Name+"   "+(Current[0]>0?Tone.Dials[1].Format(Current[1]):UiText.Pick("off","выкл.")),340,159,139,28,15,Current[0]>0?Amber:Faint,true);
            Dot(g,Current[12]>0?Sky:Faint,492,173,4);
            Txt(g,Tone.Dials[12].Name+"   "+(Current[12]>0?Tone.Dials[13].Format(Current[13]):UiText.Pick("off","выкл.")),502,159,163,28,15,Current[12]>0?Sky:Faint,true);
            for(int j=0;j<=3;++j)Line(g,Border,1,Graph.Left,Graph.Top+25*j,Graph.Right,Graph.Top+25*j);
            int[] ticks={50,100,200,500,1000,2000,5000,10000};
            foreach(int n in ticks)
            {
                float x=HzX(n); Line(g,Border,1,x,Graph.Top,x,Graph.Bottom);
                Txt(g,n<1000?n.ToString():(n/1000)+UiText.Pick("k","к"),x-23,277,46,22,12,Faint,false,1);
            }
            if(Current[12]>0) DrawBand(g,Current[13],Current[12],Sky,true);
            DrawBand(g,Current[1],Current[0],Amber,false);
        }
        // Normalised band-pass guides, not a spectrum or measured amplitude.
        void DrawBand(Graphics g,int center,int level,Color ink,bool click)
        {
            float baseline=Graph.Bottom-7, height=61f*level/Tone.Dials[click?12:0].Max;
            int hz=processor==null?prefs.Rate:actualRate;
            double pole=Math.Tan(Math.PI*center/hz);
            bool split=MachineEnabled || Current[14]==1;
            double q=click?ClickPath.Q:split?StudioPath.FocusQ:.85;
            PointF[] curve=new PointF[260];
            for(int i=0;i<curve.Length;++i)
            {
                float x=Graph.X+Graph.Width*i/(curve.Length-1);
                double ratio=Math.Tan(Math.PI*XHz(x)/hz)/pole;
                double v=q*(ratio-1/ratio);
                double response=1/(1+v*v);
                float y=baseline-(float)(height*(click||split?Math.Sqrt(response):response));
                curve[i]=new PointF(x,y);
            }
            using(var fill=new LinearGradientBrush(Graph,Color.FromArgb(91,ink),Color.FromArgb(4,ink),90))
            using(var poly=new GraphicsPath())
            using(var pen=new Pen(ink,2.1f))
            {
                poly.AddLines(curve); poly.AddLine(Graph.Right,Graph.Bottom,Graph.Left,Graph.Bottom);poly.CloseFigure();
                g.FillPath(fill,poly);g.DrawLines(pen,curve);
            }
            float x0=HzX(center),cy=baseline-height;
            Line(g,Color.FromArgb(175,ink),1,x0,Graph.Top,x0,Graph.Bottom);
            if(!click) {
                Dot(g,Color.FromArgb(52,ink),x0,cy,10); Dot(g,ink,x0,cy,5); Dot(g,Bg,x0,cy,2);
            }
        }
        static void Meter(Graphics g,float y,string label,double value,Color color)
        {
            double db=value>.0001?20*Math.Log10(value):-96;
            Txt(g,label,719,y,68,24,14,Light,true);
            float v=(float)Math.Min(1,Math.Max(0,(db+60)/60));
            for(int i=0;i<42;i++)
            {
                Color c=i>=40?Danger:i>=36?Amber:color;
                using(var brush=new SolidBrush(i<v*42?c:C(0x343e48)))g.FillRectangle(brush,788+5.25f*i,y+6,3.75f,13);
            }
            Txt(g,db< -72?"−∞":db.ToString("0.0",UiText.Culture),1014,y-1,58,27,15,Faint,true,2);
        }
        void Meters(Graphics g)
        {
            Box(g,R(698,150,394,158),Card,Border,12);
            Txt(g,UiText.Pick("LEVELS  /  dBFS","УРОВНИ  /  dBFS"),717,159,160,26,12,Light,true);
            bool hot=clipTicks>0, protect=processor!=null && processor.Reduction>.03;
            string status=hot?UiText.Pick("INPUT CLIPPING","ПЕРЕГРУЗ ВХОДА"):
                protect?UiText.Pick("LIMITER","ЛИМИТЕР"):
                engine==null?UiText.Pick("PAUSED","ПАУЗА"):
                processor==null?UiText.Pick("STARTING","ЗАПУСК"):
                processor.InputPeak<.0005?UiText.Pick("NO SIGNAL","НЕТ СИГНАЛА"):UiText.Pick("SIGNAL","ЕСТЬ СИГНАЛ");
            Txt(g,status,891,159,181,26,12,hot?Danger:protect?Amber:engine==null?Faint:Mint,true,2);
            Meter(g,186,UiText.Pick("Input","Вход"),processor==null?0:processor.InputPeak,Mint);
            Meter(g,213,UiText.Pick("Output","Выход"),processor==null?0:processor.OutputPeak,Violet);
            Line(g,Border,1,719,244,1071,244);
            if(comparing)
            {
                Txt(g,UiText.Pick("Common output trim","Общий уровень выхода"),719,253,232,34,14,Faint);
                Txt(g,Tone.Dials[11].Format(factoryContour.Values[11]),944,253,128,34,16,Light,true,2);
                return;
            }
            Txt(g,Tone.Dials[0].Name,719,249,69,25,14,Faint);
            float amount=processor==null?0:processor.AttackPeak;
            Line(g,Border,5,788,262,990,262);
            if(amount>0)Line(g,Amber,5,788,262,788+202*amount,262);
            Txt(g,Math.Round(amount*100)+"%",996,249,76,25,14,Amber,true,2);
            Txt(g,Tone.Dials[12].Name,719,274,69,25,14,Faint);
            double db=processor==null?0:20*Math.Log10(1+processor.ClickBoost);
            Line(g,Border,5,788,287,990,287);
            if(db>.05)Line(g,Sky,5,788,287,788+202*(float)Math.Min(1,db/11),287);
            Txt(g,(db<.05?"0":"+"+db.ToString("0.0",UiText.Culture))+UiText.Pick(" dB"," дБ"),994,274,78,25,14,Sky,true,2);
        }
        static string SwitchState(bool enabled)
        {
            return enabled?UiText.Pick("on","вкл."):UiText.Pick("off","выкл.");
        }
        void ToneBar(Graphics g)
        {
            Chip(g,12,UiText.Pick("Attack","Атака"),page==TonePage.Attack);
            Chip(g,13,UiText.Pick("Equalizer","Эквалайзер"),page==TonePage.Eq);
            Chip(g,16,UiText.Pick("Pickups & booster   P","Датчики и бустер   P"),page==TonePage.Voice);
            Chip(g,MachineTabHit,"Machine   M",page==TonePage.Machine);
            Chip(g,CompareHit,UiText.Pick("Compare NAM   F4","Сравнить NAM   F4"));
            if(MachineEnabled)
            {
                RectangleF r=Buttons[14];
                Dot(g,Mint,r.X+8,r.Y+17,4);
                Txt(g,UiText.Pick("Machine   /   300 Hz · 1.5 kHz","Machine   /   300 Гц · 1,5 кГц"),r.X+15,r.Y,r.Width-15,r.Height,14,Mint,true,1);
            }
            else Chip(g,14,UiText.Pick("Three bands","Три полосы")+"   "+SwitchState(Current[14]==1),Current[14]==1);
            Chip(g,15,"EQ   "+SwitchState(Current[22]==1),Current[22]==1);
        }
        void Knobs(Graphics g)
        {
            for(int i=0;i<Panels.Length;++i)
            {
                RectangleF panel=Panels[i];
                float x=panel.X;
                Box(g,panel,Card,Border,12);
                Txt(g,"0"+(i+1),x+17,375,33,36,13,Ink[i],true);
                Txt(g,UiText.Pick(GroupsEnglish[i],GroupsRussian[i]),x+50,374,panel.Width-60,36,18,Light,true);
                Line(g,Border,1,x+18,414,panel.Right-18,414);
                Line(g,Border,1,x+18,563,panel.Right-18,563);
            }
            foreach(int k in DialOrder) Knob(g,k,k>=12?Sky:Ink[k/4]);
        }
        void Knob(Graphics g,int k,Color c)
        {
            RectangleF r=ControlArea(k); float x=r.X+r.Width/2,y=r.Y+71;
            Dial d=Tone.Dials[k]; int val=Current[k];
            bool hot=hover==20+k||drag==k;
            Txt(g,DialName(k),r.X,r.Y+2,r.Width,26,15,hot?c:Light,true,1);
            float a=(float)(val-d.Min)/(d.Max-d.Min);
            float sweep=270*a; double angle=(135+sweep)*Math.PI/180;
            RectangleF arc=R(x-37,y-37,74,74);
            using(var pen=new Pen(C(0x37414b),4.4f))
            {
                pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawArc(pen,arc,135,270);
                pen.Color=c; if(sweep>.001)g.DrawArc(pen,arc,135,sweep);
            }
            Dot(g,C(0x0d1116),x,y+2,31);
            using(var b=new LinearGradientBrush(R(x-30,y-30,60,60),C(hot?0x4a5662:0x394550),C(0x20272e),90))
            using(var pen=new Pen(C(0x48535e)))
            {
                g.FillEllipse(b,x-29,y-29,58,58);g.DrawEllipse(pen,x-29,y-29,58,58);
            }
            float ax=(float)Math.Cos(angle),ay=(float)Math.Sin(angle);
            Line(g,c,3,x+ax*15,y+ay*15,x+ax*25,y+ay*25);
            if(keyFocus==k && Focused)Line(g,c,1,x-40,r.Bottom-3,x+40,r.Bottom-3);
            Txt(g,d.Format(val),r.X,r.Y+105,r.Width,30,16,c,true,1);
        }
        void VoicePanel(Graphics g)
        {
            for(int i=0;i<VoicePanels.Length;++i)
            {
                RectangleF card=VoicePanels[i];
                float x=card.Left+18,w=card.Width-36;
                bool pair=i==0,on=Current[29+i]==1;
                Color ink=on?(pair?Sky:Amber):Faint;
                Box(g,card,Card,Border,12);
                Txt(g,pair?"01":"02",x,380,32,36,13,ink,true);
                Txt(g,pair?UiText.Pick("Pickup pair model","Модель пары датчиков"):UiText.Pick("Clean booster","Чистый бустер"),x+33,379,265,36,18,Light,true);
                Chip(g,17+i,(pair?UiText.Pick("Pair","Пара"):UiText.Pick("Booster","Бустер"))+"   "+SwitchState(on)+(pair?"    D":"    H"),on);
                Line(g,Border,1,x,428,x+w,428);
                Txt(g,pair?UiText.Pick("Depth sets how much of the second pickup position you hear.","Глубина задаёт вклад второй точки съёма сигнала."):
                    UiText.Pick("Character shapes the tone without adding drive.","Характер меняет окраску без добавления перегруза."),
                    x,432,w,29,14,Faint);
                for(int j=0;j<3;++j)Knob(g,23+i*3+j,ink);
                Line(g,Border,1,x,628,x+w,628);
                string detail=pair?UiText.Pick("Reference string","Опорная струна")+"   /   "+Tone.Dials[25].Format(Current[25]):
                    UiText.Pick("Midrange","Середина")+"   /   "+Tone.Dials[28].Format(Current[28])+UiText.Pick(" at "," на ")+Tone.Dials[27].Format(Current[27]);
                Txt(g,on?detail:pair?UiText.Pick("Pair off   /   press D to enable","Пара выключена   /   включить клавишей D"):
                    UiText.Pick("Booster off   /   press H to enable","Бустер выключен   /   включить клавишей H"),
                    x,640,w,30,16,ink,true);
                Txt(g,pair?UiText.Pick("Select the string manually. The model processes the whole input.","Выберите струну вручную. Модель действует на весь вход."):
                    UiText.Pick("At 0 dB, the mid frequency has no effect on the tone.","При 0 дБ частота середины не влияет на звук."),x,670,w,30,14,Faint);
            }
        }
        void MachinePanel(Graphics g)
        {
            bool on=MachineEnabled;
            bool compress=on && Current[33]>0 && Current[8]>0;
            bool parallel=on && Current[32]>0;
            Box(g,R(28,368,1064,357),Card,Border,12);
            Txt(g,"Steel Machine",46,379,190,39,22,Light,true);
            Chip(g,MachineSwitchHit,"Machine   "+SwitchState(on)+"    Shift+M",on);
            if(on)
            {
                int blend=Current[32];
                Txt(g,UiText.Pick("Clean   ","Чистый   ")+(100-blend)+"%",246,381,172,36,15,Sky,true,2);
                Txt(g,UiText.Pick("Drive path   ","Драйв   ")+blend+"%",702,381,167,36,15,Amber,true);
                float split=686-252*blend/100f;
                if(blend<100)Line(g,Sky,6,434,399,split,399);
                if(blend>0)Line(g,Amber,6,split,399,686,399);
                if(blend>0 && blend<100)Line(g,Card,3,split,395,split,403);
            }
            else Txt(g,UiText.Pick("For the factory sound, select K5 · Steel Machine in the preset menu.",
                "Для заводского звучания выберите в списке пресет K5 · Steel Machine."),246,381,620,36,15,Faint,false,1);
            Line(g,Border,1,46,430,1074,430);
            Line(g,Border,1,338,443,338,707);
            Txt(g,"01",46,437,32,36,13,Sky,true);
            Txt(g,UiText.Pick("Compression","Компрессия"),78,436,250,36,18,Light,true);
            Txt(g,"02",358,437,32,36,13,Amber,true);
            Txt(g,UiText.Pick("Parallel drive","Параллельный перегруз"),390,436,430,36,18,Light,true);
            if(on)Txt(g,UiText.Pick("UPPER BANDS   /   > 300 Hz","ВЕРХНИЕ ПОЛОСЫ   /   > 300 Гц"),825,438,248,35,13,Amber,true,2);
            foreach(int k in MachineOrder)
            {
                Color ink=k==8 || k==33?Sky:k==21?Violet:Amber;
                if(!on && k>=32)ink=Faint;
                Knob(g,k,ink);
            }
            Line(g,Border,1,46,635,320,635);
            Line(g,Border,1,358,635,1074,635);
            string input=compress?UiText.Pick("Before the split","До разделения полос"):
                UiText.Pick("Input compressor off","Входной компрессор выключен");
            Txt(g,on?input:UiText.Pick("Low band only","Только нижняя полоса"),46,644,281,30,16,on&&!compress?Faint:Sky,true);
            Txt(g,on?UiText.Pick("Clean bands use fixed compression.","Чистые полосы сжимаются отдельно."):
                UiText.Pick("Ratio requires Machine.","Степень доступна в Machine."),46,674,281,29,14,Faint);
            string drive=parallel?UiText.Pick("Clean low end and string attack","Чистый низ и атака струны"):
                UiText.Pick("Clean bands only","Только чистые полосы");
            Txt(g,on?drive:UiText.Pick("Machine off","Machine выключен"),358,644,716,30,16,parallel?Amber:Faint,true);
            Txt(g,on?UiText.Pick("Drive blend mixes the upper bands. Mix on the Attack page controls the entire effect.",
                "«Доля драйва» меняет баланс верхних полос. «Смесь» на панели «Атака» действует на весь эффект."):
                UiText.Pick("Drive, Brightness and the 4×10 cabinet still control your regular tone.",
                "Перегруз, яркость и кабинет 4×10 по-прежнему действуют на обычный звук."),358,674,716,29,14,Faint);
        }
        void Equalizer(Graphics g)
        {
            bool on=Current[22]==1;
            Box(g,R(28,368,746,357),Card,Border,12);
            Txt(g,"EQ",45,375,34,36,13,Mint,true);
            Txt(g,UiText.Pick("Post-mix EQ","После смешивания"),80,374,307,36,18,Light,true);
            Txt(g,on?UiText.Pick("±12 dB","±12 дБ"):UiText.Pick("Off   /   Q","Выключен   /   Q"),427,375,327,36,14,on?Mint:Faint,true,2);
            Line(g,Border,1,46,414,756,414);
            for(int db=-12;db<=12;db+=6)
            {
                float y=SliderTop+(12-db)*(SliderBottom-SliderTop)/24f;
                Txt(g,(db>0?"+":"")+db,40,y-12,36,24,13,db==0?Light:Faint,false,2);
                Line(g,db==0?C(0x586776):Border,1,85,y,750,y);
            }
            for(int k=15;k<=20;k++)
            {
                RectangleF r=DialArea(k);
                float x=r.Left+r.Width/2, middle=(SliderTop+SliderBottom)*.5f;
                float y=middle-Current[k]*(SliderBottom-SliderTop)/24f;
                bool hot=hover==20+k || drag==k || (keyFocus==k && Focused);
                Color ink=on?(k<=16?Mint:k<=18?Amber:Sky):Faint;
                Txt(g,Tone.Dials[k].Name,r.X,r.Y,r.Width,28,15,hot?ink:Light,true,1);
                Box(g,R(x-4,SliderTop-4,8,SliderBottom-SliderTop+8),Bg,Border,4);
                Line(g,ink,4,x,middle,x,y);
                Box(g,R(x-19,y-8,38,16),hot?Light:ink,ink,5);
                Line(g,Bg,2,x-12,y,x+12,y);
                Txt(g,Tone.Dials[k].Format(Current[k]),r.X,672,r.Width,31,16,ink,true,1);
                if(hot)Line(g,ink,1,x-28,704,x+28,704);
            }
            Box(g,Panels[2],Card,Border,12);
            Txt(g,UiText.Pick("Cabinet model","Модель кабинета"),810,374,262,36,18,Light,true);
            Line(g,Border,1,808,414,1074,414);
            Knob(g,21,Violet);
            Line(g,Border,1,808,608,1074,608);
            Txt(g,MachineEnabled?UiText.Pick("Drive path only","Только ветвь драйва"):UiText.Pick("Speaker voicing","Окраска динамиков"),803,621,276,26,15,Light,true,1);
            Txt(g,UiText.Pick("0% bypasses the cabinet","0% выключает кабинет"),803,648,276,25,14,Faint,false,1);
            Txt(g,UiText.Pick("Independent of the EQ","Работает независимо от EQ"),803,673,276,25,14,Faint,false,1);
        }
        void ComparisonCard(Graphics g, bool nam)
        {
            RectangleF rect=nam?CompareBButton:CompareAButton;
            bool selected=compareNam==nam, hovered=hover==(nam?CompareBHit:CompareAHit);
            Color ink=nam?Sky:Mint;
            Color line=selected?ink:hovered?Faint:Border;
            Box(g,rect,selected?C(0x202c32):Card,line,12);
            float x=rect.X+24,w=rect.Width-48;
            Txt(g,nam?"B   /   NAM":"A   /   CLANKLAB",x,346,w,27,14,ink,true);
            Txt(g,nam?comparisonModel.Name:factoryContour.DisplayName,x,384,w,44,28,Light,true);
            Txt(g,nam?UiText.Pick("Allomorph · bridge pickup model","Allomorph · модель бриджевого звукоснимателя"):
                UiText.Pick("Factory preset","Заводской пресет"),x,430,w,28,16,Faint);
            string key=nam?"2":"1";
            Txt(g,selected?UiText.Pick("Selected","Выбрано"):UiText.Pick("Press ","Клавиша ")+key,x,468,w,25,14,selected?ink:Faint,true);
        }
        void ComparisonPanel(Graphics g, RectangleF visible)
        {
            if(visible.Top<310 && visible.Left<690)
            {
                Box(g,R(28,150,654,158),Card,Border,12);
                Txt(g,UiText.Pick("MONITORING","МОНИТОРИНГ"),51,165,604,24,12,Faint,true);
                string source=compareBypass?UiText.Pick("Bypass · clean input","Обход · чистый вход"):
                    compareNam?"B  /  "+comparisonModel.Name:"A  /  "+factoryContour.DisplayName;
                Txt(g,source,51,200,608,46,26,compareBypass?Amber:Light,true);
                Txt(g,engine==null?UiText.Pick("Press Start to monitor your bass.","Нажмите «Старт», чтобы услышать бас."):
                    UiText.Pick("Press Space to toggle the clean input.","Нажмите пробел для сравнения с чистым входом."),51,255,608,35,16,Faint);
            }
            if(visible.Top<512 && visible.Bottom>327)
            {
                ComparisonCard(g,false);
                ComparisonCard(g,true);
            }
            if(visible.Top<720 && visible.Bottom>531)
            {
                Box(g,R(28,532,1064,181),Card,Border,12);
                Txt(g,UiText.Pick("Match the listening level","Сравнение на одной громкости"),53,548,1020,37,21,Light,true);
                Chip(g,MatchHit,UiText.Pick("Match B level   M","Выровнять уровень B   M"));
                double trim=processor==null?0:processor.ComparisonTrimDb;
                Txt(g,"B   "+trim.ToString("+0.0;-0.0;0.0",UiText.Culture)+UiText.Pick(" dB"," дБ"),314,606,176,44,21,Sky,true);
                string hint=matchStatus==MatchStatus.StartAudio?UiText.Pick("Start audio, then play a phrase.","Нажмите «Старт» и сыграйте фразу."):
                    matchStatus==MatchStatus.PlayNotes?UiText.Pick("More signal needed. Play several notes and press M again.","Мало сигнала. Сыграйте несколько нот и снова нажмите M."):
                    matchStatus==MatchStatus.Applied?UiText.Pick("B level matched to the phrase you just played.","Уровень B выровнен по сыгранной фразе."):
                    UiText.Pick("Play a short phrase, then press M. The adjustment applies to B.","Сыграйте фразу и нажмите M. Поправка громкости действует на B.");
                Txt(g,hint,53,661,1015,35,16,Faint);
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g=e.Graphics; g.Clear(Bg); g.SmoothingMode=SmoothingMode.AntiAlias; g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.TranslateTransform(LeftPad,TopPad); g.ScaleTransform(Zoom,Zoom);
            RectangleF visible=g.VisibleClipBounds;
            if(visible.Top<145) Header(g);
            if(comparing)ComparisonPanel(g,visible);
            else if(visible.Left<690 && visible.Bottom>145 && visible.Top<315) FocusChart(g);
            if(visible.Right>690 && visible.Bottom>145 && visible.Top<315) Meters(g);
            if(!comparing && visible.Bottom>319 && visible.Top<360)ToneBar(g);
            if(!comparing && visible.Bottom>365 && visible.Top<730) {
                if(page==TonePage.Machine)MachinePanel(g);
                else if(page==TonePage.Voice)VoicePanel(g);
                else if(page==TonePage.Eq)Equalizer(g);
                else Knobs(g);
            }
            if(visible.Bottom<729)return;
            string info=string.IsNullOrEmpty(prefs.Input)?UiText.Pick("Audio   /   Choose a device","Аудио   /   Выберите устройство"):
                prefs.Input+UiText.Pick("   /   Input ","   /   Вход ")+(prefs.Channel+1);
            Txt(g,info,28,732,406,28,14,Mint,true);
            Txt(g,HelpText(),28,757,1067,24,14,Faint);
            if(comparing)return;
            string shortcuts=MachineEnabled || page==TonePage.Machine?
                UiText.Pick("Space   Bypass    /    E   Attack & EQ    /    Shift+M   Machine    /    Q   EQ    /    F2   Audio    /    F1   Help",
                    "Пробел   Обход    /    E   Атака и EQ    /    Shift+M   Machine    /    Q   EQ    /    F2   Аудио    /    F1   Справка"):
                UiText.Pick("Space   Bypass    /    E   Attack & EQ    /    T   Three bands    /    Q   EQ    /    F2   Audio    /    F1   Help",
                    "Пробел   Обход    /    E   Атака и EQ    /    T   Три полосы    /    Q   EQ    /    F2   Аудио    /    F1   Справка");
            Txt(g,shortcuts,440,732,654,28,13,Faint,false,2);
        }
    }
}
