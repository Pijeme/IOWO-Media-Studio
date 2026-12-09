using System;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.IO;
using System.Web.Script.Serialization;

namespace Iowo {
    // Shared by the desktop and standalone audio verification executables.
    internal static class PortableWorkspaceValue {
        internal static object PortableClean(object value){
            var map=value as Dictionary<string,object>;
            if(map!=null){var clean=new SortedDictionary<string,object>(StringComparer.Ordinal);foreach(var pair in map){string key=pair.Key.ToLowerInvariant();if(new[]{"token","password","secret","credential","credentials","sourcepath","filepath","url","mediasnapshot","cameraid","broadcastoutput","monitoroutput","mediaoutput","device","deviceid","drivername","input"}.Contains(key))continue;clean[pair.Key]=PortableClean(pair.Value);}return clean;}
            var list=value as IList;if(list!=null)return list.Cast<object>().Select(PortableClean).ToArray();
            var str=value as string;if(str!=null&&(str.StartsWith("data:",StringComparison.OrdinalIgnoreCase)||str.StartsWith("file:",StringComparison.OrdinalIgnoreCase)||str.StartsWith("blob:",StringComparison.OrdinalIgnoreCase)))return "";
            return value;
        }
        internal static string PortableFingerprint(object value){return new JavaScriptSerializer{MaxJsonLength=8*1024*1024,RecursionLimit=64}.Serialize(PortableClean(value));}
    }
    internal sealed class AudioProfile {
        public int routingPolicyVersion;
        public string id,name,device="",mode="multitrack",broadcastOutput="",monitorOutput="",mediaRoute="broadcast",mediaOutput="";
        public AudioMix mix=new AudioMix();public DateTime modified=DateTime.UtcNow;
    }
    internal sealed class AudioWorkspace {
        public int schemaVersion=1;public string defaultProfile="";public AudioProfile working=new AudioProfile{id="working",name="Working mix"};
        public List<AudioProfile> profiles=new List<AudioProfile>();public List<Dictionary<string,object>> overlays=new List<Dictionary<string,object>>();
        public Dictionary<string,AudioProfile> deviceProfiles=new Dictionary<string,AudioProfile>();
        public Dictionary<string,object> capabilities=new Dictionary<string,object>();
        public AudioProfile Saved(string id){return String.IsNullOrEmpty(id)?null:profiles.Find(p=>p.id==id);}
        public AudioProfile StartupProfile(){return Saved(working.id)??Saved(defaultProfile);}
        public AudioProfile PreferredProfile(string device,string mode){
            AudioProfile active=Saved(working.id),fallback=Saved(defaultProfile),remembered;
            if(active!=null&&active.device==device&&active.mode==mode)return active;
            if(deviceProfiles.TryGetValue(device+"|"+mode,out remembered)){var saved=Saved(remembered.id);if(saved!=null&&saved.device==device&&saved.mode==mode)return saved;}
            return fallback!=null&&fallback.device==device&&fallback.mode==mode?fallback:null;
        }
    }
    internal sealed class AudioStore {
        private readonly string path;private bool blocked;private readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=8*1024*1024};
        public AudioStore(string root,string scopedPath=null){path=scopedPath??Path.Combine(root,".state","audio","workspace.json");}
        private AudioWorkspace Read(string file){var value=json.Deserialize<AudioWorkspace>(File.ReadAllText(file));if(value==null||value.schemaVersion!=1||value.working==null||value.working.mix==null||value.working.mix.master==null||value.working.mix.channels==null)throw new IOException("Unsupported or invalid audio workspace. The existing file was preserved.");return value;}
        public AudioWorkspace Load(){if(!File.Exists(path))return new AudioWorkspace();try{return Read(path);}catch{blocked=true;throw;}}
        public void Save(AudioWorkspace value){if(blocked)throw new IOException("Audio configuration could not be loaded. Saving is disabled to preserve it; inspect .state/audio/workspace.json and its .previous backup before recovery.");if(value==null||value.schemaVersion!=1)throw new ArgumentException("Invalid audio workspace.");Directory.CreateDirectory(Path.GetDirectoryName(path));string staged=path+"."+Guid.NewGuid().ToString("N")+".tmp";File.WriteAllText(staged,json.Serialize(value),new System.Text.UTF8Encoding(false));if(File.Exists(path))File.Replace(staged,path,path+".previous",true);else File.Move(staged,path);}
        public T Copy<T>(T value){return json.Deserialize<T>(json.Serialize(value));}
    }
}
