using System;
using System.IO;
using System.Media;

namespace NaiwaDesktop
{
    internal sealed class FeedAudio : IDisposable
    {
        private SoundPlayer player;
        private MemoryStream buffer;
        private readonly string folder;
        private byte[] clip;
        private string loaded;
        private int level;

        internal FeedAudio(string folder){this.folder=folder;}

        internal void Play(string name,int volume)
        {
            if(volume==0)return;
            string path=Path.Combine(folder,name);
            if(!File.Exists(path))return;
            if(loaded!=name||level!=volume)
            {
                Stop();
                clip=File.ReadAllBytes(path);
                for(int chunk=12;chunk+8<=clip.Length;)
                {
                    int length=BitConverter.ToInt32(clip,chunk+4);
                    if(length<0||length>clip.Length-chunk-8)break;
                    if(clip[chunk]==100&&clip[chunk+1]==97&&clip[chunk+2]==116&&clip[chunk+3]==97)
                    {
                        for(int i=chunk+8;i+1<chunk+8+length;i+=2)
                        {
                            short sample=BitConverter.ToInt16(clip,i);
                            int scaled=sample*volume/100;
                            clip[i]=(byte)scaled;
                            clip[i+1]=(byte)(scaled>>8);
                        }
                        break;
                    }
                    chunk+=8+length+(length&1);
                }
                buffer=new MemoryStream(clip,false);
                player=new SoundPlayer(buffer);
                player.Load();
                loaded=name;
                level=volume;
            }
            player.Play();
        }

        internal void Stop()
        {
            if(player!=null){player.Stop();player.Dispose();player=null;}
            if(buffer!=null){buffer.Dispose();buffer=null;}
            loaded=null;
        }

        public void Dispose(){Stop();}
    }
}
