using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;

namespace NaiwaDesktop
{
    internal sealed class FilePreview:IDisposable
    {
        private const int TextLimit=32768;
        private const long ImageLimit=16000000;
        private static readonly string[] images={".png",".jpg",".jpeg",".bmp",".gif"};
        private static readonly string[] texts={".txt",".md",".csv",".tsv",".log",".ini",".json",".xml",".yaml",".yml"};
        internal readonly Bitmap Image;
        internal readonly string Text;
        internal readonly string Note;

        private FilePreview(Bitmap image,string text,string note){Image=image;Text=text;Note=note;}

        internal static bool Supports(string path)
        {
            string ext=Path.GetExtension(path).ToLowerInvariant();
            return Array.IndexOf(images,ext)>=0||Array.IndexOf(texts,ext)>=0;
        }

        internal static FilePreview Read(string path)
        {
            string ext=Path.GetExtension(path).ToLowerInvariant();
            try
            {
                using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                {
                    if(Array.IndexOf(images,ext)>=0)
                    {
                        if(stream.Length>ImageLimit)return Message("这张图片超过预览大小。可按 Enter 打开原文件。");
                        return ReadImage(stream);
                    }
                    return ReadText(stream);
                }
            }
            catch(FileNotFoundException){return Message("文件已移动或删除。");}
            catch(DirectoryNotFoundException){return Message("文件所在目录已移动或删除。");}
            catch(UnauthorizedAccessException){return Message("无法访问此文件。");}
            catch(IOException){return Message("无法读取此文件。");}
            catch(ArgumentException){return Message("文件内容无法预览。可按 Enter 打开原文件。");}
            catch(OutOfMemoryException){return Message("图片损坏或过大。可按 Enter 打开原文件。");}
            catch(System.Runtime.InteropServices.ExternalException){return Message("图片无法预览。可按 Enter 打开原文件。");}
        }

        private static FilePreview Message(string message){return new FilePreview(null,null,message);}

        private static FilePreview ReadImage(Stream stream)
        {
            using(Image source=System.Drawing.Image.FromStream(stream,false,true))
            {
                if((long)source.Width*source.Height>24000000)
                    return Message("图片像素过多。可按 Enter 打开原文件。");
                double scale=Math.Min(1,1200d/Math.Max(source.Width,source.Height));
                var bitmap=new Bitmap(Math.Max(1,(int)(source.Width*scale)),Math.Max(1,(int)(source.Height*scale)),
                    System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                try
                {
                    using(Graphics g=Graphics.FromImage(bitmap))
                    {
                        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        g.DrawImage(source,new Rectangle(Point.Empty,bitmap.Size));
                    }
                    return new FilePreview(bitmap,null,source.Width+" × "+source.Height);
                }
                catch{bitmap.Dispose();throw;}
            }
        }

        private static FilePreview ReadText(Stream stream)
        {
            var sample=new byte[TextLimit*4+4];
            int length=0,read;
            while(length<sample.Length&&(read=stream.Read(sample,length,sample.Length-length))>0)length+=read;
            Encoding encoding=new UTF8Encoding(false,true);
            if(length>=2&&sample[0]==255&&sample[1]==254)encoding=Encoding.Unicode;
            else if(length>=2&&sample[0]==254&&sample[1]==255)encoding=Encoding.BigEndianUnicode;
            string text;
            bool complete=length<sample.Length||stream.Position>=stream.Length;
            try{text=Decode(encoding,sample,length,complete);}
            catch(DecoderFallbackException)
            {
                text=Decode(Encoding.GetEncoding("GB18030"),sample,length,complete);
            }
            text=text.TrimStart('\uFEFF');
            if(text.IndexOf('\0')>=0)return Message("文件包含二进制数据，无法作为文本预览。");
            bool trimmed=text.Length>TextLimit||!complete;
            if(text.Length>TextLimit)text=text.Substring(0,char.IsHighSurrogate(text[TextLimit-1])?TextLimit-1:TextLimit);
            text=text.Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\r\n");
            return new FilePreview(null,text,trimmed?"仅显示前 32,768 个字符。":text.Length==0?"空文件":"");
        }

        private static string Decode(Encoding encoding,byte[] bytes,int length,bool complete)
        {
            var chars=new char[encoding.GetMaxCharCount(length)];
            int count=encoding.GetDecoder().GetChars(bytes,0,length,chars,0,complete);
            return new string(chars,0,count);
        }

        public void Dispose(){if(Image!=null)Image.Dispose();}
    }
}
