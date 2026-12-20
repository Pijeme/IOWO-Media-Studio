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
   var scan=MediaCatalog.Scan(source,destination,null,default(System.Threading.CancellationToken),true,decoder,null,Console.WriteLine);
   if(scan.Items.Length!=4||scan.Skipped!=0||scan.NeedsConverter!=0||scan.ConversionFailures!=0)throw new Exception("The four musical samples were not imported successfully.");
   var json=new JavaScriptSerializer();var items=json.Deserialize<Dictionary<string,object>[]>(json.Serialize(scan.Items));
   if(items.Count(x=>Convert.ToString(x["kind"])=="audio")!=2||items.Count(x=>Convert.ToString(x["kind"])=="video")!=2)throw new Exception("Music/video classification failed.");
   foreach(var item in items){string file=Path.Combine(destination,Path.GetFileName(new Uri(Convert.ToString(item["url"])).AbsolutePath));if(!File.Exists(file)||new FileInfo(file).Length==0)throw new Exception("Missing playback copy.");if(Convert.ToString(item["kind"])=="video"&&!File.Exists(Path.Combine(destination,Path.GetFileName(new Uri(Convert.ToString(item["thumbnail"])).AbsolutePath))))throw new Exception("Missing video thumbnail.");}
   File.WriteAllText(Path.Combine(destination,"manifest.json"),json.Serialize(items));
   var timestamps=Directory.GetFiles(destination).ToDictionary(x=>x,File.GetLastWriteTimeUtc);
   var refresh=MediaCatalog.Scan(source,destination,null,default(System.Threading.CancellationToken),true,decoder);
   if(refresh.Items.Length!=4||timestamps.Any(x=>File.GetLastWriteTimeUtc(x.Key)!=x.Value))throw new Exception("Refresh failed to reuse prepared playback and thumbnail files.");
   var cancellation=new System.Threading.CancellationTokenSource();string interrupted=Path.Combine(destination,"cancelled");bool stopped=false;
   try{MediaCatalog.Scan(source,interrupted,null,cancellation.Token,true,decoder,null,message=>{if(message.StartsWith("Preparing video:"))cancellation.Cancel();});}catch(OperationCanceledException){stopped=true;}
   if(!stopped||Directory.GetFiles(interrupted).Any(file=>Path.GetFileName(file).Split('.').Length>2))throw new Exception("Cancellation left a partial playback copy.");
   cancellation.Dispose();
   Console.WriteLine("MP3 music, HEVC MOV, 8K HEVC MP4 samples, video thumbnails and cache reuse: PASS");return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
}
