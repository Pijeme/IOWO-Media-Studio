using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Iowo {
    internal static class AppLog {
        private static readonly object gate=new object();
        public static void Write(string path,string message){
            // Logging is best effort. A locked/full/unwritable log must never
            // terminate a camera connection thread or the desktop process.
            try{lock(gate){using(var file=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.ReadWrite))
                using(var writer=new StreamWriter(file,Encoding.UTF8))writer.WriteLine(DateTime.Now.ToString("s")+" "+message);}}
            catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    internal sealed class CameraDevice {
        public CameraDevice(){Rotation=0;Framing="fit";Resolution=720;Bitrate=2500000;FrameRate=30;FacingMode="environment";}
        public string Id {get;set;}
        public string Token {get;set;}
        public string Name {get;set;}
        public string Placement {get;set;}
        public int Slot {get;set;}
        public int Rotation {get;set;}
        public string Framing {get;set;}
        public bool Paired {get;set;}
        public int Resolution {get;set;}
        public int Bitrate {get;set;}
        public int FrameRate {get;set;}
        public string FacingMode {get;set;}
    }
    internal sealed class DeviceSettings {
        public CameraDevice[] Devices {get;set;}
        public int FadeDuration {get;set;}
        public bool ShortcutsEnabled {get;set;}
    }
    internal sealed class DeviceStore {
        public const int Capacity=9;
        private readonly string basePath;
        private string path;
        public string Profile {get;private set;}
        private readonly object gate=new object();
        private DeviceSettings settings;
        public DeviceStore(string file,string profile="lan"){
            basePath=file;LoadProfile(profile);
        }
        public bool SelectProfile(string profile){lock(gate){if(Profile==profile)return false;LoadProfile(profile);return true;}}
        private void LoadProfile(string profile){
            if(profile!="lan"&&profile!="wifi"&&profile!="hotspot")throw new ArgumentException("Choose LAN, All Wi-Fi or Hotspot camera memory.");
            string previousPath=path;var previousSettings=settings;
            path=profile=="lan"?basePath:Path.Combine(Path.GetDirectoryName(basePath),Path.GetFileNameWithoutExtension(basePath)+"-"+profile+Path.GetExtension(basePath));
            try{
            if(File.Exists(path)){
                try{settings=Read(path);}catch(Exception first){
                    if(!File.Exists(path+".bak"))throw new IOException("Saved phone settings could not be read; preserve devices.json and restore its backup.",first);
                    settings=Read(path+".bak");
                }
                // Normalize older framing and rotation preferences without
                // changing phone IDs or credentials.
                if(new JavaScriptSerializer().Serialize(settings)!=File.ReadAllText(path))Persist(settings);
            }else{
                settings=new DeviceSettings{FadeDuration=250,ShortcutsEnabled=true,Devices=Enumerable.Range(1,Capacity).Select(i=>new CameraDevice{Id=Guid.NewGuid().ToString("N"),Token=LocalServer.Token(),Name="Camera "+i,Placement="",Slot=i,Framing="fit",Rotation=0,Paired=false}).ToArray()};
                Persist(settings);
            }
            Profile=profile;
            }catch{path=previousPath;settings=previousSettings;throw;}
        }
        private static DeviceSettings Read(string file){var value=new JavaScriptSerializer().Deserialize<DeviceSettings>(File.ReadAllText(file));Validate(value);return value;}
        private static void Validate(DeviceSettings value){
            if(value==null || value.Devices==null || value.Devices.Length!=Capacity)throw new ArgumentException("Exactly nine phone slots are required.");
            if(value.FadeDuration<100 || value.FadeDuration>2000)throw new ArgumentException("Crossfade must be between 100 and 2000 ms.");
            if(value.Devices.Select(d=>d.Id).Distinct().Count()!=Capacity || value.Devices.Select(d=>d.Token).Distinct().Count()!=Capacity || value.Devices.Select(d=>d.Slot).Distinct().Count()!=Capacity)throw new ArgumentException("Phone identities and camera numbers must be unique.");
            foreach(var d in value.Devices){
                if(string.IsNullOrEmpty(d.Id) || !Regex.IsMatch(d.Id,"^[a-f0-9]{32}$") || d.Token==null || !Regex.IsMatch(d.Token,"^[a-f0-9]{64}$") || d.Slot<1 || d.Slot>Capacity)throw new ArgumentException("Invalid saved phone identity or slot.");
                d.Rotation=0;
                d.Framing="fit";
                if(d.Resolution!=360 && d.Resolution!=540 && d.Resolution!=720)throw new ArgumentException("Choose 360p, 540p or 720p.");
                if(d.Bitrate<500000 || d.Bitrate>6000000)throw new ArgumentException("Video bitrate is outside the supported range.");
                if(d.FrameRate!=15&&d.FrameRate!=20&&d.FrameRate!=24&&d.FrameRate!=30)throw new ArgumentException("Choose 15, 20, 24 or 30 FPS.");
                if(d.FacingMode!="environment" && d.FacingMode!="user")throw new ArgumentException("Choose the rear or front camera.");
                d.Name=Clean(d.Name,80);d.Placement=Clean(d.Placement,100);
            }
        }
        private static string Clean(string value,int max){value=new string((value??"").Where(c=>!char.IsControl(c)).ToArray()).Trim();return value.Length>max?value.Substring(0,max):value;}
        private void Persist(DeviceSettings next){
            Validate(next);Directory.CreateDirectory(Path.GetDirectoryName(path));string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllText(temp,new JavaScriptSerializer().Serialize(next),Encoding.UTF8);if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);}
            finally{if(File.Exists(temp))File.Delete(temp);}
        }
        private static DeviceSettings Clone(DeviceSettings value){return new JavaScriptSerializer().Deserialize<DeviceSettings>(new JavaScriptSerializer().Serialize(value));}
        public DeviceSettings Snapshot(){lock(gate)return Clone(settings);}
        public object[] PublicDevices(){return Snapshot().Devices.OrderBy(d=>d.Slot).Select(d=>(object)new{id=d.Id,name=d.Name,placement=d.Placement,slot=d.Slot,rotation=d.Rotation,framing="fit",paired=d.Paired,resolution=d.Resolution,bitrate=d.Bitrate,frameRate=d.FrameRate,facingMode=d.FacingMode}).ToArray();}
        public string[] PhoneTokens {get{return Snapshot().Devices.OrderBy(d=>d.Slot).Select(d=>d.Token).ToArray();}}
        public CameraDevice FindToken(string token){return Snapshot().Devices.FirstOrDefault(d=>d.Token==token);}
        public CameraDevice FindId(string id){return Snapshot().Devices.FirstOrDefault(d=>d.Id==id);}
        public void Remember(string id,string reportedName){lock(gate){var next=Clone(settings);var device=next.Devices.First(d=>d.Id==id);
            if(device.Paired)return;reportedName=Clean(reportedName,80);if(reportedName.Length>0 && device.Name=="Camera "+device.Slot)device.Name=reportedName;device.Paired=true;Persist(next);settings=next;}}
        public void Update(CameraDevice[] changes,int fade,bool shortcuts){lock(gate){
            if(changes==null || changes.Length!=Capacity || changes.Select(d=>d.Id).Distinct().Count()!=Capacity)throw new ArgumentException("Save all nine device assignments together.");
            var next=Clone(settings);foreach(var change in changes){var device=next.Devices.FirstOrDefault(d=>d.Id==change.Id);if(device==null)throw new ArgumentException("Unknown phone identity.");
                device.Name=change.Name;device.Slot=change.Slot;device.Rotation=0;device.Framing="fit";device.Resolution=change.Resolution;device.Bitrate=change.Bitrate;device.FrameRate=change.FrameRate;device.FacingMode=change.FacingMode;}
            next.FadeDuration=fade;next.ShortcutsEnabled=shortcuts;Persist(next);settings=next;
        }}
        public void UpdateCapture(string id,int resolution,int bitrate,string facingMode,int frameRate=30){lock(gate){
            var next=Clone(settings);var device=next.Devices.FirstOrDefault(d=>d.Id==id);
            if(device==null)throw new ArgumentException("Unknown phone identity.");
            device.Resolution=resolution;device.Bitrate=bitrate;device.FrameRate=frameRate;device.FacingMode=facingMode;
            Persist(next);settings=next;
        }}
        public void ImportLegacy(int slot,string link,string localHost){
            Uri uri;if(!Uri.TryCreate(link,UriKind.Absolute,out uri) || uri.Scheme!="https" || uri.Host!=localHost || uri.AbsolutePath!="/phone.html")throw new ArgumentException("Paste the original HTTPS phone link from this laptop.");
            var fragment=uri.Fragment.TrimStart('#').Split('&').Select(x=>x.Split(new[]{'='},2)).Where(x=>x.Length==2).ToDictionary(x=>x[0],x=>Uri.UnescapeDataString(x[1]));
            string token;if(!fragment.TryGetValue("token",out token)||!Regex.IsMatch(token,"^[a-f0-9]{64}$"))throw new ArgumentException("That link has no valid phone pairing token.");
            lock(gate){var next=Clone(settings);if(next.Devices.Any(d=>d.Token==token && d.Slot!=slot))throw new ArgumentException("That phone link is already assigned to another camera.");
                var device=next.Devices.FirstOrDefault(d=>d.Slot==slot);if(device==null)throw new ArgumentException("Choose camera 1–9.");
                if(device.Paired && device.Token!=token)throw new ArgumentException("That number already has a remembered phone. Choose an unpaired slot, or explicitly reset its old link first.");
                device.Token=token;device.Paired=true;Persist(next);settings=next;}
        }
        public CameraDevice PairShared(int slot,string reportedName){lock(gate){var next=Clone(settings);var device=next.Devices.FirstOrDefault(d=>d.Slot==slot);if(device==null)throw new ArgumentException("Choose a camera from 1 to 9.");device.Token=LocalServer.Token();device.Paired=true;if(device.Name=="Camera "+slot&&!String.IsNullOrWhiteSpace(reportedName))device.Name=reportedName.Length>80?reportedName.Substring(0,80):reportedName;Persist(next);settings=next;return Snapshot().Devices.First(d=>d.Slot==slot);}}
        public string ResetPairing(string id){lock(gate){var next=Clone(settings);var device=next.Devices.First(d=>d.Id==id);device.Token=LocalServer.Token();device.Paired=false;Persist(next);settings=next;return device.Id;}}
    }
}
