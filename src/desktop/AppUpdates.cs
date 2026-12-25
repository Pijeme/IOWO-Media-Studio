using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

[assembly:System.Reflection.AssemblyVersion("0.2.14.0")]
[assembly:System.Reflection.AssemblyFileVersion("0.2.14.0")]
namespace Iowo {
    internal static class AppVersion { public const string Current="0.2.14"; }
    internal sealed class AppUpdateRelease {
        public string version,tag,url,releaseUrl,notes,sha256;
        public long size;
    }
    internal sealed class AppUpdatePreferences {public bool automatic=true;public string checkedUtc="";public AppUpdateRelease available;}
    internal static class AppUpdates {
        public const string Repository="Pijeme/IOWO-Media-Studio";
        public const string LatestUrl="https://api.github.com/repos/"+Repository+"/releases/latest";
        public const string ReleasesUrl="https://github.com/"+Repository+"/releases";
        public const string InstallerName="IOWO-Media-Studio-Setup.exe";
        public const long MaxInstaller=1024L*1024*1024;
        static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=2*1024*1024};
        internal static Version VersionOf(string value){Version version;if(value==null||!Regex.IsMatch(value,"^[0-9]+\\.[0-9]+\\.[0-9]+$")||!Version.TryParse(value,out version))throw new IOException("Release versions must use major.minor.patch, for example v0.2.1.");return version;}
        static string Text(Dictionary<string,object> value,string key){object raw;return value.TryGetValue(key,out raw)?Convert.ToString(raw):"";}
        static bool Flag(Dictionary<string,object> value,string key){object raw;return value.TryGetValue(key,out raw)&&Convert.ToBoolean(raw);}
        internal static AppUpdateRelease Parse(string source,string currentVersion){
            var release=Json.Deserialize<Dictionary<string,object>>(source);if(release==null)throw new IOException("GitHub returned an invalid release.");
            if(Flag(release,"draft")||Flag(release,"prerelease"))return null;
            string tag=Text(release,"tag_name"),version=tag.StartsWith("v",StringComparison.Ordinal)?tag.Substring(1):tag;
            if(VersionOf(version)<=VersionOf(currentVersion))return null;
            if(tag!="v"+version)throw new IOException("Published updates must use a vmajor.minor.patch release tag.");
            object raw;var assets=release.TryGetValue("assets",out raw)?raw as IList:null;if(assets==null)throw new IOException("The release does not contain update files.");
            var asset=assets.Cast<object>().Select(v=>v as Dictionary<string,object>).FirstOrDefault(v=>v!=null&&Text(v,"name")==InstallerName);
            if(asset==null)throw new IOException("A newer release exists, but its Studio installer has not been published yet.");
            string url=Text(asset,"browser_download_url"),expected="https://github.com/"+Repository+"/releases/download/"+tag+"/"+InstallerName;
            if(url!=expected)throw new IOException("The installer is not hosted in the official Studio release.");
            string digest=Text(asset,"digest");if(!Regex.IsMatch(digest,"^sha256:[a-fA-F0-9]{64}$"))throw new IOException("GitHub has not provided a SHA-256 checksum for this installer. Ask the publisher to upload it again.");
            long size=Convert.ToInt64(asset["size"]);if(size<1024||size>MaxInstaller)throw new IOException("The release installer size is unsupported.");
            string notes=Text(release,"body");if(notes.Length>12000)notes=notes.Substring(0,12000);
            return new AppUpdateRelease{version=version,tag=tag,url=url,releaseUrl=ReleasesUrl+"/tag/"+tag,notes=notes,sha256=digest.Substring(7).ToLowerInvariant(),size=size};
        }
        static HttpWebRequest Request(string url){
            ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;var request=(HttpWebRequest)WebRequest.Create(url);request.UserAgent="IOWO-Media-Studio/"+AppVersion.Current;request.Accept="application/vnd.github+json";request.Headers["X-GitHub-Api-Version"]="2022-11-28";request.Timeout=20000;request.ReadWriteTimeout=20000;request.AllowAutoRedirect=true;return request;
        }
        internal static string ReadRelease(CancellationToken cancellation){
            var request=Request(LatestUrl);using(cancellation.Register(()=>request.Abort()))try{using(var response=request.GetResponse())using(var stream=response.GetResponseStream())using(var output=new MemoryStream()){
                var bytes=new byte[16384];int count;while((count=stream.Read(bytes,0,bytes.Length))>0){cancellation.ThrowIfCancellationRequested();if(output.Length+count>2*1024*1024)throw new IOException("The release response is too large.");output.Write(bytes,0,count);}return Encoding.UTF8.GetString(output.ToArray());
            }}catch(WebException error){if(cancellation.IsCancellationRequested)throw new OperationCanceledException(cancellation);var response=error.Response as HttpWebResponse;int code=response==null?0:(int)response.StatusCode;if(response!=null)response.Dispose();if(code==404)return null;if(code==403||code==429)throw new IOException("GitHub's update-check limit was reached. Please try again later.");throw new IOException("Could not check GitHub Releases. Check your internet connection and try again.");}
        }
        internal static string Digest(string path){using(var sha=SHA256.Create())using(var input=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant();}
        internal static void ValidateRelease(AppUpdateRelease release){
            if(release==null)throw new IOException("Check the official release before downloading.");VersionOf(release.version);
            if(release.url!="https://github.com/"+Repository+"/releases/download/v"+release.version+"/"+InstallerName||!Regex.IsMatch(release.sha256??"","^[a-f0-9]{64}$")||release.size<1024||release.size>MaxInstaller)throw new IOException("Check the official release before downloading.");
        }
        internal static void VerifyInstaller(string path,AppUpdateRelease release){
            if(!File.Exists(path)||new FileInfo(path).Length!=release.size||Digest(path)!=release.sha256)throw new IOException("Installer verification failed. The incomplete or changed file will not be installed.");
            using(var file=File.OpenRead(path))if(file.ReadByte()!=77||file.ReadByte()!=90)throw new IOException("The update file is not a Windows executable.");
        }
        internal static string Download(string root,AppUpdateRelease release,Action<long,long> progress,CancellationToken cancellation){
            // Only descriptors validated against the fixed official release feed are accepted.
            ValidateRelease(release);
            string directory=Path.Combine(root,".state","updates",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);string target=Path.Combine(directory,InstallerName),partial=target+".partial";var request=Request(release.url);request.Accept="application/octet-stream";
            try{using(cancellation.Register(()=>request.Abort()))using(var response=request.GetResponse())using(var input=response.GetResponseStream())using(var output=File.Create(partial)){
                var buffer=new byte[65536];long total=0;int count;while((count=input.Read(buffer,0,buffer.Length))>0){cancellation.ThrowIfCancellationRequested();total+=count;if(total>release.size||total>MaxInstaller)throw new IOException("The installer changed or exceeded its expected size.");output.Write(buffer,0,count);if(progress!=null)progress(total,release.size);}if(total!=release.size)throw new IOException("The installer download was incomplete. Please retry.");
            }cancellation.ThrowIfCancellationRequested();VerifyInstaller(partial,release);File.Move(partial,target);return target;
            }catch(WebException){if(cancellation.IsCancellationRequested)throw new OperationCanceledException(cancellation);throw new IOException("The update download stopped. Check your connection and retry.");}finally{if(File.Exists(partial))try{File.Delete(partial);}catch(IOException){}}
        }
        static string PreferenceFile(string root){return Path.Combine(root,".state","updates","preferences.json");}
        internal static AppUpdatePreferences Preferences(string root){try{return Json.Deserialize<AppUpdatePreferences>(File.ReadAllText(PreferenceFile(root)))??new AppUpdatePreferences();}catch(IOException){return new AppUpdatePreferences();}catch(ArgumentException){return new AppUpdatePreferences();}}
        internal static void SavePreferences(string root,AppUpdatePreferences value){string file=PreferenceFile(root);Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(file,Json.Serialize(value));}
    }
}
