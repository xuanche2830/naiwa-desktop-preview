using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NaiwaDesktop
{
    [ComVisible(true),Guid("00000001-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IFeedClassFactory
    {
        [PreserveSig] int CreateInstance(IntPtr outer,ref Guid iid,out IntPtr instance);
        [PreserveSig] int LockServer([MarshalAs(UnmanagedType.Bool)]bool locked);
    }

    [ComVisible(true),Guid("7F9185B0-CB92-43C5-80A9-92277A4F7B54"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IFeedExecuteCommand
    {
        [PreserveSig] int SetKeyState(uint state);
        [PreserveSig] int SetParameters([MarshalAs(UnmanagedType.LPWStr)]string parameters);
        [PreserveSig] int SetPosition(FeedShellPoint point);
        [PreserveSig] int SetShowWindow(int show);
        [PreserveSig] int SetNoShowUI([MarshalAs(UnmanagedType.Bool)]bool hidden);
        [PreserveSig] int SetDirectory([MarshalAs(UnmanagedType.LPWStr)]string directory);
        [PreserveSig] int Execute();
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FeedShellPoint{public int X,Y;}

    [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IFeedShellItem
    {
        void BindToHandler();void GetParent();
        [PreserveSig] int GetDisplayName(uint sigdn,out IntPtr name);
    }

    [ComImport,Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IFeedShellItems
    {
        void BindToHandler();void GetPropertyStore();void GetPropertyDescriptionList();void GetAttributes();
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetItemAt(uint index,[MarshalAs(UnmanagedType.Interface)]out IFeedShellItem item);
    }

    [ComVisible(true),Guid("1C9CD5BB-98E9-4491-A60F-31AACC72B83C"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IFeedSelection
    {
        [PreserveSig] int SetSelection([MarshalAs(UnmanagedType.Interface)]IFeedShellItems items);
        [PreserveSig] int GetSelection(ref Guid iid,out IntPtr selection);
    }

    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    public sealed class ShellFeedVerb:IFeedExecuteCommand,IFeedSelection
    {
        internal const string ClassId="{E5166713-1E99-4FA5-9E5E-2CD66C9EEF1C}";
        private IFeedShellItems selection;
        private Point? position;
        private readonly Action touch;
        private readonly FeedInbox inbox;
        private readonly Action startPet;
        internal ShellFeedVerb(Action touch):this(touch,new FeedInbox(Settings.Folder),Program.EnsurePetRunning){}
        internal ShellFeedVerb(Action touch,FeedInbox inbox,Action startPet)
        {this.touch=touch;this.inbox=inbox;this.startPet=startPet;}

        public int SetKeyState(uint state){return 0;}
        public int SetParameters(string parameters){return 0;}
        public int SetPosition(FeedShellPoint point){position=new Point(point.X,point.Y);return 0;}
        public int SetShowWindow(int show){return 0;}
        public int SetNoShowUI(bool hidden){return 0;}
        public int SetDirectory(string directory){return 0;}
        public int SetSelection(IFeedShellItems items){selection=items;touch();return 0;}
        public int GetSelection(ref Guid iid,out IntPtr result)
        {
            result=IntPtr.Zero;
            if(selection==null)return unchecked((int)0x80004005);
            IntPtr identity=Marshal.GetIUnknownForObject(selection);
            try{return Marshal.QueryInterface(identity,ref iid,out result);}
            finally{Marshal.Release(identity);}
        }
        public int Execute()
        {
            try
            {
                touch();
                if(selection==null)return unchecked((int)0x80070057);
                var paths=new List<string>();
                uint count;
                if(selection.GetCount(out count)!=0)return unchecked((int)0x80004005);
                for(uint i=0;i<count;i++)
                {
                    IFeedShellItem item;
                    if(selection.GetItemAt(i,out item)!=0||item==null)continue;
                    try
                    {
                        IntPtr value;
                        if(item.GetDisplayName(0x80058000,out value)!=0||value==IntPtr.Zero)continue;
                        try{paths.Add(Marshal.PtrToStringUni(value));}
                        finally{Marshal.FreeCoTaskMem(value);}
                    }
                    finally{if(Marshal.IsComObject(item))Marshal.ReleaseComObject(item);}
                }
                if(!inbox.Submit(paths,position??Cursor.Position,false))return unchecked((int)0x80004005);
                startPet();
                return 0;
            }
            catch(Exception){return unchecked((int)0x80004005);}
        }
    }

    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    public sealed class ShellFeedFactory:IFeedClassFactory
    {
        private readonly Action touch;
        internal ShellFeedFactory(Action touch){this.touch=touch;}
        public int CreateInstance(IntPtr outer,ref Guid iid,out IntPtr instance)
        {
            instance=IntPtr.Zero;
            if(outer!=IntPtr.Zero)return unchecked((int)0x80040110);
            touch();
            IntPtr identity=Marshal.GetIUnknownForObject(new ShellFeedVerb(touch));
            try{return Marshal.QueryInterface(identity,ref iid,out instance);}
            finally{Marshal.Release(identity);}
        }
        public int LockServer(bool locked){touch();return 0;}
    }

    internal static class ShellFeedServer
    {
        [DllImport("ole32.dll")] private static extern int CoRegisterClassObject(ref Guid cls,IntPtr factory,
            uint context,uint flags,out uint cookie);
        [DllImport("ole32.dll")] private static extern int CoRevokeClassObject(uint cookie);
        internal static int Run()
        {
            OleInitialize();
            using(var context=new ApplicationContext())
            using(var timer=new Timer{Interval=15000})
            {
                timer.Tick+=delegate{context.ExitThread();};
                Action touch=delegate{timer.Stop();timer.Start();};
                var factory=new ShellFeedFactory(touch);
                IntPtr pointer=Marshal.GetComInterfaceForObject(factory,typeof(IFeedClassFactory));
                try
                {
                    uint cookie;
                    Guid cls=new Guid(ShellFeedVerb.ClassId);
                    int hr=CoRegisterClassObject(ref cls,pointer,4,1,out cookie);
                    if(hr<0)return hr;
                    try{timer.Start();Application.Run(context);}
                    finally{CoRevokeClassObject(cookie);}
                }
                finally{Marshal.Release(pointer);}
            }
            return 0;
        }
        private static void OleInitialize(){Application.OleRequired();}
    }
}
