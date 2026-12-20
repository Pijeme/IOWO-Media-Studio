using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using Iowo;
internal static class MediaImportTests {
 static int Main(string[] args){
  try{
   string source=Path.GetFullPath(args[0]),destination=Path.GetFullPath(args[1]),decoder=Path.GetFullPath(args[2]);
   var ready=new HashSet<string>();var updates=new List<MediaImportProgress>();bool early=false;
   var json=new JavaScriptSerializer();
   var scan=MediaCatalog.Scan(source,destination,null,default(System.Threading.CancellationToken),true,decoder,null,null,p=>{updates.Add(p);if(p.stage=="converting"&&ready.Count>0)early=true;},item=>{var row=json.Deserialize<Dictionary<string,object>>(json.Serialize(item));string url=Convert.ToString(row["url"]);if(!File.Exists(Path.Combine(destination,Path.GetFileName(new Uri(url).AbsolutePath))))throw new Exception("Asset published before playback was ready.");ready.Add(Convert.ToString(row["id"]));});
   if(scan.Items.Length!=4||scan.Skipped!=0||scan.NeedsConverter!=0||scan.ConversionFailures!=0)throw new Exception("The four musical samples were not imported successfully.");
   var items=json.Deserialize<Dictionary<string,object>[]>(json.Serialize(scan.Items));
   if(items.Count(x=>Convert.ToString(x["kind"])=="audio")!=2||items.Count(x=>Convert.ToString(x["kind"])=="video")!=2)throw new Exception("Music/video classification failed.");
   foreach(var item in items){string file=Path.Combine(destination,Path.GetFileName(new Uri(Convert.ToString(item["url"])).AbsolutePath));if(!File.Exists(file)||new FileInfo(file).Length==0)throw new Exception("Missing playback copy.");if(Convert.ToString(item["kind"])=="video"&&!File.Exists(Path.Combine(destination,Path.GetFileName(new Uri(Convert.ToString(item["thumbnail"])).AbsolutePath))))throw new Exception("Missing video thumbnail.");}
   foreach(var item in items.Where(x=>Convert.ToString(x["kind"])=="audio")){string original=Convert.ToString(item["sourcePath"]),copy=Path.Combine(destination,Path.GetFileName(new Uri(Convert.ToString(item["url"])).AbsolutePath));if(!copy.EndsWith(".mp3")||!File.ReadAllBytes(original).SequenceEqual(File.ReadAllBytes(copy)))throw new Exception("Compatible MP3 music was re-encoded.");}
   if(ready.Count!=4||!early||!updates.Any(p=>p.stage=="converting"&&p.durationSeconds>0&&p.mediaSeconds>0&&p.percent>0)||updates.Any(p=>p.percent<0||p.percent>100||p.total!=4))throw new Exception("Incremental readiness or measured conversion progress failed. Use a fresh playback directory for this test.");
   File.WriteAllText(Path.Combine(destination,"manifest.json"),json.Serialize(items));
   var timestamps=Directory.GetFiles(destination).ToDictionary(x=>x,File.GetLastWriteTimeUtc);
   var refresh=MediaCatalog.Scan(source,destination,null,default(System.Threading.CancellationToken),true,decoder);
   if(refresh.Items.Length!=4||timestamps.Any(x=>File.GetLastWriteTimeUtc(x.Key)!=x.Value))throw new Exception("Refresh failed to reuse prepared playback and thumbnail files.");
   var cancellation=new System.Threading.CancellationTokenSource();string interrupted=Path.Combine(destination,"cancelled");bool stopped=false;var retained=new List<object>();
   try{MediaCatalog.Scan(source,interrupted,null,cancellation.Token,true,decoder,null,null,p=>{if(p.stage=="converting")cancellation.Cancel();},retained.Add);}catch(OperationCanceledException){stopped=true;}
   if(!stopped||Directory.GetFiles(interrupted).Any(file=>Path.GetFileName(file).Split('.').Length>2))throw new Exception("Cancellation left a partial playback copy.");
   if(retained.Count==0)throw new Exception("Cancellation lost earlier completed files.");
   cancellation.Dispose();
   if(args.Length>3){string compatible=Path.GetFullPath(args[3]);var watch=System.Diagnostics.Stopwatch.StartNew();var native=MediaCatalog.Scan(Path.GetDirectoryName(compatible),Path.Combine(destination,"native"),null,default(System.Threading.CancellationToken),true,args.Length>4?Path.GetFullPath(args[4]):decoder,new[]{compatible},null,p=>{if(p.stage=="converting")throw new Exception("Compatible H.264 video was re-encoded.");},null,"original");if(native.Items.Length!=1)throw new Exception("Compatible video import failed.");var item=json.Deserialize<Dictionary<string,object>>(json.Serialize(native.Items[0]));string copy=Path.Combine(destination,"native",Path.GetFileName(new Uri(Convert.ToString(item["url"])).AbsolutePath));if(!new FileInfo(copy).Length.Equals(new FileInfo(compatible).Length))throw new Exception("Compatible video copy differs.");Console.WriteLine("H.264 video imported without conversion: "+watch.Elapsed.TotalSeconds.ToString("F1")+" seconds.");}
   Console.WriteLine("Direct MP3 copies, HEVC conversion, measured progress, immediate readiness, cache reuse and cancellation retention: PASS");return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
}
