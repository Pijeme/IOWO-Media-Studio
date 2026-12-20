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
        public object[] Items; public int Skipped; public int Examined; public int NeedsConverter; public int ConversionFailures;
    }
    internal static class MediaCatalog {
        public static string Hash(string value){using(var sha=SHA256.Create())return Hex(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value)));}
        private static string Hex(byte[] bytes){return BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();}
        private static readonly string[] Images={".png",".jpg",".jpeg",".webp"};
        private static readonly string[] Videos={".mp4",".webm",".avi",".mpeg",".mpg",".mpe",".m4v",".mov",".mkv",".wmv",".flv",".ts",".m2ts",".mts",".3gp",".vob",".asf"};
        private static readonly string[] Audio={".mp3",".wav",".m4a",".aac",".flac",".ogg",".opus",".wma",".aif",".aiff"};
        private static bool IsConverter(string file){return !String.IsNullOrWhiteSpace(file)&&String.Equals(Path.GetFileName(file),"ffmpeg.exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(file);}
        public static string FindConverter(string root,string configured=null){
            var candidates=new List<string>{configured,Path.Combine(root,".state","tools","ffmpeg","bin","ffmpeg.exe"),Path.Combine(root,"vendor","ffmpeg","bin","ffmpeg.exe"),Path.Combine(root,".tools","ffmpeg","bin","ffmpeg.exe"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"FFmpeg","bin","ffmpeg.exe")};
            foreach(string directory in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator))try{if(!String.IsNullOrWhiteSpace(directory))candidates.Add(Path.Combine(directory.Trim().Trim('"'),"ffmpeg.exe"));}catch(ArgumentException){}
            return candidates.FirstOrDefault(IsConverter);
        }
        private static string QuoteFile(string value){if(value.IndexOf('"')>=0)throw new ArgumentException("Invalid file path.");return "\""+value+"\"";}
        private static bool ConvertVideo(string ffmpeg,string source,string destination,CancellationToken cancellation,Action<string> status,bool audio=false,bool fullHd=false){
            if(File.Exists(destination)&&new FileInfo(destination).Length>0)return true;
            if(!IsConverter(ffmpeg))return false;
            string stage=destination+"."+Guid.NewGuid().ToString("N")+(audio?".m4a":".mp4"),label=audio?"Preparing music: ":"Preparing video: ";
            string visual=audio?" -map 0:a:0 -vn": " -map 0:v:0 -map 0:a:0? -vf \""+(fullHd?"scale='min(1920,iw)':'min(1080,ih)':force_original_aspect_ratio=decrease:force_divisible_by=2":"scale=trunc(iw/2)*2:trunc(ih/2)*2")+"\" -c:v libx264 -preset veryfast -crf 21 -pix_fmt yuv420p -threads 2"+(fullHd?" -r 30":"");
            try{var info=new System.Diagnostics.ProcessStartInfo(ffmpeg,"-nostdin -hide_banner -loglevel error -y -threads 2 -i "+QuoteFile(source)+visual+" -c:a aac -b:a 192k -ac 2 -ar 48000 -movflags +faststart "+QuoteFile(stage)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(ffmpeg)};
                using(var process=System.Diagnostics.Process.Start(info)){var errors=process.StandardError.ReadToEndAsync();var watch=System.Diagnostics.Stopwatch.StartNew();int reported=-1;try{while(!process.WaitForExit(100)){cancellation.ThrowIfCancellationRequested();int seconds=(int)watch.Elapsed.TotalSeconds;if(status!=null&&seconds!=reported){reported=seconds;status(label+Path.GetFileName(source)+" ("+seconds+"s)");}}cancellation.ThrowIfCancellationRequested();if(process.ExitCode!=0||!File.Exists(stage)||new FileInfo(stage).Length==0)return false;if(File.Exists(destination)&&new FileInfo(destination).Length==0)File.Delete(destination);if(!File.Exists(destination))File.Move(stage,destination);return true;}catch(OperationCanceledException){try{if(!process.HasExited)process.Kill();process.WaitForExit(2000);}catch{}throw;}}
            }catch(System.ComponentModel.Win32Exception){return false;}finally{if(File.Exists(stage))try{File.Delete(stage);}catch(IOException){}}
        }
        private static void VideoThumbnail(string ffmpeg,string source,string destination,CancellationToken cancellation){
            if(File.Exists(destination)||!IsConverter(ffmpeg))return;
            string stage=destination+"."+Guid.NewGuid().ToString("N")+".jpg";
            try{
                var info=new System.Diagnostics.ProcessStartInfo(ffmpeg,"-nostdin -hide_banner -loglevel error -y -threads 2 -i "+QuoteFile(source)+" -map 0:v:0 -frames:v 1 -vf \"scale=320:180:force_original_aspect_ratio=decrease,pad=320:180:(ow-iw)/2:(oh-ih)/2\" -threads 1 "+QuoteFile(stage)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
                using(var process=System.Diagnostics.Process.Start(info)){var errors=process.StandardError.ReadToEndAsync();var watch=System.Diagnostics.Stopwatch.StartNew();try{while(!process.WaitForExit(100)){cancellation.ThrowIfCancellationRequested();if(watch.Elapsed.TotalSeconds>20){process.Kill();process.WaitForExit();return;}}cancellation.ThrowIfCancellationRequested();if(process.ExitCode==0&&File.Exists(stage)&&new FileInfo(stage).Length>0&&!File.Exists(destination))File.Move(stage,destination);}catch(OperationCanceledException){try{if(!process.HasExited)process.Kill();process.WaitForExit(2000);}catch{}throw;}}
            }catch(System.ComponentModel.Win32Exception){}catch(IOException){}catch(UnauthorizedAccessException){}finally{if(File.Exists(stage))try{File.Delete(stage);}catch(IOException){}}
        }
        public static MediaScan Scan(string folder,string destination,Action<int,int> progress=null,CancellationToken cancellation=default(CancellationToken),bool sermon=false,string ffmpeg=null,string[] selectedFiles=null,Action<string> status=null){
            folder=Path.GetFullPath(folder);if(!Directory.Exists(folder))throw new DirectoryNotFoundException("That folder is no longer available.");Directory.CreateDirectory(destination);
            var pending=new Stack<string>();pending.Push(folder);var items=new Dictionary<string,object>();int skipped=0,examined=0,needsConverter=0,conversionFailures=0;DateTime last=DateTime.MinValue;
            while(pending.Count>0){cancellation.ThrowIfCancellationRequested();string current=pending.Pop();string[] files,children;try{files=selectedFiles??Directory.GetFiles(current);children=selectedFiles==null?Directory.GetDirectories(current):new string[0];}catch(UnauthorizedAccessException){skipped++;continue;}catch(IOException){skipped++;continue;}
                foreach(string child in children)try{if((File.GetAttributes(child)&FileAttributes.ReparsePoint)==0&&!String.Equals(Path.GetFullPath(child),Path.GetFullPath(destination),StringComparison.OrdinalIgnoreCase))pending.Push(child);}catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}
                foreach(string file in files){cancellation.ThrowIfCancellationRequested();string ext=Path.GetExtension(file).ToLowerInvariant();bool video=Videos.Contains(ext),audio=sermon&&Audio.Contains(ext);if(!Images.Contains(ext)&&!video&&!audio)continue;examined++;
                    bool native=video?(ext==".mp4"||ext==".webm"):audio&&ext!=".wma"&&ext!=".aif"&&ext!=".aiff",convert=(video||audio)&&IsConverter(ffmpeg)&&(sermon||!native);
                    if((video||audio)&&!native&&!convert){needsConverter++;if(progress!=null)progress(examined,items.Count);continue;}
                    try{var info=new FileInfo(file);if(info.Length==0||info.Length>(sermon?4L*1024*1024*1024:512L*1024*1024)){skipped++;continue;}string hash;using(var sha=SHA256.Create())using(var source=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){var buffer=new byte[1024*1024];int n;while((n=source.Read(buffer,0,buffer.Length))>0){cancellation.ThrowIfCancellationRequested();sha.TransformBlock(buffer,0,n,null,0);if(progress!=null&&(DateTime.UtcNow-last).TotalMilliseconds>200){last=DateTime.UtcNow;progress(examined,items.Count);}}sha.TransformFinalBlock(new byte[0],0,0);hash=Hex(sha.Hash);}
                        string filename=hash+(convert?(audio?"-audio-v1.m4a":sermon?"-media-1080-v1.mp4":"-browser.mp4"):ext),target=Path.Combine(destination,filename);if(convert){if(status!=null)status((audio?"Preparing music: ":"Preparing video: ")+Path.GetFileName(file));if(!ConvertVideo(ffmpeg,file,target,cancellation,status,audio,sermon)){conversionFailures++;if(progress!=null)progress(examined,items.Count);continue;}}else if(!File.Exists(target)){string stage=target+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var source=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))using(var output=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){var buffer=new byte[1024*1024];int n;while((n=source.Read(buffer,0,buffer.Length))>0){cancellation.ThrowIfCancellationRequested();output.Write(buffer,0,n);}}if(!File.Exists(target))File.Move(stage,target);}finally{if(File.Exists(stage))File.Delete(stage);}}
                        string thumb=Path.Combine(destination,"thumb-"+hash+".jpg");if(!video&&!audio&&!File.Exists(thumb))try{using(var image=Image.FromFile(target)){if((long)image.Width*image.Height<=40000000)using(var bitmap=new Bitmap(256,144)){using(var g=Graphics.FromImage(bitmap)){g.Clear(Color.FromArgb(20,27,37));double scale=Math.Min(256.0/image.Width,144.0/image.Height);int w=(int)(image.Width*scale),h=(int)(image.Height*scale);g.DrawImage(image,(256-w)/2,(144-h)/2,w,h);}bitmap.Save(thumb,ImageFormat.Jpeg);}}}catch(ArgumentException){}catch(OutOfMemoryException){}
                        if(video&&sermon)VideoThumbnail(ffmpeg,target,thumb,cancellation);items[hash]=new{id=sermon?"sermon:"+hash:hash,name=Path.GetFileName(file),kind=audio?"audio":video?"video":"image",url="https://studio.iowo.local/media/"+filename,thumbnail=File.Exists(thumb)?"https://studio.iowo.local/media/thumb-"+hash+".jpg":"",sourcePath=file,folder=Hash(folder.ToUpperInvariant()),added=DateTime.UtcNow.ToString("o"),loop=video&&!sermon,missing=false};
                        if(items.Count>2000)throw new InvalidOperationException("Choose a smaller folder; a media library supports up to 2,000 files.");
                    }catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}
                    if(progress!=null)progress(examined,items.Count);
                }
            }
            return new MediaScan{Items=items.Values.ToArray(),Skipped=skipped,Examined=examined,NeedsConverter=needsConverter,ConversionFailures=conversionFailures};
        }
    }
}
