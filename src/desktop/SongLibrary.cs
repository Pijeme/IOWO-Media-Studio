using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace Iowo {
    // The platform SQLite library is available on supported Windows 10/11 systems.
    internal sealed class SqliteDatabase : IDisposable {
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_open_v2(byte[] name,out IntPtr db,int flags,IntPtr vfs);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_close(IntPtr db);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int length,out IntPtr stmt,IntPtr tail);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_bind_text(IntPtr stmt,int index,byte[] value,int length,IntPtr destructor);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_step(IntPtr stmt);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern IntPtr sqlite3_errmsg(IntPtr db);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern IntPtr sqlite3_column_text(IntPtr stmt,int column);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_column_count(IntPtr stmt);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_busy_timeout(IntPtr db,int ms);
        private IntPtr db;
        private static byte[] Utf8(string value){return Encoding.UTF8.GetBytes((value??"")+"\0");}
        private static string Text(IntPtr pointer){if(pointer==IntPtr.Zero)return "";int n=0;while(Marshal.ReadByte(pointer,n)!=0)n++;var bytes=new byte[n];Marshal.Copy(pointer,bytes,0,n);return Encoding.UTF8.GetString(bytes);}
        private void Check(int code){if(code!=0)throw new InvalidOperationException("SQLite: "+Text(sqlite3_errmsg(db)));}
        public SqliteDatabase(string path,bool readOnly=false){int code=sqlite3_open_v2(Utf8(path),out db,(readOnly?1:2|4)|0x10000,IntPtr.Zero);if(code!=0){string error=db==IntPtr.Zero?"Unable to open database":Text(sqlite3_errmsg(db));if(db!=IntPtr.Zero)sqlite3_close(db);db=IntPtr.Zero;throw new IOException(error);}sqlite3_busy_timeout(db,5000);}
        public List<string[]> Query(string sql,params string[] values){
            IntPtr stmt=IntPtr.Zero;Check(sqlite3_prepare_v2(db,Utf8(sql),-1,out stmt,IntPtr.Zero));
            try{for(int i=0;i<values.Length;i++)Check(sqlite3_bind_text(stmt,i+1,Utf8(values[i]),-1,new IntPtr(-1)));
                var rows=new List<string[]>();int rc;while((rc=sqlite3_step(stmt))==100){int count=sqlite3_column_count(stmt);var row=new string[count];for(int i=0;i<count;i++)row[i]=Text(sqlite3_column_text(stmt,i));rows.Add(row);}if(rc!=101)throw new InvalidOperationException("SQLite: "+Text(sqlite3_errmsg(db)));return rows;
            }finally{if(stmt!=IntPtr.Zero)sqlite3_finalize(stmt);}
        }
        public void Execute(string sql,params string[] values){Query(sql,values);}
        public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}
    }
    internal sealed partial class SongLibrary {
        private readonly string path;
        private static readonly string[] Languages={"Cebuano","English","Tagalog"};
        private static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=64*1024*1024,RecursionLimit=128};}
        private static Dictionary<string,object> Object(object value,string label){var result=value as Dictionary<string,object>;if(result==null)throw new ArgumentException(label+" must be an object.");return result;}
        private static object[] ArrayValue(object value,string label){var a=value as object[];if(a!=null)return a;var list=value as ArrayList;if(list!=null)return list.ToArray();throw new ArgumentException(label+" must be a list.");}
        private static string Required(Dictionary<string,object> obj,string key){object value;if(!obj.TryGetValue(key,out value)||!(value is string)||String.IsNullOrWhiteSpace((string)value))throw new ArgumentException("Missing "+key+".");return (string)value;}
        private static string Artist(Dictionary<string,object> song){object value;if(!song.TryGetValue("artist",out value)||value==null){song["artist"]="";return "";}if(!(value is string))throw new ArgumentException("Artist must be text.");return (string)value;}
        public SongLibrary(string file){path=file;Directory.CreateDirectory(Path.GetDirectoryName(path));using(var db=Open()){} }
        private SqliteDatabase Open(){
            var db=new SqliteDatabase(path);
            try{
                db.Execute("PRAGMA foreign_keys=ON");var version=Int32.Parse(db.Query("PRAGMA user_version")[0][0]);if(version>1)throw new InvalidOperationException("This song database was created by a newer version.");
                db.Execute("CREATE TABLE IF NOT EXISTS songs (id TEXT PRIMARY KEY,title TEXT NOT NULL,artist TEXT NOT NULL,language TEXT NOT NULL,source_json TEXT NOT NULL)");
                db.Execute("CREATE TABLE IF NOT EXISTS artists (name TEXT PRIMARY KEY)");
                db.Execute("CREATE TABLE IF NOT EXISTS song_sections (song_id TEXT NOT NULL,section_id TEXT NOT NULL,position INTEGER NOT NULL,payload TEXT NOT NULL,PRIMARY KEY(song_id,section_id),FOREIGN KEY(song_id) REFERENCES songs(id) ON DELETE CASCADE)");
                db.Execute("CREATE TABLE IF NOT EXISTS song_arrangements (song_id TEXT NOT NULL,position INTEGER NOT NULL,section_id TEXT NOT NULL,PRIMARY KEY(song_id,position),FOREIGN KEY(song_id) REFERENCES songs(id) ON DELETE CASCADE)");
                db.Execute("CREATE TABLE IF NOT EXISTS setlists (id TEXT PRIMARY KEY,name TEXT NOT NULL,payload TEXT NOT NULL DEFAULT '{}')");
                db.Execute("CREATE TABLE IF NOT EXISTS setlist_items (setlist_id TEXT NOT NULL,position INTEGER NOT NULL,song_id TEXT NOT NULL,PRIMARY KEY(setlist_id,position),FOREIGN KEY(setlist_id) REFERENCES setlists(id) ON DELETE CASCADE,FOREIGN KEY(song_id) REFERENCES songs(id))");
                foreach(string table in new[]{"lyrics_presets","scenes","settings","sync_queue","sync_history","pending_submissions","import_history"})db.Execute("CREATE TABLE IF NOT EXISTS "+table+" (id TEXT PRIMARY KEY,payload TEXT NOT NULL)");
                db.Execute("CREATE TABLE IF NOT EXISTS cloud_master (account_id TEXT NOT NULL,song_id TEXT NOT NULL,revision TEXT NOT NULL,payload TEXT NOT NULL,missing INTEGER NOT NULL DEFAULT 0,PRIMARY KEY(account_id,song_id))");
                db.Execute("CREATE TABLE IF NOT EXISTS cloud_local_history (id TEXT PRIMARY KEY,song_id TEXT NOT NULL,payload TEXT NOT NULL)");
                db.Execute("CREATE TABLE IF NOT EXISTS account_setlists (account TEXT NOT NULL,id TEXT NOT NULL,payload TEXT NOT NULL,version INTEGER NOT NULL DEFAULT 0,dirty INTEGER NOT NULL DEFAULT 1,deleted INTEGER NOT NULL DEFAULT 0,mutation TEXT NOT NULL,conflict TEXT,PRIMARY KEY(account,id))");
                db.Execute("CREATE INDEX IF NOT EXISTS songs_language_title ON songs(language,title)");db.Execute("PRAGMA user_version=1");return db;
            }catch{db.Dispose();throw;}
        }
        public int Import(string file,string selectedLanguage){
            if(!String.IsNullOrEmpty(selectedLanguage)&&!Languages.Contains(selectedLanguage))throw new ArgumentException("Choose a supported language.");
            var info=new FileInfo(file);if(!info.Exists||info.Length>32L*1024*1024)throw new ArgumentException("Choose a JSON file smaller than 32 MB.");
            var manifestPath=Path.Combine(info.DirectoryName,"manifest.json");
            if(File.Exists(manifestPath)){
                var manifest=Object(Serializer().DeserializeObject(File.ReadAllText(manifestPath,Encoding.UTF8)),"Manifest");object version,schema,entries;
                if(manifest.TryGetValue("manifestVersion",out version)&&manifest.TryGetValue("lyricsSchemaVersion",out schema)){
                    if(Convert.ToString(version)!="1"||Convert.ToString(schema)!="1"||!manifest.TryGetValue("files",out entries))throw new ArgumentException("Unsupported lyrics manifest.");
                    var files=Object(entries,"Manifest files");object entryValue;if(!files.TryGetValue(info.Name,out entryValue))throw new ArgumentException("This JSON file is not listed in the lyrics manifest.");
                    var entry=Object(entryValue,"Manifest entry");object size;if(!entry.TryGetValue("sizeBytes",out size)||Convert.ToInt64(size)!=info.Length)throw new ArgumentException("The lyrics file size does not match its manifest.");
                    string expected=Required(entry,"sha256"),actual;using(var sha=SHA256.Create())using(var stream=File.OpenRead(info.FullName))actual=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
                    if(!String.Equals(expected,actual,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("The lyrics file checksum does not match its manifest.");
                }
            }
            string raw=File.ReadAllText(file,Encoding.UTF8);return ImportJson(raw,selectedLanguage,false);
        }
        private int ImportJson(string raw,string selectedLanguage,bool allowUpdate){
            var json=Serializer();var root=Object(json.DeserializeObject(raw),"Master lyrics");object schema;
            if(!root.TryGetValue("schemaVersion",out schema)||Convert.ToString(schema)!="1")throw new ArgumentException("Unsupported lyrics schema version.");
            object grouped;if(!root.TryGetValue("songsByLanguage",out grouped))throw new ArgumentException("Missing songsByLanguage.");
            var groups=Object(grouped,"songsByLanguage");if(groups.Count==0||groups.Keys.Any(key=>!Languages.Contains(key)))throw new ArgumentException("Unsupported language pack.");
            if(!String.IsNullOrEmpty(selectedLanguage)&&!groups.ContainsKey(selectedLanguage))throw new ArgumentException("This file does not contain the selected language.");
            var pending=new List<Dictionary<string,object>>();var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(string language in Languages){object group;if(!groups.TryGetValue(language,out group))continue;
                foreach(var value in ArrayValue(group,language)){
                    var song=Object(value,"Song");string id=Required(song,"songId");Required(song,"title");Artist(song);if(Required(song,"language")!=language||!seen.Add(id))throw new ArgumentException("Duplicate song ID or inconsistent language.");
                    object sectionValue,arrangementValue;if(!song.TryGetValue("sections",out sectionValue)||!song.TryGetValue("arrangement",out arrangementValue))throw new ArgumentException("Song requires sections and arrangement.");
                    var sections=ArrayValue(sectionValue,"Sections");var arrangement=ArrayValue(arrangementValue,"Arrangement");if(sections.Length==0||arrangement.Length==0)throw new ArgumentException("Song sections and arrangement cannot be empty.");
                    var ids=new HashSet<string>(StringComparer.Ordinal);foreach(var item in sections){var section=Object(item,"Section");if(!ids.Add(Required(section,"id")))throw new ArgumentException("Duplicate section ID.");object lyrics;if(!section.TryGetValue("lyrics",out lyrics)||ArrayValue(lyrics,"Lyrics").Any(x=>!(x is string)))throw new ArgumentException("Lyrics must be text lines.");}
                    foreach(var item in arrangement)if(!(item is string)||!ids.Contains((string)item))throw new ArgumentException("Arrangement refers to an unknown section.");
                    if(String.IsNullOrEmpty(selectedLanguage)||language==selectedLanguage)pending.Add(song);
                }
            }
            using(var db=Open()){
                db.Execute("BEGIN IMMEDIATE");
                try{foreach(var song in pending){string id=Required(song,"songId"),title=Required(song,"title"),artist=Artist(song),language=Required(song,"language");
                    var existing=db.Query("SELECT source_json FROM songs WHERE id=?",id);
                    if(!allowUpdate&&existing.Count>0&&existing[0][0]!=json.Serialize(song))throw new ArgumentException("Song "+id+" already exists with different content. Import stopped to protect your edits.");
                    if(!String.IsNullOrWhiteSpace(artist))db.Execute("INSERT OR IGNORE INTO artists(name) VALUES(?)",artist);
                    db.Execute("INSERT OR IGNORE INTO songs(id,title,artist,language,source_json) VALUES(?,?,?,?,?)",id,title,artist,language,json.Serialize(song));
                    db.Execute("UPDATE songs SET title=?,artist=?,language=?,source_json=? WHERE id=?",title,artist,language,json.Serialize(song),id);
                    db.Execute("DELETE FROM song_arrangements WHERE song_id=?",id);db.Execute("DELETE FROM song_sections WHERE song_id=?",id);
                    var sections=ArrayValue(song["sections"],"Sections");for(int i=0;i<sections.Length;i++){var section=Object(sections[i],"Section");db.Execute("INSERT INTO song_sections(song_id,section_id,position,payload) VALUES(?,?,?,?)",id,Required(section,"id"),i.ToString(),json.Serialize(section));}
                    var arrangement=ArrayValue(song["arrangement"],"Arrangement");for(int i=0;i<arrangement.Length;i++)db.Execute("INSERT INTO song_arrangements(song_id,position,section_id) VALUES(?,?,?)",id,i.ToString(),(string)arrangement[i]);
                }
                db.Execute("INSERT INTO import_history(id,payload) VALUES(?,?)",Guid.NewGuid().ToString("N"),json.Serialize(new{importedAt=DateTime.UtcNow.ToString("o"),language=selectedLanguage,count=pending.Count,sourceMetadata=root.Where(x=>x.Key!="songsByLanguage").ToDictionary(x=>x.Key,x=>x.Value)}));
                db.Execute("COMMIT");}catch{try{db.Execute("ROLLBACK");}catch{}throw;}
            }
            return pending.Count;
        }
        public object[] List(string search,string language,string artist){
            using(var db=Open()){var rows=db.Query("SELECT id,title,artist,language FROM songs ORDER BY title COLLATE NOCASE");return rows.Where(r=>(String.IsNullOrEmpty(language)||r[3]==language)&&(String.IsNullOrEmpty(artist)||r[2]==artist)&&(String.IsNullOrWhiteSpace(search)||r[1].IndexOf(search,StringComparison.CurrentCultureIgnoreCase)>=0||r[2].IndexOf(search,StringComparison.CurrentCultureIgnoreCase)>=0)).Select(r=>(object)new{id=r[0],title=r[1],artist=r[2],language=r[3]}).ToArray();}
        }
        public object Get(string id){using(var db=Open()){var rows=db.Query("SELECT source_json FROM songs WHERE id=?",id);if(rows.Count==0)throw new ArgumentException("Song was not found.");return Serializer().DeserializeObject(rows[0][0]);}}
        public Dictionary<string,string> CloudRevisions(string account){using(var db=Open())return db.Query("SELECT c.song_id,c.revision,c.payload,s.source_json FROM cloud_master c JOIN songs s ON s.id=c.song_id WHERE c.account_id=? AND c.missing=0",account).Where(row=>SameJson(row[2],row[3])).ToDictionary(row=>row[0],row=>row[1]);}
        private static object Canonical(object value){var dict=value as Dictionary<string,object>;if(dict!=null)return new SortedDictionary<string,object>(dict.ToDictionary(pair=>pair.Key,pair=>Canonical(pair.Value)),StringComparer.Ordinal);var list=value as IList;if(list!=null)return list.Cast<object>().Select(Canonical).ToArray();return value;}
        private static bool SameJson(string a,string b){return Serializer().Serialize(Canonical(Serializer().DeserializeObject(a)))==Serializer().Serialize(Canonical(Serializer().DeserializeObject(b)));}
        public string ApplyCloud(CloudSnapshot snapshot,bool useOnline){
            if(snapshot==null||snapshot.Catalog==null||String.IsNullOrWhiteSpace(snapshot.AccountId))throw new ArgumentException("Invalid cloud snapshot.");
            string stage=Path.Combine(Path.GetDirectoryName(path),"cloud-stage-"+Guid.NewGuid().ToString("N")+".db");
            try{var validation=new SongLibrary(stage);var groups=Languages.ToDictionary(language=>language,language=>(object)snapshot.Downloaded.Where(song=>Required(song,"language")==language).ToArray());if(snapshot.Downloaded.Length>0)validation.ImportJson(Serializer().Serialize(new{schemaVersion=1,songsByLanguage=groups}),"",true);
                using(var source=new SqliteDatabase(stage))using(var db=Open()){int applied=0,preserved=0,removed=0;var catalog=snapshot.Catalog.Songs.ToDictionary(song=>song.Id);db.Execute("BEGIN IMMEDIATE");try{
                    db.Execute("UPDATE cloud_master SET missing=1 WHERE account_id=?",snapshot.AccountId);
                    foreach(var entry in snapshot.Catalog.Songs)db.Execute("UPDATE cloud_master SET missing=0 WHERE account_id=? AND song_id=?",snapshot.AccountId,entry.Id);
                    foreach(var gone in db.Query("SELECT song_id,payload FROM cloud_master WHERE account_id=? AND missing=1",snapshot.AccountId)){
                        var cur=db.Query("SELECT source_json FROM songs WHERE id=?",gone[0]);
                        if(cur.Count>0&&SameJson(cur[0][0],gone[1])){
                            db.Execute("DELETE FROM setlist_items WHERE song_id=?",gone[0]);
                            RemoveScopedSongReferences(db,gone[0]);
                            db.Execute("DELETE FROM songs WHERE id=?",gone[0]);
                            removed++;
                        }
                        db.Execute("DELETE FROM cloud_master WHERE account_id=? AND song_id=?",snapshot.AccountId,gone[0]);
                    }
                    foreach(var row in source.Query("SELECT id,title,artist,language,source_json FROM songs")){CloudCatalog.Entry entry;if(!catalog.TryGetValue(row[0],out entry)||entry.Language!=row[3])throw new ArgumentException("Downloaded song does not match the verified catalog.");var current=db.Query("SELECT source_json FROM songs WHERE id=?",row[0]);var baseline=db.Query("SELECT payload FROM cloud_master WHERE account_id=? AND song_id=?",snapshot.AccountId,row[0]);bool edited=current.Count>0&&!SameJson(current[0][0],row[4])&&(baseline.Count==0||!SameJson(current[0][0],baseline[0][0]));
                        if(edited&&!useOnline)preserved++;else{if(edited)db.Execute("INSERT INTO cloud_local_history(id,song_id,payload) VALUES(?,?,?)",Guid.NewGuid().ToString("N"),row[0],current[0][0]);if(!String.IsNullOrWhiteSpace(row[2]))db.Execute("INSERT OR IGNORE INTO artists(name) VALUES(?)",row[2]);db.Execute("INSERT OR IGNORE INTO songs(id,title,artist,language,source_json) VALUES(?,?,?,?,?)",row[0],row[1],row[2],row[3],row[4]);db.Execute("UPDATE songs SET title=?,artist=?,language=?,source_json=? WHERE id=?",row[1],row[2],row[3],row[4],row[0]);db.Execute("DELETE FROM song_sections WHERE song_id=?",row[0]);db.Execute("DELETE FROM song_arrangements WHERE song_id=?",row[0]);foreach(var section in source.Query("SELECT section_id,position,payload FROM song_sections WHERE song_id=?",row[0]))db.Execute("INSERT INTO song_sections(song_id,section_id,position,payload) VALUES(?,?,?,?)",row[0],section[0],section[1],section[2]);foreach(var arrangement in source.Query("SELECT position,section_id FROM song_arrangements WHERE song_id=?",row[0]))db.Execute("INSERT INTO song_arrangements(song_id,position,section_id) VALUES(?,?,?)",row[0],arrangement[0],arrangement[1]);applied++;}
                        db.Execute("INSERT OR REPLACE INTO cloud_master(account_id,song_id,revision,payload,missing) VALUES(?,?,?,?,0)",snapshot.AccountId,row[0],entry.Revision,row[4]);
                    }
                    db.Execute("INSERT INTO sync_history(id,payload) VALUES(?,?)",Guid.NewGuid().ToString("N"),Serializer().Serialize(new{account=snapshot.AccountId,revision=snapshot.Catalog.Revision,completed=DateTime.UtcNow.ToString("o"),applied,preserved,removed}));db.Execute("COMMIT");return "Online library checked: "+snapshot.Catalog.Songs.Length+" songs; "+applied+" updated, "+removed+" removed, "+preserved+" local edits preserved.";
                }catch{db.Execute("ROLLBACK");throw;}}
            }finally{if(File.Exists(stage))File.Delete(stage);}
        }
        // Only personal additions and edits, not the downloaded shared catalogue.
        public object[] PersonalSongRecords(){using(var db=Open()){
            return db.Query("SELECT s.id,s.source_json,c.payload FROM songs s LEFT JOIN cloud_master c ON c.account_id=? AND c.song_id=s.id",WorkAccount)
                .Where(row=>String.IsNullOrEmpty(row[2])||!SameJson(row[1],row[2]))
                .Select(row=>(object)new{id=row[0],value=Serializer().DeserializeObject(row[1])}).ToArray();
        }}
        public void ApplyPersonalSong(string id,object value,bool deleted){
            if(!deleted){var data=Object(value,"Personal song");if(Required(data,"songId")!=id)throw new ArgumentException("Song ID mismatch.");SaveSong(data);return;}
            // Removing a private edit restores the downloaded master, when available.
            using(var db=Open()){var rows=db.Query("SELECT payload FROM cloud_master WHERE account_id=? AND song_id=?",WorkAccount,id);if(rows.Count>0){SaveSong(Serializer().DeserializeObject(rows[0][0]));return;}
                // Do not cascade an online deletion into this laptop's setlists.
                db.Execute("DELETE FROM songs WHERE id=?",id);
            }
        }
        public void SaveSong(object value){var song=Object(value,"Song");string language=Required(song,"language");if(!Languages.Contains(language))throw new ArgumentException("Choose a supported language.");
            var groups=Languages.ToDictionary(x=>x,x=>(object)(x==language?new[]{song}:new Dictionary<string,object>[0]));
            ImportJson(Serializer().Serialize(new{schemaVersion=1,songsByLanguage=groups}),language,true);
        }
        public void DeleteSong(string id){if(String.IsNullOrWhiteSpace(id))throw new ArgumentException("Select a song to delete.");using(var db=Open()){db.Execute("BEGIN IMMEDIATE");try{if(db.Query("SELECT id FROM songs WHERE id=?",id).Count==0)throw new ArgumentException("Song was not found.");db.Execute("DELETE FROM setlist_items WHERE song_id=?",id);RemoveScopedSongReferences(db,id);db.Execute("DELETE FROM songs WHERE id=?",id);db.Execute("COMMIT");}catch{try{db.Execute("ROLLBACK");}catch{}throw;}}}
        public object[] Setlists(){if(WorkAccount.Length>0)return ScopedSetlists();using(var db=Open()){return db.Query("SELECT id,name FROM setlists ORDER BY name COLLATE NOCASE").Select(r=>(object)new{id=r[0],name=r[1],items=db.Query("SELECT song_id FROM setlist_items WHERE setlist_id=? ORDER BY position",r[0]).Select(x=>x[0]).ToArray()}).ToArray();}}
        public void SaveSetlist(string id,string name,string[] items){if(String.IsNullOrWhiteSpace(id)||String.IsNullOrWhiteSpace(name)||name.Length>150||items==null||items.Length>500)throw new ArgumentException("Enter a valid setlist name.");
            if(WorkAccount.Length>0){SaveScopedSetlist(id,name,items);return;}
            using(var db=Open()){db.Execute("BEGIN IMMEDIATE");try{db.Execute("INSERT OR IGNORE INTO setlists(id,name) VALUES(?,?)",id,name.Trim());db.Execute("UPDATE setlists SET name=? WHERE id=?",name.Trim(),id);db.Execute("DELETE FROM setlist_items WHERE setlist_id=?",id);for(int i=0;i<items.Length;i++)db.Execute("INSERT INTO setlist_items(setlist_id,position,song_id) VALUES(?,?,?)",id,i.ToString(),items[i]);db.Execute("COMMIT");}catch{try{db.Execute("ROLLBACK");}catch{}throw;}}
        }
        public void DeleteSetlist(string id){if(WorkAccount.Length>0){DeleteScopedSetlist(id);return;}using(var db=Open())db.Execute("DELETE FROM setlists WHERE id=?",id);}
        public object[] ColorBackgrounds(){using(var db=Open()){var result=new List<object>();foreach(var row in db.Query("SELECT id,payload FROM scenes ORDER BY id")){try{var item=Object(Serializer().DeserializeObject(row[1]),"Background");object kind;if(item.TryGetValue("kind",out kind)&&Convert.ToString(kind)=="color")result.Add(new{id=row[0],name=Required(item,"name"),color=Required(item,"color")});}catch(ArgumentException){} }return result.ToArray();}}
        public void SaveColorBackground(string id,string name,string color){if(String.IsNullOrWhiteSpace(id)||String.IsNullOrWhiteSpace(name)||name.Length>80||color==null||!System.Text.RegularExpressions.Regex.IsMatch(color,"^#[0-9a-fA-F]{6}$"))throw new ArgumentException("Enter a background name and a valid color.");using(var db=Open())db.Execute("INSERT OR REPLACE INTO scenes(id,payload) VALUES(?,?)",id,Serializer().Serialize(new{kind="color",name=name.Trim(),color=color.ToLowerInvariant()}));}
        public void DeleteColorBackground(string id){using(var db=Open()){var rows=db.Query("SELECT payload FROM scenes WHERE id=?",id);if(rows.Count==0)return;var item=Object(Serializer().DeserializeObject(rows[0][0]),"Background");if(Required(item,"kind")!="color")throw new ArgumentException("This is not a color background.");db.Execute("DELETE FROM scenes WHERE id=?",id);}}
    }
}
