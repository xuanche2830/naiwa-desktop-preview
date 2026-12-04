using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using System.Windows.Forms;

namespace NaiwaDesktop
{
    internal static class Native
    {
        internal static readonly string Title=Program.PreviewMode?"NaiwaDesktop.Preview.v1":"NaiwaDesktop.Source.v1";
        internal const int Wake=0x8001, Status=0x8002;
        [StructLayout(LayoutKind.Sequential)] internal struct Point { internal int X,Y; internal Point(int x,int y){X=x;Y=y;} }
        [StructLayout(LayoutKind.Sequential)] internal struct Size { internal int W,H; internal Size(int w,int h){W=w;H=h;} }
        [StructLayout(LayoutKind.Sequential)] internal struct Rect { internal int Left,Top,Right,Bottom; }
        [StructLayout(LayoutKind.Sequential,Pack=1)] internal struct Blend { internal byte Op,Flags,Alpha,Format; }
        [StructLayout(LayoutKind.Sequential)] internal struct BitmapInfo
        {
            internal uint Size; internal int Width,Height; internal ushort Planes,BitCount;
            internal uint Compression,SizeImage; internal int XPels,YPels; internal uint Used,Important;
        }
        [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr FindWindow(string cls,string text);
        [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr h,int m,IntPtr w,IntPtr l);
        [DllImport("user32.dll")] internal static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int GetClassName(IntPtr h,StringBuilder name,int count);
        [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] internal static extern int DwmRect(IntPtr h,int attr,out Rect value,int size);
        [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] internal static extern int DwmInt(IntPtr h,int attr,out int value,int size);
        [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h,out Rect r);
        [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr h,int index);
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr h,out uint id);
        [DllImport("user32.dll")] internal static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] internal static extern int ReleaseDC(IntPtr h,IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr h);
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr h);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr h);
        [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateDIBSection(IntPtr h,ref BitmapInfo info,uint usage,out IntPtr bits,IntPtr section,uint offset);
        [DllImport("user32.dll",SetLastError=true)] internal static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dest,ref Point position,ref Size size,IntPtr src,ref Point origin,uint key,ref Blend blend,uint flags);
        [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32.dll")] internal static extern int GetGuiResources(IntPtr process,int flags);
        [DllImport("shell32.dll")] internal static extern void DragAcceptFiles(IntPtr window,bool accept);
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)] internal static extern uint DragQueryFile(IntPtr drop,uint index,StringBuilder name,uint count);
        [DllImport("shell32.dll")] internal static extern void DragFinish(IntPtr drop);
        [StructLayout(LayoutKind.Sequential)] internal struct CopyData { internal IntPtr Id; internal int Length; internal IntPtr Text; }
        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wparam,ref CopyData data);
        internal const int CopyDataMessage=0x004A;
    }

    internal static class Program
    {
        internal static readonly bool PreviewMode=!File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"素材.nwp"));

        internal static void RenderRunFrames(string folder)
        {
            Directory.CreateDirectory(folder);
            using(Assets assets=new Assets(AppDomain.CurrentDomain.BaseDirectory))
            {
                for(int i=0;i<8;i++)
                {
                    using(Bitmap frame=Renderer.WarpRun(assets.Eye(0),i/8.0))
                    {
                        using(Bitmap canvas=new Bitmap(frame.Width,frame.Height,PixelFormat.Format32bppPArgb))
                        {
                            using(Graphics g=Graphics.FromImage(canvas)){g.Clear(Color.Transparent);g.DrawImage(frame,0,0);}
                            canvas.Save(Path.Combine(folder,"run-"+i.ToString("00")+".png"),ImageFormat.Png);
                        }
                    }
                }
            }
        }
        internal static void EnsurePetRunning()
        {
            if(Native.FindWindow(null,Native.Title)!=IntPtr.Zero)return;
            try{using(Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--inbox-start")
                {UseShellExecute=false,CreateNoWindow=true})){}}
            catch(System.ComponentModel.Win32Exception){}
        }
        [STAThread] private static void Main(string[] args)
        {
            Native.SetProcessDPIAware(); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length>=2&&args[0]=="--preview-test"){Tests.Preview(args[1]);return;}
            if(PreviewMode&&args.Length>0&&(args[0]=="--feed"||args[0]=="--shell-verb"||
                args[0]=="--register-menu"||args[0]=="--unregister-menu"||args[0]=="--inbox-start"||
                args[0]=="--inbox-test-writer"||args[0]=="--locate-test"||args[0]=="--self-test"))
            {Environment.ExitCode=2;return;}
            if(args.Length>0&&args[0]=="--shell-verb"){Environment.ExitCode=ShellFeedServer.Run();return;}
            if(args.Length==3&&args[0]=="--inbox-test-writer")
            {Environment.ExitCode=new FeedInbox(args[1]).Submit(new[]{args[2]},Point.Empty,false)?0:1;return;}
            if(args.Length>=2 && args[0]=="--self-test") { Tests.Run(args[1]); return; }
            if(args.Length>=2 && args[0]=="--demo") { Tests.Demo(args[1]); return; }
            if(args.Length==3 && args[0]=="--locate-test")
            {
                try
                {
                    Point center;
                    string reason;
                    bool visible=DesktopIcons.TryLocate(Path.GetFullPath(args[1]),out center,out reason);
                    File.WriteAllText(args[2],(visible?"Visible "+center.X+","+center.Y:"Not visible")+"\r\n"+reason,Encoding.UTF8);
                }
                catch(Exception e){File.WriteAllText(args[2],e.ToString(),Encoding.UTF8);Environment.ExitCode=1;}
                return;
            }
            if(args.Length>=2 && args[0]=="--probe")
            {
                IntPtr h=Native.FindWindow(null,Native.Title); Native.Rect r; Native.GetWindowRect(h,out r);
                File.WriteAllText(args[1],"Found="+(h!=IntPtr.Zero)+"\r\nVisible="+Native.IsWindowVisible(h)+"\r\nBounds="+r.Left+","+r.Top+","+r.Right+","+r.Bottom+"\r\nState="+Native.SendMessage(h,Native.Status,IntPtr.Zero,IntPtr.Zero),Encoding.UTF8); return;
            }
            if(args.Length==1 && args[0]=="--quit") { Native.PostMessage(Native.FindWindow(null,Native.Title),0x10,IntPtr.Zero,IntPtr.Zero); return; }
            bool feedInvocation=args.Length>=2&&args[0]=="--feed";
            if(feedInvocation)
            {
                string[] paths=new string[args.Length-1];
                Array.Copy(args,1,paths,0,paths.Length);
                if(!new FeedInbox(Settings.Folder).Submit(paths,Cursor.Position,false))
                {
                    MessageBox.Show("没有收到可投喂的文件，或队列无法写入。","奶蛙桌宠");
                    return;
                }
            }
            if(args.Length==2&&args[0]=="--runframes"){RenderRunFrames(args[1]);return;}
            if(args.Length==1&&(args[0]=="--register-menu"||args[0]=="--unregister-menu"))
            {ShellMenu.Change(args[0]=="--register-menu");return;}
            bool fresh;
            using(Mutex mutex=new Mutex(true,"Local\\"+Native.Title,out fresh))
            {
                if(!fresh)
                {
                    if(!feedInvocation&&(args.Length==0||args[0]!="--inbox-start"))
                        Native.PostMessage(Native.FindWindow(null,Native.Title),Native.Wake,IntPtr.Zero,IntPtr.Zero);
                    return;
                }
                Application.ThreadException+=delegate(object s,ThreadExceptionEventArgs e){Report(e.Exception); Application.Exit();};
                try { using(Assets assets=new Assets(AppDomain.CurrentDomain.BaseDirectory)) using(PetWindow pet=new PetWindow(assets,false)){Application.Run(pet);} }
                catch(Exception e){Report(e);}
            }
        }
        private static void Report(Exception e)
        {
            try{Directory.CreateDirectory(Settings.Folder);File.AppendAllText(Path.Combine(Settings.Folder,"error.log"),DateTime.Now.ToString("s")+" "+e+Environment.NewLine);}catch{}
            MessageBox.Show("桌宠暂时没能启动。\n\n"+e.Message,"奶蛙桌宠",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
    }

    internal static class ShellMenu
    {
        private const string FileKey=@"Software\Classes\*\shell\NaiwaFeed";
        private const string FolderKey=@"Software\Classes\Directory\shell\NaiwaFeed";
        private const string BatchKey=@"Software\Classes\AllFilesystemObjects\shell\NaiwaFeed";
        internal static bool Change(bool enable)
        {
            try{Set(enable);return true;}
            catch(System.Security.SecurityException){}
            catch(UnauthorizedAccessException){}
            catch(IOException){}
            MessageBox.Show("无法修改奶蛙的资源管理器菜单。请检查当前账户的权限。","奶蛙桌宠");
            return false;
        }
        private static void Set(bool enable)
        {
            string exe=Application.ExecutablePath;
            string server=@"Software\Classes\CLSID\"+ShellFeedVerb.ClassId;
            Registry.CurrentUser.DeleteSubKeyTree(FileKey,false);
            Registry.CurrentUser.DeleteSubKeyTree(FolderKey,false);
            if(!enable)
            {
                Registry.CurrentUser.DeleteSubKeyTree(BatchKey,false);
                Registry.CurrentUser.DeleteSubKeyTree(server,false);
                return;
            }
            using(RegistryKey local=Registry.CurrentUser.CreateSubKey(server+@"\LocalServer32"))
                local.SetValue("","\""+exe+"\" --shell-verb");
            using(RegistryKey root=Registry.CurrentUser.CreateSubKey(BatchKey))
            {
                root.SetValue("", "投喂给奶蛙");root.SetValue("Icon",exe+",0");
                root.SetValue("MultiSelectModel","Player");
                using(RegistryKey command=root.CreateSubKey("command"))
                    command.SetValue("DelegateExecute",ShellFeedVerb.ClassId);
            }
        }
    }

    internal sealed class Assets:IDisposable
    {
        internal readonly int Width,Height,Count,EyeCount,BlinkCount;
        internal readonly double Fps,Duration,BlinkFps;
        private readonly byte[][] encoded;
        private readonly Bitmap[] eyes;
        private readonly Bitmap[][] blinks;
        private readonly Dictionary<int,Bitmap> cache=new Dictionary<int,Bitmap>();
        private readonly Queue<int> order=new Queue<int>();
        internal readonly string AudioPath;
        internal readonly Bitmap[] Run,Start,Stop,Eat,RigPickup,RigCarry,RigGuard;
        private readonly string assetsFolder;
        private Bitmap[] danceFrames;
        internal Bitmap[] DanceFrames{get{return danceFrames??(danceFrames=ReadBank(assetsFolder,"rig-dance"));}}
        internal readonly Bitmap Ask,AskArm;
        internal readonly bool IsPreview;
        internal int CacheCount{get{return cache.Count;}}
        internal Assets(string folder)
        {
            assetsFolder=folder;
            string pack=Path.Combine(folder,"素材.nwp");
            IsPreview=!File.Exists(pack);
            AudioPath=Path.Combine(folder,"原版笑声.wav");
            if(IsPreview)
            {
                Width=PreviewArt.Width;Height=PreviewArt.Height;Count=PreviewArt.LaughFrames;
                Fps=20;Duration=Count/Fps;EyeCount=2;BlinkCount=PreviewArt.BlinkFrames;BlinkFps=30;
                eyes=new[]{PreviewArt.Draw(0,0,0),PreviewArt.Draw(1,0,0)};
                blinks=new[]{new Bitmap[BlinkCount],new Bitmap[BlinkCount]};
                for(int mode=0;mode<blinks.Length;mode++)
                    for(int frame=0;frame<BlinkCount;frame++)
                        blinks[mode][frame]=PreviewArt.Draw(mode,1-Math.Abs(3-frame)/3f,0);
                encoded=new byte[Count][];
                for(int frame=0;frame<Count;frame++)encoded[frame]=PreviewArt.Laugh(frame);
                Run=new Bitmap[8];
                for(int frame=0;frame<Run.Length;frame++)
                    Run[frame]=PreviewArt.Draw(1,0,0,(int)(7*Math.Sin(frame*Math.PI/4)));
                Ask=PreviewArt.Draw(1,0,0,0,true);
                Eat=new[]{PreviewArt.Draw(0,0,0),PreviewArt.Draw(0,0,.6f),PreviewArt.Draw(0,0,1),
                    PreviewArt.Draw(0,.5f,.4f),PreviewArt.Draw(0,.15f,.25f),PreviewArt.Draw(0,0,0)};
                Start=Stop=RigPickup=RigCarry=RigGuard=new Bitmap[0];
                return;
            }
            string askFile=Path.Combine(folder,"ask.png");
            Ask=File.Exists(askFile)?DecodeAny(askFile):null;
            string askArm=Path.Combine(folder,"ask-arm.png");
            AskArm=File.Exists(askArm)?DecodeAny(askArm):null;
            Run=ReadBank(folder,"run");
            Start=ReadBank(folder,"start");
            Stop=ReadBank(folder,"stop");
            Eat=ReadBank(folder,"eat");
            RigPickup=ReadBank(folder,"rig-pickup");
            RigCarry=ReadBank(folder,"rig-carry");
            RigGuard=ReadBank(folder,"rig-guard");
            using(ZipArchive zip=ZipFile.OpenRead(pack))
            {
                Dictionary<string,object> meta;
                using(StreamReader reader=new StreamReader(zip.GetEntry("metadata.json").Open())) meta=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(reader.ReadToEnd());
                Width=Convert.ToInt32(meta["width"]);Height=Convert.ToInt32(meta["height"]);Count=Convert.ToInt32(meta["frames"]);Fps=Convert.ToDouble(meta["fps"]);EyeCount=Convert.ToInt32(meta["eyeFrames"]);Duration=Count/Fps;
                if(Width<1||Height<1||Width>1024||Height>1024||Count<1||Count>2000||Fps<1||Fps>120||EyeCount<2||EyeCount>60)throw new InvalidDataException("素材信息无效");
                eyes=new Bitmap[EyeCount];
                for(int i=0;i<EyeCount;i++)eyes[i]=Decode(Read(zip,"look/"+i.ToString("00")+".png"));
                BlinkCount=Convert.ToInt32(meta["blinkFrames"]);BlinkFps=Convert.ToDouble(meta["blinkFps"]);
                if(BlinkCount<2||BlinkCount>60||BlinkFps<1||BlinkFps>120)throw new InvalidDataException("眨眼素材信息无效");
                blinks=new Bitmap[2][];
                for(int mode=0;mode<2;mode++){blinks[mode]=new Bitmap[BlinkCount];for(int i=0;i<BlinkCount;i++)blinks[mode][i]=Decode(Read(zip,"blink/"+mode+"/"+i.ToString("00")+".png"));}
                encoded=new byte[Count][];
                for(int i=0;i<Count;i++)encoded[i]=Read(zip,"laugh/"+i.ToString("0000")+".png");
            }
            // Warm up the first frames before the first double click.
            Frame(0);Frame(1);Frame(2);
        }
        private static Bitmap[] ReadBank(string folder,string bank)
        {
            string directory=Path.Combine(folder,bank);
            if(!Directory.Exists(directory))return new Bitmap[0];
            string[] paths=Directory.GetFiles(directory,bank+"-*.png");
            Array.Sort(paths,delegate(string a,string b)
            {
                int width=a.Length.CompareTo(b.Length);
                return width==0?StringComparer.OrdinalIgnoreCase.Compare(a,b):width;
            });
            Bitmap[] frames=new Bitmap[paths.Length];
            for(int i=0;i<frames.Length;i++)frames[i]=DecodeAny(paths[i]);
            return frames;
        }

        private static Bitmap DecodeAny(string path)
        {
            using(Image image=Image.FromFile(path))
            {
                Bitmap b=new Bitmap(image.Width,image.Height,PixelFormat.Format32bppPArgb);
                using(Graphics g=Graphics.FromImage(b)){g.CompositingMode=CompositingMode.SourceCopy;g.DrawImageUnscaled(image,0,0);}
                return b;
            }
        }
        private static byte[] Read(ZipArchive zip,string name)
        { ZipArchiveEntry entry=zip.GetEntry(name);if(entry==null)throw new InvalidDataException("缺少动作素材："+name);using(Stream s=entry.Open())using(MemoryStream m=new MemoryStream()){s.CopyTo(m);return m.ToArray();} }
        private Bitmap Decode(byte[] data)
        {
            using(MemoryStream stream=new MemoryStream(data)) using(Image image=Image.FromStream(stream))
            {
                if(image.Width!=Width||image.Height!=Height)throw new InvalidDataException("动作尺寸不一致");
                Bitmap b=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb);
                using(Graphics g=Graphics.FromImage(b)){g.CompositingMode=CompositingMode.SourceCopy;g.DrawImageUnscaled(image,0,0);}return b;
            }
        }
        internal Bitmap Eye(double value){return eyes[Math.Max(0,Math.Min(EyeCount-1,(int)Math.Round(value*(EyeCount-1))))];}
        internal Bitmap Blink(double look,int frame){return blinks[look>.5?1:0][Math.Max(0,Math.Min(BlinkCount-1,frame))];}
        internal Bitmap Frame(int index)
        {
            index=Math.Max(0,Math.Min(Count-1,index));Bitmap b;
            if(cache.TryGetValue(index,out b))return b;
            b=Decode(encoded[index]);cache.Add(index,b);order.Enqueue(index);
            while(order.Count>12){int old=order.Dequeue();cache[old].Dispose();cache.Remove(old);}return b;
        }
        public void Dispose(){if(Ask!=null)Ask.Dispose();if(AskArm!=null)AskArm.Dispose();foreach(Bitmap[] bank in new[]{Run,Start,Stop,Eat,RigPickup,RigCarry,RigGuard,danceFrames})if(bank!=null)foreach(Bitmap frame in bank)frame.Dispose();if(eyes!=null)foreach(Bitmap b in eyes)if(b!=null)b.Dispose();if(blinks!=null)foreach(Bitmap[] bank in blinks)foreach(Bitmap b in bank)if(b!=null)b.Dispose();foreach(Bitmap b in cache.Values)b.Dispose();cache.Clear();}
    }

    internal sealed class Motion
    {
        private const double PokeDuration=.95;
        private const double GuardDuration=1.58;
        internal double Look,Start=-1,Elapsed,Clock,BlinkStart=-1,NextBlink=4,WakeStart=-1;
        internal double PokeStart=-1,PokeX=144,PokeY=205,LandingStart=-1,DragAngle;
        internal bool Resting,Holding;
        internal double RunAmount,RunPhase,RunDir=1;
        internal bool AskPose,AskMirror,SpriteMirror;
        internal float AskAngle;
        internal Bitmap Sprite,NextSprite;
        internal float SpriteMix;
        internal double FeedLaugh=-1,FeedLaughOpacity;
        internal float ActionTilt,ActionSquash,ActionLift;
        private double guardStart=-1,lastPoke=-100,grabStart,dragEffort;
        private int pokeCount;
        private bool dragLanding;
        private double dragSign=1;
        internal double GuardSide;
        internal bool Playing{get{return Start>=0;}}
        internal bool Blinking{get{return BlinkStart>=0;}}
        internal bool Poking{get{return PokeStart>=0;}}
        internal bool Landing{get{return LandingStart>=0;}}
        internal bool Waking{get{return WakeStart>=0;}}
        internal bool Moving{get{return Holding||Landing||Math.Abs(DragAngle)>.02;}}
        internal bool Guarding{get{return guardStart>=0;}}
        internal double GuardProgress{get{return Math.Max(0,Math.Min(1,(Clock-guardStart)/GuardDuration));}}
        internal double GuardAmount
        {
            get
            {
                double t=Clock-guardStart;
                return Guarding?ActionFeedback.Ease(t/.23)*ActionFeedback.Ease((GuardDuration-t)/.43):0;
            }
        }
        internal double KickPhase{get{return (Clock-grabStart)*3.9;}}
        internal double KickStrength{get{return Holding?(.83+.58*dragEffort)*Math.Min(1,Math.Max(0,(Clock-grabStart)/.13)):0;}}
        internal double DragBrace{get{return Holding?dragEffort:0;}}
        internal double Stagger
        {
            get
            {
                double t=Clock-LandingStart;
                return Landing&&dragLanding&&t>=0?dragSign*Math.Exp(-4.3*t)*Math.Sin(21*t):0;
            }
        }
        internal double PokeAmount{get{double t=Clock-PokeStart;if(!Poking||t<0||t>=PokeDuration)return 0;return t<.12?.60*Math.Sin(t/.12*Math.PI/2):.60*Math.Exp(-4.8*(t-.12))*Math.Cos(18*(t-.12));}}
        internal double Squash{get{double t=Clock-LandingStart;return Landing&&t>=0?.055*Math.Exp(-6*t)*Math.Sin(19*t):0;}}
        internal int PlayCount;
        private double previous=-1,dragTarget,dragVelocity,lastDragTime;
        private readonly Random random=new Random();
        internal void Update(double now,bool over,double duration,double blinkDuration)
        {
            Clock=now;double dt=previous<0?0:Math.Min(.05,Math.Max(0,now-previous));previous=now;
            double goal=over?1:0,step=dt/.18;Look+=Math.Max(-step,Math.Min(step,goal-Look));
            if(Playing)
            {
                Elapsed=Math.Max(0,now-Start);
                if(Elapsed>=duration)
                {
                    Start=-1;Elapsed=duration;Resting=false;
                    WakeStart=now;
                    ScheduleBlink(now);
                }
            }
            if(Waking&&now-WakeStart>=.24)WakeStart=-1;
            if(Poking&&now-PokeStart>=PokeDuration)PokeStart=-1;
            if(Guarding&&now-guardStart>=GuardDuration)guardStart=-1;
            if(Landing&&now-LandingStart>=.9)LandingStart=-1;
            if(Blinking&&now-BlinkStart>=blinkDuration){BlinkStart=-1;ScheduleBlink(now);}
            if(!Playing&&!Resting&&!Holding&&!Landing&&!Poking&&!Guarding&&!Waking&&!Blinking&&now>=NextBlink)BlinkStart=now;
            if(!Holding||now-lastDragTime>.10)dragTarget=0;
            if(now-lastDragTime>.09)dragEffort=Math.Max(0,dragEffort-dt*3.5);
            // Critically damped tilt; bounded steps keep long timer gaps stable.
            int steps=Math.Max(1,(int)Math.Ceiling(dt/.008));double stepTime=dt/steps;
            for(int i=0;i<steps;i++){dragVelocity+=(160*(dragTarget-DragAngle)-25*dragVelocity)*stepTime;DragAngle+=dragVelocity*stepTime;}
            DragAngle=Math.Max(-7,Math.Min(7,DragAngle));
            if(!Holding&&Math.Abs(DragAngle)<.02&&Math.Abs(dragVelocity)<.05){DragAngle=0;dragVelocity=0;}
        }
        private void ScheduleBlink(double now){NextBlink=now+4+random.NextDouble()*4;}
        private void ClearEffects(double now,bool resetPokes=true)
        {
            Clock=now;BlinkStart=PokeStart=WakeStart=LandingStart=guardStart=-1;
            Holding=dragLanding=false;DragAngle=dragTarget=dragVelocity=dragEffort=0;
            if(resetPokes){pokeCount=0;lastPoke=-100;}
            ScheduleBlink(now);
        }
        internal bool Laugh(double now){if(Playing)return false;ClearEffects(now);Resting=false;Start=now;Elapsed=0;PlayCount++;return true;}
        internal void Stop(){Start=-1;Elapsed=0;Resting=false;ClearEffects(Clock);}
        internal bool LaughFrom(double now,double offset)
        {
            if(Playing)return false;
            ClearEffects(now);Resting=false;
            offset=Math.Max(0,offset);
            Start=now-offset;Elapsed=offset;PlayCount++;
            return true;
        }
        internal void Stand(double now){if(!Resting)return;Resting=false;ClearEffects(now);WakeStart=now;}
        internal static bool InBelly(double x,double y){double dx=(x-144)/69,dy=(y-211)/68;return dx*dx+dy*dy<=1;}
        internal bool Poke(double now,double x,double y)
        {
            if(Playing||Resting||Holding||!InBelly(x,y))return false;
            if(Guarding)return true;
            if(now-lastPoke>1.45)pokeCount=0;
            lastPoke=now;
            if(++pokeCount==3){ShowGuard(now);return true;}
            ClearEffects(now,false);PokeStart=now;PokeX=x;PokeY=y;return true;
        }
        internal void ShowGuard(double now)
        {
            ClearEffects(now);
            guardStart=now;GuardSide=0;
        }
        internal void BeginDrag(double now)
        {
            Start=-1;Elapsed=0;Resting=false;ClearEffects(now);Holding=true;dragSign=1;grabStart=lastDragTime=now;
        }
        internal void Drag(double now,double dx,double dy=0)
        {
            if(!Holding)BeginDrag(now);
            double dt=Math.Max(1.0/120,now-lastDragTime);
            lastDragTime=now;dragTarget=Math.Max(-7,Math.Min(7,dx/dt*.013));Clock=now;
            double speed=Math.Sqrt(dx*dx+dy*dy)/dt;
            dragEffort=Math.Max(dragEffort,Math.Min(1,speed/950));
            if(Math.Abs(dx)>1)dragSign=Math.Sign(dx);
        }
        internal void EndDrag(double now)
        {
            if(!Holding)return;
            Holding=false;dragTarget=0;Clock=now;LandingStart=now;dragLanding=true;ScheduleBlink(now);
        }
        internal void Suspend(double now){Start=-1;Elapsed=0;Look=0;ClearEffects(now);}
    }

    internal static class Fullscreen
    {
        internal static bool Covers(Rectangle window,Rectangle screen,int style,string name)
        {
            if((style&0x00c00000)!=0||name=="Progman"||name=="WorkerW"||name=="Shell_TrayWnd"||name=="Shell_SecondaryTrayWnd")return false;
            const int tolerance=2;
            return window.Left<=screen.Left+tolerance&&window.Top<=screen.Top+tolerance&&window.Right>=screen.Right-tolerance&&window.Bottom>=screen.Bottom-tolerance;
        }
        internal static bool IsActive(IntPtr window,IntPtr pet,Rectangle screen)
        {
            if(window==IntPtr.Zero||window==pet||!Native.IsWindowVisible(window)||Native.IsIconic(window))return false;
            Native.Rect r;if(!Native.GetWindowRect(window,out r))return false;
            try{int cloaked;if(Native.DwmInt(window,14,out cloaked,4)==0&&cloaked!=0)return false;Native.Rect frame;if(Native.DwmRect(window,9,out frame,16)==0)r=frame;}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
            StringBuilder cls=new StringBuilder(256);Native.GetClassName(window,cls,cls.Capacity);
            return Covers(Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom),screen,Native.GetWindowLong(window,-16),cls.ToString());
        }
    }

    internal sealed class FullscreenGate
    {
        internal bool Hidden;
        private bool candidate;
        private double since;
        internal bool Update(bool detected,double now)
        {
            if(candidate!=detected){candidate=detected;since=now;}
            if(candidate!=Hidden&&now-since>=(candidate?.15:.25)){Hidden=candidate;return true;}return false;
        }
        internal void Reset(){Hidden=candidate=false;since=0;}
        internal void Set(bool value,double now){Hidden=candidate=value;since=now;}
    }

    internal sealed class Gesture
    {
        internal bool Pressed,Dragged;
        internal Point Origin;
        private Point lastClickPoint;
        private double lastClick=-100;
        internal void Down(Point p){Pressed=true;Dragged=false;Origin=p;}
        internal void Move(Point p){if(Pressed&&(Math.Abs(p.X-Origin.X)>5||Math.Abs(p.Y-Origin.Y)>5))Dragged=true;}
        internal bool Up(Point p,double now)
        {
            if(!Pressed)return false;Pressed=false;
            if(Dragged){lastClick=-100;return false;}
            bool twice=now-lastClick<=SystemInformation.DoubleClickTime/1000.0&&Math.Abs(p.X-lastClickPoint.X)<=SystemInformation.DoubleClickSize.Width&&Math.Abs(p.Y-lastClickPoint.Y)<=SystemInformation.DoubleClickSize.Height;
            lastClick=twice?-100:now;lastClickPoint=p;return twice;
        }
        internal void Cancel(){Pressed=false;Dragged=false;lastClick=-100;}
    }

    internal sealed class Settings
    {
        internal int Scale=85,X,Y,Volume=80;
        internal bool Position,Sound=true,OnTop=true,AutoHide=true,Steps=true,Bites=true,Mute,IdleActions=true,ActionSounds=true;
        internal static string Folder{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Program.PreviewMode?"NaiwaDesktopPreview":"NaiwaDesktopPet");}}
        internal static Settings Load()
        {
            Settings s=new Settings();try{
                string file=Path.Combine(Folder,"settings.ini");if(!File.Exists(file))return s;
                foreach(string line in File.ReadAllLines(file)){string[] p=line.Split('=');int n;if(p.Length!=2)continue;
                    if(p[0]=="scale"&&int.TryParse(p[1],out n))s.Scale=Math.Max(50,Math.Min(150,n));
                    if(p[0]=="x"&&int.TryParse(p[1],out n)){s.X=n;s.Position=true;}
                    if(p[0]=="y"&&int.TryParse(p[1],out n))s.Y=n;
                    if(p[0]=="volume"&&int.TryParse(p[1],out n))s.Volume=Math.Max(0,Math.Min(100,n));
                    if(p[0]=="step")s.Steps=p[1]!="False";
                    if(p[0]=="bite")s.Bites=p[1]!="False";
                    if(p[0]=="mute")s.Mute=p[1]=="True";
                    if(p[0]=="sound")s.Sound=p[1]=="True";
                    if(p[0]=="top")s.OnTop=p[1]!="False";
                    if(p[0]=="fullscreen")s.AutoHide=p[1]!="False";
                    if(p[0]=="idleActions")s.IdleActions=p[1]!="False";
                    if(p[0]=="actionSounds")s.ActionSounds=p[1]!="False";
                }
            }catch{}return s;
        }
        internal void Save(){try{Directory.CreateDirectory(Folder);File.WriteAllLines(Path.Combine(Folder,"settings.ini"),new string[]{"scale="+Scale,"x="+X,"y="+Y,"sound="+Sound,"top="+OnTop,"fullscreen="+AutoHide,"volume="+Volume,"step="+Steps,"bite="+Bites,"mute="+Mute,"idleActions="+IdleActions,"actionSounds="+ActionSounds});}catch{}}
    }

    internal sealed class LayeredSurface:IDisposable
    {
        private IntPtr dc,bmp,old,bits;
        private byte[] buffer;
        private int width,height;
        internal void Update(IntPtr window,Bitmap image,Point location)
        {
            if(width!=image.Width||height!=image.Height)Create(image.Width,image.Height);
            BitmapData locked=image.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
            try{Marshal.Copy(locked.Scan0,buffer,0,buffer.Length);Marshal.Copy(buffer,0,bits,buffer.Length);}finally{image.UnlockBits(locked);}
            Native.Point destination=new Native.Point(location.X,location.Y),origin=new Native.Point(0,0);Native.Size size=new Native.Size(width,height);
            Native.Blend blend=new Native.Blend{Op=0,Flags=0,Alpha=255,Format=1};
            if(!Native.UpdateLayeredWindow(window,IntPtr.Zero,ref destination,ref size,dc,ref origin,0,ref blend,2))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
        private void Create(int w,int h)
        {
            Dispose();width=w;height=h;buffer=new byte[w*h*4];dc=Native.CreateCompatibleDC(IntPtr.Zero);
            Native.BitmapInfo info=new Native.BitmapInfo{Size=40,Width=w,Height=-h,Planes=1,BitCount=32,Compression=0,SizeImage=(uint)(w*h*4)};
            bmp=Native.CreateDIBSection(dc,ref info,0,out bits,IntPtr.Zero,0);
            if(bmp==IntPtr.Zero)throw new InvalidOperationException("无法创建透明窗口");old=Native.SelectObject(dc,bmp);
        }
        internal bool Hit(int x,int y){return buffer!=null&&x>=0&&y>=0&&x<width&&y<height&&buffer[(y*width+x)*4+3]>24;}
        public void Dispose(){if(dc!=IntPtr.Zero){if(old!=IntPtr.Zero)Native.SelectObject(dc,old);if(bmp!=IntPtr.Zero)Native.DeleteObject(bmp);Native.DeleteDC(dc);}dc=bmp=old=bits=IntPtr.Zero;width=height=0;buffer=null;}
    }

    internal static class Renderer
    {
        internal static Icon CreateIcon(Bitmap image)
        {
            using(Bitmap small=new Bitmap(64,64,PixelFormat.Format32bppArgb))
            {
                using(Graphics g=Graphics.FromImage(small)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(image,new Rectangle(6,0,52,64),new Rectangle(60,40,175,225),GraphicsUnit.Pixel);}
                IntPtr h=small.GetHicon();try{using(Icon borrowed=Icon.FromHandle(h))return (Icon)borrowed.Clone();}finally{Native.DestroyIcon(h);}
            }
        }
        internal static Bitmap Render(Assets assets,Motion m,int scale,ParcelPose parcels=null,
            float ballGrip=0,bool carryingBall=false,PointF ballStart=default(PointF),IdleRoutine idleRoutine=null,
            PetReaction reaction=null,double reactionNow=0,bool carryNote=false,ActionFeedback finish=null,RigPose rig=null,
            BasketballDance dance=null)
        {
            int w=assets.Width*scale/100,h=assets.Height*scale/100;
            Bitmap canvas=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
            using(Graphics g=Graphics.FromImage(canvas))
            {
                g.Clear(Color.Transparent);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                if(finish!=null&&finish.Ending)
                {
                    double age=finish.Elapsed(reactionNow);
                    float weight=finish.Weight(reactionNow);
                    var bounds=new Rectangle(0,0,w,h);
                    Draw(g,assets.Eye(m.Look),bounds,1-weight);
                    DrawContinuous(g,assets,bounds,(ActionFeedback.LaughOffset+age)*assets.Fps,weight);
                    return canvas;
                }
                if(dance!=null&&assets.DanceFrames.Length>0)
                {
                    double progress=dance.Progress(reactionNow),beat=progress*BasketballDance.Beats;
                    float lift=(float)DanceScore.Lift(beat);
                    float shoulder=(float)DanceScore.Shoulder(beat);
                    float turn=(float)DanceScore.Bell(beat,11.9,12.55,14.6,15.5);
                    g.TranslateTransform(w*(.5f+(float)DanceScore.Step(beat)/288f),h*(.95f-lift/368f));
                    g.ScaleTransform(1-.16f*turn,1);
                    g.RotateTransform(shoulder*7.2f);
                    g.TranslateTransform(-w*.5f,-h*.95f);
                    var bounds=new Rectangle(0,0,w,h);
                    float raised=(float)DanceScore.Bell(beat,28.55,29.6,30.65,31.65);
                    Draw(g,RigFrame(assets.DanceFrames,progress),bounds,1-raised);
                    if(raised>0)DrawContinuous(g,assets,bounds,176+5*raised,raised);
                    BasketballDance.PaintBall(g,w,h,progress);
                    return canvas;
                }
                if(reaction!=null)
                {
                    float a=reaction.Amount(reactionNow);
                    reaction.Apply(g,w,h,reactionNow);
                    var bounds=new Rectangle(0,0,w,h);
                    Draw(g,assets.Eye(m.Look),bounds,1-a);
                    if(a>0)DrawContinuous(g,assets,bounds,reaction.Frame(reactionNow),a);
                    reaction.PaintProp(g,w,h,reactionNow);
                    return canvas;
                }
                if(idleRoutine!=null&&idleRoutine.Active)
                {
                    PaintIdleRoutine(g,assets,w,h,m.Look,idleRoutine);
                    return canvas;
                }
                if(rig!=null&&assets.RigPickup.Length>0)
                {
                    PaintRig(g,assets,w,h,rig);
                    return canvas;
                }
                // Transforms move the supplied artwork; no replacement body or expression is drawn.
                float peek=parcels==null?0:(float)(parcels.Lid*parcels.Turn);
                if(m.ActionTilt!=0||m.ActionSquash!=0||m.ActionLift!=0||peek>0||m.Guarding||
                    (m.Sprite==null&&(m.Moving||m.RunAmount>0)))
                {
                    float px=w*.5f,py=h*(m.Holding?.56f:.9565f),s=(float)m.Squash,angle=(float)m.DragAngle,bob=0f;
                    bool realRun=m.RunAmount>0&&assets.Run!=null&&assets.Run.Length>0;
                    if(m.RunAmount>0)
                    {
                        double wave=Math.Sin(m.RunPhase*Math.PI*2);
                        if(realRun){angle=0; s=0; bob=(float)(Math.Abs(wave)*h*.02*m.RunAmount);}
                        else
                        {
                            angle=(float)((m.RunDir*4.5+wave*6.5)*m.RunAmount);
                            s=(float)(Math.Abs(wave)*.09*m.RunAmount);
                            bob=(float)(Math.Abs(wave)*h*.06*m.RunAmount);
                        }
                    }
                    float stagger=(float)m.Stagger,guard=(float)m.GuardAmount;
                    angle+=m.ActionTilt-1.8f*peek+stagger*8+(float)(m.GuardSide*4-1)*guard;
                    s+=m.ActionSquash+.028f*peek+.024f*guard;
                    bob+=(m.ActionLift+(float)Math.Min(1,m.KickStrength)*.035f)*h;
                    g.TranslateTransform(px+stagger*w*.041f,py-bob-(m.Holding?4f*scale/100:0));g.RotateTransform(angle);
                    g.ScaleTransform(m.Holding?1.008f:1+s,m.Holding?1.018f-(float)m.DragBrace*.045f:1-s);g.TranslateTransform(-px,-py);
                }
                Rectangle rect=new Rectangle(0,0,w,h);
                if((parcels!=null&&parcels.Turn>0)||(ballGrip>0&&!carryingBall))
                {
                    float turn=parcels!=null?(float)parcels.Turn:Math.Min(1,ballGrip*1.5f);
                    int squeeze=(int)Math.Round(Math.Sin(turn*Math.PI)*w*.035);
                    Rectangle turning=Rectangle.Inflate(rect,-squeeze,0);
                    if(turn<1)Draw(g,assets.Eye(m.Look),turning,1-turn);
                    Bitmap front=assets.Frame(Math.Min(336,assets.Count-1));
                    Draw(g,front,turning,turn);
                    GraphicsState state=g.Save();
                    g.ScaleTransform(w/288f,h/368f);
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    if(parcels!=null)parcels.Paint(g);
                    else BallPlay.Paint(g,ballStart.X+(117-ballStart.X)*ballGrip,
                        ballStart.Y+(179-ballStart.Y)*ballGrip,15,Math.Min(1,ballGrip*5));
                    // Redraw the fingers at the bottom so they overlap the box handles.
                    using(var hands=new GraphicsPath())
                    {
                        hands.AddPolygon(new[]{new Point(89,184),new Point(103,188),new Point(123,188),
                            new Point(143,180),new Point(147,193),new Point(130,206),new Point(95,207)});
                        g.SetClip(hands,CombineMode.Intersect);
                        int inset=(int)Math.Round(squeeze*288f/w);
                        Draw(g,front,new Rectangle(inset,0,288-2*inset,368),turn);
                    }
                    g.Restore(state);
                    state=g.Save();
                    g.ScaleTransform(w/288f,h/368f);
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    if(parcels!=null)parcels.PaintCount(g);
                    g.Restore(state);
                }
                else if(m.Sprite!=null)
                {
                    float mix=m.NextSprite==null?0:m.SpriteMix;
                    if(m.SpriteMirror)
                    {
                        DrawMirrored(g,m.Sprite,rect,1-mix);
                        if(mix>0)DrawMirrored(g,m.NextSprite,rect,mix);
                    }
                    else
                    {
                        Draw(g,m.Sprite,rect,1-mix);
                        if(mix>0)Draw(g,m.NextSprite,rect,mix);
                    }
                }
                else if(m.FeedLaugh>=0)
                {
                    if(m.FeedLaughOpacity<1)Draw(g,assets.Eye(m.Look),rect,1);
                    Draw(g,assets.Frame((int)(m.FeedLaugh*assets.Fps)),rect,(float)m.FeedLaughOpacity);
                }
                else if(m.Resting)Draw(g,assets.Frame(assets.Count-1),rect,1);
                else if(m.Waking){float t=(float)ActionFeedback.Ease((m.Clock-m.WakeStart)/.24);Draw(g,assets.Frame(assets.Count-1),rect,1-t);Draw(g,assets.Eye(m.Look),rect,t);}
                else if(!m.Playing)
                {
                    Bitmap idle=m.Blinking?assets.Blink(m.Look,(int)((m.Clock-m.BlinkStart)*assets.BlinkFps)):assets.Eye(m.Look);
                    if(m.AskPose&&assets.AskArm!=null)DrawPointing(g,assets,rect,m.AskMirror,m.AskAngle);
                    else if(m.AskPose&&assets.Ask!=null){if(m.AskMirror)DrawMirrored(g,assets.Ask,rect);else Draw(g,assets.Ask,rect,1);}
                    else if(m.Guarding)
                    {
                        float guard=(float)m.GuardAmount;
                        if(assets.RigGuard.Length>0)Draw(g,RigFrame(assets.RigGuard,m.GuardProgress),rect,1);
                        else
                        {
                            if(guard<1)Draw(g,idle,rect,1-guard);
                            if(guard>0)Draw(g,assets.Frame(12),rect,guard);
                        }
                    }
                    else if(m.Holding&&m.KickStrength>0)
                    {
                        Bitmap body=m.DragBrace>.58?assets.Frame(12):idle;
                        using(Bitmap kicked=WarpRun(body,m.KickPhase,m.KickStrength))Draw(g,kicked,rect,1);
                    }
                    else if(m.Poking)using(Bitmap poke=WarpBelly(idle,m.PokeX,m.PokeY,m.PokeAmount))Draw(g,poke,rect,1);
                    else if(m.RunAmount>0&&assets.Run!=null&&assets.Run.Length>0)
                    {
                        int frameIndex=(int)(m.RunPhase*assets.Run.Length)%assets.Run.Length;
                        if(frameIndex<0)frameIndex=0;
                        Bitmap runFrame=assets.Run[frameIndex];
                        if(m.RunDir<0)DrawMirrored(g,runFrame,rect);else Draw(g,runFrame,rect,1);
                    }
                    else if(m.RunAmount>0)using(Bitmap run=WarpRun(idle,m.RunPhase))Draw(g,run,rect,1);
                    else Draw(g,idle,rect,1);
                }
                else if(m.Elapsed<.10){Draw(g,assets.Eye(m.Look),rect,1);Draw(g,assets.Frame((int)(m.Elapsed*assets.Fps)),rect,(float)(m.Elapsed/.10));}
                else Draw(g,assets.Frame((int)(m.Elapsed*assets.Fps)),rect,1);
                if(carryingBall)
                {
                    float x=117/288f+((m.SpriteMirror?.30f:.70f)-117/288f)*ballGrip;
                    BallPlay.Paint(g,w*x,h*(179/368f+.034f*ballGrip),w*15/288f,1);
                }
                if(carryNote)PetReaction.PaintNote(g,w*(m.SpriteMirror?.23f:.65f),h*.43f,w*.13f,255);
            }return canvas;
        }

        private static Bitmap RigFrame(Bitmap[] bank,double progress)
        {
            return bank[Math.Max(0,Math.Min(bank.Length-1,(int)Math.Round(progress*(bank.Length-1))))];
        }

        private static void PaintRig(Graphics g,Assets assets,int w,int h,RigPose rig)
        {
            g.TranslateTransform(w/2f,0);
            g.ScaleTransform(rig.Width*(rig.Mirror?-1:1),1);
            g.TranslateTransform(-w/2f,0);
            Bitmap sprite=RigFrame(rig.Walking&&assets.RigCarry.Length>0?assets.RigCarry:assets.RigPickup,rig.Progress);
            g.ScaleTransform(w/288f,h/368f);
            var bounds=new Rectangle(0,0,288,368);
            Draw(g,sprite,bounds,1);
            if(rig.BallOpacity<=0)return;
            BallPlay.Paint(g,rig.Ball.X,rig.Ball.Y,15,rig.BallOpacity);
            using(var fingers=new GraphicsPath())
            {
                fingers.AddEllipse(rig.Ball.X+4,rig.Ball.Y+6,12,10);
                g.SetClip(fingers);
                Draw(g,sprite,bounds,rig.BallOpacity);
            }
        }

        private static void PaintIdleRoutine(Graphics g,Assets assets,int w,int h,double look,IdleRoutine routine)
        {
            bool stretch=routine.Phase==IdleRoutine.Action.Stretch;
            bool yawn=routine.Phase==IdleRoutine.Action.Yawn;
            bool doze=routine.Phase==IdleRoutine.Action.Doze;
            bool wake=routine.Phase==IdleRoutine.Action.Wake;
            float amount=(float)routine.Amount;
            float breath=doze?(float)(Math.Sin(routine.Age*3)*.013*amount):0;
            float headNod=doze?(float)(Math.Sin(Math.PI*PulseNod(routine.Age))*11):0;
            float startle=wake?(float)(Math.Sin(Math.PI*Math.Min(1,routine.Age/.30))*.043):0;
            float shape=(stretch?.055f:yawn?.025f:-.055f)*amount+breath+startle;
            float angle=(stretch?-2:yawn?1.5f:5)*amount+breath*80+headNod;
            if(wake)angle-=startle*85;
            var rect=new Rectangle(0,0,w,h);
            GraphicsState state=g.Save();
            g.TranslateTransform(w*.5f,h*.95f-startle*h*.65f);
            g.RotateTransform(angle);g.ScaleTransform(1-shape*.4f,1+shape);
            g.TranslateTransform(-w*.5f,-h*.95f);
            if(amount<1)Draw(g,assets.Eye(look),rect,1-amount);
            if(amount>0)
            {
                if(stretch)DrawContinuous(g,assets,rect,177+5*Math.Sin(routine.Age*2.1),amount);
                else if(yawn)DrawContinuous(g,assets,rect,17+11*ActionFeedback.Ease(routine.Age/.8),amount);
                else Draw(g,assets.Blink(look,assets.BlinkCount/2),rect,amount);
            }
            g.Restore(state);

            if(doze)
            {
                using(var font=new Font("Segoe UI",w*.085f,FontStyle.Bold,GraphicsUnit.Pixel))
                {
                    for(int i=0;i<3;i++)
                    {
                        double t=(routine.Age*.58+i/3d)%1;
                        int alpha=(int)(210*Math.Sin(t*Math.PI)*amount);
                        using(var ink=new SolidBrush(Color.FromArgb(alpha,50,113,126)))
                            g.DrawString("z",font,ink,w*(.64f+.18f*(float)t),h*(.15f-.12f*(float)t));
                    }
                }
            }
            else if(wake&&startle>0)
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var cue=new Pen(Color.FromArgb((int)(215*startle/.043f),226,143,32),Math.Max(1,w*.009f)))
                {
                    cue.StartCap=cue.EndCap=LineCap.Round;
                    g.DrawLine(cue,w*.63f,h*.12f,w*.68f,h*.08f);
                    g.DrawLine(cue,w*.66f,h*.15f,w*.73f,h*.14f);
                }
            }
        }

        private static double PulseNod(double age){return Math.Max(0,Math.Min(1,(age-1.25)/.62));}
        internal static Bitmap WarpBelly(Bitmap original,double cx,double cy,double amount)
        {
            int w=original.Width,h=original.Height;byte[] source=new byte[w*h*4];
            BitmapData locked=original.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
            try{Marshal.Copy(locked.Scan0,source,0,source.Length);}finally{original.UnlockBits(locked);}
            byte[] result=(byte[])source.Clone();
            const double radiusX=96,radiusY=72;
            int left=Math.Max(0,(int)(cx-radiusX)),right=Math.Min(w-2,(int)(cx+radiusX)),top=Math.Max(105,(int)(cy-radiusY)),bottom=Math.Min(Math.Min(300,h-2),(int)(cy+radiusY));
            for(int y=top;y<=bottom;y++)for(int x=left;x<=right;x++)
            {
                double dx=x-cx,dy=y-cy,r=dx*dx/(radiusX*radiusX)+dy*dy/(radiusY*radiusY);if(r>=1)continue;
                // Include the belly outline, fading out before the face and feet.
                double neck=Math.Min(1,(y-105)/30.0),legs=Math.Min(1,(300-y)/20.0);
                double fade=neck*neck*(3-2*neck)*legs*legs*(3-2*legs);
                double fall=(1-r)*(1-r)*amount*fade;
                double sx=Math.Max(0,Math.Min(w-1.001,x+dx*fall)),sy=Math.Max(0,Math.Min(h-1.001,y+dy*fall*.6));
                int ix=Math.Max(0,Math.Min(w-2,(int)sx)),iy=Math.Max(0,Math.Min(h-2,(int)sy));double fx=sx-ix,fy=sy-iy;
                int dest=(y*w+x)*4,a=(iy*w+ix)*4,b=a+4,c=a+w*4,d=c+4;
                for(int channel=0;channel<4;channel++)result[dest+channel]=(byte)Math.Max(0,Math.Min(255,(source[a+channel]*(1-fx)+source[b+channel]*fx)*(1-fy)+(source[c+channel]*(1-fx)+source[d+channel]*fx)*fy));
            }
            Bitmap warped=new Bitmap(w,h,PixelFormat.Format32bppPArgb);locked=warped.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
            try{Marshal.Copy(result,0,locked.Scan0,result.Length);}finally{warped.UnlockBits(locked);}return warped;
        }

        // 左右腿各走一个椭圆步态：横向摆 + 抬起，做出迈步/跑步的错觉
        internal static Bitmap WarpRun(Bitmap original,double phase,double strength=1)
        {
            int w=original.Width,h=original.Height;
            byte[] source=new byte[w*h*4];
            BitmapData locked=original.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
            try{Marshal.Copy(locked.Scan0,source,0,source.Length);}finally{original.UnlockBits(locked);}
            byte[] result=(byte[])source.Clone();
            int top=(int)(h*.58);double center=w*.5;
            double angle=phase*Math.PI*2;
            for(int y=top;y<h;y++)
            {
                double fade=Math.Min(1.0,(y-top)/(h*.18));
                for(int x=0;x<w;x++)
                {
                    double ramp=Math.Max(-1.0,Math.Min(1.0,(x-center)/center));
                    double legPhase=angle+(x<center?0:Math.PI);
                    double sway=Math.Sin(legPhase)*w*.045*fade*strength;
                    double lift=Math.Max(0,Math.Cos(legPhase))*h*.045*fade*strength;
                    double sx=x+sway*ramp;
                    double sy=y+lift;
                    int sxi=(int)Math.Max(0,Math.Min(w-1.001,sx));double fx=sx-sxi;
                    int syi=(int)Math.Max(0,Math.Min(h-1.001,sy));double fy=sy-syi;
                    int dest=(y*w+x)*4;
                    int i00=(syi*w+sxi)*4,i10=i00+4,i01=i00+w*4,i11=i01+4;
                    for(int channel=0;channel<4;channel++)
                    {
                        double topPart=source[i00+channel]*(1-fx)+source[i10+channel]*fx;
                        double bottomPart=source[i01+channel]*(1-fx)+source[i11+channel]*fx;
                        result[dest+channel]=(byte)Math.Max(0,Math.Min(255,topPart*(1-fy)+bottomPart*fy));
                    }
                }
            }
            Bitmap warped=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
            locked=warped.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
            try{Marshal.Copy(result,0,locked.Scan0,result.Length);}finally{warped.UnlockBits(locked);}return warped;
        }

        private static void DrawPointing(Graphics g,Assets assets,Rectangle rect,bool mirror,float angle)
        {
            if(mirror)Draw(g,assets.Eye(0),rect,1);else DrawMirrored(g,assets.Eye(0),rect);
            GraphicsState state=g.Save();
            if(mirror){g.TranslateTransform(rect.Width,0);g.ScaleTransform(-1,1);}
            PointF joint=FeedPointing.Pivot(rect.Size,false);
            g.TranslateTransform(joint.X,joint.Y);
            g.RotateTransform(angle);
            g.TranslateTransform(-joint.X,-joint.Y);
            Draw(g,assets.AskArm,rect,1);
            g.Restore(state);
        }

        private static void DrawContinuous(Graphics g,Assets assets,Rectangle bounds,double frame,float opacity)
        {
            int first=(int)frame;
            float fraction=(float)(frame-first);
            Draw(g,assets.Frame(first),bounds,opacity*(1-fraction));
            if(fraction>0)Draw(g,assets.Frame(first+1),bounds,opacity*fraction);
        }

        private static void DrawMirrored(Graphics g,Bitmap b,Rectangle rect,float opacity=1)
        {
            GraphicsState state=g.Save();
            g.TranslateTransform(rect.X+rect.Width,rect.Y);
            g.ScaleTransform(-1,1);
            Draw(g,b,new Rectangle(0,0,rect.Width,rect.Height),opacity);
            g.Restore(state);
        }
        private static void Draw(Graphics g,Bitmap b,Rectangle rect,float alpha)
        {
            if(alpha<=0)return;
            using(ImageAttributes a=new ImageAttributes())
            {
                a.SetWrapMode(WrapMode.TileFlipXY);if(alpha<1){ColorMatrix c=new ColorMatrix();c.Matrix33=alpha;a.SetColorMatrix(c);}
                g.DrawImage(b,rect,0,0,b.Width,b.Height,GraphicsUnit.Pixel,a);
            }
        }
    }


    internal static class Feeder
    {
        [ComImport,Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IShellItem{ }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
        private static extern void SHCreateItemFromParsingName(string path,IntPtr bind,[MarshalAs(UnmanagedType.LPStruct)]Guid riid,[MarshalAs(UnmanagedType.Interface)]out IShellItem item);
        [ComImport,Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IFileOperation
        {
            [PreserveSig] int Advise(IntPtr sink,out uint cookie);
            [PreserveSig] int Unadvise(uint cookie);
            [PreserveSig] int SetOperationFlags(uint flags);
            [PreserveSig] int SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string message);
            [PreserveSig] int SetProgressDialog(IntPtr dialog);
            [PreserveSig] int SetProperties(IntPtr properties);
            [PreserveSig] int SetOwnerWindow(IntPtr window);
            [PreserveSig] int ApplyPropertiesToItem(IShellItem item);
            [PreserveSig] int ApplyPropertiesToItems(IntPtr items);
            [PreserveSig] int RenameItem(IShellItem item,[MarshalAs(UnmanagedType.LPWStr)] string name,IntPtr progress);
            [PreserveSig] int RenameItems(IntPtr items,[MarshalAs(UnmanagedType.LPWStr)] string name);
            [PreserveSig] int MoveItem(IShellItem item,IShellItem folder,[MarshalAs(UnmanagedType.LPWStr)] string name,IntPtr progress);
            [PreserveSig] int MoveItems(IntPtr items,IShellItem folder);
            [PreserveSig] int CopyItem(IShellItem item,IShellItem folder,[MarshalAs(UnmanagedType.LPWStr)] string name,IntPtr progress);
            [PreserveSig] int CopyItems(IntPtr items,IShellItem folder);
            [PreserveSig] int DeleteItem(IShellItem item,IntPtr progress);
            [PreserveSig] int DeleteItems(IntPtr items);
            [PreserveSig] int NewItem(IShellItem folder,uint attributes,[MarshalAs(UnmanagedType.LPWStr)] string name,[MarshalAs(UnmanagedType.LPWStr)] string template,IntPtr progress);
            [PreserveSig] int PerformOperations();
            [PreserveSig] int GetAnyOperationsAborted(out bool aborted);
        }
        [ComImport,Guid("3ad05575-8857-4850-9277-11b85bdb8e09"),ClassInterface(ClassInterfaceType.None)]
        private class FileOperation{ }

        internal static string PocketDir
        {
            get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NaiwaDesktopPet","pocket");}
        }

        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        private static extern bool MoveFileEx(string source,string target,uint flags);

        internal static bool TryMove(string from,string to){return MoveFileEx(from,to,0);}

        internal static bool ContainsPath(string path,string folder)
        {
            if(string.IsNullOrEmpty(folder))return false;
            folder=folder.TrimEnd('\\');
            return path.Equals(folder,StringComparison.OrdinalIgnoreCase)||
                   path.StartsWith(folder+"\\",StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsProtectedLocation(string path)
        {
            try
            {
                path=Path.GetFullPath(path).TrimEnd('\\');
                string root=Path.GetPathRoot(path+"\\");
                if(string.IsNullOrEmpty(root)||root.StartsWith(@"\\")||ContainsPath(root.TrimEnd('\\'),path)||
                   path.IndexOf(':',2)>=0||ContainsPath(path,Path.Combine(root,"$Recycle.Bin"))||
                   ContainsPath(path,Path.Combine(root,"System Volume Information")))return true;
                foreach(Environment.SpecialFolder folder in new[]{Environment.SpecialFolder.Windows,
                    Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,
                    Environment.SpecialFolder.CommonApplicationData,Environment.SpecialFolder.ApplicationData,
                    Environment.SpecialFolder.LocalApplicationData})
                    if(ContainsPath(path,Environment.GetFolderPath(folder)))return true;
                foreach(Environment.SpecialFolder folder in new[]{Environment.SpecialFolder.UserProfile,
                    Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory,
                    Environment.SpecialFolder.MyDocuments})
                    if(ContainsPath(Environment.GetFolderPath(folder),path))return true;
                string app=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
                return ContainsPath(path,app)||ContainsPath(app,path);
            }
            catch(ArgumentException){return true;}
            catch(IOException){return true;}
            catch(NotSupportedException){return true;}
        }

        internal static bool IsProtected(string path)
        {
            try
            {
                if(IsProtectedLocation(path))return true;
                FileAttributes attributes=File.GetAttributes(path);
                if((attributes&FileAttributes.System)!=0)return true;
                if((attributes&FileAttributes.Directory)!=0)return (attributes&FileAttributes.ReparsePoint)!=0;
                return (attributes&FileAttributes.ReadOnly)!=0;
            }
            catch(IOException){return true;}
            catch(UnauthorizedAccessException){return true;}
            catch(ArgumentException){return true;}
            catch(NotSupportedException){return true;}
        }

        internal static List<FeedEntry> Feed(IList<string> paths,string pocketDir,Action<FeedEntry> report,FeedIdentity identity=null)
        {
            var rows=new List<FeedEntry>();
            var covered=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            var targets=new HashSet<string>(paths,StringComparer.OrdinalIgnoreCase);
            foreach(string path in paths)
            {
                string parent=null;
                foreach(string other in paths)
                    if(!path.Equals(other,StringComparison.OrdinalIgnoreCase)&&ContainsPath(path,other)&&
                       Directory.Exists(other)&&(parent==null||other.Length<parent.Length))parent=other;
                if(parent!=null)covered[path]=parent;
            }
            var done=new Dictionary<string,FeedEntry>(StringComparer.OrdinalIgnoreCase);
            var blockedFolders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(KeyValuePair<string,string> nested in covered)
                if(IsProtected(nested.Key)||(identity!=null&&!identity.Matches(nested.Key)))blockedFolders.Add(nested.Value);
            Action<FeedEntry> add=delegate(FeedEntry row){rows.Add(row);done[row.Original]=row;report(row);};
            foreach(string path in paths)
            {
                if(covered.ContainsKey(path)||!targets.Remove(path))continue;
                add(blockedFolders.Contains(path)?
                    new FeedEntry(path,FeedStatus.Kept,"","文件夹内有已变化、无法核对或受保护的选中项目"):
                    FeedOne(path,pocketDir,identity));
            }
            foreach(string path in paths)
            {
                string parent;
                if(!covered.TryGetValue(path,out parent)||done.ContainsKey(path))continue;
                FeedEntry folder=done[parent];
                bool moved=folder.Status==FeedStatus.Recycled||folder.Status==FeedStatus.Pocket;
                add(new FeedEntry(path,moved?FeedStatus.Included:folder.Status,"",
                    folder.Destination+"，随上级文件夹处理："+parent));
            }
            return rows;
        }

        private static FeedEntry FeedOne(string path,string pocketDir,FeedIdentity identity)
        {
            if(!File.Exists(path)&&!Directory.Exists(path))
                return new FeedEntry(path,FeedStatus.Unknown,"","操作前未找到或无法访问原项目");
            if(IsProtected(path))
                return new FeedEntry(path,FeedStatus.Kept,"","受保护、只读或无法访问");
            if(identity!=null&&!identity.Matches(path))
                return new FeedEntry(path,FeedStatus.Kept,"","项目已变化或无法核对，请重新选择");
            if(Recycle(path))return new FeedEntry(path,FeedStatus.Recycled,"","Windows 已确认移动");
            if(!File.Exists(path)&&!Directory.Exists(path))
                return new FeedEntry(path,FeedStatus.Unknown,"","原路径已消失，Windows 未确认进入回收站");
            string stored;
            if(identity!=null&&!identity.Matches(path))
                return new FeedEntry(path,FeedStatus.Kept,"","项目已变化或无法核对，请重新选择");
            if(!IsProtected(path)&&Pocket(path,pocketDir,out stored))
                return new FeedEntry(path,FeedStatus.Pocket,stored,"可还原到原位置");
            return File.Exists(path)||Directory.Exists(path)?
                new FeedEntry(path,FeedStatus.Kept,"","未能移动，可能被占用、权限不足或口袋不在同一卷"):
                new FeedEntry(path,FeedStatus.Unknown,"","无法核对文件位置");
        }

        private static bool Recycle(string path)
        {
            IFileOperation operation=null;
            IntPtr sink=IntPtr.Zero;
            try
            {
                operation=(IFileOperation)new FileOperation();
                const uint flags=0x00080000|0x20000000|0x4000|0x0040|0x0010|0x0004|0x0400;
                if(operation.SetOperationFlags(flags)!=0)return false;
                sink=Marshal.GetComInterfaceForObject(new RecycleGuard(),typeof(IRecycleProgress));
                Guid iid=typeof(IShellItem).GUID;
                IShellItem item;SHCreateItemFromParsingName(path,IntPtr.Zero,iid,out item);
                try{if(operation.DeleteItem(item,sink)!=0)return false;}
                finally{Marshal.ReleaseComObject(item);}
                int code=operation.PerformOperations();bool aborted;
                if(operation.GetAnyOperationsAborted(out aborted)!=0||code!=0||aborted)return false;
                return !File.Exists(path)&&!Directory.Exists(path);
            }
            catch(COMException){return false;}
            catch(UnauthorizedAccessException){return false;}
            finally
            {
                if(operation!=null)Marshal.ReleaseComObject(operation);
                if(sink!=IntPtr.Zero)Marshal.Release(sink);
            }
        }

        private static bool Pocket(string path,string pocketDir,out string stored)
        {
            stored="";
            string batch=Path.Combine(pocketDir,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8));
            try
            {
                string contents=Path.Combine(batch,"contents");
                Directory.CreateDirectory(contents);
                string target=Path.Combine(contents,Path.GetFileName(path));
                string manifest=Path.Combine(batch,"manifest.txt");
                File.WriteAllLines(manifest,new[]{path,target},Encoding.UTF8);
                // An atomic move on the same volume. Never copy-and-delete across volumes.
                if(TryMove(path,target)){stored=target;return true;}
                try
                {
                    File.Delete(manifest);
                    Directory.Delete(contents);
                    Directory.Delete(batch);
                }
                catch(IOException){}
                return false;
            }
            catch(IOException){return false;}
            catch(UnauthorizedAccessException){return false;}
        }
    }

    internal sealed class PetWindow:Form
    {
        private readonly Assets assets;
        private readonly bool testing;
        private readonly Settings settings;
        internal readonly Motion Motion=new Motion();
        private readonly Gesture gesture=new Gesture();
        private readonly Stopwatch watch=Stopwatch.StartNew();
        private readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
        private readonly LayeredSurface surface=new LayeredSurface();
        private readonly SoundPlayer sound;
        private readonly Icon petIcon;
        private readonly ContextMenuStrip menu;
        private readonly NotifyIcon tray;
        private ToolStripMenuItem soundItem,topItem,stopItem,fullscreenItem;
        private Point dragWindow,lastDragPointer;
        private readonly FullscreenGate fullscreenGate=new FullscreenGate();
        private readonly List<string> pending=new List<string>();
        private string bubble="";
        private enum Flow { None,RunIn,Arrive,Ask,Decline,Eat,Waiting,Laugh,Failure,RunBack,RunOut,RunPark }
        private Flow flow=Flow.None;
        private double flowStart,flowHiddenAt;
        private Point flowFrom,flowTo;
        private Rectangle stage;
        private Bitmap foodIcon;
        private bool droppedHere,armed,folderConfirmation,chewed,swallowed;
        private bool demoActive,patPlayed;
        private FileSnack demoSnack;
        private DemoTarget demoTarget;
        private int lastStep=-1;
        private double ride,foodFlight=-1;
        private volatile FeedResult deletion;
        private readonly FeedAudio feedAudio;
        private const double LaughStart=.36,LaughDuration=3.45;
        private enum FeedResult { Pending,Recycled,Pocket,Failed,Partial }
        private readonly FeedHistory history;
        private RecentFeedWindow recentFeed;
        private QuickFileSearch searchWindow;
        private readonly WorkFolder workFolder=new WorkFolder(Settings.Folder);
        private readonly ParcelPose parcels=new ParcelPose();
        private int searchSelection,relaySelection;
        private ParcelPose parcelDemo;
        private readonly IdleRoutine idleRoutine=new IdleRoutine();
        private readonly ActionFeedback feedback=new ActionFeedback();
        private BasketballDance dance;
        private DanceOptions danceOptions;
        private readonly DanceAudio danceAudio=new DanceAudio();
        private bool feedEnding,parcelInterrupted,releaseBoxes,closeLid;
        private bool handDemo;
        private double demoDragStart=-1;
        private PetReaction reaction;
        private Point? strollHome;
        private Point strollGoal,peekPointer;
        private double strollStarted,strollLeg,hoverSince=-1,nextPeek,nextNoteCheck;
        private bool forceSlip;
        private DeskNotes notes;
        private DeskNote deliveredNote;
        private Form readNote;
        private BallPlay ballPlay;
        private BallWindow ballWindow;
        private RigPose ballRig;
        private float ballGrip;
        private bool carryingBall;
        private PointF ballStart;
        private double parcelDemoStart;
        private WorkFolderWindow workFolderWindow;
        private int movedCount,failedCount;
        private bool historyWriteFailed,waitNotice;
        private FeedInbox inbox;
        private string activeQueueEntry;
        private FeedIdentity activeIdentity;
        private bool fileOperationRunning,closeAfterWork,exiting,workerParked;
        private bool queuePaused;
        private int processingCount;
        private ToolStripMenuItem processingItem,hideProcessingItem,resumeQueueItem,cancelExitItem,showFileItem;
        private double nextInboxPoll,firstBatchAt;
        private int lastQueueCount;
        private ReviewFeedWindow review;
        private bool selectionReviewed;
        private string testPocket;
        private Point standSpot;
        private Point feedTarget,questionBody;
        private PointF previewCenter;
        private PointF foodOrigin;
        private Rectangle flightBounds;
        private bool flightExpanded;
        private bool DesktopTarget;
        private bool askMode;
        private int askLift,askLeft,askRight;
        private RectangleF askYes,askNo;
        private double nextFullscreenCheck;
        private string lastVisual="";
        private bool disposing,menuOpen,ready;
        internal bool HiddenForFullscreen{get;private set;}
        internal int ScalePercent{get{return settings.Scale;}}
        internal bool SoundEnabled{get{return settings.Sound;}}
        private double? testTime;
        private double Now{get{return testTime??watch.Elapsed.TotalSeconds;}}

        internal PetWindow(Assets a,bool test)
        {
            assets=a;testing=test;settings=testing?new Settings():Settings.Load();
            history=new FeedHistory(Settings.Folder,Feeder.PocketDir);
            if(!testing&&!assets.IsPreview)inbox=new FeedInbox(Settings.Folder);
            Text=Native.Title;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.StandardClick|ControlStyles.StandardDoubleClick,true);
            ClientSize=SizeFor(settings.Scale);TopMost=settings.OnTop;Cursor=Cursors.Hand;
            if(settings.Position)Location=new Point(settings.X,settings.Y);else Home();
            KeepVisible();
            petIcon=Renderer.CreateIcon(assets.Eye(0));
            Icon=petIcon;
            if(!assets.IsPreview&&File.Exists(assets.AudioPath)){sound=new SoundPlayer(assets.AudioPath);sound.Load();}
            feedAudio=new FeedAudio(AppDomain.CurrentDomain.BaseDirectory);
            menu=BuildMenu();
            if(!testing){tray=new NotifyIcon{Icon=petIcon,Text=assets.IsPreview?"纸盒邮差 · 文件点心":"奶蛙 · 戳肚子 / 双击笑 / 拖动",ContextMenuStrip=menu,Visible=true};tray.DoubleClick+=delegate{ReturnHome();};}
            timer.Interval=16;timer.Tick+=delegate{Tick();};
            Shown+=delegate{ready=true;Native.DragAcceptFiles(Handle,!assets.IsPreview);RenderNow(true);
                if(!testing){CheckFullscreen(true);timer.Start();}};
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams{get{CreateParams p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x08000000;p.ClassStyle|=8;return p;}}
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==Native.CopyDataMessage)
            {
                Native.CopyData data=(Native.CopyData)Marshal.PtrToStructure(m.LParam,typeof(Native.CopyData));
                string text=data.Length>=2&&data.Length<=131072&&data.Length%2==0&&data.Text!=IntPtr.Zero
                    ?Marshal.PtrToStringUni(data.Text,data.Length/2).TrimEnd('\0'):"";
                if(!string.IsNullOrEmpty(text))
                {
                    string[] parts=text.Split('|');int cx,cy;
                    if(parts.Length>=3&&int.TryParse(parts[1],out cx)&&int.TryParse(parts[2],out cy))BeginFeed(parts[0],cx,cy);
                }
                m.Result=(IntPtr)1;return;
            }
            if(m.Msg==0x233){OnDrop(m.WParam);return;}
            if(m.Msg==Native.Wake){ReturnHome();return;}
            if(m.Msg==Native.Status){m.Result=(IntPtr)(HiddenForFullscreen?4:Motion.Resting?3:Motion.Playing?2:Motion.Look>.5?1:0);return;}
            if(m.Msg==0x21){m.Result=(IntPtr)(flow==Flow.Ask?1:3);return;}
            if(m.Msg==0x84 && ready && !gesture.Pressed)
            {
                long value=m.LParam.ToInt64();Point p=PointToClient(new Point((short)(value&0xffff),(short)((value>>16)&0xffff)));
                m.Result=surface.Hit(p.X,p.Y)?(IntPtr)1:new IntPtr(-1);return;
            }
            base.WndProc(ref m);
            if(m.Msg==0x7e && ready&&flow==Flow.None){StopExtras();CloseBallPlay();KeepVisible();RenderNow(true);Save();}
        }
        private ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip result=new ContextMenuStrip{Font=new Font("Microsoft YaHei UI",10f),ShowImageMargin=false};
            result.Items.Add(new ToolStripMenuItem(assets.IsPreview?"纸盒邮差 · 桌面试玩":"奶蛙 · 原版陪伴") {Enabled=false});result.Items.Add(new ToolStripSeparator());
            var snacks=new ToolStripMenuItem("文件点心 · 试玩"){Name="fileSnacks"};
            foreach(FileSnack snack in FileSnack.Menu)
                snacks.DropDownItems.Add(snack.Label,null,delegate{StartDemo(true,snack);});
            result.Items.Add(snacks);
            result.Items.Add("捧腹大笑（双击）",null,delegate{Laugh();});
            stopItem=new ToolStripMenuItem("停止大笑 / 站起来",null,delegate{if(Motion.Resting){Motion.Stand(Now);RenderNow(true);}else StopLaugh();});result.Items.Add(stopItem);
            soundItem=new ToolStripMenuItem("原版笑声",null,delegate{SetSound(!settings.Sound);}){Available=!assets.IsPreview};result.Items.Add(soundItem);
            ToolStripMenuItem audio=new ToolStripMenuItem("声音设置"){Available=!assets.IsPreview};
            ToolStripMenuItem mute=new ToolStripMenuItem("静音"){CheckOnClick=true,Checked=settings.Mute};
            mute.CheckedChanged+=delegate{settings.Mute=mute.Checked;feedAudio.Stop();if(settings.Mute)danceAudio.Dispose();Save();};
            audio.DropDownItems.Add(mute);
            ToolStripMenuItem steps=new ToolStripMenuItem("脚步声"){CheckOnClick=true,Checked=settings.Steps};
            steps.CheckedChanged+=delegate{settings.Steps=steps.Checked;feedAudio.Stop();Save();};
            audio.DropDownItems.Add(steps);
            ToolStripMenuItem bites=new ToolStripMenuItem("吞咽和取消提示"){CheckOnClick=true,Checked=settings.Bites};
            bites.CheckedChanged+=delegate{settings.Bites=bites.Checked;feedAudio.Stop();Save();};
            audio.DropDownItems.Add(bites);
            var actionSounds=new ToolStripMenuItem("动作音效"){CheckOnClick=true,Checked=settings.ActionSounds};
            actionSounds.CheckedChanged+=delegate{settings.ActionSounds=actionSounds.Checked;feedAudio.Stop();Save();};
            audio.DropDownItems.Add(actionSounds);
            TrackBar volume=new TrackBar{Minimum=0,Maximum=100,TickFrequency=20,Value=settings.Volume,
                Width=175,Height=34,AutoSize=false};
            ToolStripLabel volumeLabel=new ToolStripLabel("音量 "+settings.Volume+"%");
            volume.ValueChanged+=delegate{settings.Volume=volume.Value;volumeLabel.Text="音量 "+settings.Volume+"%";Save();};
            audio.DropDownItems.Add(volumeLabel);
            audio.DropDownItems.Add(new ToolStripControlHost(volume));
            result.Items.Add(audio);
            result.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem sizes=new ToolStripMenuItem("大小");
            int[] values={65,85,110};string[] labels={"小号","标准","大号"};
            for(int i=0;i<values.Length;i++){int v=values[i];ToolStripMenuItem entry=new ToolStripMenuItem(labels[i],null,delegate{SetSize(v);});entry.Tag=v;sizes.DropDownItems.Add(entry);}result.Items.Add(sizes);
            topItem=new ToolStripMenuItem("总在最上面",null,delegate{settings.OnTop=!settings.OnTop;TopMost=flow!=Flow.None||ballPlay!=null||strollHome.HasValue||settings.OnTop;Save();UpdateMenu();});result.Items.Add(topItem);
            fullscreenItem=new ToolStripMenuItem("全屏时自动隐藏",null,delegate{SetAutoHide(!settings.AutoHide);});result.Items.Add(fullscreenItem);
            result.Items.Add(new ToolStripMenuItem(assets.IsPreview?"取消当前点心":"取消当前投喂",null,delegate{CancelFood();}){Name="cancelFood"});
            showFileItem=new ToolStripMenuItem("查看待确认文件",null,delegate
            {
                if(flow==Flow.Ask&&!demoActive&&pending.Count==1)
                    MessageBox.Show(pending[0],"待确认文件",MessageBoxButtons.OK,MessageBoxIcon.Information);
            }){Visible=false};
            result.Items.Add(showFileItem);
            processingItem=new ToolStripMenuItem("Windows 正在处理文件"){Visible=false,Enabled=false};
            hideProcessingItem=new ToolStripMenuItem("收起本批处理提示",null,delegate{HideProcessing();}){Visible=false};
            result.Items.Add(processingItem);result.Items.Add(hideProcessingItem);
            resumeQueueItem=new ToolStripMenuItem("继续处理投喂队列",null,delegate{queuePaused=false;}){Visible=false};
            result.Items.Add(resumeQueueItem);
            cancelExitItem=new ToolStripMenuItem("取消处理完成后自动退出",null,delegate{closeAfterWork=false;}){Visible=false};
            result.Items.Add(cancelExitItem);
            result.Items.Add("先躲起来（最小化）",null,delegate{if(flow==Flow.None){StopExtras();StopHandDemo();Motion.Stop();idleRoutine.Cancel(Now);CloseBallPlay();parcelDemo=null;CancelFood();Hide();}});
            if(!assets.IsPreview)
            {
                result.Items.Add("注册文件右键菜单「投喂给奶蛙」",null,delegate{if(ShellMenu.Change(true))MessageBox.Show("好了：选择一个或多个文件 → 右键 →「投喂给奶蛙」。","奶蛙桌宠",MessageBoxButtons.OK,MessageBoxIcon.Information);});
                result.Items.Add("取消文件右键菜单",null,delegate{ShellMenu.Change(false);});
                result.Items.Add("快速找文件",null,delegate{ShowFileSearch();});
                result.Items.Add("工作夹",null,delegate{ShowWorkFolder();});
                var reminders=new ToolStripMenuItem("便签提醒");
                reminders.DropDownItems.Add("新建定时便签",null,delegate{NewNote();});
                reminders.DropDownItems.Add("查看最近送达",null,delegate{ShowDeliveredNote();});
                result.Items.Add(reminders);
            }
            var idleActions=new ToolStripMenuItem("自动待机小动作"){CheckOnClick=true,Checked=settings.IdleActions};
            idleActions.CheckedChanged+=delegate
            {
                settings.IdleActions=idleActions.Checked;idleRoutine.Cancel(Now);RenderNow(true);Save();
            };
            result.Items.Add(idleActions);
            var demos=new ToolStripMenuItem("动作演示"){Name="actionDemos"};
            demos.DropDownItems.Add("桌面图标 · 原路返回",null,delegate{StartDemo(true);});
            demos.DropDownItems.Add("窗口内文件 · 左进右出",null,delegate{StartDemo(false);});
            demos.DropDownItems.Add("工作夹 · 捧盒",null,delegate{StartParcelDemo();});
            demos.DropDownItems.Add(new ToolStripMenuItem("扔球 · 奶蛙捡回来",null,delegate{StartBallPlay();}){Name="throwBall"});
            demos.DropDownItems.Add(new ToolStripMenuItem("待机 · 伸懒腰和打瞌睡",null,delegate{StartIdleDemo();}){Name="idleRoutine"});
            demos.DropDownItems.Add(new ToolStripMenuItem("连续戳肚子 · 护肚瞪眼",null,delegate{StartHandDemo(false);}){Name="guardBelly"});
            demos.DropDownItems.Add(new ToolStripMenuItem("被拎起来 · 蹬腿和落地",null,delegate{StartHandDemo(true);}){Name="kickAndLand"});
            var more=new ToolStripMenuItem("更多动作"){Name="extraActions"};
            more.DropDownItems.Add("搜索无结果 · 挠头",null,delegate{DemoReaction(ReactionKind.SearchMiss);});
            more.DropDownItems.Add("打包完成 · 拍箱",null,delegate{DemoReaction(ReactionKind.Pack);});
            more.DropDownItems.Add("探头瞧一眼",null,delegate{DemoReaction(ReactionKind.Peek);});
            more.DropDownItems.Add("大力扔球 · 踩球踉跄",null,delegate{StartBallPlay(true);});
            more.DropDownItems.Add("多选文件 · 盒堆晃动",null,delegate{StartParcelDemo(true);});
            more.DropDownItems.Add("算了 · 收手鼓腮",null,delegate{DemoReaction(ReactionKind.Decline);});
            more.DropDownItems.Add("任务栏散步",null,delegate{StartStroll(false);});
            more.DropDownItems.Add("送便签",null,delegate{StartStroll(true);});
            demos.DropDownItems.Add(more);
            var memes=new ToolStripMenuItem("热梗演示"){Name="memes"};
            memes.DropDownItems.Add(new ToolStripMenuItem("鸡你太美 · 篮球舞",null,delegate{StartDance();}){Name="basketballDance"});
            memes.DropDownItems.Add(new ToolStripMenuItem("加载中 · 愣住再回神",null,
                delegate{DemoReaction(ReactionKind.Buffering);}){Name="buffering"});
            memes.DropDownItems.Add("设置篮球舞配乐",null,delegate{ConfigureDance();});
            if(!assets.IsPreview)demos.DropDownItems.Add(memes);
            demos.DropDownItems.Add(new ToolStripSeparator());
            demos.DropDownItems.Add(new ToolStripMenuItem("停止演示",null,delegate{StopDemo();}){Name="stopActionDemo"});
            result.Items.Add(demos);
            if(!assets.IsPreview)result.Items.Add("最近投喂",null,delegate
            {
                if(recentFeed==null||recentFeed.IsDisposed)
                {
                    recentFeed=new RecentFeedWindow(history);
                    recentFeed.Show();
                }
                else
                {
                    recentFeed.RefreshRows();
                    if(recentFeed.WindowState==FormWindowState.Minimized)recentFeed.WindowState=FormWindowState.Normal;
                    recentFeed.Activate();
                }
            });
            result.Items.Add("回到屏幕右下角",null,delegate{ReturnHome();});
            if(File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"使用说明.txt")))
                result.Items.Add("打开使用说明",null,delegate{Process.Start(new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"使用说明.txt")){UseShellExecute=true});});
            result.Items.Add(new ToolStripSeparator());result.Items.Add(assets.IsPreview?"退出纸盒邮差":"退出奶蛙",null,delegate{Close();});
            result.Opening+=delegate{menuOpen=true;UpdateMenu();};result.Closed+=delegate{menuOpen=false;};return result;
        }
        private void UpdateMenu()
        {
            if(menu==null)return;SetToggleMark(soundItem,settings.Sound);soundItem.Enabled=sound!=null;SetToggleMark(topItem,settings.OnTop);stopItem.Enabled=Motion.Playing||Motion.Resting||Motion.Waking||flow==Flow.Laugh||feedback.Ending;SetToggleMark(fullscreenItem,settings.AutoHide);
            foreach(ToolStripItem entry in menu.Items)if(entry.Name=="cancelFood")
                entry.Enabled=flow==Flow.Ask||flow==Flow.RunIn||flow==Flow.Arrive;
            processingItem.Visible=fileOperationRunning;
            processingItem.Text="本批已核对 "+(movedCount+failedCount)+" / "+processingCount+" 项";
            hideProcessingItem.Visible=flow==Flow.Waiting||workerParked;
            hideProcessingItem.Text=workerParked?"查看本批处理进度":"收起本批处理提示";
            resumeQueueItem.Visible=queuePaused;
            cancelExitItem.Visible=closeAfterWork;
            showFileItem.Visible=flow==Flow.Ask&&!demoActive&&pending.Count==1;
            foreach(ToolStripItem entry in menu.Items){ToolStripMenuItem p=entry as ToolStripMenuItem;if(p==null)continue;foreach(ToolStripItem child in p.DropDownItems){ToolStripMenuItem c=child as ToolStripMenuItem;if(c!=null&&c.Tag is int)c.Checked=(int)c.Tag==settings.Scale;}}
        }

        private void ShowFileSearch()
        {
            if(searchWindow==null||searchWindow.IsDisposed)
            {
                searchWindow=new QuickFileSearch(new FileSearchLocations(Settings.Folder),workFolder,
                    PreviewWorkSelection,ShowWorkFolder,delegate
                    {
                        if(workFolderWindow!=null&&!workFolderWindow.IsDisposed)workFolderWindow.RefreshRows();
                    },PreviewFileBox,delegate{TryReaction(ReactionKind.SearchMiss);});
                searchWindow.Show();
            }
            else
            {
                if(searchWindow.WindowState==FormWindowState.Minimized)searchWindow.WindowState=FormWindowState.Normal;
                searchWindow.BringToFront();searchWindow.Activate();searchWindow.FocusQuery();
            }
        }
        private void PreviewWorkSelection(int count)
        {
            searchSelection=count;
            UpdateWorkSelection();
        }
        private void PreviewFileBox(bool open)
        {
            if(disposing)return;
            if(open){StopExtras();StopHandDemo();idleRoutine.Cancel(Now);CloseBallPlay();parcelDemo=null;}
            if(open!=parcels.LidTarget)
            {
                closeLid=!open&&flow==Flow.None&&parcels.Selected>0;
                PlayActionSound("lid");
            }
            parcels.OpenLid(open,Now);
        }
        private void PreviewRelaySelection(int count)
        {
            relaySelection=count;
            UpdateWorkSelection();
        }
        private void UpdateWorkSelection()
        {
            if(disposing)return;
            int count=Math.Max(searchSelection,relaySelection);
            if(count!=parcels.Selected)
            {
                CancelEnding();
                releaseBoxes=count==0&&parcels.Selected>0;
                if(count>0)PlayActionSound("box");
            }
            if(count>0){StopHandDemo();idleRoutine.Cancel(Now);parcelDemo=null;}
            if(count>0&&flow==Flow.None&&Motion.Resting)Motion.Stop();
            parcels.Select(count,Now);
        }
        private void ShowWorkFolder()
        {
            if(workFolderWindow==null||workFolderWindow.IsDisposed)
            {
                workFolderWindow=new WorkFolderWindow(workFolder,PreviewRelaySelection,delegate{TryReaction(ReactionKind.Pack);});
                workFolderWindow.Show();
            }
            else
            {
                workFolderWindow.RefreshRows();
                if(workFolderWindow.WindowState==FormWindowState.Minimized)workFolderWindow.WindowState=FormWindowState.Normal;
                workFolderWindow.BringToFront();workFolderWindow.Activate();
            }
        }
        private static void SetToggleMark(ToolStripMenuItem item,bool selected)
        {
            item.Checked=selected;
            // Use the native right-aligned column for status; no shortcut key is assigned.
            item.ShowShortcutKeys=true;item.ShortcutKeyDisplayString=selected?"✓":" ";
        }
        internal void SetSound(bool enabled)
        {
            settings.Sound=enabled&&sound!=null;
            if(!settings.Sound){if(sound!=null)sound.Stop();feedAudio.Stop();}
            // Enabling sound takes effect at the next laugh, so audio never starts out of sync.
            UpdateMenu();Save();
        }
        internal bool Laugh()
        {
            if(HiddenForFullscreen)return false;
            StopExtras();
            StopHandDemo();
            idleRoutine.Cancel(Now);
            CloseBallPlay();
            if(!Motion.Laugh(Now))return false;
            parcelDemo=null;
            PlayEffect("原版笑声.wav",settings.Sound,100);RenderNow(true);return true;
        }
        internal void StopLaugh(){CancelEnding();if(flow==Flow.Laugh){feedEnding=false;StartReturn();return;}Motion.Stop();feedAudio.Stop();RenderNow(true);}
        internal void Tick()
        { TickWithForeground(Native.GetForegroundWindow()); }
        internal void TickWithForeground(IntPtr foreground)
        {
            if(workerParked&&flow==Flow.None&&deletion!=FeedResult.Pending)CompleteParkedOperation();
            if(exiting||IsDisposed)return;
            if(Now>=nextFullscreenCheck){nextFullscreenCheck=Now+.12;CheckFullscreenWindow(foreground,false);}
            if(PollInbox())return;
            if(HiddenForFullscreen)return;
            if(flow!=Flow.None){UpdateFlow();return;}
            if(dance!=null)
            {
                double time=Now;
                if(dance.Progress(time)>=1){StopDance();FinishAction(time);}
                RenderNow(false);return;
            }
            if(ballPlay!=null){UpdateBallPlay(Now);return;}
            if(strollHome.HasValue){UpdateStroll(Now);return;}
            Point p=PointToClient(Cursor.Position);bool over=!menuOpen&&surface.Hit(p.X,p.Y);
            double now=Now;
            if(reaction!=null&&reaction.Done(now)){reaction=null;FinishAction(now);}
            if(handDemo&&demoDragStart>=0&&Motion.Holding)
            {
                double age=now-demoDragStart;
                if(age>=1.22)Motion.EndDrag(now);
                else Motion.Drag(now,Math.Sin(age*17)*Math.Min(.06,Math.Max(0,now-Motion.Clock))*920);
            }
            bool wasPlaying=Motion.Playing,wasGesture=Motion.Guarding||Motion.Poking||Motion.Landing;
            bool wasIdling=idleRoutine.Active;
            Motion.Update(now,over,assets.Duration,assets.BlinkCount/assets.BlinkFps);
            if(wasGesture&&!Motion.Guarding&&!Motion.Poking&&!Motion.Landing&&flow==Flow.None)
                FinishAction(now);
            if(Motion.Guarding)Motion.GuardSide=Math.Max(-1,Math.Min(1,(p.X-Width*.5)/(Math.Max(1,Width)*.65)));
            if(handDemo&&!Motion.Guarding&&!Motion.Moving){handDemo=false;demoDragStart=-1;}
            bool free=Visible&&!feedback.Ending&&!Motion.Playing&&!Motion.Resting&&!Motion.Moving&&!Motion.Poking&&!Motion.Waking&&!Motion.Guarding&&
                !gesture.Pressed&&parcelDemo==null&&reaction==null&&(parcels.Selected==0||idleRoutine.Demonstration);
            idleRoutine.Update(now,free,settings.IdleActions&&!menuOpen&&!over);
            if(wasIdling&&free&&!idleRoutine.Active)FinishAction(now);
            UpdatePeek(now,p,free&&!idleRoutine.Active&&settings.IdleActions&&!menuOpen);
            PollDeskNotes(now);
            if(wasPlaying&&!Motion.Playing)feedAudio.Stop();
            RenderNow(false);
        }

        private bool PollInbox()
        {
            if(inbox==null||Now<nextInboxPoll)return false;
            nextInboxPoll=Now+.12;
            string[] queued=inbox.Pending();
            if(activeQueueEntry!=null)
                queued=Array.FindAll(queued,delegate(string entry){return entry!=activeQueueEntry;});
            if(queued.Length!=lastQueueCount)
            {
                if(queued.Length>lastQueueCount&&(flow!=Flow.None||HiddenForFullscreen||queued.Length>1))
                    NotifyQueue("已收到，等待投喂 "+queued.Length+" 批。");
                lastQueueCount=queued.Length;
                UpdateQueueCaption();
            }
            if(queued.Length==0){firstBatchAt=0;return false;}
            if(firstBatchAt==0){firstBatchAt=Now;return false;}
            if(flow!=Flow.None||HiddenForFullscreen||fileOperationRunning||queuePaused||Now-firstBatchAt<.24)return false;
            FeedRequest request=inbox.Read(queued[0]);
            if(request==null)return false;
            var available=new List<string>();
            foreach(string path in request.Paths)
            {
                if(File.Exists(path)||Directory.Exists(path))available.Add(path);
            }
            if(available.Count==0)
            {
                if(inbox.Complete(queued[0]))NotifyQueue("队列中的文件已不存在或不可访问。");
                else{queuePaused=true;NotifyQueue("暂时无法更新投喂队列，可从托盘继续。");}
                return false;
            }
            if(available.Count<request.Paths.Length)NotifyQueue("部分文件已不存在，确认清单只显示剩余文件。");
            Point icon=Point.Empty;
            string reason=request.Drop?"拖入奶蛙，原地确认":"多选文件，使用批量预览";
            bool visible=!request.Drop&&available.Count==1&&DesktopIcons.TryLocate(available[0],out icon,out reason);
            if(!testing)LogRoute(visible,icon,reason);
            activeQueueEntry=queued[0];
            StartFeed(available,request.Drop,visible,visible?icon:request.Cursor);
            return true;
        }

        private bool CompleteActiveRequest()
        {
            if(activeQueueEntry==null)return true;
            if(!inbox.Complete(activeQueueEntry))return false;
            activeQueueEntry=null;
            return true;
        }

        private void ShowQueueFailure()
        {
            activeQueueEntry=null;
            queuePaused=true;
            RestoreFlightWindow();
            ShowFailure("无法更新队列，文件留在原处\n可从托盘继续处理");
        }

        private void HideProcessing()
        {
            if(workerParked)
            {
                MessageBox.Show("本批已核对 "+(movedCount+failedCount)+" / "+processingCount+
                    " 项。Windows 返回后会自动继续队列。","奶蛙 · 投喂进度");
                return;
            }
            if(flow!=Flow.Waiting||!fileOperationRunning)return;
            workerParked=true;
            StartReturn();
        }

        private void CompleteParkedOperation()
        {
            workerParked=false;fileOperationRunning=false;
            if(recentFeed!=null&&!recentFeed.IsDisposed)recentFeed.RefreshRows();
            if(closeAfterWork){Close();return;}
            NotifyQueue("本批处理结束：已移动 "+movedCount+" 项，"+failedCount+
                " 项未移动或待核对。详情见「最近投喂」。");
        }

        private void NotifyQueue(string message)
        {
            if(tray!=null)tray.ShowBalloonTip(2200,"奶蛙 · 投喂队列",message,ToolTipIcon.Info);
        }

        private void UpdateQueueCaption()
        {
            if(tray!=null)tray.Text=lastQueueCount==0?"奶蛙 · 戳肚子 / 双击笑 / 拖动":
                "奶蛙 · "+lastQueueCount+" 批等待投喂";
        }
        internal void RenderNow(bool force)
        {
            if(!IsHandleCreated||disposing||HiddenForFullscreen)return;
            string key=Motion.Resting?"R":Motion.Playing?"L"+(int)(Motion.Elapsed*assets.Fps):Motion.Blinking?"B"+(Motion.Look>.5?1:0)+"/"+(int)((Motion.Clock-Motion.BlinkStart)*assets.BlinkFps):"E"+(int)Math.Round(Motion.Look*(assets.EyeCount-1));
            if(Motion.Poking||Motion.Moving||Motion.Waking)key+="/M"+(int)(Motion.Clock*60);
            if(Motion.Guarding)key+="/guard/"+(int)(Motion.GuardProgress*60)+"/"+(int)(Motion.GuardSide*24);
            if(Motion.RunAmount>0)key+="/R"+(int)(Motion.RunPhase*40);
            if(Motion.FeedLaugh>=0)key+="/FL"+(int)(Motion.FeedLaugh*60);
            double now=Now;
            feedback.Update(now);
            UpdateParcelDemo(now);
            ParcelPose pose=parcelDemo??parcels;
            pose.Update(now);
            if(closeLid&&parcels.Lid<=.001)
            {
                closeLid=false;
                if(!releaseBoxes)FinishAction(now);
            }
            if(releaseBoxes&&parcels.Turn<=.001)
            {
                releaseBoxes=false;
                FinishAction(now);
            }
            UpdateActionSound(now);
            PetReaction visibleReaction=reaction!=null&&!reaction.Done(now)?reaction:null;
            if(visibleReaction!=null)key+="/reaction/"+visibleReaction.Kind+"/"+(int)(visibleReaction.Progress(now)*60);
            bool holdingParcels=visibleReaction==null&&flow==Flow.None&&ballPlay==null&&!idleRoutine.Demonstration&&!handDemo&&
                !Motion.Playing&&!Motion.Resting&&!Motion.Holding&&!Motion.Guarding&&pose.Turn>0;
            if(holdingParcels)key+="/parcel/"+Math.Round(pose.Turn*100)+"/"+Math.Round(pose.Boxes*100)+"/"+pose.Selected+"/"+Math.Round(pose.Lid*100)+"/"+pose.WobbleKey;
            bool idling=idleRoutine.Active&&!holdingParcels&&flow==Flow.None&&ballPlay==null;
            if(idling)key+="/idle/"+idleRoutine.Phase+"/"+(int)(idleRoutine.Age*24);
            if(feedback.Ending)key+="/finish/"+(int)(feedback.Elapsed(now)*36);
            if(dance!=null)key+="/dance/"+(int)(dance.Progress(now)*360);
            key+="/"+settings.Scale;
            if(!force&&key==lastVisual)return;
            using(Bitmap frame=Renderer.Render(assets,Motion,settings.Scale,holdingParcels?pose:null,ballGrip,carryingBall,ballStart,
                idling?idleRoutine:null,visibleReaction,now,
                strollHome.HasValue&&strollDeliversNote&&now-strollStarted<strollLeg,feedback,ballRig,dance))
            {
                if(foodFlight>=0)
                {
                    using(Bitmap flight=WithFood(frame))surface.Update(Handle,flight,flightBounds.Location);
                    flightExpanded=true;
                    lastVisual=key;
                    return;
                }
                RestoreFlightWindow();
                if(askMode)
                {
                    using(Bitmap question=WithQuestion(frame))surface.Update(Handle,question,Location);
                    lastVisual=key;
                    return;
                }
                if(bubble.Length>0)PaintBubble(frame);
                if(!DesktopTarget&&!droppedHere&&(flow==Flow.RunIn||flow==Flow.RunOut))
                    ClipToStage(frame);
                surface.Update(Handle,frame,Location);
            }
            lastVisual=key;
        }

        private static void LogRoute(bool visible,Point icon,string reason)
        {
            try
            {
                Directory.CreateDirectory(Settings.Folder);
                string path=Path.Combine(Settings.Folder,"feed-route.log");
                if(File.Exists(path)&&new FileInfo(path).Length>128*1024)
                    File.WriteAllText(path,"",Encoding.UTF8);
                File.AppendAllText(path,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+
                    (visible?"桌面图标 "+icon.X+","+icon.Y:"左进右出")+"  "+reason+Environment.NewLine,Encoding.UTF8);
            }
            catch(IOException){}
            catch(UnauthorizedAccessException){}
        }

        private Bitmap WithQuestion(Bitmap sprite)
        {
            Bitmap frame=new Bitmap(sprite.Width+askLeft+askRight,sprite.Height+askLift,PixelFormat.Format32bppPArgb);
            using(Graphics g=Graphics.FromImage(frame))g.DrawImageUnscaled(sprite,askLeft,askLift);
            PaintBubble(frame);
            if(!DesktopTarget)PaintPreview(frame);
            return frame;
        }

        private void OpenQuestion()
        {
            questionBody=Location;
            Rectangle area=Screen.FromRectangle(Bounds).WorkingArea;
            Size sprite=ClientSize;
            askLift=Math.Max(0,Math.Min(100,Top-area.Top));
            askLeft=askRight=0;
            if(!DesktopTarget)
            {
                int left=Math.Max(0,Left-area.Left),right=Math.Max(0,area.Right-Right);
                Motion.AskMirror=droppedHere?left>right:right<36&&left>right;
                if(Motion.AskMirror)askLeft=Math.Min(52,left);else askRight=Math.Min(52,right);
                PointF tip=FeedPointing.Fingertip(sprite,Motion.AskMirror,0);
                float proposed=askLeft+tip.X+(Motion.AskMirror?-24:24);
                previewCenter=new PointF(Math.Max(19,Math.Min(sprite.Width+askLeft+askRight-19,proposed)),askLift+tip.Y);
            }
            ClientSize=new Size(sprite.Width+askLeft+askRight,sprite.Height+askLift);
            Location=new Point(questionBody.X-askLeft,questionBody.Y-askLift);
        }

        private void CloseQuestion()
        {
            if(!askMode)return;
            Location=questionBody;
            ClientSize=SizeFor(settings.Scale);
            askLift=askLeft=askRight=0;
            askMode=false;
        }
        internal void SetAutoHide(bool value)
        {
            settings.AutoHide=value;fullscreenGate.Reset();
            if(!value)ApplyFullscreen(false);else if(!testing)CheckFullscreen(true);
            Save();UpdateMenu();
        }
        private void CheckFullscreen(bool immediate)
        {CheckFullscreenWindow(Native.GetForegroundWindow(),immediate);}
        private void CheckFullscreenWindow(IntPtr foreground,bool immediate)
        {
            if(!ready||menuOpen||review!=null||gesture.Pressed)return;
            Rectangle monitor=flow==Flow.None?Screen.FromRectangle(Bounds).Bounds:stage;
            bool detected=settings.AutoHide&&Fullscreen.IsActive(foreground,Handle,monitor);
            if(immediate){fullscreenGate.Set(detected,Now);ApplyFullscreen(detected);}
            else if(fullscreenGate.Update(detected,Now))ApplyFullscreen(fullscreenGate.Hidden);
        }
        internal void ApplyFullscreen(bool hidden)
        {
            if(hidden==HiddenForFullscreen)return;
            HiddenForFullscreen=hidden;
            if(hidden)
            {
                StopExtras();
                StopHandDemo();
                idleRoutine.Cancel(Now);
                CloseBallPlay();
                parcelDemo=null;
                gesture.Cancel();Capture=false;
                if(flow==Flow.None)Motion.Suspend(Now);else flowHiddenAt=Now;
                feedAudio.Stop();
                if(demoTarget!=null)demoTarget.Hide();
                Hide();timer.Interval=150;
            }
            else
            {
                if(flow==Flow.None)Motion.Suspend(Now);else flowStart+=Now-flowHiddenAt;
                timer.Interval=16;
                if(demoTarget!=null)demoTarget.Show();
                if(flow!=Flow.RunPark)Show();
                RenderNow(true);
            }
        }

        internal void BeginFeed(string path,int cursorX,int cursorY)
        {
            if(assets.IsPreview)return;
            try { path=Path.GetFullPath(path).TrimEnd('\\'); }
            catch(ArgumentException){return;}
            catch(NotSupportedException){return;}
            catch(PathTooLongException){return;}
            if(path.Length==2&&path[1]==':')path+="\\";
            if(!File.Exists(path)&&!Directory.Exists(path))return;
            // The Explorer context menu can still cover the icon when the verb process starts.
            if(inbox!=null&&!inbox.Submit(new[]{path},new Point(cursorX,cursorY),false))
                NotifyQueue("没有成功加入投喂队列。");
        }

        private void StartFeed(IEnumerable<string> paths,bool drop,bool visible,Point target)
        {
            pending.Clear();
            foreach(string path in paths)
                if(!pending.Exists(delegate(string other){return string.Equals(path,other,StringComparison.OrdinalIgnoreCase);}))
                    pending.Add(path);
            if(pending.Count==0)return;
            activeIdentity=new FeedIdentity(pending);
            selectionReviewed=false;
            folderConfirmation=pending.Exists(Directory.Exists);
            foodIcon=DesktopIcons.FileIcon(pending[0]);
            StartApproach(drop,visible,target);
        }

        private void StartDemo(bool desktop,FileSnack snack=null)
        {
            if(flow!=Flow.None||HiddenForFullscreen||fileOperationRunning)
            {NotifyQueue("等当前动作结束后再打开演示。");return;}
            pending.Clear();demoActive=true;demoSnack=snack;selectionReviewed=true;folderConfirmation=false;
            Rectangle area=Screen.FromRectangle(Bounds).WorkingArea;
            Point target=new Point(area.Left+area.Width*2/5,area.Top+area.Height*3/5);
            foodIcon=snack==null?DemoTarget.MakeDocument():snack.DrawIcon();
            if(desktop){demoTarget=new DemoTarget(target,foodIcon,snack==null?"演示文件":snack.Label);demoTarget.Show();}
            StartApproach(false,desktop,target);
        }

        private bool wobbleDemo;
        private void StartParcelDemo(bool wobble=false)
        {
            if(flow!=Flow.None||HiddenForFullscreen||fileOperationRunning)
            {NotifyQueue("等当前动作结束后再打开演示。");return;}
            StopExtras();StopHandDemo();
            idleRoutine.Cancel(Now);
            CloseBallPlay();
            gesture.Cancel();Capture=false;
            Motion.Stop();feedAudio.Stop();
            parcelDemo=new ParcelPose();
            parcelInterrupted=false;
            wobbleDemo=wobble;
            parcelDemoStart=Now;
            if(!Visible)Show();
            RenderNow(true);
        }

        private void StartIdleDemo()
        {
            if(flow!=Flow.None||HiddenForFullscreen||fileOperationRunning)
            {NotifyQueue("等当前动作结束后再打开演示。");return;}
            StopExtras();StopHandDemo();
            CloseBallPlay();
            parcelDemo=null;gesture.Cancel();Capture=false;
            Motion.Stop();feedAudio.Stop();
            idleRoutine.StartDemo(Now);
            if(!Visible)Show();
            RenderNow(true);
        }

        private void StartHandDemo(bool drag)
        {
            if(flow!=Flow.None||HiddenForFullscreen||fileOperationRunning)
            {NotifyQueue("等当前动作结束后再打开演示。");return;}
            StopExtras();StopHandDemo();CloseBallPlay();parcelDemo=null;idleRoutine.Cancel(Now);
            gesture.Cancel();Capture=false;Motion.Stop();feedAudio.Stop();
            double now=Now;
            handDemo=true;
            if(drag){demoDragStart=now;Motion.BeginDrag(now);}
            else Motion.ShowGuard(now);
            if(!Visible)Show();
            RenderNow(true);
        }

        private bool CanReact()
        {
            return flow==Flow.None&&!HiddenForFullscreen&&!fileOperationRunning&&ballPlay==null&&dance==null&&
                !strollHome.HasValue&&!handDemo&&parcelDemo==null&&!gesture.Pressed&&!Motion.Playing&&!Motion.Holding;
        }

        private void TryReaction(ReactionKind kind)
        {
            if(!Visible||!CanReact())return;
            CancelEnding();
            idleRoutine.Cancel(Now);
            if(Motion.Resting)Motion.Stop();
            reaction=new PetReaction(kind,Now);
            RenderNow(true);
        }

        private void DemoReaction(ReactionKind kind)
        {
            if(flow!=Flow.None||HiddenForFullscreen||fileOperationRunning)
            {NotifyQueue("等当前动作结束后再打开演示。");return;}
            StopExtras();StopHandDemo();CloseBallPlay();parcelDemo=null;
            Motion.Stop();gesture.Cancel();Capture=false;idleRoutine.Cancel(Now);
            if(!Visible)Show();
            TryReaction(kind);
        }

        private void UpdatePeek(double now,Point pointer,bool allowed)
        {
            int distance=Math.Max(Math.Abs(pointer.X-peekPointer.X),Math.Abs(pointer.Y-peekPointer.Y));
            if(reaction!=null&&reaction.Kind==ReactionKind.Peek&&distance>=34&&reaction.Progress(now)<.58)
            {
                reaction=new PetReaction(ReactionKind.Peek,now-.70,-reaction.Direction);
                return;
            }
            Rectangle near=Rectangle.Inflate(ClientRectangle,18,12);
            if(!allowed||now<nextPeek||!near.Contains(pointer)){hoverSince=-1;return;}
            if(hoverSince<0||distance>8){hoverSince=now;peekPointer=pointer;return;}
            if(now-hoverSince<1.4)return;
            reaction=new PetReaction(ReactionKind.Peek,now,pointer.X>Width/2?-1:1);
            nextPeek=now+18;hoverSince=-1;
        }

        private bool strollDeliversNote,strollRealNote;
        private void StartStroll(bool withNote,bool realNote=false)
        {
            if(flow!=Flow.None||HiddenForFullscreen||fileOperationRunning)
            {NotifyQueue("等当前动作结束后再打开演示。");return;}
            StopExtras();StopHandDemo();CloseBallPlay();parcelDemo=null;idleRoutine.Cancel(Now);
            Motion.Stop();ClearPose();gesture.Cancel();Capture=false;
            strollHome=Location;strollDeliversNote=withNote;strollRealNote=realNote;
            Screen screen=Screen.FromRectangle(Bounds);
            Rectangle area=screen.WorkingArea;
            Rectangle monitor=screen.Bounds;
            bool sideBar=area.Left>monitor.Left||area.Right<monitor.Right;
            if(sideBar)
            {
                int x=area.Left>monitor.Left?area.Left:area.Right-Width;
                int direction=Top+Height/2>area.Top+area.Height/2?-1:1;
                strollGoal=Clamp(new Point(x,Top+direction*Math.Min(165,area.Height/4)),Size,area,0);
            }
            else
            {
                int y=area.Top>monitor.Top?area.Top:area.Bottom-Height;
                int direction=Left+Width/2>area.Left+area.Width/2?-1:1;
                strollGoal=Clamp(new Point(Left+direction*Math.Min(180,area.Width/4),y),Size,area,0);
            }
            strollLeg=Math.Min(1.45,.70+(Math.Abs(strollGoal.X-Left)+Math.Abs(strollGoal.Y-Top))/740.0);
            strollStarted=Now;lastStep=-1;
            TopMost=true;
            if(!Visible)Show();
            RenderNow(true);
        }

        private void UpdateStroll(double now)
        {
            Point home=strollHome.Value;
            double age=now-strollStarted;
            double pause=strollDeliversNote?2.45:1.05;
            Motion.Update(now,false,assets.Duration,assets.BlinkCount/assets.BlinkFps);
            if(age<strollLeg){MoveRun(home,strollGoal,age/strollLeg,false);return;}
            if(age<strollLeg+pause)
            {
                Location=strollGoal;ClearPose();lastStep=-1;
                if(reaction==null)reaction=new PetReaction(strollDeliversNote?ReactionKind.Note:ReactionKind.Peek,strollStarted+strollLeg);
                RenderNow(false);return;
            }
            reaction=null;
            if(age<strollLeg*2+pause){MoveRun(strollGoal,home,(age-strollLeg-pause)/strollLeg,false);return;}
            StopExtras();FinishAction(now);RenderNow(true);
        }

        private void StopExtras()
        {
            StopDance();
            CancelEnding();
            releaseBoxes=closeLid=false;
            reaction=null;hoverSince=-1;
            if(!strollHome.HasValue)return;
            Point home=strollHome.Value;
            strollHome=null;strollRealNote=false;Location=home;
            Motion.Stop();ClearPose();feedAudio.Stop();
            TopMost=settings.OnTop;
        }

        private DanceOptions GetDanceOptions()
        {
            if(danceOptions==null)
            {
                danceOptions=new DanceOptions();
                if(!testing)danceOptions.Load();
            }
            return danceOptions;
        }

        private void ConfigureDance()
        {
            StopDance();RenderNow(true);
            DanceOptions options=GetDanceOptions();
            if(!options.Edit())return;
            try{options.Save();}
            catch(IOException){MessageBox.Show("无法保存配乐设置。");}
            catch(UnauthorizedAccessException){MessageBox.Show("无法保存配乐设置。");}
        }

        private void StartDance()
        {
            if(flow!=Flow.None||HiddenForFullscreen||fileOperationRunning)
            {NotifyQueue("等当前动作结束后再播放舞蹈。");return;}
            StopExtras();StopHandDemo();CloseBallPlay();parcelDemo=null;idleRoutine.Cancel(Now);
            Motion.Stop();ClearPose();gesture.Cancel();Capture=false;feedAudio.Stop();
            if(assets.DanceFrames.Length==0){NotifyQueue("缺少篮球舞动作资源。");return;}
            if(!Visible)Show();
            DanceOptions options=GetDanceOptions();
            double length=60d*BasketballDance.Beats/options.Bpm;
            if(!testing&&!settings.Mute&&settings.Volume>0)
            {
                if(string.IsNullOrEmpty(options.AudioPath))NotifyQueue("可在「热梗演示 → 设置篮球舞配乐」添加音频。");
                else if(!danceAudio.Start(options.AudioPath,options.StartMilliseconds,length,settings.Volume))
                    NotifyQueue("配乐无法播放，请检查音频和起播位置。");
            }
            dance=new BasketballDance(Now,options.Bpm);
            RenderNow(true);
        }

        private void StopDance()
        {
            if(dance==null)return;
            dance=null;danceAudio.Dispose();
        }

        private void NewNote()
        {
            using(var editor=new NoteEditor())
            {
                if(editor.ShowDialog()!=DialogResult.OK)return;
                try
                {
                    if(notes==null)notes=new DeskNotes(Settings.Folder);
                    notes.Add(editor.Note);
                    NotifyQueue("便签提醒已保存。");
                }
                catch(IOException){MessageBox.Show("无法保存便签提醒。");}
                catch(UnauthorizedAccessException){MessageBox.Show("无法保存便签提醒。");}
            }
        }

        private void PollDeskNotes(double now)
        {
            if(testing||!Visible||menuOpen||feedback.Ending||!CanReact()||now<nextNoteCheck)return;
            nextNoteCheck=now+2;
            if(notes==null)notes=new DeskNotes(Settings.Folder);
            DeskNote due;
            try{due=notes.Take(DateTime.UtcNow);}
            catch(IOException){return;}
            catch(UnauthorizedAccessException){return;}
            if(due==null)return;
            deliveredNote=due;
            NotifyQueue("奶蛙送来了便签 · "+due.Text);
            StartStroll(true,true);
        }

        private void ShowDeliveredNote()
        {
            if(deliveredNote==null){NotifyQueue("还没有送达的便签。");return;}
            if(readNote!=null&&!readNote.IsDisposed)readNote.Close();
            readNote=NoteEditor.ReadNote(deliveredNote);
            readNote.Show();
        }

        private void StopHandDemo()
        {
            if(!handDemo)return;
            handDemo=false;demoDragStart=-1;Motion.Stop();
        }

        private void StartBallPlay(bool slip=false)
        {
            if(flow!=Flow.None||HiddenForFullscreen||fileOperationRunning)
            {NotifyQueue("等当前动作结束后再打开演示。");return;}
            StopExtras();StopHandDemo();
            idleRoutine.Cancel(Now);
            CloseBallPlay();
            parcelDemo=null;gesture.Cancel();Capture=false;
            Motion.Stop();feedAudio.Stop();ClearPose();
            ballPlay=new BallPlay(Location,Size,Screen.FromRectangle(Bounds).WorkingArea,Now);
            forceSlip=slip;
            TopMost=true;
            if(!Visible)Show();
            ballWindow=new BallWindow(ballPlay.Ready,ThrowBall);
            ballWindow.Show();RenderNow(true);
        }

        private void ThrowBall(int dx)
        {
            if(ballPlay==null||ballPlay.Thrown)return;
            ballPlay.Throw(dx,Now,forceSlip);
            lastStep=-1;
            UpdateBallPlay(Now);
        }

        private void UpdateBallPlay(double now)
        {
            BallPlay game=ballPlay;
            Motion.Update(now,false,assets.Duration,assets.BlinkCount/assets.BlinkFps);
            if(!game.Thrown)
            {
                if(now-game.Opened>=30)CloseBallPlay();
                RenderNow(false);
                return;
            }

            double elapsed=Math.Max(0,now-game.Launched);
            if(elapsed<BallPlay.Flight)
            {
                ballWindow.DrawBall(game.BallAt(elapsed));
                if(elapsed>=.57)
                {
                    double reach=Smooth(Math.Min(1,(elapsed-.57)/.20));
                    Location=new Point((int)Math.Round(game.Home.X+(game.MissSpot.X-game.Home.X)*reach),game.Home.Y);
                    if(reaction==null)reaction=new PetReaction(ReactionKind.BallMiss,game.Launched+.57,
                        game.MissSpot.X<game.Home.X?-1:1);
                    RenderNow(true);return;
                }
                if(elapsed<.24)
                {
                    Motion.ActionTilt=(float)(game.PickupSpot.X<Location.X?-5:5)* (float)Pulse(elapsed,0,.24);
                    Motion.ActionSquash=(float)(.055*Pulse(elapsed,0,.24));
                }
                else
                {
                    Motion.ActionTilt=Motion.ActionSquash=0;
                    Motion.Look=.75;
                }
                RenderNow(true);
                return;
            }

            elapsed-=BallPlay.Flight;
            if(elapsed<game.ChaseTime)
            {
                double rate=elapsed/game.ChaseTime;
                reaction=game.Slippery&&rate>=.58&&rate<.86?
                    new PetReaction(ReactionKind.Slip,now-(rate-.58)/.28*.36,game.PickupSpot.X<game.Home.X?-1:1):null;
                Point ground=game.BallAt(BallPlay.Flight);
                if(reaction!=null)
                {
                    double slide=Math.Sin(Math.PI*(rate-.58)/.28);
                    ground.X+=(int)((game.MissSpot.X-game.PickupSpot.X)*.22*slide);
                    ground.Y-=(int)(8*slide);
                }
                ballWindow.DrawBall(ground);
                MoveRun(game.MissSpot,game.PickupSpot,rate);
                return;
            }

            elapsed-=game.ChaseTime;
            reaction=null;
            if(elapsed<BallPlay.Pickup)
            {
                if(ballWindow.Visible)ballWindow.Hide();
                Location=game.PickupSpot;ClearPose();lastStep=-1;
                Point ground=game.BallAt(BallPlay.Flight);
                ballStart=new PointF((ground.X-Left)*288f/Width,(ground.Y-Top)*368f/Height);
                double pickupProgress=elapsed/BallPlay.Pickup;
                ballRig=RigPose.PickUp(pickupProgress,ground.X>=Left+Width/2,ballStart);
                ballGrip=(float)Smooth(pickupProgress);
                Motion.ActionSquash=(float)(.12*Pulse(elapsed,0,BallPlay.Pickup));
                Motion.ActionTilt=(float)(Math.Sign(ground.X-Left-Width/2)*8*Pulse(elapsed,0,BallPlay.Pickup));
                RenderNow(true);
                return;
            }

            elapsed-=BallPlay.Pickup;
            if(elapsed<game.ReturnTime)
            {
                double progress=elapsed/game.ReturnTime;
                carryingBall=true;
                bool pickupMirror=game.BallAt(BallPlay.Flight).X>=game.PickupSpot.X+Width/2;
                bool returnMirror=game.Home.X>game.PickupSpot.X;
                ballRig=RigPose.Carry(progress,pickupMirror,returnMirror,Math.Abs(game.Home.X-game.PickupSpot.X));
                ballGrip=(float)Smooth(Math.Min(1,Math.Min(progress*5,(1-progress)*5)));
                MoveRun(game.PickupSpot,game.Home,progress);
                return;
            }

            elapsed-=game.ReturnTime;
            if(elapsed<BallPlay.Release)
            {
                Location=game.Home;ClearPose();carryingBall=false;
                ballStart=new PointF(117,258);
                ballRig=RigPose.PutDown(elapsed/BallPlay.Release,game.Home.X>game.PickupSpot.X);
                ballGrip=1-(float)Smooth(elapsed/BallPlay.Release);
                RenderNow(true);
                return;
            }
            CloseBallPlay();
            FinishAction(now);RenderNow(true);
        }

        private static double Smooth(double t){return t*t*(3-2*t);}

        private void CloseBallPlay()
        {
            if(ballPlay==null)return;
            Point home=ballPlay.Home;
            ballPlay=null;ballRig=null;ballGrip=0;carryingBall=false;
            reaction=null;
            if(ballWindow!=null){ballWindow.Dispose();ballWindow=null;}
            Location=home;Motion.Stop();ClearPose();feedAudio.Stop();
            TopMost=settings.OnTop;
        }

        private void UpdateParcelDemo(double now)
        {
            if(parcelDemo==null)return;
            double elapsed=now-parcelDemoStart;
            if(elapsed>=6)
            {
                parcelDemo=null;
                if(!parcelInterrupted)FinishAction(now);
                return;
            }
            int count=elapsed<.7||elapsed>=4.25?0:elapsed<2?1:elapsed<2.6?2:wobbleDemo?6:3;
            parcelDemo.Select(count,now);
        }

        private void RemoveDemoTarget()
        {
            if(demoTarget==null)return;
            demoTarget.Dispose();demoTarget=null;
        }

        private void StopDemo()
        {
            if(dance!=null){StopDance();RenderNow(true);return;}
            if(feedback.Ending){CancelEnding();RenderNow(true);return;}
            CancelEnding();
            if((strollHome.HasValue||reaction!=null)&&flow==Flow.None&&ballPlay==null)
            {StopExtras();RenderNow(true);return;}
            if(handDemo){StopHandDemo();RenderNow(true);return;}
            if(idleRoutine.Active){idleRoutine.Cancel(Now);RenderNow(true);return;}
            if(ballPlay!=null){CloseBallPlay();RenderNow(true);return;}
            if(parcelDemo!=null)
            {
                double now=Now;
                parcelInterrupted=true;
                parcelDemo.Select(0,now);
                parcelDemoStart=Math.Min(parcelDemoStart,now-5.45);
                RenderNow(true);
                return;
            }
            if(!demoActive)return;
            feedEnding=false;
            // No file operation is in flight in this branch.
            feedAudio.Stop();
            CloseQuestion();RestoreFlightWindow();RemoveDemoTarget();
            Park();
        }

        private void StartApproach(bool drop,bool visible,Point target)
        {
            feedEnding=false;
            StopExtras();
            StopHandDemo();
            idleRoutine.Cancel(Now);
            CloseBallPlay();
            parcelDemo=null;
            standSpot=Location;
            Motion.Stop();feedAudio.Stop();gesture.Cancel();Capture=false;
            TopMost=true;
            bubble="";askMode=false;
            droppedHere=drop;DesktopTarget=visible;armed=false;
            stage=Screen.FromPoint(target).Bounds;
            Rectangle area=Screen.FromPoint(target).WorkingArea;
            feedTarget=target;
            if(drop){EnterAsk();return;}

            if(DesktopTarget)
            {
                flowTo=FeedPointing.ParkBeside(target,Size,area,standSpot,out Motion.AskMirror);
            }
            else
            {
                int y=Clamp(new Point(area.Left,Math.Max(area.Top+75,standSpot.Y)),Size,area,0).Y;
                Location=new Point(stage.Left-Width,y);
                flowTo=Clamp(new Point(area.Left+(int)(area.Width*.22)-Width/2,y),Size,area,0);
            }
            flowFrom=Location;flow=Flow.RunIn;flowStart=Now;lastStep=-1;
            if(!Visible)Show();
            RenderNow(true);
        }

        private void PlayEffect(string file,bool enabled,int weight)
        {
            if(!assets.IsPreview&&!testing&&enabled&&!settings.Mute)feedAudio.Play(file,settings.Volume*weight/100);
        }

        private void PlayActionSound(string name)
        {
            if(Visible&&!HiddenForFullscreen)PlayEffect("act-"+name+".wav",settings.ActionSounds,76);
        }

        private void FinishAction(double now)
        {
            if(!Visible||HiddenForFullscreen||flow!=Flow.None||feedback.Ending||
                ballPlay!=null||strollHome.HasValue||Motion.Playing||Motion.Waking||Motion.Holding)return;
            feedback.End(now);
            PlayEffect("act-finish.wav",settings.Sound,86);
        }

        private void CancelEnding()
        {
            if(feedback.Cancel())feedAudio.Stop();
        }

        private void UpdateActionSound(double now)
        {
            if(!Visible||HiddenForFullscreen||flow!=Flow.None||feedback.Ending)return;
            string cue=null,marker=null;
            if(ballPlay!=null&&ballPlay.Thrown)
            {
                double t=now-ballPlay.Launched;
                if(t<.21){cue="throw";marker="throw";}
                else if(t>=.56&&t<.72){cue="bounce";marker="bounce1";}
                else if(t>=.87&&t<BallPlay.Flight){cue="bounce";marker="bounce2";}
                else if(reaction!=null&&reaction.Kind==ReactionKind.Slip){cue="slip";marker="slip";}
                else if(t>=BallPlay.Flight+ballPlay.ChaseTime+BallPlay.Pickup*.51&&t<BallPlay.Flight+ballPlay.ChaseTime+BallPlay.Pickup)
                {cue="catch";marker="catch";}
            }
            else if(reaction!=null)
            {
                switch(reaction.Kind)
                {
                    case ReactionKind.SearchMiss:cue="search";break;
                    case ReactionKind.Pack:cue="pack";break;
                    case ReactionKind.Note:cue="note";break;
                    case ReactionKind.Decline:cue="guard";break;
                    default:cue="peek";break;
                }
                marker="reaction/"+reaction.Kind;
            }
            else if(idleRoutine.Active)
            {
                if(idleRoutine.Phase==IdleRoutine.Action.Stretch)cue="stretch";
                else if(idleRoutine.Phase==IdleRoutine.Action.Yawn)cue="yawn";
                else if(idleRoutine.Phase==IdleRoutine.Action.Doze)cue="doze";
                else cue="wake";
                marker="idle/"+cue;
            }
            else if(handDemo||Motion.Holding||Motion.Guarding||Motion.Poking||Motion.Landing)
            {
                if(Motion.Holding){cue="kick";marker="kick/"+Math.Min(1,(int)(Motion.KickPhase/1.9));}
                else if(Motion.Landing){cue="land";marker="land";}
                else if(Motion.Guarding){cue="guard";marker="guard";}
                else if(Motion.Poking){cue="poke";marker="poke/"+Motion.PokeStart;}
            }
            else if(parcelDemo!=null&&parcelDemo.Selected>0){cue="box";marker="boxes/"+parcelDemo.Selected;}
            if(feedback.Cue(marker)&&cue!=null)PlayActionSound(cue);
        }

        private void MoveRun(Point from,Point to,double t,bool running=true)
        {
            int dx=to.X-from.X,dy=to.Y-from.Y;
            double ease=t*t*t*(10+t*(-15+6*t));
            Location=new Point((int)Math.Round(from.X+dx*ease),(int)Math.Round(from.Y+dy*ease));
            double distance=Math.Sqrt((double)dx*dx+(double)dy*dy);
            ride=ease*distance/(Width*(running?.27:.37));
            Motion.RunDir=dx==0?(Motion.AskMirror?-1:1):(dx>0?1:-1);
            Motion.SpriteMirror=Motion.RunDir<0;
            double launch=Pulse(t,0,.21),brake=Pulse(t,.76,.24);
            Motion.ActionTilt=(float)(Motion.RunDir*(3.8*launch-3.1*brake));
            Motion.ActionSquash=(float)(.040*launch+.045*brake);
            Motion.ActionLift=(float)(.009*Math.Abs(Math.Sin(ride*Math.PI*2))*Math.Min(1,Math.Min(t*5,(1-t)*5)));
            if(t<.17&&assets.Start.Length>0)SetSprite(assets.Start,t/.17);
            else if(t>.81&&assets.Stop.Length>0)SetSprite(assets.Stop,(t-.81)/.19);
            else if(assets.Run.Length>0)SetSprite(assets.Run,ride%1,true);
            else{Motion.RunAmount=1;Motion.RunPhase=ride;}
            int step=(int)(ride*2);
            if(step!=lastStep&&t>.055&&t<.91)
            {
                lastStep=step;
                PlayEffect("脚步.wav",settings.Steps,55);
            }
            RenderNow(true);
        }

        private static double Pulse(double time,double start,double duration)
        {
            double phase=(time-start)/duration;
            return phase<=0||phase>=1?0:Math.Sin(Math.PI*phase);
        }

        private void SetSprite(Bitmap[] bank,double progress,bool loop=false)
        {
            if(bank.Length==0){Motion.Sprite=Motion.NextSprite=null;Motion.SpriteMix=0;return;}
            double slot=Math.Max(0,Math.Min(1,progress))*bank.Length;
            int first=Math.Min(bank.Length-1,(int)slot);
            int second=loop?(first+1)%bank.Length:Math.Min(first+1,bank.Length-1);
            Motion.Sprite=bank[first];Motion.NextSprite=second==first?null:bank[second];
            Motion.SpriteMix=(float)ActionFeedback.Ease(slot-first);
        }

        private void ClearPose()
        {
            Motion.RunAmount=0;Motion.Sprite=Motion.NextSprite=null;Motion.SpriteMix=0;Motion.AskPose=false;Motion.FeedLaugh=-1;
            Motion.ActionTilt=Motion.ActionSquash=Motion.ActionLift=0;
            foodFlight=-1;
        }

        private void UpdateFlow()
        {
            double elapsed=Now-flowStart;
            Motion.Update(Now,false,assets.Duration,assets.BlinkCount/assets.BlinkFps);
            switch(flow)
            {
                case Flow.RunIn:
                case Flow.RunBack:
                case Flow.RunOut:
                    if(flow!=Flow.RunIn&&elapsed<.12)return;
                    double distance=Math.Sqrt(Math.Pow(flowTo.X-flowFrom.X,2)+Math.Pow(flowTo.Y-flowFrom.Y,2));
                    double duration=Math.Min(3.2,.26+distance/470);
                    double t=Math.Min(1,(elapsed-(flow==Flow.RunIn?0:.12))/duration);
                    MoveRun(flowFrom,flowTo,t);
                    if(t<1)return;
                    ClearPose();feedAudio.Stop();
                    if(flow==Flow.RunIn){flow=Flow.Arrive;flowStart=Now;RenderNow(true);}
                    else if(flow==Flow.RunBack)Park();
                    else {Hide();flow=Flow.RunPark;flowStart=Now;}
                    break;
                case Flow.Arrive:
                    if(elapsed>=.13)EnterAsk();
                    break;
                case Flow.Ask:
                    if(demoActive&&elapsed>=1.05){ConfirmFeed();break;}
                    RenderNow(false);
                    break;
                case Flow.Decline:
                    if(elapsed>=.53){reaction=null;StartReturn();}
                    else RenderNow(false);
                    break;
                case Flow.Eat:
                    UpdateEat(elapsed);
                    break;
                case Flow.Waiting:
                    if(deletion!=FeedResult.Pending)FinishEat();
                    else if(elapsed>=8&&!waitNotice)
                    {waitNotice=true;bubble="Windows 仍在处理\n可从右键菜单收起提示";RenderNow(true);}
                    break;
                case Flow.Laugh:
                    double laughLength=assets.IsPreview?assets.Duration:LaughDuration;
                    Motion.FeedLaugh=(assets.IsPreview?0:LaughStart)+elapsed;
                    Motion.FeedLaughOpacity=Math.Max(0,Math.Min(1,Math.Min(elapsed/.16,(laughLength-elapsed)/.32)));
                    RenderNow(false);
                    if(elapsed>=laughLength)StartReturn();
                    break;
                case Flow.Failure:
                    if(elapsed>=2)StartReturn();
                    break;
                case Flow.RunPark:
                    if(elapsed>=.31)Park();
                    break;
            }
        }

        private void Park()
        {
            bool wasDemo=demoActive;demoActive=false;demoSnack=null;RemoveDemoTarget();
            bool celebrate=feedEnding;feedEnding=false;
            reaction=null;
            flow=Flow.None;Location=standSpot;bubble="";pending.Clear();Motion.Stop();ClearPose();
            idleRoutine.Cancel(Now);
            Motion.LandingStart=Now;
            TopMost=settings.OnTop;
            if(foodIcon!=null){foodIcon.Dispose();foodIcon=null;}
            if(!testing)CheckFullscreen(true);
            if(!HiddenForFullscreen){Show();if(celebrate)FinishAction(Now);RenderNow(true);}
            if(!wasDemo)Save();
        }

        private void StartReturn()
        {
            RemoveDemoTarget();
            if(flow==Flow.Laugh)feedAudio.Stop();
            CloseQuestion();flowFrom=Location;flowStart=Now;bubble="";ClearPose();lastStep=-1;
            if(droppedHere){Park();return;}
            if(DesktopTarget){flowTo=standSpot;flow=Flow.RunBack;}
            else{flowTo=new Point(stage.Right+1,Location.Y);flow=Flow.RunOut;}
            RenderNow(true);
        }

        private void EnterAsk()
        {
            flow=Flow.Ask;flowStart=Now;askMode=true;
            UpdateQuestionText();
            Motion.AskPose=true;
            Motion.AskAngle=DesktopTarget?FeedPointing.Aim(feedTarget,Location,Size,Motion.AskMirror):0;
            OpenQuestion();
            RenderNow(true);
            if(pending.Count>1&&!testing)BeginInvoke(new Action(ReviewSelection));
        }

        private void UpdateQuestionText()
        {
            if(demoActive){bubble=demoSnack==null?"演示 · 样例文件\n正在示范投喂":"试玩 · "+demoSnack.Label+"\n马上开吃";return;}
            string name=Path.GetFileName(pending[0].TrimEnd('\\','/'));
            if(name.Length>22)name=name.Substring(0,20)+"…";
            bubble=pending.Count==1?"是这个吗？\n"+name:"是这 "+pending.Count+" 个吗？";
            if(droppedHere)bubble+="\n也可以双击我";
        }

        private void ReviewSelection()
        {
            if(flow!=Flow.Ask||HiddenForFullscreen||selectionReviewed||review!=null||pending.Count<2)return;
            using(var dialog=new ReviewFeedWindow(pending))
            {
                review=dialog;
                DialogResult result=dialog.ShowDialog(this);
                review=null;
                if(exiting||disposing||IsDisposed||flow!=Flow.Ask)return;
                if(result!=DialogResult.OK){CancelFeed();return;}
                if(!ApplySelection(dialog.SelectedPaths))return;
            }
            ConfirmFeed();
        }

        private bool ApplySelection(IEnumerable<string> selected)
        {
            var allowed=new HashSet<string>(selected,StringComparer.OrdinalIgnoreCase);
            var folders=new HashSet<string>(pending.FindAll(Directory.Exists),StringComparer.OrdinalIgnoreCase);
            if(ReviewFeedWindow.HasFolderConflict(pending,folders,allowed))
            {
                bubble="要保留子文件\n请同时取消勾选其上级文件夹";
                RenderNow(true);return false;
            }
            pending.RemoveAll(delegate(string path){return !allowed.Contains(path);});
            selectionReviewed=true;
            folderConfirmation=pending.Exists(Directory.Exists);
            if(pending.Count==0){CancelFeed();return false;}
            if(foodIcon!=null)foodIcon.Dispose();
            foodIcon=DesktopIcons.FileIcon(pending[0]);
            UpdateQuestionText();RenderNow(true);
            return true;
        }

        private void ConfirmFeed()
        {
            if(flow!=Flow.Ask)return;
            if(!testing&&pending.Count>1&&!selectionReviewed){ReviewSelection();return;}
            if(review!=null)return;
            if(!demoActive&&activeIdentity!=null&&pending.Exists(delegate(string path){return !activeIdentity.Matches(path);}))
            {
                if(!CompleteActiveRequest()){ShowQueueFailure();return;}
                ShowFailure("文件已变化或无法核对\n请重新选择要投喂的文件");
                return;
            }
            if(folderConfirmation&&!armed)
            {
                armed=true;bubble="里面的文件也会一起移动。\n确定要投喂文件夹吗？";
                RenderNow(true);return;
            }
            foodOrigin=DesktopTarget?new PointF(feedTarget.X,feedTarget.Y):
                new PointF(Left+previewCenter.X,Top+previewCenter.Y);
            Size sprite=SizeFor(settings.Scale);
            Rectangle originArea=Rectangle.Round(new RectangleF(foodOrigin.X-29,foodOrigin.Y-51,58,80));
            flightBounds=Rectangle.Union(new Rectangle(questionBody,sprite),originArea);
            RemoveDemoTarget();
            CloseQuestion();bubble="";Motion.AskPose=false;
            Motion.SpriteMirror=Motion.AskMirror;
            flow=Flow.Eat;flowStart=Now;chewed=false;swallowed=false;patPlayed=false;
            UpdateEat(0);
        }

        private void UpdateEat(double elapsed)
        {
            int frame=elapsed<.13?0:elapsed<.25?1:elapsed<.50?2:elapsed<.67?3:elapsed<.87?4:5;
            double edge=frame==0?.13:frame==1?.25:frame==2?.50:frame==3?.67:frame==4?.87:1.15;
            double blend=frame<5?ActionFeedback.Ease((elapsed-edge+.055)/.055):0;
            if(assets.Eat.Length>0)SetSprite(assets.Eat,(frame+Math.Min(.999,blend))/assets.Eat.Length);
            foodFlight=elapsed<=.62?Math.Max(0,(elapsed-.18)/.44):-1;
            double gulp=Pulse(elapsed,.62,.23),pat=Pulse(elapsed,.87,.23);
            Motion.ActionTilt=(float)((Motion.AskMirror?-1:1)*(-1.7*gulp+1.1*pat));
            Motion.ActionSquash=(float)(-.024*gulp+.041*pat);
            if(!chewed&&elapsed>=.26){chewed=true;PlayEffect("咀嚼.wav",settings.Bites,95);}
            if(!swallowed&&elapsed>=.63)
            {
                swallowed=true;
                if(!demoActive&&!CompleteActiveRequest()){ShowQueueFailure();return;}
                PlayEffect("吞咽.wav",settings.Bites,85);
                if(demoActive)deletion=FeedResult.Recycled;
                else StartFileOperation();
            }
            if(!patPlayed&&elapsed>=.90){patPlayed=true;PlayEffect("拍肚.wav",settings.Bites,68);}
            RenderNow(true);
            if(elapsed<1.15)return;
            ClearPose();
            if(deletion!=FeedResult.Pending)FinishEat();
            else{flow=Flow.Waiting;flowStart=Now;bubble="还在嚼…";RenderNow(true);}
        }

        private void StartFileOperation()
        {
            string[] paths=pending.ToArray();deletion=FeedResult.Pending;
            FeedIdentity identity=activeIdentity;
            processingCount=paths.Length;fileOperationRunning=true;
            movedCount=failedCount=0;historyWriteFailed=waitNotice=false;
            FeedHistory destination=testing?new FeedHistory(Path.GetDirectoryName(testPocket),testPocket):history;
            Thread worker=new Thread(delegate()
            {
                bool pocket=false;
                var reported=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                Action<FeedEntry> report=delegate(FeedEntry row)
                {
                    reported.Add(row.Original);
                    if(!destination.Record(row))historyWriteFailed=true;
                    if(row.Status==FeedStatus.Recycled||row.Status==FeedStatus.Pocket||row.Status==FeedStatus.Included)
                        movedCount++;
                    else failedCount++;
                    pocket|=row.Status==FeedStatus.Pocket;
                };
                try {Feeder.Feed(paths,destination.PocketRoot,report,identity);}
                catch(Exception)
                {
                    // Report the incomplete batch without repeating a possibly committed move.
                    foreach(string path in paths)
                        if(!reported.Contains(path))
                            report(new FeedEntry(path,FeedStatus.Unknown,"","批次中止，尚未确认文件去向"));
                }
                deletion=failedCount==0?(pocket?FeedResult.Pocket:FeedResult.Recycled):
                    movedCount==0?FeedResult.Failed:FeedResult.Partial;
            });
            worker.SetApartmentState(ApartmentState.STA);worker.IsBackground=true;worker.Start();
        }

        private void FinishEat()
        {
            if(!demoActive)
            {
                fileOperationRunning=false;
                if(closeAfterWork){Close();return;}
            }
            if(!demoActive&&recentFeed!=null&&!recentFeed.IsDisposed)recentFeed.RefreshRows();
            if(demoActive){BeginFeedLaugh(demoSnack==null?"演示 · 吃饱啦":demoSnack.Reply);return;}
            string recordNote=historyWriteFailed?"\n部分记录未能保存":"\n详见「最近投喂」";
            if(deletion==FeedResult.Failed)
            {ShowFailure("咬不动它…"+recordNote);return;}
            if(deletion==FeedResult.Partial)
            {ShowFailure("已移动 "+movedCount+" 项，"+failedCount+" 项未确认"+recordNote);return;}
            bubble=deletion==FeedResult.Pocket?"先放进奶蛙口袋了":"";
            if(historyWriteFailed)bubble="文件已移动，记录保存失败";
            BeginFeedLaugh(bubble);
        }

        private void BeginFeedLaugh(string message)
        {
            feedEnding=true;
            bubble=message;flow=Flow.Laugh;flowStart=Now;
            Motion.FeedLaugh=assets.IsPreview?0:LaughStart;Motion.FeedLaughOpacity=0;
            PlayEffect("投喂笑声.wav",settings.Sound,100);
            RenderNow(true);
        }

        private void ShowFailure(string message)
        {
            CloseQuestion();ClearPose();bubble=message;flow=Flow.Failure;flowStart=Now;RenderNow(true);
        }

        private void CancelFeed()
        {
            if(flow!=Flow.Ask&&flow!=Flow.RunIn&&flow!=Flow.Arrive)return;
            if(review!=null){review.DialogResult=DialogResult.Cancel;return;}
            if(!CompleteActiveRequest()){ShowQueueFailure();return;}
            bool duringApproach=flow==Flow.RunIn||flow==Flow.Arrive;
            PlayEffect("取消.wav",settings.Bites,75);
            if(duringApproach){Park();return;}
            feedEnding=true;
            CloseQuestion();ClearPose();bubble="";
            reaction=new PetReaction(ReactionKind.Decline,Now,Motion.AskMirror?-1:1);
            flow=Flow.Decline;flowStart=Now;RenderNow(true);
        }

        private void ReturnHome(){if(flow!=Flow.None)return;StopExtras();StopHandDemo();idleRoutine.Cancel(Now);CloseBallPlay();Home();if(!testing)CheckFullscreen(true);if(!HiddenForFullscreen){Show();RenderNow(true);}Save();}
        private Size SizeFor(int scale){return new Size(assets.Width*scale/100,assets.Height*scale/100);}
        internal void SetSize(int scale)
        {
            if(flow!=Flow.None)return;
            StopExtras();
            CloseBallPlay();
            int center=Left+Width/2,bottom=Top+Height;settings.Scale=Math.Max(50,Math.Min(150,scale));ClientSize=SizeFor(settings.Scale);
            Location=new Point(center-Width/2,bottom-Height);KeepVisible();RenderNow(true);Save();UpdateMenu();
        }
        internal void Home()
        {
            Rectangle area=Screen.FromPoint(Cursor.Position).WorkingArea;
            Location=new Point(area.Right-Width-24,area.Bottom-Height+(int)(12*settings.Scale/100.0));KeepVisible();
        }
        internal static Point Clamp(Point p,Size size,Rectangle area,int allowance)
        {return new Point(Math.Max(area.Left,Math.Min(p.X,area.Right-size.Width)),Math.Max(area.Top,Math.Min(p.Y,area.Bottom-size.Height+allowance)));}
        private void KeepVisible(){Location=Clamp(Location,Size,Screen.FromRectangle(Bounds).WorkingArea,(int)(12*settings.Scale/100.0));}
        private void Save(){if(testing)return;Point position=strollHome??(ballPlay!=null?ballPlay.Home:flow==Flow.None?Location:standSpot);settings.X=position.X;settings.Y=position.Y;settings.Save();}

        private void OnDrop(IntPtr handle)
        {
            if(assets.IsPreview){Native.DragFinish(handle);return;}
            List<string> paths=new List<string>();
            try
            {
                uint count=Native.DragQueryFile(handle,0xFFFFFFFF,null,0);
                for(uint i=0;i<count;i++)
                {
                    uint length=Native.DragQueryFile(handle,i,null,0);
                    if(length==0)continue;
                    StringBuilder name=new StringBuilder((int)length+1);
                    if(Native.DragQueryFile(handle,i,name,length+1)>0)paths.Add(name.ToString());
                }
            }
            finally {Native.DragFinish(handle);}
            if(paths.Count==0)return;
            if(inbox==null&&flow==Flow.None&&!HiddenForFullscreen)
                StartFeed(paths,true,false,Cursor.Position);
            else if(inbox!=null&&inbox.Submit(paths,Cursor.Position,true))
            {
                lastQueueCount=Math.Max(0,inbox.Pending().Length-(activeQueueEntry==null?0:1));
                UpdateQueueCaption();
                if(flow!=Flow.None||HiddenForFullscreen||fileOperationRunning||lastQueueCount>1)
                    NotifyQueue("拖入的 "+paths.Count+" 项已排队，共 "+lastQueueCount+" 批等待确认。");
            }
            else NotifyQueue("没有成功加入投喂队列。");
        }

        private void CancelFood(){CancelFeed();}

        internal void VerifyOperationFixes(string folder,Action<bool,string> check)
        {
            string root=Path.Combine(folder,"user-flow-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            string selected=Path.Combine(root,"selected.txt"),original=Path.Combine(root,"old-selected.txt");
            File.WriteAllText(selected,"original");
            Point station=Location;
            StartFeed(new[]{selected},true,false,station);
            File.Move(selected,original);File.WriteAllText(selected,"replacement");
            ConfirmFeed();
            check(flow==Flow.Failure&&File.Exists(original)&&File.ReadAllText(selected)=="replacement"&&
                bubble.Contains("重新选择"),"changed item returns an actionable prompt before any move");
            flowStart=Now-3;UpdateFlow();

            StartFeed(new[]{selected},true,false,station);
            ConfirmFeed();
            string newer=Path.Combine(root,"previous-replacement.txt");
            File.Move(selected,newer);File.WriteAllText(selected,"newer replacement");
            UpdateEat(.65);
            Stopwatch wait=Stopwatch.StartNew();
            while(deletion==FeedResult.Pending&&wait.Elapsed.TotalSeconds<12){Application.DoEvents();Thread.Sleep(20);}
            UpdateEat(1.2);
            check(deletion==FeedResult.Failed&&File.ReadAllText(selected)=="newer replacement",
                "worker rechecks the item before moving it after the animation");
            flowStart=Now-3;UpdateFlow();

            string parent=Path.Combine(root,"folder");
            Directory.CreateDirectory(parent);
            string child=Path.Combine(parent,"keep.txt");
            File.WriteAllText(child,"keep");
            using(var dialog=new ReviewFeedWindow(new[]{parent,child}))
            {
                var box=(CheckedListBox)dialog.Controls[0];
                box.SetItemChecked(1,false);
                check(!((Button)dialog.AcceptButton).Enabled&&File.Exists(child),"review prevents a parent from carrying an unchecked child");
                box.SetItemChecked(0,false);
                box.SetItemChecked(1,true);
                check(((Button)dialog.AcceptButton).Enabled,"review allows the child by itself after the parent is unchecked");
            }

            var requests=new FeedInbox(root);
            check(requests.Submit(new[]{selected},station,true),"queue persists an unanswered request");
            using(var fresh=new PetWindow(assets,true))
            {
                fresh.Show();Application.DoEvents();
                fresh.inbox=requests;fresh.firstBatchAt=fresh.Now-1;
                fresh.PollInbox();
                check(fresh.flow==Flow.Ask&&fresh.activeQueueEntry!=null&&requests.Pending().Length==1,
                    "presenting a request leaves it on disk until the decision");
                fresh.Close();
            }
            using(var fresh=new PetWindow(assets,true))
            {
                fresh.Show();Application.DoEvents();
                fresh.inbox=new FeedInbox(root);fresh.firstBatchAt=fresh.Now-1;
                fresh.PollInbox();
                check(fresh.flow==Flow.Ask&&fresh.pending[0]==selected,"reopening restores pending confirmation");
                fresh.CancelFeed();
                check(fresh.inbox.Pending().Length==0&&File.Exists(selected),"explicit cancellation clears only the queued request");
                fresh.Close();
            }
            StartFeed(new[]{selected},false,false,station);
            check(flow==Flow.RunIn,"request starts approaching before asking");
            CancelFood();
            check(flow==Flow.None&&Location==station&&File.Exists(selected),"tray can cancel a mistaken feed before arrival");

            StartFeed(new[]{selected},true,false,station);
            CloseQuestion();flow=Flow.Waiting;fileOperationRunning=true;deletion=FeedResult.Pending;
            HideProcessing();
            check(flow==Flow.None&&workerParked&&fileOperationRunning&&Location==station,
                "a slow operation can be tucked away while the pet returns to idle");
            deletion=FeedResult.Recycled;
            CompleteParkedOperation();
            check(!fileOperationRunning&&!workerParked,"queue can continue once Windows responds");
        }

        internal void VerifyFeed(string sample,string outputFolder,Action<bool,string> check)
        {
            testPocket=Path.Combine(outputFolder,"pocket");
            Point origin=Location;
            Rectangle screen=Screen.FromPoint(origin).WorkingArea;
            Point target=new Point(screen.Left+screen.Width/3,screen.Top+screen.Height/2);
            StartFeed(new[]{sample},false,true,target);
            check(flow==Flow.RunIn&&Location==origin,"desktop route begins at standing position");
            flowStart=Now-4;UpdateFlow();
            check(flow==Flow.Arrive&&Motion.Sprite==null,"desktop approach ends in standing pose");
            flowStart=Now-1;UpdateFlow();
            check(flow==Flow.Ask&&questionBody!=origin,"desktop route parks alongside the icon");
            CheckPointing(target,check);
            using(Bitmap shot=Renderer.Render(assets,Motion,settings.Scale))
            using(Bitmap posed=WithQuestion(shot))
                posed.Save(Path.Combine(outputFolder,"feed-confirmation.png"),ImageFormat.Png);
            check(askYes.Width>=72&&askYes.Height>=30&&askNo.Width>=72,"confirmation buttons have 72 x 30 hit targets");
            CancelFeed();check(flow==Flow.Decline,"declining a desktop file animates before returning");
            flowStart=Now-.7;UpdateFlow();check(flow==Flow.RunBack&&flowTo==origin,"desktop cancellation follows return route");
            flowStart=Now-4;UpdateFlow();
            check(flow==Flow.None&&Location==origin&&!Motion.Resting,"desktop return ends standing at the same point");

            foreach(Point icon in new[]{new Point(screen.Left+14,screen.Top+20),new Point(screen.Right-14,screen.Top+20)})
            {
                StartFeed(new[]{sample},false,true,icon);
                flowStart=Now-4;UpdateFlow();
                flowStart=Now-1;UpdateFlow();
                CheckPointing(icon,check);
                CancelFeed();flowStart=Now-.7;UpdateFlow();flowStart=Now-4;UpdateFlow();
                check(Location==origin&&flow==Flow.None,"edge target restores stand position");
            }

            StartFeed(new[]{sample},false,false,target);
            check(flow==Flow.RunIn&&Right==stage.Left,"folder route enters from the left edge");
            flowStart=Now-4;UpdateFlow();
            flowStart=Now-1;UpdateFlow();
            check(flow==Flow.Ask,"folder route stops to confirm");
            Point preview=Point.Round(new PointF(Left+previewCenter.X,Top+previewCenter.Y));
            CheckPointing(preview,check);
            using(Bitmap shot=Renderer.Render(assets,Motion,settings.Scale))
            using(Bitmap posed=WithQuestion(shot))
                posed.Save(Path.Combine(outputFolder,"folder-confirmation.png"),ImageFormat.Png);
            CancelFeed();flowStart=Now-.7;UpdateFlow();check(flow==Flow.RunOut&&flowTo.X>stage.Right,"folder cancellation exits to the right");
            flowStart=Now-4;UpdateFlow();
            check(flow==Flow.RunPark&&!Visible,"folder route stays hidden offscreen");
            flowStart=Now-1;UpdateFlow();
            check(flow==Flow.None&&Visible&&Location==origin&&!Motion.Resting,"folder route becomes visible at original position");

            StartFeed(new[]{sample},true,false,target);
            check(flow==Flow.Ask&&questionBody==origin,"drop asks in place");
            ConfirmFeed();check(flow==Flow.Eat&&File.Exists(sample),"confirmation begins animation before touching the file");
            UpdateEat(.32);
            check(foodFlight>0&&Motion.Sprite==assets.Eat[2]&&File.Exists(sample),"icon flies into open mouth");
            UpdateEat(.65);
            Stopwatch timeout=Stopwatch.StartNew();
            while(deletion==FeedResult.Pending&&timeout.Elapsed.TotalSeconds<15){Application.DoEvents();Thread.Sleep(20);}
            check((deletion==FeedResult.Recycled||deletion==FeedResult.Pocket)&&!File.Exists(sample),
                "disposable sample was "+deletion+" after the swallow");
            if(deletion==FeedResult.Pocket)
            {
                string manifest=Directory.GetFiles(testPocket,"manifest.txt",SearchOption.AllDirectories)[0];
                string[] entry=File.ReadAllLines(manifest);
                check(entry[0]==sample&&File.ReadAllText(entry[1])=="Naiwa disposable test file",
                    "pocket manifest names the source and preserves the file contents");
            }
            UpdateEat(1.2);check(flow==Flow.Laugh&&Motion.FeedLaugh>=0,"a successful swallow starts the synchronized laugh");
            flowStart=Now-4;UpdateFlow();
            check(flow==Flow.None&&Location==origin&&!Motion.Resting,"drop feeding finishes standing in place");

            // Exercise the full success path for both right-click routes with disposable files.
            foreach(bool visible in new[]{true,false})
            {
                string route=visible?"desktop":"folder";
                string file=Path.Combine(outputFolder,route+"-"+Guid.NewGuid().ToString("N")+".txt");
                File.WriteAllText(file,"Naiwa "+route+" test");
                StartFeed(new[]{file},false,visible,target);
                flowStart=Now-4;UpdateFlow();
                flowStart=Now-1;UpdateFlow();
                PointF shownIcon=visible?new PointF(target.X,target.Y):
                    new PointF(Left+previewCenter.X,Top+previewCenter.Y);
                ConfirmFeed();
                check(flow==Flow.Eat&&File.Exists(file),route+" confirms before eating");
                check(FoodPosition(0,SizeFor(settings.Scale)).Equals(shownIcon)&&flightBounds.Contains(Point.Round(shownIcon)),
                    route+" flight begins exactly at the pointed icon");
                UpdateEat(.40);
                Point middle=Point.Round(FoodPosition(.5,SizeFor(settings.Scale)));
                check(flightBounds.Contains(middle)&&foodFlight>0&&File.Exists(file),route+" flight is visible before moving the file");
                using(Bitmap sprite=Renderer.Render(assets,Motion,settings.Scale))
                using(Bitmap flight=WithFood(sprite))
                    flight.Save(Path.Combine(outputFolder,route+"-flight.png"),ImageFormat.Png);
                UpdateEat(.65);
                check(!flightExpanded&&Location==questionBody&&ClientSize==SizeFor(settings.Scale),
                    route+" restores the body window when the icon reaches the mouth");
                Stopwatch wait=Stopwatch.StartNew();
                while(deletion==FeedResult.Pending&&wait.Elapsed.TotalSeconds<12){Application.DoEvents();Thread.Sleep(20);}
                UpdateEat(1.2);
                check(flow==Flow.Laugh&&!File.Exists(file),route+" swallows and then laughs");
                flowStart=Now-4;UpdateFlow();
                check(flow==(visible?Flow.RunBack:Flow.RunOut)&&Motion.Sprite==null&&Motion.FeedLaugh<0,
                    route+" stands before its return run");
                flowStart=Now-4;UpdateFlow();
                if(!visible){flowStart=Now-1;UpdateFlow();}
                check(flow==Flow.None&&Location==origin&&Visible&&!Motion.Resting&&Motion.Sprite==null,
                    route+" completes at the original standing position");
            }
            string held=Path.Combine(outputFolder,"held-"+Guid.NewGuid().ToString("N")+".txt");
            string accepted=Path.Combine(outputFolder,"accepted-"+Guid.NewGuid().ToString("N")+".txt");
            File.WriteAllText(held,"protected");File.SetAttributes(held,FileAttributes.ReadOnly);
            File.WriteAllText(accepted,"disposable");
            StartFeed(new[]{held,accepted},true,false,target);
            ConfirmFeed();UpdateEat(.65);
            Stopwatch partialWait=Stopwatch.StartNew();
            while(deletion==FeedResult.Pending&&partialWait.Elapsed.TotalSeconds<12){Application.DoEvents();Thread.Sleep(20);}
            UpdateEat(1.2);
            check(flow==Flow.Failure&&deletion==FeedResult.Partial&&movedCount==1&&failedCount==1&&
                File.Exists(held)&&!File.Exists(accepted)&&bubble.Contains("已移动 1 项"),
                "partial success reports separate counts and preserves the protected file");
            File.SetAttributes(held,FileAttributes.Normal);
            flowStart=Now-3;UpdateFlow();
            check(flow==Flow.None&&Location==origin&&!Motion.Resting,"partial success returns to standing");
        }

        internal static void VerifyHistory(string outputFolder,Action<bool,string> check)
        {
            string root=Path.Combine(outputFolder,"history-"+Guid.NewGuid().ToString("N"));
            string pocket=Path.Combine(root,"pocket"), originals=Path.Combine(root,"originals");
            Directory.CreateDirectory(originals);
            var book=new FeedHistory(root,pocket);
            string kept=Path.Combine(originals,"只读.txt"), moved=Path.Combine(originals,"可移动.txt");
            File.WriteAllText(kept,"keep");File.SetAttributes(kept,FileAttributes.ReadOnly);
            File.WriteAllText(moved,"move");
            List<FeedEntry> batch=Feeder.Feed(new[]{kept,moved},pocket,delegate(FeedEntry row){book.Record(row);});
            check(batch.Count==2&&batch[0].Status==FeedStatus.Kept&&File.ReadAllText(kept)=="keep",
                "batch history records a protected file kept in place");
            check((batch[1].Status==FeedStatus.Pocket||batch[1].Status==FeedStatus.Recycled)&&!File.Exists(moved),
                "batch records a separate success without moving the protected item");
            File.SetAttributes(kept,FileAttributes.Normal);

            string original=Path.Combine(originals,"还原 冲突.txt");
            string folder=Path.Combine(pocket,"legacy-pocket"), contents=Path.Combine(folder,"contents");
            Directory.CreateDirectory(contents);
            string stored=Path.Combine(contents,Path.GetFileName(original));
            File.WriteAllText(stored,"original payload");
            File.WriteAllLines(Path.Combine(folder,"manifest.txt"),new[]{original,stored});
            string warning;
            List<FeedEntry> rows=new FeedHistory(root,pocket).Read(out warning);
            FeedEntry recovered=rows.Find(delegate(FeedEntry row){return row.Stored==stored;});
            check(warning.Length==0&&rows.Count==3&&recovered!=null&&recovered.Status==FeedStatus.Pocket,
                "history survives reopening and imports a pre-existing pocket manifest");
            File.WriteAllText(original,"new file at original path");
            check(!book.Restore(recovered,out warning)&&File.ReadAllText(original)=="new file at original path"&&
                File.ReadAllText(stored)=="original payload","restore refuses an existing file without changing either file");
            File.Move(original,Path.Combine(originals,"同名备份.txt"));
            check(book.Restore(recovered,out warning)&&File.ReadAllText(original)=="original payload"&&!File.Exists(stored),
                "one-click restore moves the original contents back");
            rows=new FeedHistory(root,pocket).Read(out warning);
            recovered=rows.Find(delegate(FeedEntry row){return row.Stored==stored;});
            check(recovered!=null&&recovered.Status==FeedStatus.Restored&&rows.Count==3,
                "restored state replaces the pocket row and persists");
            using(var recent=new RecentFeedWindow(book))
            {
                recent.Show();Application.DoEvents();
                check(recent.Visible&&recent.Text.Contains("最近投喂"),"recent feeds window opens with stored history");
                recent.Close();
            }
        }

        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        private static extern int SHParseDisplayName(string name,IntPtr context,out IntPtr id,uint attrs,IntPtr got);
        [DllImport("shell32.dll")]
        private static extern int SHCreateShellItemArrayFromIDLists(uint count,IntPtr[] id,
            [MarshalAs(UnmanagedType.Interface)]out IFeedShellItems items);

        internal void VerifyBatchInbox(string outputFolder,Action<bool,string> check)
        {
            string root=Path.Combine(outputFolder,"queue-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var testInbox=new FeedInbox(root);
            var files=new List<string>();
            var writers=new List<Process>();
            for(int i=0;i<5;i++)
            {
                string path=Path.Combine(root,"request "+i+".txt");
                File.WriteAllText(path,"disposable sample");
                files.Add(path);
                writers.Add(Process.Start(new ProcessStartInfo(Application.ExecutablePath,
                    "--inbox-test-writer \""+root+"\" \""+path+"\""){UseShellExecute=false,CreateNoWindow=true}));
            }
            foreach(Process writer in writers)
            {
                using(writer)check(writer.WaitForExit(8000)&&writer.ExitCode==0,"concurrent sender saves a request before the pet starts");
            }
            string[] queued=testInbox.Pending();
            check(queued.Length==5,"five concurrent writers leave five independent requests");
            var received=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string job in queued)
            {
                FeedRequest entry=testInbox.Take(job);
                if(entry!=null&&entry.Paths.Length==1)received.Add(entry.Paths[0]);
            }
            check(received.SetEquals(files)&&testInbox.Pending().Length==0,"cold queue delivers all five requests exactly once");

            bool startRequested=false;
            var verb=new ShellFeedVerb(delegate{},testInbox,delegate{startRequested=true;});
            IFeedShellItems selection=null;
            var ids=new IntPtr[2];
            try
            {
                check(SHParseDisplayName(files[0],IntPtr.Zero,out ids[0],0,IntPtr.Zero)==0&&
                      SHParseDisplayName(files[1],IntPtr.Zero,out ids[1],0,IntPtr.Zero)==0&&
                      SHCreateShellItemArrayFromIDLists(2,ids,out selection)==0&&selection!=null,
                    "Windows constructs a real two-file Shell selection");
                check(verb.SetSelection(selection)==0&&verb.Execute()==0&&startRequested,
                    "Explorer verb prepares one request and asks the pet to start");
            }
            finally
            {
                if(selection!=null)Marshal.ReleaseComObject(selection);
                foreach(IntPtr id in ids)if(id!=IntPtr.Zero)Marshal.FreeCoTaskMem(id);
            }
            queued=testInbox.Pending();
            FeedRequest batch=queued.Length==1?testInbox.Take(queued[0]):null;
            check(batch!=null&&batch.Paths.Length==2&&batch.Paths[0]==files[0]&&batch.Paths[1]==files[1],
                "right-click two-file selection becomes one review batch");

            Point original=Location;
            StartFeed(new[]{files[2]},true,false,original);
            check(testInbox.Submit(new[]{files[3]},original,true)&&testInbox.Pending().Length==1&&flow==Flow.Ask,
                "busy pet preserves a dropped batch while awaiting the current decision");
            CancelFeed();flowStart=Now-.7;UpdateFlow();
            batch=testInbox.Take(testInbox.Pending()[0]);
            check(batch!=null&&batch.Drop&&batch.Paths.Length==1&&batch.Paths[0]==files[3],"waiting drag stays an in-place confirmation request");

            StartFeed(new[]{files[0],files[1]},true,false,original);
            ApplySelection(new[]{files[1]});
            check(flow==Flow.Ask&&pending.Count==1&&pending[0]==files[1]&&selectionReviewed,"review filters out an unchecked file before confirmation");
            ConfirmFeed();UpdateEat(.65);
            Stopwatch wait=Stopwatch.StartNew();
            while(deletion==FeedResult.Pending&&wait.Elapsed.TotalSeconds<12){Application.DoEvents();Thread.Sleep(20);}
            check(File.Exists(files[0])&&!File.Exists(files[1]),"only the reviewed file moves; the unchecked file is untouched");
            UpdateEat(1.2);flowStart=Now-4;UpdateFlow();
            check(flow==Flow.None&&Location==original,"reviewed batch finishes in the standing position");
        }

        internal void VerifyMemes(string folder,Action<bool,string> check)
        {
            if(!testing)throw new InvalidOperationException();
            Point original=Location;
            Size size=ClientSize;
            testTime=2;
            try
            {
                var demos=((ToolStripMenuItem)menu.Items["actionDemos"]).DropDownItems;
                var memes=((ToolStripMenuItem)demos["memes"]).DropDownItems;
                check(assets.DanceFrames.Length==DanceScore.Frames,"all reference-based basketball dance frames load");
                memes["basketballDance"].PerformClick();
                check(dance!=null&&Location==original,"basketball dance starts at its current stand");
                var choreography=dance;
                check(Math.Abs(choreography.Duration-60d*BasketballDance.Beats/112)<.000001,"the dance clock follows the selected BPM");
                check(DanceScore.Lift(19.8)>25&&DanceScore.Lift(28.5)>45&&DanceScore.Lift(32)==0,
                    "both jump accents peak independently and settle to the floor");
                check(DanceScore.Cross(21)>.9&&DanceScore.Cross(22.8)<-.5&&DanceScore.Shoulder(13.2)>1,
                    "the hips, cross-step and shoulder accent have distinct key poses");
                testTime=choreography.Started+choreography.Duration*.34;
                TickWithForeground(IntPtr.Zero);
                check(lastVisual.Contains("/dance/")&&dance!=null,"basketball routine draws during its beat sequence");
                using(Bitmap frame=Renderer.Render(assets,Motion,100,reactionNow:Now,dance:dance))
                    frame.Save(Path.Combine(folder,"basketball-dance.png"),ImageFormat.Png);
                using(Bitmap frame=Renderer.Render(assets,Motion,100,reactionNow:choreography.Started+choreography.Duration*.94,dance:dance))
                    frame.Save(Path.Combine(folder,"basketball-finish.png"),ImageFormat.Png);
                testTime=choreography.Started+choreography.Duration+.01;
                TickWithForeground(IntPtr.Zero);
                check(dance==null&&feedback.Ending,"finishing the dance takes away the basketball and plays the short laugh");
                AdvanceTestTime(1.40);
                CheckInitialPose(original,size,"basketball dance",check);
                memes["basketballDance"].PerformClick();
                demos["stopActionDemo"].PerformClick();
                CheckInitialPose(original,size,"cancelled basketball dance",check);
                memes["buffering"].PerformClick();
                check(reaction!=null&&reaction.Kind==ReactionKind.Buffering,"the buffering meme runs from its own menu entry");
                AdvanceTestTime(3.8);
                CheckInitialPose(original,size,"buffering meme",check);
                check(!danceAudio.Start(Path.Combine(folder,"missing.mp3"),100,8,50),
                    "a missing local soundtrack fails without blocking the animation");
            }
            finally{testTime=null;}
        }

        internal void VerifyInitialPose(Action<bool,string> check)
        {
            if(!testing)throw new InvalidOperationException();
            Point original=Location;
            Size originalSize=ClientSize;
            bool previousIdle=settings.IdleActions;
            settings.IdleActions=false;
            testTime=1;
            try
            {
                Laugh();
                AdvanceTestTime(assets.Duration+.045);
                check(Motion.Waking&&!Motion.Resting,"the original laugh begins to stand up when its clip ends");
                AdvanceTestTime(.32);
                CheckInitialPose(original,originalSize,"original laugh",check);
                var demos=((ToolStripMenuItem)menu.Items["actionDemos"]).DropDownItems;
                var more=((ToolStripMenuItem)demos["extraActions"]).DropDownItems;
                string[] actions={"desktop feed demo","folder feed demo","box demo","ball game","idle demo","belly guard","drag demo",
                    "search reaction","ZIP reaction","peek reaction","slip game","box wobble","decline reaction","taskbar walk","note drop-off"};
                for(int i=0;i<actions.Length;i++)
                {
                    if(i<7)demos[i].PerformClick();
                    else more[i-7].PerformClick();
                    if(i==3||i==10)ThrowBall(-140);
                    AdvanceTestTime(i<2?19:i==2||i==4||i==11?9:i==3||i==10?8:6);
                    CheckInitialPose(original,originalSize,actions[i],check);
                }
                demos["throwBall"].PerformClick();
                AdvanceTestTime(30.2);
                CheckInitialPose(original,originalSize,"unthrown ball timeout",check);
                demos["kickAndLand"].PerformClick();
                AdvanceTestTime(.4);
                demos["stopActionDemo"].PerformClick();
                CheckInitialPose(original,originalSize,"stopped drag demo",check);
            }
            finally
            {
                testTime=null;
                settings.IdleActions=previousIdle;
            }
        }

        private void AdvanceTestTime(double seconds)
        {
            double end=Now+seconds;
            int steps=Math.Max(1,(int)Math.Ceiling(seconds*15));
            double step=seconds/steps;
            for(int i=1;i<steps;i++){testTime=Now+step;TickWithForeground(IntPtr.Zero);}
            testTime=end;TickWithForeground(IntPtr.Zero);
        }

        private void CheckInitialPose(Point original,Size size,string name,Action<bool,string> check)
        {
            check(Visible&&Location==original&&ClientSize==size&&flow==Flow.None&&!askMode&&!flightExpanded&&
                !feedback.Ending&&!Motion.Playing&&!Motion.Resting&&!Motion.Waking&&!Motion.Poking&&!Motion.Moving&&
                !Motion.Guarding&&Motion.Sprite==null&&Motion.FeedLaugh<0&&parcelDemo==null&&ballWindow==null&&
                ballRig==null&&reaction==null&&strollHome==null&&!idleRoutine.Active&&
                (lastVisual.StartsWith("E")||lastVisual.StartsWith("B")),
                name+" clears its pose and props and redraws standing idle at the original location");
        }

        internal void VerifyRig(string folder,Action<bool,string> check)
        {
            check(assets.RigPickup.Length==27&&assets.RigCarry.Length==17&&assets.RigGuard.Length==31,
                "all separate pickup, carry and guard poses are installed");
            PointF floor=new PointF(55,331);
            RigPose start=RigPose.PickUp(0,false,floor),pre=RigPose.PickUp(.24,false,floor);
            RigPose low=RigPose.PickUp(.48,false,floor),held=RigPose.PickUp(1,false,floor);
            check(start.Ball==floor&&pre.Ball==floor&&low.Ball.Y<floor.Y&&held.Ball.Y<low.Ball.Y,
                "the ball stays grounded until contact before following the grip");
            RigPose turn=RigPose.Carry(.105,false,true,230),walk=RigPose.Carry(1,false,true,230);
            check(turn.Width<.3f&&walk.Mirror&&walk.Width==1&&walk.Ball==held.Ball,
                "the turn narrows continuously and the ball finishes in hand");
            RigPose down=RigPose.PutDown(0,true),end=RigPose.PutDown(1,true);
            check(down.Ball==held.Ball&&end.Progress==0&&end.BallOpacity==0&&!end.Mirror&&end.Width==1,
                "set-down starts from the same grip and turns back to the original standing orientation");

            Point original=Location;
            StartBallPlay();
            ThrowBall(-160);
            BallPlay game=ballPlay;
            double pickup=game.Launched+BallPlay.Flight+game.ChaseTime;
            UpdateBallPlay(pickup+BallPlay.Pickup*.49);
            check(ballRig!=null&&!ballRig.Walking&&ballRig.Progress>.47&&!ballWindow.Visible,
                "the live ball hides its loose sprite only when the rig takes over");
            using(Bitmap frame=Renderer.Render(assets,Motion,100,rig:ballRig))
                frame.Save(Path.Combine(folder,"rig-catch.png"),ImageFormat.Png);
            UpdateBallPlay(pickup+BallPlay.Pickup+game.ReturnTime*.55);
            check(ballRig!=null&&ballRig.Walking&&carryingBall,"the return uses the rig walking loop");
            using(Bitmap frame=Renderer.Render(assets,Motion,100,rig:ballRig))
                frame.Save(Path.Combine(folder,"rig-carry.png"),ImageFormat.Png);
            UpdateBallPlay(pickup+BallPlay.Pickup+game.ReturnTime+BallPlay.Release*.72);
            check(ballRig!=null&&ballRig.Progress<.3&&Location==original,"set-down plays at the exact starting spot");
            UpdateBallPlay(pickup+BallPlay.Pickup+game.ReturnTime+BallPlay.Release+.02);
            check(ballRig==null&&feedback.Ending&&Location==original,"stand seamlessly hands over to the closing laugh");
            StopDemo();StartHandDemo(false);
            Motion.Update(Now+.64,false,assets.Duration,assets.BlinkCount/assets.BlinkFps);
            check(Motion.Guarding&&Motion.GuardProgress>.35,"the guard demo advances the new hand sequence");
            using(Bitmap frame=Renderer.Render(assets,Motion,100))
                frame.Save(Path.Combine(folder,"rig-guard.png"),ImageFormat.Png);
            StopDemo();
            check(!Motion.Guarding&&Location==original,"interrupting the new guard restores the same position");
        }

        internal void VerifyFeedback(string folder,Action<bool,string> check)
        {
            var unit=new ActionFeedback();
            check(unit.Cue("bounce-1")&&!unit.Cue("bounce-1")&&unit.Cue("bounce-2"),
                "a cue plays once at each distinct bounce");
            unit.End(10);
            check(unit.Weight(10)==0&&unit.Weight(10.09)>0&&unit.Weight(10.09)<1&&unit.Weight(10.5)==1,
                "ending animation eases in on the trimmed laugh timeline");
            check(unit.Weight(11.22)>0&&unit.Weight(11.22)<1&&!unit.Cue("footstep"),
                "ending animation fades back and blocks overlapping cues");
            unit.Update(11.30);
            check(!unit.Ending,"the short laugh finishes without entering the long laugh mode");
            Point original=Location;
            reaction=new PetReaction(ReactionKind.Pack,Now-2);
            TickWithForeground(IntPtr.Zero);
            check(feedback.Ending&&reaction==null&&!Motion.Playing&&Location==original,
                "completing a desktop action starts the laugh at its original stand");
            using(Bitmap image=Renderer.Render(assets,Motion,100,finish:feedback,reactionNow:Now+.5))
                image.Save(Path.Combine(folder,"action-finish.png"),ImageFormat.Png);
            StopDemo();
            check(!feedback.Ending&&Location==original,"stopping an ending clears it without retriggering");
            StartBallPlay();
            ThrowBall(-140);
            BallPlay game=ballPlay;
            UpdateBallPlay(game.Launched+BallPlay.Flight+game.ChaseTime+BallPlay.Pickup+game.ReturnTime+BallPlay.Release+.02);
            check(feedback.Ending&&ballWindow==null&&Location==original,"bringing the ball home ends with a short laugh");
            ApplyFullscreen(true);
            check(!feedback.Ending,"fullscreen interrupts the ending");
            ApplyFullscreen(false);
            StartIdleDemo();StopDemo();
            check(!feedback.Ending&&!idleRoutine.Active,"stopped animations do not trigger the short laugh");
            StartParcelDemo();
            UpdateParcelDemo(parcelDemoStart+6.1);
            check(feedback.Ending&&parcelDemo==null,"the complete box sequence has one ending laugh");
            CancelEnding();
        }

        internal void VerifyExtraActions(string folder,Action<bool,string> check)
        {
            Point original=Location;
            var demos=((ToolStripMenuItem)menu.Items["actionDemos"]).DropDownItems;
            var extra=((ToolStripMenuItem)demos["extraActions"]).DropDownItems;
            ReactionKind[] poses={ReactionKind.SearchMiss,ReactionKind.Pack,ReactionKind.Peek,ReactionKind.Decline};
            int[] menuIndexes={0,1,2,5};
            for(int i=0;i<poses.Length;i++)
            {
                extra[menuIndexes[i]].PerformClick();
                check(reaction!=null&&reaction.Kind==poses[i],"a menu demo starts the "+poses[i]+" reaction");
                using(Bitmap image=Renderer.Render(assets,Motion,100,reaction:reaction,reactionNow:reaction.Started+reaction.Duration*.52))
                    image.Save(Path.Combine(folder,"reaction-"+poses[i]+".png"),ImageFormat.Png);
                demos["stopActionDemo"].PerformClick();
            }
            Point mouse=new Point(Width/2,Height/2);
            UpdatePeek(10,mouse,true);UpdatePeek(11.5,mouse,true);
            check(reaction!=null&&reaction.Kind==ReactionKind.Peek,"waiting by the pet starts the peek");
            var old=reaction;
            UpdatePeek(11.62,new Point(mouse.X+40,mouse.Y),false);
            check(reaction!=old&&reaction.Direction==-old.Direction,"moving away quickly makes the pet retract");
            StopExtras();
            extra[4].PerformClick();
            UpdateParcelDemo(parcelDemoStart+2.65);
            check(parcelDemo!=null&&parcelDemo.Selected==6,"the box wobble demo lifts a tall stack");
            StopDemo();parcelDemo=null;

            extra[3].PerformClick();
            ThrowBall(-125);
            BallPlay game=ballPlay;
            UpdateBallPlay(game.Launched+.73);
            check(reaction!=null&&reaction.Kind==ReactionKind.BallMiss,"the pet lunges while the ball is still bouncing");
            UpdateBallPlay(game.Launched+BallPlay.Flight+game.ChaseTime*.69);
            check(reaction!=null&&reaction.Kind==ReactionKind.Slip,"a hard throw cues a stumble near the ball");
            StopDemo();
            check(Location==original&&ballWindow==null,"stopping a chase after the slip restores the original location");

            extra[6].PerformClick();
            check(strollHome==original&&strollGoal!=original,"the taskbar walk has a destination on the current screen");
            UpdateStroll(strollStarted+strollLeg+.23);
            check(Location==strollGoal&&reaction!=null&&reaction.Kind==ReactionKind.Peek,"the taskbar walk pauses to look out");
            UpdateStroll(strollStarted+strollLeg*2+1.2);
            check(strollHome==null&&Location==original&&reaction==null,"the taskbar walk returns to the original stand");
            extra[7].PerformClick();
            UpdateStroll(strollStarted+strollLeg+.4);
            check(reaction!=null&&reaction.Kind==ReactionKind.Note,"the delivery demo displays a held note");
            using(Bitmap image=Renderer.Render(assets,Motion,100,reaction:reaction,reactionNow:reaction.Started+.7))
                image.Save(Path.Combine(folder,"reaction-Note.png"),ImageFormat.Png);
            ApplyFullscreen(true);
            check(strollHome==null&&Location==original,"fullscreen returns the walking pet home");
            ApplyFullscreen(false);

            StartDemo(true);
            flowStart=Now-4;UpdateFlow();flowStart=Now-.25;UpdateFlow();
            CancelFeed();
            check(flow==Flow.Decline&&reaction!=null&&reaction.Kind==ReactionKind.Decline&&!askMode,
                "canceling a feed closes confirmation and plays the decline action");
            flowStart=Now-.7;UpdateFlow();
            check(flow==Flow.RunBack,"after declining, the desktop demo runs back");
            flowStart=Now-5;UpdateFlow();
            check(flow==Flow.None&&Location==original,"the decline returns to the exact starting point");
        }

        internal void VerifyHandWindow(string folder,Action<bool,string> check)
        {
            var motion=new Motion();
            check(motion.Poke(0,144,205)&&motion.Poking&&!motion.Guarding,"one poke still deforms the belly");
            motion.Poke(.65,144,205);motion.Poke(1.30,144,205);
            motion.Update(1.62,false,assets.Duration,assets.BlinkCount/assets.BlinkFps);
            check(motion.Guarding&&motion.GuardAmount==1&&!motion.Poking,"three successive pokes raise the belly guard");
            using(Bitmap frame=Renderer.Render(assets,motion,100))
                frame.Save(Path.Combine(folder,"guard-belly.png"),ImageFormat.Png);
            motion.Update(3,false,assets.Duration,assets.BlinkCount/assets.BlinkFps);
            check(!motion.Guarding,"the guard releases by itself");
            motion.Poke(4,144,205);motion.Poke(6,144,205);motion.Poke(8,144,205);
            check(!motion.Guarding,"widely separated pokes do not accumulate");

            motion.BeginDrag(9);motion.Drag(9.17,150,160);
            motion.Update(9.17,false,assets.Duration,assets.BlinkCount/assets.BlinkFps);
            double legPhase=motion.KickPhase;
            check(motion.Holding&&motion.DragBrace>.75&&motion.KickStrength>1,"a fast grab braces the body and increases the kick");
            using(Bitmap frame=Renderer.Render(assets,motion,100))
                frame.Save(Path.Combine(folder,"kick.png"),ImageFormat.Png);
            motion.Update(9.30,false,assets.Duration,assets.BlinkCount/assets.BlinkFps);
            check(motion.KickPhase>legPhase,"the legs keep cycling while grabbed");
            motion.EndDrag(9.31);motion.Update(9.40,false,assets.Duration,assets.BlinkCount/assets.BlinkFps);
            check(motion.Landing&&Math.Abs(motion.Stagger)>.1&&!motion.Holding,"release gives a visible stumbling landing");
            motion.Update(10.4,false,assets.Duration,assets.BlinkCount/assets.BlinkFps);
            check(!motion.Landing&&motion.Stagger==0,"landing ends in standing idle");

            Point before=Location;
            var actions=((ToolStripMenuItem)menu.Items["actionDemos"]).DropDownItems;
            actions["guardBelly"].PerformClick();
            check(handDemo&&Motion.Guarding&&Location==before,"tray opens the guard demo in place");
            actions["kickAndLand"].PerformClick();
            check(handDemo&&Motion.Holding&&!Motion.Guarding&&Location==before,"the kick menu replaces the guard demo");
            actions["stopActionDemo"].PerformClick();
            check(!handDemo&&!Motion.Holding&&!Motion.Guarding&&Location==before,"stopping the new demos restores the original stand");
            actions["guardBelly"].PerformClick();
            ApplyFullscreen(true);
            check(!handDemo&&!Motion.Guarding,"fullscreen clears the guard demo");
            ApplyFullscreen(false);
            IntPtr belly=new IntPtr(((int)(205*settings.Scale/100.0)<<16)|(144*settings.Scale/100));
            for(int i=0;i<2;i++)
            {
                Native.SendMessage(Handle,0x201,new IntPtr(1),belly);
                Native.SendMessage(Handle,0x202,IntPtr.Zero,belly);
            }
            check(Motion.Playing&&!Motion.Guarding,"an ordinary double-click still starts the original laugh");
            StopLaugh();
            int dragX=144*settings.Scale/100,dragY=205*settings.Scale/100;
            int dragOffset=before.X-Screen.FromRectangle(Bounds).WorkingArea.Left>40?-34:34;
            IntPtr dragTo=new IntPtr((dragY<<16)|(dragX+dragOffset));
            Native.SendMessage(Handle,0x201,new IntPtr(1),belly);
            Native.SendMessage(Handle,0x200,new IntPtr(1),dragTo);
            check(Motion.Holding&&Location.X==before.X+dragOffset,"a native mouse drag moves the pet in its grabbed state");
            Native.SendMessage(Handle,0x202,IntPtr.Zero,belly);
            check(Motion.Landing&&!Motion.Holding,"native mouse release enters the landing motion");
            Location=before;Motion.Stop();RenderNow(true);
        }

        internal void VerifyIdleWindow(string folder,Action<bool,string> check)
        {
            Point before=Location;
            var actions=((ToolStripMenuItem)menu.Items["actionDemos"]).DropDownItems;
            actions["idleRoutine"].PerformClick();
            check(idleRoutine.Demonstration&&Location==before,"the tray opens the idle demo without moving the pet");
            double started=Now;
            double[] times={.7,IdleRoutine.StretchTime+.7,IdleRoutine.StretchTime+IdleRoutine.YawnTime+1};
            for(int i=0;i<times.Length;i++)
            {
                idleRoutine.Update(started+times[i],true,false);
                using(Bitmap frame=Renderer.Render(assets,Motion,100,idleRoutine:idleRoutine))
                    frame.Save(Path.Combine(folder,"idle-"+idleRoutine.Phase+".png"),ImageFormat.Png);
            }
            check(idleRoutine.Phase==IdleRoutine.Action.Doze,"the live demo reaches the doze pose");
            Native.SendMessage(Handle,0x201,new IntPtr(1),new IntPtr((100<<16)|100));
            Native.SendMessage(Handle,0x202,IntPtr.Zero,new IntPtr((100<<16)|100));
            check(idleRoutine.Phase==IdleRoutine.Action.Wake&&!Motion.Playing&&!Motion.Poking,
                "clicking a dozing window wakes the pet before other click interactions");
            idleRoutine.Update(Now+1,true,true);
            RenderNow(true);
            check(!idleRoutine.Active&&Location==before,"waking in the desktop window restores the original stand");
            actions["idleRoutine"].PerformClick();
            actions["stopActionDemo"].PerformClick();
            check(!idleRoutine.Active&&Location==before,"stopping the idle demo leaves the pet standing");
            actions["idleRoutine"].PerformClick();
            ApplyFullscreen(true);
            check(!idleRoutine.Active&&HiddenForFullscreen,"full-screen hiding clears the idle demo");
            ApplyFullscreen(false);
        }

        internal void VerifyFileSnacks(string folder,Action<bool,string> check)
        {
            Point origin=Location;
            int movesBefore=movedCount;
            var choices=((ToolStripMenuItem)menu.Items["fileSnacks"]).DropDownItems;
            check(choices.Count==FileSnack.Menu.Length,"snacks are reachable from the pet menu");
            for(int i=0;i<FileSnack.Menu.Length;i++)
            {
                FileSnack snack=FileSnack.Menu[i];
                choices[i].PerformClick();
                check(demoActive&&demoSnack==snack&&demoTarget!=null&&pending.Count==0&&flow==Flow.RunIn,
                    snack.Label+" starts with a virtual target");
                choices[(i+1)%choices.Count].PerformClick();
                check(demoSnack==snack,"a second choice leaves the active snack intact");
                flowStart=Now-4;UpdateFlow();
                flowStart=Now-.3;UpdateFlow();
                check(flow==Flow.Ask&&bubble.Contains(snack.Label),"confirmation names "+snack.Label);
                if(i==0&&assets.IsPreview)
                {
                    using(Bitmap sprite=Renderer.Render(assets,Motion,settings.Scale))
                    using(Bitmap question=WithQuestion(sprite))
                        question.Save(Path.Combine(folder,"preview-confirmation.png"),ImageFormat.Png);
                }
                flowStart=Now-1.2;UpdateFlow();
                UpdateEat(.4);
                check(flow==Flow.Eat&&foodFlight>0&&Motion.Sprite!=null,"snack reaches the animated bite");
                UpdateEat(1.2);
                check(flow==Flow.Laugh&&bubble==snack.Reply&&!fileOperationRunning&&movedCount==movesBefore&&pending.Count==0,
                    snack.Label+" gives its reply without moving a file");
                flowStart=Now-4;UpdateFlow();
                flowStart=Now-4;UpdateFlow();
                check(flow==Flow.None&&Location==origin&&!demoActive&&demoSnack==null&&demoTarget==null&&foodIcon==null,
                    "finished snack returns to the exact starting position");
            }
            choices[0].PerformClick();
            flowStart=Now-4;UpdateFlow();
            flowStart=Now-.3;UpdateFlow();
            CancelFeed();
            flowStart=Now-2;UpdateFlow();
            flowStart=Now-4;UpdateFlow();
            check(flow==Flow.None&&Location==origin&&!demoActive&&demoSnack==null&&demoTarget==null&&foodIcon==null,
                "cancelling a snack restores idle and releases props");
            StartDemo(true);
            flowStart=Now-4;UpdateFlow();
            flowStart=Now-.3;UpdateFlow();
            check(demoSnack==null&&bubble.Contains("样例文件"),"ordinary demo keeps its original label");
            StopDemo();
        }

        internal void VerifyDemos(string folder,Action<bool,string> check)
        {
            string log=Path.Combine(folder,"feed-history.tsv");
            byte[] before=File.ReadAllBytes(log);
            int beforeMoved=movedCount;
            Point oldLocation=Location;
            var menus=menu.Items.Find("actionDemos",false);
            check(menus.Length==1&&menus[0].Text=="动作演示","shared tray and pet menu uses the action demo title");
            var commands=((ToolStripMenuItem)menus[0]).DropDownItems;
            for(int i=0;i<2;i++)
            {
                bool desktop=i==0;
                commands[i].PerformClick();
                check(demoActive&&flow==Flow.RunIn&&pending.Count==0&&DesktopTarget==desktop&&
                    (desktop?demoTarget!=null&&demoTarget.Visible:demoTarget==null),
                    "demo route uses a virtual target without a pending file");
                MoveRun(flowFrom,flowTo,.12);
                check(Motion.ActionSquash>0,"launch has a visible push-off");
                MoveRun(flowFrom,flowTo,.88);
                check(Motion.ActionSquash>0,"braking compresses the standing pose");
                flowStart=Now-4;UpdateFlow();
                flowStart=Now-.3;UpdateFlow();
                check(flow==Flow.Ask&&bubble.Contains("演示"),"demo opens the real pointing and confirmation pose");
                using(Bitmap sprite=Renderer.Render(assets,Motion,settings.Scale))
                using(Bitmap confirm=WithQuestion(sprite))
                    confirm.Save(Path.Combine(folder,desktop?"demo-desktop-confirm.png":"demo-folder-confirm.png"),ImageFormat.Png);
                flowStart=Now-1.2;UpdateFlow();
                check(flow==Flow.Eat&&demoTarget==null,"demo continues automatically and clears the virtual target");
                UpdateEat(.41);
                check(foodFlight>0&&Motion.Sprite!=null,"demo displays the bite and moving icon");
                UpdateEat(.71);
                check(swallowed&&Motion.ActionSquash<0&&movedCount==beforeMoved,"demo swallow animates without running file work");
                UpdateEat(.98);
                check(patPlayed&&Motion.ActionSquash>0,"belly-pat pose and cue share a beat");
                UpdateEat(1.2);
                check(flow==Flow.Laugh&&Motion.FeedLaugh>=0,"demo starts the normal feeding laugh");
                flowStart=Now-4;UpdateFlow();
                check(flow==(desktop?Flow.RunBack:Flow.RunOut),"demo uses the corresponding return route");
                flowStart=Now-4;UpdateFlow();
                if(!desktop){flowStart=Now-1;UpdateFlow();}
                check(flow==Flow.None&&Location==oldLocation&&Motion.Landing&&!Motion.Resting&&
                    !demoActive&&demoTarget==null,"demo returns to its exact original standing position");
            }
            commands[0].PerformClick();
            flowStart=Now-4;UpdateFlow();
            flowStart=Now-.3;UpdateFlow();
            commands["stopActionDemo"].PerformClick();
            check(flow==Flow.None&&Location==oldLocation&&demoTarget==null&&!demoActive&&!askMode,
                "stopping a demo removes its windows and restores idle");
            commands[2].PerformClick();
            check(parcelDemo!=null&&flow==Flow.None&&pending.Count==0&&Location==oldLocation,
                "parcel demo starts at the current standing spot without selecting a real file");
            double start=parcelDemoStart;
            UpdateParcelDemo(start+.72);parcelDemo.Update(start+1.4);
            check(parcelDemo.Boxes==1&&parcelDemo.Turn==1,"parcel demo shows one box");
            UpdateParcelDemo(start+2.02);parcelDemo.Update(start+2.5);
            check(parcelDemo.Boxes==2,"parcel demo adds the second box");
            UpdateParcelDemo(start+2.61);parcelDemo.Update(start+3.2);
            check(parcelDemo.Boxes==3,"parcel demo adds the third box");
            UpdateParcelDemo(start+4.26);parcelDemo.Update(start+4.43);
            check(parcelDemo.Boxes>0&&parcelDemo.Boxes<3&&parcelDemo.Turn==1,"parcel demo lowers boxes before turning");
            UpdateParcelDemo(start+6.01);RenderNow(true);
            check(parcelDemo==null&&parcels.Selected==0&&Location==oldLocation&&!Motion.Resting,
                "parcel demo restores standing at the original location and leaves live selection alone");
            commands[2].PerformClick();
            double now=Now;
            parcelDemoStart=now-1.6;
            parcelDemo.Select(1,now-.6);
            commands["stopActionDemo"].PerformClick();
            check(parcelDemo!=null&&parcelDemo.Selected==0&&parcelDemo.Boxes>0,"stop command starts lowering held demo boxes");
            UpdateParcelDemo(Now+.6);
            check(parcelDemo==null&&parcels.Selected==0,"stopping the parcel demo clears only the demo pose");
            commands[2].PerformClick();
            commands[0].PerformClick();
            check(parcelDemo==null&&demoActive&&flow==Flow.RunIn,"switching to a feeding demo replaces the parcel demo");
            commands["stopActionDemo"].PerformClick();
            commands["throwBall"].PerformClick();
            check(ballPlay!=null&&!ballPlay.Thrown&&ballWindow.Visible&&Location==oldLocation,
                "ball menu opens a ready-to-throw desktop ball at the original stand");
            IntPtr ballHandle=ballWindow.Handle;
            Native.SendMessage(ballHandle,0x201,new IntPtr(1),new IntPtr((45<<16)|92));
            IntPtr aim=new IntPtr((45<<16)|((-43)&0xffff));
            Native.SendMessage(ballHandle,0x200,new IntPtr(1),aim);
            Native.SendMessage(ballHandle,0x202,IntPtr.Zero,aim);
            BallPlay game=ballPlay;
            check(game.Thrown,"the desktop ball launches from its mouse drag and release handlers");
            Point landed=game.BallAt(BallPlay.Flight);
            check(game.BallAt(.28).Y<game.BallAt(.58).Y&&game.BallAt(.73).Y<landed.Y&&
                Math.Abs(landed.X-game.Ready.X)>40,"a throw moves sideways and visibly bounces twice");
            check(Screen.FromRectangle(Bounds).WorkingArea.Contains(landed),"the ball lands on its starting monitor");
            double pickup=game.Launched+BallPlay.Flight+game.ChaseTime;
            UpdateBallPlay(pickup-game.ChaseTime/2);
            check(Location!=oldLocation&&Location!=game.PickupSpot,"the frog runs towards the ball");
            UpdateBallPlay(pickup+BallPlay.Pickup*.85);
            check(Location==game.PickupSpot&&ballGrip>.8&&!ballWindow.Visible,
                "the frog raises the loose ball into its arms");
            UpdateBallPlay(pickup+BallPlay.Pickup+game.ReturnTime/2);
            check(carryingBall&&Location!=game.PickupSpot,"the frog runs home carrying the ball");
            UpdateBallPlay(pickup+BallPlay.Pickup+game.ReturnTime+BallPlay.Release+.01);
            check(ballPlay==null&&ballWindow==null&&Location==oldLocation&&!Motion.Resting&&Motion.Sprite==null,
                "the ball run finishes in the exact original standing position");
            commands["throwBall"].PerformClick();
            ThrowBall(130);
            game=ballPlay;
            UpdateBallPlay(game.Launched+BallPlay.Flight+game.ChaseTime*.5);
            commands["stopActionDemo"].PerformClick();
            check(ballWindow==null&&Location==oldLocation&&!carryingBall,"Stop Demo closes the ball and returns the frog home");
            commands["throwBall"].PerformClick();
            ApplyFullscreen(true);
            check(ballWindow==null&&Location==oldLocation,"fullscreen cancels the ball without leaving a desktop window");
            ApplyFullscreen(false);
            commands["throwBall"].PerformClick();
            commands[0].PerformClick();
            check(ballWindow==null&&standSpot==oldLocation&&flow==Flow.RunIn,
                "starting a feed route gives it control from the original stand");
            commands["stopActionDemo"].PerformClick();
            check(System.Linq.Enumerable.SequenceEqual(before,File.ReadAllBytes(log)),
                "action demos and interruptions leave feed history unchanged");
        }

        private void CheckPointing(Point target,Action<bool,string> check)
        {
            Size sprite=SizeFor(settings.Scale);
            PointF tip=FeedPointing.Fingertip(sprite,Motion.AskMirror,Motion.AskAngle);
            PointF pivot=FeedPointing.Pivot(sprite,Motion.AskMirror);
            PointF vector=new PointF(tip.X-pivot.X,tip.Y-pivot.Y);
            PointF offset=new PointF(target.X-questionBody.X-tip.X,target.Y-questionBody.Y-tip.Y);
            double gap=Math.Sqrt(offset.X*offset.X+offset.Y*offset.Y);
            check(gap>0&&vector.X*offset.X+vector.Y*offset.Y>0&&
                Math.Abs(vector.X*offset.Y-vector.Y*offset.X)<Math.Sqrt(vector.X*vector.X+vector.Y*vector.Y)*2,
                "the fingertip aims at the target icon");
            using(Bitmap rendered=Renderer.Render(assets,Motion,settings.Scale))
            {
                bool renderedTip=false;
                for(int y=(int)tip.Y-3;y<=(int)tip.Y+3;y++)
                    for(int x=(int)tip.X-3;x<=(int)tip.X+3;x++)
                        if(x>=0&&x<rendered.Width&&y>=0&&y<rendered.Height&&rendered.GetPixel(x,y).A>32)
                            renderedTip=true;
                check(renderedTip,"render draws the fingertip at the calculated position");
            }
        }

        private void ClipToStage(Bitmap frame)
        {
            Rectangle visible=Rectangle.Intersect(stage,Bounds);
            if(visible==Bounds)return;
            visible.Offset(-Left,-Top);
            using(Graphics g=Graphics.FromImage(frame))
            {
                g.CompositingMode=CompositingMode.SourceCopy;
                if(!visible.IsEmpty)g.ExcludeClip(visible);
                using(SolidBrush clear=new SolidBrush(Color.Transparent))
                    g.FillRectangle(clear,0,0,frame.Width,frame.Height);
            }
        }

        private void PaintPreview(Bitmap frame)
        {
            using(Graphics g=Graphics.FromImage(frame))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                float x=previewCenter.X,y=previewCenter.Y;
                RectangleF badge=new RectangleF(x-17,y-17,34,34);
                using(SolidBrush fill=new SolidBrush(Color.FromArgb(255,250,231)))g.FillEllipse(fill,badge);
                using(Pen ring=new Pen(Color.FromArgb(191,148,63),1.5f))g.DrawEllipse(ring,badge);
                if(foodIcon!=null)g.DrawImage(foodIcon,x-12,y-12,24,24);
                else
                {
                    using(Pen pen=new Pen(Color.FromArgb(139,101,34),1.5f))
                    {
                        g.DrawRectangle(pen,x-5,y-8,10,16);
                        g.DrawLine(pen,x-3,y-1,x+3,y-1);
                        g.DrawLine(pen,x-3,y+3,x+3,y+3);
                    }
                }
                if(pending.Count>1)
                {
                    using(Font font=new Font("Microsoft YaHei UI",9,FontStyle.Bold,GraphicsUnit.Pixel))
                    using(SolidBrush ink=new SolidBrush(Color.FromArgb(84,58,19)))
                        g.DrawString("×"+pending.Count,font,ink,x+6,y+11);
                }
            }
        }

        private void RestoreFlightWindow()
        {
            if(!flightExpanded)return;
            flightExpanded=false;
            ClientSize=SizeFor(settings.Scale);
            Location=questionBody;
        }

        private PointF FoodPosition(double t,Size sprite)
        {
            float mouthX=questionBody.X+sprite.Width*(assets.IsPreview?.5f:Motion.AskMirror?.397f:.603f);
            float mouthY=questionBody.Y+sprite.Height*(assets.IsPreview?.568f:.249f);
            double ease=t*t*(3-2*t);
            return new PointF((float)(foodOrigin.X+(mouthX-foodOrigin.X)*ease),
                (float)(foodOrigin.Y+(mouthY-foodOrigin.Y)*ease-Math.Min(38,sprite.Height*.12)*Math.Sin(t*Math.PI)));
        }

        private Bitmap WithFood(Bitmap sprite)
        {
            Bitmap frame=new Bitmap(flightBounds.Width,flightBounds.Height,PixelFormat.Format32bppPArgb);
            using(Graphics g=Graphics.FromImage(frame))
            {
                g.DrawImageUnscaled(sprite,questionBody.X-flightBounds.Left,questionBody.Y-flightBounds.Top);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                double t=foodFlight;
                PointF position=FoodPosition(t,sprite.Size);
                float x=position.X-flightBounds.Left,y=position.Y-flightBounds.Top;
                float size=(float)(24*Math.Pow(1-t,.8));
                if(!DesktopTarget&&t<.26)
                {
                    int alpha=(int)(255*(1-t/.26));
                    RectangleF badge=new RectangleF(x-17,y-17,34,34);
                    using(SolidBrush fill=new SolidBrush(Color.FromArgb(alpha,255,250,231)))g.FillEllipse(fill,badge);
                    using(Pen ring=new Pen(Color.FromArgb(alpha,191,148,63),1.5f))g.DrawEllipse(ring,badge);
                }
                if(foodIcon!=null&&size>1)g.DrawImage(foodIcon,x-size/2,y-size/2,size,size);
                else if(size>1)
                {
                    using(SolidBrush paper=new SolidBrush(Color.FromArgb(255,250,231)))
                        g.FillRectangle(paper,x-size*.29f,y-size*.4f,size*.58f,size*.8f);
                }
                for(int i=0;i<7;i++)
                {
                    double angle=i*2.39996+t;
                    float radius=(float)((.035+.10*t)*sprite.Width);
                    float cx=x+radius*(float)Math.Cos(angle),cy=y+radius*(float)Math.Sin(angle);
                    float r=Math.Max(1,(float)(sprite.Width*.017*(1-t)));
                    using(SolidBrush gold=new SolidBrush(Color.FromArgb((int)(205*Math.Sin(t*Math.PI)),244,181,43)))
                        g.FillEllipse(gold,cx-r,cy-r,2*r,2*r);
                }
            }
            return frame;
        }

        private void PaintBubble(Bitmap frame)
        {
            using(Graphics g=Graphics.FromImage(frame))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(Font font=new Font("Microsoft YaHei UI",Math.Max(9f,frame.Width*.045f),FontStyle.Regular,GraphicsUnit.Pixel))
                using(Font buttonFont=new Font("Microsoft YaHei UI",Math.Max(9f,frame.Width*.045f),FontStyle.Bold,GraphicsUnit.Pixel))
                using(StringFormat format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                {
                    SizeF measured=g.MeasureString(string.IsNullOrEmpty(bubble)?" ":bubble,font);
                    float pad=frame.Width*.05f;
                    float boxWidth=Math.Min(frame.Width-6f,Math.Max(measured.Width+pad*2f,askMode?180f:frame.Width*.64f));
                    float boxHeight=measured.Height+pad*1.2f+(askMode?41f:0f);
                    float boxY=frame.Height*.06f;
                    if(askMode&&askLift<52)boxY=Math.Max(boxY,frame.Height-boxHeight-15);
                    RectangleF box=new RectangleF((frame.Width-boxWidth)/2f,boxY,boxWidth,boxHeight);
                    float radius=Math.Max(6f,frame.Width*.045f);
                    using(GraphicsPath path=new GraphicsPath())
                    {
                        float d=radius*2f;
                        path.AddArc(box.X,box.Y,d,d,180,90);path.AddArc(box.Right-d,box.Y,d,d,270,90);
                        path.AddArc(box.Right-d,box.Bottom-d,d,d,0,90);path.AddArc(box.X,box.Bottom-d,d,d,90,90);
                        path.CloseFigure();
                        using(SolidBrush fill=new SolidBrush(Color.FromArgb(250,250,244)))g.FillPath(fill,path);
                        using(Pen pen=new Pen(Color.FromArgb(190,150,58),Math.Max(1.3f,frame.Width*.007f)))g.DrawPath(pen,path);
                    }
                    PointF[] tail={new PointF(box.X+box.Width*.47f,box.Bottom-2),
                        new PointF(box.X+box.Width*.57f,box.Bottom-2),new PointF(box.X+box.Width*.51f,box.Bottom+11)};
                    using(SolidBrush cream=new SolidBrush(Color.FromArgb(250,250,244)))g.FillPolygon(cream,tail);
                    using(Pen outline=new Pen(Color.FromArgb(190,150,58),1.3f))
                        g.DrawLines(outline,new[]{tail[0],tail[2],tail[1]});
                    RectangleF textBox=askMode?new RectangleF(box.X,box.Y,box.Width,box.Height-39):box;
                    using(SolidBrush ink=new SolidBrush(Color.FromArgb(52,42,22)))g.DrawString(string.IsNullOrEmpty(bubble)?" ":bubble,font,ink,textBox,format);
                    if(askMode)
                    {
                        float buttonHeight=30f,buttonWidth=Math.Max(72f,box.Width*.36f);
                        float top=box.Bottom-buttonHeight-Math.Max(5f,frame.Width*.02f);
                        askYes=new RectangleF(box.X+box.Width*.08f,top,buttonWidth,buttonHeight);
                        askNo=new RectangleF(box.Right-buttonWidth-box.Width*.08f,top,buttonWidth,buttonHeight);
                        DrawButton(g,askYes,demoActive?"继续":"吃掉！",buttonFont,Color.FromArgb(249,198,66),Color.FromArgb(65,43,15),format);
                        DrawButton(g,askNo,"算了",buttonFont,Color.FromArgb(214,208,196),Color.FromArgb(90,85,70),format);
                    }
                }
            }
        }

        private static void DrawButton(Graphics g,RectangleF rect,string label,Font font,Color fill,Color ink,StringFormat format)
        {
            float radius=Math.Min(rect.Height*.45f,rect.Width*.2f);
            using(GraphicsPath path=new GraphicsPath())
            {
                float d=radius*2f;
                path.AddArc(rect.X,rect.Y,d,d,180,90);path.AddArc(rect.Right-d,rect.Y,d,d,270,90);
                path.AddArc(rect.Right-d,rect.Bottom-d,d,d,0,90);path.AddArc(rect.X,rect.Bottom-d,d,d,90,90);
                path.CloseFigure();
                using(SolidBrush brush=new SolidBrush(fill))g.FillPath(brush,path);
            }
            using(SolidBrush text=new SolidBrush(ink))g.DrawString(label,font,text,rect,format);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if(flow!=Flow.None&&flow!=Flow.Ask)return;
            if(flow==Flow.Ask&&e.Button==MouseButtons.Left)
            {
                if(droppedHere&&!askYes.Contains(e.X,e.Y)&&!askNo.Contains(e.X,e.Y))gesture.Down(PointToScreen(e.Location));
                return;
            }
            if(e.Button==MouseButtons.Right){if(!handDemo)Motion.EndDrag(Now);gesture.Cancel();Capture=false;menu.Show(this,e.Location);return;}
            if(e.Button!=MouseButtons.Left)return;
            if(strollRealNote&&reaction!=null&&reaction.Kind==ReactionKind.Note){ShowDeliveredNote();return;}
            if(strollHome.HasValue){StopExtras();RenderNow(true);return;}
            StopExtras();
            if(ballPlay!=null){CloseBallPlay();RenderNow(true);return;}
            StopHandDemo();
            if(idleRoutine.Wake(Now)){gesture.Cancel();RenderNow(true);return;}
            idleRoutine.Cancel(Now);
            parcelDemo=null;
            gesture.Down(PointToScreen(e.Location));lastDragPointer=gesture.Origin;dragWindow=Location;Capture=true;
        }
        protected override bool ProcessCmdKey(ref Message message,Keys key)
        {
            if(flow==Flow.Ask&&key==Keys.Enter){ConfirmFeed();return true;}
            if(flow==Flow.Ask&&key==Keys.Escape){CancelFeed();return true;}
            return base.ProcessCmdKey(ref message,key);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);if(flow!=Flow.None||!gesture.Pressed)return;Point p=PointToScreen(e.Location);gesture.Move(p);
            if(gesture.Dragged)
            {
                if(!Motion.Holding){Motion.BeginDrag(Now);feedAudio.Stop();}
                Motion.Drag(Now,p.X-lastDragPointer.X,p.Y-lastDragPointer.Y);lastDragPointer=p;
                Location=new Point(dragWindow.X+p.X-gesture.Origin.X,dragWindow.Y+p.Y-gesture.Origin.Y);RenderNow(false);
            }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if(flow==Flow.Ask&&e.Button==MouseButtons.Left)
            {
                if(askYes.Contains(e.X,e.Y))ConfirmFeed();
                else if(askNo.Contains(e.X,e.Y))CancelFeed();
                else if(droppedHere&&gesture.Pressed&&gesture.Up(PointToScreen(e.Location),Now))ConfirmFeed();
                return;
            }
            if(flow!=Flow.None)return;
            if(e.Button!=MouseButtons.Left||!gesture.Pressed)return;
            bool moved=gesture.Dragged,twice=gesture.Up(PointToScreen(e.Location),Now);Capture=false;
            if(moved){Motion.EndDrag(Now);KeepVisible();RenderNow(true);Save();}
            else if(twice)Laugh();
            else if(Motion.Resting){Motion.Stand(Now);RenderNow(true);}
            else if(Motion.Poke(Now,e.X*100.0/settings.Scale,e.Y*100.0/settings.Scale))RenderNow(true);
        }
        protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture&&gesture.Pressed){Motion.EndDrag(Now);gesture.Cancel();KeepVisible();RenderNow(true);Save();}}
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if(e.CloseReason==CloseReason.UserClosing&&workFolderWindow!=null&&workFolderWindow.Exporting)
            {
                e.Cancel=true;
                ShowWorkFolder();
                return;
            }
            if(fileOperationRunning&&deletion==FeedResult.Pending&&e.CloseReason==CloseReason.UserClosing)
            {
                e.Cancel=true;
                if(MessageBox.Show(this,"Windows 仍在处理本批文件。处理完成后自动退出？",
                    "退出奶蛙",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)
                    closeAfterWork=true;
                return;
            }
            exiting=true;StopExtras();CloseBallPlay();
            Save();timer.Stop();if(sound!=null)sound.Stop();base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposingNow)
        {
            if(disposingNow&&!disposing){disposing=true;RemoveDemoTarget();danceAudio.Dispose();if(ballWindow!=null)ballWindow.Dispose();if(recentFeed!=null)recentFeed.Dispose();if(searchWindow!=null)searchWindow.Dispose();if(workFolderWindow!=null)workFolderWindow.Dispose();feedAudio.Dispose();if(foodIcon!=null)foodIcon.Dispose();timer.Dispose();if(tray!=null){tray.Visible=false;tray.Dispose();}if(menu!=null){Font f=menu.Font;menu.Dispose();f.Dispose();}if(sound!=null){sound.Stop();sound.Dispose();}surface.Dispose();if(petIcon!=null)petIcon.Dispose();}
            base.Dispose(disposingNow);
        }
    }

    internal static class Tests
    {
        private static void Check(bool value,string name,List<string> log){if(!value)throw new Exception("FAIL: "+name);log.Add("PASS: "+name);}
        internal static void Preview(string folder)
        {
            Directory.CreateDirectory(folder);
            var log=new List<string>();
            try
            {
                Check(Program.PreviewMode&&Path.GetFileName(Settings.Folder)=="NaiwaDesktopPreview",
                    "standalone launch isolates preview configuration",log);
                using(var assets=new Assets(AppDomain.CurrentDomain.BaseDirectory))
                {
                    Check(assets.IsPreview&&assets.Width==288&&assets.Height==368&&assets.Eye(0).GetPixel(0,0).A==0,
                        "standalone art renders on a native transparent canvas",log);
                    using(Bitmap idle=Renderer.Render(assets,new Motion(),100))
                        idle.Save(Path.Combine(folder,"preview-idle.png"),ImageFormat.Png);
                    using(var form=new PetWindow(assets,true))
                    {
                        form.Show();Application.DoEvents();
                        Check(Native.IsWindowVisible(form.Handle),"preview layered window opens",log);
                        form.VerifyFileSnacks(folder,delegate(bool ok,string name){Check(ok,name,log);});
                        form.Close();
                    }
                }
                log.Add("RESULT: PASS");
            }
            catch(Exception e){log.Add(e.ToString());log.Add("RESULT: FAIL");Environment.ExitCode=1;}
            File.WriteAllLines(Path.Combine(folder,"preview-test.txt"),log.ToArray(),Encoding.UTF8);
        }
        private static void Advance(Motion m,double begin,double end,bool over,Assets a)
        {for(double t=begin;t<=end+.00001;t+=1.0/60)m.Update(t,over,a.Duration,a.BlinkCount/a.BlinkFps);}
        private static bool Equal(Bitmap a,Bitmap b,int fromY,int toY)
        {for(int y=fromY;y<toY;y++)for(int x=0;x<a.Width;x++)if(a.GetPixel(x,y)!=b.GetPixel(x,y))return false;return true;}
        private static Rectangle AlphaBounds(Bitmap frame)
        {
            int top=frame.Height,bottom=0,left=frame.Width,right=0;
            for(int y=0;y<frame.Height;y++)for(int x=0;x<frame.Width;x++)
            {
                if(frame.GetPixel(x,y).A<32)continue;
                top=Math.Min(top,y);bottom=Math.Max(bottom,y+1);
                left=Math.Min(left,x);right=Math.Max(right,x+1);
            }
            return Rectangle.FromLTRB(left,top,right,bottom);
        }
        internal static void Run(string folder)
        {
            Directory.CreateDirectory(folder);List<string> log=new List<string>();
            try
            {
                using(Assets a=new Assets(AppDomain.CurrentDomain.BaseDirectory))
                {
                    Check(a.Count==422&&Math.Abs(a.Fps-30)<.01,"original 422-frame clip at 30 fps",log);
                    Check(a.Run.Length==10&&a.Start.Length==3&&a.Stop.Length==3&&a.Eat.Length==6&&a.Ask!=null,
                        "complete feed assets: 10 run, 3 start, 3 brake, 1 point, 6 eat",log);
                    Rectangle idleBounds=AlphaBounds(a.Eye(0));
                    foreach(Bitmap[] bank in new[]{a.Run,a.Start,a.Stop,a.Eat,new[]{a.Ask}})
                        foreach(Bitmap frame in bank)
                        {
                            Rectangle box=AlphaBounds(frame);
                            if(frame.Width!=288||frame.Height!=368||Math.Abs(box.Bottom-idleBounds.Bottom)>=2||
                                Math.Abs(box.Height-idleBounds.Height)>=3)
                                throw new InvalidDataException("Feed sprite registration mismatch: "+box+" vs "+idleBounds);
                        }
                    log.Add("PASS: all 23 new RGBA frames match standing height and baseline tolerances");
                    Check(a.Eye(0).GetPixel(0,0).A==0&&a.Eye(1).GetPixel(0,0).A==0,"transparent idle and hover backgrounds",log);
                    int differences=0,outsideEyes=0;
                    for(int y=0;y<a.Height;y++)for(int x=0;x<a.Width;x++)if(a.Eye(0).GetPixel(x,y)!=a.Eye(1).GetPixel(x,y)){differences++;if(y>92)outsideEyes++;}
                    Check(differences>10&&outsideEyes==0,"hover changes only eye area, body is identical",log);
                    byte[] wav=File.ReadAllBytes(a.AudioPath);Check(wav.Length>1000&&Encoding.ASCII.GetString(wav,0,4)=="RIFF","original soundtrack decodes as WAV",log);
                    double blinkDuration=a.BlinkCount/a.BlinkFps;
                    Check(a.BlinkCount==7&&a.BlinkFps==30,"blink uses seven original video frames",log);
                    for(int bank=0;bank<2;bank++)for(int f=0;f<a.BlinkCount;f++)Check(Equal(a.Eye(bank),a.Blink(bank,f),92,a.Height),"blink body preserved, bank "+bank+" frame "+f,log);
                    Check(!Equal(a.Eye(0),a.Blink(0,3),0,92),"closed eye differs from open eye",log);
                    Motion m=new Motion();Advance(m,0,.3,true,a);Check(m.Look>.999,"hover turns eyes toward pointer",log);
                    Advance(m,.32,.62,false,a);Check(m.Look<.001,"mouse leave restores original eyes",log);
                    Check(m.Laugh(1)&&!m.Laugh(1.01)&&m.PlayCount==1,"double-click playback does not overlap or restart",log);
                    m.Update(1+a.Duration-.05,false,a.Duration,blinkDuration);Check(m.Playing,"complete source clip plays through ending",log);
                    m.Update(1+a.Duration+.01,false,a.Duration,blinkDuration);Check(!m.Playing&&m.Waking&&!m.Resting,"laugh ends by starting to stand up",log);
                    m.Update(1+a.Duration+.27,false,a.Duration,blinkDuration);Check(!m.Waking&&!m.Resting&&!m.Playing,"standing settles to original idle without a click",log);
                    m.Laugh(101);m.Update(101+a.Duration+.001,false,a.Duration,blinkDuration);Check(m.Laugh(120)&&!m.Resting,"can laugh again following the stand-up",log);m.Stop();Check(!m.Playing&&!m.Resting,"stop action cancels playback",log);
                    m=new Motion();m.Update(4,false,a.Duration,blinkDuration);Check(m.Blinking,"idle schedules a blink",log);
                    m.Update(4+blinkDuration+.01,false,a.Duration,blinkDuration);Check(!m.Blinking&&m.NextBlink>=m.Clock+4&&m.NextBlink<=m.Clock+8,"blink ends and schedules random 4-8 second interval",log);
                    m.Poke(5,143,211);Check(m.Poking&&!m.Blinking,"poke interrupts blink",log);m.Update(5.1,false,a.Duration,blinkDuration);
                    using(Bitmap warped=Renderer.WarpBelly(a.Eye(0),m.PokeX,m.PokeY,m.PokeAmount))
                    {Check(Equal(warped,a.Eye(0),0,105),"belly feedback preserves face",log);Check(!Equal(warped,a.Eye(0),160,260),"belly feedback visibly deforms source pixels",log);}
                    Advance(m,5.11,6,false,a);Check(!m.Poking&&Math.Abs(m.PokeAmount)<.0001,"belly rebound settles",log);
                    Check(!m.Poke(6,125,67),"clicking face does not poke belly",log);
                    m.Poke(6,144,210);m.Laugh(6.1);Check(!m.Poking&&m.Playing,"double click cancels poke before original laugh",log);
                    m.BeginDrag(7);Check(m.Holding&&!m.Playing,"drag interrupts playback",log);
                    for(int i=1;i<=30;i++){m.Drag(7+i/60.0,12);m.Update(7+i/60.0,true,a.Duration,blinkDuration);}
                    Check(m.DragAngle>2&&m.DragAngle<=7,"drag tilts toward movement and stays bounded",log);
                    m.EndDrag(7.5);m.Update(7.57,true,a.Duration,blinkDuration);Check(!m.Holding&&m.Landing&&m.Squash>.01,"release starts landing bounce",log);
                    Advance(m,7.58,9,false,a);Check(!m.Landing&&Math.Abs(m.DragAngle)<.05,"drag and landing settle cleanly",log);
                    Gesture gesture=new Gesture();Point p=new Point(100,100);gesture.Down(p);Check(!gesture.Up(p,1),"single click does not laugh",log);gesture.Down(p);Check(gesture.Up(p,1.12),"double click triggers laugh",log);
                    gesture.Down(p);gesture.Move(new Point(140,160));Check(!gesture.Up(new Point(140,160),2),"drag does not trigger laugh",log);
                    gesture.Down(p);Check(!gesture.Up(p,2.1),"drag resets double-click sequence",log);gesture.Cancel();Check(!gesture.Pressed,"cancelled pointer capture releases drag",log);
                    Point clamped=PetWindow.Clamp(new Point(-3000,-50),new Size(245,312),new Rectangle(-1920,0,1920,1040),10);Check(clamped.X==-1920&&clamped.Y==0,"negative-coordinate monitor bounds",log);
                    Rectangle monitor=new Rectangle(0,0,1920,1080);
                    Check(Fullscreen.Covers(monitor,monitor,0,"FullscreenPlayer"),"borderless fullscreen is detected",log);
                    Check(!Fullscreen.Covers(monitor,monitor,0x00c00000,"NormalWindow"),"ordinary maximized window is ignored",log);
                    Check(!Fullscreen.Covers(new Rectangle(0,0,1920,1040),monitor,0,"Video"),"window that leaves taskbar visible is not fullscreen",log);
                    Check(!Fullscreen.Covers(new Rectangle(-1920,0,1920,1080),monitor,0,"Video"),"fullscreen on another monitor is ignored",log);
                    Check(Fullscreen.Covers(new Rectangle(-1920,0,1920,1080),new Rectangle(-1920,0,1920,1080),0,"Video"),"fullscreen works on negative-coordinate monitor",log);
                    Check(!Fullscreen.Covers(monitor,monitor,0,"WorkerW"),"desktop background is not fullscreen app",log);
                    FullscreenGate gate=new FullscreenGate();Check(!gate.Update(true,0)&&!gate.Update(false,.08)&&!gate.Hidden,"brief fullscreen switch does not flash pet",log);
                    gate.Update(true,1);Check(gate.Update(true,1.2)&&gate.Hidden,"stable fullscreen hides pet",log);gate.Update(false,2);Check(gate.Update(false,2.3)&&!gate.Hidden,"leaving fullscreen restores pet",log);
                    using(PetWindow form=new PetWindow(a,true))
                    {
                        form.Show();Application.DoEvents();form.RenderNow(true);
                        Check(Native.IsWindowVisible(form.Handle),"native pet window is visible",log);
                        int style=Native.GetWindowLong(form.Handle,-20);Check((style&0x80000)!=0&&(style&0x80)!=0&&(style&0x08000000)!=0,"alpha transparency, no taskbar entry, no focus stealing",log);
                        form.SetSize(65);Check(form.Width==a.Width*65/100,"small size renders",log);form.SetSize(110);Check(form.Width==a.Width*110/100,"large size renders",log);form.SetSize(85);
                        form.Location=new Point(-50000,-50000);form.SetSize(85);Check(Screen.FromRectangle(form.Bounds).WorkingArea.IntersectsWith(form.Bounds),"lost window position recovers",log);
                        form.SetSound(true);Check(form.SoundEnabled,"original audio switch can be enabled",log);form.SetSound(false);Check(!form.SoundEnabled,"sound switch can be muted",log);
                        IntPtr mousePoint=(IntPtr)((160<<16)|120);
                        Native.SendMessage(form.Handle,0x201,(IntPtr)1,mousePoint);Native.SendMessage(form.Handle,0x202,IntPtr.Zero,mousePoint);
                        Check(!form.Motion.Playing&&form.Motion.Poking,"native single belly click triggers poke",log);
                        Native.SendMessage(form.Handle,0x203,(IntPtr)1,mousePoint);Native.SendMessage(form.Handle,0x202,IntPtr.Zero,mousePoint);
                        Check(form.Motion.Playing&&!form.Motion.Poking,"native double-click events replace poke with playback",log);form.StopLaugh();
                        form.Motion.Laugh(0);form.Motion.Update(a.Duration,false,a.Duration,blinkDuration);Check(form.Motion.Waking&&!form.Motion.Resting,"native window starts standing automatically",log);
                        form.Motion.Update(a.Duration+.26,false,a.Duration,blinkDuration);
                        Check(!form.Motion.Resting&&!form.Motion.Waking,"native window settles to standing idle",log);form.StopLaugh();
                        Native.SendMessage(form.Handle,0x201,(IntPtr)1,mousePoint);
                        Native.SendMessage(form.Handle,0x200,(IntPtr)1,(IntPtr)((180<<16)|155));Check(form.Motion.Holding,"native drag starts feedback",log);
                        Native.SendMessage(form.Handle,0x202,IntPtr.Zero,mousePoint);Check(!form.Motion.Holding&&form.Motion.Landing&&!form.Motion.Playing,"native drag release bounces without laughing",log);form.StopLaugh();
                        using(Form fullscreen=new Form())
                        {
                            fullscreen.FormBorderStyle=FormBorderStyle.None;fullscreen.StartPosition=FormStartPosition.Manual;fullscreen.ShowInTaskbar=false;fullscreen.Opacity=.01;
                            fullscreen.Bounds=Screen.FromRectangle(form.Bounds).Bounds;fullscreen.Show();Application.DoEvents();
                            Check(Fullscreen.IsActive(fullscreen.Handle,form.Handle,fullscreen.Bounds),"native borderless fullscreen detection",log);
                            Check(!Fullscreen.IsActive(form.Handle,form.Handle,fullscreen.Bounds),"pet window is excluded from fullscreen detection",log);
                            // Supply the actual test HWND; sandbox desktops cannot take foreground focus.
                            form.TickWithForeground(fullscreen.Handle);Thread.Sleep(220);form.TickWithForeground(fullscreen.Handle);Check(form.HiddenForFullscreen&&!Native.IsWindowVisible(form.Handle),"native fullscreen detection automatically hides pet through timer",log);
                            fullscreen.Hide();Check(!Fullscreen.IsActive(fullscreen.Handle,form.Handle,fullscreen.Bounds),"hidden window is excluded from fullscreen detection",log);
                            Thread.Sleep(180);form.TickWithForeground(fullscreen.Handle);Thread.Sleep(300);form.TickWithForeground(fullscreen.Handle);
                            Check(!form.HiddenForFullscreen&&Native.IsWindowVisible(form.Handle),"leaving fullscreen automatically restores pet through timer",log);fullscreen.Close();
                        }
                        Point savedLocation=form.Location;form.Laugh();form.ApplyFullscreen(true);
                        Check(form.HiddenForFullscreen&&!Native.IsWindowVisible(form.Handle)&&!form.Motion.Playing,"fullscreen hides native pet and interrupts playback",log);
                        Check(!form.Laugh(),"hidden pet cannot play audio or laugh",log);
                        form.ApplyFullscreen(false);Check(!form.HiddenForFullscreen&&Native.IsWindowVisible(form.Handle)&&form.Location==savedLocation,"fullscreen exit restores same position",log);
                        form.Motion.Laugh(0);form.Motion.Update(a.Duration,false,a.Duration,blinkDuration);form.ApplyFullscreen(true);form.ApplyFullscreen(false);
                        Check(!form.Motion.Resting&&!form.Motion.Waking,"fullscreen hide and restore leaves a standing pose",log);
                        form.ApplyFullscreen(true);form.SetAutoHide(false);Check(Native.IsWindowVisible(form.Handle)&&!form.HiddenForFullscreen,"disabling automatic hide reveals pet",log);form.StopLaugh();
                        folder=Path.GetFullPath(folder);
                        string sample=Path.Combine(folder,"sample-"+Guid.NewGuid().ToString("N")+".txt");
                        File.WriteAllText(sample,"Naiwa disposable test file");
                        Check(Feeder.IsProtected(Environment.GetFolderPath(Environment.SpecialFolder.Windows)),"Windows folder is protected",log);
                        Check(Feeder.IsProtected(Path.GetPathRoot(sample)),"drive root is protected",log);
                        Check(!Feeder.IsProtected(sample),"disposable ordinary file is allowed",log);
                        form.VerifyFeed(sample,folder,delegate(bool ok,string name){Check(ok,name,log);});
                        PetWindow.VerifyHistory(folder,delegate(bool ok,string name){Check(ok,name,log);});
                        form.VerifyBatchInbox(folder,delegate(bool ok,string name){Check(ok,name,log);});
                        form.VerifyDemos(folder,delegate(bool ok,string name){Check(ok,name,log);});
                        form.VerifyFileSnacks(folder,delegate(bool ok,string name){Check(ok,name,log);});
                        IdleRoutine.Verify(delegate(bool ok,string name){Check(ok,name,log);});
                        form.VerifyIdleWindow(folder,delegate(bool ok,string name){Check(ok,name,log);});
                        form.VerifyHandWindow(folder,delegate(bool ok,string name){Check(ok,name,log);});
                        form.VerifyFeedback(folder,delegate(bool ok,string name){Check(ok,name,log);});
                        form.VerifyOperationFixes(folder,delegate(bool ok,string name){Check(ok,name,log);});
                        QuickFileSearch.Verify(folder,delegate(bool ok,string name){Check(ok,name,log);});
                        WorkFolder.Verify(folder,delegate(bool ok,string name){Check(ok,name,log);});
                        WorkFolderWindow.VerifyRelay(folder,delegate(bool ok,string name){Check(ok,name,log);});
                        ParcelPose.Verify(delegate(bool ok,string name){Check(ok,name,log);});
                        // Fill the bounded cache before measuring steady-state resource use.
                        for(int i=0;i<12;i++)a.Frame(i);
                        int before=Native.GetGuiResources(Process.GetCurrentProcess().Handle,0);Stopwatch sw=Stopwatch.StartNew();
                        form.Motion.Laugh(0);
                        for(int i=0;i<a.Count;i++){form.Motion.Elapsed=i/a.Fps;form.RenderNow(true);}
                        sw.Stop();int after=Native.GetGuiResources(Process.GetCurrentProcess().Handle,0);
                        log.Add("METRIC: all-frame decode/render average "+(sw.Elapsed.TotalMilliseconds/a.Count).ToString("F2")+" ms; GDI delta "+(after-before));
                        // GDI+ lazily initializes renderer resources on its first complete playback.
                        for(int i=0;i<a.Count;i++){form.Motion.Elapsed=i/a.Fps;form.RenderNow(true);}
                        int stable=Native.GetGuiResources(Process.GetCurrentProcess().Handle,0);
                        log.Add("METRIC: repeat-playback GDI delta "+(stable-after));
                        Check(stable-after<10,"repeat playback does not leak GDI handles",log);Check(a.CacheCount<=12,"decoded frame cache stays bounded",log);
                        form.Motion.Stop();form.RenderNow(true);form.Close();Check(form.IsDisposed,"window closes cleanly",log);
                    }
                    using(Icon icon=Renderer.CreateIcon(a.Eye(0)))using(FileStream f=File.Create(Path.Combine(folder,"naiwa.ico")))icon.Save(f);
                    m=new Motion();
                    using(Bitmap b=Renderer.Render(a,m,100))b.Save(Path.Combine(folder,"native-idle.png"),ImageFormat.Png);
                    var parcelPreview=new ParcelPose();
                    for(int count=1;count<=3;count++)
                    {
                        parcelPreview.Select(count,count);
                        parcelPreview.Update(count+.8);
                        using(Bitmap b=Renderer.Render(a,m,100,parcelPreview))
                            b.Save(Path.Combine(folder,"work-folder-"+count+".png"),ImageFormat.Png);
                    }
                    m.Look=1;using(Bitmap b=Renderer.Render(a,m,100))b.Save(Path.Combine(folder,"native-hover.png"),ImageFormat.Png);
                    m.Laugh(0);m.Elapsed=1;using(Bitmap b=Renderer.Render(a,m,100))b.Save(Path.Combine(folder,"native-laugh.png"),ImageFormat.Png);
                    m=new Motion();m.Poke(0,144,211);m.Update(.10,false,a.Duration,blinkDuration);using(Bitmap b=Renderer.Render(a,m,100))b.Save(Path.Combine(folder,"native-poke.png"),ImageFormat.Png);
                    m.BeginDrag(1);m.DragAngle=6;using(Bitmap b=Renderer.Render(a,m,100))b.Save(Path.Combine(folder,"native-drag.png"),ImageFormat.Png);
                    m=new Motion();m.BlinkStart=0;m.Clock=.1;using(Bitmap b=Renderer.Render(a,m,100))b.Save(Path.Combine(folder,"native-blink.png"),ImageFormat.Png);
                    m.Stop();m.Resting=true;using(Bitmap b=Renderer.Render(a,m,100))b.Save(Path.Combine(folder,"native-rest.png"),ImageFormat.Png);
                }
                log.Add("RESULT: PASS");
            }
            catch(Exception e){log.Add(e.ToString());log.Add("RESULT: FAIL");Environment.ExitCode=1;}
            File.WriteAllLines(Path.Combine(folder,"self-test.txt"),log.ToArray(),Encoding.UTF8);
        }
        internal static void Demo(string folder)
        {
            Directory.CreateDirectory(folder);using(Assets a=new Assets(AppDomain.CurrentDomain.BaseDirectory))
            {
                Motion m=new Motion();m.NextBlink=.6;
                for(int i=0;i<720;i++)
                {
                    double t=i/30.0;
                    if(i==60)m.Poke(t,143,205);
                    if(i==90)m.BeginDrag(t);
                    if(i>=90&&i<126)m.Drag(t,i<108?5:-5);
                    if(i==126)m.EndDrag(t);
                    if(i==174)m.Laugh(t);
                    if(i==666)m.Stand(t);
                    m.Update(t,t>=1.1&&t<5.8,a.Duration,a.BlinkCount/a.BlinkFps);
                    using(Bitmap b=Renderer.Render(a,m,100))b.Save(Path.Combine(folder,i.ToString("0000")+".png"),ImageFormat.Png);
                }
            }
        }
    }
}
