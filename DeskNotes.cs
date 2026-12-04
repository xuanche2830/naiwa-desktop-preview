using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace NaiwaDesktop
{
    internal sealed class DeskNote
    {
        public string Text {get;set;}
        public string File {get;set;}
        public long DueUtc {get;set;}
    }

    internal sealed class DeskNotes
    {
        private readonly string path;
        private readonly JavaScriptSerializer json=new JavaScriptSerializer();
        private readonly List<DeskNote> pending=new List<DeskNote>();
        internal DeskNotes(string folder)
        {
            path=Path.Combine(folder,"desk-notes.json");
            try
            {
                if(File.Exists(path))pending.AddRange(json.Deserialize<List<DeskNote>>(File.ReadAllText(path))??new List<DeskNote>());
            }
            catch(IOException){}
            catch(UnauthorizedAccessException){}
            catch(ArgumentException){}
            catch(InvalidOperationException){}
        }
        internal void Add(DeskNote note)
        {
            var next=new List<DeskNote>(pending){note};
            Store(next);pending.Add(note);
        }
        internal DeskNote Take(DateTime utc)
        {
            DeskNote due=null;
            foreach(DeskNote note in pending)
                if(note!=null&&note.DueUtc<=utc.Ticks&&(due==null||note.DueUtc<due.DueUtc))due=note;
            if(due==null)return null;
            var next=new List<DeskNote>(pending);next.Remove(due);
            Store(next);pending.Remove(due);return due;
        }
        private void Store(List<DeskNote> notes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(temporary,json.Serialize(notes));
                if(File.Exists(path))File.Replace(temporary,path,null);
                else File.Move(temporary,path);
            }
            finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
    }

    internal sealed class NoteEditor:Form
    {
        private readonly TextBox body=new TextBox{Dock=DockStyle.Top,MaxLength=160,AccessibleName="便签内容"};
        private readonly DateTimePicker time=new DateTimePicker{Dock=DockStyle.Top,Format=DateTimePickerFormat.Custom,
            CustomFormat="yyyy-MM-dd HH:mm",AccessibleName="提醒时间"};
        private readonly Label fileLabel=new Label{Dock=DockStyle.Top,AutoEllipsis=true,Height=26,Text="附件：无"};
        private string attachment;
        internal DeskNote Note{get;private set;}
        internal NoteEditor()
        {
            Text="奶蛙 · 新建提醒";ClientSize=new Size(430,177);StartPosition=FormStartPosition.CenterScreen;
            Font=new Font("Microsoft YaHei UI",9);Padding=new Padding(12);
            time.Value=DateTime.Now.AddMinutes(5);
            var actions=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=38};
            var file=new Button{Text="选附件",AutoSize=true};
            var clear=new Button{Text="清除附件",AutoSize=true};
            var save=new Button{Text="保存提醒",AutoSize=true};
            var cancel=new Button{Text="关闭",AutoSize=true,DialogResult=DialogResult.Cancel};
            actions.Controls.AddRange(new Control[]{file,clear,save,cancel});
            Controls.Add(fileLabel);Controls.Add(time);Controls.Add(body);Controls.Add(actions);
            AcceptButton=save;CancelButton=cancel;
            file.Click+=delegate
            {
                using(var picker=new OpenFileDialog())
                    if(picker.ShowDialog(this)==DialogResult.OK){attachment=picker.FileName;fileLabel.Text=attachment;}
            };
            clear.Click+=delegate{attachment=null;fileLabel.Text="附件：无";};
            save.Click+=delegate
            {
                DateTime due=new DateTime(time.Value.Year,time.Value.Month,time.Value.Day,time.Value.Hour,time.Value.Minute,0,DateTimeKind.Local);
                if(string.IsNullOrWhiteSpace(body.Text)||due<=DateTime.Now)
                {MessageBox.Show(this,"请输入便签内容，并选择将来的提醒时间。");return;}
                Note=new DeskNote{Text=body.Text.Trim(),File=attachment,DueUtc=due.ToUniversalTime().Ticks};
                DialogResult=DialogResult.OK;
            };
        }

        internal static Form ReadNote(DeskNote note)
        {
            var form=new Form{Text="奶蛙送来便签",StartPosition=FormStartPosition.CenterScreen,
                ClientSize=new Size(435,165),Font=new Font("Microsoft YaHei UI",10),ShowInTaskbar=false,Padding=new Padding(12)};
            form.Controls.Add(new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,Text=note.Text});
            if(!string.IsNullOrEmpty(note.File))
            {
                var open=new Button{Text="打开附件 · "+Path.GetFileName(note.File),Dock=DockStyle.Bottom,Height=34};
                open.Click+=delegate
                {
                    if(!File.Exists(note.File)){MessageBox.Show(form,"附件已移动或无法访问。");return;}
                    try{using(Process.Start(new ProcessStartInfo(note.File){UseShellExecute=true})){}}
                    catch(System.ComponentModel.Win32Exception){MessageBox.Show(form,"无法打开这个附件。");}
                };
                form.Controls.Add(open);
            }
            return form;
        }
    }
}
