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
                bool splashSmoke=Array.IndexOf(args,"--splash-smoke")>=0,smoke=Array.IndexOf(args,"--smoke")>=0||splashSmoke,screenshot=Array.IndexOf(args,"--song-screenshot")>=0;
                if(splashSmoke||(!smoke&&!screenshot))Application.Run(new StudioApplicationContext(root,splashSmoke));
                else Application.Run(new StudioForm(root,smoke,screenshot));
            }}catch(Exception error){AppLog.Write(Path.Combine(root,".state","startup.log"),error.ToString());MessageBox.Show(error.Message,"IOWO Media Studio could not start");}
        }
        private static bool created;
    }
    internal sealed class StudioApplicationContext : ApplicationContext {
        private readonly string root;private readonly bool test;
        public StudioApplicationContext(string folder,bool smokeTest=false){root=folder;test=smokeTest;var splash=new SplashForm(root,test?0:30);if(test){splash.Opacity=0;splash.ShowInTaskbar=false;}MainForm=splash;splash.Shown+=(s,e)=>Start(splash);splash.Show();}
        private void Start(SplashForm splash){try{var studio=new StudioForm(root,test,false,splash,test);MainForm=studio;studio.Show();}catch(Exception error){if(test)File.WriteAllText(Path.Combine(root,".state","splash-smoke-error.txt"),error.ToString());else MessageBox.Show(error.Message,"IOWO Media Studio could not start");splash.Close();ExitThread();}}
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
        private readonly DeviceStore devices;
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
        private readonly SplashForm splash;
        private readonly Timer startupTimeout=new Timer();
        private string libraryStartupError="";
        private int smokeFrames;
        private readonly Stopwatch smokeClock=new Stopwatch();
        private string shortcutStatus="";
        [DllImport("user32.dll",SetLastError=true)] private static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window,int id);
        public StudioForm(string folder,bool smokeTest=false,bool captureSong=false,SplashForm startupSplash=null,bool isolatedMailbox=false) {
            smoke=smokeTest;songScreenshot=captureSong;splash=startupSplash;if(smoke||songScreenshot||splash!=null){Opacity=0;if(smoke||songScreenshot)ShowInTaskbar=false;}
            FormClosing+=(s,e)=>{if(mediaImport!=null)mediaImport.Cancel();if(nativeSlideTimer!=null||nativeRetiring.Count>0)StopNativePowerPoint(true);if(sermonCancelFile!=null)File.WriteAllText(sermonCancelFile,"cancel");};root=folder;Text="IOWO Media Studio — Prototype";
            try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
            var workingArea=Screen.PrimaryScreen.WorkingArea;
            Width=Math.Min(1240,workingArea.Width);Height=Math.Min(860,workingArea.Height);
            MinimumSize=new Size(Math.Min(1000,workingArea.Width),Math.Min(640,workingArea.Height));
            StartPosition=FormStartPosition.CenterScreen;
            WindowState=FormWindowState.Maximized;
            devices=new DeviceStore(Path.Combine(root,".state","devices.json"));
            StartupStep(1,"User settings loaded");
            for(int slot=0;slot<=DeviceStore.Capacity;slot++)shortcuts[slot]=slot;
            BackColor=Color.FromArgb(13,17,24);browser.Dock=DockStyle.Fill;Controls.Add(browser);browser.Resize+=(s,e)=>LayoutFacebookBrowser();
            string installed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"IOWO Live Studio");
            string frame=!isolatedMailbox&&Directory.Exists(installed)?Path.Combine(installed,"program.frame"):Path.Combine(root,".state","program.frame");
            mailbox=new FrameMailbox(frame);
            StartupStep(2,"Video output prepared");
            string config=Path.Combine(root,".state","network.json");
            if(File.Exists(config))try {
                network=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<NetworkConfig>(File.ReadAllText(config));
                server=new LocalServer(network,Path.Combine(root,"web"),Path.Combine(root,".state","root.cer"),devices);
                server.Log+=message=>AppLog.Write(Path.Combine(root,".state","network.log"),message);
                server.Start();networkError="";
            }catch(Exception error){if(server!=null)server.Dispose();server=null;networkError=error.Message;}
            StartupStep(3,"Local network checked");
            try{Songs();if(Account().AccountName()!=null)Songs().UseAccount(Account().AccountId());}catch(Exception error){libraryStartupError=error.Message;}
            StartupStep(4,String.IsNullOrEmpty(libraryStartupError)?"Song library prepared":"Song library needs attention");
            startupTimeout.Interval=30000;startupTimeout.Tick+=(s,e)=>{startupTimeout.Stop();FinishStartup();MessageBox.Show("The studio interface is taking longer than expected. Check WebView2 and reopen the application if it remains blank.","IOWO Media Studio");};
            Load+=async (s,e)=>{if(splash!=null)startupTimeout.Start();await InitializeBrowser();};
        }
        private void StartupStep(int stage,string message){if(splash!=null&&!splash.IsDisposed)splash.Report(stage,message);}
        private bool onboardingPosted;
        private string OnboardingFile(string name){return Path.Combine(root,".state",name);}
        private string SupportDateFile(){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"IOWO Media Studio Support","last-shown.txt");}
        private bool SupportDue(){try{return !File.Exists(SupportDateFile())||File.ReadAllText(SupportDateFile()).Trim()!=DateTime.Now.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);}catch{return false;}}
        private void PostOnboarding(){if(smoke||songScreenshot||onboardingPosted)return;onboardingPosted=true;try{bool bible=File.Exists(Path.Combine(root,".state","bibles","bible.db"));string account=Account().AccountName();Post(new{type="onboardingState",firstRun=File.Exists(OnboardingFile("first-run.pending")),supportDue=SupportDue(),bibleInstalled=bible,connected=account!=null,account=account??"",networkReady=server!=null,windowsBuild=WindowsBuild()});}catch(Exception error){AppLog.Write(Path.Combine(root,".state","startup.log"),"Onboarding: "+error.Message);}}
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
                string renderRoot=Path.Combine(root,".state","render");Directory.CreateDirectory(renderRoot);foreach(string asset in Directory.GetFiles(Path.Combine(root,"web")))File.Copy(asset,Path.Combine(renderRoot,Path.GetFileName(asset)),true);browser.CoreWebView2.SetVirtualHostNameToFolderMapping("studio.iowo.local",renderRoot,CoreWebView2HostResourceAccessKind.DenyCors);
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
        private void PostDisplays(){var list=new List<object>();foreach(var screen in Screen.AllScreens)if(!screen.Primary)list.Add(new{id=screen.DeviceName,name=screen.DeviceName+" · "+screen.Bounds.Width+" × "+screen.Bounds.Height});bool active=ledOutput!=null&&!ledOutput.IsDisposed;Post(new{type="ledDisplays",displays=list,active,selected=ledDevice??"",width=active?ledOutput.RenderWidth:FrameMailbox.Width,height=active?ledOutput.RenderHeight:FrameMailbox.Height,frameInterval=active?ledOutput.FrameInterval:67});}
        private async void OnMessage(object sender,CoreWebView2WebMessageReceivedEventArgs args) {
            if(args.Source!="https://studio.iowo.local/studio.html")return;
            try {
                var message=Json.Decode(args.WebMessageAsJson);string type=Json.Text(message,"type");
                if(type=="wifiNetworks"){string requestId=Json.Text(message,"requestId");var networks=await Task.Run(()=>wifiNetworks());Post(new{type="wifiNetworks",requestId,catalogue=networks});return;}
                if(type=="wifiProfile"){string requestId=Json.Text(message,"requestId");try{string id=Json.Text(message,"id");var wifi=await Task.Run(()=>wifiProfile(id));Post(new{type="wifiProfile",requestId,details=wifi});}catch(Exception){Post(new{type="wifiError",requestId,message="Windows could not provide this network's details. Enter its Wi-Fi name and password manually."});}return;}
                if(HandleBibleMessage(message))return;
                if(await HandleSermonMessage(message))return;if(await HandleFacebookMessage(message))return;if(await HandleAudioMessage(message))return;
                if(await HandleSuiteMessage(message))return;
                if(songSyncRunning&&type.StartsWith("account",StringComparison.Ordinal)){Post(new{type="accountBusy",message="Song download is running…"});return;}
                if(type=="ready") {
                    rendererReady=true;
                    browser.CoreWebView2.PostSharedBufferToScript(shared,CoreWebView2SharedBufferAccess.ReadWrite,"{}");
                    browser.CoreWebView2.PostSharedBufferToScript(ledShared,CoreWebView2SharedBufferAccess.ReadWrite,"{\"output\":\"led\",\"maxWidth\":3840,\"maxHeight\":2160}");
                    Post(new{type="config",error=networkError,network=network==null?null:new {Address=network.Address,Port=network.Port,CertificatePort=network.CertificatePort},operatorToken=server==null?"":server.OperatorToken,
                        phoneTokens=devices.PhoneTokens,devices=devices.PublicDevices(),fadeDuration=devices.Snapshot().FadeDuration,shortcutsEnabled=devices.Snapshot().ShortcutsEnabled,windowsBuild=WindowsBuild(),installed=WindowsBuild()>=22000&&mailbox.Path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),StringComparison.OrdinalIgnoreCase)});
                    ConfigureShortcuts(devices.Snapshot().ShortcutsEnabled);
                    PostDisplays();
                    StartupStep(6,"Studio ready");startupTimeout.Stop();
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
                }else if(type=="accountInfo"){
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
                    Post(new{type="accountBusy",message="Disconnecting account…"});try{await Task.Run(()=>Account().Disconnect());Songs().UseAccount("");PostSongs();PostAccount("Account disconnected. Its private setlists remain saved for the next login.");}catch(Exception){PostAccount("Could not disconnect online. The saved account remains on this computer.");}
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
                }else if(type=="pairPhone"){
                    int slot=Convert.ToInt32(message["slot"]);if(slot<1||slot>DeviceStore.Capacity)return;
                    if(!LanConnection.HasEthernet())Post(new{type="pairingBlocked",lanMissing=true,message="Connect the laptop to your Wi-Fi router using an Ethernet/LAN cable. Keep the phones on that router's Wi-Fi, then check again. If Studio was opened before LAN connected, reopen Studio."});
                    else if(network==null || server==null || !LanConnection.HasEthernet(network.Address))Post(new{type="pairingBlocked",lanMissing=false,message="LAN is connected, but Studio's saved phone network is not ready. Reopen Studio after connecting LAN. If the Ethernet address changed, update the phone network setup for that address."});
                    else {CameraDevice device=null;foreach(var item in devices.Snapshot().Devices)if(item.Slot==slot)device=item;
                        Post(new{type="pairingReady",title="Connect a phone",url="https://"+network.Address+":"+network.Port+"/phone.html",certificateUrl="http://"+network.Address+":"+network.CertificatePort+"/"});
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
            closing=true;CloseFacebookBrowser();startupTimeout.Dispose();if(splash!=null&&!splash.IsDisposed)splash.Close();for(int i=0;i<=DeviceStore.Capacity;i++)UnregisterHotKey(Handle,100+i);
            if(ledOutput!=null&&!ledWindows.Contains(ledOutput))ledWindows.Add(ledOutput);bool ledStopped=true;foreach(var output in ledWindows)ledStopped=output.CloseAndWait()&&ledStopped;if(server!=null)server.Dispose();browser.Dispose();foreach(var nativeBuffer in nativeBuffers)nativeBuffer.Dispose();if(shared!=null)shared.Dispose();if(ledShared!=null&&ledStopped)ledShared.Dispose();mailbox.Dispose();base.OnFormClosed(args);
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
