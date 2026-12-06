using System;
using System.IO;
using System.Web.Script.Serialization;
using Iowo;
internal static class AudioSetup {
    private static int Main(string[] args){if(args.Length!=2||args[0]!="--cache-approved-probe"){Console.Error.WriteLine("Usage: AudioSetup --cache-approved-probe PROJECT_ROOT. Reads the existing approved report; opens no audio streams.");return 2;}try{string root=Path.GetFullPath(args[1]);using(var engine=new AudioEngine(root)){var metadata=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(Path.Combine(root,"build","zoom-l20-asio-capabilities.json")));
        engine.OnOwner(()=>{engine.CacheCapabilities("asio:ZOOM L-20 ASIO Driver",metadata);if(String.IsNullOrEmpty(engine.Workspace.working.device))engine.Select("asio:ZOOM L-20 ASIO Driver","multitrack");return true;}).GetAwaiter().GetResult();Console.WriteLine("Approved capability cache saved; capture and playback remain stopped.");}return 0;}catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}
