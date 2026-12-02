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
        private CoreWebView2SharedBuffer buffer;private bool testing;private int frames;private bool settingsSaveOk;private int pairingChecks;
        public TestForm(){Width=1280;Height=1000;Opacity=0;ShowInTaskbar=false;web.Dock=DockStyle.Fill;Controls.Add(web);Load+=async(s,e)=>await Run();}
        private async Task Run(){try{
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,".state","test-webview"),new CoreWebView2EnvironmentOptions("--disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows"));
            await web.EnsureCoreWebView2Async(env);buffer=env.CreateSharedBuffer(1280*720*4);
            web.CoreWebView2.SetVirtualHostNameToFolderMapping("studio.iowo.local",Path.Combine(root,"web"),CoreWebView2HostResourceAccessKind.DenyCors);
            web.CoreWebView2.WebMessageReceived+=async(s,e)=>{
                string json=e.WebMessageAsJson;
                if(json.Contains("\"ready\"")){
                    web.CoreWebView2.PostSharedBufferToScript(buffer,CoreWebView2SharedBufferAccess.ReadWrite,"{}");
                    web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"config\",\"error\":\"Automated browser verification\",\"network\":null,\"installed\":false}");
                }else if(json.Contains("\"frame\"")){
                    frames++;web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"frameAck\"}");
                    if(!testing){testing=true;await Task.Delay(500);await web.CoreWebView2.ExecuteScriptAsync(File.ReadAllText(Path.Combine(root,"tests","browser-checks.js")));}
                }else if(json.Contains("\"pairPhone\"")){
                    pairingChecks++;
                    if(pairingChecks<3)web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"pairingBlocked\",\"lanMissing\":true,\"message\":\"Connect the laptop to your router with a LAN cable, then check again.\"}");
                    else web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"pairingReady\",\"title\":\"1 · Test phone\",\"certificateUrl\":\"http://192.168.1.40:8080/\",\"url\":\"https://192.168.1.40:8443/phone.html#camera=1&token=test\"}");
                }else if(json.Contains("\"saveDevices\"")){
                    var saved=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(json);
                    var rows=(System.Collections.ArrayList)saved["devices"];settingsSaveOk=rows.Count==9;
                    foreach(System.Collections.Generic.Dictionary<string,object> row in rows)settingsSaveOk&=Convert.ToInt32(row["Rotation"])==0;
                    var first=(System.Collections.Generic.Dictionary<string,object>)rows[0];settingsSaveOk&=Convert.ToInt32(first["Resolution"])==540&&Convert.ToInt32(first["Bitrate"])==1500000&&(string)first["FacingMode"]=="user";
                    Console.WriteLine("Merged camera settings save payload: "+(settingsSaveOk?"PASS":"FAIL"));
                }else if(json.Contains("\"testResult\"")){
                    bool pointerOk=await CheckViewPointerInteraction();bool layoutOk=await CheckLayoutSizes();
                    File.WriteAllText(Path.Combine(root,".state","browser-results.json"),json);
                    using(var image=File.Create(Path.Combine(root,".state","studio-preview.png")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
                    var result=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(json);
                    bool ok=Convert.ToBoolean(result["ok"]) && frames>3 && Marshal.ReadByte(buffer.Buffer,3)==255 && layoutOk && settingsSaveOk && pointerOk;
                    Console.WriteLine("Browser render/crossfade/QR/shared-buffer checks: "+(ok?"PASS":"FAIL")+"; published frames: "+frames);
                    Console.WriteLine(json);Environment.ExitCode=ok?0:1;Close();
                }
            };
            web.Source=new Uri("https://studio.iowo.local/studio.html");
            var timer=new Timer{Interval=45000};timer.Tick+=(s,e)=>{Console.Error.WriteLine("Browser tests timed out");Environment.ExitCode=1;timer.Stop();Close();};timer.Start();
        }catch(Exception error){Console.Error.WriteLine(error);Environment.ExitCode=1;Close();}}
        private async Task<bool> CheckViewPointerInteraction(){
            await web.CoreWebView2.ExecuteScriptAsync("iowoTest.toggleDemo(true);iowoTest.select(1);if(!iowoTest.activeView().locked)document.getElementById('viewLock').click()");
            var raw=await web.CoreWebView2.ExecuteScriptAsync("(()=>{const r=iowoTest.canvas.getBoundingClientRect();return {x:r.left+r.width*.4,y:r.top+r.height*.4}})()");
            var position=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,double>>(raw);
            string x=position["x"].ToString(System.Globalization.CultureInfo.InvariantCulture),y=position["y"].ToString(System.Globalization.CultureInfo.InvariantCulture),movedX=(position["x"]+55).ToString(System.Globalization.CultureInfo.InvariantCulture),movedY=(position["y"]+35).ToString(System.Globalization.CultureInfo.InvariantCulture);
            await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mousePressed\",\"button\":\"left\",\"buttons\":1,\"clickCount\":1,\"x\":"+x+",\"y\":"+y+"}");
            await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseMoved\",\"buttons\":1,\"x\":"+movedX+",\"y\":"+movedY+"}");
            await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseReleased\",\"button\":\"left\",\"buttons\":0,\"clickCount\":1,\"x\":"+movedX+",\"y\":"+movedY+"}");
            await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseWheel\",\"deltaX\":0,\"deltaY\":-200,\"x\":"+movedX+",\"y\":"+movedY+"}");await Task.Delay(120);
            bool ok=await web.CoreWebView2.ExecuteScriptAsync("(()=>{const v=iowoTest.activeView();return v.panX>0&&v.panY>0&&v.zoom>1&&!v.interacting&&v.locked})()") =="true";
            Console.WriteLine("Real pointer drag pans in both directions; wheel zoom and lock: "+(ok?"PASS":"FAIL"));
            using(var image=File.Create(Path.Combine(root,".state","framing-preview.png")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
            await web.CoreWebView2.ExecuteScriptAsync("window.framingHeldSnapshot={...iowoTest.activeView()};document.getElementById('viewLock').click()");await Task.Delay(500);
            bool returning=await web.CoreWebView2.ExecuteScriptAsync("(()=>{const v=iowoTest.activeView(),held=window.framingHeldSnapshot;return !v.locked&&v.zoom>1&&v.zoom<held.zoom&&v.panX>0&&v.panX<held.panX&&v.panY>0&&v.panY<held.panY})()") =="true";
            Console.WriteLine("Unlocking starts gradual zoom/pan return in the live render loop: "+(returning?"PASS":"FAIL"));ok&=returning;
            await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('viewReset').click();if(iowoTest.activeView().locked)document.getElementById('viewLock').click();iowoTest.toggleDemo(false)");return ok;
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
            }
            await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Emulation.clearDeviceMetricsOverride","{}");
            await web.CoreWebView2.ExecuteScriptAsync("(()=>{const d=iowoTest.devices().sort((a,b)=>a.slot-b.slot);d.forEach((x,i)=>x.paired=i<2);iowoTest.applyDevices(d)})()");await Task.Delay(60);
            return all;
        }
        protected override void OnFormClosed(FormClosedEventArgs e){web.Dispose();if(buffer!=null)buffer.Dispose();base.OnFormClosed(e);}
    }
}
