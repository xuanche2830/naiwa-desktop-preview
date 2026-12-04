using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace NaiwaDesktop
{
    internal sealed class IndexedFile
    {
        internal readonly string Name,Path,Folder,Extension;
        internal readonly bool IsFolder;
        internal IndexedFile(FileSystemInfo item,bool folder)
        {
            Name=item.Name;Path=item.FullName;Folder=System.IO.Path.GetDirectoryName(Path);
            IsFolder=folder;Extension=folder?"":item.Extension.TrimStart('.');
        }
    }

    internal sealed class FileSearchIndex
    {
        internal readonly List<IndexedFile> Entries=new List<IndexedFile>();
        internal int Unavailable;
        internal int SkippedLinks;

        internal static FileSearchIndex Build(IEnumerable<string> roots,CancellationToken cancelled)
        {
            var index=new FileSearchIndex();
            var visited=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var folders=new Stack<string>();
            foreach(string root in roots)folders.Push(root);
            while(folders.Count>0&&!cancelled.IsCancellationRequested)
            {
                string folder=folders.Pop();
                if(!visited.Add(folder))continue;
                try
                {
                    foreach(FileSystemInfo item in new DirectoryInfo(folder).EnumerateFileSystemInfos())
                    {
                        if(cancelled.IsCancellationRequested)return index;
                        FileAttributes attributes=item.Attributes;
                        if((int)attributes==-1)continue; // Item disappeared during enumeration.
                        bool directory=(attributes&FileAttributes.Directory)!=0;
                        if(seen.Add(item.FullName))index.Entries.Add(new IndexedFile(item,directory));
                        if(!directory)continue;
                        if((attributes&FileAttributes.ReparsePoint)!=0){index.SkippedLinks++;continue;}
                        folders.Push(item.FullName);
                    }
                }
                catch(IOException){index.Unavailable++;}
                catch(UnauthorizedAccessException){index.Unavailable++;}
                catch(System.Security.SecurityException){index.Unavailable++;}
            }
            if(!cancelled.IsCancellationRequested)
                index.Entries.Sort(delegate(IndexedFile a,IndexedFile b)
                {
                    int byName=StringComparer.OrdinalIgnoreCase.Compare(a.Name,b.Name);
                    return byName!=0?byName:StringComparer.OrdinalIgnoreCase.Compare(a.Path,b.Path);
                });
            return index;
        }

        internal List<IndexedFile> Find(string query,FileSearchKind kind,CancellationToken cancelled)
        {
            var terms=new List<string>();
            var extensions=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(Match match in Regex.Matches(query.Trim(),"\"([^\"]+)\"|[^\\s\"]+"))
            {
                string token=match.Groups[1].Success?match.Groups[1].Value:match.Value;
                if(token.StartsWith("ext:",StringComparison.OrdinalIgnoreCase)&&token.Length>4)
                {
                    foreach(string ext in token.Substring(4).Split(','))
                    {
                        string cleaned=ext.TrimStart('.');
                        if(cleaned.Length>0)extensions.Add(cleaned);
                    }
                }
                else terms.Add(token);
            }
            var matches=new List<IndexedFile>();
            foreach(IndexedFile item in Entries)
            {
                if(cancelled.IsCancellationRequested)return matches;
                if((kind==FileSearchKind.Files&&item.IsFolder)||(kind==FileSearchKind.Folders&&!item.IsFolder))continue;
                if(extensions.Count>0&&(item.IsFolder||!extensions.Contains(item.Extension)))continue;
                bool match=true;
                foreach(string term in terms)
                {
                    if(item.Name.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)continue;
                    match=false;break;
                }
                if(match)matches.Add(item);
            }
            return matches;
        }
    }

    internal enum FileSearchKind { All,Files,Folders }

    internal sealed class FileSearchLocations
    {
        private readonly string path;
        internal FileSearchLocations(string settingsFolder){path=Path.Combine(settingsFolder,"search-folders.txt");}
        [DllImport("shell32.dll")]
        private static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr token,out IntPtr path);

        internal static List<string> Defaults()
        {
            string downloads=null;
            Guid id=new Guid("374DE290-123F-4565-9164-39C4925E467B");
            IntPtr result;
            if(SHGetKnownFolderPath(ref id,0,IntPtr.Zero,out result)==0&&result!=IntPtr.Zero)
            {
                try{downloads=Marshal.PtrToStringUni(result);}
                finally{Marshal.FreeCoTaskMem(result);}
            }
            return Normalize(new[]{
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                downloads??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            });
        }

        internal static List<string> Normalize(IEnumerable<string> roots)
        {
            var normalized=new List<string>();
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string root in roots)
            {
                if(string.IsNullOrWhiteSpace(root))continue;
                try
                {
                    string full=Path.GetFullPath(root);
                    if(full.Length>Path.GetPathRoot(full).Length)full=full.TrimEnd(Path.DirectorySeparatorChar);
                    if(seen.Add(full))normalized.Add(full);
                }
                catch(ArgumentException){}
                catch(NotSupportedException){}
                catch(PathTooLongException){}
            }
            return normalized;
        }

        internal List<string> Load()
        {
            try {if(File.Exists(path))return Normalize(File.ReadAllLines(path,Encoding.UTF8));}
            catch(IOException){}
            catch(UnauthorizedAccessException){}
            return Defaults();
        }

        internal bool Save(IEnumerable<string> roots)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllLines(path,roots,Encoding.UTF8);return true;
            }
            catch(IOException){return false;}
            catch(UnauthorizedAccessException){return false;}
        }
    }

    internal sealed class QuickFileSearch:Form
    {
        private readonly FileSearchLocations settings;
        private readonly TextBox query=new TextBox{Dock=DockStyle.Fill,AccessibleName="文件名搜索"};
        private readonly ComboBox kind=new ComboBox{Width=95,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="结果类型"};
        private readonly ListView results=new ListView{Dock=DockStyle.Fill,View=View.Details,VirtualMode=true,FullRowSelect=true,MultiSelect=true,HideSelection=false};
        private readonly Label indexStatus=new Label{AutoSize=true,Padding=new Padding(6,5,0,0)};
        private readonly Label resultStatus=new Label{AutoSize=true,Padding=new Padding(6,5,0,0)};
        private readonly Button open=new Button{Text="打开",AutoSize=true,Enabled=false};
        private readonly Button locate=new Button{Text="定位所在位置",AutoSize=true,Enabled=false};
        private readonly Button copy=new Button{Text="复制完整路径",AutoSize=true,Enabled=false};
        private readonly Button peek=new Button{Text="预览",AutoSize=true,Enabled=false};
        private readonly Panel previewPane=new Panel{Dock=DockStyle.Right,Width=295,Padding=new Padding(9,0,0,0),Visible=false};
        private readonly Label peekName=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
        private readonly Label peekNote=new Label{Dock=DockStyle.Bottom,Height=45,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
        private readonly PictureBox peekImage=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,Visible=false};
        private readonly TextBox peekText=new TextBox{Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Visible=false};
        private readonly Action<bool> previewBox;
        private readonly Action noMatches;
        private string lastMiss;
        private string previewPath;
        private int previewRequest;
        private FilePreview previewContent;
        private readonly Button addToFolder=new Button{Text="加入工作夹",AutoSize=true,Enabled=false};
        private readonly WorkFolder workFolder;
        private readonly Action<int> previewSelection;
        private readonly Action onAdded;
        private bool active;
        private readonly System.Windows.Forms.Timer pause=new System.Windows.Forms.Timer{Interval=105};
        private List<string> roots;
        private FileSearchIndex index;
        private List<IndexedFile> rows=new List<IndexedFile>();
        private CancellationTokenSource scan,filter;
        private bool closed;
        internal int MatchCount{get{return rows.Count;}}
        internal bool HasIndex{get{return index!=null;}}

        internal QuickFileSearch(FileSearchLocations settings,WorkFolder workFolder=null,
            Action<int> previewSelection=null,Action openWorkFolder=null,Action onAdded=null,Action<bool> previewBox=null,
            Action noMatches=null)
        {
            this.settings=settings;roots=settings.Load();
            this.workFolder=workFolder;this.previewSelection=previewSelection;this.onAdded=onAdded;
            this.previewBox=previewBox;
            this.noMatches=noMatches;
            Text="奶蛙 · 快速找文件";Size=new Size(940,520);MinimumSize=new Size(720,330);
            StartPosition=FormStartPosition.CenterScreen;
            Font=new Font("Microsoft YaHei UI",9f);
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(12)};
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,27));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
            var searchBar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4};
            searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            for(int i=1;i<4;i++)searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            kind.Items.AddRange(new object[]{"全部","仅文件","仅文件夹"});kind.SelectedIndex=0;
            var refresh=new Button{Text="刷新索引",AutoSize=true};
            var manage=new Button{Text="搜索目录",AutoSize=true};
            searchBar.Controls.Add(query,0,0);searchBar.Controls.Add(kind,1,0);
            searchBar.Controls.Add(refresh,2,0);searchBar.Controls.Add(manage,3,0);
            results.Columns.Add("名称",260);results.Columns.Add("所在文件夹",465);results.Columns.Add("类型",115);
            results.RetrieveVirtualItem+=delegate(object sender,RetrieveVirtualItemEventArgs e)
            {
                if(e.ItemIndex>=rows.Count){e.Item=new ListViewItem("");return;}
                IndexedFile item=rows[e.ItemIndex];
                e.Item=new ListViewItem(new[]{item.Name,item.Folder,item.IsFolder?"文件夹":item.Extension});
            };
            results.SelectedIndexChanged+=delegate{SelectionChanged();};
            results.VirtualItemsSelectionRangeChanged+=delegate{SelectionChanged();};
            results.DoubleClick+=delegate{OpenSelected(false);};
            var actions=new FlowLayoutPanel{Dock=DockStyle.Fill};
            actions.Controls.AddRange(new Control[]{open,peek,locate,copy});
            if(workFolder!=null)
            {
                var viewFolder=new Button{Text="打开工作夹",AutoSize=true};
                viewFolder.Click+=delegate{openWorkFolder();};
                actions.Controls.AddRange(new Control[]{addToFolder,viewFolder});
                addToFolder.Click+=delegate{AddToWorkFolder();};
            }
            actions.Controls.Add(resultStatus);
            layout.Controls.Add(searchBar,0,0);
            layout.Controls.Add(new Label{Text="按名称搜索 · 如 简历 ext:pdf　|　选中图片或文本，按空格预览",
                AutoSize=true,Padding=new Padding(6,3,0,0),ForeColor=SystemColors.GrayText},0,1);
            var resultPane=new Panel{Dock=DockStyle.Fill};
            resultPane.Controls.Add(results);
            resultPane.Controls.Add(previewPane);
            var peekHeader=new Panel{Dock=DockStyle.Top,Height=30};
            var closePeek=new Button{Dock=DockStyle.Right,Width=34,Text="×",AccessibleName="关闭预览"};
            closePeek.Click+=delegate{ClosePreview();results.Focus();};
            peekHeader.Controls.Add(peekName);peekHeader.Controls.Add(closePeek);
            previewPane.Controls.Add(peekImage);previewPane.Controls.Add(peekText);
            previewPane.Controls.Add(peekNote);previewPane.Controls.Add(peekHeader);
            layout.Controls.Add(resultPane,0,2);layout.Controls.Add(actions,0,3);layout.Controls.Add(indexStatus,0,4);
            Controls.Add(layout);
            pause.Tick+=delegate{pause.Stop();ApplyQuery();};
            query.TextChanged+=delegate{ScheduleQuery();};
            kind.SelectedIndexChanged+=delegate{ScheduleQuery();};
            refresh.Click+=delegate{Rebuild();};manage.Click+=delegate{ManageLocations();};
            open.Click+=delegate{OpenSelected(false);};locate.Click+=delegate{OpenSelected(true);};
            copy.Click+=delegate{CopySelected();};
            peek.Click+=delegate{TogglePreview();results.Focus();};
            Shown+=delegate{Rebuild();FocusQuery();};
            Activated+=delegate{active=true;SelectionChanged();if(previewPath!=null&&previewBox!=null)previewBox(true);};
            Deactivate+=delegate
            {
                active=false;
                if(previewBox!=null)previewBox(false);
                if(previewSelection!=null)previewSelection(0);
            };
        }

        internal void FocusQuery(){query.Focus();query.SelectAll();}

        private void Rebuild()
        {
            pause.Stop();
            if(scan!=null)scan.Cancel();
            if(filter!=null)filter.Cancel();
            scan=new CancellationTokenSource();
            CancellationToken token=scan.Token;
            string[] selected=roots.ToArray();
            index=null;UpdateRows(new List<IndexedFile>());
            indexStatus.Text=selected.Length==0?"请先添加搜索目录。":"正在扫描 "+selected.Length+" 个搜索目录…";
            ThreadPool.QueueUserWorkItem(delegate
            {
                FileSearchIndex completed=FileSearchIndex.Build(selected,token);
                if(token.IsCancellationRequested)return;
                Post(delegate
                {
                    if(token.IsCancellationRequested)return;
                    index=completed;
                    indexStatus.Text="在 "+selected.Length+" 个目录中索引了 "+completed.Entries.Count.ToString("N0")+
                        " 项 · "+DateTime.Now.ToString("HH:mm:ss")+
                        (completed.Unavailable>0?" · "+completed.Unavailable+" 个位置无法访问":"")+
                        (completed.SkippedLinks>0?" · 跳过 "+completed.SkippedLinks+" 个链接或同步子目录":"");
                    ApplyQuery();
                });
            });
        }

        private void ScheduleQuery()
        {
            // Do not let an older asynchronous search overwrite a newer query while typing.
            if(filter!=null)filter.Cancel();
            pause.Stop();pause.Start();
        }

        private void ApplyQuery()
        {
            if(index==null)return;
            if(filter!=null)filter.Cancel();
            filter=new CancellationTokenSource();
            CancellationToken token=filter.Token;
            FileSearchIndex snapshot=index;
            string text=query.Text;
            var category=(FileSearchKind)kind.SelectedIndex;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<IndexedFile> matches=snapshot.Find(text,category,token);
                if(!token.IsCancellationRequested)Post(delegate
                {
                    if(token.IsCancellationRequested)return;
                    UpdateRows(matches);
                    string key=category+"/"+text.Trim().ToUpperInvariant();
                    if(matches.Count==0&&active&&!string.IsNullOrWhiteSpace(text)&&key!=lastMiss)
                    {
                        lastMiss=key;
                        if(noMatches!=null)noMatches();
                    }
                    else if(matches.Count>0||string.IsNullOrWhiteSpace(text))lastMiss=null;
                });
            });
        }

        private void Post(Action update)
        {
            try{BeginInvoke(new Action(delegate{if(!closed)update();}));}
            catch(InvalidOperationException){}
        }

        private void UpdateRows(List<IndexedFile> updated)
        {
            results.SelectedIndices.Clear();rows=updated;results.VirtualListSize=rows.Count;
            results.Invalidate();SelectionChanged();
        }

        private IndexedFile Selected()
        {
            if(results.SelectedIndices.Count!=1)return null;
            int index=results.SelectedIndices[0];
            return index>=0&&index<rows.Count?rows[index]:null;
        }

        private List<string> SelectedFiles()
        {
            var files=new List<string>();
            foreach(int index in results.SelectedIndices)
                if(index>=0&&index<rows.Count&&!rows[index].IsFolder)files.Add(rows[index].Path);
            return files;
        }

        private void SelectionChanged()
        {
            if(closed||!results.IsHandleCreated)return;
            IndexedFile item=Selected();
            open.Enabled=locate.Enabled=copy.Enabled=item!=null;
            peek.Enabled=item!=null&&!item.IsFolder&&FilePreview.Supports(item.Path);
            if(previewPath!=null&&(item==null||item.Path!=previewPath))ClosePreview();
            int contents=SelectedFiles().Count;
            addToFolder.Enabled=contents>0;
            resultStatus.Text=rows.Count.ToString("N0")+" 项"+(contents>0?" · 已选 "+contents+" 个文件":"");
            if(active&&previewSelection!=null)previewSelection(contents);
        }

        private async void TogglePreview()
        {
            IndexedFile item=Selected();
            if(item==null||item.IsFolder){resultStatus.Text="请选择一个图片或文本文件。";return;}
            if(previewPath==item.Path){ClosePreview();return;}
            if(!FilePreview.Supports(item.Path)){resultStatus.Text="此格式可按 Enter 打开。";return;}
            ClosePreview();
            int request=++previewRequest;
            string path=item.Path;
            previewPath=path;
            peekName.Text=item.Name;peekNote.Text="正在读取…";
            previewPane.Show();
            if(previewBox!=null)previewBox(true);
            FilePreview content=await System.Threading.Tasks.Task.Run(()=>FilePreview.Read(path));
            if(closed||request!=previewRequest){content.Dispose();return;}
            previewContent=content;
            peekImage.Image=content.Image;peekImage.Visible=content.Image!=null;
            peekText.Text=content.Text??"";peekText.Visible=content.Text!=null;
            peekNote.Text=content.Note;
        }

        private void ClosePreview()
        {
            if(previewPath==null)return;
            previewRequest++;previewPath=null;
            peekImage.Image=null;peekImage.Visible=false;peekText.Visible=false;peekText.Clear();
            if(previewContent!=null){previewContent.Dispose();previewContent=null;}
            previewPane.Hide();
            if(previewBox!=null)previewBox(false);
        }

        private void AddToWorkFolder()
        {
            List<string> files=SelectedFiles();
            if(files.Count==0)return;
            try
            {
                int unavailable=files.RemoveAll(path=>!File.Exists(path));
                int count=workFolder.Add(files);
                if(count>0)
                {
                    results.SelectedIndices.Clear();SelectionChanged();
                    if(onAdded!=null)onAdded();
                }
                resultStatus.Text=(count>0?"已加入 "+count+" 个":files.Count>0?"所选文件已在工作夹中":"没有可加入的文件")+
                    (unavailable>0?" · "+unavailable+" 个无法访问":"");
            }
            catch(IOException){resultStatus.Text="无法保存工作夹。";}
            catch(UnauthorizedAccessException){resultStatus.Text="无法保存工作夹。";}
        }

        private void ManageLocations()
        {
            using(var dialog=new FileSearchScope(roots))
            {
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                roots=FileSearchLocations.Normalize(dialog.Paths);
                if(!settings.Save(roots))MessageBox.Show(this,"搜索目录仅对本次运行有效。","无法保存搜索目录");
                Rebuild();
            }
        }

        private void OpenSelected(bool selectFile)
        {
            IndexedFile item=Selected();
            if(item==null)return;
            if(!File.Exists(item.Path)&&!Directory.Exists(item.Path))
            {resultStatus.Text="这个项目已移动或无法访问。可按 F5 刷新。";return;}
            try
            {
                ProcessStartInfo command=selectFile?
                    new ProcessStartInfo("explorer.exe","/select,\""+item.Path+"\""):
                    new ProcessStartInfo(item.Path);
                command.UseShellExecute=true;
                using(Process.Start(command)){}
            }
            catch(System.ComponentModel.Win32Exception){resultStatus.Text="无法打开此项目。";}
            catch(InvalidOperationException){resultStatus.Text="无法打开此项目。";}
        }

        private void CopySelected()
        {
            IndexedFile item=Selected();
            if(item==null)return;
            try{Clipboard.SetText(item.Path);resultStatus.Text="已复制完整路径";}
            catch(ExternalException){resultStatus.Text="剪贴板忙，请稍后重试。";}
        }

        internal static void Verify(string output,Action<bool,string> check)
        {
            string area=Path.Combine(output,"search-"+Guid.NewGuid().ToString("N"));
            string documents=Path.Combine(area,"材料");
            string inner=Path.Combine(documents,"项目组");
            Directory.CreateDirectory(inner);
            string pdf=Path.Combine(inner,"物流 简历.PDF");
            File.WriteAllText(pdf,"test");
            File.WriteAllText(Path.Combine(documents,"物流简历.docx"),"test");
            File.WriteAllText(Path.Combine(documents,"报名表.xlsx"),"test");
            var roots=new[]{documents,inner,Path.Combine(area,"不存在")};
            FileSearchIndex fixture=FileSearchIndex.Build(roots,CancellationToken.None);
            check(fixture.Entries.Count==4&&fixture.Unavailable==1,"search indexes subfolders and handles overlapping or missing locations");
            List<IndexedFile> hits=fixture.Find("物流 ext:pdf",FileSearchKind.All,CancellationToken.None);
            check(hits.Count==1&&hits[0].Path==pdf,"Chinese partial filename and case-insensitive extension match");
            check(fixture.Find("ext:.pdf,docx",FileSearchKind.Files,CancellationToken.None).Count==2,
                "search supports multiple extensions");
            check(fixture.Find("项目",FileSearchKind.Folders,CancellationToken.None).Count==1,
                "search can filter for folders only");
            check(fixture.Find("\"物流 简历\"",FileSearchKind.All,CancellationToken.None).Count==1,
                "quoted phrase keeps the space in a filename");
            var locations=new FileSearchLocations(area);
            check(locations.Save(new[]{documents})&&locations.Load().Count==1&&locations.Load()[0]==documents,
                "selected search scope survives reopening");
            var workFolder=new WorkFolder(area);
            int selectedForPreview=0;
            bool lid=false;
            int misses=0;
            using(var window=new QuickFileSearch(locations,workFolder,count=>selectedForPreview=count,delegate{},null,open=>lid=open,()=>misses++))
            {
                window.Show();
                WaitFor(delegate{return window.index!=null&&window.rows.Count==4;});
                check(window.index!=null&&window.rows.Count==4,"search window renders an asynchronously built index");
                window.active=true;
                for(int i=0;i<window.rows.Count;i++)window.results.SelectedIndices.Add(i);
                window.SelectionChanged();
                check(selectedForPreview==3&&window.addToFolder.Enabled&&!window.open.Enabled,
                    "multi-select previews three files, excludes folders, and keeps single-file actions disabled");
                window.addToFolder.PerformClick();
                check(selectedForPreview==0&&workFolder.Load().Count==3&&window.results.SelectedIndices.Count==0,
                    "collecting selected results populates the work folder and releases held boxes");
                window.query.Text="ext:pdf";
                window.ApplyQuery();
                window.query.Text="报名";
                window.ApplyQuery();
                WaitFor(delegate{return window.rows.Count==1&&window.rows[0].Name=="报名表.xlsx";});
                check(window.results.VirtualListSize==1&&window.rows[0].Name=="报名表.xlsx",
                    "rapid typing leaves results for the newest query only");
                window.results.SelectedIndices.Add(0);
                check(window.Selected()!=null&&window.Selected().Path==Path.Combine(documents,"报名表.xlsx"),
                    "selected search result exposes the actual path for actions");
                string newPath=Path.Combine(inner,"更新 报名.docx");
                File.WriteAllText(newPath,"test");
                window.Rebuild();
                WaitFor(delegate{return window.rows.Count==2;});
                check(window.rows.Count==2&&File.Exists(pdf),"refresh discovers new matches and preserves source files");
                string note=Path.Combine(inner,"预览.txt"),picture=Path.Combine(inner,"预览.png");
                File.WriteAllText(note,"中文内容\n第二行",Encoding.UTF8);
                using(var image=new Bitmap(42,28))image.Save(picture,System.Drawing.Imaging.ImageFormat.Png);
                window.query.Text="预览";window.Rebuild();
                WaitFor(delegate{return window.rows.Count==2&&window.rows.Exists(item=>item.Path==note);});
                int noteRow=window.rows.FindIndex(item=>item.Path==note);
                int pictureRow=window.rows.FindIndex(item=>item.Path==picture);
                window.Activate();
                window.results.SelectedIndices.Add(noteRow);window.results.Focus();Application.DoEvents();
                Message key=Message.Create(window.results.Handle,0x100,new IntPtr((int)Keys.Space),IntPtr.Zero);
                window.ProcessCmdKey(ref key,Keys.Space);
                WaitFor(delegate{return window.previewContent!=null;});
                check(window.previewPath==note&&lid&&window.peekText.Text=="中文内容\r\n第二行"&&window.peekText.Visible,
                    "Space opens the read-only Chinese text preview and cues the box lid");
                window.ProcessCmdKey(ref key,Keys.Escape);
                check(window.previewPath==null&&!lid&&window.Selected().Path==note,
                    "Escape closes the box and retains the file selection");
                window.results.SelectedIndices.Clear();window.results.SelectedIndices.Add(pictureRow);
                window.SelectionChanged();
                check(window.Selected()!=null&&window.Selected().Path==picture&&window.peek.Enabled,
                    "selecting a supported image enables the preview button");
                window.peek.PerformClick();
                WaitFor(delegate{return window.previewContent!=null;});
                check(lid&&window.peekImage.Image!=null&&window.peekImage.Image.Size==new Size(42,28),
                    "the preview button renders an image in the same search window ("+window.peekNote.Text+", "+lid+
                    ", "+(window.previewPath==picture)+", "+window.peek.Visible+")");
                window.results.SelectedIndices.Clear();
                check(!lid&&!window.previewPane.Visible&&window.peekImage.Image==null,
                    "clearing selection releases the preview image and closes the lid");
                using(var missing=FilePreview.Read(Path.Combine(inner,"失效.txt")))
                    check(missing.Note.Contains("移动")&&missing.Text==null,"a recently removed file shows a preview message");
                string longNote=Path.Combine(inner,"长文本.txt");
                File.WriteAllText(longNote,new string('测',60000),Encoding.UTF8);
                using(var snippet=FilePreview.Read(longNote))
                    check(snippet.Text.Length==32768&&snippet.Text[32767]=='测'&&snippet.Note.Length>0,
                        "large UTF-8 text keeps its encoding at the sample boundary and is capped");
                int previousMisses=misses;
                window.active=true;window.query.Text="无此文件 - "+Guid.NewGuid().ToString("N");
                string missKey=(FileSearchKind)window.kind.SelectedIndex+"/"+window.query.Text.ToUpperInvariant();
                WaitFor(delegate{return window.lastMiss==missKey;});
                check(misses==previousMisses+1&&window.rows.Count==0&&window.lastMiss==missKey,
                    "a completed nonblank search misses once");
                window.Rebuild();
                WaitFor(delegate{return window.HasIndex;});
                WaitFor(delegate{return window.lastMiss!=null;});
                check(misses==previousMisses+1,"refresh does not repeat the same no-results reaction");
                window.Close();
            }
        }

        private static void WaitFor(Func<bool> condition)
        {
            Stopwatch started=Stopwatch.StartNew();
            while(!condition()&&started.Elapsed.TotalSeconds<5)
            {Application.DoEvents();Thread.Sleep(15);}
            Application.DoEvents();
        }

        protected override bool ProcessCmdKey(ref Message message,Keys key)
        {
            if(key==Keys.Escape)
            {
                if(previewPath!=null){ClosePreview();results.Focus();return true;}
                if(results.SelectedIndices.Count>0){results.SelectedIndices.Clear();SelectionChanged();}
                else Close();
                return true;
            }
            if(key==Keys.F5){Rebuild();return true;}
            if(key==(Keys.Control|Keys.L)){FocusQuery();return true;}
            if(key==Keys.Down&&query.Focused&&rows.Count>0)
            {
                results.Focus();results.SelectedIndices.Add(0);results.EnsureVisible(0);return true;
            }
            if(results.Focused&&key==Keys.Enter){OpenSelected(false);return true;}
            if(key==Keys.Space&&(results.Focused||message.HWnd==results.Handle)){TogglePreview();return true;}
            if(results.Focused&&key==(Keys.Control|Keys.C)){CopySelected();return true;}
            return base.ProcessCmdKey(ref message,key);
        }

        protected override void Dispose(bool disposing)
        {
            if(disposing&&!closed)
            {
                closed=true;
                ClosePreview();
                if(previewSelection!=null)previewSelection(0);
                pause.Dispose();
                if(scan!=null)scan.Cancel();
                if(filter!=null)filter.Cancel();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class FileSearchScope:Form
    {
        private readonly ListBox paths=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true};
        internal IEnumerable<string> Paths { get{foreach(object path in paths.Items)yield return (string)path;} }
        internal FileSearchScope(IEnumerable<string> current)
        {
            Text="搜索目录";Size=new Size(620,300);MinimumSize=new Size(400,220);
            StartPosition=FormStartPosition.CenterParent;
            foreach(string path in current)paths.Items.Add(path);
            var actions=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=36};
            var add=new Button{Text="添加文件夹",AutoSize=true};
            var remove=new Button{Text="移除选中目录",AutoSize=true};
            var defaults=new Button{Text="恢复默认",AutoSize=true};
            var save=new Button{Text="应用",DialogResult=DialogResult.OK,AutoSize=true};
            var cancel=new Button{Text="取消",DialogResult=DialogResult.Cancel,AutoSize=true};
            actions.Controls.AddRange(new Control[]{add,remove,defaults,save,cancel});
            Controls.Add(paths);Controls.Add(actions);AcceptButton=save;CancelButton=cancel;
            remove.Click+=delegate{if(paths.SelectedIndex>=0)paths.Items.RemoveAt(paths.SelectedIndex);};
            defaults.Click+=delegate{paths.Items.Clear();foreach(string path in FileSearchLocations.Defaults())paths.Items.Add(path);};
            add.Click+=delegate
            {
                using(var picker=new FolderBrowserDialog{Description="选择要索引的文件夹",ShowNewFolderButton=false})
                {
                    if(picker.ShowDialog(this)!=DialogResult.OK)return;
                    var expanded=new List<string>(Paths){picker.SelectedPath};
                    paths.Items.Clear();
                    foreach(string path in FileSearchLocations.Normalize(expanded))paths.Items.Add(path);
                }
            };
        }
    }
}
