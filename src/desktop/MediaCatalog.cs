using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Iowo {
    internal sealed class MediaScan { public object[] Items; public int Skipped,Examined,NeedsConverter,ConversionFailures; }
    internal sealed class MediaImportProgress {
        public string file,stage; public double? percent; public int elapsedSeconds,index,total,ready; public double mediaSeconds,durationSeconds;
    }
    internal sealed class MediaInfo { public string VideoCodec,AudioCodec,PixelFormat; public double Duration,FrameRate; public int Width,Height; }
    internal static class MediaCatalog {
        private static readonly string[] Images={".png",".jpg",".jpeg",".webp"};
        private static readonly string[] Videos={".mp4",".webm",".avi",".mpeg",".mpg",".mpe",".m4v",".mov",".mkv",".wmv",".flv",".ts",".m2ts",".mts",".3gp",".vob",".asf"};
        private static readonly string[] Audio={".mp3",".wav",".m4a",".aac",".flac",".ogg",".opus",".wma",".aif",".aiff"};
        public static string Hash(string value){using(var sha=SHA256.Create())return Hex(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value)));}
        private static string Hex(byte[] bytes){return BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();}
        private static bool IsConverter(string file){return !String.IsNullOrWhiteSpace(file)&&String.Equals(Path.GetFileName(file),"ffmpeg.exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(file);}
        public static string FindConverter(string root,string configured=null){
            var candidates=new List<string>{configured,Path.Combine(root,".state","tools","ffmpeg","bin","ffmpeg.exe"),Path.Combine(root,"vendor","ffmpeg","bin","ffmpeg.exe"),Path.Combine(root,".tools","ffmpeg","bin","ffmpeg.exe"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"FFmpeg","bin","ffmpeg.exe")};
            foreach(string directory in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator))try{if(!String.IsNullOrWhiteSpace(directory))candidates.Add(Path.Combine(directory.Trim().Trim('"'),"ffmpeg.exe"));}catch(ArgumentException){}
            return candidates.FirstOrDefault(IsConverter);
        }
        private static string QuoteFile(string value){if(value.IndexOf('"')>=0)throw new ArgumentException("Invalid file path.");return "\""+value+"\"";}
        private static double Number(object value){double n;return Double.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&!Double.IsNaN(n)&&!Double.IsInfinity(n)?n:0;}
        private static string Text(Dictionary<string,object> value,string key){object raw;return value.TryGetValue(key,out raw)?Convert.ToString(raw):"";}
        private static void Kill(Process process){try{if(!process.HasExited)process.Kill();process.WaitForExit(2000);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
        internal static MediaInfo Probe(string ffmpeg,string file,CancellationToken cancellation){
            if(!IsConverter(ffmpeg))return null;string probe=Path.Combine(Path.GetDirectoryName(ffmpeg),"ffprobe.exe");if(!File.Exists(probe))return ProbeWithFfmpeg(ffmpeg,file,cancellation);
            var start=new ProcessStartInfo(probe,"-v error -show_entries format=duration:stream=codec_type,codec_name,pix_fmt,avg_frame_rate,width,height -of json "+QuoteFile(file)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            try{using(var process=Process.Start(start)){
                var output=process.StandardOutput.ReadToEndAsync();var errors=process.StandardError.ReadToEndAsync();var watch=Stopwatch.StartNew();
                try{while(!process.WaitForExit(100)){cancellation.ThrowIfCancellationRequested();if(watch.Elapsed.TotalSeconds>15){Kill(process);return null;}}cancellation.ThrowIfCancellationRequested();
                    if(process.ExitCode!=0)return null;var json=new JavaScriptSerializer{MaxJsonLength=1024*1024}.Deserialize<Dictionary<string,object>>(output.GetAwaiter().GetResult());var result=new MediaInfo();object format,streams;
                    if(json.TryGetValue("format",out format)&&format is Dictionary<string,object>)result.Duration=Number(Text((Dictionary<string,object>)format,"duration"));
                    if(json.TryGetValue("streams",out streams))foreach(var row in (System.Collections.IEnumerable)streams){var stream=row as Dictionary<string,object>;if(stream==null)continue;
                        if(Text(stream,"codec_type")=="video"&&result.VideoCodec==null){result.VideoCodec=Text(stream,"codec_name");result.PixelFormat=Text(stream,"pix_fmt");result.Width=(int)Number(Text(stream,"width"));result.Height=(int)Number(Text(stream,"height"));var fps=Text(stream,"avg_frame_rate").Split('/');result.FrameRate=fps.Length==2&&Number(fps[1])>0?Number(fps[0])/Number(fps[1]):Number(fps[0]);}
                        else if(Text(stream,"codec_type")=="audio"&&result.AudioCodec==null)result.AudioCodec=Text(stream,"codec_name");
                    }return result;
                }catch(OperationCanceledException){Kill(process);throw;}
            }}catch(System.ComponentModel.Win32Exception){return null;}catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}
        }
        private static MediaInfo ProbeWithFfmpeg(string ffmpeg,string file,CancellationToken cancellation){
            // Existing installations may have ffmpeg.exe alone. Read its input
            // metadata without creating a playback conversion.
            var start=new ProcessStartInfo(ffmpeg,"-nostdin -hide_banner -i "+QuoteFile(file)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            try{using(var process=Process.Start(start)){var output=process.StandardOutput.ReadToEndAsync();var errors=process.StandardError.ReadToEndAsync();var watch=Stopwatch.StartNew();
                try{while(!process.WaitForExit(100)){cancellation.ThrowIfCancellationRequested();if(watch.Elapsed.TotalSeconds>15){Kill(process);return null;}}cancellation.ThrowIfCancellationRequested();string text=errors.GetAwaiter().GetResult();
                    var video=Regex.Match(text,@"^\s{2}Stream #0:\d+[^\r\n]*?: Video: ([a-zA-Z0-9_]+)([^\r\n]*)",RegexOptions.Multiline);
                    var audio=Regex.Match(text,@"^\s{2}Stream #0:\d+[^\r\n]*?: Audio: ([a-zA-Z0-9_]+)",RegexOptions.Multiline);
                    if(!video.Success&&!audio.Success)return null;var result=new MediaInfo{VideoCodec=video.Success?video.Groups[1].Value:null,AudioCodec=audio.Success?audio.Groups[1].Value:null};
                    if(video.Success){result.PixelFormat=Regex.Match(video.Groups[2].Value,@"\b(yuv420p|yuvj420p)\b").Value;result.FrameRate=Number(Regex.Match(video.Groups[2].Value,@"([0-9]+(?:\.[0-9]+)?) fps\b").Groups[1].Value);var size=Regex.Match(video.Groups[2].Value,@"\b(\d{2,5})x(\d{2,5})\b");result.Width=(int)Number(size.Groups[1].Value);result.Height=(int)Number(size.Groups[2].Value);}
                    TimeSpan duration;if(TimeSpan.TryParse(Regex.Match(text,@"\bDuration: (\d+:\d+:\d+(?:\.\d+)?)").Groups[1].Value,CultureInfo.InvariantCulture,out duration))result.Duration=duration.TotalSeconds;return result;
                }catch(OperationCanceledException){Kill(process);throw;}
            }}catch(System.ComponentModel.Win32Exception){return null;}
        }
        internal static bool CompatibleVideo(string extension,MediaInfo info){
            if(info==null||String.IsNullOrEmpty(info.VideoCodec))return false;bool pixels=info.PixelFormat=="yuv420p"||info.PixelFormat=="yuvj420p";
            if(extension==".mp4")return info.VideoCodec=="h264"&&pixels&&(info.AudioCodec==null||info.AudioCodec=="aac"||info.AudioCodec=="mp3");
            if(extension==".webm")return (info.VideoCodec=="vp8"||info.VideoCodec=="vp9")&&pixels&&(info.AudioCodec==null||info.AudioCodec=="opus"||info.AudioCodec=="vorbis");return false;
        }
        private static bool CompatibleAudio(string extension,MediaInfo info){
            if(info==null)return false;string codec=info.AudioCodec;
            if(extension==".wav")return new[]{"pcm_u8","pcm_s16le","pcm_s24le","pcm_s32le","pcm_f32le"}.Contains(codec);
            if(extension==".m4a"||extension==".aac")return codec=="aac";
            if(extension==".flac")return codec=="flac";
            return (extension==".ogg"||extension==".opus")&&(codec=="opus"||codec=="vorbis");
        }
        private static bool ConvertMedia(string ffmpeg,string source,string destination,CancellationToken cancellation,bool audio,int maxWidth,MediaInfo metadata,Action<double,bool> progress){
            if(File.Exists(destination)&&new FileInfo(destination).Length>0){if(progress!=null)progress(metadata==null?0:metadata.Duration,true);return true;}if(!IsConverter(ffmpeg))return false;
            int decodeThreads=Math.Max(1,Math.Min(8,Environment.ProcessorCount-2)),encodeThreads=Math.Max(1,Math.Min(4,Environment.ProcessorCount/2)),filterThreads=Math.Max(1,Math.Min(4,Environment.ProcessorCount/2));
            string stage=destination+"."+Guid.NewGuid().ToString("N")+(audio?".m4a":".mp4");
            string visual=audio?" -map 0:a:0 -vn":" -map 0:v:0 -map 0:a:0? -vf \""+(maxWidth>0?"scale='min("+maxWidth+",iw)':'min("+(maxWidth*9/16)+",ih)':force_original_aspect_ratio=decrease:force_divisible_by=2":"scale=trunc(iw/2)*2:trunc(ih/2)*2")+"\" -c:v libx264 -preset veryfast -crf 21 -pix_fmt yuv420p -threads "+encodeThreads+(maxWidth>0&&metadata!=null&&metadata.FrameRate>30?" -r 30":"");
            var start=new ProcessStartInfo(ffmpeg,"-nostdin -hide_banner -loglevel error -nostats -progress pipe:1 -stats_period 0.5 -y -filter_threads "+filterThreads+" -threads "+decodeThreads+" -i "+QuoteFile(source)+visual+" -c:a aac -b:a 192k -ac 2 -ar 48000 -movflags +faststart "+QuoteFile(stage)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,WorkingDirectory=Path.GetDirectoryName(ffmpeg)};
            try{using(var process=Process.Start(start)){
                var errors=process.StandardError.ReadToEndAsync();long microseconds=0;int finalizing=0;
                var output=Task.Run(()=>{string line;while((line=process.StandardOutput.ReadLine())!=null){if(line.StartsWith("out_time_us=",StringComparison.Ordinal)){long value;if(Int64.TryParse(line.Substring(12),out value))Interlocked.Exchange(ref microseconds,Math.Max(0,value));}else if(line=="progress=end")Interlocked.Exchange(ref finalizing,1);}});
                var watch=Stopwatch.StartNew();long reported=-1;
                try{while(!process.WaitForExit(100)){cancellation.ThrowIfCancellationRequested();if(progress!=null&&watch.ElapsedMilliseconds-reported>=250){reported=watch.ElapsedMilliseconds;progress(Interlocked.Read(ref microseconds)/1000000.0,Volatile.Read(ref finalizing)!=0);}}
                    cancellation.ThrowIfCancellationRequested();output.GetAwaiter().GetResult();if(process.ExitCode!=0||!File.Exists(stage)||new FileInfo(stage).Length==0)return false;
                    if(progress!=null)progress(Interlocked.Read(ref microseconds)/1000000.0,true);
                    if(File.Exists(destination)&&new FileInfo(destination).Length==0)File.Delete(destination);if(!File.Exists(destination))File.Move(stage,destination);return true;
                }catch(OperationCanceledException){Kill(process);output.GetAwaiter().GetResult();throw;}
            }}catch(System.ComponentModel.Win32Exception){return false;}finally{if(File.Exists(stage))try{File.Delete(stage);}catch(IOException){}}
        }
        private static void VideoThumbnail(string ffmpeg,string source,string destination,CancellationToken cancellation,Action tick){
            if(File.Exists(destination)||!IsConverter(ffmpeg))return;string stage=destination+"."+Guid.NewGuid().ToString("N")+".jpg";
            var start=new ProcessStartInfo(ffmpeg,"-nostdin -hide_banner -loglevel error -y -i "+QuoteFile(source)+" -map 0:v:0 -frames:v 1 -vf \"scale=320:180:force_original_aspect_ratio=decrease,pad=320:180:(ow-iw)/2:(oh-ih)/2\" -threads 1 "+QuoteFile(stage)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
            try{using(var process=Process.Start(start)){var errors=process.StandardError.ReadToEndAsync();var watch=Stopwatch.StartNew();try{while(!process.WaitForExit(100)){cancellation.ThrowIfCancellationRequested();if(tick!=null)tick();if(watch.Elapsed.TotalSeconds>20){Kill(process);return;}}cancellation.ThrowIfCancellationRequested();if(process.ExitCode==0&&File.Exists(stage)&&new FileInfo(stage).Length>0&&!File.Exists(destination))File.Move(stage,destination);}catch(OperationCanceledException){Kill(process);throw;}}}catch(System.ComponentModel.Win32Exception){}catch(IOException){}catch(UnauthorizedAccessException){}finally{if(File.Exists(stage))try{File.Delete(stage);}catch(IOException){}}
        }
        private static string[] Files(string folder,string destination,string[] selectedFiles,CancellationToken cancellation,ref int skipped){
            if(selectedFiles!=null)return selectedFiles;var files=new List<string>();var pending=new Stack<string>();pending.Push(folder);string cache=Path.GetFullPath(destination);
            while(pending.Count>0){cancellation.ThrowIfCancellationRequested();string current=pending.Pop();try{files.AddRange(Directory.GetFiles(current));foreach(string child in Directory.GetDirectories(current))try{if((File.GetAttributes(child)&FileAttributes.ReparsePoint)==0&&!String.Equals(Path.GetFullPath(child),cache,StringComparison.OrdinalIgnoreCase))pending.Push(child);}catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}}catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}}
            return files.ToArray();
        }
        private static void CopyFile(string source,string target,CancellationToken cancellation,Action<long,long> progress){
            if(File.Exists(target)&&new FileInfo(target).Length>0){if(progress!=null)progress(1,1);return;}string stage=target+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))using(var output=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){var buffer=new byte[1024*1024];int count;long copied=0;while((count=input.Read(buffer,0,buffer.Length))>0){cancellation.ThrowIfCancellationRequested();output.Write(buffer,0,count);copied+=count;if(progress!=null)progress(copied,input.Length);}}if(File.Exists(target)&&new FileInfo(target).Length==0)File.Delete(target);if(!File.Exists(target))File.Move(stage,target);}finally{if(File.Exists(stage))File.Delete(stage);}
        }
        public static MediaScan Scan(string folder,string destination,Action<int,int> progress=null,CancellationToken cancellation=default(CancellationToken),bool sermon=false,string ffmpeg=null,string[] selectedFiles=null,Action<string> status=null,Action<MediaImportProgress> detailedProgress=null,Action<object> itemReady=null,string videoQuality="1080p",bool forceVideoConversion=false){
            if(videoQuality!="original"&&videoQuality!="4k"&&videoQuality!="1080p")throw new ArgumentException("Choose Original, 4K or 1080p video quality.");
            folder=Path.GetFullPath(folder);if(!Directory.Exists(folder))throw new DirectoryNotFoundException("That folder is no longer available.");Directory.CreateDirectory(destination);
            var items=new Dictionary<string,object>();int skipped=0,examined=0,needsConverter=0,conversionFailures=0;
            var files=Files(folder,destination,selectedFiles,cancellation,ref skipped).Where(file=>Images.Contains(Path.GetExtension(file).ToLowerInvariant())||Videos.Contains(Path.GetExtension(file).ToLowerInvariant())||sermon&&Audio.Contains(Path.GetExtension(file).ToLowerInvariant())).ToArray();
            if(sermon)files=files.OrderBy(file=>Images.Contains(Path.GetExtension(file).ToLowerInvariant())||Audio.Contains(Path.GetExtension(file).ToLowerInvariant())?0:1).ToArray();
            foreach(string file in files){
                cancellation.ThrowIfCancellationRequested();examined++;string ext=Path.GetExtension(file).ToLowerInvariant();bool video=Videos.Contains(ext),audio=sermon&&Audio.Contains(ext),native=video?(ext==".mp4"||ext==".webm"):audio&&ext!=".wma"&&ext!=".aif"&&ext!=".aiff";
                var watch=Stopwatch.StartNew();long last=-1000;string lastStage="";int reportedSeconds=-1;
                Action<string,double?,double,double,bool> report=(stage,percent,seconds,duration,force)=>{int elapsed=(int)watch.Elapsed.TotalSeconds;bool changed=stage!=lastStage;if(!force&&!changed&&watch.ElapsedMilliseconds-last<250)return;last=watch.ElapsedMilliseconds;lastStage=stage;
                    if(detailedProgress!=null)detailedProgress(new MediaImportProgress{file=Path.GetFileName(file),stage=stage,percent=percent.HasValue?(double?)Math.Max(0,Math.Min(100,percent.Value)):null,elapsedSeconds=elapsed,index=examined,total=files.Length,ready=items.Count,mediaSeconds=seconds,durationSeconds=duration});
                    if(status!=null&&(changed||reportedSeconds!=elapsed)){reportedSeconds=elapsed;status(stage+" · "+Path.GetFileName(file)+" ("+elapsed+"s)");}if(progress!=null)progress(examined,items.Count);
                };
                try{
                    var info=new FileInfo(file);if(info.Length==0||info.Length>(sermon?(video?64L:4L)*1024*1024*1024:512L*1024*1024)){skipped++;report("skipped",null,0,0,true);continue;}
                    bool originalVideo=video&&sermon&&videoQuality=="original";
                    if(!IsConverter(ffmpeg)&&(video&&sermon&&!originalVideo||(audio||video&&!originalVideo)&&!native)){needsConverter++;report("decoder-needed",null,0,0,true);continue;}
                    MediaInfo metadata=null;if((video&&sermon||audio&&ext!=".mp3")&&IsConverter(ffmpeg)){report("checking",null,0,0,true);metadata=Probe(ffmpeg,file,cancellation);}
                    int maxWidth=sermon?(videoQuality=="4k"?3840:1920):0;
                    bool tooLarge=video&&metadata!=null&&(metadata.Width>maxWidth||metadata.Height>maxWidth*9/16);
                    if(originalVideo&&metadata!=null&&(Math.Max(metadata.Width,metadata.Height)>8192||Math.Min(metadata.Width,metadata.Height)>4320)){skipped++;report("exceeds-8k",null,0,0,true);continue;}
                    bool convert=!originalVideo&&(video||audio)&&IsConverter(ffmpeg)&&(!native||video&&sermon&&(!CompatibleVideo(ext,metadata)||tooLarge||forceVideoConversion)||audio&&ext!=".mp3"&&!CompatibleAudio(ext,metadata));
                    string hash;report("reading",0,0,0,true);using(var sha=SHA256.Create())using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){var buffer=new byte[1024*1024];int count;long read=0;while((count=input.Read(buffer,0,buffer.Length))>0){cancellation.ThrowIfCancellationRequested();sha.TransformBlock(buffer,0,count,null,0);read+=count;report("reading",100.0*read/input.Length,0,0,false);}sha.TransformFinalBlock(new byte[0],0,0);hash=Hex(sha.Hash);}
                    string filename=hash+(convert?(audio?"-audio-v1.m4a":sermon?(videoQuality=="4k"?"-media-4k-v1.mp4":"-media-1080-v1.mp4"):"-browser.mp4"):ext),target=Path.Combine(destination,filename);
                    if(convert){double duration=metadata==null?0:metadata.Duration;bool cached=File.Exists(target)&&new FileInfo(target).Length>0;report(cached?"reusing":"converting",cached?(double?)100:duration>0?(double?)0:null,0,duration,true);
                        if(status!=null&&!cached)status((audio?"Preparing music: ":"Preparing video: ")+Path.GetFileName(file));
                        if(!ConvertMedia(ffmpeg,file,target,cancellation,audio,maxWidth,metadata,(seconds,finalizing)=>report(finalizing?"finalizing":"converting",duration>0?(double?)Math.Min(99.9,100.0*seconds/duration):null,seconds,duration,finalizing))){conversionFailures++;report("failed",null,0,duration,true);continue;}
                    }else{report("copying",0,0,0,true);CopyFile(file,target,cancellation,(copied,total)=>report("copying",100.0*copied/total,0,0,false));}
                    string thumb=Path.Combine(destination,"thumb-"+hash+".jpg"),folderId=Hash(folder.ToUpperInvariant());bool hadThumbnail=File.Exists(thumb);
                    Func<object> item=()=>new{id=sermon?"sermon:"+hash:hash,name=Path.GetFileName(file),kind=audio?"audio":video?"video":"image",url="https://studio.iowo.local/media/"+filename,originalUrl=video&&!convert?"https://studio.iowo.local/media/"+filename:"",quality=video?videoQuality:"",sourceWidth=metadata==null?0:metadata.Width,sourceHeight=metadata==null?0:metadata.Height,thumbnail=File.Exists(thumb)?"https://studio.iowo.local/media/thumb-"+hash+".jpg":"",sourcePath=file,folder=folderId,added=DateTime.UtcNow.ToString("o"),loop=video&&!sermon,missing=false};
                    // Publish playable files before thumbnail work and before starting another file.
                    items[hash]=item();if(items.Count>2000)throw new InvalidOperationException("Choose a smaller folder; a media library supports up to 2,000 files.");if(itemReady!=null)itemReady(items[hash]);
                    if(!video&&!audio&&!File.Exists(thumb))try{report("thumbnail",null,0,0,true);using(var image=Image.FromFile(target)){if((long)image.Width*image.Height<=40000000)using(var bitmap=new Bitmap(256,144)){using(var g=Graphics.FromImage(bitmap)){g.Clear(Color.FromArgb(20,27,37));double scale=Math.Min(256.0/image.Width,144.0/image.Height);int w=(int)(image.Width*scale),h=(int)(image.Height*scale);g.DrawImage(image,(256-w)/2,(144-h)/2,w,h);}bitmap.Save(thumb,ImageFormat.Jpeg);}}}catch(ArgumentException){}catch(OutOfMemoryException){}
                    if(video&&sermon&&!File.Exists(thumb)){report("thumbnail",null,0,0,true);VideoThumbnail(ffmpeg,target,thumb,cancellation,()=>report("thumbnail",null,0,0,false));}
                    if(!hadThumbnail&&File.Exists(thumb)){items[hash]=item();if(itemReady!=null)itemReady(items[hash]);}
                    report("ready",100,metadata==null?0:metadata.Duration,metadata==null?0:metadata.Duration,true);
                }catch(IOException){skipped++;report("unavailable",null,0,0,true);}catch(UnauthorizedAccessException){skipped++;report("unavailable",null,0,0,true);}
            }
            return new MediaScan{Items=items.Values.ToArray(),Skipped=skipped,Examined=examined,NeedsConverter=needsConverter,ConversionFailures=conversionFailures};
        }
    }
}
