using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;
using Iowo;
internal static class MediaCatalogTests {
 static void Check(bool value,string name){if(!value)throw new Exception(name);Console.WriteLine(name+": PASS");}
 static int Main(){string root=Path.Combine(Path.GetTempPath(),"iowo-media-scan-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);try{string source=Path.Combine(root,"source"),nested=Path.Combine(source,"Worship","Still images"),cache=Path.Combine(root,"cache");Directory.CreateDirectory(nested);using(var image=new Bitmap(16,9)){using(var g=Graphics.FromImage(image))g.Clear(Color.Red);image.Save(Path.Combine(nested,"red.png"),System.Drawing.Imaging.ImageFormat.Png);}File.WriteAllText(Path.Combine(source,"ignore.txt"),"Original test text");File.Copy(Path.Combine(nested,"red.png"),Path.Combine(source,"copy.png"));File.WriteAllBytes(Path.Combine(source,"locked.mp4"),new byte[]{1,2,3});int progress=0;
  using(var locked=new FileStream(Path.Combine(source,"locked.mp4"),FileMode.Open,FileAccess.ReadWrite,FileShare.None)){var scan=MediaCatalog.Scan(source,cache,(a,b)=>progress++);Check(scan.Items.Length==1&&scan.Examined==3&&scan.Skipped==1,"Nested media is scanned, duplicates deduplicated and locked files skipped");Check(progress>0,"Folder scanning reports progress");var json=new JavaScriptSerializer();var item=json.Deserialize<Dictionary<string,object>>(json.Serialize(scan.Items[0]));Check(File.Exists(Path.Combine(cache,Convert.ToString(item["id"])+".png"))&&File.Exists(Path.Combine(cache,"thumb-"+item["id"]+".jpg")),"Private media copy and small image thumbnail are generated");Check(File.Exists(Path.Combine(nested,"red.png")),"Indexing preserves original files");}
  string legacy=Path.Combine(root,"legacy");Directory.CreateDirectory(legacy);foreach(string ext in new[]{".WMV",".avi",".mpg",".mpeg",".mov"})File.WriteAllBytes(Path.Combine(legacy,"test"+ext),new byte[]{9,8,7});
  var unavailable=MediaCatalog.Scan(legacy,Path.Combine(root,"legacy-cache"));Check(unavailable.Examined==5&&unavailable.NeedsConverter==5&&unavailable.Items.Length==0,"Older background formats are reported as needing a decoder instead of silently ignored");
  Check(File.ReadAllBytes(Path.Combine(legacy,"test.WMV")).SequenceEqual(new byte[]{9,8,7}),"Missing decoder preserves original video files");
  string music=Path.Combine(root,"music");Directory.CreateDirectory(music);File.WriteAllBytes(Path.Combine(music,"song.mp3"),new byte[]{1,2,3});File.WriteAllBytes(Path.Combine(music,"track.wav"),new byte[]{4,5,6});File.WriteAllBytes(Path.Combine(music,"older.wma"),new byte[]{7,8,9});
  var audio=MediaCatalog.Scan(music,Path.Combine(root,"music-cache"),null,default(CancellationToken),true);Check(audio.Items.Length==2&&audio.Examined==3&&audio.NeedsConverter==1&&new JavaScriptSerializer().Serialize(audio.Items).Contains("\"kind\":\"audio\""),"Music imports as audio without a decoder and reports older audio that needs conversion");
  Check(MediaCatalog.Scan(music,Path.Combine(root,"background-music-cache")).Items.Length==0,"Music stays out of the Backgrounds library");
  Check(MediaCatalog.CompatibleVideo(".mp4",new MediaInfo{VideoCodec="h264",AudioCodec="aac",PixelFormat="yuv420p",FrameRate=60})&&!MediaCatalog.CompatibleVideo(".mp4",new MediaInfo{VideoCodec="hevc",AudioCodec="aac",PixelFormat="yuv420p10le"})&&!MediaCatalog.CompatibleVideo(".mp4",new MediaInfo{VideoCodec="h264",AudioCodec="aac",PixelFormat="yuv420p10le"}),"Codec checks preserve compatible H.264 originals and convert unsupported video");
  string tools=Path.Combine(root,"app",".state","tools","ffmpeg","bin");Directory.CreateDirectory(tools);File.WriteAllBytes(Path.Combine(tools,"ffmpeg.exe"),new byte[]{0});Check(MediaCatalog.FindConverter(Path.Combine(root,"app"))==Path.Combine(tools,"ffmpeg.exe"),"Separately installed per-app decoder is discovered");
  var cancelled=new CancellationTokenSource();cancelled.Cancel();bool stopped=false;try{MediaCatalog.Scan(source,cache,null,cancelled.Token);}catch(OperationCanceledException){stopped=true;}Check(stopped,"Folder scanning can be cancelled safely");Check(MediaCatalog.Scan(Path.Combine(root,"cache"),Path.Combine(root,"other-cache")).Items.Length>0,"A subsequent scan remains usable");Console.WriteLine("Media catalog checks passed.");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}finally{Directory.Delete(root,true);}}
}
