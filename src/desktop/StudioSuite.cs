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
        private void PostSuite(){Post(new{type="suiteData",settings=Songs().Records("settings"),presets=Songs().Records("lyrics_presets"),scenes=Songs().Records("scenes"),account=Songs().WorkAccount,conflicts=Songs().WorkAccount.Length==0?new object[0]:Songs().SetlistConflicts(Songs().WorkAccount)});}
        // Explicit portable sync, separate from the live render path and media folders.
        private static readonly string[] portableCategories={"scenes","lyrics_presets","settings","verse_lists","scripture_presets","scripture_settings","personal_songs","announcements","audio_mixes"};
        private static readonly HashSet<string> portableSettings=new HashSet<string>{"style-facebook","style-led","quickTransition","standby-screen","mediaFavorites","defaultCameraFrameStyle","instantCameraSwitch","shortcut-bank","startupWorkspace"};
        private static bool PortableId(string category,string id){return id.Length>0&&id.Length<=180&&(category!="settings"||portableSettings.Contains(id))&&(category!="scripture_settings"||id=="defaultPreset-facebook"||id=="defaultPreset-led");}
        private static System.Web.Script.Serialization.JavaScriptSerializer PortableJson(){return new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=8*1024*1024,RecursionLimit=64};}
        private static Dictionary<string,object> PortableObject(object value){return (Dictionary<string,object>)PortableJson().DeserializeObject(PortableJson().Serialize(value));}
        private static object PortableClean(object value){
            var map=value as Dictionary<string,object>;
            if(map!=null){var clean=new SortedDictionary<string,object>(StringComparer.Ordinal);foreach(var pair in map){string key=pair.Key.ToLowerInvariant();if(new[]{"token","password","secret","credential","credentials","sourcepath","filepath","url","mediasnapshot","cameraid","broadcastoutput","monitoroutput","mediaoutput","device","deviceid","drivername","input"}.Contains(key))continue;clean[pair.Key]=PortableClean(pair.Value);}return clean;}
            var list=value as IList;if(list!=null)return list.Cast<object>().Select(PortableClean).ToArray();
            var str=value as string;if(str!=null&&(str.StartsWith("data:",StringComparison.OrdinalIgnoreCase)||str.StartsWith("file:",StringComparison.OrdinalIgnoreCase)||str.StartsWith("blob:",StringComparison.OrdinalIgnoreCase)))return "";
            return value;
        }
        internal static string PortableFingerprint(object value){return PortableJson().Serialize(PortableClean(value));}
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
        private async Task<bool> HandleSuiteMessage(Dictionary<string,object> m){string type=Json.Text(m,"type");
            if(type=="workspaceSync"||type=="workspaceResolve"){
                if(songSyncRunning||setlistSyncRunning){Post(new{type="suiteStatus",message="Another synchronization is running."});return true;}
                songSyncRunning=true;try{Post(new{type="suiteStatus",message="Synchronizing portable workspace…"});string category=type=="workspaceResolve"?Json.Text(m,"category"):null,id=type=="workspaceResolve"?Json.Text(m,"id"):null,choice=type=="workspaceResolve"?Json.Text(m,"choice"):null;if(type=="workspaceResolve"&&(!portableCategories.Contains(category)||String.IsNullOrEmpty(id)||!PortableId(category,id)||(choice!="local"&&choice!="online")))throw new ArgumentException("Invalid conflict resolution.");string result=await SyncPortableWorkspace(category,id,choice);if(!closing){PostSongs();PostSuite();PostSermon();await PostAudio();var engine=Audio();Post(new{type="audioOverlayPresets",presets=await engine.OnOwner(()=>engine.OverlayPresets())});Post(new{type="suiteStatus",message=result});}}catch(Exception error){if(!closing)Post(new{type="suiteStatus",message="Workspace sync stopped. Local records are retained. "+error.Message});}finally{songSyncRunning=false;}return true;
            }
            if(type=="hardwareAssessment"){Post(HardwareSnapshot());return true;}
            if(type=="hardwareReport"){using(var picker=new SaveFileDialog{Title="Export hardware diagnostics",Filter="JSON (*.json)|*.json",FileName="IOWO-hardware-report.json"}){if(picker.ShowDialog(this)==DialogResult.OK){File.WriteAllText(picker.FileName,Json.Encode(new{hardware=HardwareSnapshot(),assessment=m.ContainsKey("assessment")?m["assessment"]:null,createdUtc=DateTime.UtcNow.ToString("o")}));Post(new{type="hardwareReportSaved",message="Hardware report saved."});}}return true;}
            if(type=="suiteInit"){
                Directory.CreateDirectory(Path.Combine(root,".state","render","media"));PostSuite();
                if(performanceTimer==null){performanceTimer=new Timer{Interval=3000};performanceTimer.Tick+=(s,e)=>{using(var process=Process.GetCurrentProcess()){var now=DateTime.UtcNow;var cpu=process.TotalProcessorTime;double percent=100*(cpu-lastCpu).TotalSeconds/Math.Max(.1,(now-lastCpuTime).TotalSeconds)/Environment.ProcessorCount;lastCpu=cpu;lastCpuTime=now;Post(new{type="performance",cpu=Math.Min(100,Math.Max(0,percent)),ram=Math.Round(process.WorkingSet64/1048576.0),cores=Environment.ProcessorCount,totalRam=TotalMemory(),systemMemory=SystemMemoryLoad(),os=WindowsVersion(),gpu="Managed by WebView2; utilization unavailable",version="0.2.0"});}};performanceTimer.Start();FormClosed+=(s,e)=>performanceTimer.Dispose();}
                if(!startupSyncAttempted&&Account().AccountName()!=null){startupSyncAttempted=true;BeginStartupSync();}
                return true;
            }
            if(type=="suiteSave"||type=="suiteDelete"){string table=Json.Text(m,"table"),id=Json.Text(m,"id");if(table!="settings"&&table!="lyrics_presets"&&table!="scenes")throw new ArgumentException("Invalid settings category.");if(type=="suiteSave")Songs().PutRecord(table,id,m["value"]);else Songs().RemoveRecord(table,id);PostSuite();return true;}
            if(type!=null&&type.StartsWith("sermonMedia",StringComparison.Ordinal))return await HandleSermonMedia(type,m);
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
                using(var picker=new OpenFileDialog{Title="Locate a background file",Filter="Supported media|*.png;*.jpg;*.jpeg;*.webp;*.mp4;*.webm",CheckFileExists=true}){if(picker.ShowDialog(this)!=DialogResult.OK)return true;var library=Songs();string temporary=Path.Combine(root,".state","locate-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temporary);try{File.Copy(picker.FileName,Path.Combine(temporary,Path.GetFileName(picker.FileName)));var scan=await Task.Run(()=>MediaCatalog.Scan(temporary,Path.Combine(root,".state","render","media")));if(scan.Items.Length==0)throw new IOException("That file could not be imported.");var json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=8*1024*1024};var replacement=json.Deserialize<Dictionary<string,object>>(json.Serialize(scan.Items[0]));string id=Json.Text(m,"id");replacement["id"]=id;replacement["sourcePath"]=picker.FileName;var items=SettingArray(library,"media");foreach(var item in items)if(Convert.ToString(item["id"])==id){foreach(string key in new[]{"folder","folders","added"}){object original;if(item.TryGetValue(key,out original))replacement[key]=original;}}library.PutRecord("settings","media",items.Select(x=>Convert.ToString(x["id"])==id?replacement:x).ToArray());PostSuite();}finally{foreach(string file in Directory.GetFiles(temporary))File.Delete(file);Directory.Delete(temporary);}}return true;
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
            if(type=="suiteRemoteLink"){if(server==null)throw new InvalidOperationException(networkError);if(!LanConnection.HasEthernet(network.Address))throw new InvalidOperationException("Connect the laptop using LAN before pairing remotes.");string role=Json.Text(m,"role");if(role!="presentation"&&role!="facebook"&&role!="led")throw new ArgumentException("Choose a remote role.");Post(new{type="suiteRemoteLink",url="https://"+network.Address+":"+network.Port+"/remote.html#"+role,certificateUrl="http://"+network.Address+":"+network.CertificatePort+"/"});return true;}
            if(type=="suiteRemoteRevoke"){if(server!=null)server.RevokeRemotes();Post(new{type="suiteStatus",message="All remote controllers revoked. Pair again to reconnect."});return true;}
            return false;
        }
        private async void BeginStartupSync(){try{await Task.Delay(2500);if(closing||songSyncRunning)return;setlistSyncRunning=true;songSyncRunning=true;var library=Songs();string account=library.WorkAccount;await Task.Run(()=>SyncSetlists(library,account));if(!closing){PostSongs();PostSuite();Post(new{type="suiteStatus",message="Account setlists are ready for offline use."});}}catch(Exception){if(!closing)Post(new{type="suiteStatus",message="Working offline. Saved songs and queued setlist edits remain available; sync when connected."});}finally{setlistSyncRunning=false;songSyncRunning=false;}}
        private void SyncSetlists(SongLibrary library,string account){Account().Check();if(Account().AccountId()!=account)throw new InvalidOperationException("Account changed.");var incoming=new List<Dictionary<string,object>>();string cursor="";var seen=new HashSet<string>();do{var result=Account().Request("setlists/list",new{after=cursor});if(!result.ContainsKey("ok")||!Convert.ToBoolean(result["ok"]))throw new IOException("Setlist list failed.");foreach(var item in (IList)result["setlists"])incoming.Add((Dictionary<string,object>)item);object next;cursor=result.TryGetValue("next_cursor",out next)&&next!=null?Convert.ToString(next):"";if(cursor.Length>0&&!seen.Add(cursor))throw new IOException("Repeated cursor.");if(incoming.Count>2500)throw new IOException("Too many setlists.");}while(cursor.Length>0);

            var json=new System.Web.Script.Serialization.JavaScriptSerializer();foreach(var pending in library.SetlistOutbox(account)){var sent=json.Deserialize<Dictionary<string,object>>(json.Serialize(pending));var response=Account().Request("setlists/save",pending);if(response.ContainsKey("ok")&&Convert.ToBoolean(response["ok"]))library.ReceiveSetlist(account,(Dictionary<string,object>)response["setlist"],Convert.ToString(sent["mutation_id"]));else if(response.ContainsKey("current")&&response["current"] is Dictionary<string,object>)library.ReceiveSetlist(account,(Dictionary<string,object>)response["current"],"conflict");else throw new IOException("Setlist was not accepted.");}foreach(var remote in incoming)library.ReceiveSetlist(account,remote);
        }
        // Dedicated media index; content-addressed playback copies are shared only at filesystem level.
        private async Task<bool> HandleSermonMedia(string type,Dictionary<string,object> m){
            var library=Songs();
            if(mediaImport!=null){Post(new{type="sermonMediaImport",running=sermonMediaBusy,message="Wait for the current media scan, or cancel it first."});return true;}
            if(type=="sermonMediaConverter"){
                using(var picker=new OpenFileDialog{Title="Choose your separately installed FFmpeg executable",Filter="FFmpeg executable|ffmpeg.exe",CheckFileExists=true,Multiselect=false}){
                    if(picker.ShowDialog(this)==DialogResult.OK){if(!String.Equals(Path.GetFileName(picker.FileName),"ffmpeg.exe",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Choose ffmpeg.exe from a trusted FFmpeg installation.");library.PutRecord("settings","sermon-ffmpeg",new[]{new{path=Path.GetFullPath(picker.FileName)}});PostSuite();Post(new{type="sermonMediaImport",running=false,message="FFmpeg selected. Refresh or import video files before the service."});}
                }return true;
            }
            var folders=SettingArray(library,"sermon-media-folders").ToList();var previous=SettingArray(library,"sermon-media");var excluded=new HashSet<string>(SettingArray(library,"sermon-media-excluded").Select(x=>Convert.ToString(x["id"])));
            if(type=="sermonMediaDelete"){
                string id=Json.Text(m,"id");if(!previous.Any(item=>Convert.ToString(item["id"])==id))return true;
                excluded.Add(id);library.PutRecord("settings","sermon-media-excluded",excluded.Select(value=>new{id=value}).ToArray());
                library.PutRecord("settings","sermon-media",previous.Where(item=>Convert.ToString(item["id"])!=id).ToArray());
                PostSuite();Post(new{type="sermonMediaImport",running=false,message="Media removed from library. Original files and saved scene copies are retained."});return true;
            }
            if(type=="sermonMediaRemoveFolder"){
                string id=Json.Text(m,"id");folders.RemoveAll(f=>Convert.ToString(f["id"])==id);var kept=new List<Dictionary<string,object>>();foreach(var item in previous){var ids=MediaRoots(item);ids.Remove(id);if(ids.Count==0)continue;item["folders"]=ids.ToArray();item["folder"]=ids.First();kept.Add(item);}library.PutRecord("settings","sermon-media-folders",folders.ToArray());library.PutRecord("settings","sermon-media",kept.ToArray());PostSuite();Post(new{type="sermonMediaImport",running=false,message="Removed from sermon media. Original files and cached live scenes remain."});return true;
            }
            string selectedId=null;var explicitFiles=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if(type=="sermonMediaFolder"){
                string folder=null;using(var picker=new FolderBrowserDialog{Description="Choose a sermon media folder. Subfolders are included.",ShowNewFolderButton=false})if(picker.ShowDialog(this)==DialogResult.OK)folder=picker.SelectedPath;
                if(String.IsNullOrEmpty(folder))return true;folder=Path.GetFullPath(folder);selectedId=MediaCatalog.Hash(folder.ToUpperInvariant());if(!folders.Any(f=>Convert.ToString(f["id"])==selectedId))folders.Add(new Dictionary<string,object>{{"id",selectedId},{"name",Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar))},{"path",folder}});
            }else if(type=="sermonMediaFiles"){
                string[] paths;using(var picker=new OpenFileDialog{Title="Import sermon media",Filter="Images and video|*.png;*.jpg;*.jpeg;*.webp;*.mp4;*.webm;*.avi;*.mpeg;*.mpg;*.mpe;*.m4v;*.mov;*.mkv;*.wmv;*.flv;*.ts;*.m2ts;*.mts;*.3gp;*.vob;*.asf",Multiselect=true,CheckFileExists=true}){if(picker.ShowDialog(this)!=DialogResult.OK)return true;paths=picker.FileNames;}foreach(string path in paths)explicitFiles.Add(Path.GetFullPath(path));
                selectedId="individual-files";var entry=folders.FirstOrDefault(f=>Convert.ToString(f["id"])==selectedId);if(entry==null){entry=new Dictionary<string,object>{{"id",selectedId},{"name","Imported files"},{"path",""},{"paths",new string[0]}};folders.Add(entry);}var all=((IList)entry["paths"]).Cast<object>().Select(Convert.ToString).Concat(paths.Select(Path.GetFullPath)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();if(all.Length>2000)throw new IOException("Choose at most 2,000 sermon files.");entry["paths"]=all;
            }else if(type!="sermonMediaRefresh")return false;
            if(folders.Count==0){Post(new{type="sermonMediaImport",running=false,message="Add sermon media files or folders first."});return true;}
            var configured=SettingArray(library,"sermon-ffmpeg").FirstOrDefault();string ffmpeg=configured!=null&&configured.ContainsKey("path")?Convert.ToString(configured["path"]):null;
            if(String.IsNullOrEmpty(ffmpeg)||!File.Exists(ffmpeg)){string bundledLocation=Path.Combine(root,"vendor","ffmpeg","bin","ffmpeg.exe");string standard=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"FFmpeg","bin","ffmpeg.exe");ffmpeg=File.Exists(bundledLocation)?bundledLocation:File.Exists(standard)?standard:null;}
            sermonMediaBusy=true;mediaImport=new System.Threading.CancellationTokenSource();var current=mediaImport;var cancellation=current.Token;Post(new{type="sermonMediaImport",running=true,message="Preparing sermon media. Video conversion may take time; cancel if needed."});
            try{
                var merged=previous.ToDictionary(x=>Convert.ToString(x["id"]),x=>x);var serializer=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=8*1024*1024};int found=0,skipped=0,needs=0,failed=0;DateTime last=DateTime.MinValue;
                string destination=Path.Combine(root,".state","render","media");
                foreach(var folder in folders){string id=Convert.ToString(folder["id"]);if(selectedId!=null&&id!=selectedId)continue;var groups=new List<Tuple<string,string[]>>();if(id=="individual-files"){foreach(var group in ((IList)folder["paths"]).Cast<object>().Select(Convert.ToString).Where(File.Exists).GroupBy(Path.GetDirectoryName,StringComparer.OrdinalIgnoreCase))groups.Add(Tuple.Create(group.Key,group.ToArray()));}else{string dir=Convert.ToString(folder["path"]);if(Directory.Exists(dir))groups.Add(Tuple.Create(dir,(string[])null));else skipped++;}
                    foreach(var group in groups){var scan=await Task.Run(()=>MediaCatalog.Scan(group.Item1,destination,(examined,indexed)=>{if((DateTime.UtcNow-last).TotalMilliseconds<400)return;last=DateTime.UtcNow;if(!closing&&IsHandleCreated)try{BeginInvoke((Action)(()=>{if(ReferenceEquals(mediaImport,current))Post(new{type="sermonMediaImport",running=true,message="Sermon media: "+examined+" checked, "+indexed+" ready. Converting videos when needed…"});}));}catch(InvalidOperationException){}},cancellation,true,ffmpeg,group.Item2));found+=scan.Items.Length;skipped+=scan.Skipped;needs+=scan.NeedsConverter;failed+=scan.ConversionFailures;
                        foreach(var item in scan.Items){var value=serializer.Deserialize<Dictionary<string,object>>(serializer.Serialize(item));string assetId=Convert.ToString(value["id"]);if(excluded.Contains(assetId)){if(type=="sermonMediaFiles"&&explicitFiles.Contains(Convert.ToString(value["sourcePath"])))excluded.Remove(assetId);else continue;}Dictionary<string,object> old;var ids=merged.TryGetValue(assetId,out old)?MediaRoots(old):new HashSet<string>();ids.Add(id);value["folders"]=ids.ToArray();value["folder"]=ids.First();merged[assetId]=value;}
                    }
                }
                cancellation.ThrowIfCancellationRequested();if(merged.Count>2000)throw new IOException("The sermon media library supports up to 2,000 entries.");foreach(var item in merged.Values){string file=Path.GetFileName(new Uri(Convert.ToString(item["url"])).AbsolutePath);item["missing"]=!File.Exists(Path.Combine(destination,file));}library.PutRecord("settings","sermon-media-excluded",excluded.Select(value=>new{id=value}).ToArray());library.PutRecord("settings","sermon-media",merged.Values.ToArray());library.PutRecord("settings","sermon-media-folders",folders.ToArray());if(ReferenceEquals(library,Songs()))PostSuite();Post(new{type="sermonMediaImport",running=false,message=found+" sermon files ready. "+(needs>0?needs+" need FFmpeg (choose Video decoder, then Refresh). ":"")+(failed>0?failed+" video conversions failed. ":"")+(skipped>0?skipped+" unavailable or oversized files skipped.":"")});
            }catch(OperationCanceledException){Post(new{type="sermonMediaImport",running=false,message="Cancelled. Existing sermon library was kept."});}catch(Exception error){Post(new{type="sermonMediaImport",running=false,message="Sermon import failed: "+error.Message});}finally{current.Dispose();mediaImport=null;sermonMediaBusy=false;}return true;
        }
        private static HashSet<string> MediaRoots(Dictionary<string,object> item){object values;return item.TryGetValue("folders",out values)&&values is IList?new HashSet<string>(((IList)values).Cast<object>().Select(Convert.ToString)):new HashSet<string>(item.ContainsKey("folder")?new[]{Convert.ToString(item["folder"])}:new string[0]);}
        private bool sermonMediaBusy;
        private System.Threading.CancellationTokenSource mediaImport;
        internal Func<string> SelectMediaFolder=null;
        private static Dictionary<string,object>[] SettingArray(SongLibrary library,string id){var json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=8*1024*1024};foreach(var raw in library.Records("settings")){var record=json.Deserialize<Dictionary<string,object>>(json.Serialize(raw));if(Convert.ToString(record["id"])!=id)continue;var values=record["value"] as IList;if(values==null)return new Dictionary<string,object>[0];return values.Cast<object>().Select(x=>(Dictionary<string,object>)x).ToArray();}return new Dictionary<string,object>[0];}
        private object[] IndexMedia(string folder){return MediaCatalog.Scan(folder,Path.Combine(root,".state","render","media")).Items;}
        private async Task ImportFolders(string added){var library=Songs();var folders=SettingArray(library,"media-folders").ToList();if(added!=null){string path=Path.GetFullPath(added),id=MediaCatalog.Hash(path.ToUpperInvariant());if(!folders.Any(x=>Convert.ToString(x["id"])==id))folders.Add(new Dictionary<string,object>{{"id",id},{"path",path},{"name",Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar))}});}if(folders.Count==0){Post(new{type="mediaImport",running=false,message="Add a background folder first."});return;}
            mediaImport=new System.Threading.CancellationTokenSource();var currentImport=mediaImport;var cancellation=mediaImport.Token;Post(new{type="mediaImport",running=true,message="Scanning folders and subfolders…"});try{var previous=SettingArray(library,"media");var json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=8*1024*1024};var merged=previous.ToDictionary(x=>Convert.ToString(x["id"]),x=>x);int found=0,skipped=0;DateTime last=DateTime.MinValue;foreach(var folder in folders){if(added!=null&&!String.Equals(Path.GetFullPath(added),Convert.ToString(folder["path"]),StringComparison.OrdinalIgnoreCase))continue;var scan=await Task.Run(()=>MediaCatalog.Scan(Convert.ToString(folder["path"]),Path.Combine(root,".state","render","media"),(examined,indexed)=>{if((DateTime.UtcNow-last).TotalMilliseconds<200)return;last=DateTime.UtcNow;if(!closing&&IsHandleCreated)try{BeginInvoke((Action)(()=>{if(ReferenceEquals(mediaImport,currentImport))Post(new{type="mediaImport",running=true,message="Scanning: "+examined+" files checked, "+indexed+" backgrounds found."});}));}catch(InvalidOperationException){}},cancellation));found+=scan.Items.Length;skipped+=scan.Skipped;foreach(var item in scan.Items){var value=json.Deserialize<Dictionary<string,object>>(json.Serialize(item));string assetId=Convert.ToString(value["id"]);Dictionary<string,object> old;var roots=new HashSet<string>();if(merged.TryGetValue(assetId,out old)){object prior;if(old.TryGetValue("folders",out prior)&&prior is IList)foreach(var rootId in (IList)prior)roots.Add(Convert.ToString(rootId));else if(old.ContainsKey("folder"))roots.Add(Convert.ToString(old["folder"]));}roots.Add(Convert.ToString(value["folder"]));value["folders"]=roots.ToArray();merged[assetId]=value;}}
                cancellation.ThrowIfCancellationRequested();if(merged.Count>2000)throw new IOException("This workspace supports up to 2,000 indexed backgrounds.");foreach(var asset in merged.Values){string file=Path.GetFileName(new Uri(Convert.ToString(asset["url"])).AbsolutePath);asset["missing"]=!File.Exists(Path.Combine(root,".state","render","media",file));}library.PutRecord("settings","media",merged.Values.ToArray());library.PutRecord("settings","media-folders",folders.ToArray());if(ReferenceEquals(library,Songs()))PostSuite();Post(new{type="mediaImport",running=false,message=found==0?"No supported backgrounds found. Choose PNG, JPEG, WebP, MP4 or WebM files; subfolders are included.":found+" backgrounds ready"+(skipped>0?"; "+skipped+" unavailable or oversized files skipped.":".")});
            }catch(OperationCanceledException){Post(new{type="mediaImport",running=false,message="Folder scan cancelled. Your library was kept."});}catch(Exception error){Post(new{type="mediaImport",running=false,message="Could not add folder: "+error.Message,error=true});}finally{mediaImport.Dispose();mediaImport=null;}
        }
    }
}
