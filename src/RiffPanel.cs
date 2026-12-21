using System;
using System.Drawing;

namespace ClankLab
{
    internal sealed partial class MainWindow
    {
        static readonly RectangleF RecorderArea=R(28,738,1064,79),
            RecordButton=R(42,756,137,43), LoopButton=R(187,756,129,43),
            WaveArea=R(334,774,390,32), OpenRiffButton=R(743,756,92,43),
            SaveRiffButton=R(843,756,119,43), ExportButton=R(970,756,108,43);

        int RiffHit(PointF pt)
        {
            if(RecordButton.Contains(pt))return RecordHit;
            if(LoopButton.Contains(pt))return LoopHit;
            if(OpenRiffButton.Contains(pt))return OpenRiffHit;
            if(SaveRiffButton.Contains(pt))return SaveRiffHit;
            if(ExportButton.Contains(pt))return ExportHit;
            if(WaveArea.Contains(pt) && take!=null && !Recording)return WaveHit;
            return -1;
        }

        string RiffHelp()
        {
            if((hover==RecordHit || hover==LoopHit) && transport==null)
                return UiText.Pick("Choose the bass input in Audio (F2), then press Start to enable recording and playback.",
                    "Выберите вход баса в «Аудио» (F2) и нажмите «Старт», чтобы включить запись и повтор.");
            if(hover==RecordHit)return Playing?UiText.Pick("Stop the loop first (F5).","Сначала остановите повтор (F5)."):
                UiText.Pick("R starts or ends a clean DI recording. Monitor any preset. Maximum 60 seconds.",
                    "R начинает или завершает запись чистого сигнала до 60 секунд. В наушниках звучит выбранный пресет.");
            if(hover==LoopHit)return UiText.Pick("F5 loops the selected DI through your current sound. Press again to hear the live input.",
                "F5 повторяет выделенный фрагмент через текущий пресет. Ещё раз F5 возвращает к игре.");
            if(hover==OpenRiffHit)return UiText.Pick("Open a mono WAV up to 60 seconds long. Use the same sample rate as your device.",
                "Откройте моно WAV до 60 секунд. Для повтора частота должна совпадать с частотой устройства.");
            if(hover==SaveRiffHit)return UiText.Pick("Save the entire clean take as a 32-bit float WAV, including audio outside the selection.",
                "Сохранить весь чистый дубль в WAV 32-bit float, включая звук за границами выделения.");
            if(hover==ExportHit)return UiText.Pick("Export the selected region through a preset or make a level-matched demo set. Solo and bypass are ignored.",
                "Экспорт фрагмента через пресет или демо с выровненной громкостью. Обход и «Соло FX» не учитываются.");
            return UiText.Pick("Drag to select a loop and export range. Double-click to restore the full take.",
                "Выделите фрагмент для повтора и экспорта. Двойной щелчок вернёт весь дубль.");
        }

        void TransportButton(Graphics g,RectangleF rect,int id,string label,bool enabled,bool active,Color accent)
        {
            Color face=active?accent:hover==id && enabled?C(0x35424f):C(0x202731);
            Box(g,rect,face,active?accent:Border,8);
            Txt(g,label,rect.X,rect.Y-1,rect.Width,rect.Height,14,active?Bg:enabled?accent:Faint,true,1);
        }

        static string RiffTime(int sample,int rate)
        {
            int tenths=(int)((long)sample*10/rate);
            return (tenths/600).ToString("00")+":"+(tenths/10%60).ToString("00")+"."+(tenths%10);
        }

        void RecorderPanel(Graphics g)
        {
            Box(g,RecorderArea,Card,Border,12);
            bool rec=Recording,play=Playing,ready=take!=null && !rec;
            TransportButton(g,RecordButton,RecordHit,rec?UiText.Pick("■   Finish   R","■   Готово   R"):UiText.Pick("●   Record DI   R","●   Запись DI   R"),
                transport!=null && !play && !exporting,rec,Danger);
            TransportButton(g,LoopButton,LoopHit,play?UiText.Pick("■   End loop   F5","■   Стоп   F5"):UiText.Pick("▶   Loop   F5","▶   Повтор   F5"),
                ready && transport!=null,play,Mint);
            TransportButton(g,OpenRiffButton,OpenRiffHit,UiText.Pick("Open WAV","Открыть"),!rec && !exporting,false,Light);
            TransportButton(g,SaveRiffButton,SaveRiffHit,UiText.Pick("Save DI","Сохранить DI"),ready && !exporting,false,ready && takeDirty?Amber:Light);
            TransportButton(g,ExportButton,ExportHit,UiText.Pick("Export  ▴","Экспорт  ▴"),ready && !exporting,false,Sky);

            int pos=transport==null?0:transport.Position;
            int rate=rec?actualRate:ready?take.Rate:0;
            string state=exporting?UiText.Pick("EXPORTING…","ЭКСПОРТ…"):
                rec?UiText.Pick("RECORDING DI","ЗАПИСЬ DI"):
                play?UiText.Pick("LOOP","ПОВТОР"):
                !ready?UiText.Pick("DI RECORDER","ЗАПИСЬ РИФФА"):
                takeDirty?UiText.Pick("UNSAVED DI","DI НЕ СОХРАНЁН"):UiText.Pick("CLEAN DI","ЧИСТЫЙ DI");
            bool clipped=ready && take.Clipped;
            if(clipped)state+=UiText.Pick("   /   CLIP","   /   КЛИП");
            else if(ready && take.Peak<.0001f)state+=UiText.Pick("   /   SILENT","   /   ТИШИНА");
            else if(rate>0 && !exporting)state+="   /   "+rate+UiText.Pick(" Hz"," Гц");
            string clock=rec?RiffTime(pos,rate)+"  /  01:00":
                !ready?UiText.Pick("60 s max","до 60 с"):
                play?RiffTime(Math.Max(0,pos-from),rate)+"  /  "+RiffTime(to-from,rate):
                RiffTime(from,rate)+"  –  "+RiffTime(to,rate);
            Txt(g,state,331,746,227,22,12,clipped || rec?Danger:play?Mint:Light,true);
            Txt(g,clock,556,746,171,22,13,Faint,true,2);
            if(!ready)
            {
                if(rec)
                {
                    Line(g,Border,4,334,789,724,789);
                    Line(g,Danger,4,334,789,334+390f*pos/(rate*RiffWave.MaxSeconds),789);
                }
                else Txt(g,transport==null?UiText.Pick("Start audio to record, or open a WAV.","Нажмите «Старт» для записи или откройте WAV."):
                    UiText.Pick("Hear the preset. Record the clean input.","В наушниках — пресет. В записи — чистый вход."),
                    331,773,399,30,14,Faint);
                return;
            }

            float x=WaveArea.Left,y=WaveArea.Top+WaveArea.Height/2;
            float left=x+WaveArea.Width*from/take.Length,right=x+WaveArea.Width*to/take.Length;
            using(var pen=new Pen(Mint,1.8f))
            {
                for(int i=0;i<take.Peaks.Length;i++)
                {
                    float at=x+WaveArea.Width*(i+.5f)/take.Peaks.Length;
                    float h=1+13*(take.Peaks[i]/Math.Max(.0001f,take.Peak));
                    pen.Color=at<left || at>right?Border:take.Peaks[i]>=.997f?Danger:Mint;
                    g.DrawLine(pen,at,y-h,at,y+h);
                }
            }
            if(from>0)Line(g,Amber,2,left,y-15,left,y+15);
            if(to<take.Length)Line(g,Amber,2,right,y-15,right,y+15);
            if(play)
            {
                float head=x+WaveArea.Width*pos/take.Length;
                Line(g,Light,2,head,y-16,head,y+16);
                Dot(g,Light,head,y-16,2.5f);
            }
        }
    }
}
