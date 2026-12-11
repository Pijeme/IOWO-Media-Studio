using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Iowo;
internal static class RepairWorkspaceTests {
    static JavaScriptSerializer json=new JavaScriptSerializer();
    static string account=new string('a',64),folder=".state/accounts/"+new string('a',64)+"/";
    static void Write(string root,string path,object value){string file=Path.Combine(root,path);Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(file,json.Serialize(value));}
    static Dictionary<string,object> Read(string root,string path){return json.Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(root,path)));}
    static void Check(bool value,string message){if(!value)throw new Exception(message);}
    static SqliteDatabase Database(string root,bool sermon){string file=Path.Combine(root,folder+(sermon?"sermons.db":"songs.db"));Directory.CreateDirectory(Path.GetDirectoryName(file));var db=new SqliteDatabase(file);foreach(string table in sermon?new[]{"verse_lists","presets","presentations","settings"}:new[]{"scenes","lyrics_presets","settings"})db.Execute("CREATE TABLE "+table+"(id TEXT PRIMARY KEY,"+(sermon?"value TEXT NOT NULL,modified TEXT NOT NULL)":"payload TEXT NOT NULL)"));return db;}
    static void Put(SqliteDatabase db,string table,string id,object value,bool sermon=false){if(sermon)db.Execute("INSERT INTO "+table+" VALUES(?,?,?)",id,json.Serialize(value),"today");else db.Execute("INSERT INTO "+table+" VALUES(?,?)",id,json.Serialize(value));}
    static object Get(SqliteDatabase db,string table,string id,bool sermon=false){return json.DeserializeObject(db.Query("SELECT "+(sermon?"value":"payload")+" FROM "+table+" WHERE id=?",id)[0][0]);}
    static void Run(string source,string target){var info=new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RepairInstalledWorkspace.exe"),"\""+source+"\" \""+target+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};using(var p=Process.Start(info)){string output=p.StandardOutput.ReadToEnd(),error=p.StandardError.ReadToEnd();p.WaitForExit();Check(p.ExitCode==0,"Merge failed: "+error+output);}}
    static int Main(){try{
        string fixture=Path.Combine(Path.GetTempPath(),"iowo-merge-"+Guid.NewGuid().ToString("N").Substring(0,8)),source=Path.Combine(fixture,"original"),target=Path.Combine(fixture,"installed");Directory.CreateDirectory(Path.Combine(target,"build"));File.WriteAllText(Path.Combine(target,"build/IOWOLiveStudio.exe"),"synthetic");
        Write(source,".state/devices.json",new{Devices=Enumerable.Range(1,9).Select(n=>new{Slot=n,Id="old-"+n,Paired=n<=2}).ToArray()});Write(target,".state/devices.json",new{Devices=Enumerable.Range(1,9).Select(n=>new{Slot=n,Id="new-"+n,Paired=n==9}).ToArray()});
        File.WriteAllText(Path.Combine(source,".state/server.pfx"),"synthetic");File.WriteAllText(Path.Combine(source,".state/root.cer"),"synthetic");Write(source,".state/network.json",new{Address="192.0.2.1",Pfx=Path.Combine(source,".state/server.pfx"),Password="synthetic"});
        foreach(string root in new[]{source,target}){bool original=root==source;Write(root,folder+"audio/workspace.json",new{working=new{mix=new{channels=original?new[]{1,2}:new[]{7,8}},device=original?"original-device":""},profiles=new[]{new{id="shared",name=original?"Original":"Current"},new{id=original?"original-only":"installed-only",name="Extra"}}});using(var db=Database(root,false)){
            var scene=new Dictionary<string,object>{{"name",original?"Original":"Edited"},{"cameraId","new-1"}};if(original)scene["missingProperty"]="restored";Put(db,"scenes","common",scene);
            Put(db,"settings","media",new[]{new{id="shared",name=original?"Original":"Edited"},new{id=original?"source-only":"installed-only",name="Extra"}});
        }using(var db=Database(root,true)){Put(db,"verse_lists","shared",new{name=original?"Original":"Edited"},true);if(!original)Put(db,"verse_lists","installed-extra",new{name="Keep me"},true);}}
        Run(source,target);var devices=((IList)Read(target,".state/devices.json")["Devices"]).Cast<object>().ToArray();Check((string)((Dictionary<string,object>)devices[0])["Id"]=="old-1","Original phone not restored.");Check((string)((Dictionary<string,object>)devices[8])["Id"]=="new-9","Installed pairing overwritten.");Check((string)Read(target,".state/network.json")["Pfx"]==Path.GetFullPath(Path.Combine(target,".state/server.pfx")),"Certificate path was not relocated.");
        var audio=Read(target,folder+"audio/workspace.json");var working=(Dictionary<string,object>)audio["working"];var mix=(Dictionary<string,object>)working["mix"];Check(((IList)mix["channels"]).Cast<object>().Select(Convert.ToInt32).SequenceEqual(new[]{7,8}),"Current audio mix overwritten.");Check((string)working["device"]=="original-device","Missing device binding not restored.");var profiles=((IList)audio["profiles"]).Cast<object>().Cast<Dictionary<string,object>>().ToArray();Check(profiles.Length==3&&(string)profiles[0]["name"]=="Current","Audio profile union failed.");
        using(var db=new SqliteDatabase(Path.Combine(target,folder+"songs.db"))){var scene=(Dictionary<string,object>)Get(db,"scenes","common");Check((string)scene["name"]=="Edited"&&(string)scene["cameraId"]=="old-1"&&(string)scene["missingProperty"]=="restored","Scene edits/bindings not preserved.");var media=(object[])Get(db,"settings","media");Check(media.Length==3&&(string)((Dictionary<string,object>)media[0])["name"]=="Edited","Media library union failed.");}
        using(var db=new SqliteDatabase(Path.Combine(target,folder+"sermons.db"))){Check(db.Query("SELECT id FROM verse_lists").Count==2,"Installed extra Verse List lost.");Check((string)((Dictionary<string,object>)Get(db,"verse_lists","shared",true))["name"]=="Edited","Current Verse List overwritten.");}
        string backup=Directory.GetDirectories(Path.Combine(target,".state/migration-backups")).Single();Check(File.Exists(Path.Combine(backup,folder+"songs.db")),"Database rollback backup missing.");string before=File.ReadAllText(Path.Combine(target,".state/devices.json"));Run(source,target);Check(before==File.ReadAllText(Path.Combine(target,".state/devices.json")),"Repeat merge changed phone identities.");
        Console.WriteLine("Workspace merge: private backups, original phones, installed pairing, relocated certificate, scene bindings, media union, extra Verse Lists, current audio mix and repeat-run safety: PASS");return 0;
    }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}
