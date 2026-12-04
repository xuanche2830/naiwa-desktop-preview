using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace NaiwaDesktop
{
    internal sealed class FeedIdentity
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct FileInformation
        {
            internal uint Attributes,CreatedLow,CreatedHigh,AccessLow,AccessHigh,WriteLow,WriteHigh,
                Volume,SizeHigh,SizeLow,Links,IndexHigh,IndexLow;
        }

        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        private static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,
            uint disposition,uint flags,IntPtr template);
        [DllImport("kernel32.dll",SetLastError=true)]
        private static extern bool GetFileInformationByHandle(SafeFileHandle handle,out FileInformation information);

        private readonly Dictionary<string,FileInformation> items=new Dictionary<string,FileInformation>(StringComparer.OrdinalIgnoreCase);

        internal FeedIdentity(IEnumerable<string> paths)
        {
            foreach(string path in paths)
            {
                FileInformation info;
                if(Read(path,out info))items[path]=info;
            }
        }

        internal bool Matches(string path)
        {
            FileInformation expected,current;
            return items.TryGetValue(path,out expected)&&Read(path,out current)&&
                current.Volume==expected.Volume&&current.IndexHigh==expected.IndexHigh&&
                current.IndexLow==expected.IndexLow&&current.CreatedHigh==expected.CreatedHigh&&
                current.CreatedLow==expected.CreatedLow;
        }

        private static bool Read(string path,out FileInformation info)
        {
            info=new FileInformation();
            const uint readAttributes=0x80, shareReadWriteDelete=7, openExisting=3;
            const uint openDirectory=0x02000000, inspectLinkItself=0x00200000;
            using(SafeFileHandle file=CreateFile(path,readAttributes,shareReadWriteDelete,IntPtr.Zero,
                openExisting,openDirectory|inspectLinkItself,IntPtr.Zero))
                return !file.IsInvalid&&GetFileInformationByHandle(file,out info)&&
                    (info.IndexHigh!=0||info.IndexLow!=0);
        }
    }
}
