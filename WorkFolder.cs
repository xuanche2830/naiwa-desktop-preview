using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Windows.Forms;

namespace NaiwaDesktop
{
    internal sealed class WorkFolder
    {
        private readonly string index;
        internal WorkFolder(string folder){index=Path.Combine(folder,"work-folder.txt");}

        internal List<string> Load()
        {
            if(!File.Exists(index))return new List<string>();
            return new List<string>(File.ReadAllLines(index));
        }

        internal int Add(IEnumerable<string> paths,List<string> added=null)
        {
            List<string> existing=Load();
            var seen=new HashSet<string>(existing,StringComparer.OrdinalIgnoreCase);
            int initial=existing.Count;
            foreach(string path in paths)
                if(File.Exists(path)&&seen.Add(path))
                {
                    existing.Add(path);
                    if(added!=null)added.Add(path);
                }
            if(existing.Count!=initial)Save(existing);
            return existing.Count-initial;
        }

        internal void Remove(IEnumerable<string> paths)
        {
            var selected=new HashSet<string>(paths,StringComparer.OrdinalIgnoreCase);
            List<string> current=Load();
            current.RemoveAll(selected.Contains);
            Save(current);
        }

        private void Save(List<string> paths)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(index));
            string temp=index+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllLines(temp,paths);
                if(File.Exists(index))File.Replace(temp,index,null);
                else File.Move(temp,index);
            }
            finally{if(File.Exists(temp))File.Delete(temp);}
        }

        internal sealed class Entry
        {
            internal readonly string Path,Name;
            internal Entry(string path,string name){Path=path;Name=name;}
        }

        internal static List<Entry> Plan(IEnumerable<string> paths)
        {
            var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var plan=new List<Entry>();
            foreach(string path in paths)
            {
                string name=Path.GetFileName(path),stem=Path.GetFileNameWithoutExtension(name),ext=Path.GetExtension(name);
                string entry=name;
                for(int number=2;!used.Add(entry);number++)entry=stem+" ("+number+")"+ext;
                plan.Add(new Entry(path,entry));
            }
            return plan;
        }

        internal static void Export(List<Entry> entries,string destination)
        {
            if(entries.Count==0)throw new IOException("工作夹是空的。");
            if(File.Exists(destination))throw new IOException("目标已存在，请选择新的 ZIP 文件名。");
            string temp=Path.Combine(Path.GetDirectoryName(destination),".naiwa-"+Guid.NewGuid().ToString("N")+".tmp");
            try
            {
                using(var stream=new FileStream(temp,FileMode.CreateNew))
                using(var zip=new ZipArchive(stream,ZipArchiveMode.Create))
                    foreach(Entry entry in entries)
                        using(var source=new FileStream(entry.Path,FileMode.Open,FileAccess.Read,FileShare.Read))
                        using(Stream target=zip.CreateEntry(entry.Name,CompressionLevel.Fastest).Open())source.CopyTo(target);
                File.Move(temp,destination);
            }
            finally{if(File.Exists(temp))File.Delete(temp);}
        }

        internal static void Verify(string output,Action<bool,string> check)
        {
            string area=Path.Combine(output,"work-folder-tests");
            string sub=Path.Combine(area,"another");
            Directory.CreateDirectory(sub);
            string first=Path.Combine(area,"材料.txt"),second=Path.Combine(sub,"材料.txt");
            File.WriteAllText(first,"one");File.WriteAllText(second,"two");
            var folder=new WorkFolder(area);
            check(folder.Add(new[]{first,first,sub,second})==2&&folder.Add(new[]{second})==0,
                "work folder stores distinct file references only");
            List<string> saved=new WorkFolder(area).Load();
            check(saved.Count==2&&saved[0]==first&&saved[1]==second,"work folder persists ordered paths");
            List<Entry> entries=Plan(saved);
            string zipPath=Path.Combine(area,Guid.NewGuid().ToString("N")+".zip");
            Export(entries,zipPath);
            using(ZipArchive zip=ZipFile.OpenRead(zipPath))
            using(var copy=new StreamReader(zip.GetEntry("材料 (2).txt").Open()))
                check(zip.Entries.Count==2&&copy.ReadToEnd()=="two"&&File.ReadAllText(first)=="one",
                    "export copies both same-named files with distinct ZIP names");
            bool refused=false;
            try{Export(entries,zipPath);}catch(IOException){refused=true;}
            check(refused&&File.Exists(zipPath),"export preserves a pre-existing destination");
            string fail=Path.Combine(area,"incomplete.zip");
            refused=false;
            try{Export(Plan(new[]{first,Path.Combine(area,"missing")}),fail);}catch(IOException){refused=true;}
            check(refused&&!File.Exists(fail)&&Directory.GetFiles(area,".naiwa-*.tmp").Length==0&&File.Exists(first),
                "missing source prevents publishing a partial archive and cleans temporary output");
            folder.Remove(new[]{first,second});
            check(folder.Load().Count==0&&File.Exists(first)&&File.Exists(second),"removal changes references only");
        }
    }

    internal sealed class WorkFolderWindow:Form
    {
        private readonly WorkFolder folder;
        private readonly Action<int> previewSelection;
        private readonly Action onExported;
        private readonly ListView list=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,HideSelection=false,MultiSelect=true,AllowDrop=true};
        private readonly Button remove=new Button{Text="移除选中项",AutoSize=true,Enabled=false};
        private readonly Button export=new Button{Text="导出全部为 ZIP",AutoSize=true,Enabled=false};
        private readonly Label status=new Label{AutoSize=true,Padding=new Padding(6,6,0,0)};
        private bool exporting,dragging,active,refreshing;
        internal bool Exporting{get{return exporting;}}

        internal WorkFolderWindow(WorkFolder folder,Action<int> previewSelection=null,Action onExported=null)
        {
            this.folder=folder;this.previewSelection=previewSelection;
            this.onExported=onExported;
            Text="奶蛙 · 工作夹";Size=new Size(860,440);MinimumSize=new Size(570,300);
            StartPosition=FormStartPosition.CenterScreen;Font=new Font("Microsoft YaHei UI",9f);
            list.Columns.Add("ZIP 内名称",220);list.Columns.Add("原始路径",425);list.Columns.Add("状态",110);
            var dropArea=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(12,0,8,0),
                BackColor=Color.FromArgb(255,242,208),AllowDrop=true,
                Text="拖文件到这里暂存。选中一项或多项，再从列表拖到目标窗口。"};
            var pin=new CheckBox{Dock=DockStyle.Right,AutoSize=true,Text="置顶便于拖出",Checked=true};
            TopMost=pin.Checked;
            pin.CheckedChanged+=delegate{TopMost=pin.Checked;};
            var header=new Panel{Dock=DockStyle.Top,Height=42};
            header.Controls.Add(dropArea);header.Controls.Add(pin);
            var actions=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=40,Padding=new Padding(6,3,6,0)};
            var reload=new Button{Text="刷新",AutoSize=true};
            actions.Controls.AddRange(new Control[]{export,remove,reload});
            status.Dock=DockStyle.Bottom;status.AutoSize=false;status.Height=30;
            Controls.Add(list);Controls.Add(actions);Controls.Add(status);Controls.Add(header);
            dropArea.DragEnter+=CheckDrop;dropArea.DragDrop+=ReceiveDrop;
            list.DragEnter+=CheckDrop;list.DragDrop+=ReceiveDrop;
            list.ItemDrag+=delegate(object sender,ItemDragEventArgs args)
            {
                if(args.Button==MouseButtons.Left)DragSelection((ListViewItem)args.Item);
            };
            list.SelectedIndexChanged+=delegate{if(!refreshing)SelectionChanged();};
            Activated+=delegate{active=true;SelectionChanged();};
            Deactivate+=delegate{active=false;SelectionChanged();};
            FormClosed+=delegate{if(previewSelection!=null)previewSelection(0);};
            reload.Click+=delegate{if(!exporting)RefreshRows();};
            remove.Click+=delegate
            {
                var paths=new List<string>();
                foreach(ListViewItem item in list.SelectedItems)paths.Add((string)item.Tag);
                try{folder.Remove(paths);RefreshRows();}
                catch(IOException){status.Text="无法更新工作夹。";}
                catch(UnauthorizedAccessException){status.Text="无法更新工作夹。";}
            };
            export.Click+=delegate{BeginExport();};
            FormClosing+=delegate(object sender,FormClosingEventArgs args)
            {
                if(!exporting||args.CloseReason!=CloseReason.UserClosing)return;
                args.Cancel=true;status.Text="正在导出，请稍候。";
            };
            RefreshRows();
        }

        internal void RefreshRows()
        {
            RefreshRows(SelectedPaths());
        }

        private void RefreshRows(IEnumerable<string> selection)
        {
            if(exporting)return;
            var selected=new HashSet<string>(selection,StringComparer.OrdinalIgnoreCase);
            refreshing=true;list.BeginUpdate();
            try
            {
                list.Items.Clear();export.Enabled=remove.Enabled=false;
                List<WorkFolder.Entry> entries=WorkFolder.Plan(folder.Load());
                int missing=0;
                foreach(WorkFolder.Entry entry in entries)
                {
                    bool exists=File.Exists(entry.Path);
                    if(!exists)missing++;
                    var item=new ListViewItem(new[]{entry.Name,entry.Path,exists?"可用":"无法访问"}){Tag=entry.Path};
                    list.Items.Add(item);item.Selected=selected.Contains(entry.Path);
                }
                export.Enabled=entries.Count>0&&missing==0;
                status.Text=missing>0?"请移除无法访问的 "+missing+" 项，或找回文件后刷新。":entries.Count+" 个文件";
            }
            catch(IOException){status.Text="无法读取工作夹。";}
            catch(UnauthorizedAccessException){status.Text="无法读取工作夹。";}
            finally{list.EndUpdate();refreshing=false;SelectionChanged();}
        }

        private List<string> SelectedPaths()
        {
            var paths=new List<string>();
            foreach(ListViewItem item in list.SelectedItems)paths.Add((string)item.Tag);
            return paths;
        }

        private void SelectionChanged()
        {
            remove.Enabled=!exporting&&list.SelectedItems.Count>0;
            if(previewSelection!=null)previewSelection(active||dragging?SelectedPaths().FindAll(File.Exists).Count:0);
        }

        private void CheckDrop(object sender,DragEventArgs args)
        {
            args.Effect=!exporting&&!dragging&&(args.AllowedEffect&DragDropEffects.Copy)!=0&&
                args.Data!=null&&args.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
        }

        private void ReceiveDrop(object sender,DragEventArgs args)
        {
            CheckDrop(sender,args);
            if(args.Effect==DragDropEffects.None)return;
            string[] paths=args.Data.GetData(DataFormats.FileDrop) as string[];
            if(paths==null||paths.Length==0){args.Effect=DragDropEffects.None;return;}
            try
            {
                var available=Array.FindAll(paths,File.Exists);
                var added=new List<string>();
                int count=folder.Add(available,added);
                if(count>0)
                {
                    Activate();
                    RefreshRows(added);
                    if(list.SelectedItems.Count>0)list.SelectedItems[0].EnsureVisible();
                }
                else args.Effect=DragDropEffects.None;
                int skipped=paths.Length-available.Length;
                status.Text=(count>0?"已接收 "+count+" 个文件":available.Length>0?"这些文件已在工作夹里":"没有可暂存的文件")+
                    (skipped>0?" · 跳过 "+skipped+" 个文件夹或失效项":"");
            }
            catch(IOException){args.Effect=DragDropEffects.None;status.Text="无法保存工作夹。";}
            catch(UnauthorizedAccessException){args.Effect=DragDropEffects.None;status.Text="无法保存工作夹。";}
        }

        private static DataObject CreateDragData(List<string> paths)
        {
            if(paths.Count==0||paths.Exists(path=>!File.Exists(path)))return null;
            var data=new DataObject(DataFormats.FileDrop,paths.ToArray());
            data.SetData("Preferred DropEffect",new MemoryStream(BitConverter.GetBytes((int)DragDropEffects.Copy)));
            return data;
        }

        private void DragSelection(ListViewItem start)
        {
            if(exporting||dragging)return;
            List<string> paths=start.Selected?SelectedPaths():new List<string>{(string)start.Tag};
            DataObject data=CreateDragData(paths);
            if(data==null){status.Text="选中的文件有失效项，请刷新后重选。";return;}
            dragging=true;
            try
            {
                DragDropEffects result=list.DoDragDrop(data,DragDropEffects.Copy);
                status.Text=result==DragDropEffects.Copy?"已拖出 "+paths.Count+" 个文件 · 确认后可移除":"拖放未完成 · 可重试";
            }
            finally{dragging=false;SelectionChanged();}
        }

        internal static void VerifyRelay(string output,Action<bool,string> check)
        {
            string area=Path.Combine(output,"relay-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(area);
            string first=Path.Combine(area,"简历.txt"),second=Path.Combine(area,"照片.txt"),third=Path.Combine(area,"说明.txt");
            foreach(string path in new[]{first,second,third})File.WriteAllText(path,Path.GetFileName(path));
            var folder=new WorkFolder(area);
            int preview=0;
            using(var window=new WorkFolderWindow(folder,count=>preview=count))
            {
                window.Show();Application.DoEvents();window.active=true;
                var payload=new DataObject(DataFormats.FileDrop,new[]{first,second,third,area});
                var drop=new DragEventArgs(payload,0,0,0,DragDropEffects.Copy|DragDropEffects.Move,DragDropEffects.None);
                window.ReceiveDrop(window.list,drop);
                check(drop.Effect==DragDropEffects.Copy&&window.list.Items.Count==3&&preview==3,
                    "work folder accepts three files by copy, skips the folder, and previews three boxes");
                List<string> selected=window.SelectedPaths();
                DataObject outgoing=CreateDragData(selected);
                var paths=(string[])outgoing.GetData(DataFormats.FileDrop);
                using(var effect=(MemoryStream)outgoing.GetData("Preferred DropEffect"))
                    check(paths.Length==3&&paths[0]==first&&paths[2]==third&&BitConverter.ToInt32(effect.ToArray(),0)==1,
                        "outgoing batch has the original Windows file paths and requests copy");
                window.ReceiveDrop(window.list,drop);
                check(drop.Effect==DragDropEffects.None&&folder.Load().Count==3,"repeated drops do not duplicate saved paths");
                File.Delete(second);
                check(CreateDragData(selected)==null&&folder.Load().Count==3,
                    "a missing source cancels the entire outbound batch and leaves references available for review");
                File.WriteAllText(second,"restored");
                window.remove.PerformClick();
                check(folder.Load().Count==0&&File.Exists(first)&&File.Exists(second)&&File.Exists(third)&&preview==0,
                    "explicit removal releases the preview and preserves original files");
                window.Close();
            }
        }

        private void BeginExport()
        {
            var paths=new List<string>();
            foreach(ListViewItem item in list.Items)paths.Add((string)item.Tag);
            List<WorkFolder.Entry> entries=WorkFolder.Plan(paths);
            string destination;
            using(var dialog=new SaveFileDialog{Filter="ZIP 文件 (*.zip)|*.zip",DefaultExt="zip",AddExtension=true,
                OverwritePrompt=false,FileName="奶蛙工作夹-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip"})
            {
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                destination=dialog.FileName;
            }
            if(File.Exists(destination)){status.Text="目标已存在，请换个文件名。";return;}
            ExportTo(entries,destination);
        }

        private void ExportTo(List<WorkFolder.Entry> entries,string destination)
        {
            exporting=true;export.Enabled=remove.Enabled=false;status.Text="正在导出 "+entries.Count+" 个文件…";
            ThreadPool.QueueUserWorkItem(delegate
            {
                string outcome="已导出 "+entries.Count+" 个文件";
                bool succeeded=false;
                try{WorkFolder.Export(entries,destination);succeeded=true;}
                catch(IOException error){outcome="导出失败 · "+error.Message;}
                catch(UnauthorizedAccessException){outcome="导出失败 · 无法访问文件或保存位置";}
                try{BeginInvoke(new Action(delegate
                {
                    if(IsDisposed)return;
                    exporting=false;RefreshRows();status.Text=outcome;
                    if(succeeded&&onExported!=null)onExported();
                }));}
                catch(InvalidOperationException){}
            });
        }

        internal static void VerifyPackCue(string output,Action<bool,string> check)
        {
            string area=Path.Combine(output,"pack-cue-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(area);
            string sample=Path.Combine(area,"样品.txt"),zip=Path.Combine(area,"箱子.zip");
            File.WriteAllText(sample,"pack");
            int cues=0;
            using(var window=new WorkFolderWindow(new WorkFolder(area),null,()=>cues++))
            {
                window.Show();
                window.ExportTo(WorkFolder.Plan(new[]{sample}),zip);
                WaitForExport(window);
                check(cues==1&&File.Exists(zip)&&File.Exists(sample),"packing cues celebration only after ZIP export completes");
                window.ExportTo(WorkFolder.Plan(new[]{sample}),zip);
                WaitForExport(window);
                check(cues==1,"a failed ZIP export never cues celebration");
                window.Close();
            }
        }

        private static void WaitForExport(WorkFolderWindow window)
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            while(window.Exporting&&timer.Elapsed.TotalSeconds<4){Application.DoEvents();Thread.Sleep(15);}
        }
    }
}
