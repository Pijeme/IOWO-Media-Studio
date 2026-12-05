using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Iowo {
    // Bible-only storage is separate from songs, accounts and the source website database.
    public sealed class BibleLibrary {
        private readonly string path;
        private static readonly string[] Codes={"NIV","CEBOCB","TCB"};
        public BibleLibrary(string file){path=file;}
        private SqliteDatabase Open(){if(!File.Exists(path))throw new IOException("The offline Bible database is not installed.");var db=new SqliteDatabase(path,true);if(db.Query("PRAGMA user_version")[0][0]!="1"){db.Dispose();throw new IOException("Unsupported offline Bible database version.");}return db;}
        private static void Validate(string translation,int book,int chapter=1){if(!Codes.Contains(translation)||book<1||book>66||chapter<1||chapter>150)throw new ArgumentException("Invalid Bible selection.");}
        public object Catalogue(){if(!File.Exists(path))return new{available=false,translations=new object[0],books=new object[0]};using(var db=Open()){var translations=db.Query("SELECT code,title,label,attribution,verse_count FROM translations ORDER BY CASE code WHEN 'NIV' THEN 0 WHEN 'CEBOCB' THEN 1 ELSE 2 END").Select(r=>(object)new{code=r[0],title=r[1],label=r[2],attribution=r[3],verseCount=Int32.Parse(r[4])}).ToArray();var books=db.Query("SELECT id,name FROM books ORDER BY id").Select(r=>(object)new{id=Int32.Parse(r[0]),name=r[1],testament=Int32.Parse(r[0])<=39?"old":"new"}).ToArray();return new{available=true,translations,books};}}
        public object Chapters(string translation,int book){Validate(translation,book);using(var db=Open())return db.Query("SELECT chapter,COUNT(*),MAX(CASE WHEN verse_end>verse THEN verse_end ELSE verse END) FROM verses WHERE translation=? AND book_id=? GROUP BY chapter ORDER BY chapter",translation,book.ToString()).Select(r=>(object)new{number=Int32.Parse(r[0]),rows=Int32.Parse(r[1]),lastVerse=Int32.Parse(r[2])}).ToArray();}
        public object Chapter(string translation,int book,int chapter){Validate(translation,book,chapter);using(var db=Open())return db.Query("SELECT verse,verse_end,text,heading FROM verses WHERE translation=? AND book_id=? AND chapter=? ORDER BY verse",translation,book.ToString(),chapter.ToString()).Select(r=>(object)new{number=Int32.Parse(r[0]),end=Int32.Parse(r[1]),text=r[2],heading=r[3]}).ToArray();}
        public static object Install(string source,string destination,string sourceCommit,Dictionary<string,string> archives){
            if(Path.GetFullPath(source).Equals(Path.GetFullPath(destination),StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Source and destination must differ.");
            var hashes=new Dictionary<string,string>();foreach(string code in Codes){if(!archives.ContainsKey(code))throw new ArgumentException("Missing verified source for "+code);using(var sha=SHA256.Create())using(var stream=File.OpenRead(archives[code]))hashes[code]=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}
            Directory.CreateDirectory(Path.GetDirectoryName(destination));string staged=destination+".staging-"+Guid.NewGuid().ToString("N");var counts=new Dictionary<string,int>();
            try{using(var input=new SqliteDatabase(source,true)){input.Execute("BEGIN");
                if(input.Query("PRAGMA application_id")[0][0]!=((int)0x4249424C).ToString()||input.Query("PRAGMA user_version")[0][0]!="9")throw new IOException("The verified website Bible schema does not match this importer.");
                var editions=new Dictionary<string,string[]>();foreach(string code in Codes){var rows=input.Query("SELECT e.id,e.title,e.attribution,s.sha256,s.rights_note FROM bible_editions e JOIN bible_sources s ON s.id=e.source_id JOIN bible_import_runs r ON r.id=e.import_run_id WHERE e.translation=? AND e.is_active=1 AND e.status='ready' AND r.status='validated'",code);if(rows.Count!=1||!String.Equals(rows[0][3],hashes[code],StringComparison.OrdinalIgnoreCase))throw new IOException(code+" indexed source does not match the freshly verified archive.");editions[code]=rows[0];}
                using(var output=new SqliteDatabase(staged)){
                    output.Execute("PRAGMA foreign_keys=ON");output.Execute("BEGIN IMMEDIATE");
                    output.Execute("CREATE TABLE metadata(key TEXT PRIMARY KEY,value TEXT NOT NULL)");output.Execute("CREATE TABLE translations(code TEXT PRIMARY KEY,title TEXT NOT NULL,label TEXT NOT NULL,attribution TEXT NOT NULL,source_hash TEXT NOT NULL,rights_note TEXT NOT NULL,verse_count INTEGER NOT NULL)");output.Execute("CREATE TABLE books(id INTEGER PRIMARY KEY,name TEXT NOT NULL)");output.Execute("CREATE TABLE verses(translation TEXT NOT NULL REFERENCES translations(code),book_id INTEGER NOT NULL REFERENCES books(id),chapter INTEGER NOT NULL,verse INTEGER NOT NULL,verse_end INTEGER NOT NULL,text TEXT NOT NULL,heading TEXT NOT NULL,revision INTEGER NOT NULL,content_hash TEXT NOT NULL,notes_json TEXT NOT NULL,layout TEXT NOT NULL,PRIMARY KEY(translation,book_id,chapter,verse))");
                    output.Execute("INSERT INTO metadata VALUES('website_commit',?)",sourceCommit);output.Execute("INSERT INTO metadata VALUES('scope','Bible text and attribution only; no personal data')");
                    foreach(var book in input.Query("SELECT id,name FROM bible_books ORDER BY id"))output.Execute("INSERT INTO books VALUES(?,?)",book[0],book[1]);
                    foreach(string code in Codes){var e=editions[code];var rows=input.Query("SELECT book_id,chapter,verse,CASE WHEN verse_end>verse THEN verse_end ELSE verse END,text,heading,revision,content_hash,notes_json,layout FROM bible_verses WHERE edition_id=? AND is_active=1 ORDER BY book_id,chapter,verse",e[0]);if(rows.Select(r=>r[0]).Distinct().Count()!=66)throw new IOException(code+" does not contain all 66 books.");counts[code]=rows.Count;string label=code=="NIV"?"English · NIV":code=="CEBOCB"?"Cebuano · Ang Pulong sa Dios":"Tagalog · Ang Salita ng Diyos";output.Execute("INSERT INTO translations VALUES(?,?,?,?,?,?,?)",code,e[1],label,e[2],hashes[code],e[4],rows.Count.ToString());foreach(var row in rows)output.Execute("INSERT INTO verses VALUES(?,?,?,?,?,?,?,?,?,?,?)",new[]{code}.Concat(row).ToArray());}
                    output.Execute("PRAGMA user_version=1");output.Execute("COMMIT");if(output.Query("PRAGMA integrity_check")[0][0]!="ok")throw new IOException("Bible database integrity check failed.");
                }
            }if(File.Exists(destination)){string backup=destination+".backup-"+DateTime.UtcNow.ToString("yyyyMMddHHmmss");File.Replace(staged,destination,backup);}else File.Move(staged,destination);return new{installed=true,counts,sourceCommit};}finally{if(File.Exists(staged))File.Delete(staged);}
        }
    }
}
