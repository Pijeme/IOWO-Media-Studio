using System;
using System.Collections.Generic;
using System.IO;

namespace Iowo {
    internal sealed partial class StudioForm {
        private bool HandleBibleMessage(Dictionary<string,object> message){string type=Json.Text(message,"type");if(type!="bibleCatalogue"&&type!="bibleChapters"&&type!="bibleChapter")return false;string requestId=Json.Text(message,"requestId");try{var bible=new BibleLibrary(Path.Combine(root,".state","bibles","bible.db"));if(type=="bibleCatalogue")Post(new{type="bibleCatalogue",requestId,catalogue=bible.Catalogue()});else{string translation=Json.Text(message,"translation");int book=Convert.ToInt32(message["book"]);if(type=="bibleChapters")Post(new{type="bibleChapters",requestId,translation,book,chapters=bible.Chapters(translation,book)});else{int chapter=Convert.ToInt32(message["chapter"]);Post(new{type="bibleChapter",requestId,translation,book,chapter,verses=bible.Chapter(translation,book,chapter)});}}}catch(Exception error){Post(new{type="bibleError",requestId,message=error.Message});}return true;}
    }
}
