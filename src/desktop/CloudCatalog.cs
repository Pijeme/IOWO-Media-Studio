using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Iowo {
    internal sealed class CloudSnapshot { public string AccountId{get;set;}public CloudCatalog Catalog{get;set;}public Dictionary<string,object>[] Downloaded{get;set;} }
    // Validation and staging only: no network requests or local-library writes.
    internal sealed class CloudCatalog {
        internal sealed class Entry { public string Id,Language,Revision; }
        private static readonly string[] Supported={"Cebuano","English","Tagalog"};
        private static readonly Regex Hash=new Regex("^[0-9a-f]{64}$",RegexOptions.CultureInvariant);
        private static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=64*1024*1024,RecursionLimit=128};}
        private static Dictionary<string,object> Obj(object value){var obj=value as Dictionary<string,object>;if(obj==null)throw new ArgumentException("Invalid cloud response.");return obj;}
        private static object[] ArrayOf(object value){var list=value as IList;if(list==null||value is string)throw new ArgumentException("Invalid cloud response list.");return list.Cast<object>().ToArray();}
        private static string Text(Dictionary<string,object> obj,string key){object value;if(!obj.TryGetValue(key,out value)||!(value is string)||String.IsNullOrWhiteSpace((string)value))throw new ArgumentException("Invalid cloud response field: "+key);return (string)value;}
        private static void Schema(Dictionary<string,object> obj){object version;if(!obj.TryGetValue("schema_version",out version)||Convert.ToString(version)!="1")throw new ArgumentException("Unsupported cloud schema.");}
        public string Revision{get;private set;}
        public string[] Languages{get;private set;}
        public Entry[] Songs{get;private set;}
        public static CloudCatalog Parse(string json,IEnumerable<string> requested){
            var expected=(requested??Enumerable.Empty<string>()).ToArray();if(expected.Length==0||expected.Distinct().Count()!=expected.Length||expected.Any(x=>!Supported.Contains(x)))throw new ArgumentException("Choose valid languages.");
            var root=Obj(Json().DeserializeObject(json));Schema(root);var revision=Text(root,"catalog_revision");if(!Hash.IsMatch(revision))throw new ArgumentException("Invalid catalog revision.");
            object raw;if(!root.TryGetValue("languages",out raw))throw new ArgumentException("Missing cloud languages.");var languages=ArrayOf(raw).Select(x=>x as string).ToArray();if(languages.Length!=expected.Length||languages.Distinct().Count()!=languages.Length||expected.Except(languages).Any())throw new ArgumentException("Cloud languages do not match the request.");
            if(!root.TryGetValue("songs",out raw))throw new ArgumentException("Missing cloud songs.");var ids=new HashSet<string>(StringComparer.Ordinal);var entries=new List<Entry>();foreach(var item in ArrayOf(raw)){var row=Obj(item);var entry=new Entry{Id=Text(row,"song_id"),Language=Text(row,"language"),Revision=Text(row,"revision")};if(!ids.Add(entry.Id)||!languages.Contains(entry.Language)||!Hash.IsMatch(entry.Revision))throw new ArgumentException("Invalid or duplicate cloud song.");entries.Add(entry);}
            if(!root.TryGetValue("counts",out raw))throw new ArgumentException("Missing cloud counts.");var counts=Obj(raw);if(counts.Count!=languages.Length)throw new ArgumentException("Cloud counts do not match the languages.");foreach(var language in languages){object count;int number;if(!counts.TryGetValue(language,out count)||!Int32.TryParse(Convert.ToString(count),out number)||number!=entries.Count(x=>x.Language==language))throw new ArgumentException("Cloud song counts do not match.");}
            return new CloudCatalog{Revision=revision,Languages=languages,Songs=entries.ToArray()};
        }
        public Entry[][] Batches(IDictionary<string,string> revisions){var known=revisions??new Dictionary<string,string>();var pending=Songs.Where(s=>!known.ContainsKey(s.Id)||known[s.Id]!=s.Revision).ToArray();return pending.Select((s,i)=>new{s,i}).GroupBy(x=>x.i/40).Select(g=>g.Select(x=>x.s).ToArray()).ToArray();}
        public bool Matches(CloudCatalog other){return other!=null&&Revision==other.Revision&&Languages.Length==other.Languages.Length&&!Languages.Except(other.Languages).Any();}
        public static Dictionary<string,object>[] ValidateBatch(string json,Entry[] requested){
            if(requested==null||requested.Length<1||requested.Length>40||requested.Select(x=>x.Id).Distinct().Count()!=requested.Length)throw new ArgumentException("Invalid cloud batch.");
            var root=Obj(Json().DeserializeObject(json));Schema(root);object raw;if(!root.TryGetValue("songs",out raw))throw new ArgumentException("Missing cloud batch.");var rows=ArrayOf(raw);if(rows.Length!=requested.Length)throw new ArgumentException("Incomplete cloud batch.");var result=new List<Dictionary<string,object>>();var seen=new HashSet<string>();foreach(var item in rows){var row=Obj(item);string id=Text(row,"song_id"),revision=Text(row,"revision");var expected=requested.FirstOrDefault(x=>x.Id==id);object rawSong;if(expected==null||!seen.Add(id)||revision!=expected.Revision||!row.TryGetValue("song",out rawSong))throw new ArgumentException("Cloud batch does not match the manifest.");var song=Obj(rawSong);if(Text(song,"songId")!=id||Text(song,"language")!=expected.Language)throw new ArgumentException("Cloud song identity does not match.");result.Add(song);}return result.ToArray();
        }
    }
}
