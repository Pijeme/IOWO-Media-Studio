using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace Iowo {
    internal sealed class MediaScan {
        public object[] Items; public int Skipped; public int Examined;
    }
    internal static class MediaCatalog {
        public static string Hash(string value){using(var sha=SHA256.Create())return Hex(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value)));}
        private static string Hex(byte[] bytes){return BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();}
        public static MediaScan Scan(string folder,string destination,Action<int,int> progress=null,CancellationToken cancellation=default(CancellationToken)){
            folder=Path.GetFullPath(folder);if(!Directory.Exists(folder))throw new DirectoryNotFoundException("That folder is no longer available.");Directory.CreateDirectory(destination);
            var pending=new Stack<string>();pending.Push(folder);var items=new Dictionary<string,object>();int skipped=0,examined=0;DateTime last=DateTime.MinValue;
            while(pending.Count>0){cancellation.ThrowIfCancellationRequested();string current=pending.Pop();string[] files,children;try{files=Directory.GetFiles(current);children=Directory.GetDirectories(current);}catch(UnauthorizedAccessException){skipped++;continue;}catch(IOException){skipped++;continue;}
                foreach(string child in children)try{if((File.GetAttributes(child)&FileAttributes.ReparsePoint)==0&&!String.Equals(Path.GetFullPath(child),Path.GetFullPath(destination),StringComparison.OrdinalIgnoreCase))pending.Push(child);}catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}
                foreach(string file in files){cancellation.ThrowIfCancellationRequested();string ext=Path.GetExtension(file).ToLowerInvariant();if(!new[]{".png",".jpg",".jpeg",".webp",".mp4",".webm"}.Contains(ext))continue;examined++;
                    try{var info=new FileInfo(file);if(info.Length==0||info.Length>512L*1024*1024){skipped++;continue;}string hash;using(var sha=SHA256.Create())using(var source=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){var buffer=new byte[1024*1024];int n;while((n=source.Read(buffer,0,buffer.Length))>0){cancellation.ThrowIfCancellationRequested();sha.TransformBlock(buffer,0,n,null,0);if(progress!=null&&(DateTime.UtcNow-last).TotalMilliseconds>200){last=DateTime.UtcNow;progress(examined,items.Count);}}sha.TransformFinalBlock(new byte[0],0,0);hash=Hex(sha.Hash);}
                        string filename=hash+ext,target=Path.Combine(destination,filename);if(!File.Exists(target)){string stage=target+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var source=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))using(var output=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){var buffer=new byte[1024*1024];int n;while((n=source.Read(buffer,0,buffer.Length))>0){cancellation.ThrowIfCancellationRequested();output.Write(buffer,0,n);}}if(!File.Exists(target))File.Move(stage,target);}finally{if(File.Exists(stage))File.Delete(stage);}}
                        bool video=ext==".mp4"||ext==".webm";string thumb=Path.Combine(destination,"thumb-"+hash+".jpg");if(!video&&!File.Exists(thumb))try{using(var image=Image.FromFile(target)){if((long)image.Width*image.Height<=40000000)using(var bitmap=new Bitmap(256,144)){using(var g=Graphics.FromImage(bitmap)){g.Clear(Color.FromArgb(20,27,37));double scale=Math.Min(256.0/image.Width,144.0/image.Height);int w=(int)(image.Width*scale),h=(int)(image.Height*scale);g.DrawImage(image,(256-w)/2,(144-h)/2,w,h);}bitmap.Save(thumb,ImageFormat.Jpeg);}}}catch(ArgumentException){}catch(OutOfMemoryException){}
                        items[hash]=new{id=hash,name=Path.GetFileName(file),kind=video?"video":"image",url="https://studio.iowo.local/media/"+filename,thumbnail=File.Exists(thumb)?"https://studio.iowo.local/media/thumb-"+hash+".jpg":"",sourcePath=file,folder=Hash(folder.ToUpperInvariant()),added=DateTime.UtcNow.ToString("o"),loop=video,missing=false};
                        if(items.Count>2000)throw new InvalidOperationException("Choose a smaller folder; a workspace supports up to 2,000 background files.");
                    }catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}
                    if(progress!=null)progress(examined,items.Count);
                }
            }
            return new MediaScan{Items=items.Values.ToArray(),Skipped=skipped,Examined=examined};
        }
    }
}
