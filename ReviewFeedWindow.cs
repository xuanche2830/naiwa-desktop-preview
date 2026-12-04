using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace NaiwaDesktop
{
    internal sealed class ReviewFeedWindow:Form
    {
        private readonly CheckedListBox files=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,HorizontalScrollbar=true};
        private readonly Button accept=new Button{AutoSize=true,DialogResult=DialogResult.OK};
        private readonly Label header=new Label{Dock=DockStyle.Top,Height=56,Padding=new Padding(8,8,0,0)};
        private readonly List<string> all;
        private readonly HashSet<string> folders;
        internal IEnumerable<string> SelectedPaths
        {
            get {foreach(object value in files.CheckedItems)yield return (string)value;}
        }

        internal ReviewFeedWindow(IEnumerable<string> paths)
        {
            Text="奶蛙 · 确认批量投喂";Size=new Size(750,390);MinimumSize=new Size(360,235);
            StartPosition=FormStartPosition.CenterScreen;TopMost=true;
            all=new List<string>(paths);
            folders=new HashSet<string>(all.FindAll(Directory.Exists),StringComparer.OrdinalIgnoreCase);
            foreach(string path in all)files.Items.Add(path,true);
            var cancel=new Button{Text="取消整批",AutoSize=true,DialogResult=DialogResult.Cancel};
            var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=42,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(5)};
            buttons.Controls.Add(cancel);buttons.Controls.Add(accept);
            Controls.Add(files);Controls.Add(header);Controls.Add(buttons);
            AcceptButton=accept;CancelButton=cancel;
            files.ItemCheck+=delegate(object sender,ItemCheckEventArgs e)
            {
                var selected=new HashSet<string>(SelectedPaths,StringComparer.OrdinalIgnoreCase);
                string changed=all[e.Index];
                if(e.NewValue==CheckState.Checked)selected.Add(changed);else selected.Remove(changed);
                UpdateReview(selected);
            };
            UpdateReview(new HashSet<string>(SelectedPaths,StringComparer.OrdinalIgnoreCase));
        }

        internal static bool HasFolderConflict(IEnumerable<string> all,ISet<string> folders,ISet<string> selected)
        {
            foreach(string excluded in all)
            {
                if(selected.Contains(excluded))continue;
                foreach(string folder in folders)
                    if(selected.Contains(folder)&&Feeder.ContainsPath(excluded,folder))return true;
            }
            return false;
        }

        private void UpdateReview(ISet<string> selected)
        {
            bool conflict=HasFolderConflict(all,folders,selected);
            header.Text=conflict?"要留下取消勾选的子文件，请也取消勾选它所在的文件夹。\n或者重新勾选子文件，一起投喂。":
                "取消勾选即可从本批移除。勾选的文件夹会连同里面的内容一起移动。";
            header.ForeColor=conflict?Color.Firebrick:SystemColors.ControlText;
            accept.Enabled=selected.Count>0&&!conflict;
            accept.Text="确认投喂 "+selected.Count+" 项";
        }
    }
}
