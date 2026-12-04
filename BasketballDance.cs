using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace NaiwaDesktop
{
    internal sealed class BasketballDance
    {
        internal const int Beats=DanceScore.Beats;
        internal readonly double Started,Duration;
        internal BasketballDance(double started,int bpm)
        {Started=started;Duration=60d*Beats/bpm;}
        internal double Progress(double now){return Math.Max(0,Math.Min(1,(now-Started)/Duration));}

        internal static void PaintBall(Graphics g,int width,int height,double progress)
        {
            double beat=progress*Beats;
            if(beat>=12.7)return;
            double phase=beat-Math.Floor(beat);
            double bounce=1-4*(phase-.5)*(phase-.5);
            double toss=ActionFeedback.Ease((beat-11.65)/1.05);
            double palm=ActionFeedback.Ease((beat-9.8)/1.55);
            float alpha=(float)(ActionFeedback.Ease(beat/.65)*(1-ActionFeedback.Ease((beat-12.25)/.45)));
            float x=width*(float)((.32+.135*Math.Cos(beat*Math.PI*.72))*(1-palm)+.22*palm-.29*toss);
            float y=height*(float)((.58+.30*bounce)*(1-palm)+(.37-.25*toss)*palm);
            float r=width*.046f;
            var ball=new RectangleF(x-r,y-r,2*r,2*r);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var fill=new LinearGradientBrush(ball,Color.FromArgb((int)(255*alpha),255,173,76),
                Color.FromArgb((int)(255*alpha),183,72,26),70))
            using(var seam=new Pen(Color.FromArgb((int)(235*alpha),86,42,24),Math.Max(1,r*.11f)))
            {
                g.FillEllipse(fill,ball);g.DrawEllipse(seam,ball);
                g.DrawArc(seam,x-r*.86f,y-r*.72f,r*1.72f,r*1.44f,18,143);
                g.DrawArc(seam,x-r*.43f,y-r*.98f,r*.86f,r*1.96f,94,166);
                g.DrawLine(seam,x-r*.94f,y-r*.23f,x+r*.94f,y+r*.23f);
            }
        }

    }

    internal sealed class DanceOptions
    {
        internal string AudioPath="";
        internal int StartMilliseconds;
        internal int Bpm=112;
        private string FileName{get{return Path.Combine(Settings.Folder,"dance-audio.txt");}}

        internal void Load()
        {
            try
            {
                if(!File.Exists(FileName))return;
                string[] lines=File.ReadAllLines(FileName);
                if(lines.Length!=3)return;
                AudioPath=lines[0];
                int value;
                if(int.TryParse(lines[1],out value))StartMilliseconds=Math.Min(3600000,Math.Max(0,value));
                if(int.TryParse(lines[2],out value))Bpm=Math.Min(180,Math.Max(60,value));
            }
            catch(IOException){}
            catch(UnauthorizedAccessException){}
        }

        internal void Save()
        {
            Directory.CreateDirectory(Settings.Folder);
            File.WriteAllLines(FileName,new[]{AudioPath,StartMilliseconds.ToString(),Bpm.ToString()});
        }

        internal bool Edit()
        {
            using(var form=new Form{Text="奶蛙 · 篮球舞配乐",ClientSize=new Size(490,176),StartPosition=FormStartPosition.CenterScreen,Padding=new Padding(12)})
            {
                var path=new TextBox{Width=332,ReadOnly=true,Text=AudioPath,AccessibleName="音频文件"};
                var choose=new Button{Text="选择 MP3 或 WAV",AutoSize=true};
                choose.Click+=delegate
                {
                    using(var picker=new OpenFileDialog{Filter="音频文件 (*.mp3;*.wav)|*.mp3;*.wav"})
                        if(picker.ShowDialog(form)==DialogResult.OK)path.Text=picker.FileName;
                };
                var clear=new Button{Text="清除配乐",AutoSize=true};
                clear.Click+=delegate{path.Clear();};
                var seconds=new NumericUpDown{Minimum=0,Maximum=3600,DecimalPlaces=2,Increment=.05m,Value=StartMilliseconds/1000m,Width=92};
                var bpm=new NumericUpDown{Minimum=60,Maximum=180,Value=Bpm,Width=70};
                var save=new Button{Text="保存",AutoSize=true,DialogResult=DialogResult.OK};
                var cancel=new Button{Text="取消",AutoSize=true,DialogResult=DialogResult.Cancel};
                var layout=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true};
                layout.Controls.AddRange(new Control[]{path,choose,clear,
                    new Label{Text="起播位置（秒）",AutoSize=true,Margin=new Padding(3,8,3,0)},seconds,
                    new Label{Text="节拍 BPM",AutoSize=true,Margin=new Padding(3,8,3,0)},bpm,
                    save,cancel});
                form.Controls.Add(layout);form.AcceptButton=save;form.CancelButton=cancel;
                if(form.ShowDialog()!=DialogResult.OK)return false;
                AudioPath=path.Text;StartMilliseconds=(int)(seconds.Value*1000);Bpm=(int)bpm.Value;
                return true;
            }
        }
    }

    internal sealed class DanceAudio:IDisposable
    {
        [DllImport("winmm.dll",CharSet=CharSet.Unicode)]
        private static extern uint mciSendString(string command,StringBuilder result,int count,IntPtr callback);

        private const string Alias="naiwaDanceAudio";
        private bool opened;

        private static uint Command(string command,StringBuilder result=null)
        {return mciSendString(command,result,result==null?0:result.Capacity,IntPtr.Zero);}

        internal bool Start(string path,int offset,double seconds,int volume)
        {
            Dispose();
            if(!File.Exists(path))return false;
            string extension=Path.GetExtension(path);
            if(!extension.Equals(".wav",StringComparison.OrdinalIgnoreCase)&&
                !extension.Equals(".mp3",StringComparison.OrdinalIgnoreCase))return false;
            if(Command("open \""+path+"\" alias "+Alias)!=0)return false;
            opened=true;
            if(Command("set "+Alias+" time format milliseconds")!=0){Dispose();return false;}
            var length=new StringBuilder(40);
            int duration,volumeCheck;
            if(Command("status "+Alias+" length",length)!=0||
                !int.TryParse(length.ToString(),NumberStyles.Integer,CultureInfo.InvariantCulture,out duration)||offset>=duration)
            {Dispose();return false;}
            int stopAt=Math.Min(duration,offset+(int)(seconds*1000));
            volumeCheck=Math.Max(0,Math.Min(100,volume));
            Command("setaudio "+Alias+" volume to "+volumeCheck*10);
            if(Command("play "+Alias+" from "+offset+" to "+stopAt)!=0){Dispose();return false;}
            return true;
        }
        public void Dispose()
        {
            if(!opened)return;
            Command("close "+Alias);opened=false;
        }
    }
}
