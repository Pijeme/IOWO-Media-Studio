using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Iowo {
    internal static class Json {
        public static string Encode(object value){return new JavaScriptSerializer{MaxJsonLength=8*1024*1024}.Serialize(value);}
        public static Dictionary<string,object> Decode(string value){return new JavaScriptSerializer { MaxJsonLength=8*1024*1024 }.Deserialize<Dictionary<string,object>>(value);}
        public static string Text(Dictionary<string,object> value,string key){object item;return value.TryGetValue(key,out item)?Convert.ToString(item):"";}
    }
    internal static class LanConnection {
        // Keep the legacy LAN default; wireless routes require explicit selection.
        internal static string Mode(string mode){return String.IsNullOrEmpty(mode)?"lan":mode;}
        internal static bool Supports(NetworkInterfaceType type,string mode){return Mode(mode)=="lan"?type==NetworkInterfaceType.Ethernet:(Mode(mode)=="wifi"||Mode(mode)=="hotspot")&&type==NetworkInterfaceType.Wireless80211;}
        internal static bool IsHotspotHost(string mode,string gateway,string remote){IPAddress localGateway,peer;return Mode(mode)=="hotspot"&&IPAddress.TryParse(gateway,out localGateway)&&Usable(localGateway)&&IPAddress.TryParse(remote,out peer)&&localGateway.Equals(peer);}
        internal static string CameraLinkMode(string target){var parts=target.Split(new[]{'?'},2);if(parts.Length==2)foreach(string entry in parts[1].Split('&')){var pair=entry.Split(new[]{'='},2);if(pair.Length==2&&pair[0]=="connection"){string value=Uri.UnescapeDataString(pair[1]);return value=="wifi"||value=="hotspot"?value:"lan";}}return "lan";}
        internal static bool Usable(IPAddress address){return address.AddressFamily==AddressFamily.InterNetwork&&!IPAddress.IsLoopback(address)&&!address.ToString().StartsWith("169.254.")&&!address.Equals(IPAddress.Any);}
        public static object[] Interfaces(){
            var choices=new List<object>();
            foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces()){
                if(adapter.OperationalStatus!=OperationalStatus.Up||(!Supports(adapter.NetworkInterfaceType,"lan")&&!Supports(adapter.NetworkInterfaceType,"wifi")))continue;
                foreach(var entry in adapter.GetIPProperties().UnicastAddresses)if(Usable(entry.Address))choices.Add(new{name=adapter.Name,address=entry.Address.ToString(),mode=Supports(adapter.NetworkInterfaceType,"wifi")?"wifi":"lan",gateway=Gateway(entry.Address.ToString())});
            }
            return choices.ToArray();
        }
        public static bool HasNetwork(string selectedAddress,string mode){
            if(String.IsNullOrEmpty(selectedAddress))return false;
            try{return NetworkInterface.GetAllNetworkInterfaces().Any(adapter=>adapter.OperationalStatus==OperationalStatus.Up&&Supports(adapter.NetworkInterfaceType,mode)&&adapter.GetIPProperties().UnicastAddresses.Any(entry=>Usable(entry.Address)&&entry.Address.ToString()==selectedAddress));}catch(NetworkInformationException){return false;}
        }
        public static string Gateway(string selectedAddress){
            foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces())if(adapter.OperationalStatus==OperationalStatus.Up&&adapter.GetIPProperties().UnicastAddresses.Any(entry=>entry.Address.ToString()==selectedAddress)){
                var gateway=adapter.GetIPProperties().GatewayAddresses.FirstOrDefault(entry=>Usable(entry.Address));return gateway==null?"":gateway.Address.ToString();
            }
            return "";
        }
        public static bool HasEthernet(string selectedAddress=null){
            try{foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces()){
                if(adapter.NetworkInterfaceType!=NetworkInterfaceType.Ethernet || adapter.OperationalStatus!=OperationalStatus.Up)continue;
                foreach(var entry in adapter.GetIPProperties().UnicastAddresses){var address=entry.Address;
                    if(address.AddressFamily==AddressFamily.InterNetwork && !IPAddress.IsLoopback(address) && !address.ToString().StartsWith("169.254.") && address.ToString()!="0.0.0.0" && (selectedAddress==null || address.ToString()==selectedAddress))return true;
                }
            }}catch(NetworkInformationException){}
            return false;
        }
    }
    internal sealed class NetworkConfig {
        public string Address { get; set; }
        public string Mode="lan";
        public bool AllowPublicWifi;
        public int Port=8443;
        public int CertificatePort=8080;
        public string Pfx { get; set; }
        public string Password { get; set; }
        public string PhoneUrl(CameraDevice device=null){string mode=LanConnection.Mode(Mode),url="https://"+Address+":"+Port+"/phone.html"+(mode=="wifi"||mode=="hotspot"?"?connection="+mode:"");return device==null||!device.Paired?url:url+"#camera="+device.Slot+"&device="+device.Id+"&token="+device.Token;}
    }
    internal sealed class LocalServer : IDisposable {
        private readonly TcpListener tlsListener, certificateListener;
        private readonly X509Certificate2 certificate;
        private readonly string webRoot, certificatePath;
        private readonly IPAddress address, mask;
        private readonly string hotspotGateway;
        private readonly object gate=new object();
        private readonly object logGate=new object();
        private readonly HashSet<TcpClient> clients=new HashSet<TcpClient>();
        private readonly Dictionary<string,Peer> phones=new Dictionary<string,Peer>();
        private readonly Dictionary<string,Peer> pendingPhones=new Dictionary<string,Peer>();
        private readonly Dictionary<string,Peer> remotes=new Dictionary<string,Peer>(),pendingRemotes=new Dictionary<string,Peer>();
        private readonly Dictionary<string,string> remoteTokens=new Dictionary<string,string>();
        public sealed class RemoteDetails {public string id,name,lastSeen;}
        private readonly Dictionary<string,RemoteDetails> remoteDetails=new Dictionary<string,RemoteDetails>();
        private readonly string remoteFile;
        private object remoteState,audioState;private readonly Dictionary<Peer,string> audioListeners=new Dictionary<Peer,string>();public Action<Dictionary<string,object>> AudioCommand,RemoteAutoMixRequested;public Action AudioStateRequested;public int AudioListenerCount{get{lock(gate)return audioListeners.Keys.Count(p=>p.AudioSource!="facebook");}}public int BrowserAudioListenerCount{get{lock(gate)return audioListeners.Keys.Count(p=>p.AudioSource=="facebook");}}
        private Peer studio;
        public Action<string,byte[]> PhoneAudioPacket;
        private string phoneAudioId,phoneAudioSession="";private long phoneAudioVersion;
        public void SetPhoneAudioSource(string id){
            var device=String.IsNullOrEmpty(id)?null:Devices.FindId(id);if(id!=null&&(device==null||!device.Paired))throw new InvalidOperationException("Pair this phone before choosing its microphone.");
            Peer old=null,next=null;long version;string session;
            lock(gate){if(phoneAudioId!=null)phones.TryGetValue(phoneAudioId,out old);phoneAudioId=id;phoneAudioSession=id==null?"":Token();session=phoneAudioSession;version=++phoneAudioVersion;if(id!=null)phones.TryGetValue(id,out next);}
            Task.Run(()=>{if(old!=null&&old!=next)try{old.Send(new{type="phoneAudioRequest",enabled=false,session="",version});}catch{old.Close();}if(next!=null)try{next.Send(new{type="phoneAudioRequest",enabled=true,session,version});}catch{next.Close();}});
        }
        private void SendPhoneAudioRequest(Peer peer){string session;long version;bool enabled;lock(gate){enabled=peer.DeviceId!=null&&peer.DeviceId==phoneAudioId;session=enabled?phoneAudioSession:"";version=phoneAudioVersion;}peer.Send(new{type="phoneAudioRequest",enabled,session,version});}
        private void AcceptPhoneAudio(Peer peer,Dictionary<string,object> message){
            lock(gate){Peer current;if(peer.IsStudio||peer.DeviceId==null||peer.DeviceId!=phoneAudioId||Json.Text(message,"session")!=phoneAudioSession||!phones.TryGetValue(peer.DeviceId,out current)||current!=peer)return;}
            if((DateTime.UtcNow-peer.AudioWindow).TotalSeconds>=1){peer.AudioWindow=DateTime.UtcNow;peer.AudioFrames=0;}if(++peer.AudioFrames>100)return;
            string encoded=Json.Text(message,"pcm");if(encoded.Length!=2560)return;byte[] pcm;try{pcm=Convert.FromBase64String(encoded);}catch(FormatException){return;}if(pcm.Length==1920&&PhoneAudioPacket!=null)PhoneAudioPacket(peer.DeviceId,pcm);
        }
        private volatile bool stopping;
        public readonly string OperatorToken=Token();
        public readonly DeviceStore Devices;
        public string[] PhoneTokens {get{return Devices.PhoneTokens;}}
        public event Action<string> Log;
        public readonly NetworkConfig Config;
        private int connectionChecks;
        public int ConnectionChecks {get{return System.Threading.Interlocked.CompareExchange(ref connectionChecks,0,0);}}
        private int hotspotChecks;
        public int HotspotChecks {get{return System.Threading.Interlocked.CompareExchange(ref hotspotChecks,0,0);}}
        private int reachabilityChecks;
        public int ReachabilityChecks {get{return System.Threading.Interlocked.CompareExchange(ref reachabilityChecks,0,0);}}
        public static string Token(){var bytes=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);return BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();}
        public LocalServer(NetworkConfig config,string web,string rootCertificate,DeviceStore devices=null,string remoteRegistry=null) {
            Devices=devices??new DeviceStore(Path.Combine(Path.GetDirectoryName(rootCertificate),"devices.json"),LanConnection.Mode(config.Mode));
            remoteFile=remoteRegistry??Path.Combine(Path.GetDirectoryName(rootCertificate),"remotes.json");if(File.Exists(remoteFile))try{var saved=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(remoteFile));foreach(var item in saved)if(RemoteRole(item.Value))remoteTokens[item.Key]=item.Value;}catch(Exception){/* A damaged remote registry requires pairing again. */}
            if(File.Exists(remoteFile+".devices.json"))try{var saved=new JavaScriptSerializer().Deserialize<Dictionary<string,RemoteDetails>>(File.ReadAllText(remoteFile+".devices.json"));foreach(var item in saved)if(remoteTokens.ContainsKey(item.Key)&&item.Value!=null&&!String.IsNullOrEmpty(item.Value.id))remoteDetails[item.Key]=item.Value;}catch(Exception){/* Existing approvals survive a damaged display-name registry. */}
            foreach(var token in remoteTokens.Keys)if(!remoteDetails.ContainsKey(token))remoteDetails[token]=new RemoteDetails{id=Token(),name="Previously paired device",lastSeen=""};
            SaveRemoteDetails();
            Config=config;address=IPAddress.Parse(config.Address);webRoot=web;certificatePath=rootCertificate;
            hotspotGateway=LanConnection.Mode(config.Mode)=="hotspot"?LanConnection.Gateway(config.Address):"";
            foreach(var nic in NetworkInterface.GetAllNetworkInterfaces())foreach(var item in nic.GetIPProperties().UnicastAddresses)
                if(item.Address.Equals(address)) mask=item.IPv4Mask;
            if(mask==null)throw new InvalidOperationException("The selected phone-network address is no longer assigned. Configure the current connection in Camera settings > Phone connection.");
            certificate=new X509Certificate2(config.Pfx,config.Password,X509KeyStorageFlags.UserKeySet);
            tlsListener=new TcpListener(address,config.Port);certificateListener=new TcpListener(address,config.CertificatePort);
        }
        public static bool SameSubnet(IPAddress local,IPAddress mask,IPAddress remote) {
            if(remote.AddressFamily!=AddressFamily.InterNetwork)return false;
            var a=local.GetAddressBytes();var b=remote.GetAddressBytes();var m=mask.GetAddressBytes();
            for(int i=0;i<4;i++)if((a[i]&m[i])!=(b[i]&m[i]))return false;return true;
        }
        public void Start() {
            try { tlsListener.Start(48);certificateListener.Start(8); }
            catch {tlsListener.Stop();certificateListener.Stop();throw;}
            Task.Run(()=>Accept(tlsListener,true));Task.Run(()=>Accept(certificateListener,false));
        }
        private async Task Accept(TcpListener listener,bool secure) {
            while(!stopping)try {
                var client=await listener.AcceptTcpClientAsync();
                var remote=((IPEndPoint)client.Client.RemoteEndPoint).Address;
                bool allowed=SameSubnet(address,mask,remote);
                lock(gate){if(!allowed || clients.Count>=48){client.Close();continue;}clients.Add(client);}
                ThreadPool.QueueUserWorkItem(state=>Handle(client,secure));
            } catch(ObjectDisposedException){break;}catch(SocketException){if(stopping)break;}
        }
        private void WriteLog(string message){try{lock(logGate){var handler=Log;if(handler!=null)handler(message);}}catch(Exception){/* Diagnostics must never escape a connection thread. */}}
        private void Handle(TcpClient client,bool secure) {
            Peer peer=null;
            try {
                client.NoDelay=true;client.ReceiveTimeout=15000;client.SendTimeout=5000;
                Stream stream=client.GetStream();
                if(secure){var ssl=new SslStream(stream,false);ssl.AuthenticateAsServer(certificate,false,SslProtocols.Tls12,false);stream=ssl;}
                var header=ReadHeader(stream);string[] lines=header.Split(new[]{"\r\n"},StringSplitOptions.None);
                var request=lines[0].Split(' ');if(request.Length!=3 || (request[0]!="GET"&&request[0]!="POST"))throw new IOException("GET required");
                var headers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                foreach(var line in lines.Skip(1)){int colon=line.IndexOf(':');if(colon>0)headers[line.Substring(0,colon).Trim()]=line.Substring(colon+1).Trim();}
                string host;headers.TryGetValue("Host",out host);
                int port=secure?Config.Port:Config.CertificatePort;
                if(host!=Config.Address+":"+port) {Respond(stream,403,"text/plain",Encoding.UTF8.GetBytes("Invalid local host"));return;}
                string route=request[1].Split('?')[0];
                if(secure&&route=="/presentation-upload"&&request[0]=="POST"){client.ReceiveTimeout=180000;UploadPresentation(stream,headers);return;}if(request[0]!="GET"){Respond(stream,405,"text/plain",new byte[0]);return;}if(!secure){
                    if(route=="/root.cer"){Respond(stream,200,"application/x-x509-ca-cert",File.ReadAllBytes(certificatePath));return;}
                    if(route!="/"){Respond(stream,404,"text/plain",new byte[0]);return;}
                    if(!((IPEndPoint)client.Client.RemoteEndPoint).Address.Equals(address))System.Threading.Interlocked.Increment(ref reachabilityChecks);
                    string page="<!doctype html><meta name='viewport' content='width=device-width'><title>Studio phone setup</title><h1>Worship Media Studio</h1><p>Step 1 passed: this phone can reach the laptop over the local network.</p><p>Install and trust the certificate from your own laptop. On iPhone, install the downloaded profile in Settings, then enable it in General > About > Certificate Trust Settings.</p><p><a href='/root.cer'>Download Studio local certificate</a></p><p><a href='https://"+Config.Address+":"+Config.Port+"/network-check.html'>Step 2: Check secure connection and camera access</a></p><p>This setup page carries no camera video or pairing secrets.</p>";
                    Respond(stream,200,"text/html; charset=utf-8",Encoding.UTF8.GetBytes(page));return;
                }
                if(route!="/signal"){
                    if(route=="/phone.html"&&LanConnection.CameraLinkMode(request[1])!=LanConnection.Mode(Config.Mode)){
                        string label=Config.Mode=="hotspot"?"Hotspot":Config.Mode=="wifi"?"All Wi-Fi":"LAN";
                        string page="<!doctype html><meta name='viewport' content='width=device-width'><title>Choose camera connection</title><h1>Worship Media Studio</h1><p>This bookmark belongs to a different camera memory. Studio is using "+label+".</p><p><a href='"+Config.PhoneUrl()+"'>Open the "+label+" camera page</a></p><p>Pair once for each connection type. To reconnect a saved phone, scan its current Reconnect phone QR from the laptop. The other memories are preserved.</p>";
                        Respond(stream,200,"text/html; charset=utf-8",Encoding.UTF8.GetBytes(page));return;
                    }
                    var routes=new Dictionary<string,string>{{"/phone.html","phone.html"},{"/phone.js","phone.js"},{"/phone-audio.js","phone-audio.js"},{"/phone-audio-worklet.js","phone-audio-worklet.js"},{"/framing.js","framing.js"},{"/style.css","style.css"},{"/phone-layout.css","phone-layout.css"},{"/remote.html","remote.html"},{"/remote.js","remote.js"},{"/remote-sermon.js","remote-sermon.js"},{"/remote.css","remote.css"},{"/remote-audio.js","remote-audio.js"},{"/audio-player.js","audio-player.js"},{"/audio-presets.js","audio-presets.js"},{"/audio-fader.js","audio-fader.js"},{"/audio-worklet.js","audio-worklet.js"}};
                    routes["/remote-browser.js"]="remote-browser.js";routes["/remote-streaming.js"]="remote-streaming.js";routes["/remote-streaming.css"]="remote-streaming.css";routes["/remote-presentation.js"]="remote-presentation.js";routes["/remote-presentation.css"]="remote-presentation.css";routes["/lyrics-parser.js"]="lyrics-parser.js";routes["/bible-references.js"]="bible-references.js";routes["/network-check.html"]="network-check.html";routes["/network-check.js"]="network-check.js";routes["/phone-battery.js"]="phone-battery.js";routes["/wms-icon.png"]="wms-icon.png";
                    string filename;if(!routes.TryGetValue(route,out filename)){Respond(stream,404,"text/plain",new byte[0]);return;}
                    if(filename.EndsWith(".png")){Respond(stream,200,"image/png",File.ReadAllBytes(Path.Combine(webRoot,filename)));return;}
                    string mime=filename.EndsWith(".js")?"text/javascript":filename.EndsWith(".css")?"text/css":"text/html";
                    Respond(stream,200,mime+"; charset=utf-8",File.ReadAllBytes(Path.Combine(webRoot,filename)),route=="/phone.html");return;
                }
                string key,upgrade,origin,version;
                headers.TryGetValue("Sec-WebSocket-Key",out key);headers.TryGetValue("Upgrade",out upgrade);
                headers.TryGetValue("Origin",out origin);headers.TryGetValue("Sec-WebSocket-Version",out version);
                if(!string.Equals(upgrade,"websocket",StringComparison.OrdinalIgnoreCase) || version!="13" || key==null || Convert.FromBase64String(key).Length!=16 ||
                    (origin!="https://studio.iowo.local" && origin!="https://"+host))throw new IOException("Invalid WebSocket origin or handshake");
                string accept;using(var sha=SHA1.Create())accept=Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key+"258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                byte[] reply=Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: "+accept+"\r\n\r\n");stream.Write(reply,0,reply.Length);
                peer=new Peer(client,stream);peer.HotspotHost=LanConnection.IsHotspotHost(Config.Mode,hotspotGateway,((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString());var hello=Json.Decode(peer.ReadText());
                string role=Json.Text(hello,"role"),token=Json.Text(hello,"token");int camera=0;
                CameraDevice device=role=="phone"?Devices.FindToken(token):null;
                if(Json.Text(hello,"type")!="hello")throw new IOException("Pairing required");
                if(role=="networkProbe"&&origin=="https://"+host){bool ready;lock(gate){ready=studio!=null;}System.Threading.Interlocked.Increment(ref connectionChecks);if(peer.HotspotHost)System.Threading.Interlocked.Increment(ref hotspotChecks);peer.Send(new{type="networkProbe",ok=true,studioReady=ready});return;}
                if(role=="audioListen"){HandleAudioListen(peer,hello,client,origin=="https://studio.iowo.local");return;}
                if((role=="requestRemote"||role=="remote")&&origin=="https://"+host){HandleRemote(peer,hello,client);return;}
                if(role=="requestPair" && origin=="https://"+host){
                    string requestId=Token();Peer currentStudio;lock(gate){if(pendingPhones.Count>=9)throw new IOException("Too many waiting phones");pendingPhones[requestId]=peer;currentStudio=studio;}
                    client.ReceiveTimeout=30000;peer.Send(new{type="pairWaiting"});
                    try{
                        if(currentStudio==null){peer.Send(new{type="pairingUnavailable",message="Open Worship Media Studio and try again."});return;}
                        currentStudio.Send(new{type="pairRequest",requestId=requestId,name=Json.Text(hello,"name")});
                        while(!stopping){var pending=Json.Decode(peer.ReadText());if(Json.Text(pending,"type")=="ping")peer.Send(new{type="pong"});}
                    }
                    finally{lock(gate){pendingPhones.Remove(requestId);}}
                    return;
                }
                if(role=="studio" && token==OperatorToken && origin=="https://studio.iowo.local"){
                    lock(gate){if(studio!=null)studio.Close();studio=peer;peer.IsStudio=true;}
                }else if(device!=null && origin=="https://"+host){
                    Devices.Remember(device.Id,Json.Text(hello,"name"));camera=device.Slot;
                    lock(gate){Peer old;if(phones.TryGetValue(device.Id,out old))old.Close();phones[device.Id]=peer;peer.Camera=camera;peer.DeviceId=device.Id;}
                }else {peer.Send(new{type="authError",message="This phone link is not paired. Import its old link in Studio Settings or scan a new pairing code."});throw new IOException("Invalid pairing token");}
                client.ReceiveTimeout=30000;peer.Send(new{type="hello",role=role,camera=camera,deviceId=peer.DeviceId});if(!peer.IsStudio)SendPhoneAudioRequest(peer);SendPresence();if(peer.IsStudio)SendRemoteDevices();
                while(!stopping){var message=Json.Decode(peer.ReadText());string type=Json.Text(message,"type");
                    if(type=="ping"){peer.Send(new{type="pong"});continue;}
                    if(type=="phoneAudioFrame"){AcceptPhoneAudio(peer,message);continue;}
                    if(peer.IsStudio&&type=="remoteApprove"){ApproveRemote(Json.Text(message,"requestId"),Json.Text(message,"role"));continue;}
                    if(peer.IsStudio&&type=="remoteReject"){RejectRemote(Json.Text(message,"requestId"));continue;}
                    if(peer.IsStudio&&type=="remoteVisualReply"){object visualReply;if(message.TryGetValue("reply",out visualReply))VisualReply(Json.Text(message,"remoteId"),visualReply);continue;}
                    if(peer.IsStudio&&type=="remoteState"){object state;if(message.TryGetValue("state",out state)){Peer[] targets;lock(gate){remoteState=state;targets=remotes.Values.ToArray();}foreach(var target in targets)try{target.Send(new{type="state",state});}catch{target.Close();}}continue;}
                    if(peer.IsStudio&&type=="approvePair"){
                        Peer applicant;string requestId=Json.Text(message,"requestId");lock(gate){pendingPhones.TryGetValue(requestId,out applicant);pendingPhones.Remove(requestId);}
                        if(applicant!=null){var deviceForSlot=Devices.PairShared(Convert.ToInt32(message["slot"]),Json.Text(message,"name"));DisconnectDevice(deviceForSlot.Id);applicant.Send(new{type="pairApproved",token=deviceForSlot.Token,deviceId=deviceForSlot.Id,slot=deviceForSlot.Slot});}continue;
                    }
                    if(peer.IsStudio&&type=="rejectPair"){
                        Peer applicant;string requestId=Json.Text(message,"requestId");lock(gate){pendingPhones.TryGetValue(requestId,out applicant);pendingPhones.Remove(requestId);}
                        if(applicant!=null){applicant.Send(new{type="pairingUnavailable",message="The laptop declined this request. Tap Start camera to try again."});applicant.Close();}continue;
                    }
                    if((type=="cameraZoomSet"||type=="cameraZoomRequest"||type=="cameraSuspend")&&!peer.IsStudio)continue;
                    if((type=="cameraZoomStatus"||type=="batteryStatus")&&peer.IsStudio)continue;
                    if(type!="offer" && type!="answer" && type!="candidate" && type!="tally" && type!="restart" && type!="cameraZoomSet" && type!="cameraZoomRequest" && type!="cameraZoomStatus" && type!="cameraSuspend" && type!="batteryStatus")continue;
                    Peer destination=null;
                    lock(gate){
                        if(peer.IsStudio){string target=Json.Text(message,"deviceId");if(target.Length==0){int slot;if(int.TryParse(Json.Text(message,"camera"),out slot)){var found=Devices.Snapshot().Devices.FirstOrDefault(d=>d.Slot==slot);if(found!=null)target=found.Id;}}if(target.Length>0)phones.TryGetValue(target,out destination);}
                        else {var current=Devices.FindId(peer.DeviceId);message["camera"]=current==null?peer.Camera:current.Slot;message["deviceId"]=peer.DeviceId;destination=studio;}
                    }
                    if(destination!=null)try{destination.Send(message);}catch(Exception){destination.Close();}
                }
            }catch(Exception error){if(!stopping && !(error is EndOfStreamException))WriteLog("Local connection: "+error.Message);}
            finally {
                lock(gate){clients.Remove(client);if(peer!=null){audioListeners.Remove(peer);if(studio==peer)studio=null;Peer current;if(peer.DeviceId!=null && phones.TryGetValue(peer.DeviceId,out current) && current==peer)phones.Remove(peer.DeviceId);foreach(var key in remotes.Where(p=>p.Value==peer).Select(p=>p.Key).ToArray())remotes.Remove(key);foreach(var key in pendingRemotes.Where(p=>p.Value==peer).Select(p=>p.Key).ToArray())pendingRemotes.Remove(key);}}
                client.Close();if(peer!=null){peer.Close();SendPresence();SendRemoteDevices();}
            }
        }
        public void RefreshDevices(){SendPresence();}
        public static bool RemoteRole(string role){return role=="presentation"||role=="facebook"||role=="led";}
        public static bool RemoteAudioAllowed(Dictionary<string,object> value){if(value==null)return false;string op=Json.Text(value,"op"),parameter=Json.Text(value,"parameter");return op=="sync"||op=="automix"||op=="clearSolo"||op=="channel"&&(parameter=="faderDb"||parameter=="mute"||parameter=="solo")||op=="group"&&(parameter=="faderDb"||parameter=="mute")||op=="master"&&(parameter=="faderDb"||parameter=="mute"||parameter=="delayMs"||parameter=="mediaDb"||parameter=="mediaMute"||parameter=="limiter"||parameter=="eqBypass"||parameter=="compBypass"||parameter=="effectsBypass");}
        public static bool RemoteAllowed(string role,string action){if(action=="audio")return role=="facebook";return role=="presentation"?new[]{"next","previous","section","song","setlist","search","clear","style","sermon","manage"}.Contains(action):(role=="facebook"||role=="led")&&new[]{"camera","scene","media","color","transition","zoom","take","visual"}.Contains(action);}
        private void HandleRemote(Peer peer,Dictionary<string,object> hello,TcpClient client){string token=Json.Text(hello,"token"),role=null;lock(gate)remoteTokens.TryGetValue(token,out role);
            peer.RemoteName=Json.Text(hello,"name");peer.RemoteName=peer.RemoteName.Substring(0,Math.Min(80,peer.RemoteName.Length));if(role==null){string requested=Json.Text(hello,"remoteRole");if(!RemoteRole(requested))throw new IOException("Invalid remote role.");string id=Token();Peer op;lock(gate){if(pendingRemotes.Count>=8)throw new IOException("Too many waiting remotes.");pendingRemotes[id]=peer;op=studio;}if(op==null){peer.Send(new{type="unavailable",message="Open Studio on the laptop first."});return;}peer.Send(new{type="waiting"});op.Send(new{type="remoteRequest",requestId=id,role=requested,name=Json.Text(hello,"name").Substring(0,Math.Min(80,Json.Text(hello,"name").Length))});client.ReceiveTimeout=30000;while(!stopping){var message=Json.Decode(peer.ReadText());if(Json.Text(message,"type")=="ping")peer.Send(new{type="pong"});}return;}
            peer.RemoteId=Token();peer.Presentation=role=="presentation";object snapshot;lock(gate){Peer old;if(remotes.TryGetValue(token,out old))old.Close();remotes[token]=peer;var details=remoteDetails[token];if(!String.IsNullOrWhiteSpace(peer.RemoteName))details.name=peer.RemoteName;details.lastSeen=DateTime.UtcNow.ToString("o");SaveRemoteDetails();snapshot=remoteState;}client.ReceiveTimeout=30000;if(role=="facebook")peer.StartNotifications();peer.Send(new{type="approved",role});SendRemoteDevices();if(snapshot!=null)peer.Send(new{type="state",state=snapshot});if(role=="facebook"){if(audioState!=null)peer.Send(new{type="audioState",state=audioState});if(AudioStateRequested!=null)try{AudioStateRequested();}catch{}}DateTime window=DateTime.UtcNow;int commands=0,audioCommands=0;while(!stopping){var message=Json.Decode(peer.ReadText());lock(gate){Peer current;if(!remoteTokens.ContainsKey(token)||!remotes.TryGetValue(token,out current)||current!=peer)return;}string type=Json.Text(message,"type");if(type=="ping"){peer.Send(new{type="pong"});continue;}if(type=="audioStateRequest"&&role=="facebook"){if(AudioStateRequested!=null)try{AudioStateRequested();}catch{}continue;}if(type!="command"||!RemoteAllowed(role,Json.Text(message,"action")))continue;if((DateTime.UtcNow-window).TotalSeconds>=60){window=DateTime.UtcNow;commands=audioCommands=0;}if(Json.Text(message,"action")=="audio"){if(++audioCommands>1800)throw new IOException("Audio control rate limit reached.");var payload=message.ContainsKey("value")?message["value"] as Dictionary<string,object>:null;if(!RemoteAudioAllowed(payload)){peer.Send(new{type="audioError",message="Full EQ curve, dynamics and FX editing stay on the laptop. Remote supports faders, Mute, Solo (PFL), Groups, Master toggles and delay."});continue;}if(Json.Text(payload,"op")=="sync"){if(AudioStateRequested!=null)try{AudioStateRequested();}catch{}continue;}if(Json.Text(payload,"op")=="automix"){if(RemoteAutoMixRequested!=null)try{RemoteAutoMixRequested(payload);}catch{}continue;}if(AudioCommand!=null)try{AudioCommand(payload);}catch(Exception error){peer.Send(new{type="audioError",message=error.Message});}continue;}if(++commands>600)throw new IOException("Remote command limit reached.");Peer op;lock(gate){if(!remoteTokens.ContainsKey(token))return;op=studio;}if(op!=null)op.Send(new{type="remoteCommand",role,remoteId=peer.RemoteId,command=message});}
        }
                private readonly Dictionary<string,Tuple<string,string,DateTime>> presentationUploads=new Dictionary<string,Tuple<string,string,DateTime>>();
        private int presentationUploadCount;
        private void UploadPresentation(Stream stream,Dictionary<string,string> headers){
            string token,origin,filename,lengthText;headers.TryGetValue("X-IOWO-Remote",out token);headers.TryGetValue("Origin",out origin);headers.TryGetValue("X-IOWO-Filename",out filename);headers.TryGetValue("Content-Length",out lengthText);
            Peer owner=null;lock(gate){string role;if(token!=null&&remoteTokens.TryGetValue(token,out role)&&role=="presentation")remotes.TryGetValue(token,out owner);}
            if(owner==null||!owner.Presentation||origin!="https://"+Config.Address+":"+Config.Port){Respond(stream,403,"application/json",Encoding.UTF8.GetBytes("{\"error\":\"Pair the Presentation Remote first.\"}"));return;}
            long length;if(!long.TryParse(lengthText,out length)||length<1||length>256L*1024*1024){Respond(stream,413,"application/json",Encoding.UTF8.GetBytes("{\"error\":\"Choose a file up to 256 MB.\"}"));return;}
            string name=Path.GetFileName(Uri.UnescapeDataString(filename??"")),extension=Path.GetExtension(name).ToLowerInvariant();
            if(name.Length>180||!new[]{".json",".ppt",".pptx",".pdf",".mp3",".wav",".m4a",".aac",".flac",".ogg",".opus",".wma",".aif",".aiff",".png",".jpg",".jpeg",".webp",".mp4",".webm",".mov",".wmv",".avi",".mkv",".mpeg",".mpg",".m4v"}.Contains(extension)){Respond(stream,400,"application/json",Encoding.UTF8.GetBytes("{\"error\":\"Unsupported file type.\"}"));return;}
            if(System.Threading.Interlocked.Increment(ref presentationUploadCount)>2){System.Threading.Interlocked.Decrement(ref presentationUploadCount);Respond(stream,429,"application/json",Encoding.UTF8.GetBytes("{\"error\":\"Two uploads are already in progress.\"}"));return;}
            string id=Token(),folder=Path.Combine(Path.GetDirectoryName(webRoot),".state","remote-uploads",Guid.NewGuid().ToString("N")),path=Path.Combine(folder,name);bool complete=false;
            try{Directory.CreateDirectory(folder);using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write)){byte[] buffer=new byte[65536];long left=length;while(left>0){int count=stream.Read(buffer,0,(int)Math.Min(buffer.Length,left));if(count<=0)throw new EndOfStreamException();file.Write(buffer,0,count);left-=count;}}lock(gate)presentationUploads[id]=Tuple.Create(owner.RemoteId,path,DateTime.UtcNow);complete=true;Respond(stream,200,"application/json",Encoding.UTF8.GetBytes(Json.Encode(new{id,name,bytes=length})));}
            finally{System.Threading.Interlocked.Decrement(ref presentationUploadCount);if(!complete&&File.Exists(path))File.Delete(path);}
        }
        public string TakePresentationUpload(string remoteId,string id){lock(gate){Tuple<string,string,DateTime> value;if(!presentationUploads.TryGetValue(id,out value)||value.Item1!=remoteId)return null;presentationUploads.Remove(id);return DateTime.UtcNow-value.Item3>TimeSpan.FromMinutes(30)?null:value.Item2;}}

        public bool StreamingRemote(string id){lock(gate)return remotes.Any(p=>p.Value.RemoteId==id&&remoteTokens.ContainsKey(p.Key)&&remoteTokens[p.Key]=="facebook");}
        public bool PresentationRemote(string id){lock(gate)return remotes.Values.Any(p=>p.Presentation&&p.RemoteId==id);}
        public void VisualReply(string id,object reply){Peer p;lock(gate)p=remotes.Values.FirstOrDefault(x=>!x.Presentation&&x.RemoteId==id);if(p!=null)try{p.Send(reply);}catch{p.Close();}}
        public void PresentationReply(string id,object reply){Peer p;lock(gate)p=remotes.Values.FirstOrDefault(x=>x.Presentation&&x.RemoteId==id);if(p!=null)try{p.Send(reply);}catch{p.Close();}}
        public void PublishAudioState(object state){Peer[] targets;lock(gate){audioState=state;targets=remotes.Where(p=>remoteTokens.ContainsKey(p.Key)&&remoteTokens[p.Key]=="facebook").Select(p=>p.Value).ToArray();}byte[] payload=Encoding.UTF8.GetBytes(Json.Encode(new{type="audioState",state}));foreach(var peer in targets)peer.QueueNotification(payload,true);}
        public void PublishAudioAutoMix(object status){Peer[] targets;lock(gate){targets=remotes.Where(p=>remoteTokens.ContainsKey(p.Key)&&remoteTokens[p.Key]=="facebook").Select(p=>p.Value).ToArray();}byte[] payload=Encoding.UTF8.GetBytes(Json.Encode(new{type="audioAutoMixStatus",status}));foreach(var peer in targets)try{peer.Send(new{type="audioAutoMixStatus",status});}catch{}}
        public void PublishAudioMeters(object meters){Peer[] targets;lock(gate)targets=remotes.Where(p=>remoteTokens.ContainsKey(p.Key)&&remoteTokens[p.Key]=="facebook").Select(p=>p.Value).ToArray();byte[] payload=Encoding.UTF8.GetBytes(Json.Encode(meters));foreach(var peer in targets)peer.QueueNotification(payload,false);}
        public void PublishAudioPacket(byte[] packet){Peer[] targets;lock(gate)targets=audioListeners.Keys.Where(p=>p.AudioSource!="facebook").ToArray();foreach(var peer in targets)peer.QueueAudio(packet);}
        public void PublishBrowserAudioPacket(byte[] packet){Peer[] targets;lock(gate)targets=audioListeners.Keys.Where(p=>p.AudioSource=="facebook").ToArray();foreach(var peer in targets)peer.QueueAudio(packet);}
        private void HandleAudioListen(Peer peer,Dictionary<string,object> hello,TcpClient client,bool laptop){string token=Json.Text(hello,"token"),role=null;lock(gate){if(laptop&&token==OperatorToken)role="studio";else remoteTokens.TryGetValue(token,out role);if(role!="facebook"&&role!="studio"){peer.Send(new{type="unavailable",message="Pair the Streaming / Live remote before listening."});return;}if(audioListeners.Count>=6){peer.Send(new{type="unavailable",message="Six monitoring listeners are already connected."});return;}string source=Json.Text(hello,"source");if(source!=""&&source!="studio"&&source!="facebook"){peer.Send(new{type="unavailable",message="Choose Studio mix or Facebook return audio."});return;}if(source=="facebook"&&role!="facebook"){peer.Send(new{type="unavailable",message="Facebook return audio requires Streaming / Live access."});return;}peer.AudioSource=source;audioListeners[peer]=token;}client.SendTimeout=500;client.SendBufferSize=8192;client.ReceiveTimeout=30000;peer.Send(new{type="audioApproved",format="pcm16-stereo",latency="Local network monitoring"});peer.StartAudio();try{while(!stopping){var message=Json.Decode(peer.ReadText());if(Json.Text(message,"type")=="ping")peer.Send(new{type="pong"});}}finally{lock(gate)audioListeners.Remove(peer);peer.StopAudio();}}
        private void ApproveRemote(string id,string role){if(!RemoteRole(role))return;Peer applicant;lock(gate){if(!pendingRemotes.TryGetValue(id,out applicant))return;pendingRemotes.Remove(id);if(remoteTokens.Count>=30){applicant.Send(new{type="unavailable",message="Remote limit reached. Revoke unused remotes on the laptop."});return;}string token=Token();remoteTokens[token]=role;remoteDetails[token]=new RemoteDetails{id=Token(),name=String.IsNullOrWhiteSpace(applicant.RemoteName)?"Phone / tablet":applicant.RemoteName,lastSeen=DateTime.UtcNow.ToString("o")};File.WriteAllText(remoteFile,new JavaScriptSerializer().Serialize(remoteTokens));SaveRemoteDetails();applicant.Send(new{type="paired",token,role});}applicant.Close();SendRemoteDevices();}
        private void RejectRemote(string id){Peer applicant;lock(gate){if(!pendingRemotes.TryGetValue(id,out applicant))return;pendingRemotes.Remove(id);}applicant.Send(new{type="unavailable",message="Laptop declined pairing."});applicant.Close();}
        private void SaveRemoteDetails(){File.WriteAllText(remoteFile+".devices.json",new JavaScriptSerializer().Serialize(remoteDetails));}
        public object[] RemoteDevices(){lock(gate)return remoteTokens.Select(item=>{var details=remoteDetails[item.Key];return (object)new{id=details.id,name=details.name,role=item.Value,connected=remotes.ContainsKey(item.Key),lastSeen=details.lastSeen};}).ToArray();}
        private void SendRemoteDevices(){Peer op;object[] devices;lock(gate){op=studio;devices=RemoteDevices();}if(op!=null)try{op.Send(new{type="remoteDevices",devices});}catch{op.Close();}}
        public bool RevokeRemote(string id){
            lock(gate){var token=remoteDetails.Where(item=>item.Value.id==id&&remoteTokens.ContainsKey(item.Key)).Select(item=>item.Key).FirstOrDefault();if(token==null)return false;
                remoteTokens.Remove(token);remoteDetails.Remove(token);File.WriteAllText(remoteFile,new JavaScriptSerializer().Serialize(remoteTokens));SaveRemoteDetails();
                foreach(var listener in audioListeners.Where(item=>item.Value==token).Select(item=>item.Key).ToArray()){audioListeners.Remove(listener);listener.Close();}
                Peer peer;if(remotes.TryGetValue(token,out peer)){remotes.Remove(token);try{peer.Send(new{type="unavailable",reason="accessRemoved",message="Access removed on the laptop. Connect again and request approval to use these controls."});}catch{}peer.Close();}
            }SendRemoteDevices();return true;
        }
        public void RevokeRemotes(){lock(gate){foreach(var listener in audioListeners.Keys.ToArray())listener.Close();audioListeners.Clear();remoteTokens.Clear();remoteDetails.Clear();File.WriteAllText(remoteFile,"{}");SaveRemoteDetails();foreach(var peer in remotes.Values)peer.Close();foreach(var peer in pendingRemotes.Values)peer.Close();remotes.Clear();pendingRemotes.Clear();remoteState=null;}SendRemoteDevices();}
        public void DisconnectDevice(string id){lock(gate){Peer peer;if(phones.TryGetValue(id,out peer))peer.Close();}}
        private void SendPresence(){Peer op;Peer[] connected;lock(gate){op=studio;connected=phones.Values.ToArray();}
            var snapshot=Devices.Snapshot();
            if(op!=null)try{op.Send(new{type="presence",cameras=connected.Select(p=>snapshot.Devices.First(d=>d.Id==p.DeviceId).Slot).ToArray(),connectedDevices=connected.Select(p=>p.DeviceId).ToArray(),hotspotHostDevices=connected.Where(p=>p.HotspotHost).Select(p=>p.DeviceId).ToArray(),devices=Devices.PublicDevices()});}catch{op.Close();}
            foreach(var phone in connected)try{var device=snapshot.Devices.First(d=>d.Id==phone.DeviceId);phone.Send(new{type="assignment",camera=device.Slot,deviceId=device.Id,name=device.Name,placement=device.Placement,resolution=device.Resolution,bitrate=device.Bitrate,frameRate=device.FrameRate,facingMode=device.FacingMode});phone.Send(new{type="studio",connected=op!=null});}catch{phone.Close();}
        }
        private static string ReadHeader(Stream stream){var buffer=new List<byte>();int value;while((value=stream.ReadByte())>=0){buffer.Add((byte)value);if(buffer.Count>16384)throw new IOException("Headers too large");int n=buffer.Count;if(n>=4 && buffer[n-4]==13 && buffer[n-3]==10 && buffer[n-2]==13 && buffer[n-1]==10)return Encoding.ASCII.GetString(buffer.ToArray());}throw new EndOfStreamException();}
        private static void Respond(Stream stream,int status,string mime,byte[] data,bool phoneMicrophone=false){var header=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+" "+(status==200?"OK":"Error")+"\r\nContent-Type: "+mime+"\r\nContent-Length: "+data.Length+"\r\nConnection: close\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nPermissions-Policy: camera=(self), microphone="+(phoneMicrophone?"(self)":"()")+"\r\nContent-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self'; connect-src 'self'; img-src 'self' data:; media-src 'self' blob:; object-src 'none'; base-uri 'none'; frame-ancestors 'none'\r\n\r\n");stream.Write(header,0,header.Length);stream.Write(data,0,data.Length);}
        public void Dispose(){stopping=true;tlsListener.Stop();certificateListener.Stop();lock(gate){foreach(var client in clients.ToArray())client.Close();}certificate.Dispose();}
        internal sealed class Peer {
            public string AudioSource="studio";
            public bool HotspotHost;
            public DateTime AudioWindow=DateTime.UtcNow;public int AudioFrames;
            private readonly TcpClient client;private readonly Stream stream;private readonly object sendGate=new object();
            public bool IsStudio,Presentation;public string RemoteId,RemoteName;public int Camera;public string DeviceId;
            public Peer(TcpClient client,Stream stream){this.client=client;this.stream=stream;}
            public void Close(){audioSending=notifications=false;audioReady.Set();client.Close();}
            private byte[] Read(int length){var data=new byte[length];for(int done=0;done<length;){int n=stream.Read(data,done,length-done);if(n==0)throw new EndOfStreamException();done+=n;}return data;}
            public string ReadText(){using(var message=new MemoryStream()){bool started=false;while(true){var head=Read(2);bool final=(head[0]&128)!=0;int opcode=head[0]&15;
                if((head[0]&112)!=0 || (head[1]&128)==0)throw new IOException("Invalid WebSocket frame");
                ulong length=(uint)(head[1]&127);if(length==126){var n=Read(2);length=(uint)(n[0]*256+n[1]);}else if(length==127){var n=Read(8);length=0;foreach(byte b in n)length=(length<<8)|b;}
                ulong maximum=IsStudio||Presentation?1048576UL:65536UL;if(length>maximum || (ulong)message.Length+length>maximum)throw new IOException("Signaling message too large");
                if(opcode>=8 && (!final || length>125))throw new IOException("Invalid WebSocket control frame");
                var mask=Read(4);var payload=Read((int)length);for(int i=0;i<payload.Length;i++)payload[i]^=mask[i%4];
                if(opcode==8)throw new EndOfStreamException();if(opcode==9){SendFrame(10,payload);continue;}if(opcode==10)continue;
                if((!started && opcode!=1) || (started && opcode!=0))throw new IOException("Text signaling required");started=true;message.Write(payload,0,payload.Length);
                if(final)return new UTF8Encoding(false,true).GetString(message.ToArray());
            }}}
            private volatile bool notifications;private byte[] pendingState,pendingMeters;
            public void QueueNotification(byte[] packet,bool state){if(state)Interlocked.Exchange(ref pendingState,packet);else Interlocked.Exchange(ref pendingMeters,packet);}
            public void StartNotifications(){notifications=true;new Thread(()=>{try{while(notifications){var state=Interlocked.Exchange(ref pendingState,null);var meters=Interlocked.Exchange(ref pendingMeters,null);if(state!=null)SendFrame(1,state);if(meters!=null)SendFrame(1,meters);Thread.Sleep(30);}}catch{Close();}}){IsBackground=true,Name="IOWO remote meter updates"}.Start();}
            private volatile bool audioSending;private readonly object audioGate=new object();private readonly Queue<byte[]> audioQueue=new Queue<byte[]>();private readonly AutoResetEvent audioReady=new AutoResetEvent(false);private Thread audioSender;
            public void QueueAudio(byte[] packet){if(!audioSending)return;lock(audioGate){if(!audioSending)return;while(audioQueue.Count>=12)audioQueue.Dequeue();audioQueue.Enqueue(packet);}audioReady.Set();}
            public void StartAudio(){audioSending=true;audioSender=new Thread(()=>{while(audioSending){byte[] packet=null;lock(audioGate)if(audioQueue.Count>0)packet=audioQueue.Dequeue();if(packet==null){audioReady.WaitOne(100);continue;}try{SendFrame(2,packet);}catch{Close();break;}}}){IsBackground=true,Name="IOWO approved remote monitor"};audioSender.Start();}
            public void StopAudio(){audioSending=false;lock(audioGate)audioQueue.Clear();audioReady.Set();if(audioSender!=null&&audioSender!=Thread.CurrentThread)audioSender.Join(750);}
            public void Send(object value){SendFrame(1,Encoding.UTF8.GetBytes(Json.Encode(value)));}
            private void SendFrame(int opcode,byte[] payload){lock(sendGate){using(var frame=new MemoryStream()){frame.WriteByte((byte)(128|opcode));if(payload.Length<126)frame.WriteByte((byte)payload.Length);else if(payload.Length<=65535){frame.WriteByte(126);frame.WriteByte((byte)(payload.Length>>8));frame.WriteByte((byte)payload.Length);}else{frame.WriteByte(127);for(int shift=56;shift>=0;shift-=8)frame.WriteByte((byte)((ulong)payload.Length>>shift));}frame.Write(payload,0,payload.Length);var bytes=frame.ToArray();stream.Write(bytes,0,bytes.Length);}}}
        }
    }
}
