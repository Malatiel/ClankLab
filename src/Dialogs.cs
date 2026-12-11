using System;
using System.Drawing;
using System.Windows.Forms;

namespace ClankLab
{
    internal class PanelDialog : Form
    {
        public PanelDialog(string title,int h)
        {
            Text=title; StartPosition=FormStartPosition.CenterParent; ShowInTaskbar=false;
            AutoScaleMode=AutoScaleMode.Dpi; AutoScaleDimensions=new SizeF(96,96);
            Font=new Font("Segoe UI",10); FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=MinimizeBox=false; ClientSize=new Size(490,h);
            BackColor=Color.FromArgb(25,31,37); ForeColor=Color.WhiteSmoke;
        }
        protected Label Caption(string text,int x,int y,int w,int h)
        {
            var label=new Label{Text=text,Location=new Point(x,y),Size=new Size(w,h),
                ForeColor=Color.FromArgb(193,204,213),BackColor=Color.Transparent};
            Controls.Add(label); return label;
        }
        protected Button ActionButton(string text,int x,int y,int w,bool primary)
        {
            var button=new Button{Text=text,Location=new Point(x,y),Size=new Size(w,36),
                FlatStyle=FlatStyle.Flat, BackColor=primary? Color.FromArgb(116,237,196):Color.FromArgb(44,55,66),
                ForeColor=primary ? Color.FromArgb(15,29,25):Color.WhiteSmoke};
            button.FlatAppearance.BorderSize=0; Controls.Add(button); return button;
        }
        protected void Footer(int y,string action)
        {
            var cancel=ActionButton(UiText.Pick("Cancel", "Отмена"),216,y,108,false); cancel.DialogResult=DialogResult.Cancel;
            var ok=ActionButton(action,336,y,130,true); ok.DialogResult=DialogResult.OK;
            AcceptButton=ok; CancelButton=cancel;
        }
        protected ComboBox Choices(string caption,int x,int y,int w,params string[] items)
        {
            Caption(caption,x,y,w,24);
            var box=new ComboBox{Location=new Point(x,y+24),Width=w,DropDownStyle=ComboBoxStyle.DropDownList,
                FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(44,55,66),ForeColor=Color.White,AccessibleName=caption};
            box.Items.AddRange(items); if (items.Length>0) box.SelectedIndex=0;
            Controls.Add(box); return box;
        }
        public static string Prompt(Form parent,string title,string hint,string value)
        {
            using (var d=new PanelDialog(title,164))
            {
                d.Caption(hint,24,18,446,26);
                var field=new TextBox{Text=value,Location=new Point(24,49),Width=442,MaxLength=42,AccessibleName=hint};
                d.Controls.Add(field); d.Footer(105,UiText.Pick("Apply", "Применить"));
                d.Shown+=(s,e)=>{field.Focus();field.SelectAll();};
                return d.ShowDialog(parent)==DialogResult.OK ? field.Text.Trim():null;
            }
        }
    }

    internal sealed class SetupDialog : PanelDialog
    {
        readonly ComboBox type,input,output,channel,rate,frames;
        readonly Label note;
        readonly Button panel;
        readonly Preferences initial;
        public SetupDialog(Preferences p):base(UiText.Pick("ClankLab  /  Audio device", "ClankLab  /  Аудиоустройство"),490)
        {
            initial=p;
            type=Choices(UiText.Pick("Audio driver", "Аудиодрайвер"),24,18,260,"ASIO","Windows MME");
            panel=ActionButton(UiText.Pick("ASIO control panel", "Панель ASIO"),302,36,164,false);
            input=Choices(UiText.Pick("Input device", "Устройство ввода"),24,86,442);
            output=Choices(UiText.Pick("Output", "Выход"),24,150,442);
            channel=Choices(UiText.Pick("Mono input", "Моновход"),24,220,128,"1  /  L","2  /  R");
            rate=Choices(UiText.Pick("Sample rate, Hz", "Частота, Гц"),168,220,139,"44100","48000");
            frames=Choices(UiText.Pick("Buffer, samples", "Буфер, сэмплы"),323,220,143,"64","128","256","512","1024");
            channel.SelectedIndex=p.Channel; rate.SelectedIndex=p.Rate==44100?0:1;
            frames.SelectedItem=p.Buffer.ToString();
            note=Caption("",24,294,442,90);
            Caption(UiText.Pick("Turn down the headphone volume before starting.", "Перед запуском убавьте громкость наушников."),24,388,446,30);
            Footer(430,UiText.Pick("Apply", "Применить"));
            type.SelectedIndex=p.Driver=="MME" ? 1:0;
            type.SelectedIndexChanged+=(s,e)=>RefreshChoices();
            panel.Click+=(s,e)=>{
                if(input.SelectedIndex<0) return;
                try {AsioEngine.ControlPanel(input.Text,Handle);}
                catch(Exception ex){MessageBox.Show(this,ex.Message,"ASIO",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            };
            RefreshChoices();
            FormClosing+=(s,e)=>{
                if(DialogResult!=DialogResult.OK) return;
                if(input.SelectedIndex<0 || output.SelectedIndex<0)
                { e.Cancel=true; MessageBox.Show(this,UiText.Pick("Select an available input and output.", "Выберите доступный вход и выход.")); return; }
                p.Driver=type.SelectedIndex==0?"ASIO":"MME"; p.Input=input.Text; p.Output=type.SelectedIndex==0?"":output.Text;
                p.Channel=channel.SelectedIndex; if(type.SelectedIndex==1)p.Rate=int.Parse(rate.Text); p.Buffer=int.Parse(frames.Text);
            };
        }
        public static int Preferred(string[] names)
        {
            for(int i=0;i<names.Length;++i)
                if(!AudioRoute.IsMonitor(names[i]) && names[i].IndexOf("Focusrite",StringComparison.OrdinalIgnoreCase)>=0 &&
                   names[i].IndexOf("USB",StringComparison.OrdinalIgnoreCase)>=0) return i;
            return Array.FindIndex(names,n=>!AudioRoute.IsMonitor(n) &&
                (n.IndexOf("Scarlett",StringComparison.OrdinalIgnoreCase)>=0 ||
                 n.IndexOf("Focusrite",StringComparison.OrdinalIgnoreCase)>=0));
        }
        internal static int AudioSelection(string[] names,string wanted)
        {
            if(string.IsNullOrEmpty(wanted))return Preferred(names);
            int index=Array.IndexOf(names,wanted);
            if(index<0 || index!=Array.LastIndexOf(names,wanted) || AudioRoute.IsMonitor(wanted))return -1;
            return index;
        }
        static void SetItems(ComboBox box,string[] values,int index)
        {
            box.Items.Clear(); box.Items.AddRange(values);
            box.SelectedIndex=index;
        }
        void RefreshChoices()
        {
            bool asio=type.SelectedIndex==0;
            rate.Enabled=!asio;
            SetItems(rate,asio?new[]{UiText.Pick("From interface", "Как у карты")}:new[]{"44100","48000"},asio || initial.Rate==44100 ? 0 : 1);
            bool sameDriver=initial.Driver==(asio?"ASIO":"MME");
            var inputs=Array.FindAll(asio?AsioEngine.Devices():WaveEngine.Inputs(),s=>!AudioRoute.IsMonitor(s));
            var outputs=asio?new[]{UiText.Pick("Channels 1 + 2 on the selected interface", "Каналы 1 + 2 выбранного устройства")}:WaveEngine.Outputs();
            SetItems(input,inputs,AudioSelection(inputs,sameDriver?initial.Input:""));
            SetItems(output,outputs,asio?0:AudioSelection(outputs,sameDriver?initial.Output:""));
            output.Enabled=!asio; panel.Enabled=asio && input.Items.Count>0;
            note.Text=asio ?
                UiText.Pick(
                    "Scarlett Solo 3rd Gen\nSelect Focusrite USB ASIO and input 2. Turn INST on and Direct Monitor off. If you hear clicks, increase the buffer size.",
                    "Scarlett Solo 3-го поколения\nВыберите Focusrite USB ASIO и вход 2. Включите INST, отключите Direct Monitor. Если слышны щелчки, увеличьте буфер.") :
                UiText.Pick(
                    "Windows fallback mode with higher latency.\nSelect your headphones as the output. Use input 1 for a mono device. The minimum block is about 10 ms.",
                    "Резервный режим Windows с повышенной задержкой.\nВыберите наушники для вывода. Для моноустройства используйте вход 1. Минимальный блок около 10 мс.");
            if(input.Items.Count==0 || output.Items.Count==0)
                note.Text=UiText.Pick(
                    "No devices found. Check the driver, connect the interface and reopen these settings. You can also choose another audio driver above.",
                    "Устройства не найдены. Проверьте драйвер, подключите карту и снова откройте настройки. Можно переключить аудиодрайвер выше.");
            else if(input.SelectedIndex<0 || output.SelectedIndex<0)
                note.Text=UiText.Pick(
                    "Select the connected interface manually. ClankLab requires an explicit selection when a device is missing. For the Scarlett Solo 3rd Gen, use input 2.",
                    "Выберите подключённую карту вручную. Программа не подставляет другой микрофон или колонки вместо отсутствующего устройства. Для Scarlett Solo 3-го поколения используйте вход 2.");
        }
    }
}
