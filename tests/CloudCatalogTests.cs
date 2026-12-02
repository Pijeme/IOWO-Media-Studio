using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
using Iowo;
internal static class CloudCatalogTests {
    private static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
    private static readonly string Revision=new string('a',64),Other=new string('b',64);
    private static void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine(label+": PASS");}
    private static void Reject(Action action,string label){try{action();}catch(ArgumentException){Console.WriteLine(label+": PASS");return;}throw new Exception(label);}
    private static string Manifest(int count,string revision){return Json.Serialize(new{schema_version=1,catalog_revision=revision,languages=new[]{"English"},counts=new{English=count},songs=Enumerable.Range(0,count).Select(i=>new{song_id="s"+i,language="English",revision=Revision}).ToArray()});}
    private static int Main(){try{
        var catalog=CloudCatalog.Parse(Manifest(81,Revision),new[]{"English"});var batches=catalog.Batches(new Dictionary<string,string>{{"s0",Revision}});Check(batches.Length==2&&batches[0].Length==40&&batches[1].Length==40,"Only changed songs are planned in batches of 40");
        Check(catalog.Matches(CloudCatalog.Parse(Manifest(81,Revision),new[]{"English"}))&&!catalog.Matches(CloudCatalog.Parse(Manifest(81,Other),new[]{"English"})),"Changed catalog is detected before commit");
        var requested=batches[0];var response=Json.Serialize(new{schema_version=1,songs=requested.Select(s=>new{song_id=s.Id,revision=s.Revision,song=new{songId=s.Id,language=s.Language}}).ToArray()});Check(CloudCatalog.ValidateBatch(response,requested).Length==40,"Matching downloaded batch is staged");
        Reject(()=>CloudCatalog.ValidateBatch(Json.Serialize(new{schema_version=1,songs=new object[0]}),requested),"Incomplete batch is rejected");
        var wrong=Json.Serialize(new{schema_version=1,songs=requested.Select(s=>new{song_id=s.Id,revision=Other,song=new{songId=s.Id,language=s.Language}}).ToArray()});Reject(()=>CloudCatalog.ValidateBatch(wrong,requested),"Stale batch is rejected");
        Reject(()=>CloudCatalog.Parse(Manifest(3,Revision),new[]{"Cebuano"}),"Unexpected language is rejected");
        Reject(()=>CloudCatalog.Parse(Json.Serialize(new{schema_version=1,catalog_revision=Revision,languages=new[]{"English"},counts=new{English=2},songs=new[]{new{song_id="s",language="English",revision=Revision},new{song_id="s",language="English",revision=Revision}}}),new[]{"English"}),"Duplicate song IDs are rejected");
        return 0;
    }catch(Exception error){Console.Error.WriteLine("FAIL "+error);return 1;}}
}
