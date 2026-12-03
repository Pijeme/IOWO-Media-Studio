using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using Iowo;
internal static class SuiteStorageTests {
 static JavaScriptSerializer json=new JavaScriptSerializer();static int passed;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;Console.WriteLine(name+": PASS");}
 static Dictionary<string,object> Remote(string id,int version,string name,bool deleted=false){return new Dictionary<string,object>{{"id",id},{"version",version},{"deleted",deleted},{"setlist",deleted?null:(object)new Dictionary<string,object>{{"name",name},{"items",new[]{"missing-master-song","missing-master-song"}},{"service_date","2026-12-06"}}}};}
 static Dictionary<string,object> Dict(object value){return json.Deserialize<Dictionary<string,object>>(json.Serialize(value));}
 static int Main(){string folder=Path.Combine(Path.GetTempPath(),"iowo-suite-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);try{
  var library=new SongLibrary(Path.Combine(folder,"songs.db"));library.UseAccount("AO-1");library.SaveSetlist("list-1","Local Sunday",new[]{"missing-master-song","missing-master-song"});
  Check(library.Setlists().Length==1&&library.SetlistOutbox("AO-1").Length==1,"Offline account setlist queues missing and repeated song references");
  library.UseAccount("Pastor-2");Check(library.Setlists().Length==0&&library.SetlistOutbox("Pastor-2").Length==0,"Other account cannot see queued setlists");library.UseAccount("AO-1");
  var pending=Dict(library.SetlistOutbox("AO-1")[0]);library.ReceiveSetlist("AO-1",Remote("list-1",1,"Local Sunday"),Convert.ToString(pending["mutation_id"]));Check(library.SetlistOutbox("AO-1").Length==0,"Acknowledged mutation clears its durable outbox entry");
  library.SaveSetlist("list-1","Changed locally",new[]{"another-song"});library.ReceiveSetlist("AO-1",Remote("list-1",2,"Changed online"));Check(library.SetlistConflicts("AO-1").Length==1&&Convert.ToString(Dict(library.Setlists()[0])["name"])=="Changed locally","Cloud conflict preserves local content and both versions");
  library.ResolveSetlist("AO-1","list-1",false);pending=Dict(library.SetlistOutbox("AO-1")[0]);Check(Convert.ToInt32(pending["base_version"])==2,"Keep local resolution retries against the reviewed cloud version");
  library.SaveSetlist("list-1","Edited while sending",new[]{"late-edit"});library.ReceiveSetlist("AO-1",Remote("list-1",3,"Changed locally"),Convert.ToString(pending["mutation_id"]));Check(Convert.ToString(Dict(library.Setlists()[0])["name"])=="Edited while sending"&&library.SetlistConflicts("AO-1").Length==1,"In-flight acknowledgement never erases a newer edit");
  library.ResolveSetlist("AO-1","list-1",true);Check(Convert.ToString(Dict(library.Setlists()[0])["name"])=="Changed locally"&&library.SetlistOutbox("AO-1").Length==0,"Use online resolution applies only the reviewed copy");
  library.DeleteSetlist("list-1");Check(library.Setlists().Length==0&&Convert.ToBoolean(Dict(library.SetlistOutbox("AO-1")[0])["deleted"]),"Offline deletion retains a tombstone for cloud sync");
  pending=Dict(library.SetlistOutbox("AO-1")[0]);library.ReceiveSetlist("AO-1",Remote("list-1",4,"",true),Convert.ToString(pending["mutation_id"]));library.ReceiveSetlist("AO-1",Remote("list-1",3,"Old cloud data"));Check(library.Setlists().Length==0,"An older snapshot cannot resurrect a synchronized tombstone");
  library.PutRecord("lyrics_presets","style-1",new{name="Large lower",style=new{size=90,color="#ffffff"}});library.PutRecord("scenes","scene-1",new{kind="composition",name="PIP",layers=new[]{new{kind="camera",source=1,w=1,h=1}}});Check(new SongLibrary(Path.Combine(folder,"songs.db")).Records("lyrics_presets").Length==1&&library.Records("scenes").Length==1,"Styles and composition layers survive reopening SQLite");
  library.Backup(Path.Combine(folder,"backup.db"));Check(new SongLibrary(Path.Combine(folder,"backup.db")).Records("scenes").Length==1,"SQLite creates a consistent restorable backup");
  Console.WriteLine(passed+" storage checks passed.");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}finally{Directory.Delete(folder,true);}}
}
