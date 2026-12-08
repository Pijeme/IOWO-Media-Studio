using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
internal static class BrowserTests {
    [STAThread] private static int Main(){Application.EnableVisualStyles();Application.Run(new TestForm());return Environment.ExitCode;}
    private sealed class TestForm : Form {
        private readonly WebView2 web=new WebView2();
        private readonly string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));
        private CoreWebView2SharedBuffer buffer,ledBuffer;private bool testing,holdLedAck;private int frames,ledFrames;private string pendingLedAck;private bool settingsSaveOk;private int pairingChecks;private bool songSaveReceived,setlistSaveReceived;
        public TestForm(){Width=1280;Height=1000;Opacity=0;ShowInTaskbar=false;web.Dock=DockStyle.Fill;Controls.Add(web);Load+=async(s,e)=>await Run();}
        private async Task Run(){try{
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,".state","test-webview"),new CoreWebView2EnvironmentOptions("--disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows"));
            await web.EnsureCoreWebView2Async(env);buffer=env.CreateSharedBuffer(1280*720*4);ledBuffer=env.CreateSharedBuffer(1280*720*4);
            web.CoreWebView2.SetVirtualHostNameToFolderMapping("studio.iowo.local",Path.Combine(root,"web"),CoreWebView2HostResourceAccessKind.DenyCors);
            web.CoreWebView2.WebMessageReceived+=async(s,e)=>{
                string json=e.WebMessageAsJson;
                if(json.Contains("\"ready\"")){
                    web.CoreWebView2.PostSharedBufferToScript(buffer,CoreWebView2SharedBufferAccess.ReadWrite,"{}");
                    web.CoreWebView2.PostSharedBufferToScript(ledBuffer,CoreWebView2SharedBufferAccess.ReadWrite,"{\"output\":\"led\"}");
                    web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"config\",\"error\":\"Automated browser verification\",\"network\":null,\"installed\":false}");
                }else if(json.Contains("\"bibleCatalogue\"")){
                    web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"bibleCatalogue\",\"requestId\":\"catalogue\",\"catalogue\":{\"available\":false,\"translations\":[],\"books\":[]}}");
                }else if(json.Contains("\"ledFrame\"")){
                    var led=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(json);ledFrames++;pendingLedAck="{\"type\":\"ledFrameAck\",\"generation\":"+led["generation"]+"}";if(!holdLedAck)web.CoreWebView2.PostWebMessageAsJson(pendingLedAck);
                }else if(json.Contains("\"frame\"")){
                    frames++;web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"frameAck\"}");
                    if(!testing){testing=true;await Task.Delay(500);await web.CoreWebView2.ExecuteScriptAsync(File.ReadAllText(Path.Combine(root,"tests","browser-checks.js")));}
                }else if(json.Contains("\"pairPhone\"")){
                    pairingChecks++;
                    if(pairingChecks<3)web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"pairingBlocked\",\"lanMissing\":true,\"message\":\"Connect the laptop to your router with a LAN cable, then check again.\"}");
                    else web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"pairingReady\",\"title\":\"1 · Test phone\",\"certificateUrl\":\"http://192.168.1.40:8080/\",\"url\":\"https://192.168.1.40:8443/phone.html#camera=1&token=test\"}");
                }else if(json.Contains("\"songSave\"")){
                    var saved=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(json);
                    var song=(System.Collections.Generic.Dictionary<string,object>)saved["song"];var order=(System.Collections.ArrayList)song["arrangement"];songSaveReceived=Convert.ToString(song["title"])=="Local test song"&&Convert.ToString(song["artist"])=="Test artist"&&order.Count==2&&Convert.ToString(order[0])=="Verse 1";
                    web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"songSaved\",\"id\":\""+song["songId"]+"\"}");
                }else if(json.Contains("\"songSetlistSave\"")){
                    var saved=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(json);
                    setlistSaveReceived=Convert.ToString(saved["id"])=="fixture-list"&&((System.Collections.ArrayList)saved["items"]).Count==1;
                }else if(json.Contains("\"songGet\"")){
                    web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"songDetails\",\"song\":{\"songId\":\"fixture-song\",\"title\":\"Fixture song\",\"artist\":\"Fixture artist\",\"language\":\"English\",\"sections\":[{\"id\":\"Verse 1\",\"lyrics\":[\"A made-up test line\"]},{\"id\":\"Chorus\",\"lyrics\":[\"Another test line\"]}],\"arrangement\":[\"Verse 1\",\"Chorus\"]}}");
                }else if(json.Contains("\"saveDevices\"")){
                    var saved=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(json);
                    var rows=(System.Collections.ArrayList)saved["devices"];settingsSaveOk=rows.Count==9;
                    foreach(System.Collections.Generic.Dictionary<string,object> row in rows)settingsSaveOk&=Convert.ToInt32(row["Rotation"])==0;
                    var first=(System.Collections.Generic.Dictionary<string,object>)rows[0];settingsSaveOk&=Convert.ToInt32(first["Resolution"])==540&&Convert.ToInt32(first["Bitrate"])==1500000&&(string)first["FacingMode"]=="user";
                    Console.WriteLine("Merged camera settings save payload: "+(settingsSaveOk?"PASS":"FAIL"));
                }else if(json.Contains("\"testResult\"")){
                    bool songUiOk=await CheckSongInterface();bool outputsOk=await CheckSeparateOutputs();bool monitorsOk=await CheckMonitorLayout();bool pointerOk=await CheckViewPointerInteraction();bool layoutOk=await CheckLayoutSizes();bool notificationOk=await CheckNotification();
                    File.WriteAllText(Path.Combine(root,".state","browser-results.json"),json);
                    using(var image=File.Create(Path.Combine(root,".state","studio-preview.png")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
                    var result=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(json);
                    bool ok=Convert.ToBoolean(result["ok"]) && frames>3 && Marshal.ReadByte(buffer.Buffer,3)==255 && layoutOk && settingsSaveOk && pointerOk && songUiOk && outputsOk && notificationOk && monitorsOk;
                    Console.WriteLine("Browser render/crossfade/QR/shared-buffer checks: "+(ok?"PASS":"FAIL")+"; published frames: "+frames);
                    Console.WriteLine(json);Environment.ExitCode=ok?0:1;Close();
                }
            };
            web.Source=new Uri("https://studio.iowo.local/studio.html");
            var timer=new Timer{Interval=45000};timer.Tick+=(s,e)=>{Console.Error.WriteLine("Browser tests timed out");Environment.ExitCode=1;timer.Stop();Close();};timer.Start();
        }catch(Exception error){Console.Error.WriteLine(error);Environment.ExitCode=1;Close();}}
        private async Task<bool> CheckMonitorLayout(){
            web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"suiteData\",\"settings\":[],\"presets\":[],\"account\":\"\",\"conflicts\":[],\"scenes\":[{\"id\":\"layout-test-scene\",\"value\":{\"kind\":\"composition\",\"name\":\"Layout test scene\",\"layers\":[{\"kind\":\"color\",\"color\":\"#0000ff\",\"visible\":true,\"x\":0,\"y\":0,\"w\":1,\"h\":1}]}}]}");
            await Task.Delay(60);
            string raw=await web.CoreWebView2.ExecuteScriptAsync(File.ReadAllText(Path.Combine(root,"tests","monitor-checks.js")));
            var result=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(raw);bool ok=Convert.ToBoolean(result["ok"]);
            Console.WriteLine("Preview/Live arrangement, thumbnail tabs and output isolation: "+(ok?"PASS":"FAIL "+raw));
            await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Emulation.setDeviceMetricsOverride","{\"width\":1536,\"height\":864,\"deviceScaleFactor\":1,\"mobile\":false}");await Task.Delay(100);
            using(var file=File.Create(Path.Combine(root,"build","preview-live-layout.png")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
            await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Emulation.clearDeviceMetricsOverride","{}");await web.CoreWebView2.ExecuteScriptAsync("iowoTest.toggleDemo(false)");return ok;
        }
        private async Task<bool> CheckNotification(){
            bool ok=await web.CoreWebView2.ExecuteScriptAsync("(()=>{const d=document;d.getElementById('noticeClose').click();iowoTest.selectTarget(9);const box=d.getElementById('notice'),shown=!box.hidden&&box.classList.contains('error')&&d.getElementById('noticeText').textContent.includes('not connected');d.getElementById('noticeClose').click();return shown&&box.hidden})()") == "true";
            Console.WriteLine("Disconnected-camera warning remains visible and dismissible: "+(ok?"PASS":"FAIL"));return ok;
        }
        private async Task<bool> CheckSeparateOutputs(){
            web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"ledDisplays\",\"displays\":[],\"active\":true,\"selected\":\"\"}");
            await Task.Delay(150);
            await web.CoreWebView2.ExecuteScriptAsync("(()=>{const d=document,t=iowoTest;t.toggleDemo(true);t.selectTarget(1);d.getElementById('outputMode').value='separate';d.getElementById('outputMode').dispatchEvent(new Event('change'));d.getElementById('outputTarget').value='led';d.getElementById('outputTarget').dispatchEvent(new Event('change'));t.selectTarget(2)})()");
            await Task.Delay(300);
            bool first=await web.CoreWebView2.ExecuteScriptAsync("iowoTest.switcher.active===1&&document.getElementById('outputQuick').textContent.includes('Second Screen 2')") == "true";
            bool different=Marshal.ReadByte(buffer.Buffer,0)!=Marshal.ReadByte(ledBuffer.Buffer,0)||Marshal.ReadByte(buffer.Buffer,1)!=Marshal.ReadByte(ledBuffer.Buffer,1)||Marshal.ReadByte(buffer.Buffer,2)!=Marshal.ReadByte(ledBuffer.Buffer,2);
            bool lyrics=await web.CoreWebView2.ExecuteScriptAsync("(()=>{const a=document.createElement('canvas'),b=document.createElement('canvas');a.width=b.width=1280;a.height=b.height=720;const x=a.getContext('2d'),y=b.getContext('2d');iowoSongWorkspace.drawLyrics(x);iowoSongWorkspace.drawLyrics(y);const pa=x.getImageData(0,0,1280,720).data,pb=y.getImageData(0,0,1280,720).data;let lower=0,difference=0;for(let row=0;row<720;row++)for(let col=0;col<1280;col++){const i=(row*1280+col)*4+3;if(row>500&&pa[i])lower++;if(pa[i]!==pb[i])difference++;}return lower>100&&difference===0})()") == "true";
            await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('backgroundsButton').click();document.getElementById('basicBackgrounds').click();document.getElementById('backgroundColor').value='#102030';document.getElementById('backgroundColor').dispatchEvent(new Event('input'));document.getElementById('takeBackground').click()");await Task.Delay(250);
            bool color=Marshal.ReadByte(ledBuffer.Buffer,0)==0x10&&Marshal.ReadByte(ledBuffer.Buffer,1)==0x20&&Marshal.ReadByte(ledBuffer.Buffer,2)==0x30&&await web.CoreWebView2.ExecuteScriptAsync("iowoTest.switcher.active===1&&document.getElementById('lyricLiveStatus').textContent.includes('LYRICS LIVE')")=="true";
            await web.CoreWebView2.ExecuteScriptAsync("(()=>{document.getElementById('outputTarget').value='both';iowoTest.selectTarget(3)})()");await Task.Delay(200);
            bool both=await web.CoreWebView2.ExecuteScriptAsync("iowoTest.switcher.active===3&&document.getElementById('outputQuick').textContent.includes('Second Screen 3')") == "true";
            await web.CoreWebView2.ExecuteScriptAsync("(()=>{document.getElementById('outputMode').value='same';document.getElementById('outputMode').dispatchEvent(new Event('change'));iowoTest.toggleDemo(false)})()");web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"ledDisplays\",\"displays\":[],\"active\":false,\"selected\":\"\"}");
            holdLedAck=true;pendingLedAck=null;int beforeLed=ledFrames,beforeFrames=frames;web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"ledDisplays\",\"displays\":[],\"active\":true}");await Task.Delay(750);bool independent=ledFrames-beforeLed<=1&&frames-beforeFrames>8;holdLedAck=false;if(pendingLedAck!=null)web.CoreWebView2.PostWebMessageAsJson(pendingLedAck);web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"ledDisplays\",\"displays\":[],\"active\":false}");Console.WriteLine("Stalled LED acknowledgement preserves Facebook frames with one bounded LED handoff: "+(independent?"PASS":"FAIL"));
            bool ok=first&&different&&both&&lyrics&&color&&independent;Console.WriteLine("Separate LED camera, color background, shared lyrics and output targeting: "+(ok?"PASS":"FAIL"));return ok;
        }
        private async Task<bool> CheckSongInterface(){
            await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('songMode').click()");
            web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"songLibrary\",\"songs\":[{\"id\":\"fixture-song\",\"title\":\"Fixture song\",\"artist\":\"Fixture artist\",\"language\":\"English\"},{\"id\":\"fixture-other\",\"title\":\"Gugma fixture\",\"artist\":\"Other artist\",\"language\":\"Cebuano\"}],\"setlists\":[{\"id\":\"fixture-list\",\"name\":\"Sunday test\",\"items\":[]}]}");await Task.Delay(150);
            string checks=await web.CoreWebView2.ExecuteScriptAsync("(()=>{const q=document.getElementById('songSearch');q.value='gugma';q.dispatchEvent(new Event('input'));const found=document.querySelectorAll('#songList .song-item');const filtered=found.length===1&&found[0].textContent==='Gugma fixture';q.value='';q.dispatchEvent(new Event('input'));document.querySelector('#songList .song-item').click();return filtered})()");
            await Task.Delay(150);bool details=await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('songSections').textContent.includes('A made-up test line')")=="true";
            bool preview=await web.CoreWebView2.ExecuteScriptAsync("(()=>{document.getElementById('nextSection').click();const next=document.getElementById('previewLyric').textContent==='Another test line';document.getElementById('previousSection').click();return next&&document.getElementById('previewLyric').textContent==='A made-up test line'&&!document.getElementById('takeLyrics')})()")=="true";
            await web.CoreWebView2.ExecuteScriptAsync("(()=>{const dt=new DataTransfer(),item=document.querySelector('#songList .song-item'),list=document.getElementById('setlistItems');item.dispatchEvent(new DragEvent('dragstart',{dataTransfer:dt,bubbles:true}));list.dispatchEvent(new DragEvent('drop',{dataTransfer:dt,bubbles:true}));document.getElementById('addSong').click();document.getElementById('editTitle').value='Local test song';document.getElementById('editArtist').value='Test artist';const lines=document.getElementById('pasteLyrics');lines.value='Verse 1:\\nA line made for testing\\nChorus:\\nAnother line';lines.dispatchEvent(new Event('input'));document.getElementById('saveSong').click()})()");await Task.Delay(250);
            bool lyrics=await web.CoreWebView2.ExecuteScriptAsync("(()=>{const d=document,t=iowoTest;t.select(0);d.getElementById('clearLyrics').click();t.render(performance.now(),true);const c=t.canvas.getContext('2d'),before=c.getImageData(0,0,1280,720).data;d.getElementById('nextSection').click();t.render(performance.now(),true);const live=c.getImageData(0,0,1280,720).data;let difference=0;for(let i=0;i<live.length;i+=4)if(live[i]!==before[i]||live[i+1]!==before[i+1]||live[i+2]!==before[i+2])difference++;d.getElementById('nextSection').click();const held=d.getElementById('lyricLiveStatus').textContent.includes('Fixture song');d.getElementById('clearLyrics').click();t.render(performance.now(),true);const cleared=c.getImageData(0,0,1280,720).data;let remaining=0;for(let i=0;i<cleared.length;i+=4)if(cleared[i]!==before[i]||cleared[i+1]!==before[i+1]||cleared[i+2]!==before[i+2])remaining++;return difference>100&&held&&remaining===0})()") == "true";
            Console.WriteLine("Lyrics navigation goes live and clear preserves standby: "+(lyrics?"PASS":"FAIL"));
            bool keys=await web.CoreWebView2.ExecuteScriptAsync("(()=>{const d=document;if(d.getElementById('songEditor').open)d.getElementById('songEditor').close();d.body.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowUp',bubbles:true}));const first=d.getElementById('previewLyric').textContent==='A made-up test line';d.body.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowDown',bubbles:true}));const second=d.getElementById('previewLyric').textContent==='Another test line';d.body.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowLeft',bubbles:true}));const back=d.getElementById('previewLyric').textContent==='A made-up test line';d.getElementById('songSearch').dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowDown',bubbles:true}));return first&&second&&back&&d.getElementById('previewLyric').textContent==='A made-up test line'&&d.getElementById('lyricLiveStatus').textContent.includes('LYRICS LIVE')})()") == "true";
            Console.WriteLine("Lyric arrow keys and typing protection: "+(keys?"PASS":"FAIL"));
            bool ok=checks=="true"&&details&&preview&&lyrics&&keys&&songSaveReceived&&setlistSaveReceived;
            Console.WriteLine("Song search, preview, automatic sections and setlist drag: "+(ok?"PASS":"FAIL"));
            await web.CoreWebView2.ExecuteScriptAsync("if(document.getElementById('songEditor').open)document.getElementById('songEditor').close();document.getElementById('liveMode').click()");return ok;
        }
        private async Task<bool> CheckViewPointerInteraction(){
            await web.CoreWebView2.ExecuteScriptAsync("iowoTest.toggleDemo(true);iowoTest.select(1);if(!iowoTest.activeView().locked)document.getElementById('viewLock').click()");
            var raw=await web.CoreWebView2.ExecuteScriptAsync("(()=>{const r=iowoTest.canvas.getBoundingClientRect();return {x:r.left+r.width*.4,y:r.top+r.height*.4}})()");
            var position=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,double>>(raw);
            string x=position["x"].ToString(System.Globalization.CultureInfo.InvariantCulture),y=position["y"].ToString(System.Globalization.CultureInfo.InvariantCulture),movedX=(position["x"]+55).ToString(System.Globalization.CultureInfo.InvariantCulture),movedY=(position["y"]+35).ToString(System.Globalization.CultureInfo.InvariantCulture);
            await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mousePressed\",\"button\":\"left\",\"buttons\":1,\"clickCount\":1,\"x\":"+x+",\"y\":"+y+"}");
            await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseMoved\",\"buttons\":1,\"x\":"+movedX+",\"y\":"+movedY+"}");
            await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseReleased\",\"button\":\"left\",\"buttons\":0,\"clickCount\":1,\"x\":"+movedX+",\"y\":"+movedY+"}");
            await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseWheel\",\"deltaX\":0,\"deltaY\":-200,\"x\":"+movedX+",\"y\":"+movedY+"}");await Task.Delay(120);
            bool ok=await web.CoreWebView2.ExecuteScriptAsync("(()=>{const v=iowoTest.activeView();return v.panX===0&&v.panY===0&&v.zoom>1&&!v.interacting&&v.locked})()") =="true";
            Console.WriteLine("Pointer drag does not pan; wheel zoom and lock: "+(ok?"PASS":"FAIL"));
            using(var image=File.Create(Path.Combine(root,".state","framing-preview.png")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
            await web.CoreWebView2.ExecuteScriptAsync("window.framingHeldSnapshot={...iowoTest.activeView()};document.getElementById('viewLock').click()");await Task.Delay(500);
            bool returning=await web.CoreWebView2.ExecuteScriptAsync("(()=>{const v=iowoTest.activeView(),held=window.framingHeldSnapshot;return !v.locked&&v.zoom>1&&v.zoom<held.zoom})()") =="true";
            Console.WriteLine("Unlocking starts gradual zoom return in the live render loop: "+(returning?"PASS":"FAIL"));ok&=returning;
            await web.CoreWebView2.ExecuteScriptAsync("if(iowoTest.activeView().locked)document.getElementById('viewLock').click();iowoTest.toggleDemo(false)");return ok;
        }
        private async Task<bool> CheckLayoutSizes(){
            bool all=true;
            foreach(var size in new[]{new[]{984,600},new[]{1024,640},new[]{1280,720},new[]{1600,900}}){
                await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Emulation.setDeviceMetricsOverride","{\"width\":"+size[0]+",\"height\":"+size[1]+",\"deviceScaleFactor\":1,\"mobile\":false}");
                await Task.Delay(60);
                foreach(int count in new[]{0,1,2,4,9}){
                    await web.CoreWebView2.ExecuteScriptAsync("iowoTest.toggleDemo(false);(()=>{const d=iowoTest.devices().sort((a,b)=>a.slot-b.slot);d.forEach((x,i)=>x.paired=i<"+count+");iowoTest.applyDevices(d)})()");
                    await Task.Delay(40);
                    var state=await web.CoreWebView2.ExecuteScriptAsync(File.ReadAllText(Path.Combine(root,"tests","layout-checks.js")));
                    var parsed=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(state);
                    bool ok=Convert.ToBoolean(parsed["ok"]);all&=ok;
                    Console.WriteLine("Layout "+size[0]+"x"+size[1]+", "+count+" cameras: "+(ok?"PASS":"FAIL "+state));
                }
                await web.CoreWebView2.ExecuteScriptAsync("iowoTest.openSettings()");
                foreach(string tab in new[]{"cameras","recovery"}){
                    await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('tab-"+tab+"').click()");await Task.Delay(35);
                    var state=await web.CoreWebView2.ExecuteScriptAsync(File.ReadAllText(Path.Combine(root,"tests","settings-layout-checks.js")));
                    var parsed=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(state);
                    bool ok=Convert.ToBoolean(parsed["ok"]);all&=ok;Console.WriteLine("Settings "+size[0]+"x"+size[1]+", "+tab+": "+(ok?"PASS":"FAIL "+state));
                    if(size[0]==984&&tab=="cameras")using(var image=File.Create(Path.Combine(root,".state","settings-preview.png")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
                }
                await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('settingsDialog').close()");
                await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('songMode').click()");await Task.Delay(50);
                var songLayout=await web.CoreWebView2.ExecuteScriptAsync(File.ReadAllText(Path.Combine(root,"tests","layout-checks.js")));
                var songParsed=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(songLayout);
                bool songOk=Convert.ToBoolean(songParsed["ok"]);all&=songOk;Console.WriteLine("Song workspace "+size[0]+"x"+size[1]+": "+(songOk?"PASS":"FAIL "+songLayout));
                if(size[0]==1280)using(var image=File.Create(Path.Combine(root,".state","song-workspace-preview.png")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
                                await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('sermonMode').click()");await Task.Delay(50);var sermonLayout=await web.CoreWebView2.ExecuteScriptAsync(File.ReadAllText(Path.Combine(root,"tests","sermon-layout-checks.js")));var sermonParsed=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(sermonLayout);bool sermonOk=Convert.ToBoolean(sermonParsed["ok"]);all&=sermonOk;Console.WriteLine("Sermon workspace "+size[0]+"x"+size[1]+": "+(sermonOk?"PASS":"FAIL "+sermonLayout));
                await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('liveMode').click()");
            }
            await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Emulation.clearDeviceMetricsOverride","{}");
            await web.CoreWebView2.ExecuteScriptAsync("(()=>{const d=iowoTest.devices().sort((a,b)=>a.slot-b.slot);d.forEach((x,i)=>x.paired=i<2);iowoTest.applyDevices(d)})()");await Task.Delay(60);
            return all;
        }
        protected override void OnFormClosed(FormClosedEventArgs e){web.Dispose();if(buffer!=null)buffer.Dispose();base.OnFormClosed(e);}
    }
}
