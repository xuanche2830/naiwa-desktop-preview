using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.Windows.Forms;

namespace NaiwaDesktop
{
    internal static class DesktopIcons
    {
        [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"),
         InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
        private interface IShellWindows
        {
            [DispId(1610743816)]
            [return: MarshalAs(UnmanagedType.IDispatch)]
            object FindWindowSW([In] ref object location, [In] ref object root, int windowClass, out int hwnd, int options);
        }

        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IServiceProvider
        {
            [PreserveSig] int QueryService(ref Guid service, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellBrowser browser);
        }

        [ComImport, Guid("000214E2-0000-0000-C000-000000000046"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellBrowser
        {
            void GetWindow(); void ContextSensitiveHelp();
            void InsertMenusSB(); void SetMenuSB(); void RemoveMenusSB(); void SetStatusTextSB();
            void EnableModelessSB(); void TranslateAcceleratorSB(); void BrowseObject();
            void GetViewStateStream(); void GetControlWindow(); void SendControlMsg();
            [PreserveSig] int QueryActiveShellView([MarshalAs(UnmanagedType.Interface)] out IShellView view);
        }

        [ComImport, Guid("000214E3-0000-0000-C000-000000000046"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellView
        {
            [PreserveSig] int GetWindow(out IntPtr hwnd);
        }

        [ComImport, Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFolderView
        {
            void GetCurrentViewMode(); void SetCurrentViewMode();
            void GetFolder();
            [PreserveSig] int Item(int index, out IntPtr item);
            [PreserveSig] int ItemCount(uint flags, out int count);
            void Items();
            [PreserveSig] int GetItemPosition(IntPtr item, out Native.Point point);
            [PreserveSig] int GetSpacing(out Native.Point point);
        }

        [DllImport("shell32.dll")] private static extern int SHGetSpecialFolderLocation(IntPtr owner, int folder, out IntPtr id);
        [DllImport("shell32.dll")] private static extern IntPtr ILCombine(IntPtr parent, IntPtr child);
        [DllImport("shell32.dll")] private static extern int SHGetNameFromIDList(IntPtr id, uint type, out IntPtr name);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string type, string title);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Native.Point pt);
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Native.Point pt);
        [DllImport("user32.dll")] private static extern bool IsChild(IntPtr parent, IntPtr child);
        private delegate bool EnumerateWindow(IntPtr window,IntPtr parameter);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent,EnumerateWindow callback,IntPtr parameter);
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("oleacc.dll")]
        private static extern int AccessibleObjectFromWindow(IntPtr window,uint id,ref Guid iid,
            [MarshalAs(UnmanagedType.Interface)] out Accessibility.IAccessible accessible);
        [DllImport("shell32.dll", CharSet=CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string path, uint attributes, out FileInfo info, uint size, uint flags);

        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        private struct FileInfo
        {
            internal IntPtr Icon;
            internal int Index;
            internal uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=260)] internal string DisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=80)] internal string TypeName;
        }

        internal static Bitmap FileIcon(string path)
        {
            FileInfo data;
            uint attributes=Directory.Exists(path)?0x10u:0x80u;
            if(SHGetFileInfo(path,attributes,out data,(uint)Marshal.SizeOf(typeof(FileInfo)),0x110)==IntPtr.Zero || data.Icon==IntPtr.Zero)
                return null;
            try { return Icon.FromHandle(data.Icon).ToBitmap(); }
            finally { Native.DestroyIcon(data.Icon); }
        }

        internal static bool TryLocate(string path,out Point center,out string reason)
        {
            center=Point.Empty;
            string parent=Path.GetDirectoryName(path);
            if(!string.Equals(parent,Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),StringComparison.OrdinalIgnoreCase) &&
               !string.Equals(parent,Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),StringComparison.OrdinalIgnoreCase))
            {
                reason="文件位于桌面目录之外";
                return false;
            }
            reason="桌面列表找不到该图标，或 Windows 未提供图标位置";
            return TryFolderView(path,out center,ref reason)||TryDesktopList(path,out center,ref reason);
        }

        private static bool TryFolderView(string path,out Point center,ref string reason)
        {
            center=Point.Empty;
            object shell=null, desktop=null;
            IShellBrowser browser=null;
            IShellView view=null;
            IntPtr rootId=IntPtr.Zero;
            try
            {
                shell=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
                object location=0, root=null;
                int hwnd;
                desktop=((IShellWindows)shell).FindWindowSW(ref location,ref root,8,out hwnd,1);
                if(desktop==null)return false;
                Guid service=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
                Guid iid=typeof(IShellBrowser).GUID;
                if(((IServiceProvider)desktop).QueryService(ref service,ref iid,out browser)!=0 ||
                   browser.QueryActiveShellView(out view)!=0)return false;
                IntPtr viewWindow;
                if(view.GetWindow(out viewWindow)!=0)return false;
                IntPtr list=FindWindowEx(viewWindow,IntPtr.Zero,"SysListView32",null);
                if(list==IntPtr.Zero || !Native.IsWindowVisible(list))
                {reason="桌面图标列表隐藏或不可用";return false;}
                IFolderView folder=(IFolderView)view;
                int count;
                Native.Point spacing;
                if(folder.ItemCount(2,out count)!=0 || folder.GetSpacing(out spacing)!=0 ||
                   SHGetSpecialFolderLocation(IntPtr.Zero,0,out rootId)!=0)return false;
                for(int i=0;i<count;i++)
                {
                    IntPtr id;
                    if(folder.Item(i,out id)!=0 || id==IntPtr.Zero)continue;
                    try
                    {
                        if(!string.Equals(path,FileSystemPath(rootId,id),StringComparison.OrdinalIgnoreCase))continue;
                        Native.Point point;
                        if(folder.GetItemPosition(id,out point)!=0 || !ClientToScreen(list,ref point))return false;
                        // Read the shell renderer's item bounds when the accessible child agrees
                        // with both the path and the position of the matching folder-view item.
                        Point position=new Point(point.X,point.Y);
                        Rectangle item;
                        if(TryItemBounds(list,path,i+1,out item) &&
                           Rectangle.Inflate(item,Math.Max(8,spacing.X/2),Math.Max(8,spacing.Y/2)).Contains(position))
                            return Visible(list,IconCenter(item),"Shell 项目与可访问性边界匹配",out center,ref reason);
                        Point estimate=new Point(point.X+Math.Max(0,spacing.X/2),point.Y+Math.Max(8,spacing.Y/3));
                        return Visible(list,estimate,"Shell 坐标与图标间距估算",out center,ref reason);
                    }
                    finally { Marshal.FreeCoTaskMem(id); }
                }
                return false;
            }
            catch(COMException){return false;}
            catch(InvalidCastException){return false;}
            catch(UnauthorizedAccessException){reason="Windows 拒绝访问桌面 Shell 接口";return false;}
            finally
            {
                Marshal.FreeCoTaskMem(rootId);
                if(view!=null)Marshal.ReleaseComObject(view);
                if(browser!=null)Marshal.ReleaseComObject(browser);
                if(desktop!=null)Marshal.ReleaseComObject(desktop);
                if(shell!=null)Marshal.ReleaseComObject(shell);
            }
        }

        private static bool TryDesktopList(string path,out Point center,ref string reason)
        {
            center=Point.Empty;
            IntPtr shell=GetShellWindow();
            IntPtr list=FindDesktopIconList(shell);
            if(list!=IntPtr.Zero && LocateInList(list,path,out center,ref reason))return true;
            IntPtr after=IntPtr.Zero;
            for(;;)
            {
                after=FindWindowEx(IntPtr.Zero,after,null,null);
                if(after==IntPtr.Zero)return false;
                if(after==shell)continue;
                string name=WindowClass(after);
                if(name!="Progman"&&name!="WorkerW")continue;
                list=FindDesktopIconList(after);
                if(list!=IntPtr.Zero&&LocateInList(list,path,out center,ref reason))return true;
            }
        }

        private static string WindowClass(IntPtr window)
        {
            StringBuilder type=new StringBuilder(32);
            Native.GetClassName(window,type,type.Capacity);
            return type.ToString();
        }

        private static IntPtr FindDesktopIconList(IntPtr shell)
        {
            if(shell==IntPtr.Zero)return IntPtr.Zero;
            IntPtr found=IntPtr.Zero;
            // Newer Explorer builds can nest the desktop view inside another shell window.
            EnumChildWindows(shell,delegate(IntPtr child,IntPtr unused)
            {
                if(WindowClass(child)!="SHELLDLL_DefView")return true;
                found=FindWindowEx(child,IntPtr.Zero,"SysListView32",null);
                return found==IntPtr.Zero;
            },IntPtr.Zero);
            return found;
        }

        private static bool LocateInList(IntPtr list,string path,out Point center,ref string reason)
        {
            center=Point.Empty;
            if(!Native.IsWindowVisible(list))
            {reason="桌面图标列表隐藏";return false;}
            Rectangle item;
            if(TryItemBounds(list,path,0,out item))
                return Visible(list,IconCenter(item),"桌面可访问性列表的唯一文件名匹配",out center,ref reason);
            if(TryAutomationBounds(list,path,out item))
                return Visible(list,IconCenter(item),"桌面 UI Automation 的唯一文件名匹配",out center,ref reason);
            reason="桌面列表可见，但未找到唯一匹配的图标";
            return false;
        }

        private static bool TryAutomationBounds(IntPtr list,string path,out Rectangle bounds)
        {
            bounds=Rectangle.Empty;
            try
            {
                FileInfo info;
                SHGetFileInfo(path,0,out info,(uint)Marshal.SizeOf(typeof(FileInfo)),0x200);
                string filename=Path.GetFileName(path),stem=Path.GetFileNameWithoutExtension(path);
                AutomationElement root=AutomationElement.FromHandle(list);
                if(root==null)return false;
                AutomationElementCollection entries=root.FindAll(TreeScope.Children,
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem));
                foreach(AutomationElement entry in entries)
                {
                    string name=entry.Current.Name;
                    if(!string.Equals(name,info.DisplayName,StringComparison.OrdinalIgnoreCase)&&
                       !string.Equals(name,filename,StringComparison.OrdinalIgnoreCase)&&
                       !string.Equals(name,stem,StringComparison.OrdinalIgnoreCase))continue;
                    System.Windows.Rect rect=entry.Current.BoundingRectangle;
                    if(rect.IsEmpty||rect.Width<2||rect.Height<2)continue;
                    if(!bounds.IsEmpty)return false;
                    bounds=Rectangle.Round(new RectangleF((float)rect.X,(float)rect.Y,(float)rect.Width,(float)rect.Height));
                }
                return !bounds.IsEmpty;
            }
            catch(ElementNotAvailableException){return false;}
            catch(COMException){return false;}
            catch(InvalidOperationException){return false;}
            catch(UnauthorizedAccessException){return false;}
        }

        private static bool TryItemBounds(IntPtr list,string path,int child,out Rectangle bounds)
        {
            bounds=Rectangle.Empty;
            FileInfo info;
            string filename=Path.GetFileName(path);
            SHGetFileInfo(path,0,out info,(uint)Marshal.SizeOf(typeof(FileInfo)),0x200);
            Accessibility.IAccessible items=null;
            try
            {
                Guid iid=typeof(Accessibility.IAccessible).GUID;
                if(AccessibleObjectFromWindow(list,unchecked((uint)-4),ref iid,out items)!=0||items==null)
                    return false;
                int first=child>0?child:1,last=child>0?child:items.accChildCount;
                for(int i=first;i<=last;i++)
                {
                    string name=items.get_accName(i);
                    if(!string.Equals(name,info.DisplayName,StringComparison.OrdinalIgnoreCase)&&
                       !string.Equals(name,filename,StringComparison.OrdinalIgnoreCase))continue;
                    int x,y,w,h;
                    items.accLocation(out x,out y,out w,out h,i);
                    if(w<2||h<2)continue;
                    if(!bounds.IsEmpty)return false; // Ambiguous display names cannot identify a path.
                    bounds=new Rectangle(x,y,w,h);
                }
                return !bounds.IsEmpty;
            }
            catch(COMException){return false;}
            catch(ArgumentException){return false;}
            catch(UnauthorizedAccessException){return false;}
            finally{if(items!=null&&Marshal.IsComObject(items))Marshal.ReleaseComObject(items);}
        }

        private static Point IconCenter(Rectangle item)
        {
            return new Point(item.Left+item.Width/2,item.Top+Math.Min(item.Width/2,Math.Max(8,item.Height/3)));
        }

        private static bool Visible(IntPtr list,Point target,string source,out Point center,ref string reason)
        {
            center=Point.Empty;
            if(!Screen.FromPoint(target).Bounds.Contains(target))
            {reason="找到图标，但计算出的中心位于屏幕外";return false;}
            IntPtr hit=WindowFromPoint(new Native.Point(target.X,target.Y));
            if(hit!=list&&!IsChild(list,hit))
            {reason="找到图标，但图标中心被其他窗口遮挡 "+target.X+","+target.Y;return false;}
            center=target;
            reason=source;
            return true;
        }

        private static string FileSystemPath(IntPtr rootId,IntPtr id)
        {
            IntPtr absolute=ILCombine(rootId,id);
            if(absolute==IntPtr.Zero)return null;
            try
            {
                IntPtr name;
                if(SHGetNameFromIDList(absolute,0x80058000,out name)!=0)return null;
                try { return Marshal.PtrToStringUni(name); }
                finally { Marshal.FreeCoTaskMem(name); }
            }
            finally { Marshal.FreeCoTaskMem(absolute); }
        }
    }
}
