using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace Iowo {
    // Local preparation records never modify the read-only Bible or account song databases.
    public sealed class SermonLibrary {
        private readonly string path;
        private static readonly string[] Tables={"verse_lists","presets","presentations","settings","notes"};
        private readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=16*1024*1024};
        public SermonLibrary(string file){path=file;Directory.CreateDirectory(Path.GetDirectoryName(path));using(var db=new SqliteDatabase(path)){int version=Int32.Parse(db.Query("PRAGMA user_version")[0][0]);if(version>1)throw new IOException("This sermon database requires a newer Studio version.");db.Execute("BEGIN IMMEDIATE");try{foreach(string table in Tables)db.Execute("CREATE TABLE IF NOT EXISTS "+table+"(id TEXT PRIMARY KEY,value TEXT NOT NULL,modified TEXT NOT NULL)");db.Execute("PRAGMA user_version=1");db.Execute("COMMIT");}catch{db.Execute("ROLLBACK");throw;}}}
        private static void Check(string table,string id){if(!Tables.Contains(table)||String.IsNullOrWhiteSpace(id)||id.Length>150)throw new ArgumentException("Invalid sermon record.");}
        public object[] Records(string table){Check(table,"list");using(var db=new SqliteDatabase(path))return db.Query("SELECT id,value,modified FROM "+table+" ORDER BY modified DESC").Select(r=>(object)new{id=r[0],value=json.DeserializeObject(r[1]),modified=r[2]}).ToArray();}
        public void Put(string table,string id,object value){Check(table,id);string text=json.Serialize(value);if(text.Length>12*1024*1024)throw new IOException("Sermon record is too large.");using(var db=new SqliteDatabase(path))db.Execute("INSERT OR REPLACE INTO "+table+" VALUES(?,?,?)",id,text,DateTime.UtcNow.ToString("o"));}
        public void Remove(string table,string id){Check(table,id);using(var db=new SqliteDatabase(path))db.Execute("DELETE FROM "+table+" WHERE id=?",id);}
        public void Backup(string destination){if(File.Exists(destination))throw new IOException("Choose a new backup filename.");using(var db=new SqliteDatabase(path))db.Execute("VACUUM INTO ?",destination);}
    }
}
