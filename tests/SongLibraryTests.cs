using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Iowo;
internal static class SongLibraryTests {
    static int count;
    static void Assert(bool condition,string label){if(!condition)throw new Exception(label);Console.WriteLine("PASS "+label);count++;}
    static int Main(string[] args){
        string root=Path.Combine(Path.GetTempPath(),"iowo-song-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try{
            string db=Path.Combine(root,"songs.db"),input=Path.Combine(root,"master.json");var json=new JavaScriptSerializer();
            var song=new Dictionary<string,object>{{"songId","test-en-1"},{"title","Original Test Song"},{"artist","Test Artist"},{"language","English"},{"source",new Dictionary<string,object>{{"origin","authorized fixture"}}},{"sections",new object[]{new{id="V1",lyrics=new[]{"A test line","Second line"}},new{id="C1",lyrics=new[]{"Test chorus"}}}},{"arrangement",new[]{"V1","C1","V1"}}};
            var other=new {songId="test-ceb-1",title="Gugma nga awit",artist="Tést Artist",language="Cebuano",sections=new object[]{new{id="V1",lyrics=new[]{"Linya sa pagsulay"}}},arrangement=new[]{"V1"}};
            var groups=new Dictionary<string,object>{{"English",new object[]{song}},{"Cebuano",new object[]{other}},{"Tagalog",new object[0]}};
            var rootObject=new Dictionary<string,object>{{"schemaVersion",1},{"release","fixture-1"},{"songsByLanguage",groups}};File.WriteAllText(input,json.Serialize(rootObject));
            var library=new SongLibrary(db);Assert(library.List("","","").Length==0,"New SQLite library is empty");
            Assert(library.Import(input,"English")==1&&library.List("","","").Length==1,"Language filter imports only selected language");
            library=new SongLibrary(db);Assert(library.List("original","English","").Length==1&&library.List("","Cebuano","").Length==0,"Song persists after reopening and searches by title/language");
            var got=(Dictionary<string,object>)library.Get("test-en-1");
            Assert((string)got["artist"]=="Test Artist"&&got.ContainsKey("source")&&((object[])got["arrangement"]).Length==3,"Stable ID, artist, repeated arrangement and source metadata survive");
            var onePack=new{schemaVersion=1,songsByLanguage=new Dictionary<string,object>{{"Cebuano",new object[]{other}}}};File.WriteAllText(input,json.Serialize(onePack));
            Assert(library.Import(input,"")==1&&library.List("","Cebuano","").Length==1,"Single-language JSON pack imports when all languages are selected");
            bool wrongPack=false;try{library.Import(input,"English");}catch(ArgumentException){wrongPack=true;}
            Assert(wrongPack&&library.List("","","").Length==2,"Choosing a language missing from a single-language pack is rejected safely");
            File.WriteAllText(input,json.Serialize(rootObject));
            Assert(library.Import(input,"")==2&&library.List("","","").Length==2,"Import all adds other languages without duplicates");
            Assert(library.List("GUGMA","Cebuano","Tést Artist").Length==1,"Search handles Unicode titles and artist filter");
            using(var connection=new SqliteDatabase(db)){
                Assert(connection.Query("SELECT section_id FROM song_arrangements WHERE song_id=? ORDER BY position","test-en-1").Select(r=>r[0]).SequenceEqual(new[]{"V1","C1","V1"}),"SQLite retains section progression including repeated sections");
                connection.Execute("INSERT INTO setlists(id,name) VALUES(?,?)","test-list","Test list");connection.Execute("INSERT INTO setlist_items(setlist_id,position,song_id) VALUES(?,?,?)","test-list","0","test-en-1");
            }
            library.Import(input,"");using(var connection=new SqliteDatabase(db))Assert(connection.Query("SELECT song_id FROM setlist_items WHERE setlist_id=?","test-list").Count==1,"Reimport keeps existing setlist references");
            library.SaveSetlist("manual-list","Sunday set",new[]{"test-ceb-1","test-en-1","test-ceb-1"});
            var lists=library.Setlists();Assert(lists.Length==2,"Multiple prepared setlists persist");
            using(var connection=new SqliteDatabase(db))Assert(connection.Query("SELECT song_id FROM setlist_items WHERE setlist_id=? ORDER BY position","manual-list").Select(x=>x[0]).SequenceEqual(new[]{"test-ceb-1","test-en-1","test-ceb-1"}),"Setlist song order and repeats persist");
            bool invalidSetlist=false;try{library.SaveSetlist("manual-list","Changed",new[]{"missing-song"});}catch(InvalidOperationException){invalidSetlist=true;}
            using(var connection=new SqliteDatabase(db))Assert(invalidSetlist&&connection.Query("SELECT song_id FROM setlist_items WHERE setlist_id=?","manual-list").Count==3,"Invalid setlist rolls back without losing existing order");
            library.DeleteSetlist("manual-list");Assert(library.Setlists().Length==1&&library.List("","","").Length==2,"Deleting a setlist retains the library songs");
            var editable=(Dictionary<string,object>)library.Get("test-en-1");editable["title"]="Edited test song";library.SaveSong(editable);
            Assert(library.List("Edited","English","").Length==1&&((Dictionary<string,object>)library.Get("test-en-1")).ContainsKey("source"),"Song editing preserves stable ID and source metadata");
            bool conflict=false;try{library.Import(input,"");}catch(ArgumentException){conflict=true;}
            Assert(conflict&&library.List("Edited","English","").Length==1&&library.List("","Cebuano","").Length==1,"Conflicting reimport preserves edits and rolls back the whole import");
            song["arrangement"]=new[]{"missing"};File.WriteAllText(input,json.Serialize(rootObject));bool rejected=false;try{library.Import(input,"");}catch(ArgumentException){rejected=true;}
            Assert(rejected&&library.List("","","").Length==2&&((object[])((Dictionary<string,object>)library.Get("test-en-1"))["arrangement"]).Length==3,"Invalid file is rejected without modifying existing songs");
            Assert(File.ReadAllBytes(db).Take(15).SequenceEqual(System.Text.Encoding.ASCII.GetBytes("SQLite format 3")),"Database uses SQLite format");
            var manifestDir=Path.Combine(root,"manifest-test");Directory.CreateDirectory(manifestDir);var verified=Path.Combine(manifestDir,"english.json");File.WriteAllText(verified,json.Serialize(onePack));
            string digest;using(var sha=System.Security.Cryptography.SHA256.Create())digest=BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(verified))).Replace("-","").ToLowerInvariant();
            File.WriteAllText(Path.Combine(manifestDir,"manifest.json"),json.Serialize(new{manifestVersion=1,lyricsSchemaVersion=1,files=new Dictionary<string,object>{{"english.json",new{sizeBytes=new FileInfo(verified).Length,sha256=digest}}}}));
            var verifiedDb=new SongLibrary(Path.Combine(manifestDir,"verified.db"));Assert(verifiedDb.Import(verified,"")==1,"Matching manifest permits import");
            File.AppendAllText(verified," ");bool badManifest=false;try{verifiedDb.Import(verified,"");}catch(ArgumentException){badManifest=true;}Assert(badManifest&&verifiedDb.List("","","").Length==1,"Manifest mismatch rejects altered file without changing the library");
            var largeGroups=new Dictionary<string,object>();foreach(var group in new[]{new{Language="Cebuano",Count=622},new{Language="English",Count=443},new{Language="Tagalog",Count=319}}){
                largeGroups[group.Language]=Enumerable.Range(1,group.Count).Select(i=>(object)new{songId=group.Language+"-test-"+i,title="Generated test song "+i,artist="Test Artist "+(i%12),language=group.Language,sections=new[]{new{id="V1",lyrics=new[]{"Original placeholder line "+i}},new{id="C1",lyrics=new[]{"Original test chorus"}}},arrangement=new[]{"V1","C1","V1"},source=new{fixture=true}}).ToArray();
            }
            File.WriteAllText(input,json.Serialize(new{schemaVersion=1,songsByLanguage=largeGroups}));var bulk=new SongLibrary(Path.Combine(root,"bulk.db"));
            Assert(bulk.Import(input,"")==1384&&bulk.List("","Cebuano","").Length==622&&bulk.List("","English","").Length==443&&bulk.List("","Tagalog","").Length==319,"Full-size generated fixture imports all 1,384 songs in three language groups");
            if(args.Length>0)TestPrivatePacks(args[0],root);
            Console.WriteLine(count+" song-library checks passed.");return 0;
        }catch(Exception e){Console.Error.WriteLine("FAIL "+e);return 1;}
        finally{string resolved=Path.GetFullPath(root),temp=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;if(resolved.StartsWith(temp,StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(resolved).StartsWith("iowo-song-test-",StringComparison.Ordinal)&&Directory.Exists(resolved))Directory.Delete(resolved,true);}
    }
    static void TestPrivatePacks(string directory,string tempRoot){
        var json=new JavaScriptSerializer{MaxJsonLength=64*1024*1024,RecursionLimit=128};
        var masterPath=Path.Combine(directory,"master_lyrics.json");
        var root=(Dictionary<string,object>)json.DeserializeObject(File.ReadAllText(masterPath,System.Text.Encoding.UTF8));
        var groups=(Dictionary<string,object>)root["songsByLanguage"];
        var expected=new Dictionary<string,string>();var artists=new HashSet<string>(StringComparer.Ordinal);
        foreach(var group in groups)foreach(var item in (object[])group.Value){var song=(Dictionary<string,object>)item;expected.Add((string)song["songId"],json.Serialize(song));artists.Add((string)song["artist"]);}
        var master=new SongLibrary(Path.Combine(tempRoot,"private-master.db"));
        Assert(master.Import(masterPath,"")==1384&&master.List("","Cebuano","").Length==622&&master.List("","English","").Length==443&&master.List("","Tagalog","").Length==319,"Fresh Drive master imports all expected language counts");
        using(var db=new SqliteDatabase(Path.Combine(tempRoot,"private-master.db"))){
            var rows=db.Query("SELECT id,source_json FROM songs");Assert(rows.Count==expected.Count&&rows.All(row=>expected.ContainsKey(row[0])&&expected[row[0]]==row[1]),"Every Drive song ID and complete source metadata survives import");
            Assert(db.Query("SELECT DISTINCT artist FROM songs").Count==artists.Count,"Drive artist categorization is preserved");
        }
        var packs=new SongLibrary(Path.Combine(tempRoot,"private-packs.db"));int total=0;
        foreach(var pair in new[]{new[]{"cebuano.json","Cebuano","622"},new[]{"english.json","English","443"},new[]{"tagalog.json","Tagalog","319"}}){
            int imported=packs.Import(Path.Combine(directory,pair[0]),pair[1]);if(imported!=Int32.Parse(pair[2]))throw new Exception("Language pack count mismatch for "+pair[1]);total+=imported;
        }
        Assert(total==1384&&packs.List("","","").Length==1384,"All three individual Drive language packs import independently");
        using(var db=new SqliteDatabase(Path.Combine(tempRoot,"private-packs.db"))){
            var rows=db.Query("SELECT id,source_json FROM songs");Assert(rows.Count==expected.Count&&rows.All(row=>expected.ContainsKey(row[0])&&expected[row[0]]==row[1]),"Individual packs preserve the same IDs, sections, arrangements and metadata as the master");
        }
    }
}
