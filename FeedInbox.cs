using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;

namespace NaiwaDesktop
{
    internal sealed class FeedRequest
    {
        internal readonly string[] Paths;
        internal readonly Point Cursor;
        internal readonly bool Drop;
        internal FeedRequest(string[] paths,Point cursor,bool drop){Paths=paths;Cursor=cursor;Drop=drop;}
    }

    internal sealed class FeedInbox
    {
        private readonly string folder;
        internal FeedInbox(string settingsFolder){folder=Path.Combine(settingsFolder,"feed-inbox");}

        internal bool Submit(IEnumerable<string> paths,Point cursor,bool drop)
        {
            var distinct=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var valid=new List<string>();
            foreach(string path in paths)
            {
                if(string.IsNullOrWhiteSpace(path))continue;
                string full;
                try {full=Path.GetFullPath(path);}
                catch(ArgumentException){continue;}
                catch(NotSupportedException){continue;}
                catch(PathTooLongException){continue;}
                if(distinct.Add(full))valid.Add(full);
            }
            if(valid.Count==0)return false;
            string temporary=null;
            try
            {
                Directory.CreateDirectory(folder);
                string leaf=DateTime.UtcNow.Ticks.ToString("D19")+"-"+Guid.NewGuid().ToString("N");
                temporary=Path.Combine(folder,leaf+".tmp");
                using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var output=new BinaryWriter(stream,Encoding.UTF8))
                {
                    output.Write(cursor.X);output.Write(cursor.Y);output.Write(drop);output.Write(valid.Count);
                    foreach(string path in valid)output.Write(path);
                    output.Flush();stream.Flush(true);
                }
                File.Move(temporary,Path.Combine(folder,leaf+".feed"));
                return true;
            }
            catch(IOException){return false;}
            catch(UnauthorizedAccessException){return false;}
            finally
            {
                if(temporary!=null)
                {
                    try{File.Delete(temporary);}
                    catch(IOException){}
                    catch(UnauthorizedAccessException){}
                }
            }
        }

        internal string[] Pending()
        {
            try
            {
                if(!Directory.Exists(folder))return new string[0];
                string[] entries=Directory.GetFiles(folder,"*.feed");
                Array.Sort(entries,StringComparer.Ordinal);
                return entries;
            }
            catch(IOException){return new string[0];}
            catch(UnauthorizedAccessException){return new string[0];}
        }

        internal FeedRequest Take(string entry)
        {
            FeedRequest result=Read(entry);
            return result!=null&&Complete(entry)?result:null;
        }

        internal bool Complete(string entry)
        {
            try{File.Delete(entry);return true;}
            catch(IOException){return false;}
            catch(UnauthorizedAccessException){return false;}
        }

        internal FeedRequest Read(string entry)
        {
            try
            {
                FeedRequest result;
                using(var input=new BinaryReader(File.OpenRead(entry),Encoding.UTF8))
                {
                    var point=new Point(input.ReadInt32(),input.ReadInt32());
                    bool drop=input.ReadBoolean();int count=input.ReadInt32();
                    if(count<1||count>input.BaseStream.Length||count>100000)
                        throw new InvalidDataException();
                    var paths=new string[count];
                    for(int i=0;i<count;i++)paths[i]=input.ReadString();
                    result=new FeedRequest(paths,point,drop);
                }
                return result;
            }
            catch(InvalidDataException){Quarantine(entry);}
            catch(EndOfStreamException){Quarantine(entry);}
            catch(FormatException){Quarantine(entry);}
            catch(IOException){}
            catch(UnauthorizedAccessException){}
            return null;
        }

        private static void Quarantine(string entry)
        {
            try{File.Move(entry,Path.ChangeExtension(entry,".invalid"));}
            catch(IOException){}
            catch(UnauthorizedAccessException){}
        }
    }
}
