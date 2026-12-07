using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Iowo;
internal static class RemoteTests {
 static int checks;static JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=1048576};
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;Console.WriteLine(name+": PASS");}
 static async Task<ClientWebSocket> Connect(NetworkConfig c,string origin,object hello){var ws=new ClientWebSocket();ws.Options.SetRequestHeader("Origin",origin);using(var timeout=new CancellationTokenSource(6000))await ws.ConnectAsync(new Uri("wss://"+c.Address+":"+c.Port+"/signal"),timeout.Token);await Send(ws,hello);return ws;}
 static async Task Send(ClientWebSocket ws,object value){var bytes=Encoding.UTF8.GetBytes(json.Serialize(value));await ws.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,CancellationToken.None);}
 static async Task<Dictionary<string,object>> Receive(ClientWebSocket ws,string type){using(var timeout=new CancellationTokenSource(6000))for(int count=0;count<12;count++){using(var stream=new MemoryStream()){var buffer=new byte[8192];WebSocketReceiveResult read;do{read=await ws.ReceiveAsync(new ArraySegment<byte>(buffer),timeout.Token);if(read.MessageType==WebSocketMessageType.Close)throw new IOException("Unexpected socket close.");stream.Write(buffer,0,read.Count);}while(!read.EndOfMessage);var value=json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(stream.ToArray()));if(Json.Text(value,"type")==type)return value;}}throw new IOException("Expected message was not received.");}
 static int Main(){try{Run().GetAwaiter().GetResult();return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}}
 static async Task Run(){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..")),temp=Path.Combine(Path.GetTempPath(),"iowo-remotes-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);try{
  var config=json.Deserialize<NetworkConfig>(File.ReadAllText(Path.Combine(root,".state","network.json")));config.Address="127.0.0.1";config.Pfx=Path.Combine(root,".state","test-loopback.pfx");var port=new TcpListener(IPAddress.Loopback,0);port.Start();config.Port=((IPEndPoint)port.LocalEndpoint).Port;port.Stop();port.Start();config.CertificatePort=((IPEndPoint)port.LocalEndpoint).Port;port.Stop();string registry=Path.Combine(temp,"remotes.json");var store=new DeviceStore(Path.Combine(temp,"devices.json"));
  using(var server=new LocalServer(config,Path.Combine(root,"web"),Path.Combine(root,".state","root.cer"),store,registry)){server.Start();using(var studio=await Connect(config,"https://studio.iowo.local",new{type="hello",role="studio",token=server.OperatorToken})){await Receive(studio,"hello");string origin="https://"+config.Address+":"+config.Port;
   foreach(string role in new[]{"presentation","facebook","led"}){string token;using(var request=await Connect(config,origin,new{type="hello",role="requestRemote",remoteRole=role,name="Original test remote"})){await Receive(request,"waiting");var approval=await Receive(studio,"remoteRequest");Check(Json.Text(approval,"role")==role,"Unpaired "+role+" remote waits for laptop approval");await Send(studio,new{type="remoteApprove",requestId=approval["requestId"],role});token=Json.Text(await Receive(request,"paired"),"token");}
    using(var remote=await Connect(config,origin,new{type="hello",role="remote",remoteRole=role,token})){var hello=await Receive(remote,"approved");Check(Json.Text(hello,"role")==role,"Approved "+role+" token restores its granted role");string forbidden=role=="presentation"?"camera":"next",allowed=role=="presentation"?"next":"camera";await Send(remote,new{type="command",action=forbidden,value=2});await Send(remote,new{type="command",action=allowed,value=1});var forwarded=await Receive(studio,"remoteCommand");Check(Json.Text((Dictionary<string,object>)forwarded["command"],"action")==allowed&&Json.Text(forwarded,"role")==role,"Server blocks "+role+" commands outside its permission");
     if(role=="facebook"){int audioControls=0;server.AudioCommand=value=>{audioControls++;};await Send(remote,new{type="command",action="audio",value=new{op="master",parameter="delayMs",value=120}});for(int i=0;i<40&&audioControls==0;i++)await Task.Delay(20);Check(audioControls==1,"Streaming / Live remote shares its approved role with audio controls");}
     using(var listener=await Connect(config,origin,new{type="hello",role="audioListen",token})){var accepted=await Receive(listener,role=="facebook"?"audioApproved":"unavailable");Check(Json.Text(accepted,"type")== (role=="facebook"?"audioApproved":"unavailable"),role+" monitoring access matches its granted role");if(role=="facebook"){var bytes=new byte[32];bytes[0]=73;server.PublishAudioPacket(bytes);using(var timeout=new CancellationTokenSource(3000)){var buffer=new byte[100];var received=await listener.ReceiveAsync(new ArraySegment<byte>(buffer),timeout.Token);Check(received.MessageType==WebSocketMessageType.Binary&&received.Count==32&&buffer[0]==73,"Approved streaming listener receives bounded binary stereo packets");}}}
     await Send(studio,new{type="remoteState",state=new{title="Original test",payload=new string('x',70000)}});var state=await Receive(remote,"state");Check(((string)((Dictionary<string,object>)state["state"])["payload"]).Length==70000,"Large "+role+" snapshot uses valid WebSocket framing");}
   }
   Check(LocalServer.RemoteAllowed("facebook","audio")&&!LocalServer.RemoteAllowed("led","audio")&&!LocalServer.RemoteAllowed("presentation","audio"),"Only Streaming / Live has audio mixing permission");
   Check(File.Exists(registry)&&json.Deserialize<Dictionary<string,string>>(File.ReadAllText(registry)).Count==3,"Approved remote identities persist independently of camera tokens");server.RevokeRemotes();Check(json.Deserialize<Dictionary<string,string>>(File.ReadAllText(registry)).Count==0,"Laptop revocation clears all remote access");
  }}
  Check(LocalServer.RemoteAllowed("presentation","sermon")&&!LocalServer.RemoteAllowed("facebook","sermon")&&!LocalServer.RemoteAllowed("led","sermon"),"Only approved Presentation remotes can control Sermon progression");
  Check(LocalServer.RemoteAllowed("presentation","style")&&!LocalServer.RemoteAllowed("facebook","clear")&&!LocalServer.RemoteAllowed("led","song")&&!LocalServer.RemoteAllowed("unknown","camera"),"Unknown roles and lyric commands remain denied");Console.WriteLine(checks+" local TLS remote checks passed.");
 }finally{Directory.Delete(temp,true);}}
}
