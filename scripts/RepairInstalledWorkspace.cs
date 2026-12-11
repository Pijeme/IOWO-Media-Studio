// Same-laptop workspace merge. Never used to build a public installer.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using Iowo;

internal static class RepairInstalledWorkspace {
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=32*1024*1024};
    static string source,target,backup;static int copied,inserted,updated;
    static Dictionary<string,object> Map(object value){return value as Dictionary<string,object>;}
    static object[] List(object value){var list=value as IList;return list==null?new object[0]:list.Cast<object>().ToArray();}
    static string Text(Dictionary<string,object> value,string key){object v;return value!=null&&value.TryGetValue(key,out v)?Convert.ToString(v):"";}
    static string PathAt(string root,string relative){string prefix=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;string result=Path.GetFullPath(Path.Combine(prefix,relative));if(!result.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new IOException("Unsafe workspace path.");return result;}
    static void BackupFile(string file){if(!File.Exists(file))return;string relative=file.Substring(target.Length+1),to=PathAt(backup,relative);Directory.CreateDirectory(Path.GetDirectoryName(to));if(!File.Exists(to))File.Copy(file,to);}
    static void Write(string file,object value){BackupFile(file);Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(file,Json.Serialize(value),new System.Text.UTF8Encoding(false));}
    static void CopyMissing(string from,string to){if(!File.Exists(from)||File.Exists(to))return;Directory.CreateDirectory(Path.GetDirectoryName(to));File.Copy(from,to);copied++;}
    static void CopyTree(string from,string to){if(!Directory.Exists(from))return;foreach(string file in Directory.GetFiles(from))CopyMissing(file,Path.Combine(to,Path.GetFileName(file)));foreach(string child in Directory.GetDirectories(from))if((File.GetAttributes(child)&FileAttributes.ReparsePoint)==0)CopyTree(child,Path.Combine(to,Path.GetFileName(child)));}
    static object MergeMissing(object original,object current){
        var a=Map(original);var b=Map(current);if(a==null||b==null)return current;
        foreach(var pair in a){object existing;if(!b.TryGetValue(pair.Key,out existing)||existing==null)b[pair.Key]=pair.Value;else if(Map(pair.Value)!=null&&Map(existing)!=null)MergeMissing(pair.Value,existing);}
        return b;
    }
    static object MergeRows(object original,object current){
        var a=List(original);var b=List(current);var result=b.ToList();
        foreach(var raw in a){var row=Map(raw);string id=Text(row,"id");if(id.Length>0&&!result.Any(v=>Text(Map(v),"id")==id))result.Add(row);}
        return result.ToArray();
    }
    static void CopyMedia(object payload){
        var map=Map(payload);if(map!=null){foreach(string key in new[]{"url","thumbnail"}){object url;if(map.TryGetValue(key,out url)){Uri uri;if(Uri.TryCreate(Convert.ToString(url),UriKind.Absolute,out uri)&&uri.Host=="studio.iowo.local"&&uri.AbsolutePath.StartsWith("/media/",StringComparison.Ordinal)){string name=Path.GetFileName(uri.AbsolutePath);CopyMissing(PathAt(source,".state/render/media/"+name),PathAt(target,".state/render/media/"+name));}}}foreach(var value in map.Values)CopyMedia(value);}
        else foreach(var value in List(payload))CopyMedia(value);
    }
    static void RepairCameraIds(object payload,Dictionary<string,string> ids){var map=Map(payload);if(map!=null){object id;if(map.TryGetValue("cameraId",out id)&&ids.ContainsKey(Convert.ToString(id)))map["cameraId"]=ids[Convert.ToString(id)];foreach(var value in map.Values)RepairCameraIds(value,ids);}else foreach(var value in List(payload))RepairCameraIds(value,ids);}
    static Dictionary<string,string> MergePhones(){
        var ids=new Dictionary<string,string>();string from=PathAt(source,".state/devices.json"),to=PathAt(target,".state/devices.json");if(!File.Exists(from))return ids;
        var original=Map(Json.DeserializeObject(File.ReadAllText(from)));var current=File.Exists(to)?Map(Json.DeserializeObject(File.ReadAllText(to))):new Dictionary<string,object>(original);
        var before=List(current["Devices"]);var after=List(original["Devices"]).Select(raw=>{var old=Map(raw);var now=before.Select(Map).FirstOrDefault(d=>Text(d,"Slot")==Text(old,"Slot"));if(now!=null&&now.ContainsKey("Paired")&&Convert.ToBoolean(now["Paired"]))return now;if(now!=null)ids[Text(now,"Id")]=Text(old,"Id");return old;}).ToArray();current["Devices"]=after;Write(to,current);return ids;
    }
    static void MergeNetwork(){
        string from=PathAt(source,".state/network.json"),to=PathAt(target,".state/network.json");if(!File.Exists(from)||File.Exists(to))return;
        var config=Map(Json.DeserializeObject(File.ReadAllText(from)));string pfx=Text(config,"Pfx");if(!Path.GetFullPath(pfx).StartsWith(PathAt(source,".state").TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Original network certificate is outside its workspace.");
        string certificate=PathAt(target,".state/server.pfx");CopyMissing(pfx,certificate);CopyMissing(PathAt(source,".state/root.cer"),PathAt(target,".state/root.cer"));config["Pfx"]=certificate;Write(to,config);
    }
    static void MergeAudio(string from,string to){
        if(!File.Exists(from))return;if(!File.Exists(to)){CopyMissing(from,to);return;}
        var a=Map(Json.DeserializeObject(File.ReadAllText(from)));var b=Map(Json.DeserializeObject(File.ReadAllText(to)));if(a==null||b==null)return;
        foreach(string key in new[]{"profiles","overlays"})if(a.ContainsKey(key))b[key]=MergeRows(a[key],b.ContainsKey(key)?b[key]:null);
        foreach(string key in new[]{"deviceProfiles","capabilities"})if(a.ContainsKey(key)){if(!b.ContainsKey(key))b[key]=a[key];else MergeMissing(a[key],b[key]);}
        if(a.ContainsKey("working")&&b.ContainsKey("working"))MergeBindings(Map(a["working"]),Map(b["working"]));
        foreach(var row in List(b.ContainsKey("profiles")?b["profiles"]:null)){var profile=Map(row);var old=List(a.ContainsKey("profiles")?a["profiles"]:null).Select(Map).FirstOrDefault(p=>Text(p,"id")==Text(profile,"id"));if(old!=null)MergeBindings(old,profile);}
        if(Text(b,"defaultProfile").Length==0&&a.ContainsKey("defaultProfile"))b["defaultProfile"]=a["defaultProfile"];Write(to,b);
    }
    static void MergeBindings(Dictionary<string,object> a,Dictionary<string,object> b){foreach(string key in new[]{"device","broadcastOutput","monitorOutput","mediaOutput"})if(Text(b,key).Length==0&&Text(a,key).Length>0)b[key]=a[key];}
    static void MergeDatabase(string from,string to,bool sermons,Dictionary<string,string> ids){
        if(!File.Exists(from))return;Directory.CreateDirectory(Path.GetDirectoryName(to));
        if(!File.Exists(to)){CopyMissing(from,to);return;}
        using(var original=new SqliteDatabase(from,true))using(var current=new SqliteDatabase(to)){
            string copy=PathAt(backup,to.Substring(target.Length+1));Directory.CreateDirectory(Path.GetDirectoryName(copy));current.Execute("VACUUM INTO ?",copy);
            string[] tables=sermons?new[]{"verse_lists","presets","presentations","settings"}:new[]{"scenes","lyrics_presets","settings"};string column=sermons?"value":"payload";
            current.Execute("BEGIN IMMEDIATE");try{
                foreach(string table in tables)foreach(var row in original.Query("SELECT id,"+column+" FROM "+table)){
                    string id=row[0];var old=Json.DeserializeObject(row[1]);CopyMedia(old);var existing=current.Query("SELECT "+column+" FROM "+table+" WHERE id=?",id);
                    if(existing.Count==0){RepairCameraIds(old,ids);string restored=Json.Serialize(old);if(sermons)current.Execute("INSERT INTO "+table+"(id,value,modified) VALUES(?,?,?)",id,restored,DateTime.UtcNow.ToString("o"));else current.Execute("INSERT INTO "+table+"(id,payload) VALUES(?,?)",id,restored);inserted++;continue;}
                    var value=Json.DeserializeObject(existing[0][0]);
                    if(table=="scenes")MergeMissing(old,value);
                    if(table=="settings"){
                        if(new[]{"media","media-folders","sermon-media","sermon-media-folders"}.Contains(id))value=MergeRows(old,value);
                        else if(Map(old)!=null&&Map(value)!=null)MergeMissing(old,value);
                    }
                    RepairCameraIds(value,ids);string json=Json.Serialize(value);if(json==existing[0][0])continue;
                    current.Execute("UPDATE "+table+" SET "+column+"=? WHERE id=?",json,id);updated++;
                }
                current.Execute("COMMIT");
            }catch{current.Execute("ROLLBACK");throw;}
        }
    }
    static int Main(string[] args){try{
        if(args.Length!=2)throw new ArgumentException("Provide the original project folder and installed Studio folder.");
        source=Path.GetFullPath(args[0]).TrimEnd(Path.DirectorySeparatorChar);target=Path.GetFullPath(args[1]).TrimEnd(Path.DirectorySeparatorChar);
        if(source.Equals(target,StringComparison.OrdinalIgnoreCase)||!Directory.Exists(PathAt(source,".state"))||!File.Exists(PathAt(target,"build/IOWOLiveStudio.exe")))throw new IOException("Choose distinct original and installed Studio folders.");
        if(Process.GetProcessesByName("IOWOLiveStudio").Length>0)throw new IOException("Close Studio before merging workspaces.");
        backup=PathAt(target,".state/migration-backups/"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(backup);
        var ids=MergePhones();MergeNetwork();
        string accounts=PathAt(source,".state/accounts");if(Directory.Exists(accounts))foreach(string folder in Directory.GetDirectories(accounts)){
            string key=Path.GetFileName(folder);if(!System.Text.RegularExpressions.Regex.IsMatch(key,"^[A-Fa-f0-9]{64}$"))continue;
            string destination=PathAt(target,".state/accounts/"+key);Directory.CreateDirectory(destination);
            MergeDatabase(Path.Combine(folder,"songs.db"),Path.Combine(destination,"songs.db"),false,ids);MergeDatabase(Path.Combine(folder,"sermons.db"),Path.Combine(destination,"sermons.db"),true,ids);
            MergeAudio(Path.Combine(folder,"audio","workspace.json"),Path.Combine(destination,"audio","workspace.json"));
        }
        CopyTree(PathAt(source,".state/render/sermons"),PathAt(target,".state/render/sermons"));
        CopyTree(PathAt(source,".state/audio"),PathAt(target,".state/audio"));
        Console.WriteLine("Workspace merge complete. Missing records added: "+inserted+"; updated bindings/merged records: "+updated+"; missing files restored: "+copied+". Existing installed records and completed backgrounds were retained.");Console.WriteLine("Private rollback backup: "+backup);return 0;
    }catch(Exception error){Console.Error.WriteLine(error.Message);return 1;}}
}
