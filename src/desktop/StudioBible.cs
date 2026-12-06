using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace Iowo {
    internal sealed partial class StudioForm {
        private bool HandleBibleMessage(Dictionary<string,object> message){string type=Json.Text(message,"type");if(type=="bibleSearch"||type=="biblePassage"){QueryBible(message);return true;}if(type!="bibleCatalogue"&&type!="bibleChapters"&&type!="bibleChapter")return false;string requestId=Json.Text(message,"requestId");try{var bible=new BibleLibrary(Path.Combine(root,".state","bibles","bible.db"));if(type=="bibleCatalogue")Post(new{type="bibleCatalogue",requestId,catalogue=bible.Catalogue()});else{string translation=Json.Text(message,"translation");int book=Convert.ToInt32(message["book"]);if(type=="bibleChapters")Post(new{type="bibleChapters",requestId,translation,book,chapters=bible.Chapters(translation,book)});else{int chapter=Convert.ToInt32(message["chapter"]);Post(new{type="bibleChapter",requestId,translation,book,chapter,verses=bible.Chapter(translation,book,chapter)});}}}catch(Exception error){Post(new{type="bibleError",requestId,message=error.Message});}return true;}
        private async void QueryBible(Dictionary<string,object> m){string requestId=Json.Text(m,"requestId"),type=Json.Text(m,"type");try{var result=await Task.Run(()=>{var bible=new BibleLibrary(Path.Combine(root,".state","bibles","bible.db"));string code=Json.Text(m,"translation");if(type=="bibleSearch")return bible.Search(code,Json.Text(m,"query"),m.ContainsKey("offset")?Convert.ToInt32(m["offset"]):0);int ch=Convert.ToInt32(m["chapter"]);return bible.Passage(code,Convert.ToInt32(m["book"]),ch,Convert.ToInt32(m["start"]),m.ContainsKey("endChapter")?Convert.ToInt32(m["endChapter"]):ch,Convert.ToInt32(m["end"]));});if(!closing)Post(new{type,requestId,result});}catch(Exception error){if(!closing)Post(new{type="bibleError",requestId,message=error.Message});}}
    }
}
