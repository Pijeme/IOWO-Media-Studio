using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Iowo {
    internal sealed partial class StudioForm {
        private bool setlistSyncRunning;
        private bool startupSyncAttempted;

        private Timer performanceTimer;
        private TimeSpan lastCpu=TimeSpan.Zero;
        private DateTime lastCpuTime=DateTime.UtcNow;
        [StructLayout(LayoutKind.Sequential)] private sealed class MemoryStatus {public uint length=(uint)Marshal.SizeOf(typeof(MemoryStatus));public uint load;public ulong total,available,pageTotal,pageAvailable,virtualTotal,virtualAvailable,extended;}
        [DllImport("kernel32.dll",SetLastError=true)] private static extern bool GlobalMemoryStatusEx([In,Out] MemoryStatus status);
        private static int WindowsBuild(){try{using(var key=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")){return Int32.Parse(Convert.ToString(key.GetValue("CurrentBuildNumber","0")));}}catch{return 0;}}
        private static string CpuName(){try{using(var key=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0")){return Convert.ToString(key.GetValue("ProcessorNameString",""));}}catch{return "";}}
        private static int SystemMemoryLoad(){var status=new MemoryStatus();return GlobalMemoryStatusEx(status)?(int)status.load:-1;}
        private object HardwareSnapshot(){var m=new MemoryStatus();bool ok=GlobalMemoryStatusEx(m);double disk=-1;try{disk=Math.Round(new DriveInfo(Path.GetPathRoot(root)).AvailableFreeSpace/1073741824.0,1);}catch{}return new{type="hardwareAssessment",cpu=CpuName(),cores=Environment.ProcessorCount,totalRam=ok?Math.Round(m.total/1048576.0):0,availableRam=ok?Math.Round(m.available/1048576.0):0,freeDisk=disk,os=WindowsVersion(),build=WindowsBuild(),x64=Environment.Is64BitOperatingSystem};}
        private static double TotalMemory(){var status=new MemoryStatus();return GlobalMemoryStatusEx(status)?Math.Round(status.total/1048576.0):0;}
        private static string WindowsVersion(){try{using(var key=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")){int build=Int32.Parse(Convert.ToString(key.GetValue("CurrentBuildNumber","0")));return (build>=22000?"11":"10")+" "+Convert.ToString(key.GetValue("DisplayVersion",""))+" (build "+build+")";}}catch{return Environment.OSVersion.Version.ToString();}}
        private static readonly string[] installedFonts=LoadInstalledFonts();
        private static string[] LoadInstalledFonts(){
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try{using(var col=new System.Drawing.Text.InstalledFontCollection())foreach(var f in col.Families){string n=(f.Name??"").Trim();if(n.Length>0&&n.Length<=120&&!n.StartsWith("@"))names.Add(n);}}catch{}
            foreach(string core in new[]{"Segoe UI","Arial","Calibri","Cambria","Candara","Century Gothic","Comic Sans MS","Consolas","Constantia","Corbel","Courier New","Franklin Gothic Medium","Garamond","Georgia","Impact","Lucida Sans Unicode","Microsoft Sans Serif","Palatino Linotype","Rockwell","Sylfaen","Tahoma","Times New Roman","Trebuchet MS","Verdana"})names.Add(core);
            return names.OrderBy(n=>n,StringComparer.CurrentCultureIgnoreCase).ToArray();
        }
        private void PostSuite(){Post(new{type="suiteData",fonts=installedFonts,settings=Songs().Records("settings"),presets=Songs().Records("lyrics_presets"),scenes=Songs().Records("scenes"),account=Songs().WorkAccount,conflicts=Songs().WorkAccount.Length==0?new object[0]:Songs().SetlistConflicts(Songs().WorkAccount)});}
        // Explicit portable sync, separate from the live render path and media folders.
        private static readonly string[] portableCategories={"scenes","lyrics_presets","settings","verse_lists","scripture_presets","scripture_settings","personal_songs","announcements","audio_mixes"};
        private static readonly HashSet<string> portableSettings=new HashSet<string>{"style-facebook","style-led","quickTransition","standby-screen","mediaFavorites","defaultCameraFrameStyle","instantCameraSwitch","shortcut-bank","startupWorkspace"};
        private static bool PortableId(string category,string id){return id.Length>0&&id.Length<=180&&(category!="settings"||portableSettings.Contains(id))&&(category!="scripture_settings"||id=="defaultPreset-facebook"||id=="defaultPreset-led");}
        private static System.Web.Script.Serialization.JavaScriptSerializer PortableJson(){return new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=8*1024*1024,RecursionLimit=64};}
        private static Dictionary<string,object> PortableObject(object value){return (Dictionary<string,object>)PortableJson().DeserializeObject(PortableJson().Serialize(value));}
        private static object PortableClean(object value){return PortableWorkspaceValue.PortableClean(value);}
        internal static string PortableFingerprint(object value){return PortableWorkspaceValue.PortableFingerprint(value);}
        private object[] PortableRows(SongLibrary library,SermonLibrary sermon,string category){
            if(category=="personal_songs")return library.PersonalSongRecords();
            if(category=="verse_lists")return sermon.Records("verse_lists");if(category=="scripture_presets")return sermon.Records("presets");if(category=="scripture_settings")return sermon.Records("settings");return library.Records(category);
        }
        private void PortableApply(SongLibrary library,SermonLibrary sermon,string category,string id,object value,bool deleted){
            if(category=="personal_songs"){library.ApplyPersonalSong(id,value,deleted);return;}
            string table=category=="scripture_presets"?"presets":category=="scripture_settings"?"settings":category;
            if(category=="verse_lists"||category=="scripture_presets"||category=="scripture_settings"){if(deleted)sermon.Remove(table,id);else sermon.Put(table,id,value);}
            else{if(deleted)library.RemoveRecord(table,id);else library.PutRecord(table,id,value);}
        }
        private async Task<string> SyncPortableWorkspace(string resolutionCategory=null,string resolutionId=null,string resolutionChoice=null){
            var library=Songs();var sermon=Sermons();string account=library.WorkAccount;
            if(account.Length==0)throw new InvalidOperationException("Activate a church account first.");
            string key;using(var sha=SHA256.Create())key=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(account))).Replace("-","");
            string folder=Path.Combine(root,".state","accounts",key);Directory.CreateDirectory(folder);
            string ledgerPath=Path.Combine(folder,"portable-sync.db");
            int updated=0,conflicts=0;var conflictRows=new List<object>();
            using(var ledger=new SqliteDatabase(ledgerPath)){
                ledger.Execute("CREATE TABLE IF NOT EXISTS baseline(category TEXT,id TEXT,version INTEGER NOT NULL,fingerprint TEXT NOT NULL,deleted INTEGER NOT NULL,PRIMARY KEY(category,id))");
                foreach(string category in portableCategories){
                    var remote=new Dictionary<string,Dictionary<string,object>>(StringComparer.Ordinal);string cursor="";
                    do{
                        string after=cursor;var response=await Task.Run(()=>Account().Request("workspace/list",new{category,after}));
                        if(!Convert.ToBoolean(response["ok"]))throw new IOException("Workspace download failed.");
                        foreach(var item in (IList)response["records"]){var row=(Dictionary<string,object>)item;string id=Convert.ToString(row["id"]);if(!PortableId(category,id)||Convert.ToString(row["category"])!=category||remote.ContainsKey(id))throw new IOException("Invalid workspace record.");remote.Add(id,row);}
                        object next;cursor=response.TryGetValue("next_cursor",out next)&&next!=null?Convert.ToString(next):"";if(cursor.Length>0&&String.CompareOrdinal(cursor,after)<=0)throw new IOException("Invalid workspace cursor.");
                        if(remote.Count>5000)throw new IOException("Workspace record limit exceeded.");
                    }while(cursor.Length>0);
                    if(closing||Account().AccountId()!=account)throw new IOException("Account changed.");
                    bool audio=category=="announcements"||category=="audio_mixes";var engine=audio?Audio():null;
                    var rows=audio?await engine.OnOwner(()=>engine.PortableAudioRows(category)):PortableRows(library,sermon,category);
                    var local=rows.Select(PortableObject).Where(x=>PortableId(category,Convert.ToString(x["id"]))).ToDictionary(x=>Convert.ToString(x["id"]),x=>x["value"],StringComparer.Ordinal);
                    var baseline=ledger.Query("SELECT id,version,fingerprint,deleted FROM baseline WHERE category=?",category).ToDictionary(x=>x[0],StringComparer.Ordinal);
                    foreach(string id in local.Keys.Union(remote.Keys).Union(baseline.Keys).ToArray()){
                        object value;bool exists=local.TryGetValue(id,out value);Dictionary<string,object> online;bool hasRemote=remote.TryGetValue(id,out online);string[] prior;bool known=baseline.TryGetValue(id,out prior);
                        int version=hasRemote?Convert.ToInt32(online["version"]):0;bool remoteDeleted=!hasRemote||Convert.ToBoolean(online["deleted"]);string lf=exists?PortableFingerprint(value):"",rf=remoteDeleted?"":PortableFingerprint(online["value"]);
                        bool localChanged=known?(exists==(prior[3]=="1")||lf!=prior[2]):exists;
                        bool remoteChanged=known?version!=Int32.Parse(prior[1]):hasRemote;
                        if(exists==!remoteDeleted&&lf==rf){ledger.Execute("INSERT OR REPLACE INTO baseline VALUES(?,?,?,?,?)",category,id,version.ToString(),lf,exists?"0":"1");continue;}
                        if(localChanged&&remoteChanged){
                            if(category==resolutionCategory&&id==resolutionId&&resolutionChoice=="local"){remoteChanged=false;}
                            else if(category==resolutionCategory&&id==resolutionId&&resolutionChoice=="online"){localChanged=false;}
                            else{conflicts++;conflictRows.Add(new{category,id,localDeleted=!exists,onlineDeleted=remoteDeleted,local=exists?PortableClean(value):null,online=remoteDeleted?null:online["value"],version});continue;}
                        }
                        if(remoteChanged){
                            // Re-read local record after network awaits before applying a remote change.
                            var currentRows=audio?await engine.OnOwner(()=>engine.PortableAudioRows(category)):PortableRows(library,sermon,category);var current=currentRows.Select(PortableObject).FirstOrDefault(x=>Convert.ToString(x["id"])==id);
                            if((current!=null)!=exists||(current!=null&&PortableFingerprint(current["value"])!=lf)){conflicts++;continue;}
                            if(audio){await engine.OnOwner(()=>{engine.ApplyPortableAudio(category,id,remoteDeleted?null:online["value"],remoteDeleted,lf);return true;});}else PortableApply(library,sermon,category,id,remoteDeleted?null:online["value"],remoteDeleted);ledger.Execute("INSERT OR REPLACE INTO baseline VALUES(?,?,?,?,?)",category,id,version.ToString(),rf,remoteDeleted?"1":"0");updated++;continue;
                        }
                        if(!localChanged)continue;
                        if(closing||Account().AccountId()!=account)throw new IOException("Account changed.");
                        object clean=exists?PortableClean(value):null;string mutation=Guid.NewGuid().ToString("N");
                        var saved=await Task.Run(()=>Account().Request("workspace/save",new{category,id,base_version=version,mutation_id=mutation,deleted=!exists,value=clean}));
                        if(!Convert.ToBoolean(saved["ok"])){conflicts++;continue;}
                        var record=(Dictionary<string,object>)saved["record"];ledger.Execute("INSERT OR REPLACE INTO baseline VALUES(?,?,?,?,?)",category,id,Convert.ToString(record["version"]),lf,exists?"0":"1");updated++;
                    }
                }
            }
            Post(new{type="workspaceConflicts",records=conflictRows});return "Portable workspace synchronized: "+updated+" changes; "+conflicts+" conflicting records left unchanged on both devices. Media files remain local.";
        }
        private async Task<bool> HandleSuiteMessage(Dictionary<string,object> m){string type=Json.Text(m,"type");if(type=="presentationManage"){await ManagePresentation(m);return true;}
            if(type=="workspaceSync"||type=="workspaceResolve"){
                if(songSyncRunning||setlistSyncRunning){Post(new{type="suiteStatus",message="Another synchronization is running."});return true;}
                songSyncRunning=true;try{Post(new{type="suiteStatus",message="Synchronizing portable workspace…"});string category=type=="workspaceResolve"?Json.Text(m,"category"):null,id=type=="workspaceResolve"?Json.Text(m,"id"):null,choice=type=="workspaceResolve"?Json.Text(m,"choice"):null;if(type=="workspaceResolve"&&(!portableCategories.Contains(category)||String.IsNullOrEmpty(id)||!PortableId(category,id)||(choice!="local"&&choice!="online")))throw new ArgumentException("Invalid conflict resolution.");string result=await SyncPortableWorkspace(category,id,choice);if(!closing){PostSongs();PostSuite();PostSermon();await PostAudio();var engine=Audio();Post(new{type="audioOverlayPresets",presets=await engine.OnOwner(()=>engine.OverlayPresets())});Post(new{type="suiteStatus",message=result});}}catch(Exception error){if(!closing)Post(new{type="suiteStatus",message="Workspace sync stopped. Local records are retained. "+error.Message});}finally{songSyncRunning=false;}return true;
            }
            if(type=="hardwareAssessment"){Post(HardwareSnapshot());return true;}
            if(type=="visualStill"){
                string requestId=Json.Text(m,"requestId"),data="";try{string path=RemoteMediaCachePath(Json.Text(m,"thumbnail"));if(path==null){string source=RemoteMediaCachePath(Json.Text(m,"url"));path=Json.Text(m,"kind")=="video"?await RemoteVideoThumbnail(source):source;}if(path!=null)data=RemoteStillData(path);}catch{ /* Missing/unsupported media gets a clear placeholder on the controller. */ }
                Post(new{type="visualStill",requestId,data});return true;
            }
            if(type=="hardwareReport"){using(var picker=new SaveFileDialog{Title="Export hardware diagnostics",Filter="JSON (*.json)|*.json",FileName="IOWO-hardware-report.json"}){if(picker.ShowDialog(this)==DialogResult.OK){File.WriteAllText(picker.FileName,Json.Encode(new{hardware=HardwareSnapshot(),assessment=m.ContainsKey("assessment")?m["assessment"]:null,createdUtc=DateTime.UtcNow.ToString("o")}));Post(new{type="hardwareReportSaved",message="Hardware report saved."});}}return true;}
            if(type=="suiteInit"){
                Directory.CreateDirectory(Path.Combine(root,".state","render","media"));PostSuite();
                if(performanceTimer==null){performanceTimer=new Timer{Interval=3000};performanceTimer.Tick+=(s,e)=>{using(var process=Process.GetCurrentProcess()){var now=DateTime.UtcNow;var cpu=process.TotalProcessorTime;double percent=100*(cpu-lastCpu).TotalSeconds/Math.Max(.1,(now-lastCpuTime).TotalSeconds)/Environment.ProcessorCount;lastCpu=cpu;lastCpuTime=now;Post(new{type="performance",cpu=Math.Min(100,Math.Max(0,percent)),ram=Math.Round(process.WorkingSet64/1048576.0),cores=Environment.ProcessorCount,totalRam=TotalMemory(),systemMemory=SystemMemoryLoad(),os=WindowsVersion(),gpu="Managed by WebView2; utilization unavailable",version=AppVersion.Current});}};performanceTimer.Start();FormClosed+=(s,e)=>performanceTimer.Dispose();}
                if(!startupSyncAttempted&&Account().AccountName()!=null){startupSyncAttempted=true;BeginStartupSync();}
                return true;
            }
            if(type=="suiteSave"||type=="suiteDelete"){string table=Json.Text(m,"table"),id=Json.Text(m,"id");if(table!="settings"&&table!="lyrics_presets"&&table!="scenes")throw new ArgumentException("Invalid settings category.");if(type=="suiteSave")Songs().PutRecord(table,id,m["value"]);else Songs().RemoveRecord(table,id);PostSuite();return true;}
            if(type=="backgroundCatalogue"){try{PostBackgroundCatalogue();}catch(Exception error){Post(new{type="backgroundDownloadProgress",running=false,message=error.Message,percent=0});}return true;}
            if(type=="backgroundDownloadCancel"){if(backgroundDownloadBusy&&mediaImport!=null)mediaImport.Cancel();return true;}
            if(type=="backgroundDownload"){try{await DownloadBackgrounds(m);}catch(Exception error){Post(new{type="backgroundDownloadProgress",running=false,message=error.Message,percent=0});}return true;}
            if(type!=null&&type.StartsWith("sermonMedia",StringComparison.Ordinal))return await HandleSermonMedia(type,m);
            if(type=="mediaConverter"){if(mediaImport!=null)throw new InvalidOperationException("Finish or cancel the current scan first.");SelectVideoConverter(false);return true;}
            if(type=="announcementMedia"){
                string requestId=Json.Text(m,"requestId"),kind=Json.Text(m,"kind");
                try{
                    if(kind!="image"&&kind!="video")throw new ArgumentException("Choose an image or silent video announcement first.");
                    if(mediaImport!=null)throw new InvalidOperationException("Finish or cancel the current media import first.");
                    string path;using(var picker=new OpenFileDialog{Title=kind=="image"?"Choose announcement image / logo":"Choose silent announcement video",Filter=kind=="image"?"Images|*.png;*.jpg;*.jpeg;*.webp":"Videos|*.mp4;*.webm;*.avi;*.mpeg;*.mpg;*.m4v;*.mov;*.mkv;*.wmv;*.flv;*.ts;*.m2ts;*.mts;*.3gp;*.vob;*.asf",CheckFileExists=true}){
                        if(picker.ShowDialog(this)!=DialogResult.OK){Post(new{type="announcementMediaImported",requestId,cancelled=true});return true;}path=Path.GetFullPath(picker.FileName);
                    }
                    var library=Songs();await ImportFolders(null,new[]{path});
                    if(!ReferenceEquals(library,Songs()))return true;
                    var asset=SettingArray(library,"media").FirstOrDefault(value=>String.Equals(Json.Text(value,"sourcePath"),path,StringComparison.OrdinalIgnoreCase)&&Json.Text(value,"kind")==kind);
                    // Identical files share one library ID, even when imported from different paths.
                    if(asset==null){
                        string contentId=await Task.Run(()=>{using(var hash=SHA256.Create())using(var input=File.OpenRead(path))return BitConverter.ToString(hash.ComputeHash(input)).Replace("-","").ToLowerInvariant();});
                        if(!ReferenceEquals(library,Songs()))return true;
                        asset=SettingArray(library,"media").FirstOrDefault(value=>Json.Text(value,"id")==contentId&&Json.Text(value,"kind")==kind);
                    }
                    if(asset==null)throw new IOException("The selected file could not be imported. Check its format or install the video decoder from Backgrounds.");
                    Post(new{type="announcementMediaImported",requestId,source=Json.Text(asset,"id"),kind});
                }catch(Exception error){Post(new{type="announcementMediaImported",requestId,error=error.Message});}return true;
            }
            if(type=="backgroundImages"){
                if(mediaImport!=null){Post(new{type="mediaImport",running=!sermonMediaBusy,message="Finish or cancel the current media import first."});return true;}
                string[] images;if(SelectBackgroundImages!=null)images=SelectBackgroundImages();else using(var picker=new OpenFileDialog{Title="Add background images",Filter="Images|*.png;*.jpg;*.jpeg;*.webp",Multiselect=true,CheckFileExists=true}){if(picker.ShowDialog(this)!=DialogResult.OK)return true;images=picker.FileNames;}
                if(images==null||images.Length==0)return true;
                if(images.Length>2000||images.Any(file=>!new[]{".png",".jpg",".jpeg",".webp"}.Contains(Path.GetExtension(file).ToLowerInvariant())))throw new IOException("Choose up to 2,000 PNG, JPG or WebP images.");
                await ImportFolders(null,images.Select(Path.GetFullPath).ToArray());return true;
            }
            if(type=="suiteMediaFolder"||type=="mediaRefresh"){
                if(mediaImport!=null){Post(new{type="mediaImport",running=!sermonMediaBusy,message="A media scan is already running."});return true;}
                string folder=null;
                if(type=="suiteMediaFolder"){
                    if(SelectMediaFolder!=null)folder=SelectMediaFolder();else using(var picker=new FolderBrowserDialog{Description="Choose a background folder. Subfolders are included.",ShowNewFolderButton=false}){if(picker.ShowDialog(this)==DialogResult.OK)folder=picker.SelectedPath;}
                    if(String.IsNullOrEmpty(folder)){Post(new{type="mediaImport",running=false,message="Folder selection cancelled."});return true;}
                }
                await ImportFolders(folder);return true;
            }
            if(type=="mediaCancel"){if(mediaImport!=null)mediaImport.Cancel();return true;}
            if(type=="mediaRemoveFolder"){if(mediaImport!=null)throw new InvalidOperationException("Wait for the folder scan to finish, or cancel it first.");var library=Songs();string id=Json.Text(m,"id");var folders=SettingArray(library,"media-folders").Where(x=>Convert.ToString(x["id"])!=id).ToArray();library.PutRecord("settings","media-folders",folders);var kept=new List<Dictionary<string,object>>();foreach(var item in SettingArray(library,"media")){object list;var roots=item.TryGetValue("folders",out list)&&list is IList?((IList)list).Cast<object>().Select(Convert.ToString).ToList():new List<string>{item.ContainsKey("folder")?Convert.ToString(item["folder"]):""};roots.RemoveAll(x=>x==id);if(roots.Count==0)continue;item["folders"]=roots.ToArray();item["folder"]=roots[0];kept.Add(item);}library.PutRecord("settings","media",kept.ToArray());PostSuite();Post(new{type="mediaImport",running=false,message="Folder removed from the library. Original files were not deleted."});return true;}
            if(type=="mediaLocate"){
                if(mediaImport!=null)throw new InvalidOperationException("Finish or cancel the current scan first.");
                using(var picker=new OpenFileDialog{Title="Locate a background file",Filter="Supported media|*.png;*.jpg;*.jpeg;*.webp;*.mp4;*.webm;*.avi;*.mpeg;*.mpg;*.mpe;*.m4v;*.mov;*.mkv;*.wmv;*.flv;*.ts;*.m2ts;*.mts;*.3gp;*.vob;*.asf",CheckFileExists=true}){
                    if(picker.ShowDialog(this)!=DialogResult.OK)return true;
                    var library=Songs();string converter=VideoConverter(library),path=picker.FileName;
                    mediaImport=new System.Threading.CancellationTokenSource();var current=mediaImport;
                    try{
                        Post(new{type="mediaImport",running=true,message="Preparing replacement background..."});
                        var scan=await Task.Run(()=>MediaCatalog.Scan(Path.GetDirectoryName(path),Path.Combine(root,".state","render","media"),null,current.Token,false,converter,new[]{path},text=>PostMediaConversion(current,text)));
                        if(scan.Items.Length==0)throw new IOException(scan.NeedsConverter>0?"This video needs the video decoder. Select Video decoder, then try again.":"That file could not be prepared for playback.");
                        var json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=8*1024*1024};var replacement=json.Deserialize<Dictionary<string,object>>(json.Serialize(scan.Items[0]));string id=Json.Text(m,"id");replacement["id"]=id;var items=SettingArray(library,"media");
                        foreach(var item in items)if(Convert.ToString(item["id"])==id)foreach(string key in new[]{"folder","folders","added"}){object original;if(item.TryGetValue(key,out original))replacement[key]=original;}
                        library.PutRecord("settings","media",items.Select(x=>Convert.ToString(x["id"])==id?replacement:x).ToArray());if(ReferenceEquals(library,Songs()))PostSuite();Post(new{type="mediaImport",running=false,message="Background relinked. Original file preserved."});
                    }catch(OperationCanceledException){Post(new{type="mediaImport",running=false,message="Relink cancelled. Existing background kept."});}
                    catch(Exception error){Post(new{type="mediaImport",running=false,message=error.Message,error=true});}
                    finally{current.Dispose();mediaImport=null;}
                }return true;
            }
            if(type=="mediaThumbnail"||type=="sceneThumbnail"){string id=Json.Text(m,"id"),data=Json.Text(m,"data");if(!System.Text.RegularExpressions.Regex.IsMatch(id,type=="sceneThumbnail"?"^[a-zA-Z0-9_-]{1,100}$":"^[a-f0-9]{64}$")||!data.StartsWith("data:image/jpeg;base64,",StringComparison.Ordinal)||data.Length>100000)throw new ArgumentException("Invalid media thumbnail.");byte[] bytes=Convert.FromBase64String(data.Substring(data.IndexOf(',')+1));using(var stream=new MemoryStream(bytes))using(var image=Image.FromStream(stream)){if(image.Width>512||image.Height>512)throw new ArgumentException("Thumbnail is too large.");image.Save(Path.Combine(root,".state","render","media",(type=="sceneThumbnail"?"scene-":"thumb-")+id+".jpg"),System.Drawing.Imaging.ImageFormat.Jpeg);}return true;}
            if(type=="sceneExport"){using(var picker=new SaveFileDialog{Title="Export scene",Filter="IOWO scene|*.iowo-scene.json",FileName="scene.iowo-scene.json"}){if(picker.ShowDialog(this)==DialogResult.OK)File.WriteAllText(picker.FileName,Json.Encode(m["scene"]),Encoding.UTF8);}return true;}
            if(type=="sceneImport"){using(var picker=new OpenFileDialog{Title="Import scene",Filter="IOWO scene / JSON|*.json",CheckFileExists=true}){if(picker.ShowDialog(this)!=DialogResult.OK)return true;if(new FileInfo(picker.FileName).Length>2*1024*1024)throw new IOException("Scene definition is too large.");var value=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=2*1024*1024}.DeserializeObject(File.ReadAllText(picker.FileName));Post(new{type="sceneImport",scene=value});}return true;}
            if(type=="suiteBackup"){using(var picker=new SaveFileDialog{Title="Back up song database",Filter="SQLite backup|*.db",FileName="IOWO-backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".db",OverwritePrompt=true}){if(picker.ShowDialog(this)!=DialogResult.OK)return true;if(File.Exists(picker.FileName))throw new IOException("Choose a filename that does not already exist.");Songs().Backup(picker.FileName);Post(new{type="suiteStatus",message="Song database backup saved."});}return true;}
            if(type=="suiteSync"||type=="suiteConflicts"||type=="suiteCopyOffline"){
                if(Songs().WorkAccount.Length==0)throw new InvalidOperationException("Connect a church account first.");if(type=="suiteConflicts"){PostSuite();return true;}if(type=="suiteCopyOffline"){Songs().CopyOfflineSetlists();PostSongs();Post(new{type="suiteStatus",message="Offline setlists copied into this account. Sync when ready."});return true;}
                if(setlistSyncRunning||songSyncRunning){Post(new{type="suiteStatus",message="A synchronization is already running."});return true;}setlistSyncRunning=true;songSyncRunning=true;try{var library=Songs();string account=library.WorkAccount;Post(new{type="suiteStatus",message="Synchronizing account setlists…"});await Task.Run(()=>SyncSetlists(library,account));PostSongs();PostSuite();Post(new{type="suiteStatus",message="Setlists synchronized. Any conflicting versions are kept for your review."});}catch(Exception){Post(new{type="suiteStatus",message="Setlist sync could not finish. Offline edits are safely queued; check your connection and retry."});}finally{setlistSyncRunning=false;songSyncRunning=false;}return true;
            }
            if(type=="suiteResolve"){Songs().ResolveSetlist(Songs().WorkAccount,Json.Text(m,"id"),Json.Text(m,"choice")=="online");PostSongs();PostSuite();return true;}
            if(type=="suiteSubmit"){if(songSyncRunning)throw new InvalidOperationException("Wait for the current synchronization to finish.");songSyncRunning=true;try{var submissionLibrary=Songs();
                string account=Account().AccountId(),id=Json.Text(m,"id");var song=submissionLibrary.Get(id);string key=account+":"+id;var pending=submissionLibrary.Records("pending_submissions").Select(x=>new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,object>>(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(x))).FirstOrDefault(x=>Convert.ToString(x["id"])==key);Dictionary<string,object> value;
                if(pending==null){value=new Dictionary<string,object>{{"request_id",Guid.NewGuid().ToString()},{"song",song},{"state","queued"}};submissionLibrary.PutRecord("pending_submissions",key,value);}else{value=(Dictionary<string,object>)pending["value"];if(Json.Encode(value["song"])!=Json.Encode(song)){submissionLibrary.PutRecord("pending_submissions","history-"+Guid.NewGuid().ToString("N"),value);value=new Dictionary<string,object>{{"request_id",Guid.NewGuid().ToString()},{"song",song},{"state","queued"}};submissionLibrary.PutRecord("pending_submissions",key,value);}}
                try{var result=await Task.Run(()=>Account().Request("lyrics/submit",new{request_id=value["request_id"],song=value["song"]}));if(!result.ContainsKey("submission_id"))throw new IOException("Submission was not accepted.");value["submission_id"]=result["submission_id"];value["state"]="pending";submissionLibrary.PutRecord("pending_submissions",key,value);Post(new{type="suiteStatus",message="Song sent for private review. Your local version remains available."});}catch{Post(new{type="suiteStatus",message="Submission is queued on this computer. Retry from the same song when online."});}return true;}finally{songSyncRunning=false;}
            }
            if(type=="suiteSubmissionStatus"){string key=Account().AccountId()+":"+Json.Text(m,"id");var record=Songs().Records("pending_submissions").Select(x=>new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,object>>(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(x))).FirstOrDefault(x=>Convert.ToString(x["id"])==key);if(record==null)throw new ArgumentException("This song has not been submitted.");var value=(Dictionary<string,object>)record["value"];if(!value.ContainsKey("submission_id"))throw new ArgumentException("Submission is queued. Retry it when online.");var result=await Task.Run(()=>Account().Request("lyrics/submission-status",new{submission_id=value["submission_id"]}));Post(new{type="suiteSubmissionResult",result});return true;}
            if(type=="suiteRemoteLink"){if(server==null)throw new InvalidOperationException(networkError);if(!LanConnection.HasNetwork(network.Address,network.Mode))throw new InvalidOperationException("Configure the selected phone network before pairing remotes.");string role=Json.Text(m,"role");if(role!="presentation"&&role!="facebook"&&role!="led")throw new ArgumentException("Choose a remote role.");Post(new{type="suiteRemoteLink",role,url="https://"+network.Address+":"+network.Port+"/remote.html#"+role,certificateUrl="http://"+network.Address+":"+network.CertificatePort+"/"});return true;}
            if(type=="suiteRemoteDevices"){Post(new{type="remoteDevices",devices=server==null?new object[0]:server.RemoteDevices()});return true;}
            if(type=="suiteRemoteRevoke"){string id=Json.Text(m,"id");if(id.Length==0){if(server!=null)server.RevokeRemotes();}else if(server!=null)server.RevokeRemote(id);Post(new{type="remoteDevices",devices=server==null?new object[0]:server.RemoteDevices()});Post(new{type="suiteStatus",message=id.Length==0?"All device access removed. Pair again to reconnect.":"Device access removed. Other paired devices are unchanged."});return true;}
            return false;
        }
        private Task splashLyricsSyncTask;
        private string splashSyncSummary="";
        private void ReportSplashStatus(string message){
            if(closing||splash==null||splash.IsDisposed)return;
            try{
                Action apply=()=>{if(!closing&&splash!=null&&!splash.IsDisposed)splash.Report(splash.Stage,message);};
                if(InvokeRequired)BeginInvoke(apply);else apply();
            }catch{}
        }
        private async Task RunSplashLyricsSyncAsync(){
            if(closing||smoke||songScreenshot)return;
            try{
                if(Account().AccountName()==null)return;
                if(!System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()){
                    splashSyncSummary="Offline mode · Proceeding with local library";
                    ReportSplashStatus(splashSyncSummary);
                    return;
                }
                if(songSyncRunning)return;
                songSyncRunning=true;
                ReportSplashStatus("Checking internet & syncing new lyrics…");
                var library=Songs();
                string accountId=Account().AccountId();
                int uploadedCount=0,queuedReview=0,downloadedCount=0;
                bool offline=false;
                string syncNote="";
                await Task.Run(()=>{
                    // Fast connectivity check first (5s) so truly offline PCs proceed immediately.
                    try{
                        var st=Account().RequestFast("status",new{},5000);
                        if(!st.ContainsKey("ok")||!Convert.ToBoolean(st["ok"])){offline=true;return;}
                    }catch(Exception ex){
                        AppLog.Write(Path.Combine(root,".state","startup.log"),"SplashLyricsSync connectivity check: "+ex.Message);
                        offline=true;
                        return;
                    }
                    // Step 1: Auto-pull newly pushed Master Lyrics first (preserving local edits) so known master songs aren't re-uploaded.
                    try{
                        if(closing||Account().AccountId()!=accountId)return;
                        ReportSplashStatus("Checking Master Lyrics updates…");
                        var known=library.CloudRevisions(accountId);
                        var snapshot=Account().DownloadSongsFast(known,15000,(done,total)=>{
                            if(total>0)ReportSplashStatus("Downloading Master Lyrics ("+done+" / "+total+")…");
                        });
                        if(snapshot!=null&&((snapshot.Downloaded!=null&&snapshot.Downloaded.Length>0)||(snapshot.Catalog!=null&&snapshot.Catalog.Songs.Length<known.Count))){
                            library.ApplyCloud(snapshot,false);
                            downloadedCount=snapshot.Downloaded!=null?snapshot.Downloaded.Length:0;
                        }
                    }catch(Exception ex){
                        AppLog.Write(Path.Combine(root,".state","startup.log"),"SplashLyricsSync download: "+ex.Message);
                        syncNote="Master check skipped";
                    }
                    // Step 2: Auto-upload locally added or edited songs to the user's personal DB + owner review queue.
                    try{
                        if(closing||Account().AccountId()!=accountId)return;
                        var personal=library.PersonalSongRecords().Select(PortableObject).ToArray();
                        var ledger=new Dictionary<string,string>(StringComparer.Ordinal);
                        foreach(var rec in library.Records("sync_queue").Select(PortableObject)){
                            string rid=Convert.ToString(rec["id"]);
                            if(!rid.StartsWith("autoupload:",StringComparison.Ordinal))continue;
                            var val=rec["value"] as Dictionary<string,object>;
                            if(val!=null&&val.ContainsKey("hash"))ledger[rid.Substring("autoupload:".Length)]=Convert.ToString(val["hash"]);
                        }
                        var toUpload=new List<Tuple<string,string,object>>();
                        foreach(var row in personal){
                            string sid=Convert.ToString(row["id"]);
                            object songObj=row["value"];
                            if(String.IsNullOrWhiteSpace(sid)||songObj==null)continue;
                            string hash=PortableFingerprint(songObj);
                            string prev;
                            if(ledger.TryGetValue(sid,out prev)&&prev==hash)continue;
                            toUpload.Add(Tuple.Create(sid,hash,songObj));
                        }
                        for(int i=0;i<toUpload.Count;i+=10){
                            if(closing||Account().AccountId()!=accountId)return;
                            var chunk=toUpload.Skip(i).Take(10).ToList();
                            ReportSplashStatus("Uploading new lyrics ("+Math.Min(i+chunk.Count,toUpload.Count)+" / "+toUpload.Count+")…");
                            var payload=chunk.Select(x=>new{song_id=x.Item1,song=x.Item3}).ToArray();
                            var resp=Account().RequestFast("lyrics/auto-upload",new{songs=payload},15000);
                            if(resp.ContainsKey("ok")&&Convert.ToBoolean(resp["ok"])){
                                if(resp.ContainsKey("saved_personal"))uploadedCount+=Convert.ToInt32(resp["saved_personal"]);
                                if(resp.ContainsKey("queued_review"))queuedReview+=Convert.ToInt32(resp["queued_review"]);
                                HashSet<string> savedSet=null;
                                object rawSaved;
                                if(resp.TryGetValue("saved_ids",out rawSaved)&&rawSaved is IList){
                                    savedSet=new HashSet<string>(((IList)rawSaved).Cast<object>().Select(Convert.ToString),StringComparer.Ordinal);
                                }
                                string stamp=DateTime.UtcNow.ToString("o");
                                foreach(var item in chunk){
                                    if(savedSet!=null&&!savedSet.Contains(item.Item1))continue;
                                    library.PutRecord("sync_queue","autoupload:"+item.Item1,new{hash=item.Item2,uploadedAt=stamp});
                                }
                            }
                        }
                    }catch(Exception ex){
                        AppLog.Write(Path.Combine(root,".state","startup.log"),"SplashLyricsSync upload: "+ex.Message);
                        syncNote=syncNote.Length>0?syncNote+" · Upload retry next launch":"Upload retry next launch";
                    }
                });
                if(closing)return;
                if(offline){
                    splashSyncSummary="Offline mode · Proceeding with local library";
                    ReportSplashStatus(splashSyncSummary);
                    return;
                }
                string summary="";
                if(uploadedCount>0&&downloadedCount>0)summary="Lyrics synced · Uploaded "+uploadedCount+" personal, downloaded "+downloadedCount+" Master songs";
                else if(uploadedCount>0)summary="Lyrics synced · Uploaded "+uploadedCount+" new song(s) to Personal DB"+(queuedReview>0?" ("+queuedReview+" for review)":"");
                else if(downloadedCount>0)summary="Lyrics synced · Downloaded "+downloadedCount+" new Master song(s)";
                else if(syncNote.Length>0)summary="Online · "+syncNote;
                else summary="Lyrics up to date · Enjoy a few tips, or continue now.";
                splashSyncSummary=summary;
                ReportSplashStatus(summary);
                if(rendererReady){
                    if(downloadedCount>0)PostSongs();
                    if(uploadedCount>0||downloadedCount>0)Post(new{type="suiteStatus",message=summary});
                }
            }catch(Exception){
                splashSyncSummary="Offline mode · Proceeding with local library";
                ReportSplashStatus(splashSyncSummary);
            }finally{
                songSyncRunning=false;
            }
        }
        private async void BeginStartupSync(){try{for(int wait=0;wait<8&&songSyncRunning;wait++)await Task.Delay(1500);await Task.Delay(1500);if(closing||songSyncRunning)return;setlistSyncRunning=true;songSyncRunning=true;var library=Songs();string account=library.WorkAccount;var setlistTask=Task.Run(()=>SyncSetlists(library,account));if(await Task.WhenAny(setlistTask,Task.Delay(8000))!=setlistTask){if(!closing)Post(new{type="suiteStatus",message="Slow connection. Proceeding offline with local library; sync manually later if needed."});return;}await setlistTask;if(!closing){PostSongs();PostSuite();}var wsTask=SyncPortableWorkspace();if(await Task.WhenAny(wsTask,Task.Delay(10000))==wsTask){string wsMsg=await wsTask;if(!closing){PostSongs();PostSuite();PostSermon();await PostAudio();Post(new{type="suiteStatus",message="Account setlists, scenes, verse lists, and saved designs are synced. "+wsMsg});}}else{if(!closing)Post(new{type="suiteStatus",message="Setlists synced. Slow connection for workspace sync — proceeding offline with local scenes and verse lists."});}}catch(Exception){if(!closing)Post(new{type="suiteStatus",message="Working offline. Saved songs, scenes, verse lists, and setlists remain available; sync when connected."});}finally{setlistSyncRunning=false;songSyncRunning=false;}}
        private void SyncSetlists(SongLibrary library,string account){Account().Check();if(Account().AccountId()!=account)throw new InvalidOperationException("Account changed.");var incoming=new List<Dictionary<string,object>>();string cursor="";var seen=new HashSet<string>();do{var result=Account().Request("setlists/list",new{after=cursor});if(!result.ContainsKey("ok")||!Convert.ToBoolean(result["ok"]))throw new IOException("Setlist list failed.");foreach(var item in (IList)result["setlists"])incoming.Add((Dictionary<string,object>)item);object next;cursor=result.TryGetValue("next_cursor",out next)&&next!=null?Convert.ToString(next):"";if(cursor.Length>0&&!seen.Add(cursor))throw new IOException("Repeated cursor.");if(incoming.Count>2500)throw new IOException("Too many setlists.");}while(cursor.Length>0);

            var json=new System.Web.Script.Serialization.JavaScriptSerializer();foreach(var pending in library.SetlistOutbox(account)){var sent=json.Deserialize<Dictionary<string,object>>(json.Serialize(pending));var response=Account().Request("setlists/save",pending);if(response.ContainsKey("ok")&&Convert.ToBoolean(response["ok"]))library.ReceiveSetlist(account,(Dictionary<string,object>)response["setlist"],Convert.ToString(sent["mutation_id"]));else if(response.ContainsKey("current")&&response["current"] is Dictionary<string,object>)library.ReceiveSetlist(account,(Dictionary<string,object>)response["current"],"conflict");else throw new IOException("Setlist was not accepted.");}foreach(var remote in incoming)library.ReceiveSetlist(account,remote);
        }
        // Dedicated media index; content-addressed playback copies are shared only at filesystem level.
        private async Task<bool> HandleSermonMedia(string type,Dictionary<string,object> m){
            var library=Songs();
            if(type=="sermonMediaPadFile"){
                int pad=Convert.ToInt32(m["pad"]);if(pad<0||pad>=12)throw new ArgumentException("Choose a sound pad.");
                string source=null;
                if(SelectSoundPadFile!=null)source=SelectSoundPadFile();else using(var picker=new OpenFileDialog{Title="Choose sound effect",Filter="Audio files|*.wav;*.mp3;*.ogg;*.m4a;*.aac;*.flac",CheckFileExists=true})if(picker.ShowDialog(this)==DialogResult.OK)source=picker.FileName;
                if(source==null)return true;
                string extension=Path.GetExtension(source).ToLowerInvariant();if(!new[]{".wav",".mp3",".ogg",".m4a",".aac",".flac"}.Contains(extension))throw new IOException("Choose a supported audio file.");
                if(new FileInfo(source).Length>100L*1024*1024)throw new IOException("Sound effects must be smaller than 100 MB.");
                string folder=Path.Combine(root,".state","render","sound-pads");Directory.CreateDirectory(folder);
                string input=source,filename=await Task.Run(()=>{string key;using(var hash=System.Security.Cryptography.SHA256.Create())using(var file=File.OpenRead(input))key=BitConverter.ToString(hash.ComputeHash(file)).Replace("-","").ToLowerInvariant();string name=key+extension,destination=Path.Combine(folder,name);if(!File.Exists(destination))File.Copy(input,destination);return name;});
                Post(new{type="soundPadFile",pad,name=Path.GetFileNameWithoutExtension(source),url="https://studio.iowo.local/sound-pads/"+filename});return true;
            }
            if(mediaImport!=null){Post(new{type="sermonMediaImport",running=sermonMediaBusy,message="Wait for the current media scan, or cancel it first."});return true;}
            if(type=="sermonMediaConverter"){
                SelectVideoConverter(true);return true;
            }
            var folders=SettingArray(library,"sermon-media-folders").ToList();var previous=SettingArray(library,"sermon-media");var excluded=new HashSet<string>(SettingArray(library,"sermon-media-excluded").Select(x=>Convert.ToString(x["id"])));
            if(type=="sermonMediaDelete"){
                string id=Json.Text(m,"id");if(!previous.Any(item=>Convert.ToString(item["id"])==id))return true;
                excluded.Add(id);library.PutRecord("settings","sermon-media-excluded",excluded.Select(value=>new{id=value}).ToArray());
                library.PutRecord("settings","sermon-media",previous.Where(item=>Convert.ToString(item["id"])!=id).ToArray());
                PostSuite();Post(new{type="sermonMediaImport",running=false,message="Media removed from library. Original files and saved scene copies are retained."});return true;
            }
            if(type=="sermonMediaRemoveFolder"){
                string id=Json.Text(m,"id");folders.RemoveAll(f=>Convert.ToString(f["id"])==id);var kept=new List<Dictionary<string,object>>();foreach(var item in previous){var ids=MediaRoots(item);ids.Remove(id);if(ids.Count==0)continue;item["folders"]=ids.ToArray();item["folder"]=ids.First();kept.Add(item);}library.PutRecord("settings","sermon-media-folders",folders.ToArray());library.PutRecord("settings","sermon-media",kept.ToArray());PostSuite();Post(new{type="sermonMediaImport",running=false,message="Removed from Media. Original files and cached live scenes remain."});return true;
            }
            string selectedId=null,preparingId=null;Dictionary<string,object> preparing=null;
            string quality=Json.Text(m,"quality");if(quality!="original"&&quality!="4k"&&quality!="1080p")quality=MediaPlaybackQuality(library);
            var explicitFiles=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var workFolders=folders;
            if(type=="sermonMediaPrepare"){
                preparingId=Json.Text(m,"id");preparing=previous.FirstOrDefault(item=>Json.Text(item,"id")==preparingId&&Json.Text(item,"kind")=="video");
                if(preparing==null)throw new IOException("Select a video in Media first.");
                string source=Json.Text(preparing,"sourcePath");
                if(!File.Exists(source)){string original=Json.Text(preparing,"originalUrl");if(original.StartsWith("https://studio.iowo.local/media/",StringComparison.Ordinal))source=Path.Combine(root,".state","render","media",Path.GetFileName(new Uri(original).AbsolutePath));}
                if(!File.Exists(source))throw new IOException("The original video is unavailable. Reconnect its folder before changing quality.");
                selectedId="selected-media";workFolders=new List<Dictionary<string,object>>{new Dictionary<string,object>{{"id",selectedId},{"paths",new[]{source}}}};
            }else if(type=="sermonMediaFolder"){
                string folder=null;if(SelectMediaFolder!=null)folder=SelectMediaFolder();else using(var picker=new FolderBrowserDialog{Description="Choose a video, music or image folder. Subfolders are included.",ShowNewFolderButton=false})if(picker.ShowDialog(this)==DialogResult.OK)folder=picker.SelectedPath;
                if(String.IsNullOrEmpty(folder))return true;folder=Path.GetFullPath(folder);selectedId=MediaCatalog.Hash(folder.ToUpperInvariant());if(!folders.Any(f=>Convert.ToString(f["id"])==selectedId))folders.Add(new Dictionary<string,object>{{"id",selectedId},{"name",Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar))},{"path",folder}});
            }else if(type=="sermonMediaFiles"){
                string[] paths;if(m.ContainsKey("uploadedPath"))paths=new[]{Json.Text(m,"uploadedPath")};else using(var picker=new OpenFileDialog{Title="Import media",Filter="Video, music and images|*.mp3;*.wav;*.m4a;*.aac;*.flac;*.ogg;*.opus;*.wma;*.aif;*.aiff;*.png;*.jpg;*.jpeg;*.webp;*.mp4;*.webm;*.avi;*.mpeg;*.mpg;*.mpe;*.m4v;*.mov;*.mkv;*.wmv;*.flv;*.ts;*.m2ts;*.mts;*.3gp;*.vob;*.asf",Multiselect=true,CheckFileExists=true}){if(picker.ShowDialog(this)!=DialogResult.OK)return true;paths=picker.FileNames;}foreach(string path in paths)explicitFiles.Add(Path.GetFullPath(path));
                selectedId="individual-files";var entry=folders.FirstOrDefault(f=>Convert.ToString(f["id"])==selectedId);if(entry==null){entry=new Dictionary<string,object>{{"id",selectedId},{"name","Imported files"},{"path",""},{"paths",new string[0]}};folders.Add(entry);}var all=((IList)entry["paths"]).Cast<object>().Select(Convert.ToString).Concat(paths.Select(Path.GetFullPath)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();if(all.Length>2000)throw new IOException("Choose at most 2,000 media files.");entry["paths"]=all;
            }else if(type!="sermonMediaRefresh")return false;
            if(workFolders.Count==0){Post(new{type="sermonMediaImport",running=false,message="Add media files or folders first."});return true;}
            string ffmpeg=VideoConverter(library);
            sermonMediaBusy=true;mediaImport=new System.Threading.CancellationTokenSource();var current=mediaImport;var cancellation=current.Token;
            Post(new{type="sermonMediaImport",running=true,message="Finding media files..."});
            try{
                var merged=previous.ToDictionary(x=>Convert.ToString(x["id"]),x=>x);
                var serializer=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=8*1024*1024};
                var imported=new HashSet<string>();int skipped=0,needs=0,failed=0;
                string destination=Path.Combine(root,".state","render","media");
                // Keep folder registrations and each finished asset across cancellation/restart.
                library.PutRecord("settings","sermon-media-folders",folders.ToArray());
                if(ReferenceEquals(library,Songs()))PostSuite();
                Action<MediaImportProgress> report=progress=>{
                    if(closing||!IsHandleCreated)return;
                    try{BeginInvoke((Action)(()=>{if(ReferenceEquals(mediaImport,current))Post(new{type="sermonMediaImport",running=true,progress,ready=imported.Count,message=progress.file+" · "+progress.stage+" · "+progress.elapsedSeconds+"s"});}));}catch(InvalidOperationException){}
                };
                foreach(var folder in workFolders){
                    string id=Convert.ToString(folder["id"]);if(selectedId!=null&&id!=selectedId)continue;
                    var groups=new List<Tuple<string,string[]>>();
                    if(id=="individual-files"||preparingId!=null){foreach(var group in ((IList)folder["paths"]).Cast<object>().Select(Convert.ToString).Where(File.Exists).GroupBy(Path.GetDirectoryName,StringComparer.OrdinalIgnoreCase))groups.Add(Tuple.Create(group.Key,group.ToArray()));}
                    else{string directory=Convert.ToString(folder["path"]);if(Directory.Exists(directory))groups.Add(Tuple.Create(directory,(string[])null));else skipped++;}
                    Action<object> ready=item=>{
                        Action publish=()=>{
                            var value=serializer.Deserialize<Dictionary<string,object>>(serializer.Serialize(item));string assetId=Convert.ToString(value["id"]);
                            if(preparingId!=null&&assetId!=preparingId)throw new IOException("The original video has changed. Import the changed file before preparing another quality.");
                            if(excluded.Contains(assetId)){if(type=="sermonMediaFiles"&&explicitFiles.Contains(Convert.ToString(value["sourcePath"])))excluded.Remove(assetId);else return;}
                            if(!merged.ContainsKey(assetId)&&merged.Count>=2000)throw new IOException("The media library supports up to 2,000 entries.");
                            Dictionary<string,object> old;var ids=merged.TryGetValue(assetId,out old)?MediaRoots(old):new HashSet<string>();if(preparingId==null)ids.Add(id);
                            if(old!=null&&String.IsNullOrEmpty(Json.Text(value,"originalUrl"))&&!String.IsNullOrEmpty(Json.Text(old,"originalUrl")))value["originalUrl"]=old["originalUrl"];
                            if(preparing!=null)value["sourcePath"]=preparing["sourcePath"];
                            value["folders"]=ids.ToArray();value["folder"]=ids.FirstOrDefault()??"";merged[assetId]=value;imported.Add(assetId);
                            library.PutRecord("settings","sermon-media",merged.Values.ToArray());
                            library.PutRecord("settings","sermon-media-excluded",excluded.Select(entry=>new{id=entry}).ToArray());
                            if(ReferenceEquals(library,Songs()))PostSuite();
                        };
                        if(closing||!IsHandleCreated)return;
                        if(InvokeRequired)Invoke(publish);else publish();
                    };
                    foreach(var group in groups){
                        var scan=await Task.Run(()=>MediaCatalog.Scan(group.Item1,destination,null,cancellation,true,ffmpeg,group.Item2,null,report,ready,quality,preparingId!=null&&quality!="original"));
                        skipped+=scan.Skipped;needs+=scan.NeedsConverter;failed+=scan.ConversionFailures;
                    }
                }
                cancellation.ThrowIfCancellationRequested();
                foreach(var item in merged.Values){string file=Path.GetFileName(new Uri(Convert.ToString(item["url"])).AbsolutePath);item["missing"]=!File.Exists(Path.Combine(destination,file));}
                library.PutRecord("settings","sermon-media",merged.Values.ToArray());if(ReferenceEquals(library,Songs()))PostSuite();
                Post(new{type="sermonMediaImport",running=false,status="complete",ready=imported.Count,message=imported.Count+" media files ready. "+(needs>0?needs+" need FFmpeg (choose Decoder, then Refresh). ":"")+(failed>0?failed+" conversions failed. ":"")+(skipped>0?skipped+" unavailable or oversized files skipped.":"")});
                if(preparingId!=null&&imported.Contains(preparingId))Post(new{type="sermonMediaPrepared",id=preparingId});
            }catch(OperationCanceledException){Post(new{type="sermonMediaImport",running=false,status="cancelled",message="Import cancelled. Completed files remain in Media."});}
            catch(Exception error){Post(new{type="sermonMediaImport",running=false,status="error",message="Media import failed: "+error.Message+". Completed files remain in Media."});if(m.ContainsKey("uploadedPath"))throw;}
            finally{current.Dispose();mediaImport=null;sermonMediaBusy=false;}return true;

        }
        private static HashSet<string> MediaRoots(Dictionary<string,object> item){object values;return item.TryGetValue("folders",out values)&&values is IList?new HashSet<string>(((IList)values).Cast<object>().Select(Convert.ToString)):new HashSet<string>(item.ContainsKey("folder")?new[]{Convert.ToString(item["folder"])}:new string[0]);}
        private static string MediaPlaybackQuality(SongLibrary library){
            var json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=8*1024*1024};foreach(var raw in library.Records("settings")){var record=json.Deserialize<Dictionary<string,object>>(json.Serialize(raw));if(Json.Text(record,"id")!="mediaImportQuality")continue;string quality=Convert.ToString(record["value"]);return quality=="4k"||quality=="1080p"?quality:"original";}return "original";
        }
        private bool sermonMediaBusy;
        private bool backgroundDownloadBusy;
        private void PostBackgroundCatalogue(OnlineBackgroundCatalog catalog=null,bool refreshLive=true){
            var current=catalog??BackgroundDownloads.Current(root);var library=Songs();var downloads=SettingArray(library,"background-downloads");var media=SettingArray(library,"media");
            Post(new{type="backgroundCatalogue",updatedUtc=current.updatedUtc,items=current.items.Select(item=>new{id=item.id,name=item.name,size=item.size,kind=item.kind,downloaded=downloads.Any(d=>Convert.ToString(d["id"])==item.id&&Convert.ToString(d["modified"])==item.modified&&media.Any(asset=>Convert.ToString(asset["id"])==Convert.ToString(d["assetId"])&&File.Exists(Path.Combine(root,".state","render","media",Path.GetFileName(new Uri(Convert.ToString(asset["url"])).AbsolutePath)))))}).ToArray()});
            if(refreshLive){
                Task.Run(async()=>{
                    try{
                        var fresh=await BackgroundDownloads.RefreshLiveAsync(root).ConfigureAwait(false);
                        if(!closing&&IsHandleCreated&&fresh!=null&&!ReferenceEquals(fresh,current))BeginInvoke((Action)(()=>PostBackgroundCatalogue(fresh,false)));
                    }catch{}
                });
            }
        }
        private async Task DownloadBackgrounds(Dictionary<string,object> message){
            if(mediaImport!=null){Post(new{type="backgroundDownloadProgress",running=false,message="Finish or cancel the current media job first.",percent=0});return;}
            var catalog=BackgroundDownloads.Current(root);object raw;if(!message.TryGetValue("ids",out raw)||!(raw is IList))throw new ArgumentException("Select backgrounds to download.");
            var ids=((IList)raw).Cast<object>().Select(Convert.ToString).Distinct().ToArray();if(ids.Length<1||ids.Length>2000||ids.Any(id=>!catalog.items.Any(item=>item.id==id)))throw new ArgumentException("Choose backgrounds from the library.");
            var library=Songs();var selected=catalog.items.Where(item=>ids.Contains(item.id)).ToArray();
            mediaImport=new System.Threading.CancellationTokenSource();var current=mediaImport;var cancellation=current.Token;backgroundDownloadBusy=true;int complete=0,failed=0;DateTime last=DateTime.MinValue;
            Action<string,int> progress=(text,percent)=>{if(!closing&&IsHandleCreated)try{BeginInvoke((Action)(()=>{if(ReferenceEquals(mediaImport,current))Post(new{type="backgroundDownloadProgress",running=true,message=text,percent});}));}catch(InvalidOperationException){}};
            try{
                Post(new{type="backgroundDownloadProgress",running=true,message="Starting selected background downloads...",percent=0});
                foreach(var item in selected){
                    cancellation.ThrowIfCancellationRequested();if(!ReferenceEquals(library,Songs()))throw new OperationCanceledException();
                    try{
                        string file=await BackgroundDownloads.Download(item,Path.Combine(root,".state","downloads","backgrounds"),(received,total)=>{if((DateTime.UtcNow-last).TotalMilliseconds<250&&received<total)return;last=DateTime.UtcNow;progress("Downloading "+(complete+failed+1)+" / "+selected.Length+": "+item.name+" · "+(100*received/Math.Max(1,total))+"%",(int)(100.0*(complete+failed+(double)received/Math.Max(1,total))/selected.Length));},cancellation);
                        var scan=await Task.Run(()=>MediaCatalog.Scan(Path.GetDirectoryName(file),Path.Combine(root,".state","render","media"),null,cancellation,false,VideoConverter(library),new[]{file},text=>progress(text,(int)(100.0*(complete+failed)/selected.Length))));
                        cancellation.ThrowIfCancellationRequested();if(!ReferenceEquals(library,Songs()))throw new OperationCanceledException();
                        if(scan.Items.Length!=1)throw new IOException(scan.NeedsConverter>0?"Select the video decoder in Settings to prepare this format.":"This video could not be prepared for playback.");
                        var json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=8*1024*1024};var value=json.Deserialize<Dictionary<string,object>>(json.Serialize(scan.Items[0]));value["name"]=item.name;value["cloudId"]=item.id;string assetId=Convert.ToString(value["id"]),folderId="online:"+catalog.folderId;
                        var media=SettingArray(library,"media").ToDictionary(v=>Convert.ToString(v["id"]),v=>v);Dictionary<string,object> existing;var folders=media.TryGetValue(assetId,out existing)?MediaRoots(existing):new HashSet<string>();folders.Add(folderId);if(existing!=null)value=existing;value["folders"]=folders.ToArray();if(!value.ContainsKey("folder"))value["folder"]=folderId;media[assetId]=value;library.PutRecord("settings","media",media.Values.ToArray());
                        var roots=SettingArray(library,"media-folders").ToList();if(!roots.Any(f=>Convert.ToString(f["id"])==folderId))roots.Add(new Dictionary<string,object>{{"id",folderId},{"path",Path.Combine(root,".state","downloads","backgrounds")},{"name","Downloaded backgrounds"}});library.PutRecord("settings","media-folders",roots.ToArray());
                        var saved=SettingArray(library,"background-downloads").Where(d=>Convert.ToString(d["id"])!=item.id).ToList();saved.Add(new Dictionary<string,object>{{"id",item.id},{"assetId",assetId},{"modified",item.modified},{"size",item.size}});library.PutRecord("settings","background-downloads",saved.ToArray());complete++;PostSuite();
                    }catch(OperationCanceledException){throw;}catch(Exception error){failed++;progress(item.name+": "+error.Message,(int)(100.0*(complete+failed)/selected.Length));}
                }
                Post(new{type="backgroundDownloadProgress",running=false,message=complete+" backgrounds downloaded and ready."+(failed>0?" "+failed+" failed. Select them again to retry.":""),percent=100});
            }catch(OperationCanceledException){Post(new{type="backgroundDownloadProgress",running=false,message="Download cancelled. "+complete+" completed backgrounds were kept; select remaining files to retry.",percent=(int)(100.0*(complete+failed)/selected.Length)});}
            finally{current.Dispose();mediaImport=null;backgroundDownloadBusy=false;}
        }
        private System.Threading.CancellationTokenSource mediaImport;
        internal Func<string> SelectMediaFolder=null;
        internal Func<string> SelectSoundPadFile=null;
        internal Func<string[]> SelectBackgroundImages=null;
        private static Dictionary<string,object>[] SettingArray(SongLibrary library,string id){var json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=8*1024*1024};foreach(var raw in library.Records("settings")){var record=json.Deserialize<Dictionary<string,object>>(json.Serialize(raw));if(Convert.ToString(record["id"])!=id)continue;var values=record["value"] as IList;if(values==null)return new Dictionary<string,object>[0];return values.Cast<object>().Select(x=>(Dictionary<string,object>)x).ToArray();}return new Dictionary<string,object>[0];}
        private object[] IndexMedia(string folder){return MediaCatalog.Scan(folder,Path.Combine(root,".state","render","media")).Items;}
        private string VideoConverter(SongLibrary library){
            foreach(string key in new[]{"media-ffmpeg","sermon-ffmpeg"}){var saved=SettingArray(library,key).FirstOrDefault();if(saved!=null&&saved.ContainsKey("path")){string file=MediaCatalog.FindConverter(root,Convert.ToString(saved["path"]));if(file!=null)return file;}}
            return MediaCatalog.FindConverter(root);
        }
        private void SelectVideoConverter(bool sermon){
            using(var picker=new OpenFileDialog{Title="Select the FFmpeg video decoder for Backgrounds and Sermon Media",Filter="FFmpeg executable|ffmpeg.exe",CheckFileExists=true,Multiselect=false}){
                if(picker.ShowDialog(this)!=DialogResult.OK)return;
                if(!String.Equals(Path.GetFileName(picker.FileName),"ffmpeg.exe",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Choose ffmpeg.exe from a trusted FFmpeg installation.");
                Songs().PutRecord("settings","media-ffmpeg",new[]{new{path=Path.GetFullPath(picker.FileName)}});PostSuite();
                Post(new{type=sermon?"sermonMediaImport":"mediaImport",running=false,message="Video decoder selected. Click Refresh to prepare older videos. Original files are preserved."});
            }
        }
        private void PostMediaConversion(System.Threading.CancellationTokenSource current,string text){
            if(!closing&&IsHandleCreated)try{BeginInvoke((Action)(()=>{if(ReferenceEquals(mediaImport,current))Post(new{type="mediaImport",running=true,message=text});}));}catch(InvalidOperationException){}
        }
        private async Task ImportFolders(string added,string[] imageFiles=null){
            var library=Songs();var folders=SettingArray(library,"media-folders").ToList();
            if(added!=null){string path=Path.GetFullPath(added),id=MediaCatalog.Hash(path.ToUpperInvariant());if(!folders.Any(x=>Convert.ToString(x["id"])==id))folders.Add(new Dictionary<string,object>{{"id",id},{"path",path},{"name",Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar))}});}
            if(imageFiles!=null){var images=folders.FirstOrDefault(f=>Convert.ToString(f["id"])=="background-image-files");if(images==null){images=new Dictionary<string,object>{{"id","background-image-files"},{"path",""},{"name","Imported images"},{"paths",new string[0]}};folders.Add(images);}var paths=((IList)images["paths"]).Cast<object>().Select(Convert.ToString).Concat(imageFiles).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();if(paths.Length>2000)throw new IOException("The background image list supports up to 2,000 files.");images["paths"]=paths;}
            if(folders.Count==0){Post(new{type="mediaImport",running=false,message="Add a background folder first."});return;}
            string converter=VideoConverter(library),destination=Path.Combine(root,".state","render","media");
            mediaImport=new System.Threading.CancellationTokenSource();var currentImport=mediaImport;var cancellation=mediaImport.Token;
            Post(new{type="mediaImport",running=true,message="Scanning folders. Older videos will be prepared for playback; originals are preserved."});
            try{
                var previous=SettingArray(library,"media");var json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=8*1024*1024};var merged=previous.ToDictionary(x=>Convert.ToString(x["id"]),x=>x);
                int found=0,skipped=0,needs=0,failed=0;DateTime last=DateTime.MinValue;
                foreach(var folder in folders){
                    if(added!=null&&!String.Equals(Path.GetFullPath(added),Convert.ToString(folder["path"]),StringComparison.OrdinalIgnoreCase))continue;
                    if(imageFiles!=null&&Convert.ToString(folder["id"])!="background-image-files")continue;
                    var groups=new List<Tuple<string,string[]>>();object explicitPaths;
                    if(folder.TryGetValue("paths",out explicitPaths)&&explicitPaths is IList){var all=((IList)explicitPaths).Cast<object>().Select(Convert.ToString).ToArray();skipped+=all.Count(path=>!File.Exists(path));foreach(var group in all.Where(File.Exists).GroupBy(Path.GetDirectoryName,StringComparer.OrdinalIgnoreCase))groups.Add(Tuple.Create(group.Key,group.ToArray()));}
                    else groups.Add(Tuple.Create(Convert.ToString(folder["path"]),(string[])null));
                    foreach(var group in groups){
                    var scan=await Task.Run(()=>MediaCatalog.Scan(group.Item1,destination,(examined,indexed)=>{if((DateTime.UtcNow-last).TotalMilliseconds<400)return;last=DateTime.UtcNow;PostMediaConversion(currentImport,"Scanning: "+examined+" files checked, "+indexed+" backgrounds ready.");},cancellation,false,converter,group.Item2,text=>PostMediaConversion(currentImport,text)));
                    found+=scan.Items.Length;skipped+=scan.Skipped;needs+=scan.NeedsConverter;failed+=scan.ConversionFailures;
                    foreach(var item in scan.Items){
                        var value=json.Deserialize<Dictionary<string,object>>(json.Serialize(item));string assetId=Convert.ToString(value["id"]);Dictionary<string,object> old;var roots=new HashSet<string>();
                        if(merged.TryGetValue(assetId,out old)){object prior;if(old.TryGetValue("folders",out prior)&&prior is IList)foreach(var rootId in (IList)prior)roots.Add(Convert.ToString(rootId));else if(old.ContainsKey("folder"))roots.Add(Convert.ToString(old["folder"]));if(old.ContainsKey("cloudId")){value["cloudId"]=old["cloudId"];value["name"]=old["name"];}}
                        roots.Add(Convert.ToString(folder["id"]));value["folder"]=Convert.ToString(folder["id"]);value["folders"]=roots.ToArray();merged[assetId]=value;
                    }
                    }
                }
                cancellation.ThrowIfCancellationRequested();if(merged.Count>2000)throw new IOException("This workspace supports up to 2,000 indexed backgrounds.");
                foreach(var asset in merged.Values){string file=Path.GetFileName(new Uri(Convert.ToString(asset["url"])).AbsolutePath);asset["missing"]=!File.Exists(Path.Combine(destination,file));}
                library.PutRecord("settings","media",merged.Values.ToArray());library.PutRecord("settings","media-folders",folders.ToArray());if(ReferenceEquals(library,Songs()))PostSuite();
                string message=found+" backgrounds ready. "+(needs>0?needs+" older videos need the video decoder. Choose Video decoder, then Refresh. ":"")+(failed>0?failed+" videos could not be converted. ":"")+(skipped>0?skipped+" unavailable or oversized files skipped.":"");
                if(found==0&&needs==0&&failed==0)message="No supported backgrounds found. Choose an image or video folder; subfolders are included.";
                Post(new{type="mediaImport",running=false,message});
            }catch(OperationCanceledException){Post(new{type="mediaImport",running=false,message="Folder scan cancelled. Your library was kept. Prepared copies can be reused on Refresh."});}
            catch(Exception error){Post(new{type="mediaImport",running=false,message="Could not add folder: "+error.Message,error=true});}
            finally{currentImport.Dispose();mediaImport=null;}
        }
        // Approved Presentation remotes manage only these local content records.
        private static Dictionary<string,object> RemoteObject(object value){var serializer=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=1048576};return serializer.Deserialize<Dictionary<string,object>>(serializer.Serialize(value));}
        private static string RemoteRevision(object value){if(value==null)return "";using(var hash=SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(Json.Encode(value))));}
        private static void CheckRemoteRevision(object value,Dictionary<string,object> request){if(RemoteRevision(value)!=Json.Text(request,"revision"))throw new InvalidOperationException("This item changed on another controller. Reopen it before saving.");}
        private string RemoteMediaCachePath(string url){Uri uri;if(!Uri.TryCreate(url,UriKind.Absolute,out uri)||uri.Scheme!="https"||uri.Host!="studio.iowo.local")return null;string basePath=Path.GetFullPath(Path.Combine(root,".state","render"))+Path.DirectorySeparatorChar,path=Path.GetFullPath(Path.Combine(basePath,Uri.UnescapeDataString(uri.AbsolutePath).TrimStart('/').Replace('/',Path.DirectorySeparatorChar)));return path.StartsWith(basePath,StringComparison.OrdinalIgnoreCase)&&File.Exists(path)?path:null;}
        private static string RemoteStillData(string path){using(var source=Image.FromFile(path))using(var bitmap=new Bitmap(320,180))using(var graphics=Graphics.FromImage(bitmap))using(var stream=new MemoryStream()){graphics.Clear(Color.Black);graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;double scale=Math.Min(320.0/source.Width,180.0/source.Height);int width=(int)(source.Width*scale),height=(int)(source.Height*scale);graphics.DrawImage(source,(320-width)/2,(180-height)/2,width,height);bitmap.Save(stream,System.Drawing.Imaging.ImageFormat.Jpeg);return "data:image/jpeg;base64,"+Convert.ToBase64String(stream.ToArray());}}
        private async Task<string> RemoteVideoThumbnail(string source){
            string converter=VideoConverter(Songs());if(source==null||converter==null)return null;
            string key;using(var sha=SHA256.Create())key=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(source+File.GetLastWriteTimeUtc(source).Ticks))).Replace("-","");string folder=Path.Combine(root,".state","render","media"),destination=Path.Combine(folder,"remote-thumb-"+key+".jpg");if(File.Exists(destination))return destination;Directory.CreateDirectory(folder);
            return await Task.Run(()=>{string stage=Path.Combine(folder,"remote-thumb-"+Guid.NewGuid().ToString("N")+".jpg");try{
                var info=new ProcessStartInfo(converter,"-nostdin -hide_banner -loglevel error -y -i "+QuoteArgument(source)+" -frames:v 1 -vf \"scale=320:180:force_original_aspect_ratio=decrease,pad=320:180:(ow-iw)/2:(oh-ih)/2\" -an -threads 1 "+QuoteArgument(stage)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
                using(var process=Process.Start(info)){var errors=process.StandardError.ReadToEndAsync();if(!process.WaitForExit(8000)){try{process.Kill();process.WaitForExit(2000);}catch{}return null;}if(process.ExitCode!=0||!File.Exists(stage))return null;}
                try{File.Move(stage,destination);}catch(IOException){if(!File.Exists(destination))throw;}return destination;
            }catch{return null;}finally{if(File.Exists(stage))try{File.Delete(stage);}catch(IOException){}}});
        }

        private async Task ManagePresentation(Dictionary<string,object> message){
            string remoteId=Json.Text(message,"remoteId");if(server==null||!server.PresentationRemote(remoteId))return;
            var request=message.ContainsKey("request")?message["request"] as Dictionary<string,object>:null;if(request==null)return;
            string id=Json.Text(request,"id"),op=Json.Text(request,"op"),item=Json.Text(request,"item");object result=null;
            try{
                var library=Songs();
                if(op=="songs"){
                    var all=library.List("","","").Select(RemoteObject).ToArray();var rows=library.List(Json.Text(request,"query"),Json.Text(request,"language"),Json.Text(request,"artist"));int offset=0;int.TryParse(Json.Text(request,"offset"),out offset);offset=Math.Max(0,offset);
                    result=new{items=rows.Skip(offset).Take(40).ToArray(),total=rows.Length,offset,artists=all.Select(s=>Json.Text(s,"artist")).Where(s=>s.Length>0).Distinct().OrderBy(s=>s).ToArray()};
                }else if(op=="songGet"){var value=library.Get(item);result=new{value,revision=RemoteRevision(value)};
                }else if(op=="songSave"||op=="songDelete"){throw new InvalidOperationException("Song lyrics are managed on the laptop. Refresh this remote to update its controls.");
                }else if(op=="setlists"){result=library.Setlists().Select(value=>new{value,revision=RemoteRevision(value)}).ToArray();
                }else if(op=="setlistSave"||op=="setlistDelete"||op=="setlistReorder"){
                    var old=library.Setlists().FirstOrDefault(s=>Json.Text(RemoteObject(s),"id")==item);CheckRemoteRevision(old,request);
                    if(op=="setlistDelete")library.DeleteSetlist(item);else if(op=="setlistReorder"){if(old==null)throw new ArgumentException("Choose a setlist first.");var saved=RemoteObject(old);var items=((IList)saved["items"]).Cast<object>().Select(Convert.ToString).ToList();int from=Convert.ToInt32(request["from"]),to=Convert.ToInt32(request["to"]);if(from<0||from>=items.Count||to<0||to>=items.Count)throw new ArgumentException("Invalid setlist position.");string moved=items[from];items.RemoveAt(from);items.Insert(to,moved);library.SaveSetlist(item,Json.Text(saved,"name"),items.ToArray());Post(new{type="songSetlistMoved",id=item,from,to});}else{var value=RemoteObject(request["value"]);var items=value["items"] as IList;if(items==null)throw new ArgumentException("Invalid setlist.");library.SaveSetlist(item,Json.Text(value,"name"),items.Cast<object>().Select(Convert.ToString).ToArray());}PostSongs();result=true;
                                }else if(op=="verseListReorder"){
                    var row=Sermons().Records("verse_lists").Select(RemoteObject).FirstOrDefault(s=>Json.Text(s,"id")==item);if(row==null)throw new ArgumentException("Choose a Verse List first.");var value=RemoteObject(row["value"]);CheckRemoteRevision(value,request);var items=((IList)value["items"]).Cast<object>().ToList();int from=Convert.ToInt32(request["from"]),to=Convert.ToInt32(request["to"]);if(from<0||from>=items.Count||to<0||to>=items.Count)throw new ArgumentException("Invalid passage position.");object moved=items[from];items.RemoveAt(from);items.Insert(to,moved);value["items"]=items.ToArray();Sermons().Put("verse_lists",item,value);PostSermon();result=true;
                }else if(op=="verseListGet"||op=="verseListSave"||op=="verseListDelete"){
                    var row=Sermons().Records("verse_lists").Select(RemoteObject).FirstOrDefault(s=>Json.Text(s,"id")==item);object old=row==null?null:row["value"];
                    if(op=="verseListGet")result=new{value=old,revision=RemoteRevision(old)};
                    else{CheckRemoteRevision(old,request);if(op=="verseListDelete")Sermons().Remove("verse_lists",item);else{var value=RemoteObject(request["value"]);if(String.IsNullOrWhiteSpace(Json.Text(value,"name")))throw new ArgumentException("Enter a Verse List name.");var items=value.ContainsKey("items")?value["items"] as IList:null;if(items==null||items.Count>500)throw new ArgumentException("Use up to 500 passages per list.");foreach(var entry in items){var entryValue=RemoteObject(entry);var passage=RemoteObject(entryValue["reference"]);int book=Convert.ToInt32(passage["book"]),chapter=Convert.ToInt32(passage["chapter"]),start=Convert.ToInt32(passage["start"]),end=Convert.ToInt32(passage["end"]);if(book<1||book>66||chapter<1||chapter>150||start<1||(end<start&&(!passage.ContainsKey("endChapter")||Convert.ToInt32(passage["endChapter"])==chapter))||end>176)throw new ArgumentException("Invalid Bible reference.");}Sermons().Put("verse_lists",item,value);}PostSermon();result=true;}
                }else if(op=="presentationRename"||op=="presentationDelete"){
                    var row=Sermons().Records("presentations").Select(RemoteObject).FirstOrDefault(s=>Json.Text(s,"id")==item);if(row==null)throw new ArgumentException("Presentation no longer exists.");var value=RemoteObject(row["value"]);if(op=="presentationDelete")Sermons().Remove("presentations",item);else{string name=Json.Text(request,"name").Trim();if(name.Length==0||name.Length>150)throw new ArgumentException("Enter a presentation name.");value["name"]=name;Sermons().Put("presentations",item,value);}PostSermon();result=true;
                }else if(op=="mediaDelete"){await HandleSermonMedia("sermonMediaDelete",new Dictionary<string,object>{{"id",item}});result=true;
                                }else if(op=="presets"||op=="presetSave"||op=="presetDelete"){
                    bool scripture=Json.Text(request,"kind")=="scripture";string table=scripture?"presets":"lyrics_presets";var rows=scripture?Sermons().Records(table):library.Records(table);
                    if(op=="presets")result=rows;else{var value=request.ContainsKey("value")?RemoteObject(request["value"]):null;if(op=="presetSave"&&(String.IsNullOrWhiteSpace(Json.Text(value,"name"))||!value.ContainsKey("style")))throw new ArgumentException("Enter a preset name and style.");if(scripture){if(op=="presetDelete")Sermons().Remove(table,item);else Sermons().Put(table,item,value);PostSermon();}else{if(op=="presetDelete")library.RemoveRecord(table,item);else library.PutRecord(table,item,value);PostSuite();}result=true;}
                }else if(op=="thumbnail"){
                    string url=null,videoSource=null,imageSource=null;int index=0;int.TryParse(Json.Text(request,"slide"),out index);
                    if(Json.Text(request,"kind")=="slide"){var row=Sermons().Records("presentations").Select(RemoteObject).FirstOrDefault(s=>Json.Text(s,"id")==item);if(row!=null){var deck=RemoteObject(row["value"]);var slides=deck["slides"] as IList;if(slides!=null&&index>=0&&index<slides.Count){var slide=RemoteObject(slides[index]);url=Json.Text(slide,"thumbnail");if(String.IsNullOrEmpty(url))url=Json.Text(slide,"url");}}}
                    else{var media=SettingArray(library,"sermon-media").FirstOrDefault(s=>Json.Text(s,"id")==item);if(media!=null){if(Json.Text(media,"kind")=="video")videoSource=RemoteMediaCachePath(Json.Text(media,"url"));url=Json.Text(media,"thumbnail");if(Json.Text(media,"kind")=="image")imageSource=Json.Text(media,"url");}}
                    if(!String.IsNullOrEmpty(url)&&RemoteMediaCachePath(url)==null)url=null;if(String.IsNullOrEmpty(url)&&imageSource!=null)url=imageSource;if(String.IsNullOrEmpty(url)&&videoSource!=null){string frame=await RemoteVideoThumbnail(videoSource);if(frame!=null)url="https://studio.iowo.local/media/"+Path.GetFileName(frame);}string data="";Uri uri;if(Uri.TryCreate(url,UriKind.Absolute,out uri)&&uri.Host=="studio.iowo.local"){
                        string path=Path.GetFullPath(Path.Combine(root,".state","render",Uri.UnescapeDataString(uri.AbsolutePath).TrimStart('/').Replace('/',Path.DirectorySeparatorChar)));
                        string allowed=Path.GetFullPath(Path.Combine(root,".state","render"))+Path.DirectorySeparatorChar;
                        if(path.StartsWith(allowed,StringComparison.OrdinalIgnoreCase)&&File.Exists(path))using(var source=Image.FromFile(path))using(var bitmap=new Bitmap(320,180))using(var graphics=Graphics.FromImage(bitmap))using(var stream=new MemoryStream()){graphics.Clear(Color.Black);double scale=Math.Min(320.0/source.Width,180.0/source.Height);int width=(int)(source.Width*scale),height=(int)(source.Height*scale);graphics.DrawImage(source,(320-width)/2,(180-height)/2,width,height);bitmap.Save(stream,System.Drawing.Imaging.ImageFormat.Jpeg);data="data:image/jpeg;base64,"+Convert.ToBase64String(stream.ToArray());}
                    }result=new{data};
                }else if(op=="importUpload"){
                    string kind=Json.Text(request,"kind");if(kind=="songs")throw new InvalidOperationException("Import song lyrics on the laptop.");string path=server.TakePresentationUpload(remoteId,Json.Text(request,"upload"));if(path==null)throw new ArgumentException("Upload expired. Please select the file again.");
                    if(kind=="presentation"){await HandleSermonMessage(new Dictionary<string,object>{{"type","sermonImport"},{"uploadedPath",path}});result=new{message="Presentation processed. Check the presentation library."};}
                    else if(kind=="media"){await HandleSermonMedia("sermonMediaFiles",new Dictionary<string,object>{{"uploadedPath",path}});result=new{message="Media processed. Check the media library."};}
                    else throw new ArgumentException("Unsupported upload type.");
                }else throw new ArgumentException("Unsupported Presentation operation.");
                server.PresentationReply(remoteId,new{type="presentationReply",id,result});
            }catch(Exception error){server.PresentationReply(remoteId,new{type="presentationReply",id,error=error.Message});}
        }

    }
}
