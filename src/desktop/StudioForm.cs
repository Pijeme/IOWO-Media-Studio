using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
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
            Application.ThreadException+=(s,e)=>{AppLog.Write(Path.Combine(root,".state","startup.log"),e.Exception.ToString());MessageBox.Show(e.Exception.Message,"Worship Media Studio");};
            AppDomain.CurrentDomain.UnhandledException+=(s,e)=>AppLog.Write(Path.Combine(root,".state","startup.log"),Convert.ToString(e.ExceptionObject));
            try { using(var singleInstance=new System.Threading.Mutex(true,"Local\\IOWOLiveStudio",out created)) {
                if(!created){MessageBox.Show("Worship Media Studio is already running.");return;}
                bool splashSmoke=Array.IndexOf(args,"--splash-smoke")>=0,smoke=Array.IndexOf(args,"--smoke")>=0||splashSmoke,screenshot=Array.IndexOf(args,"--song-screenshot")>=0;
                if(!smoke&&!screenshot&&!EnsureActivation(root))return;
                if(splashSmoke||(!smoke&&!screenshot))Application.Run(new StudioApplicationContext(root,splashSmoke));
                else Application.Run(new StudioForm(root,smoke,screenshot));
            }}catch(Exception error){AppLog.Write(Path.Combine(root,".state","startup.log"),error.ToString());MessageBox.Show(error.Message,"Worship Media Studio could not start");}
        }
        private static bool EnsureActivation(string root){
            var account=new ChurchAccount(Path.Combine(root,".state"));string reason;long expires;
            if(!account.LocalAccess(out reason,out expires)){
                using(var dialog=new StudioActivationDialog(account,reason)){if(dialog.ShowDialog()!=DialogResult.OK)return false;}
                if(!account.LocalAccess(out reason,out expires)){MessageBox.Show(reason,"Worship Media Studio");return false;}
                string first=Path.Combine(root,".state","first-run.pending");if(!File.Exists(Path.Combine(root,".state","installation-complete.txt"))&&!File.Exists(Path.Combine(root,".state","workspace-owner.txt"))&&!File.Exists(first))File.WriteAllText(first,"1");
            }
            if(expires>0){long now=(long)(DateTime.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;int days=(int)Math.Ceiling((expires-now)/86400.0);if(days<=30){string file=Path.Combine(root,".state","renewal-reminder.txt"),today=DateTime.Now.ToString("yyyy-MM-dd");if(!File.Exists(file)||File.ReadAllText(file)!=today){File.WriteAllText(file,today);MessageBox.Show("Your license expires in "+days+" day(s). Request a renewal code from Pijeme Franco Walawala on Facebook Messenger. You can enter it in Settings > Church account.","Media Studio renewal",MessageBoxButtons.OK,MessageBoxIcon.Information);}}}
            return true;
        }
        private static bool created;
    }
    internal sealed class StudioApplicationContext : ApplicationContext {
        private readonly string root;private readonly bool test;
        public StudioApplicationContext(string folder,bool smokeTest=false){root=folder;test=smokeTest;var splash=new SplashForm(root,test?0:30);if(test){splash.Opacity=0;splash.ShowInTaskbar=false;}MainForm=splash;splash.Shown+=(s,e)=>Start(splash);splash.Show();}
        private void Start(SplashForm splash){try{var studio=new StudioForm(root,test,false,splash,test);MainForm=studio;studio.Show();}catch(Exception error){if(test)File.WriteAllText(Path.Combine(root,".state","splash-smoke-error.txt"),error.ToString());else MessageBox.Show(error.Message,"Worship Media Studio could not start");splash.Close();ExitThread();}}
    }
    internal sealed partial class StudioForm : Form {
        private readonly string root;
        private readonly WebView2 browser=new WebView2();
        private readonly FrameMailbox mailbox;
        private CoreWebView2SharedBuffer shared,ledShared;
        private LedOutputWindow ledOutput;
        private readonly List<LedOutputWindow> ledWindows=new List<LedOutputWindow>();
        private string ledDevice;
        private LocalServer server;
        private NetworkConfig network;
        private Func<WifiShare.Catalogue> wifiNetworks=WifiShare.List;private Func<string,WifiShare.Details> wifiProfile=WifiShare.Read;
        private DeviceStore devices;
        private SongLibrary songLibrary;
        private string loadedSongAccount;
        private ChurchAccount churchAccount;
        private bool songSyncRunning;
        private ChurchAccount Account(){return churchAccount??(churchAccount=new ChurchAccount(Path.Combine(root,".state")));}
        private void PostAccount(string message=null){string name=Account().AccountName();Post(new{type="accountState",connected=name!=null,name=name??"",message=message??(name==null?"No church account connected.":"Connected as "+name+". Use Download online songs to update the offline library.")});}
        private SongLibrary Songs(){string account=Account().AccountName()==null?"":Account().AccountId();if(songLibrary!=null&&loadedSongAccount==account)return songLibrary;string state=Path.Combine(root,".state"),owner=Path.Combine(state,"workspace-owner.txt"),file=Path.Combine(state,"songs.db");if(account.Length>0){string key;using(var sha=System.Security.Cryptography.SHA256.Create())key=BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(account))).Replace("-","");string folder=Path.Combine(state,"accounts",key);Directory.CreateDirectory(folder);string destination=Path.Combine(folder,"songs.db");if(!File.Exists(owner)&&File.Exists(file)){if(!File.Exists(destination))new SongLibrary(file).Backup(destination);var migrated=new SongLibrary(destination);migrated.UseAccount(account);migrated.AdoptLegacySetlists();File.WriteAllText(owner,key);}file=destination;}else if(File.Exists(owner)){file=Path.Combine(state,"offline","songs.db");}songLibrary=new SongLibrary(file);songLibrary.UseAccount(account);loadedSongAccount=account;return songLibrary;}
        private void PostSongs(){Post(new{type="songLibrary",account=Songs().WorkAccount,songs=Songs().List("","",""),setlists=Songs().Setlists()});}
        private string networkError="Phone setup has not been configured. Run scripts\\Setup-Network.ps1.";
        private readonly Dictionary<int,int> shortcuts=new Dictionary<int,int>();
        private bool rendererReady,closing;
        private bool editingSettings;
        private readonly bool smoke;
        private readonly bool songScreenshot;
        private readonly bool isolatedRuntime;
        private readonly SplashForm splash;
        private readonly Timer startupTimeout=new Timer();
        private string libraryStartupError="";
        private int smokeFrames;
        private readonly Stopwatch smokeClock=new Stopwatch();
        private string shortcutStatus="";
        [DllImport("user32.dll",SetLastError=true)] private static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window,int id);
        public StudioForm(string folder,bool smokeTest=false,bool captureSong=false,SplashForm startupSplash=null,bool isolatedMailbox=false) {
            isolatedRuntime=isolatedMailbox;
            smoke=smokeTest;songScreenshot=captureSong;splash=startupSplash;if(smoke||songScreenshot||splash!=null){Opacity=0;if(smoke||songScreenshot)ShowInTaskbar=false;}
            FormClosing+=(s,e)=>{DisposeVoice();if(mediaImport!=null)mediaImport.Cancel();if(nativeSlideTimer!=null||nativeRetiring.Count>0)StopNativePowerPoint(true);if(sermonCancelFile!=null)File.WriteAllText(sermonCancelFile,"cancel");};root=folder;Text="Worship Media Studio";
            try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
            var workingArea=Screen.PrimaryScreen.WorkingArea;
            Width=Math.Min(1240,workingArea.Width);Height=Math.Min(860,workingArea.Height);
            MinimumSize=new Size(Math.Min(1000,workingArea.Width),Math.Min(640,workingArea.Height));
            StartPosition=FormStartPosition.CenterScreen;
            WindowState=FormWindowState.Maximized;
            devices=new DeviceStore(Path.Combine(root,".state","devices.json"),InitialCameraProfile());
            StartupStep(1,"User settings loaded");
            for(int slot=0;slot<=DeviceStore.Capacity;slot++)shortcuts[slot]=slot;
            BackColor=Color.FromArgb(13,17,24);browser.Dock=DockStyle.Fill;Controls.Add(browser);browser.Resize+=(s,e)=>LayoutFacebookBrowser();
            string installed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"IOWO Live Studio");
            string frame=!isolatedMailbox&&Directory.Exists(installed)?Path.Combine(installed,"program.frame"):Path.Combine(root,".state","program.frame");
            mailbox=new FrameMailbox(frame);
            StartupStep(2,"Video output prepared");
            PreparePhoneNetwork();
            StartupStep(3,"Local network checked");
            try{Songs();if(Account().AccountName()!=null)Songs().UseAccount(Account().AccountId());}catch(Exception error){libraryStartupError=error.Message;}
            StartupStep(4,String.IsNullOrEmpty(libraryStartupError)?"Song library prepared":"Song library needs attention");
            startupTimeout.Interval=30000;startupTimeout.Tick+=(s,e)=>{startupTimeout.Stop();FinishStartup();MessageBox.Show("The studio interface is taking longer than expected. Check WebView2 and reopen the application if it remains blank.","Worship Media Studio");};
            Load+=async (s,e)=>{if(splash!=null)startupTimeout.Start();splashLyricsSyncTask=RunSplashLyricsSyncAsync();await InitializeBrowser();};
        }
        private string InitialCameraProfile(){
            string state=Path.Combine(root,".state"),marker=Path.Combine(state,"camera-profile.txt");
            if(File.Exists(marker)){string saved=File.ReadAllText(marker).Trim();if(new[]{"lan","wifi","hotspot"}.Contains(saved))return saved;}
            string file=Path.Combine(state,"network.json");try{if(File.Exists(file)){var saved=Json.Decode(File.ReadAllText(file));string mode=LanConnection.Mode(Json.Text(saved,"Mode"));if(new[]{"lan","wifi","hotspot"}.Contains(mode))return mode;}}catch{}
            return "lan";
        }
        private void SelectCameraProfile(string mode){
            if(!new[]{"lan","wifi","hotspot"}.Contains(mode))throw new ArgumentException("Choose a valid camera connection type.");
            if(devices.Profile==mode)return;
            var next=new DeviceStore(Path.Combine(root,".state","devices.json"),mode);
            if(server!=null){server.Dispose();server=null;}
            devices=next;File.WriteAllText(Path.Combine(root,".state","camera-profile.txt"),mode);
            networkError="Prepare the selected connection to pair or reconnect its saved phones.";
            var saved=devices.Snapshot();Post(new{type="cameraProfileChanged",profileMode=mode,devices=devices.PublicDevices(),phoneTokens=devices.PhoneTokens,fadeDuration=saved.FadeDuration,shortcutsEnabled=saved.ShortcutsEnabled});
            ConfigureShortcuts(saved.ShortcutsEnabled&&!editingSettings);PostPhoneNetwork();
        }
        private void PreparePhoneNetwork(){
            if(server!=null&&network!=null&&LanConnection.HasNetwork(network.Address,network.Mode))return;
            if(server!=null){server.Dispose();server=null;}
            string config=Path.Combine(root,".state","network.json");network=null;
            if(!File.Exists(config)){networkError="Phone network setup has not been completed for this installed copy.";return;}
            try{
                network=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<NetworkConfig>(File.ReadAllText(config));
                if(network!=null&&LanConnection.Mode(network.Mode)!=devices.Profile)throw new IOException("Prepare the selected connection to use its saved camera memory.");
                if(network==null||!LanConnection.HasNetwork(network.Address,network.Mode))throw new IOException("The saved phone-network address is not active for this connection method. Open Camera settings > Phone connection and configure the current adapter.");
                server=new LocalServer(network,Path.Combine(root,"web"),Path.Combine(root,".state","root.cer"),devices);
                server.Log+=message=>AppLog.Write(Path.Combine(root,".state","network.log"),message);server.Start();networkError="";AttachAudioServer();
                Post(new{type="networkReady",network=new{Address=network.Address,Port=network.Port,CertificatePort=network.CertificatePort,Mode=LanConnection.Mode(network.Mode)},operatorToken=server.OperatorToken});
            }catch(Exception error){if(server!=null)server.Dispose();server=null;networkError=error.Message;}
        }
        private bool networkSetupRunning;
        private bool virtualCameraInstallRunning;
        private async Task InstallVirtualCamera(){
            if(virtualCameraInstallRunning)return;
            if(isolatedRuntime||smoke||songScreenshot){Post(new{type="virtualCameraInstallResult",ok=false,busy=false,message="Virtual camera installation is disabled in isolated test mode."});return;}
            if(WindowsBuild()<22000){Post(new{type="virtualCameraInstallResult",ok=false,busy=false,message="The current virtual camera requires Windows 11."});return;}
            string script=Path.Combine(root,"scripts","Install-Camera.ps1");
            if(!File.Exists(script)){Post(new{type="virtualCameraInstallResult",ok=false,busy=false,message="Camera installation script is missing. Reinstall the official Studio update."});return;}
            virtualCameraInstallRunning=true;
            Post(new{type="virtualCameraInstallResult",busy=true,message="Installing IOWO Virtual Camera. Approve the Windows administrator prompt."});
            try{
                var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe"),"-NoProfile -ExecutionPolicy Bypass -File \""+script+"\""){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
                var result=await Task.Run(()=>{using(var process=Process.Start(info)){var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();process.WaitForExit();Task.WaitAll(output,error);return Tuple.Create(process.ExitCode,output.Result,error.Result);}});
                if(result.Item1!=0)throw new IOException("Camera installation failed or administrator approval was cancelled. "+result.Item3.Trim()+" See .state\\install.log in the Studio installation folder.");
                Post(new{type="virtualCameraInstallResult",ok=true,busy=false,message="Camera component installed and media source checked. Close and reopen Studio in Full Media Studio mode, then reopen your broadcasting browser. No LAN connection is required."});
            }catch(Exception error){Post(new{type="virtualCameraInstallResult",ok=false,busy=false,message=error.Message});}
            finally{virtualCameraInstallRunning=false;}
        }
        private Action<string> copyPhoneDiagnostic=Clipboard.SetText;
        private void CopyPhoneDiagnostic(Dictionary<string,object> message){
            var report=message.ContainsKey("report")?message["report"] as Dictionary<string,object>:null;if(report==null)throw new ArgumentException("Run the connection check first.");
            var cameras=new List<object>();var raw=report.ContainsKey("cameras")?report["cameras"] as System.Collections.IList:null;
            if(raw!=null)foreach(var item in raw){var camera=item as Dictionary<string,object>;if(camera==null||cameras.Count>=9)continue;int slot;Int32.TryParse(Json.Text(camera,"camera"),out slot);if(slot<1||slot>9)continue;string status=Json.Text(camera,"state");if(!new[]{"waiting","new","connecting","connected","disconnected","failed","closed"}.Contains(status))status="unknown";cameras.Add(new{camera=slot,state=status,hotspotPhone=String.Equals(Json.Text(camera,"hotspotHost"),"true",StringComparison.OrdinalIgnoreCase)});}
            string selected=Json.Text(report,"selectedMode"),address=Json.Text(report,"selectedAddress");if(!LanConnection.HasNetwork(address,selected))address="Unavailable";
            string text=Json.Encode(new{schema=1,createdUtc=DateTime.UtcNow.ToString("o"),version=AppVersion.Current,selectedMode=new[]{"lan","wifi","hotspot"}.Contains(selected)?selected:"unknown",selectedAddress=address,configuredMode=network==null?"none":LanConnection.Mode(network.Mode),configuredAddress=network==null?"":network.Address,listenerReady=server!=null,interfaces=LanConnection.Interfaces(),phonePageChecks=server==null?0:server.ReachabilityChecks,secureChecks=server==null?0:server.ConnectionChecks,hotspotHostChecks=server==null?0:server.HotspotChecks,cameras=cameras});
            try{copyPhoneDiagnostic(text);Post(new{type="phoneDiagnosticsCopied",ok=true});}catch{Post(new{type="phoneDiagnosticsCopied",ok=false});}
        }
        private void PostPhoneNetwork(){bool matches=network!=null&&LanConnection.Mode(network.Mode)==devices.Profile;Post(new{type="phoneNetworkState",mode=devices.Profile,address=matches?network.Address:"",certificatePort=network==null?8080:network.CertificatePort,ready=matches&&server!=null&&LanConnection.HasNetwork(network.Address,network.Mode),busy=networkSetupRunning,error=networkError,interfaces=LanConnection.Interfaces(),checks=server==null?0:server.ConnectionChecks,pageChecks=server==null?0:server.ReachabilityChecks,hotspotHostChecks=server==null?0:server.HotspotChecks,gateway=matches?LanConnection.Gateway(network.Address):""});}
        private async Task ConfigurePhoneNetwork(Dictionary<string,object> message){
            if(networkSetupRunning)return;
            string mode=Json.Text(message,"mode"),address=Json.Text(message,"address");
            if(mode!="lan"&&mode!="wifi"&&mode!="hotspot")throw new ArgumentException("Choose LAN, All Wi-Fi or Phone hotspot.");
            if(!LanConnection.HasNetwork(address,mode))throw new IOException("Choose an active adapter for the selected connection method. Refresh networks after connecting Windows.");
            SelectCameraProfile(mode);
            networkSetupRunning=true;PostPhoneNetwork();Post(new{type="phoneNetworkProgress",message="Preparing the selected laptop connection and local access..."});
            try{
                var info=new ProcessStartInfo("powershell.exe","-NoProfile -ExecutionPolicy Bypass -File \""+Path.Combine(root,"scripts","Setup-PhoneNetwork.ps1")+"\" -Mode "+mode+" -Address "+address+((mode=="wifi"||mode=="hotspot")&&message.ContainsKey("allowPublicWifi")&&Convert.ToBoolean(message["allowPublicWifi"])?" -AllowPublicWifi":"")){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
                // Reconfiguration is explicit; release only this project's local listener.
                if(server!=null){server.Dispose();server=null;}
                var result=await Task.Run(()=>{using(var process=Process.Start(info)){var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();process.WaitForExit();Task.WaitAll(output,error);return Tuple.Create(process.ExitCode,output.Result,error.Result);}});
                PreparePhoneNetwork();
                if(result.Item1!=0)throw new IOException("Phone setup did not finish. "+result.Item3.Trim()+" Check Windows administrator approval and try again.");
                if(server==null)throw new IOException(networkError);
                Post(new{type="phoneNetworkProgress",ok=true,message="Phone connection ready. Use Pair phone or Reconnect phone in Camera settings."});
            }finally{networkSetupRunning=false;PostPhoneNetwork();}
        }
        private void StartupStep(int stage,string message){if(splash!=null&&!splash.IsDisposed)splash.Report(stage,message);}
        private bool onboardingPosted;
        private string OnboardingFile(string name){return Path.Combine(root,".state",name);}
        private string SupportDateFile(){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"IOWO Media Studio Support","last-shown.txt");}
        private bool SupportDue(){try{return !File.Exists(SupportDateFile())||File.ReadAllText(SupportDateFile()).Trim()!=DateTime.Now.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);}catch{return false;}}
        private void PostOnboarding(){if(smoke||songScreenshot||onboardingPosted)return;onboardingPosted=true;try{bool bible=File.Exists(Path.Combine(root,".state","bibles","bible.db"));string account=Account().AccountName();Post(new{type="onboardingState",firstRun=File.Exists(OnboardingFile("first-run.pending")),supportDue=Account().SupportEligible()&&SupportDue(),bibleInstalled=bible,connected=account!=null,account=account??"",networkReady=server!=null,windowsBuild=WindowsBuild()});}catch(Exception error){AppLog.Write(Path.Combine(root,".state","startup.log"),"Onboarding: "+error.Message);}}
        private void FinishStartup(){startupTimeout.Stop();if(splash!=null){if(!splash.IsDisposed)splash.Close();if(!smoke&&!songScreenshot){Opacity=1;Activate();}}}
        private async Task InitializeBrowser() {
            try {
                var options=new CoreWebView2EnvironmentOptions("--disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows");
                var environment=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,".state","webview-profile"),options);
                await browser.EnsureCoreWebView2Async(environment);
                StartupStep(5,"Desktop interface loaded");
                browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled=false;
                browser.CoreWebView2.Settings.AreDevToolsEnabled=false;
                browser.CoreWebView2.Settings.IsStatusBarEnabled=false;
                browser.CoreWebView2.Settings.IsWebMessageEnabled=true;
                string renderRoot=Path.Combine(root,".state","render"),webRoot=Path.Combine(root,"web");Directory.CreateDirectory(renderRoot);
                foreach(string asset in Directory.GetFiles(webRoot,"*",SearchOption.AllDirectories)){string relative=asset.Substring(webRoot.Length+1),target=Path.Combine(renderRoot,relative);Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(asset,target,true);}
                browser.CoreWebView2.SetVirtualHostNameToFolderMapping("studio.iowo.local",renderRoot,CoreWebView2HostResourceAccessKind.DenyCors);
                browser.CoreWebView2.NavigationStarting+=(s,e)=>{if(e.Uri!="https://studio.iowo.local/studio.html")e.Cancel=true;};
                browser.CoreWebView2.NewWindowRequested+=(s,e)=>e.Handled=true;
                browser.CoreWebView2.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
                browser.CoreWebView2.WebMessageReceived+=OnMessage;
                shared=environment.CreateSharedBuffer((ulong)FrameMailbox.Bytes);
                ledShared=environment.CreateSharedBuffer((ulong)LedOutputForm.MaximumBytes);
                browser.Source=new Uri("https://studio.iowo.local/studio.html");
            }catch(Exception error){FinishStartup();if(smoke){File.WriteAllText(Path.Combine(root,".state","splash-smoke-error.txt"),error.ToString());Close();}else MessageBox.Show("Desktop browser could not start: "+error.Message,"IOWO Media Studio");}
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
        [DllImport("user32.dll")] private static extern int GetDisplayConfigBufferSizes(uint flags,out uint pathCount,out uint modeCount);
        private static string DisplayTopology(){
            if(Screen.AllScreens.Length>1)return "extended";
            try{uint paths,modes;if(GetDisplayConfigBufferSizes(2,out paths,out modes)==0&&paths>1)return "clone";}catch{}
            return "single";
        }
        private void PostDisplays(){var list=new List<object>();foreach(var screen in Screen.AllScreens)if(!screen.Primary)list.Add(new{id=screen.DeviceName,name=screen.DeviceName+" · "+screen.Bounds.Width+" × "+screen.Bounds.Height});bool active=ledOutput!=null&&!ledOutput.IsDisposed;Post(new{type="ledDisplays",displays=list,topology=DisplayTopology(),interactive=!smoke&&!songScreenshot,active,selected=ledDevice??"",width=active?ledOutput.RenderWidth:FrameMailbox.Width,height=active?ledOutput.RenderHeight:FrameMailbox.Height,frameInterval=active?ledOutput.FrameInterval:67});}
        private async void OnMessage(object sender,CoreWebView2WebMessageReceivedEventArgs args) {
            if(args.Source!="https://studio.iowo.local/studio.html")return;
            try {
                var message=Json.Decode(args.WebMessageAsJson);string type=Json.Text(message,"type");
                if(type=="wifiNetworks"){string requestId=Json.Text(message,"requestId");var networks=await Task.Run(()=>wifiNetworks());Post(new{type="wifiNetworks",requestId,catalogue=networks});return;}
                if(type=="wifiProfile"){string requestId=Json.Text(message,"requestId");try{string id=Json.Text(message,"id");var wifi=await Task.Run(()=>wifiProfile(id));Post(new{type="wifiProfile",requestId,details=wifi});}catch(Exception){Post(new{type="wifiError",requestId,message="Windows could not provide this network's details. Enter its Wi-Fi name and password manually."});}return;}
                if(await HandleUpdateMessage(message))return;
                if(HandleBibleMessage(message))return;
                if(await HandleVoiceMessage(message))return;
                if(await HandleSermonMessage(message))return;if(await HandleFacebookMessage(message))return;if(await HandleAudioMessage(message))return;
                if(await HandleSuiteMessage(message))return;
                if(songSyncRunning&&type.StartsWith("account",StringComparison.Ordinal)){Post(new{type="accountBusy",message="Song download is running…"});return;}
                if(type=="ready") {
                    rendererReady=true;
                    browser.CoreWebView2.PostSharedBufferToScript(shared,CoreWebView2SharedBufferAccess.ReadWrite,"{}");
                    browser.CoreWebView2.PostSharedBufferToScript(ledShared,CoreWebView2SharedBufferAccess.ReadWrite,"{\"output\":\"led\",\"maxWidth\":3840,\"maxHeight\":2160}");
                    Post(new{type="config",profileMode=devices.Profile,error=networkError,network=network==null?null:new {Address=network.Address,Port=network.Port,CertificatePort=network.CertificatePort,Mode=LanConnection.Mode(network.Mode)},operatorToken=server==null?"":server.OperatorToken,
                        phoneTokens=devices.PhoneTokens,devices=devices.PublicDevices(),fadeDuration=devices.Snapshot().FadeDuration,shortcutsEnabled=devices.Snapshot().ShortcutsEnabled,windowsBuild=WindowsBuild(),installed=WindowsBuild()>=22000&&mailbox.Path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),StringComparison.OrdinalIgnoreCase)});
                    ConfigureShortcuts(devices.Snapshot().ShortcutsEnabled);
                    PostDisplays();
                    BeginAutomaticUpdates();
                    startupTimeout.Stop();
                    if(splashLyricsSyncTask!=null&&!splashLyricsSyncTask.IsCompleted){
                        try{await splashLyricsSyncTask;}catch{}
                    }
                    StartupStep(6,String.IsNullOrEmpty(splashSyncSummary)?"Studio ready":splashSyncSummary);
                    Action enterStudio=()=>{if(closing)return;FinishStartup();if(!String.IsNullOrEmpty(libraryStartupError))Post(new{type="error",message="Song library could not be opened: "+libraryStartupError});if(songScreenshot)CaptureSongScreenshot();else PostOnboarding();};
                    if(splash!=null&&!splash.IsDisposed&&!smoke&&!songScreenshot)splash.ContinueWhenReady(enterStudio);else enterStudio();
                }else if(type=="frame") {
                    mailbox.Publish(shared.Buffer);
                    Post(new{type="frameAck"});
                    if(smoke){
                        if(smokeFrames++==0)smokeClock.Start();
                        if(smokeFrames==61){
                            var report=new{ok=true,frames=smokeFrames,programFps=60.0/smokeClock.Elapsed.TotalSeconds,shortcuts=shortcutStatus,mailbox=mailbox.Path,ethernetConnected=LanConnection.HasEthernet()};
                            File.WriteAllText(Path.Combine(root,".state","app-smoke.json"),Json.Encode(report));Close();
                        }
                    }
                }else if(type=="ledFrame"){
                    int width=Convert.ToInt32(message["width"]),height=Convert.ToInt32(message["height"]),generation=Convert.ToInt32(message["generation"]);
                    Action acknowledge=()=>{if(!closing&&IsHandleCreated)try{BeginInvoke((Action)(()=>Post(new{type="ledFrameAck",generation})));}catch(InvalidOperationException){}};
                    if(width<1||height<1||width>LedOutputForm.MaximumWidth||height>LedOutputForm.MaximumHeight){acknowledge();throw new ArgumentException("Invalid Second Screen frame dimensions.");}
                    if(ledOutput!=null&&!ledOutput.IsDisposed)ledOutput.SubmitFrame(ledShared.Buffer,width,height,acknowledge);else acknowledge();
                }else if(type=="ledRefresh"){
                    PostDisplays();
                }else if(type=="ledExtendDisplays"){
                    string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"DisplaySwitch.exe");
                    if(!File.Exists(exe))throw new IOException("Windows DisplaySwitch.exe was not found.");
                    Process.Start(new ProcessStartInfo(exe,"/extend"){UseShellExecute=false,CreateNoWindow=true});
                    Task.Run(async()=>{await Task.Delay(2000).ConfigureAwait(false);if(!closing&&IsHandleCreated)try{BeginInvoke((Action)PostDisplays);}catch(InvalidOperationException){}});
                }else if(type=="ledOpenDisplaySettings"){
                    Process.Start(new ProcessStartInfo("ms-settings:display"){UseShellExecute=true});
                }else if(type=="ledStop"){
                    if(ledOutput!=null)ledOutput.Close();
                }else if(type=="ledStart"){
                    string id=Json.Text(message,"display");Screen target=null;foreach(var screen in Screen.AllScreens)if(!screen.Primary&&screen.DeviceName==id)target=screen;
                    if(target==null)throw new InvalidOperationException("Connect an extended display and select it for the Second Screen.");
                    if(ledOutput!=null)ledOutput.Close();ledDevice=id;LedOutputWindow output=null;output=new LedOutputWindow(target.Bounds,()=>{if(!closing&&IsHandleCreated)try{BeginInvoke((Action)(()=>{if(ledOutput==output){ledOutput=null;ledDevice=null;PostDisplays();}}));}catch(InvalidOperationException){}},root,error=>{if(!closing&&IsHandleCreated)try{BeginInvoke((Action)(()=>{Post(new{type="error",message="Second Screen output stopped: "+error});if(output!=null)output.Close();}));}catch(InvalidOperationException){}});ledOutput=output;ledWindows.Add(output);PostDisplays();
                }else if(type=="songList"){
                    PostSongs();
                }else if(type=="backgroundList"){
                    Post(new{type="backgrounds",items=Songs().ColorBackgrounds()});
                }else if(type=="onboardingFinish"){
                    if(File.Exists(OnboardingFile("first-run.pending")))File.Delete(OnboardingFile("first-run.pending"));
                    Post(new{type="onboardingFinished"});
                }else if(type=="supportShown"){
                    try{string path=SupportDateFile();Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,DateTime.Now.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));}catch(Exception error){AppLog.Write(Path.Combine(root,".state","startup.log"),"Support reminder: "+error.Message);}
                }else if(type=="supportCopy"){
                    try{Clipboard.SetText("09171655575");Post(new{type="supportCopyResult",ok=true});}catch{Post(new{type="supportCopyResult",ok=false});}
                }else if(type=="accountRenew"){if(songSyncRunning)throw new InvalidOperationException("Wait for synchronization to finish.");using(var dialog=new StudioActivationDialog(Account(),"Enter your renewal code. Your workspace is retained.",true)){if(dialog.ShowDialog(this)==DialogResult.OK){MessageBox.Show("License updated. Reopen Studio to use the renewed account.","IOWO Media Studio");Close();}}}
                else if(type=="accountInfo"){
                    PostAccount();
                }else if(type=="accountConnect"){
                    if(Account().AccountName()!=null){PostAccount("An account is already connected. Disconnect it before connecting another.");return;}
                    using(var dialog=new AccountCredentialsDialog()){
                        if(dialog.ShowDialog(this)!=DialogResult.OK){PostAccount("Account connection cancelled.");return;}
                        string username=dialog.Username,password=dialog.Password;dialog.ClearPassword();Post(new{type="accountBusy",message="Connecting account…"});
                        try{await Task.Run(()=>Account().Activate(username,password,Environment.MachineName));Songs().UseAccount(Account().AccountId());PostSongs();PostAccount("Church account connected. Download songs and sync setlists for offline use.");}
                        catch(Exception){PostAccount("Could not connect. Check your credentials, internet connection and server availability.");}
                        finally{password=null;}
                    }
                }else if(type=="accountCheck"){
                    Post(new{type="accountBusy",message="Checking account…"});try{string name=await Task.Run(()=>Account().Check());PostAccount("Account verified: "+name+". Use Download online songs to update the offline library.");}catch(Exception){PostAccount("Could not verify the account. Check your internet connection or reconnect if the account was revoked.");}
                }else if(type=="accountCatalog"){
                    Post(new{type="accountBusy",message="Checking online songs…"});try{string summary=await Task.Run(()=>Account().OnlineSongCounts());PostAccount(summary);}catch(Exception){PostAccount("Could not check online songs. Check the internet, account access, and whether sharing is enabled.");}
                }else if(type=="accountSync"){
                    songSyncRunning=true;Post(new{type="accountBusy",message="Checking online catalog…"});try{var library=Songs();string accountId=Account().AccountId();var known=library.CloudRevisions(accountId);var snapshot=await Task.Run(()=>Account().DownloadSongs(known,(done,total)=>{if(!closing)BeginInvoke((Action)(()=>Post(new{type="accountBusy",message="Downloading songs: "+done+" / "+total})));}));if(Account().AccountId()!=snapshot.AccountId)throw new InvalidOperationException("Account changed.");string summary=await Task.Run(()=>library.ApplyCloud(snapshot,true));PostSongs();PostAccount(summary);Post(new{type="accountDownloadResult",ok=true,message=summary});}catch(Exception){const string failure="Song download did not complete. Your current library was retained. Check the connection and retry.";PostAccount(failure);Post(new{type="accountDownloadResult",ok=false,message=failure});}finally{songSyncRunning=false;}
                }else if(type=="accountDisconnect"){
                    Post(new{type="accountBusy",message="Disconnecting account…"});try{await Task.Run(()=>Account().Disconnect());Songs().UseAccount("");PostSongs();PostAccount("Account disconnected. Its private workspace remains saved for the next login.");if(!smoke){MessageBox.Show("Studio must be activated again before use.","IOWO Media Studio");Close();}}catch(Exception){PostAccount("Could not disconnect online. The saved account remains on this computer.");}
                }else if(type=="backgroundSave"){
                    Songs().SaveColorBackground(Json.Text(message,"id"),Json.Text(message,"name"),Json.Text(message,"color"));Post(new{type="backgrounds",items=Songs().ColorBackgrounds()});
                }else if(type=="backgroundDelete"){
                    Songs().DeleteColorBackground(Json.Text(message,"id"));Post(new{type="backgrounds",items=Songs().ColorBackgrounds()});
                }else if(type=="songGet"){
                    Post(new{type="songDetails",song=Songs().Get(Json.Text(message,"id"))});
                }else if(type=="songSave"){
                    Songs().SaveSong(message["song"]);PostSongs();Post(new{type="songSaved",id=Json.Text((Dictionary<string,object>)message["song"],"songId")});
                }else if(type=="songDelete"){
                    string id=Json.Text(message,"id");Songs().DeleteSong(id);Post(new{type="songDeleted",id=id});PostSongs();
                }else if(type=="songSetlistSave"){
                    var raw=message["items"] as System.Collections.IList;if(raw==null)throw new ArgumentException("Setlist items must be a list.");var items=new string[raw.Count];for(int i=0;i<raw.Count;i++)items[i]=Convert.ToString(raw[i]);Songs().SaveSetlist(Json.Text(message,"id"),Json.Text(message,"name"),items);PostSongs();Post(new{type="songImportResult",message="Setlist saved."});
                }else if(type=="songSetlistDelete"){
                    Songs().DeleteSetlist(Json.Text(message,"id"));PostSongs();Post(new{type="songImportResult",message="Setlist deleted."});
                }else if(type=="songImport"){
                    string language=Json.Text(message,"language");
                    using(var picker=new OpenFileDialog{Title="Choose Master Lyrics JSON",Filter="JSON files (*.json)|*.json",CheckFileExists=true,Multiselect=false}){
                        if(picker.ShowDialog(this)!=DialogResult.OK){Post(new{type="songImportResult",message="Import cancelled."});return;}
                        string file=picker.FileName;Post(new{type="songImportResult",message="Importing songs…"});
                        var library=Songs();int count=await Task.Run(()=>library.Import(file,language));
                        Post(new{type="songImportResult",message="Imported "+count+" songs."});PostSongs();
                    }
                }else if(type=="networkSetup"){
                    await ConfigurePhoneNetwork(message);
                }else if(type=="cameraProfileSelect"){
                    if(networkSetupRunning)throw new IOException("Wait for connection setup to finish before switching camera memory.");SelectCameraProfile(Json.Text(message,"mode"));
                }else if(type=="phoneNetworkInspect"){
                    if(!networkSetupRunning)PreparePhoneNetwork();PostPhoneNetwork();
                }else if(type=="virtualCameraInstall"){
                    await InstallVirtualCamera();
                }else if(type=="phoneDiagnosticsCopy"){
                    CopyPhoneDiagnostic(message);
                }else if(type=="phoneRouterOpen"){
                    string address=Json.Text(message,"address"),mode=Json.Text(message,"mode");if(!LanConnection.HasNetwork(address,mode))throw new IOException("Choose an active laptop network first.");string gateway=LanConnection.Gateway(address);if(String.IsNullOrEmpty(gateway))throw new IOException("This network has no router address.");Process.Start(new ProcessStartInfo("https://"+gateway){UseShellExecute=true});
                }else if(type=="pairPhone"){
                    int slot=Convert.ToInt32(message["slot"]);if(slot<1||slot>DeviceStore.Capacity)return;
                    PreparePhoneNetwork();
                    if(network==null || server==null || !LanConnection.HasNetwork(network.Address,network.Mode)){Post(new{type="pairingBlocked",lanMissing=false,slot=slot,newPhone=message.ContainsKey("newPhone")&&Convert.ToBoolean(message["newPhone"]),message=networkError});PostPhoneNetwork();}
                    else {CameraDevice device=null;foreach(var item in devices.Snapshot().Devices)if(item.Slot==slot)device=item;
                        bool reconnect=device!=null&&device.Paired&&!(message.ContainsKey("newPhone")&&Convert.ToBoolean(message["newPhone"]));
                        Post(new{type="pairingReady",title=reconnect?"Reconnect "+device.Name:"Connect a new phone",reconnect=reconnect,slot=slot,url=network.PhoneUrl(reconnect?device:null),certificateUrl="http://"+network.Address+":"+network.CertificatePort+"/"});
                    }
                }else if(type=="camera") {
                    string command=Json.Text(message,"command");if(command!="start" && command!="stop" && command!="probe")return;
                    try{var result=await RunCamera(command);Post(new{type="cameraResult",command=command,ok=result.Item1==0,message=result.Item2});}catch(Exception error){Post(new{type="cameraResult",command=command,ok=false,message=error.Message});}
                }else if(type=="saveDevices"){
                    var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();
                    var changes=serializer.Deserialize<CameraDevice[]>(serializer.Serialize(message["devices"]));
                    int fade=Convert.ToInt32(message["fadeDuration"]);bool enabled=Convert.ToBoolean(message["shortcutsEnabled"]);
                    devices.Update(changes,fade,enabled);ConfigureShortcuts(enabled&&!editingSettings);PostDevices();if(server!=null)server.RefreshDevices();
                    Post(new{type="settingsSaved",message="Camera settings saved."});
                }else if(type=="saveCapture"){
                    string id=Json.Text(message,"deviceId");devices.UpdateCapture(id,Convert.ToInt32(message["resolution"]),Convert.ToInt32(message["bitrate"]),Json.Text(message,"facingMode"),message.ContainsKey("frameRate")?Convert.ToInt32(message["frameRate"]):30);
                    PostDevices();if(server!=null)server.RefreshDevices();var device=devices.FindId(id);
                    Post(new{type="captureSaved",deviceId=id,resolution=device.Resolution,bitrate=device.Bitrate,frameRate=device.FrameRate,facingMode=device.FacingMode,message="Camera settings saved for "+device.Name+"."});
                }else if(type=="importPhone"){
                    if(network==null)throw new Exception("Configure the phone network first.");
                    devices.ImportLegacy(Convert.ToInt32(message["slot"]),Json.Text(message,"link"),network.Address);PostDevices();if(server!=null)server.RefreshDevices();
                    Post(new{type="settingsSaved",message="Old phone link remembered. Its page can now reconnect."});
                }else if(type=="resetPairing"){
                    string id=devices.ResetPairing(Json.Text(message,"deviceId"));if(server!=null)server.DisconnectDevice(id);PostDevices();if(server!=null)server.RefreshDevices();
                }else if(type=="editingSettings"){
                    editingSettings=Convert.ToBoolean(message["open"]);LayoutFacebookBrowser();ConfigureShortcuts(!editingSettings&&!facebookBrowserFocused&&devices.Snapshot().ShortcutsEnabled);
                }
            }catch(Exception error){string failedType="";try{failedType=Json.Text(Json.Decode(args.WebMessageAsJson),"type");}catch{}if(failedType.StartsWith("song",StringComparison.Ordinal))Post(new{type="songImportResult",message="Song library: "+error.Message});else Post(new{type="error",message=error.Message});}
        }
        private async void CaptureSongScreenshot(){
            try{await Task.Delay(600);await browser.CoreWebView2.ExecuteScriptAsync("document.getElementById('songMode').click()");await Task.Delay(700);
                using(var file=File.Create(Path.Combine(root,".state","song-app-screenshot.png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
                await browser.CoreWebView2.ExecuteScriptAsync("document.querySelector('#songList .song-item')?.click()");await Task.Delay(500);
                using(var file=File.Create(Path.Combine(root,".state","song-preview-screenshot.png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
            }catch(Exception error){AppLog.Write(Path.Combine(root,".state","startup.log"),"Song screenshot: "+error.Message);}
            finally{Close();}
        }
        private Task<Tuple<int,string>> RunCamera(string command){return Task.Run(()=>{
            if(WindowsBuild()>0&&WindowsBuild()<22000)return Tuple.Create(1,"IOWO virtual webcam requires Windows 11. Other Studio features remain available on Windows 10.");
            string installed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"IOWO Live Studio","IOWOCamera.exe");
            string helper=File.Exists(installed)?installed:Path.Combine(root,"build","IOWOCamera.exe");
            var info=new ProcessStartInfo(helper,command){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            using(var process=Process.Start(info)){var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();if(!process.WaitForExit(15000)){try{process.Kill();process.WaitForExit(2000);}catch{}return Tuple.Create(1,"Virtual camera helper timed out. Retry the operation.");}process.WaitForExit();return Tuple.Create(process.ExitCode,stdout.GetAwaiter().GetResult()+stderr.GetAwaiter().GetResult());}
        });}
        protected override void WndProc(ref Message message) {
            if(message.Msg==0x0312 && rendererReady){int camera=message.WParam.ToInt32()-100;if(camera>=0 && camera<=DeviceStore.Capacity)Post(new{type="switch",camera=camera});}
            if(message.Msg==0x007e&&rendererReady)BeginInvoke((Action)(()=>{Screen target=null;foreach(var screen in Screen.AllScreens)if(!screen.Primary&&screen.DeviceName==ledDevice)target=screen;if(ledOutput!=null){if(target==null)ledOutput.Close();else ledOutput.ConfigureBounds(target.Bounds);}PostDisplays();}));
            base.WndProc(ref message);
        }
        protected override void OnFormClosed(FormClosedEventArgs args) {
            closing=true;StopAppUpdates();CloseFacebookBrowser();startupTimeout.Dispose();if(splash!=null&&!splash.IsDisposed)splash.Close();for(int i=0;i<=DeviceStore.Capacity;i++)UnregisterHotKey(Handle,100+i);
            if(ledOutput!=null&&!ledWindows.Contains(ledOutput))ledWindows.Add(ledOutput);bool ledStopped=true;foreach(var output in ledWindows)ledStopped=output.CloseAndWait()&&ledStopped;if(server!=null)server.Dispose();browser.Dispose();foreach(var nativeBuffer in nativeBuffers)nativeBuffer.Dispose();if(shared!=null)shared.Dispose();if(ledShared!=null&&ledStopped)ledShared.Dispose();mailbox.Dispose();base.OnFormClosed(args);
        }
    }
    internal sealed class StudioActivationDialog : Form {
        private readonly ChurchAccount account;private readonly RadioButton iowoMethod=new RadioButton(),externalMethod=new RadioButton();private readonly TextBox username=new TextBox(),secret=new TextBox();private readonly Label userLabel=new Label(),secretLabel=new Label(),status=new Label();private readonly Button activate=new Button(),cancel=new Button();private bool busy;private readonly bool renewOnly;
        public StudioActivationDialog(ChurchAccount account,string reason,bool renewOnly=false){
            this.account=account;this.renewOnly=renewOnly;Text="Worship Media Studio — Activation";Font=new Font("Segoe UI",9.5f);StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;ClientSize=new Size(570,425);
            var title=new Label{Text="Activate Worship Media Studio",Font=new Font("Segoe UI",18,FontStyle.Bold),Left=20,Top=16,Width=530,Height=38};
            var note=new Label{Text=reason,Left=20,Top=58,Width=530,Height=44};
            var box=new GroupBox{Text="Choose activation method",Left=20,Top=106,Width=530,Height=80};
            iowoMethod.Text="IOWO church account (two computers)";iowoMethod.SetBounds(16,24,498,24);
            externalMethod.Text="External church activation / renewal code";externalMethod.SetBounds(16,50,498,24);
            externalMethod.Checked=renewOnly;iowoMethod.Checked=!renewOnly;iowoMethod.Enabled=!renewOnly;
            box.Controls.AddRange(new Control[]{iowoMethod,externalMethod});
            userLabel.SetBounds(20,203,135,25);username.SetBounds(160,200,390,26);username.MaxLength=200;
            secretLabel.SetBounds(20,240,135,25);secret.SetBounds(160,237,390,26);secret.MaxLength=500;
            var contact=new Label{Text="Need an activation code? Contact Pijeme Franco Walawala on Facebook Messenger. Internet is required for activation only; valid external licenses work offline until expiry.",Left=20,Top=278,Width=530,Height=54};
            status.SetBounds(20,334,530,40);status.ForeColor=Color.DarkRed;
            activate.Text="Activate";activate.SetBounds(360,382,90,30);cancel.Text="Exit";cancel.SetBounds(460,382,90,30);cancel.DialogResult=DialogResult.Cancel;
            iowoMethod.CheckedChanged+=(s,e)=>{if(iowoMethod.Checked)RefreshMethod();};
            externalMethod.CheckedChanged+=(s,e)=>{if(externalMethod.Checked)RefreshMethod();};
            activate.Click+=async(s,e)=>await ActivateAccount();FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
            Controls.AddRange(new Control[]{title,note,box,userLabel,username,secretLabel,secret,contact,status,activate,cancel});AcceptButton=activate;CancelButton=cancel;RefreshMethod();
        }
        private void RefreshMethod(){
            bool external=externalMethod.Checked;
            userLabel.Visible=!external;username.Visible=!external;username.Enabled=!external;
            userLabel.Text="Username";
            secretLabel.Text=external?"Activation code":"Password";
            secretLabel.Top=external?203:240;secret.Top=external?200:237;
            secret.UseSystemPasswordChar=!external;secret.Clear();
            status.Text="";
        }
        private async Task ActivateAccount(){if(busy)return;string user=username.Text,value=secret.Text;bool external=externalMethod.Checked;if(String.IsNullOrWhiteSpace(value)||(!external&&String.IsNullOrWhiteSpace(user))){status.Text=external?"Enter your activation code.":"Enter your username and password.";return;}busy=true;activate.Enabled=cancel.Enabled=iowoMethod.Enabled=externalMethod.Enabled=false;status.ForeColor=Color.DarkSlateGray;status.Text="Connecting securely to activation server…";
            try{await Task.Run(()=>{if(external)account.ActivateCode(value,Environment.MachineName);else account.Activate(user,value,Environment.MachineName,true);});string reason;long expires;if(!account.LocalAccess(out reason,out expires))throw new InvalidOperationException(reason);secret.Clear();busy=false;DialogResult=DialogResult.OK;Close();}
            catch(Exception error){status.ForeColor=Color.DarkRed;status.Text=error is System.Net.WebException?"Could not activate. Check internet, credentials, device limit or code validity. Contact the developer if needed.":error.Message;busy=false;activate.Enabled=cancel.Enabled=externalMethod.Enabled=true;iowoMethod.Enabled=!renewOnly;}
            finally{value=null;}
        }
    }
    internal sealed class AccountCredentialsDialog : Form {
        private readonly TextBox username=new TextBox(),password=new TextBox();
        public string Username{get{return username.Text;}} public string Password{get{return password.Text;}}
        public void ClearPassword(){password.Clear();}
        public AccountCredentialsDialog(){Text="Connect church account";StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;MinimizeBox=false;MaximizeBox=false;ClientSize=new Size(380,170);ShowInTaskbar=false;
            var userLabel=new Label{Text="Username",Left=16,Top=20,Width=135};username.SetBounds(155,17,205,25);username.MaxLength=200;
            var passLabel=new Label{Text="Password",Left=16,Top=58,Width=135};password.SetBounds(155,55,205,25);password.MaxLength=500;password.UseSystemPasswordChar=true;
            var showPassword=new CheckBox{Text="Show password",Left=155,Top=84,Width=150,AutoSize=true};showPassword.CheckedChanged+=(s,e)=>password.UseSystemPasswordChar=!showPassword.Checked;
            var connect=new Button{Text="Connect",DialogResult=DialogResult.OK,Left=195,Top=112,Width=80};var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Left=280,Top=112,Width=80};Controls.AddRange(new Control[]{userLabel,username,passLabel,password,showPassword,connect,cancel});AcceptButton=connect;CancelButton=cancel;
        }
        protected override void Dispose(bool disposing){if(disposing)password.Clear();base.Dispose(disposing);}
    }
    // GDI/DWM presentation on a second GPU must never run on the studio UI thread.
    internal sealed class LedOutputWindow {
        private readonly System.Threading.Thread thread;private AcceleratedLedForm form;private volatile bool disposed;private Exception startupError;
        public long PresentedFrames{get{return form==null?0:form.PresentedFrames;}}public string LastFrameError{get;private set;}
        public bool IsDisposed{get{return disposed;}}public int RenderWidth{get;private set;}public int RenderHeight{get;private set;}public int FrameInterval{get{return RenderWidth*RenderHeight>1920*1080?67:33;}}
        public LedOutputWindow(Rectangle bounds,Action closed,string root,Action<string> failed=null){var size=LedOutputForm.ResolutionFor(bounds);RenderWidth=size.Width;RenderHeight=size.Height;var ready=new System.Threading.ManualResetEventSlim();
            thread=new System.Threading.Thread(()=>{try{using(var output=new AcceleratedLedForm(bounds,root)){form=output;output.OutputError+=message=>{LastFrameError=message;if(failed!=null)failed(message);};output.Shown+=(s,e)=>ready.Set();output.FormClosed+=(s,e)=>{disposed=true;if(closed!=null)closed();};Application.Run(output);}}catch(Exception error){startupError=error;if(failed!=null)failed(error.Message);}finally{disposed=true;ready.Set();}});thread.IsBackground=true;thread.Name="IOWO HDMI presentation";thread.SetApartmentState(System.Threading.ApartmentState.STA);thread.Start();if(!ready.Wait(5000))throw new InvalidOperationException("The HDMI display did not start in time.");if(startupError!=null)throw new InvalidOperationException("The HDMI display could not start.",startupError);
        }
        public void ConfigureBounds(Rectangle bounds){var size=LedOutputForm.ResolutionFor(bounds);RenderWidth=size.Width;RenderHeight=size.Height;Dispatch(()=>form.ConfigureBounds(bounds),null);}
        public void SubmitFrame(IntPtr source,int width,int height,Action acknowledged){Dispatch(()=>{try{form.SubmitFrame(source,width,height);LastFrameError=form.LastFrameError;}catch(Exception error){LastFrameError=error.Message;}finally{acknowledged();}},acknowledged);}
        private void Dispatch(Action action,Action unavailable){if(disposed||form==null){if(unavailable!=null)unavailable();return;}try{form.BeginInvoke(action);}catch(InvalidOperationException){if(unavailable!=null)unavailable();}}
        public void Close(){Dispatch(()=>form.Close(),null);}
        public bool CloseAndWait(){Close();return thread.Join(5000);}
    }
    internal sealed class AcceleratedLedForm:Form {
        private readonly WebView2 browser=new WebView2();private readonly string root;private CoreWebView2SharedBuffer buffer;private bool ready,busy,closing;private int sequence;private long presented;
        public long PresentedFrames{get{return System.Threading.Interlocked.Read(ref presented);}}public string LastFrameError{get;private set;}
        public event Action<string> OutputError;
        [DllImport("kernel32.dll",EntryPoint="RtlMoveMemory")]private static extern void CopyMemory(IntPtr destination,IntPtr source,UIntPtr length);
        public AcceleratedLedForm(Rectangle bounds,string folder){root=folder;Text="IOWO Second Screen output";FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;BackColor=Color.Black;AutoScaleMode=AutoScaleMode.None;ConfigureBounds(bounds);browser.Dock=DockStyle.Fill;Controls.Add(browser);Load+=async(s,e)=>await Initialize();}
        public void ConfigureBounds(Rectangle bounds){Bounds=bounds;}
        private async Task Initialize(){try{var options=new CoreWebView2EnvironmentOptions("--disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows");var environment=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,".state","led-webview-profile"),options);if(closing)return;await browser.EnsureCoreWebView2Async(environment);if(closing)return;buffer=environment.CreateSharedBuffer((ulong)LedOutputForm.MaximumBytes);var view=browser.CoreWebView2;view.SetVirtualHostNameToFolderMapping("led.iowo.local",Path.Combine(root,".state","render"),CoreWebView2HostResourceAccessKind.DenyCors);view.Settings.AreDefaultContextMenusEnabled=false;view.Settings.AreDevToolsEnabled=false;view.Settings.IsStatusBarEnabled=false;view.NewWindowRequested+=(s,e)=>e.Handled=true;view.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;view.NavigationStarting+=(s,e)=>{if(e.Uri!="https://led.iowo.local/led-output.html")e.Cancel=true;};view.WebMessageReceived+=(s,e)=>{if(e.Source!="https://led.iowo.local/led-output.html")return;var m=Json.Decode(e.WebMessageAsJson);string type=Json.Text(m,"type");if(type=="ready")view.PostSharedBufferToScript(buffer,CoreWebView2SharedBufferAccess.ReadOnly,"{}");else if(type=="bufferReady")ready=true;else if(type=="painted"&&Convert.ToInt32(m["sequence"])==sequence){busy=false;LastFrameError=Json.Text(m,"error");if(String.IsNullOrEmpty(LastFrameError))System.Threading.Interlocked.Increment(ref presented);else if(OutputError!=null)OutputError(LastFrameError);}else if(type=="close")Close();};browser.Source=new Uri("https://led.iowo.local/led-output.html");}catch(Exception error){LastFrameError=error.Message;if(!closing&&OutputError!=null)OutputError(LastFrameError);}}
        public bool SubmitFrame(IntPtr source,int width,int height){if(!ready||busy||closing)return false;if(width<1||height<1||width>LedOutputForm.MaximumWidth||height>LedOutputForm.MaximumHeight)throw new ArgumentException("Invalid Second Screen dimensions.");CopyMemory(buffer.Buffer,source,new UIntPtr((uint)checked(width*height*4)));busy=true;browser.CoreWebView2.PostWebMessageAsJson(Json.Encode(new{type="frame",width,height,sequence=++sequence}));return true;}
        protected override void Dispose(bool disposing){if(disposing){closing=true;ready=false;browser.Dispose();if(buffer!=null)buffer.Dispose();}base.Dispose(disposing);}
    }
    internal sealed class LedOutputForm : Form {
        public const int MaximumWidth=3840,MaximumHeight=2160,MaximumBytes=MaximumWidth*MaximumHeight*4;
        private Bitmap frame=new Bitmap(FrameMailbox.Width,FrameMailbox.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        private byte[] bytes=new byte[FrameMailbox.Bytes];
        private readonly object frameGate=new object();private Bitmap backFrame;private byte[] pendingPixels;private int workPending;private volatile bool shuttingDown;
        private long presentedFrames;public long PresentedFrames{get{return System.Threading.Interlocked.Read(ref presentedFrames);}}
        public bool FramePending{get{return System.Threading.Interlocked.CompareExchange(ref workPending,0,0)!=0;}}public string LastFrameError{get;private set;}
        public int RenderWidth{get;private set;}public int RenderHeight{get;private set;}public int FrameInterval{get{return RenderWidth*RenderHeight>1920*1080?67:33;}}
        public static Size ResolutionFor(Rectangle bounds){int units=Math.Max(1,Math.Min(240,Math.Min(bounds.Width/16,bounds.Height/9)));return new Size(units*16,units*9);}
        public void ConfigureBounds(Rectangle bounds){var size=ResolutionFor(bounds);RenderWidth=size.Width;RenderHeight=size.Height;Bounds=bounds;}
        public LedOutputForm(Rectangle bounds){Text="IOWO Second Screen output";FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;ConfigureBounds(bounds);BackColor=Color.Black;DoubleBuffered=true;KeyPreview=true;KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();};}
        public void UpdateFrame(IntPtr source,int width=FrameMailbox.Width,int height=FrameMailbox.Height){
            if(width<1||height<1||width>MaximumWidth||height>MaximumHeight)throw new ArgumentException("Invalid TV frame size.");
            if(frame.Width!=width||frame.Height!=height){frame.Dispose();frame=new Bitmap(width,height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);bytes=new byte[checked(width*height*4)];}
            Marshal.Copy(source,bytes,0,bytes.Length);for(int i=0;i<bytes.Length;i+=4){byte red=bytes[i];bytes[i]=bytes[i+2];bytes[i+2]=red;bytes[i+3]=255;}
            var data=frame.LockBits(new Rectangle(0,0,frame.Width,frame.Height),System.Drawing.Imaging.ImageLockMode.WriteOnly,frame.PixelFormat);try{Marshal.Copy(bytes,0,data.Scan0,bytes.Length);}finally{frame.UnlockBits(data);}Invalidate();
        }
        public bool SubmitFrame(IntPtr source,int width,int height){
            if(width<1||height<1||width>MaximumWidth||height>MaximumHeight)throw new ArgumentException("Invalid TV frame size.");
            if(shuttingDown||System.Threading.Interlocked.CompareExchange(ref workPending,1,0)!=0)return false;
            try{int length=checked(width*height*4);if(pendingPixels==null||pendingPixels.Length!=length)pendingPixels=new byte[length];Marshal.Copy(source,pendingPixels,0,length);System.Threading.ThreadPool.QueueUserWorkItem(_=>PrepareFrame(width,height));return true;}catch{System.Threading.Interlocked.Exchange(ref workPending,0);throw;}
        }
        private void PrepareFrame(int width,int height){Bitmap target=null;try{
            for(int i=0;i<pendingPixels.Length;i+=4){byte red=pendingPixels[i];pendingPixels[i]=pendingPixels[i+2];pendingPixels[i+2]=red;pendingPixels[i+3]=255;}
            lock(frameGate){if(shuttingDown)return;target=backFrame;backFrame=null;}
            if(target==null||target.Width!=width||target.Height!=height){if(target!=null)target.Dispose();target=new Bitmap(width,height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);}
            var data=target.LockBits(new Rectangle(0,0,width,height),System.Drawing.Imaging.ImageLockMode.WriteOnly,target.PixelFormat);try{Marshal.Copy(pendingPixels,0,data.Scan0,pendingPixels.Length);}finally{target.UnlockBits(data);}
            lock(frameGate){if(shuttingDown)return;backFrame=frame;frame=target;target=null;}LastFrameError=null;
            if(!shuttingDown&&IsHandleCreated)try{BeginInvoke((Action)(()=>{if(!IsDisposed)Invalidate();}));}catch(InvalidOperationException){}
        }catch(Exception error){LastFrameError=error.Message;}finally{if(target!=null)target.Dispose();System.Threading.Interlocked.Exchange(ref workPending,0);if(shuttingDown)lock(frameGate){if(backFrame!=null){backFrame.Dispose();backFrame=null;}}}}
        protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);lock(frameGate){if(shuttingDown)return;e.Graphics.Clear(Color.Black);if(ClientSize.Width==frame.Width&&ClientSize.Height==frame.Height)e.Graphics.DrawImageUnscaled(frame,0,0);else{e.Graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.Bilinear;e.Graphics.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;float scale=Math.Min((float)ClientSize.Width/frame.Width,(float)ClientSize.Height/frame.Height);int w=(int)(frame.Width*scale),h=(int)(frame.Height*scale);e.Graphics.DrawImage(frame,(ClientSize.Width-w)/2,(ClientSize.Height-h)/2,w,h);}System.Threading.Interlocked.Increment(ref presentedFrames);}}
        protected override void Dispose(bool disposing){if(disposing){shuttingDown=true;lock(frameGate){frame.Dispose();if(!FramePending&&backFrame!=null){backFrame.Dispose();backFrame=null;}}}base.Dispose(disposing);}
    }
}
