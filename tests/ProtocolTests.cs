using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Linq;
using Iowo;
internal static class ProtocolTests {
    private static int count;
    private static void Assert(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);count++;}
    private static void SendFrame(NetworkStream stream,byte opcode,bool final,string text){
        byte[] body=Encoding.UTF8.GetBytes(text),mask={17,29,43,7};
        stream.WriteByte((byte)((final?128:0)|opcode));stream.WriteByte((byte)(128|body.Length));stream.Write(mask,0,4);
        for(int i=0;i<body.Length;i++)body[i]^=mask[i%4];stream.Write(body,0,body.Length);
    }
    private static int Main(){
        string temp=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"iowo-tests-"+Guid.NewGuid().ToString("N"));
        try {
            var address=IPAddress.Parse("192.168.1.40");var mask=IPAddress.Parse("255.255.255.0");
            Assert(LocalServer.SameSubnet(address,mask,IPAddress.Parse("192.168.1.42")),"LAN client accepted");
            Assert(!LocalServer.SameSubnet(address,mask,IPAddress.Parse("8.8.8.8")),"External client rejected");
            Assert(!LocalServer.SameSubnet(address,mask,IPAddress.Parse("192.168.2.42")),"Different subnet rejected");
            Assert(!LocalServer.SameSubnet(address,mask,IPAddress.IPv6Loopback),"Unsupported IPv6 client rejected");
            Assert(!LanConnection.HasEthernet("127.0.0.1")&&!LanConnection.HasEthernet("203.0.113.255"),"Loopback and unassigned addresses cannot satisfy Ethernet pairing checks");
            Assert(LanConnection.Supports(System.Net.NetworkInformation.NetworkInterfaceType.Ethernet,null)&&!LanConnection.Supports(System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211,null),"Old configurations default to recommended LAN without enabling Wi-Fi");
            Assert(LanConnection.Supports(System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211,"wifi")&&!LanConnection.Supports(System.Net.NetworkInformation.NetworkInterfaceType.Ethernet,"wifi"),"All Wi-Fi selects only wireless adapters");
            Assert(LanConnection.Supports(System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211,"hotspot")&&!LanConnection.Supports(System.Net.NetworkInformation.NetworkInterfaceType.Ethernet,"hotspot"),"Phone hotspot explicitly uses the laptop Wi-Fi adapter, not Ethernet");
            Assert(!LanConnection.Supports(System.Net.NetworkInformation.NetworkInterfaceType.Ethernet,"unknown"),"Unknown connection modes cannot activate");
            Assert(LocalServer.SameSubnet(IPAddress.Parse("172.20.10.2"),IPAddress.Parse("255.255.255.240"),IPAddress.Parse("172.20.10.1"))&&LocalServer.SameSubnet(IPAddress.Parse("172.20.10.2"),IPAddress.Parse("255.255.255.240"),IPAddress.Parse("172.20.10.3"))&&!LocalServer.SameSubnet(IPAddress.Parse("172.20.10.2"),IPAddress.Parse("255.255.255.240"),IPAddress.Parse("172.20.10.17")),"Hotspot subnet admits the host phone and connected phones while rejecting outside clients");
            Assert(LanConnection.IsHotspotHost("hotspot","172.20.10.1","172.20.10.1")&&!LanConnection.IsHotspotHost("hotspot","172.20.10.1","172.20.10.3")&&!LanConnection.IsHotspotHost("wifi","192.168.1.1","192.168.1.1")&&!LanConnection.IsHotspotHost("hotspot","", "172.20.10.1"),"Hotspot host recognition uses the selected gateway only in hotspot mode");
            Assert(!LanConnection.HasNetwork("127.0.0.1","wifi")&&!LanConnection.HasNetwork("203.0.113.255","wifi")&&!LanConnection.Usable(IPAddress.Parse("169.254.1.5")),"Wi-Fi rejects loopback, missing and self-assigned addresses");
            var token=LocalServer.Token();Assert(token.Length==64 && token!=LocalServer.Token(),"Independent 256-bit pairing tokens");
            string devicePath=Path.Combine(temp,"devices.json");var store=new DeviceStore(devicePath);var initial=store.Snapshot();
            Assert(initial.Devices.Length==9 && initial.Devices.Select(d=>d.Token).Distinct().Count()==9 && initial.Devices.All(d=>d.Rotation==0),"Nine independently paired phone slots use automatic landscape orientation");
            var first=initial.Devices.First(d=>d.Slot==1);store.Remember(first.Id,"iPhone 13");
            var remembered=store.FindId(first.Id);var lanUrl=new NetworkConfig{Address="192.168.1.40"}.PhoneUrl(remembered);var wifiUrl=new NetworkConfig{Address="192.168.1.12"}.PhoneUrl(remembered);
            Assert(lanUrl.Substring(lanUrl.IndexOf('#'))==wifiUrl.Substring(wifiUrl.IndexOf('#'))&&store.FindId(first.Id).Token==first.Token,"LAN/Wi-Fi reconnection retains saved device identity and credentials without resetting");
            var hotspotUrl=new NetworkConfig{Address="172.20.10.2",Mode="hotspot"}.PhoneUrl(remembered);Assert(hotspotUrl.Substring(hotspotUrl.IndexOf('#'))==wifiUrl.Substring(wifiUrl.IndexOf('#')),"Moving to a phone hotspot preserves the saved camera identity and credential");
            Assert(!new NetworkConfig{Address="192.168.1.12"}.PhoneUrl(initial.Devices.First(d=>d.Slot==2)).Contains("#"),"New phones use approval-based shared link without an unused slot credential");
            var restored=new DeviceStore(devicePath);Assert(restored.FindToken(first.Token).Paired && restored.FindToken(first.Token).Name=="iPhone 13","Phone identity and token survive a Studio restart");
            var changes=restored.Snapshot().Devices;changes.First(d=>d.Slot==9).Slot=1;var phone=changes.First(d=>d.Id==first.Id);phone.Slot=9;phone.Placement="Stage left";phone.Rotation=90;phone.Resolution=540;phone.Bitrate=1500000;phone.FacingMode="user";
            restored.Update(changes,400,true);restored=new DeviceStore(devicePath);
            Assert(restored.FindToken(first.Token).Slot==9 && restored.FindToken(first.Token).Rotation==0,"Saved numpad reassignment retains the original phone link and automatic landscape orientation");
            var invalid=restored.Snapshot().Devices;invalid[1].Slot=invalid[0].Slot;bool duplicateRejected=false;try{restored.Update(invalid,250,true);}catch(ArgumentException){duplicateRejected=true;}
            Assert(duplicateRejected && new DeviceStore(devicePath).FindToken(first.Token).Slot==9,"Conflicting assignments rejected without corrupting saved pairing");
            string legacyToken=LocalServer.Token(),legacyLink="https://192.168.1.40:8443/phone.html#camera=1&token="+legacyToken;
            bool occupiedRejected=false;try{restored.ImportLegacy(9,legacyLink,"192.168.1.40");}catch(ArgumentException){occupiedRejected=true;}
            Assert(occupiedRejected && restored.FindToken(first.Token)!=null,"Import cannot silently replace another remembered phone");
            restored.ImportLegacy(8,legacyLink,"192.168.1.40");
            restored=new DeviceStore(devicePath);Assert(restored.FindToken(legacyToken).Slot==8,"Earlier prototype phone link can be explicitly recovered");
            string unaffected=restored.Snapshot().Devices.First(d=>d.Slot==2).Token;restored.ResetPairing(restored.FindToken(legacyToken).Id);
            Assert(restored.FindToken(legacyToken)==null && restored.FindToken(unaffected)!=null,"Reset revokes one phone link and preserves other phones");
            var snapshot=restored.Snapshot();Assert(snapshot.FadeDuration==400 && snapshot.Devices.All(d=>d.Framing=="fit"),"Crossfade preference and fit-only framing persist");
            Assert(restored.FindToken(first.Token).Resolution==540 && restored.FindToken(first.Token).Bitrate==1500000 && restored.FindToken(first.Token).FacingMode=="user","Desktop capture controls persist per phone");
            string beforeMigration=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(restored.Snapshot()).Replace("\"Framing\":\"fit\"","\"Framing\":\"fill\"").Replace("\"Rotation\":0","\"Rotation\":90");File.WriteAllText(devicePath,beforeMigration);
            restored=new DeviceStore(devicePath);Assert(restored.FindToken(first.Token)!=null && restored.Snapshot().Devices.All(d=>d.Framing=="fit") && !File.ReadAllText(devicePath).Contains("\"Framing\":\"fill\""),"Existing crop settings migrate to fit without replacing paired phones");
            Assert(restored.Snapshot().Devices.All(d=>d.Rotation==0) && new DeviceStore(devicePath).FindToken(first.Token).Rotation==0,"Existing rotation preferences migrate from forced rotation to automatic landscape without replacing paired phones");
            changes=restored.Snapshot().Devices;foreach(var d in changes)d.Rotation=90;restored.Update(changes,400,true);Assert(new DeviceStore(devicePath).Snapshot().Devices.All(d=>d.Rotation==0),"Saving camera settings always removes forced rotation");
            var beforeQuick=restored.Snapshot();restored.UpdateCapture(first.Id,360,3000000,"environment");restored=new DeviceStore(devicePath);
            Assert(restored.FindToken(first.Token).Resolution==360&&restored.FindToken(first.Token).Bitrate==3000000&&restored.FindToken(first.Token).FacingMode=="environment"&&restored.FindToken(first.Token).Slot==9&&restored.Snapshot().FadeDuration==400&&restored.Snapshot().Devices.Where(d=>d.Id!=first.Id).All(d=>new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(d)==new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(beforeQuick.Devices.First(old=>old.Id==d.Id))),"Quick capture update persists only the chosen phone and preserves assignments and links");
            bool badCapture=false;try{restored.UpdateCapture(first.Id,123,3000000,"environment");}catch(ArgumentException){badCapture=true;}Assert(badCapture&&new DeviceStore(devicePath).FindToken(first.Token).Resolution==360,"Invalid quick capture update leaves saved phone settings intact");
            string legacyBytes=File.ReadAllText(devicePath);var profiles=new DeviceStore(devicePath,"wifi");
            Assert(profiles.Snapshot().Devices.All(d=>!d.Paired)&&profiles.FindToken(first.Token)==null,"First Wi-Fi camera memory starts empty and cannot authenticate LAN phones");
            var wifiPhone=profiles.PairShared(3,"Wi-Fi phone");profiles.UpdateCapture(wifiPhone.Id,540,2000000,"user",24);profiles.SelectProfile("hotspot");
            Assert(profiles.Snapshot().Devices.All(d=>!d.Paired)&&profiles.FindToken(wifiPhone.Token)==null,"First Hotspot camera memory is separate from Wi-Fi");
            var hotspotPhone=profiles.PairShared(2,"Hotspot phone");profiles.ResetPairing(hotspotPhone.Id);profiles.SelectProfile("wifi");
            Assert(profiles.FindToken(wifiPhone.Token).Paired&&profiles.FindToken(wifiPhone.Token).Slot==3&&profiles.FindToken(wifiPhone.Token).Resolution==540,"Switching back restores Wi-Fi assignments and capture settings after another profile reset");
            Assert(new DeviceStore(devicePath,"wifi").FindToken(wifiPhone.Token).Paired&&new DeviceStore(devicePath,"hotspot").Snapshot().Devices.All(d=>!d.Paired),"Each camera memory survives restart independently");
            profiles.SelectProfile("lan");Assert(profiles.FindToken(first.Token).Paired&&File.ReadAllText(devicePath)==legacyBytes,"LAN legacy memory and credentials are preserved byte-for-byte");
            bool invalidProfile=false;try{profiles.SelectProfile("../other");}catch(ArgumentException){invalidProfile=true;}Assert(invalidProfile&&profiles.Profile=="lan"&&profiles.FindToken(first.Token)!=null,"Invalid profile selection cannot change memory or escape its directory");
            Assert(new NetworkConfig{Address="192.168.1.12",Mode="wifi"}.PhoneUrl().Contains("?connection=wifi")&&new NetworkConfig{Address="172.20.10.2",Mode="hotspot"}.PhoneUrl().Contains("?connection=hotspot")&&!lanUrl.Contains("?connection="),"Phone links separate browser pairing memory by mode and retain legacy LAN links");
            Assert(LanConnection.CameraLinkMode("/phone.html")=="lan"&&LanConnection.CameraLinkMode("/phone.html?connection=wifi")=="wifi"&&LanConnection.CameraLinkMode("/phone.html?connection=hotspot")=="hotspot"&&LanConnection.CameraLinkMode("/phone.html?connection=unknown")=="lan","Camera page requests identify their memory while preserving legacy LAN bookmarks");
            string log=Path.Combine(temp,"concurrent.log");Parallel.For(0,100,i=>AppLog.Write(log,"connection "+i));
            Assert(File.ReadAllLines(log).Length==100,"Concurrent connection logs do not collide");
            using(var blocked=new FileStream(log,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){AppLog.Write(log,"locked log");}
            Assert(File.ReadAllLines(log).Length==100,"A locked diagnostic log does not throw or terminate the application");
            string path=System.IO.Path.Combine(temp,"mailbox.frame");
            using(var box=new FrameMailbox(path)){
                var pixels=new byte[FrameMailbox.Bytes];pixels[0]=211;pixels[1]=37;pixels[2]=81;pixels[3]=255;
                IntPtr p=Marshal.AllocHGlobal(pixels.Length);
                try {Marshal.Copy(pixels,0,p,pixels.Length);box.Publish(p);
                    using(var file=MemoryMappedFile.CreateFromFile(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete),null,0,MemoryMappedFileAccess.Read,HandleInheritability.None,false))using(var view=file.CreateViewAccessor(0,0,MemoryMappedFileAccess.Read)){
                        Assert(view.ReadUInt32(0)==0x4f574f49 && view.ReadInt32(8)==1280,"Shared frame header");
                        Assert(view.ReadInt32(24)==2 && view.ReadInt64(32)>0,"Frame published atomically with heartbeat");
                        Assert(view.ReadByte(64)==211 && view.ReadByte(65)==37 && view.ReadByte(67)==255,"RGBA pixels preserved in IPC");
                    }
                }finally{Marshal.FreeHGlobal(p);}
            }
            using(var file=MemoryMappedFile.CreateFromFile(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete),null,0,MemoryMappedFileAccess.Read,HandleInheritability.None,false))using(var view=file.CreateViewAccessor(0,0,MemoryMappedFileAccess.Read))Assert(view.ReadInt64(32)==0,"Writer shutdown clears heartbeat");
            var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
            using(var writer=new TcpClient()){
                writer.Connect(IPAddress.Loopback,((IPEndPoint)listener.LocalEndpoint).Port);
                using(var reader=listener.AcceptTcpClient()){
                    var peer=new LocalServer.Peer(reader,reader.GetStream());var stream=writer.GetStream();
                    SendFrame(stream,1,false,"{\"type\":");SendFrame(stream,9,true,"ping");SendFrame(stream,0,true,"\"offer\"}");
                    Assert(peer.ReadText()=="{\"type\":\"offer\"}","Fragmented WebSocket signaling and interleaved ping");
                    stream.WriteByte(129);stream.WriteByte(2);stream.WriteByte(123);stream.WriteByte(125);
                    bool rejected=false;try{peer.ReadText();}catch(IOException){rejected=true;}Assert(rejected,"Unmasked WebSocket client frame rejected");
                }
            }listener.Stop();
            Console.WriteLine(count+" protocol/IPC checks passed.");return 0;
        }catch(Exception e){Console.Error.WriteLine("FAIL "+e);return 1;}
        finally{var resolved=Path.GetFullPath(temp);var tempRoot=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            if(resolved.StartsWith(tempRoot,StringComparison.OrdinalIgnoreCase) && Path.GetFileName(resolved).StartsWith("iowo-tests-",StringComparison.Ordinal) && Directory.Exists(resolved))Directory.Delete(resolved,true);}
    }
}
