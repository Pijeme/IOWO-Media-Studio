using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Iowo;
internal static class NetworkTests {
    private static int cameraCount;
    private static bool loopback,hotspotTest;
    private static string configFile;
    [STAThread] private static int Main(string[] args){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;cameraCount=args.Contains("--two")?2:9;loopback=args.Contains("--loopback");hotspotTest=args.Contains("--hotspot");int index=Array.IndexOf(args,"--config");if(index>=0&&index+1<args.Length)configFile=Path.GetFullPath(args[index+1]);Application.EnableVisualStyles();Application.Run(new TestForm());return Environment.ExitCode;}
    private sealed class TestForm : Form {
        private readonly string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));
        private readonly WebView2 studio=new WebView2();private readonly List<WebView2> phones=new List<WebView2>();
        private LocalServer server;private NetworkConfig config;private DeviceStore store;private string storePath;
        private CoreWebView2SharedBuffer buffer;private bool started;private int published,logFailures;
        public TestForm(){Width=1280;Height=850;Opacity=0;ShowInTaskbar=false;
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=4};
            for(int i=0;i<3;i++)layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33.33f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,55));for(int i=0;i<3;i++)layout.RowStyles.Add(new RowStyle(SizeType.Percent,15));
            studio.Dock=DockStyle.Fill;layout.Controls.Add(studio,0,0);layout.SetColumnSpan(studio,3);
            for(int i=0;i<cameraCount;i++){var phone=new WebView2{Dock=DockStyle.Fill};phones.Add(phone);layout.Controls.Add(phone,i%3,1+i/3);}
            Controls.Add(layout);Load+=async(s,e)=>await Run();
        }
        private void StartServer(){
            store=new DeviceStore(storePath);var captureSettings=store.Snapshot();foreach(var phone in captureSettings.Devices){phone.Resolution=360;phone.Bitrate=1500000;phone.FacingMode="environment";}store.Update(captureSettings.Devices,captureSettings.FadeDuration,false);
            server=new LocalServer(config,Path.Combine(root,"web"),Path.Combine(root,".state","root.cer"),store);
            // Reproduce the original crash condition: diagnostic output fails
            // while several TLS connection threads fail concurrently.
            server.Log+=message=>{Interlocked.Increment(ref logFailures);AppLog.Write(Path.Combine(root,".state","network-test.log"),message);throw new IOException("Intentional failing diagnostic subscriber");};server.Start();
        }
        private async Task Run(){try{
            config=new JavaScriptSerializer().Deserialize<NetworkConfig>(File.ReadAllText(configFile??Path.Combine(root,".state","network.json")));
            if(hotspotTest){config.Mode="hotspot";Console.WriteLine("Synthetic hotspot mode on current laptop adapter; configuration file unchanged. Physical hotspot traversal is not tested.");}
            if(loopback){config.Address="127.0.0.1";config.Pfx=Path.Combine(root,".state","test-loopback.pfx");}
            var a=new TcpListener(IPAddress.Parse(config.Address),0);var b=new TcpListener(IPAddress.Parse(config.Address),0);a.Start();b.Start();config.Port=((IPEndPoint)a.LocalEndpoint).Port;config.CertificatePort=((IPEndPoint)b.LocalEndpoint).Port;a.Stop();b.Stop();
            storePath=Path.Combine(root,".state","network-test-minimal-"+cameraCount+"-devices.json");StartServer();
            if(hotspotTest){var request=(HttpWebRequest)WebRequest.Create("https://"+config.Address+":"+config.Port+"/phone.html");request.Proxy=null;request.Timeout=5000;using(var response=request.GetResponse())using(var reader=new StreamReader(response.GetResponseStream())){string body=reader.ReadToEnd();if(!body.Contains("different camera memory")||!body.Contains("?connection=hotspot")||body.Contains("phone.js"))throw new Exception("Old camera bookmark was allowed to replace a different profile identity.");}Console.WriteLine("Old LAN bookmark directs to Hotspot memory without loading its pairing script: PASS.");}
            var environment=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,".state","network-test-webview-v2"),new CoreWebView2EnvironmentOptions("--use-fake-device-for-media-stream --use-fake-ui-for-media-stream --disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows"));
            await studio.EnsureCoreWebView2Async(environment);
            for(int i=0;i<phones.Count;i++){
                var phoneEnvironment=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,".state","network-test-phone-"+i),new CoreWebView2EnvironmentOptions("--use-fake-device-for-media-stream --use-fake-ui-for-media-stream --disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows"));
                await phones[i].EnsureCoreWebView2Async(phoneEnvironment);
                await phones[i].CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(i==0?"window.testBatteryListeners={};Object.defineProperty(navigator,'getBattery',{configurable:true,value:()=>Promise.resolve(window.testBattery={level:.76,charging:false,addEventListener:(name,handler)=>{window.testBatteryListeners[name]=handler}})})":"Object.defineProperty(navigator,'getBattery',{configurable:true,value:undefined})");
                phones[i].CoreWebView2.PermissionRequested+=(s,e)=>e.State=e.PermissionKind==CoreWebView2PermissionKind.Camera?CoreWebView2PermissionState.Allow:CoreWebView2PermissionState.Deny;
            }
            buffer=environment.CreateSharedBuffer(1280*720*4);
            studio.CoreWebView2.SetVirtualHostNameToFolderMapping("studio.iowo.local",Path.Combine(root,"web"),CoreWebView2HostResourceAccessKind.DenyCors);
            studio.CoreWebView2.WebMessageReceived+=async(s,e)=>{
                var message=Json.Decode(e.WebMessageAsJson);var type=Json.Text(message,"type");
                if(type=="ready"){
                    studio.CoreWebView2.PostSharedBufferToScript(buffer,CoreWebView2SharedBufferAccess.ReadWrite,"{}");
                    var saved=store.Snapshot();studio.CoreWebView2.PostWebMessageAsJson(Json.Encode(new{type="config",error="",network=new{Address=config.Address,Port=config.Port,CertificatePort=config.CertificatePort},operatorToken=server.OperatorToken,phoneTokens=server.PhoneTokens,devices=store.PublicDevices(),fadeDuration=saved.FadeDuration,shortcutsEnabled=false,installed=false}));
                    if(!started){started=true;await Task.Delay(500);
                        for(int i=0;i<cameraCount;i++){var device=saved.Devices.OrderBy(d=>d.Slot).ElementAt(i);phones[i].Source=new Uri(config.PhoneUrl(device));}
                        await Monitor();
                    }
                }else if(type=="saveCapture"){
                    string id=Json.Text(message,"deviceId");store.UpdateCapture(id,Convert.ToInt32(message["resolution"]),Convert.ToInt32(message["bitrate"]),Json.Text(message,"facingMode"));server.RefreshDevices();var device=store.FindId(id);
                    studio.CoreWebView2.PostWebMessageAsJson(Json.Encode(new{type="captureSaved",deviceId=id,resolution=device.Resolution,bitrate=device.Bitrate,facingMode=device.FacingMode,message="Camera settings saved."}));
                }else if(type=="frame"){published++;studio.CoreWebView2.PostWebMessageAsJson("{\"type\":\"frameAck\"}");}
            };
            foreach(var phone in phones)phone.CoreWebView2.NavigationCompleted+=async(s,e)=>{
                if(e.IsSuccess)await phone.CoreWebView2.ExecuteScriptAsync("document.getElementById('startPhone').click()");
                else Console.WriteLine("Phone navigation: "+e.WebErrorStatus);
            };
            studio.Source=new Uri("https://studio.iowo.local/studio.html");
            var watchdog=new System.Windows.Forms.Timer{Interval=90000};watchdog.Tick+=(s,e)=>{Console.Error.WriteLine("Network/restart test timed out");Environment.ExitCode=1;watchdog.Stop();Close();};watchdog.Start();
        }catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;Close();}}
        private async Task<List<Dictionary<string,object>>> Connections(){var raw=await studio.CoreWebView2.ExecuteScriptAsync("JSON.stringify(iowoTest.connections())");return new JavaScriptSerializer().Deserialize<List<Dictionary<string,object>>>(new JavaScriptSerializer().Deserialize<string>(raw));}
        private async Task<bool> WaitConnected(string phase){for(int attempt=0;attempt<35;attempt++){
            await Task.Delay(1000);var connections=await Connections();int live=connections.Count(c=>Json.Text(c,"state")=="connected"&&Convert.ToBoolean(c["live"])&&c.ContainsKey("stats")&&c["stats"]!=null);
            if(attempt%5==0)Console.WriteLine(phase+": "+live+" / "+cameraCount+" live feeds");if(live==cameraCount)return true;
        }return false;}
        private async Task CheckOrientationChanges(){
            await phones[0].CoreWebView2.CallDevToolsProtocolMethodAsync("Emulation.setDeviceMetricsOverride","{\"width\":390,\"height\":844,\"deviceScaleFactor\":1,\"mobile\":true}");
            await phones[0].CoreWebView2.CallDevToolsProtocolMethodAsync("Runtime.evaluate","{\"expression\":\"iowoPhoneTest.fullscreen()\",\"userGesture\":true,\"awaitPromise\":true}");
            bool fullscreen=await phones[0].CoreWebView2.ExecuteScriptAsync("!!document.fullscreenElement")=="true";
            await phones[0].CoreWebView2.ExecuteScriptAsync(File.ReadAllText(Path.Combine(root,"tests","orientation-probe.js")));
            foreach(bool landscape in new[]{false,true}){
                if(landscape)await phones[0].CoreWebView2.ExecuteScriptAsync("iowoOrientationProbe.landscape()");
                bool correct=false;for(int attempt=0;attempt<30;attempt++){
                    await Task.Delay(150);
                    string check="(()=>{const v=document.querySelector('#media1 video'),portrait=v.videoHeight>v.videoWidth;if(!v.videoWidth||portrait!=="+(landscape?"false":"true")+")return false;const c=iowoTest.canvas.getContext('2d'),left=c.getImageData(320,360,1,1).data,right=c.getImageData(960,360,1,1).data;return v.style.transform.includes('rotate("+(landscape?"0":"90")+"deg)')&&left[0]>180&&left[1]<60&&right[0]<60&&right[1]>180})()";
                    if(await studio.CoreWebView2.ExecuteScriptAsync(check)=="true"){correct=true;break;}
                }
                if(!correct)throw new Exception("Incoming "+(landscape?"landscape":"portrait")+" frames did not remain landscape in the laptop output.");
                foreach(var size in new[]{new[]{390,844},new[]{844,390}}){
                    await phones[0].CoreWebView2.CallDevToolsProtocolMethodAsync("Emulation.setDeviceMetricsOverride","{\"width\":"+size[0]+",\"height\":"+size[1]+",\"deviceScaleFactor\":1,\"mobile\":true}");await Task.Delay(100);
                    string mobile=await phones[0].CoreWebView2.ExecuteScriptAsync("(()=>{const v=document.getElementById('localVideo'),s=getComputedStyle(v),r=v.getBoundingClientRect();return s.objectFit==='contain'&&s.transform==='none'&&Math.abs(r.left)<2&&Math.abs(r.top)<2&&Math.abs(r.width-innerWidth)<2&&Math.abs(r.height-innerHeight)<2&&!document.getElementById('rotateHint')})()");
                    if(mobile!="true")throw new Exception("Mobile preview did not fill its viewport naturally after frame dimensions changed.");
                    var shot=Json.Decode(await phones[0].CoreWebView2.CallDevToolsProtocolMethodAsync("Page.captureScreenshot","{\"format\":\"png\",\"captureBeyondViewport\":true}"));
                    byte[] pixels=Convert.FromBase64String(Json.Text(shot,"data"));
                    using(var bytes=new MemoryStream(pixels))using(var image=new System.Drawing.Bitmap(bytes)){
                        double sw=landscape?320:180,sh=landscape?180:320,scale=Math.Min(image.Width/sw,image.Height/sh),w=sw*scale,h=sh*scale,left=(image.Width-w)/2,top=(image.Height-h)/2;
                        foreach(double x in new[]{.03,.97})foreach(double y in new[]{.04,.96}){var pixel=image.GetPixel((int)(left+w*x),(int)(top+h*y));if(pixel.R+pixel.G+pixel.B<170)throw new Exception("A phone picture corner was cropped or missing.");}
                    }
                    if(landscape)File.WriteAllBytes(Path.Combine(root,".state",size[0]<size[1]?"phone-fit-portrait.png":"phone-fit-landscape.png"),pixels);
                    Console.WriteLine("Mobile preserves all four corners in "+size[0]+"x"+size[1]+" with "+(landscape?"landscape":"portrait")+" frames; laptop stays landscape: PASS");
                }
            }
            await phones[0].CoreWebView2.ExecuteScriptAsync("iowoOrientationProbe.restore()");
            await phones[0].CoreWebView2.ExecuteScriptAsync("if(document.fullscreenElement)document.exitFullscreen()");
            await phones[0].CoreWebView2.CallDevToolsProtocolMethodAsync("Emulation.clearDeviceMetricsOverride","{}");await Task.Delay(500);
            Console.WriteLine("Mobile fitted preview preserves full landscape laptop feed; browser fullscreen "+(fullscreen?"entered":"unavailable in this test host")+": PASS");
        }
        private async Task Monitor(){try{
            // Malformed TLS peers used to cause a secondary unhandled logging
            // exception. The production server must survive them alongside RTP.
            await Task.Run(()=>Parallel.For(0,12,i=>{try{using(var bad=new TcpClient()){bad.Connect(config.Address,config.Port);bad.GetStream().Write(new byte[]{1,2,3,4,5,6,7,8},0,8);}}catch{}}));
            if(!await WaitConnected("Initial connect"))throw new Exception("Not all simulated phone feeds connected.");
            await Task.Delay(800);
            if(await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('battery1').textContent==='76%'&&document.getElementById('battery2').textContent==='Battery unavailable'")!="true")throw new Exception("Battery telemetry / unsupported browser fallback was not delivered.");
            await phones[0].CoreWebView2.ExecuteScriptAsync("window.testBattery.level=.12;window.testBatteryListeners.levelchange()");await Task.Delay(900);
            if(await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('battery1').textContent==='12%'&&document.getElementById('battery1').classList.contains('battery-low')")!="true")throw new Exception("Battery changes or low-battery state did not update.");Console.WriteLine("Phone-reported battery, live level changes and unsupported-browser fallback: PASS (synthetic battery API).");
            using(var picture=File.Create(Path.Combine(root,".state","phone-preview.png")))await phones[0].CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,picture);
            var mobileForms=await phones[0].CoreWebView2.ExecuteScriptAsync("document.querySelectorAll('input,select').length");
            if(mobileForms!="0")throw new Exception("Mobile camera page still exposes settings.");
            var fullView=await phones[0].CoreWebView2.ExecuteScriptAsync("(()=>{const r=document.getElementById('localVideo').getBoundingClientRect();return Math.abs(r.width-innerWidth)<2&&Math.abs(r.height-innerHeight)<2})()");
            if(fullView!="true")throw new Exception("Mobile camera does not fill the browser viewport.");
            var firstConnection=(await Connections()).First(c=>Json.Text(c,"camera")=="1");
            await studio.CoreWebView2.ExecuteScriptAsync("iowoTest.select(1)");await Task.Delay(400);
            var framesBefore=published;await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('songMode').click()");await Task.Delay(1200);
            if(published<=framesBefore||await studio.CoreWebView2.ExecuteScriptAsync("iowoTest.switcher.active")!="1"||(await Connections()).Count(c=>Json.Text(c,"state")=="connected"&&Convert.ToBoolean(c["live"]))!=cameraCount)throw new Exception("Song Mode interrupted the live camera output.");
            await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('liveMode').click()");
            Console.WriteLine("Song/Live mode switching keeps both phone cameras and output active: PASS");
            framesBefore=published;await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('sceneSourcesTab').click()");await Task.Delay(3200);
            if(published<=framesBefore||(await Connections()).Count(c=>Json.Text(c,"state")=="connected"&&Convert.ToBoolean(c["live"]))!=cameraCount||await studio.CoreWebView2.ExecuteScriptAsync("iowoTest.switcher.active")!="1")throw new Exception("Scene thumbnail view interrupted the on-air cameras.");
            await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('cameraSourcesTab').click()");Console.WriteLine("Camera/Scene thumbnail tabs preserve both live camera streams: PASS");
            await studio.CoreWebView2.ExecuteScriptAsync("window.originalPeers=[...sources.values()].filter(s=>s.pc).map(s=>({id:s.id,pc:s.pc}));const scene=IOWOSceneModel.create('Network dual','split',iowoTest.devices().sort((a,b)=>a.slot-b.slot));iowoVisuals.test.stage(scene);iowoSuite.visualApi.take(scene,'facebook');iowoVisuals.test.replace(0,'camera','2')");await Task.Delay(700);
            if(await studio.CoreWebView2.ExecuteScriptAsync("window.originalPeers.every(p=>sources.get(p.id).pc===p.pc)&&[...sources.values()].filter(s=>s.pc).length===window.originalPeers.length")!="true")throw new Exception("Multi-camera scene preparation restarted or duplicated a camera connection.");
            await studio.CoreWebView2.ExecuteScriptAsync("iowoVisuals.test.takePreview();iowoSuite.visualApi.take(IOWOSceneModel.create('Network four','four',iowoTest.devices().sort((a,b)=>a.slot-b.slot)),'facebook')");await Task.Delay(500);
            if((await Connections()).Count(c=>Json.Text(c,"state")=="connected"&&Convert.ToBoolean(c["live"]))!=cameraCount)throw new Exception("Scene publication interrupted the existing phone feeds.");await studio.CoreWebView2.ExecuteScriptAsync("iowoTest.select(1)");Console.WriteLine("Scene presets, Preview replacement and Take Live reuse existing camera peers: PASS");
            await phones[0].CoreWebView2.ExecuteScriptAsync("(()=>{const t=stream.getVideoTracks()[0];window.zoomMock={track:t,cap:t.getCapabilities,settings:t.getSettings,apply:t.applyConstraints,value:1};t.getCapabilities=()=>({zoom:{min:.5,max:3,step:.1}});t.getSettings=()=>({zoom:window.zoomMock.value});t.getConstraints=()=>({width:{ideal:640},advanced:[{exposureMode:'continuous'}]});t.applyConstraints=async c=>{if(c.width.ideal!==640||c.advanced[0].exposureMode!=='continuous')throw Error('Lost existing constraints');window.zoomMock.value=c.advanced[c.advanced.length-1].zoom;};reportCameraZoom()})()");
            bool zoomAvailable=false;for(int i=0;i<20;i++){await Task.Delay(100);if(await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('zoomMode').textContent==='Phone zoom'")=="true"){zoomAvailable=true;break;}}
            if(!zoomAvailable)throw new Exception("Phone zoom capability did not reach Studio.");
            await studio.CoreWebView2.ExecuteScriptAsync("window.savedDraw=IOWOFraming.draw;IOWOFraming.draw=function(c,s,o){window.observedProgramZoom=o.zoom;return window.savedDraw.call(this,c,s,o)};document.getElementById('viewLock').click();document.getElementById('zoomSlider').value='-100';document.getElementById('zoomSlider').dispatchEvent(new Event('input'))");
            bool zoomApplied=false;for(int i=0;i<25;i++){await Task.Delay(100);if(await phones[0].CoreWebView2.ExecuteScriptAsync("window.zoomMock.value")== "0.5"){zoomApplied=true;break;}}
            if(!zoomApplied)throw new Exception("Original slider did not apply 0.5x phone zoom.");
            if(await studio.CoreWebView2.ExecuteScriptAsync("window.observedProgramZoom")!="1")throw new Exception("Phone zoom was incorrectly applied a second time in the laptop compositor.");
            await Task.Delay(400);if(await phones[0].CoreWebView2.ExecuteScriptAsync("window.zoomMock.value")!="0.5")throw new Exception("Locked phone zoom did not hold.");
            await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('viewLock').click()");
            bool returned=false;for(int i=0;i<40;i++){await Task.Delay(100);if(await phones[0].CoreWebView2.ExecuteScriptAsync("window.zoomMock.value")=="1"){returned=true;break;}}
            if(!returned)throw new Exception("Unlocked phone zoom did not gradually return to normal.");
            await phones[0].CoreWebView2.ExecuteScriptAsync("(()=>{const m=window.zoomMock,t=m.track;t.getCapabilities=m.cap;t.getSettings=m.settings;t.applyConstraints=m.apply;delete t.getConstraints;reportCameraZoom()})()");await Task.Delay(300);
            if(await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('zoomMode').textContent")!="\"Digital zoom\"")throw new Exception("Unsupported phone zoom should fall back to digital zoom.");
            await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('viewLock').click();document.getElementById('zoomSlider').value='50';document.getElementById('zoomSlider').dispatchEvent(new Event('input'))");await Task.Delay(150);
            if(await studio.CoreWebView2.ExecuteScriptAsync("window.observedProgramZoom")!="2")throw new Exception("Digital fallback did not zoom the actual program output.");
            await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('zoomSlider').value='0';document.getElementById('zoomSlider').dispatchEvent(new Event('input'));document.getElementById('viewLock').click();IOWOFraming.draw=window.savedDraw");
            Console.WriteLine("Phone camera zoom capability, targeted command, confirmation and unsupported fallback: PASS");
            await CheckOrientationChanges();
            firstConnection=(await Connections()).First(c=>Json.Text(c,"camera")=="1");
            int beforeDim=Convert.ToInt32(((Dictionary<string,object>)firstConnection["stats"])["frames"]);
            await phones[0].CoreWebView2.ExecuteScriptAsync("iowoPhoneTest.dim()");await Task.Delay(1800);
            var dimState=await phones[0].CoreWebView2.ExecuteScriptAsync("iowoPhoneTest.state().running&&iowoPhoneTest.state().dimmed&&iowoPhoneTest.state().trackState==='live'&&!document.getElementById('dimOverlay').hidden");
            int afterDim=Convert.ToInt32(((Dictionary<string,object>)(await Connections()).First(c=>Json.Text(c,"camera")=="1")["stats"])["frames"]);
            if(dimState!="true" || afterDim<=beforeDim)throw new Exception("Dim-screen mode interrupted camera transmission.");
            var pictureAlive=await studio.CoreWebView2.ExecuteScriptAsync("(()=>{if(iowoTest.switcher.active!==1)return false;const p=iowoTest.canvas.getContext('2d').getImageData(0,0,1280,720).data;let lit=0,n=0;for(let i=0;i<p.length;i+=212){n++;if(p[i]+p[i+1]+p[i+2]>45)lit++;}return lit>n*.1})()");
            if(pictureAlive!="true")throw new Exception("Phone dim overlay blacked out the transmitted picture.");
            await phones[0].CoreWebView2.ExecuteScriptAsync("iowoPhoneTest.restore()");
            var otherPhones=store.Snapshot().Devices.Where(d=>d.Slot!=1).Select(d=>Json.Encode(d)).ToArray();
            await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('quickResolution').value='540';document.getElementById('quickBitrate').value='2500000';document.getElementById('quickLens').value='user';document.getElementById('quickLens').dispatchEvent(new Event('change'))");
            bool applied=false;for(int attempt=0;attempt<20;attempt++){await Task.Delay(250);if(await phones[0].CoreWebView2.ExecuteScriptAsync("(()=>{const s=iowoPhoneTest.state();return s.capture.resolution===540&&s.capture.bitrate===2500000&&s.capture.facingMode==='user'&&s.trackState==='live'&&s.connectionState==='connected'})()") =="true"){applied=true;break;}}
            if(!applied||new DeviceStore(storePath).Snapshot().Devices.First(d=>d.Slot==1).Resolution!=540||!otherPhones.SequenceEqual(store.Snapshot().Devices.Where(d=>d.Slot!=1).Select(d=>Json.Encode(d))))throw new Exception("Quick capture controls failed to apply to only the selected phone.");
            Console.WriteLine("Quick resolution/bitrate/lens changes reached the live phone and persisted: PASS");
            await studio.CoreWebView2.ExecuteScriptAsync("window.confirm=()=>true;document.getElementById('operatingMode').value='presentation';document.getElementById('operatingMode').dispatchEvent(new Event('change'))");
            bool paused=false;for(int attempt=0;attempt<25;attempt++){await Task.Delay(120);if(await phones[0].CoreWebView2.ExecuteScriptAsync("iowoPhoneTest.state().running&&!iowoPhoneTest.state().trackState")=="true"){paused=true;break;}}
            if(!paused)throw new Exception("Presentation Only did not stop actual phone capture.");
            await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('operatingMode').value='full';document.getElementById('operatingMode').dispatchEvent(new Event('change'))");
            if(!await WaitConnected("Resume after Presentation Only"))throw new Exception("Full Studio could not resume the same paired phones.");Console.WriteLine("Presentation Only stops phone tracks and Full Studio resumes remembered cameras: PASS");
            await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('quickResolution').value='360';document.getElementById('quickBitrate').value='1500000';document.getElementById('quickLens').value='environment';document.getElementById('quickLens').dispatchEvent(new Event('change'))");await Task.Delay(1000);
            string lastId=store.Snapshot().Devices.First(d=>d.Slot==cameraCount).Id;
            await studio.CoreWebView2.ExecuteScriptAsync("iowoTest.select("+cameraCount+")");await Task.Delay(500);
            var changed=store.Snapshot();changed.Devices.First(d=>d.Slot==1).Slot=cameraCount;changed.Devices.First(d=>d.Id==lastId).Slot=1;store.Update(changed.Devices,250,false);server.RefreshDevices();await Task.Delay(1000);
            if(await studio.CoreWebView2.ExecuteScriptAsync("iowoTest.switcher.active")!="1")throw new Exception("On-air phone did not keep its identity during reassignment.");
            await phones[0].CoreWebView2.ExecuteScriptAsync("signalActivity=performance.now()-36000;iowoPhoneTest.checkConnection()");await Task.Delay(1800);
            if(!await WaitConnected("Stalled signalling recovery"))throw new Exception("Phone did not reconnect after a stalled signalling connection.");Console.WriteLine("Stalled local connection closes and reconnects without new approval: PASS.");
            var before=store.PhoneTokens;server.Dispose();await Task.Delay(300);StartServer();
            if(!before.SequenceEqual(store.PhoneTokens))throw new Exception("Saved phone tokens changed after restart.");
            studio.CoreWebView2.Reload();
            if(!await WaitConnected("Same phone pages after server restart"))throw new Exception("Remembered phone pages did not automatically reconnect.");
            await studio.CoreWebView2.ExecuteScriptAsync("iowoTest.select("+cameraCount+")");await Task.Delay(500);
            string oldToken=store.Snapshot().Devices.First(d=>d.Slot==2).Token;
            await phones[0].CoreWebView2.ExecuteScriptAsync("localStorage.removeItem(iowoPhoneTest.identityKey)");
            phones[0].Source=new Uri(config.PhoneUrl());
            bool requestSeen=false;for(int i=0;i<40;i++){await Task.Delay(250);if(await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('phoneRequestDialog').open")=="true"){requestSeen=true;break;}}
            if(!requestSeen)throw new Exception("Shared link did not request approval.");
            await studio.CoreWebView2.ExecuteScriptAsync("window.confirm=()=>true;document.getElementById('requestCamera').value='2';document.getElementById('approveRequest').click()");
            bool approved=false;for(int i=0;i<40;i++){await Task.Delay(250);if(await phones[0].CoreWebView2.ExecuteScriptAsync("(()=>{const p=JSON.parse(localStorage.getItem(iowoPhoneTest.identityKey)||'{}');return !!p.token&&p.camera===2})()")=="true"){approved=true;break;}}
            if(!approved||store.Snapshot().Devices.First(d=>d.Slot==2).Token==oldToken)throw new Exception("Phone identity was not saved after replacing a camera.");
            await phones[0].CoreWebView2.ExecuteScriptAsync("document.getElementById('startPhone').click()");
            if(!await WaitConnected("Shared phone connection"))throw new Exception("Phone failed to connect after approval.");
            phones[0].Source=new Uri(config.PhoneUrl());
            if(!await WaitConnected("Shared link reopened"))throw new Exception("Phone did not reconnect through shared link.");
            if(await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('phoneRequestDialog').open")=="true")throw new Exception("Recognized phone requested approval again.");
            Console.WriteLine("Shared link approval, replacement, saved identity and reconnect: PASS");
            if(cameraCount==2){
                await phones[1].CoreWebView2.ExecuteScriptAsync("localStorage.removeItem(iowoPhoneTest.identityKey)");
                phones[1].Source=new Uri(config.PhoneUrl());
                bool secondRequest=false;for(int i=0;i<40;i++){await Task.Delay(250);if(await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('phoneRequestDialog').open")=="true"){secondRequest=true;break;}}
                if(!secondRequest)throw new Exception("Second phone did not request approval.");
                await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('requestCamera').value='1';document.getElementById('approveRequest').click()");
                bool secondApproved=false;for(int i=0;i<40;i++){await Task.Delay(250);if(await phones[1].CoreWebView2.ExecuteScriptAsync("(()=>{const p=JSON.parse(localStorage.getItem(iowoPhoneTest.identityKey)||'{}');return !!p.token&&p.camera===1})()")=="true"){secondApproved=true;break;}}
                if(!secondApproved)throw new Exception("Second phone did not receive its own identity.");
                await phones[1].CoreWebView2.ExecuteScriptAsync("document.getElementById('startPhone').click()");
                if(!await WaitConnected("Two shared-link phones"))throw new Exception("Both shared-link phones did not connect.");
                phones[0].Source=new Uri(config.PhoneUrl());phones[1].Source=new Uri(config.PhoneUrl());await Task.Delay(1500);
                if(!await WaitConnected("Both shared links reopened"))throw new Exception("Both identities did not reconnect separately.");
                if(await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('phoneRequestDialog').open")=="true")throw new Exception("Recognized phones requested another approval.");
                Console.WriteLine("Two independent browser identities reconnect using one shared URL: PASS");
            }
            var credentials=store.PhoneTokens;var identities=new List<string>();foreach(var phone in phones)identities.Add(new JavaScriptSerializer().Deserialize<string>(await phone.CoreWebView2.ExecuteScriptAsync("JSON.parse(localStorage.getItem(iowoPhoneTest.identityKey)).deviceId")));
            server.Dispose();var nextListener=new TcpListener(IPAddress.Parse(config.Address),0);nextListener.Start();config.Port=((IPEndPoint)nextListener.LocalEndpoint).Port;nextListener.Stop();StartServer();studio.CoreWebView2.Reload();await Task.Delay(700);
            for(int i=0;i<phones.Count;i++)phones[i].Source=new Uri(config.PhoneUrl(store.FindId(identities[i])));
            if(!await WaitConnected("Saved-phone QR at a different browser origin"))throw new Exception("Saved-phone reconnection failed after the address/port changed.");
            if(!credentials.SequenceEqual(store.PhoneTokens)||await studio.CoreWebView2.ExecuteScriptAsync("document.getElementById('phoneRequestDialog').open")=="true")throw new Exception("Address-change reconnection reset credentials or requested a replacement approval.");Console.WriteLine("Saved-phone reconnect QR restores existing identities across browser origins without reset or approval: PASS.");
            int frames=published;await Task.Delay(3000);double fps=(published-frames)/3.0;var final=await Connections();
            bool ok=logFailures>0&&fps>0;var result=new{ok,cameras=cameraCount,sourceResolution="360p synthetic devices on one laptop",sameLinksAfterRestart=true,slotReassignment=true,mobileSettingsRemoved=true,fullViewportCamera=true,automaticLandscapeAcrossFrameChanges=true,dimModeContinuesStreaming=true,quickCaptureAppliesAndPersists=applied,concurrentDiagnosticFailuresSurvived=logFailures,programFps=fps,connections=final};
            string json=Json.Encode(result);File.WriteAllText(Path.Combine(root,".state","network-results.json"),json);Console.WriteLine(json);Environment.ExitCode=ok?0:1;Close();
        }catch(Exception error){Console.Error.WriteLine(error);Environment.ExitCode=1;Close();}}
        protected override void OnFormClosed(FormClosedEventArgs e){studio.Dispose();foreach(var phone in phones)phone.Dispose();if(buffer!=null)buffer.Dispose();if(server!=null)server.Dispose();base.OnFormClosed(e);}
    }
}
