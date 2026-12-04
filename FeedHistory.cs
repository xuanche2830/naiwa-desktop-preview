using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace NaiwaDesktop
{
    internal enum FeedStatus { Recycled,Pocket,Kept,Unknown,Restored,Included }

    internal sealed class FeedEntry
    {
        internal readonly DateTime When;
        internal readonly string Original,Stored,Detail;
        internal readonly FeedStatus Status;

        internal FeedEntry(string original,FeedStatus status,string stored,string detail)
            :this(DateTime.UtcNow,original,status,stored,detail){}

        internal FeedEntry(DateTime when,string original,FeedStatus status,string stored,string detail)
        {
            When=when;Original=original;Status=status;Stored=stored;Detail=detail;
        }

        internal string Destination
        {
            get
            {
                switch(Status)
                {
                    case FeedStatus.Recycled:return "已送入回收站";
                    case FeedStatus.Pocket:return "奶蛙口袋";
                    case FeedStatus.Kept:return "保留原处";
                    case FeedStatus.Restored:return "已还原";
                    case FeedStatus.Included:return "随上级文件夹";
                    default:return "去向待核对";
                }
            }
        }
    }

    internal sealed class FeedHistory
    {
        private const int RecentCount=200;
        private readonly object gate=new object();
        private readonly string root,log;
        internal readonly string PocketRoot;
        internal FeedHistory(string root,string pocket){this.root=root;PocketRoot=pocket;log=Path.Combine(root,"feed-history.tsv");}

        private static string Encode(string value){return Convert.ToBase64String(Encoding.UTF8.GetBytes(value??""));}
        private static string Decode(string value){return Encoding.UTF8.GetString(Convert.FromBase64String(value));}

        internal bool Record(FeedEntry row)
        {
            lock(gate)
            {
                try
                {
                    Directory.CreateDirectory(root);
                    string data=string.Join("\t",new[]{row.When.Ticks.ToString(CultureInfo.InvariantCulture),
                        row.Status.ToString(),Encode(row.Original),Encode(row.Stored),Encode(row.Detail)});
                    File.AppendAllText(log,data+Environment.NewLine,Encoding.UTF8);
                    return true;
                }
                catch(IOException){return false;}
                catch(UnauthorizedAccessException){return false;}
            }
        }

        internal List<FeedEntry> Read(out string warning)
        {
            lock(gate)
            {
                warning="";
                Queue<FeedEntry> recent=new Queue<FeedEntry>();
                HashSet<string> tracked=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<FeedEntry> rows=new List<FeedEntry>();
                try
                {
                    if(File.Exists(log))
                        foreach(string line in File.ReadLines(log,Encoding.UTF8))
                        {
                            string[] fields=line.Split('\t');long ticks;FeedStatus status;
                            if(fields.Length!=5||!long.TryParse(fields[0],out ticks)||!Enum.TryParse(fields[1],out status))continue;
                            try
                            {
                                FeedEntry row=new FeedEntry(new DateTime(ticks,DateTimeKind.Utc),
                                    Decode(fields[2]),status,Decode(fields[3]),Decode(fields[4]));
                                recent.Enqueue(row);
                                if(recent.Count>RecentCount)recent.Dequeue();
                            }
                            catch(FormatException){}
                            catch(ArgumentOutOfRangeException){}
                        }
                    rows.AddRange(recent);
                    foreach(FeedEntry row in rows)
                        if(row.Stored.Length>0)tracked.Add(row.Stored);
                    if(Directory.Exists(PocketRoot))
                        foreach(string batch in Directory.EnumerateDirectories(PocketRoot))
                        {
                            FeedEntry row=ReadPocket(batch);
                            if(row!=null&&tracked.Add(row.Stored))rows.Add(row);
                        }
                }
                catch(IOException){warning="部分投喂记录无法读取。";}
                catch(UnauthorizedAccessException){warning="无法读取部分记录，请检查文件夹权限。";}
                HashSet<string> latestPocket=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                rows.Sort(delegate(FeedEntry a,FeedEntry b){return b.When.CompareTo(a.When);});
                // A restore supersedes the corresponding pocket row. A later feed of the same
                // original path has a different pocket path and remains a separate record.
                rows.RemoveAll(delegate(FeedEntry row){
                    return row.Stored.Length>0&&!latestPocket.Add(row.Stored);
                });
                return rows;
            }
        }

        private FeedEntry ReadPocket(string batch)
        {
            try
            {
                string manifest=Path.Combine(batch,"manifest.txt");
                if(!File.Exists(manifest))return null;
                string[] fields=File.ReadAllLines(manifest,Encoding.UTF8);
                if(fields.Length!=2||!ValidPocket(batch,fields[0],fields[1]))return null;
                return new FeedEntry(File.GetLastWriteTimeUtc(manifest),fields[0],FeedStatus.Pocket,fields[1],"由口袋清单找回");
            }
            catch(IOException){return null;}
            catch(UnauthorizedAccessException){return null;}
            catch(ArgumentException){return null;}
            catch(NotSupportedException){return null;}
        }

        private bool ValidPocket(string batch,string original,string stored)
        {
            string rootPath=Path.GetFullPath(PocketRoot).TrimEnd('\\');
            string source=Path.GetFullPath(stored);
            string output=Path.GetFullPath(original);
            string contents=Path.Combine(batch,"contents");
            return Path.IsPathRooted(original)&&Path.IsPathRooted(stored)&&
                !output.StartsWith(@"\\")&&output.IndexOf(':',2)<0&&
                string.Equals(Path.GetDirectoryName(batch),rootPath,StringComparison.OrdinalIgnoreCase)&&
                string.Equals(Path.GetDirectoryName(source),contents,StringComparison.OrdinalIgnoreCase)&&
                string.Equals(Path.GetFileName(source),Path.GetFileName(output),StringComparison.OrdinalIgnoreCase)&&
                !Feeder.IsProtectedLocation(output)&&!Feeder.ContainsPath(output,rootPath)&&
                !IsLink(rootPath)&&!IsLink(batch)&&!IsLink(contents)&&!IsLink(source);
        }

        private static bool IsLink(string path){return (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;}

        internal bool Restore(FeedEntry entry,out string note)
        {
            lock(gate)
            {
                try
                {
                    if(entry.Status!=FeedStatus.Pocket)
                    {note="请先选择一条口袋记录。";return false;}
                    string batch=Path.GetDirectoryName(Path.GetDirectoryName(entry.Stored));
                    FeedEntry verified=ReadPocket(batch);
                    if(verified==null||!string.Equals(verified.Original,entry.Original,StringComparison.OrdinalIgnoreCase)||
                       !string.Equals(verified.Stored,entry.Stored,StringComparison.OrdinalIgnoreCase))
                    {note="口袋文件已不存在，或清单与记录不一致。";return false;}
                    string parent=Path.GetDirectoryName(entry.Original);
                    if(!Directory.Exists(parent)){note="原文件夹不存在。请先恢复原文件夹。";return false;}
                    if(File.Exists(entry.Original)||Directory.Exists(entry.Original))
                    {note="原位置已有同名文件或文件夹，请先处理同名项目。";return false;}
                    if(!Feeder.TryMove(entry.Stored,entry.Original))
                    {note="还原失败。请检查文件占用、权限或原位置的同名项目。";return false;}
                    bool recorded=Record(new FeedEntry(entry.Original,FeedStatus.Restored,entry.Stored,"已还原到原位置"));
                    note=recorded?"已还原到原位置。":"文件已还原，但历史记录写入失败。";
                    return true;
                }
                catch(IOException){note="无法访问口袋文件或原位置。";return false;}
                catch(UnauthorizedAccessException){note="还原失败，请检查权限。";return false;}
                catch(ArgumentException){note="还原路径无效。";return false;}
            }
        }
    }

    internal sealed class RecentFeedWindow:Form
    {
        private readonly FeedHistory history;
        private readonly ListView list=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,MultiSelect=false};
        private readonly Button restore=new Button{Text="还原到原位置",AutoSize=true,Enabled=false};
        private readonly Label status=new Label{AutoSize=true,Padding=new Padding(8,7,0,0)};

        internal RecentFeedWindow(FeedHistory history)
        {
            this.history=history;Text="奶蛙 · 最近投喂";Size=new Size(920,465);MinimumSize=new Size(580,270);
            StartPosition=FormStartPosition.CenterScreen;
            list.Columns.Add("时间",120);list.Columns.Add("文件",165);list.Columns.Add("结果",108);
            list.Columns.Add("原路径",300);list.Columns.Add("说明",260);
            Controls.Add(list);
            var actions=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=42,Padding=new Padding(5)};
            var refresh=new Button{Text="刷新",AutoSize=true};
            var recycle=new Button{Text="打开回收站",AutoSize=true};
            actions.Controls.AddRange(new Control[]{restore,recycle,refresh,status});Controls.Add(actions);
            list.SelectedIndexChanged+=delegate{restore.Enabled=SelectedPocket()!=null;};
            restore.Click+=delegate
            {
                FeedEntry row=SelectedPocket();
                if(row==null)return;
                string message;
                if(history.Restore(row,out message))RefreshRows();
                MessageBox.Show(this,message,Text,MessageBoxButtons.OK,MessageBoxIcon.Information);
            };
            refresh.Click+=delegate{RefreshRows();};
            recycle.Click+=delegate
            {
                try{Process.Start(new ProcessStartInfo("explorer.exe","shell:RecycleBinFolder"));}
                catch(System.ComponentModel.Win32Exception){MessageBox.Show(this,"无法打开回收站。",Text);}
            };
            RefreshRows();
        }

        private FeedEntry SelectedPocket()
        {
            if(list.SelectedItems.Count==0)return null;
            FeedEntry entry=(FeedEntry)list.SelectedItems[0].Tag;
            return entry.Status==FeedStatus.Pocket?entry:null;
        }

        internal void RefreshRows()
        {
            string warning;
            List<FeedEntry> rows=history.Read(out warning);
            list.BeginUpdate();
            try
            {
                list.Items.Clear();
                foreach(FeedEntry row in rows)
                    list.Items.Add(new ListViewItem(new[]{row.When.ToLocalTime().ToString("MM-dd HH:mm:ss"),
                        Path.GetFileName(row.Original.TrimEnd('\\')),row.Destination,row.Original,row.Detail}){Tag=row});
            }
            finally{list.EndUpdate();}
            restore.Enabled=false;
            status.Text=warning.Length>0?warning:rows.Count==0?"暂无投喂记录":"共 "+rows.Count+" 条记录";
        }
    }
}
