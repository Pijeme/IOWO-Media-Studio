using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Iowo;
internal static class BibleImportTool {
    private static int Main(string[] args){try{if(args.Length!=6)throw new ArgumentException("Usage: BibleImport.exe source.db destination.db website-commit NIV-source CEBOCB-source TCB-source");Console.WriteLine(new JavaScriptSerializer().Serialize(BibleLibrary.Install(args[0],args[1],args[2],new Dictionary<string,string>{{"NIV",args[3]},{"CEBOCB",args[4]},{"TCB",args[5]}})));return 0;}catch(Exception error){Console.Error.WriteLine(error.Message);return 1;}}
}
