using System;
using System.Runtime.InteropServices;

namespace NaiwaDesktop
{
    [ComVisible(true)]
    [Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IRecycleProgress
    {
        [PreserveSig] int StartOperations();
        [PreserveSig] int FinishOperations(int result);
        [PreserveSig] int PreRenameItem(uint flags,IntPtr item,IntPtr name);
        [PreserveSig] int PostRenameItem(uint flags,IntPtr item,IntPtr name,int result,IntPtr created);
        [PreserveSig] int PreMoveItem(uint flags,IntPtr item,IntPtr folder,IntPtr name);
        [PreserveSig] int PostMoveItem(uint flags,IntPtr item,IntPtr folder,IntPtr name,int result,IntPtr created);
        [PreserveSig] int PreCopyItem(uint flags,IntPtr item,IntPtr folder,IntPtr name);
        [PreserveSig] int PostCopyItem(uint flags,IntPtr item,IntPtr folder,IntPtr name,int result,IntPtr created);
        [PreserveSig] int PreDeleteItem(uint flags,IntPtr item);
        [PreserveSig] int PostDeleteItem(uint flags,IntPtr item,int result,IntPtr created);
        [PreserveSig] int PreNewItem(uint flags,IntPtr folder,IntPtr name);
        [PreserveSig] int PostNewItem(uint flags,IntPtr folder,IntPtr name,IntPtr template,uint attributes,int result,IntPtr created);
        [PreserveSig] int UpdateProgress(uint total,uint complete);
        [PreserveSig] int ResetTimer();
        [PreserveSig] int PauseTimer();
        [PreserveSig] int ResumeTimer();
    }

    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    public sealed class RecycleGuard:IRecycleProgress
    {
        public int StartOperations(){return 0;}
        public int FinishOperations(int result){return 0;}
        public int PreRenameItem(uint flags,IntPtr item,IntPtr name){return 0;}
        public int PostRenameItem(uint flags,IntPtr item,IntPtr name,int result,IntPtr created){return 0;}
        public int PreMoveItem(uint flags,IntPtr item,IntPtr folder,IntPtr name){return 0;}
        public int PostMoveItem(uint flags,IntPtr item,IntPtr folder,IntPtr name,int result,IntPtr created){return 0;}
        public int PreCopyItem(uint flags,IntPtr item,IntPtr folder,IntPtr name){return 0;}
        public int PostCopyItem(uint flags,IntPtr item,IntPtr folder,IntPtr name,int result,IntPtr created){return 0;}
        public int PreDeleteItem(uint flags,IntPtr item)
        {
            const uint recycleIfPossible=0x80;
            return (flags&recycleIfPossible)!=0?0:unchecked((int)0x800704C7);
        }
        public int PostDeleteItem(uint flags,IntPtr item,int result,IntPtr created){return 0;}
        public int PreNewItem(uint flags,IntPtr folder,IntPtr name){return 0;}
        public int PostNewItem(uint flags,IntPtr folder,IntPtr name,IntPtr template,uint attributes,int result,IntPtr created){return 0;}
        public int UpdateProgress(uint total,uint complete){return 0;}
        public int ResetTimer(){return 0;}
        public int PauseTimer(){return 0;}
        public int ResumeTimer(){return 0;}
    }
}
