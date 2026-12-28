using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Iowo {
    internal sealed class OnlineBackground {
        public string id,name,modified,kind,viewUrl;
        public long size;
    }
    internal sealed class OnlineBackgroundCatalog {
        public int version;
        public string folderId,name,updatedUtc;
        public OnlineBackground[] items;
    }
    internal static class BackgroundDownloads {
        private static readonly Regex Id=new Regex("^[A-Za-z0-9_-]{10,100}$");
        private static readonly Regex DriveEntry=new Regex("id=\"entry-([A-Za-z0-9_-]{10,100})\"[\\s\\S]*?flip-entry-title\">([^<]+)",RegexOptions.Compiled);
        private static readonly string[] SupportedExts={".mp4",".webm",".mov",".wmv",".avi",".mpg",".mpeg",".mkv",".png",".jpg",".jpeg",".webp"};
        private static readonly string[] ImageExts={".png",".jpg",".jpeg",".webp"};
        private static volatile OnlineBackgroundCatalog liveCache;
        public static OnlineBackgroundCatalog Load(string root){
            var json=new JavaScriptSerializer{MaxJsonLength=4*1024*1024};
            var catalog=json.Deserialize<OnlineBackgroundCatalog>(File.ReadAllText(Path.Combine(root,"web","background-catalog.json")));
            if(catalog==null||catalog.version!=1||!Id.IsMatch(catalog.folderId??"")||catalog.items==null||catalog.items.Length>2000)throw new IOException("The background catalog is invalid.");
            foreach(var item in catalog.items){
                string ext=Path.GetExtension(item.name??"").ToLowerInvariant();
                if(!Id.IsMatch(item.id??"")||String.IsNullOrWhiteSpace(item.name)||item.name.Length>500||item.size<1||item.size>512L*1024*1024||!SupportedExts.Contains(ext))throw new IOException("Unsupported background catalog entry.");
            }
            if(catalog.items.Select(i=>i.id).Distinct().Count()!=catalog.items.Length)throw new IOException("Duplicate background catalog entry.");
            return catalog;
        }
        public static OnlineBackgroundCatalog Current(string root){return liveCache??Load(root);}
        public static async Task<OnlineBackgroundCatalog> RefreshLiveAsync(string root){
            var bundled=Load(root);
            try{
                var req=(HttpWebRequest)WebRequest.Create("https://drive.google.com/embeddedfolderview?id="+Uri.EscapeDataString(bundled.folderId)+"#list");
                req.Timeout=8000;req.ReadWriteTimeout=8000;req.UserAgent="IOWO-Media-Studio/0.2";req.AllowAutoRedirect=true;
                string html;
                using(var res=(HttpWebResponse)await Task.Factory.FromAsync<WebResponse>(req.BeginGetResponse,req.EndGetResponse,null).ConfigureAwait(false))
                using(var reader=new StreamReader(res.GetResponseStream()))html=await reader.ReadToEndAsync().ConfigureAwait(false);
                var known=bundled.items.ToDictionary(i=>i.id,i=>i,StringComparer.Ordinal);
                var seen=new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
                var merged=new System.Collections.Generic.List<OnlineBackground>();
                foreach(Match m in DriveEntry.Matches(html)){
                    string id=m.Groups[1].Value,name=WebUtility.HtmlDecode(m.Groups[2].Value).Trim();
                    string ext=Path.GetExtension(name).ToLowerInvariant();
                    if(!Id.IsMatch(id)||String.IsNullOrWhiteSpace(name)||name.Length>500||!SupportedExts.Contains(ext)||!seen.Add(id))continue;
                    OnlineBackground existing;
                    if(known.TryGetValue(id,out existing)){existing.name=name;merged.Add(existing);}
                    else merged.Add(new OnlineBackground{id=id,name=name,size=0,modified="",kind=ImageExts.Contains(ext)?"image":"video",viewUrl="https://drive.google.com/file/d/"+id+"/view?usp=drivesdk"});
                    if(merged.Count>=2000)break;
                }
                if(merged.Count>0){
                    var fresh=new OnlineBackgroundCatalog{version=bundled.version,folderId=bundled.folderId,name=bundled.name,updatedUtc=DateTime.UtcNow.ToString("yyyy-MM-dd"),items=merged.ToArray()};
                    liveCache=fresh;return fresh;
                }
            }catch{}
            return liveCache??bundled;
        }
        public static async Task<string> Download(OnlineBackground item,string destination,Action<long,long> progress,CancellationToken cancellation){
            if(item==null||!Id.IsMatch(item.id??""))throw new ArgumentException("Choose a background from the library.");
            string folder=Path.Combine(destination,item.id);Directory.CreateDirectory(folder);
            // Display names live in the catalog; short cache names also support
            // older Windows path limits and avoid reserved/unsafe filenames.
            string final=Path.Combine(folder,"media"+Path.GetExtension(item.name).ToLowerInvariant()),partial=final+".partial";
            if(File.Exists(final)&&((item.size>0&&new FileInfo(final).Length==item.size)||(item.size==0&&new FileInfo(final).Length>0)))return final;
            var request=(HttpWebRequest)WebRequest.Create("https://drive.usercontent.google.com/download?id="+Uri.EscapeDataString(item.id)+"&export=download&confirm=t");
            request.Timeout=30000;request.ReadWriteTimeout=30000;request.UserAgent="IOWO-Media-Studio/0.2";request.AllowAutoRedirect=true;
            try{
                using(cancellation.Register(()=>request.Abort())){
                    using(var response=(HttpWebResponse)await Task.Factory.FromAsync<WebResponse>(request.BeginGetResponse,request.EndGetResponse,null).ConfigureAwait(false)){
                        if((response.ContentType??"").IndexOf("text/",StringComparison.OrdinalIgnoreCase)>=0||(response.ContentType??"").IndexOf("json",StringComparison.OrdinalIgnoreCase)>=0)throw new IOException("Drive did not return a video. Check sharing/download permissions or retry later.");
                        long length=response.ContentLength;if(length>512L*1024*1024)throw new IOException("This background exceeds the supported 512 MB limit.");
                        long expected=item.size>0?item.size:(length>0?length:0);
                        using(var input=response.GetResponseStream())using(var output=new FileStream(partial,FileMode.Create,FileAccess.Write,FileShare.None,65536,true)){
                            var buffer=new byte[65536];long total=0;int read;
                            while((read=await input.ReadAsync(buffer,0,buffer.Length,cancellation).ConfigureAwait(false))>0){
                                cancellation.ThrowIfCancellationRequested();total+=read;if((expected>0&&total>expected)||total>512L*1024*1024)throw new IOException("The Drive file changed. Retry to download the latest file.");
                                await output.WriteAsync(buffer,0,read,cancellation).ConfigureAwait(false);if(progress!=null)progress(total,expected>0?expected:total);
                            }
                            if(total==0||(expected>0&&total!=expected))throw new IOException("The download was incomplete. Retry to download the complete file.");
                            if(item.size==0)item.size=total;
                        }
                    }
                }
                cancellation.ThrowIfCancellationRequested();
                if(File.Exists(final))File.Delete(final);File.Move(partial,final);return final;
            }catch(WebException){if(cancellation.IsCancellationRequested)throw new OperationCanceledException(cancellation);throw new IOException("The background could not be downloaded from Drive. Check your connection and retry.");}
            finally{if(File.Exists(partial))try{File.Delete(partial);}catch(IOException){}}
        }
    }
}
