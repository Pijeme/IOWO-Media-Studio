using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Iowo {
    internal static class Program {
        [STAThread] private static void Main(string[] args) {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));
            Directory.CreateDirectory(Path.Combine(root,".state"));
            Application.ThreadException+=(s,e)=>{AppLog.Write(Path.Combine(root,".state","startup.log"),e.Exception.ToString());MessageBox.Show(e.Exception.Message,"IOWO Media Studio");};
            AppDomain.CurrentDomain.UnhandledException+=(s,e)=>AppLog.Write(Path.Combine(root,".state","startup.log"),Convert.ToString(e.ExceptionObject));
            try { using(var singleInstance=new System.Threading.Mutex(true,"Local\\IOWOLiveStudio",out created)) {
                if(!created){MessageBox.Show("IOWO Media Studio is already running.");return;}
                Application.Run(new StudioForm(root,Array.IndexOf(args,"--smoke")>=0));
            }}catch(Exception error){AppLog.Write(Path.Combine(root,".state","startup.log"),error.ToString());MessageBox.Show(error.Message,"IOWO Media Studio could not start");}
        }
        private static bool created;
    }
    internal sealed class StudioForm : Form {
        private readonly string root;
        private readonly WebView2 browser=new WebView2();
        private readonly FrameMailbox mailbox;
        private CoreWebView2SharedBuffer shared;
        private LocalServer server;
        private NetworkConfig network;
        private readonly DeviceStore devices;
        private string networkError="Phone setup has not been configured. Run scripts\\Setup-Network.ps1.";
        private readonly Dictionary<int,int> shortcuts=new Dictionary<int,int>();
        private bool rendererReady,closing;
        private bool editingSettings;
        private readonly bool smoke;
        private int smokeFrames;
        private readonly Stopwatch smokeClock=new Stopwatch();
        private string shortcutStatus="";
        [DllImport("user32.dll",SetLastError=true)] private static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window,int id);
        public StudioForm(string folder,bool smokeTest=false) {
            smoke=smokeTest;if(smoke){Opacity=0;ShowInTaskbar=false;}
            root=folder;Text="IOWO Media Studio — Prototype";
            var workingArea=Screen.PrimaryScreen.WorkingArea;
            Width=Math.Min(1240,workingArea.Width);Height=Math.Min(860,workingArea.Height);
            MinimumSize=new Size(Math.Min(1000,workingArea.Width),Math.Min(640,workingArea.Height));
            StartPosition=FormStartPosition.CenterScreen;
            devices=new DeviceStore(Path.Combine(root,".state","devices.json"));
            for(int slot=0;slot<=DeviceStore.Capacity;slot++)shortcuts[slot]=slot;
            BackColor=Color.FromArgb(13,17,24);browser.Dock=DockStyle.Fill;Controls.Add(browser);
            string installed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"IOWO Live Studio");
            string frame=Directory.Exists(installed)?Path.Combine(installed,"program.frame"):Path.Combine(root,".state","program.frame");
            mailbox=new FrameMailbox(frame);
            string config=Path.Combine(root,".state","network.json");
            if(File.Exists(config))try {
                network=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<NetworkConfig>(File.ReadAllText(config));
                server=new LocalServer(network,Path.Combine(root,"web"),Path.Combine(root,".state","root.cer"),devices);
                server.Log+=message=>AppLog.Write(Path.Combine(root,".state","network.log"),message);
                server.Start();networkError="";
            }catch(Exception error){if(server!=null)server.Dispose();server=null;networkError=error.Message;}
            Load+=async (s,e)=>await InitializeBrowser();
        }
        private async Task InitializeBrowser() {
            try {
                var options=new CoreWebView2EnvironmentOptions("--disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows");
                var environment=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,".state","webview-profile"),options);
                await browser.EnsureCoreWebView2Async(environment);
                browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled=false;
                browser.CoreWebView2.Settings.AreDevToolsEnabled=false;
                browser.CoreWebView2.Settings.IsStatusBarEnabled=false;
                browser.CoreWebView2.Settings.IsWebMessageEnabled=true;
                browser.CoreWebView2.SetVirtualHostNameToFolderMapping("studio.iowo.local",Path.Combine(root,"web"),CoreWebView2HostResourceAccessKind.DenyCors);
                browser.CoreWebView2.NavigationStarting+=(s,e)=>{if(e.Uri!="https://studio.iowo.local/studio.html")e.Cancel=true;};
                browser.CoreWebView2.NewWindowRequested+=(s,e)=>e.Handled=true;
                browser.CoreWebView2.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
                browser.CoreWebView2.WebMessageReceived+=OnMessage;
                shared=environment.CreateSharedBuffer((ulong)FrameMailbox.Bytes);
                browser.Source=new Uri("https://studio.iowo.local/studio.html");
            }catch(Exception error){MessageBox.Show("Desktop browser could not start: "+error.Message,"IOWO Media Studio");}
        }
        private void Post(object value){if(!closing && browser.CoreWebView2!=null)browser.CoreWebView2.PostWebMessageAsJson(Json.Encode(value));}
        private void ConfigureShortcuts(bool enabled) {
            for(int i=0;i<=DeviceStore.Capacity;i++)UnregisterHotKey(Handle,100+i);
            var failed=new List<int>();
            if(enabled)foreach(var pair in shortcuts)if(!RegisterHotKey(Handle,100+pair.Key,0x4000,(uint)(0x60+pair.Value)))failed.Add(pair.Value);
            shortcutStatus=!enabled?"Global shortcuts disabled":failed.Count==0?"Global numpad shortcuts enabled · Num Lock ON":"Shortcut conflict: numpad "+string.Join(", ",failed);
            Post(new{type="shortcuts",status=shortcutStatus});
        }
        private void PostDevices(){var saved=devices.Snapshot();Post(new{type="devices",devices=devices.PublicDevices(),phoneTokens=devices.PhoneTokens,fadeDuration=saved.FadeDuration,shortcutsEnabled=saved.ShortcutsEnabled});}
        private async void OnMessage(object sender,CoreWebView2WebMessageReceivedEventArgs args) {
            if(args.Source!="https://studio.iowo.local/studio.html")return;
            try {
                var message=Json.Decode(args.WebMessageAsJson);string type=Json.Text(message,"type");
                if(type=="ready") {
                    rendererReady=true;
                    browser.CoreWebView2.PostSharedBufferToScript(shared,CoreWebView2SharedBufferAccess.ReadWrite,"{}");
                    Post(new{type="config",error=networkError,network=network==null?null:new {Address=network.Address,Port=network.Port,CertificatePort=network.CertificatePort},operatorToken=server==null?"":server.OperatorToken,
                        phoneTokens=devices.PhoneTokens,devices=devices.PublicDevices(),fadeDuration=devices.Snapshot().FadeDuration,shortcutsEnabled=devices.Snapshot().ShortcutsEnabled,installed=mailbox.Path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),StringComparison.OrdinalIgnoreCase)});
                    ConfigureShortcuts(devices.Snapshot().ShortcutsEnabled);
                }else if(type=="frame") {
                    mailbox.Publish(shared.Buffer);Post(new{type="frameAck"});
                    if(smoke){
                        if(smokeFrames++==0)smokeClock.Start();
                        if(smokeFrames==61){
                            var report=new{ok=true,frames=smokeFrames,programFps=60.0/smokeClock.Elapsed.TotalSeconds,shortcuts=shortcutStatus,mailbox=mailbox.Path,ethernetConnected=LanConnection.HasEthernet()};
                            File.WriteAllText(Path.Combine(root,".state","app-smoke.json"),Json.Encode(report));Close();
                        }
                    }
                }else if(type=="pairPhone"){
                    int slot=Convert.ToInt32(message["slot"]);if(slot<1||slot>DeviceStore.Capacity)return;
                    if(!LanConnection.HasEthernet())Post(new{type="pairingBlocked",lanMissing=true,message="Connect the laptop to your Wi-Fi router using an Ethernet/LAN cable. Keep the phones on that router's Wi-Fi, then check again. If Studio was opened before LAN connected, reopen Studio."});
                    else if(network==null || server==null || !LanConnection.HasEthernet(network.Address))Post(new{type="pairingBlocked",lanMissing=false,message="LAN is connected, but Studio's saved phone network is not ready. Reopen Studio after connecting LAN. If the Ethernet address changed, update the phone network setup for that address."});
                    else {CameraDevice device=null;foreach(var item in devices.Snapshot().Devices)if(item.Slot==slot)device=item;
                        Post(new{type="pairingReady",title="Connect a phone",url="https://"+network.Address+":"+network.Port+"/phone.html",certificateUrl="http://"+network.Address+":"+network.CertificatePort+"/"});
                    }
                }else if(type=="camera") {
                    string command=Json.Text(message,"command");if(command!="start" && command!="stop" && command!="probe")return;
                    var result=await RunCamera(command);Post(new{type="cameraResult",command=command,ok=result.Item1==0,message=result.Item2});
                }else if(type=="saveDevices"){
                    var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();
                    var changes=serializer.Deserialize<CameraDevice[]>(serializer.Serialize(message["devices"]));
                    int fade=Convert.ToInt32(message["fadeDuration"]);bool enabled=Convert.ToBoolean(message["shortcutsEnabled"]);
                    devices.Update(changes,fade,enabled);ConfigureShortcuts(enabled&&!editingSettings);PostDevices();if(server!=null)server.RefreshDevices();
                    Post(new{type="settingsSaved",message="Camera settings saved."});
                }else if(type=="saveCapture"){
                    string id=Json.Text(message,"deviceId");devices.UpdateCapture(id,Convert.ToInt32(message["resolution"]),Convert.ToInt32(message["bitrate"]),Json.Text(message,"facingMode"));
                    PostDevices();if(server!=null)server.RefreshDevices();var device=devices.FindId(id);
                    Post(new{type="captureSaved",deviceId=id,resolution=device.Resolution,bitrate=device.Bitrate,facingMode=device.FacingMode,message="Camera settings saved for "+device.Name+"."});
                }else if(type=="importPhone"){
                    if(network==null)throw new Exception("Configure the phone network first.");
                    devices.ImportLegacy(Convert.ToInt32(message["slot"]),Json.Text(message,"link"),network.Address);PostDevices();if(server!=null)server.RefreshDevices();
                    Post(new{type="settingsSaved",message="Old phone link remembered. Its page can now reconnect."});
                }else if(type=="resetPairing"){
                    string id=devices.ResetPairing(Json.Text(message,"deviceId"));if(server!=null)server.DisconnectDevice(id);PostDevices();if(server!=null)server.RefreshDevices();
                }else if(type=="editingSettings"){
                    editingSettings=Convert.ToBoolean(message["open"]);ConfigureShortcuts(!editingSettings&&devices.Snapshot().ShortcutsEnabled);
                }
            }catch(Exception error){Post(new{type="error",message=error.Message});}
        }
        private Task<Tuple<int,string>> RunCamera(string command){return Task.Run(()=>{
            string installed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"IOWO Live Studio","IOWOCamera.exe");
            string helper=File.Exists(installed)?installed:Path.Combine(root,"build","IOWOCamera.exe");
            var info=new ProcessStartInfo(helper,command){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            using(var process=Process.Start(info)){string text=process.StandardOutput.ReadToEnd()+process.StandardError.ReadToEnd();process.WaitForExit();return Tuple.Create(process.ExitCode,text);}
        });}
        protected override void WndProc(ref Message message) {
            if(message.Msg==0x0312 && rendererReady){int camera=message.WParam.ToInt32()-100;if(camera>=0 && camera<=DeviceStore.Capacity)Post(new{type="switch",camera=camera});}
            base.WndProc(ref message);
        }
        protected override void OnFormClosed(FormClosedEventArgs args) {
            closing=true;for(int i=0;i<=DeviceStore.Capacity;i++)UnregisterHotKey(Handle,100+i);
            if(server!=null)server.Dispose();browser.Dispose();if(shared!=null)shared.Dispose();mailbox.Dispose();base.OnFormClosed(args);
        }
    }
}
