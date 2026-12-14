using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Iowo {
    internal sealed partial class StudioForm {
        private const string FacebookProducerUrl="https://www.facebook.com/live/producer";
        private WebView2 facebookBrowser;
        private bool facebookBrowserOpening,facebookBrowserWanted,facebookBrowserFocused;
        private RectangleF facebookBrowserRect;
        private int facebookBrowserGeneration;
        private static bool FacebookSite(string value){Uri uri;if(!Uri.TryCreate(value,UriKind.Absolute,out uri)||uri.Scheme!="https"||!uri.IsDefaultPort||!String.IsNullOrEmpty(uri.UserInfo))return false;return uri.Host.Equals("facebook.com",StringComparison.OrdinalIgnoreCase)||uri.Host.EndsWith(".facebook.com",StringComparison.OrdinalIgnoreCase);}
        private void FacebookBrowserStatus(string status,string message){Post(new{type="facebookBrowserState",status,message,loaded=facebookBrowser!=null&&!facebookBrowserOpening});}
        private void LayoutFacebookBrowser(){
            if(facebookBrowser==null||facebookBrowser.IsDisposed)return;
            var area=browser.ClientRectangle;var r=facebookBrowserRect;
            var target=Rectangle.Intersect(area,Rectangle.FromLTRB((int)Math.Round(r.Left*area.Width),(int)Math.Round(r.Top*area.Height),(int)Math.Round(r.Right*area.Width),(int)Math.Round(r.Bottom*area.Height)));
            bool visible=facebookBrowserWanted&&!editingSettings&&target.Width>=120&&target.Height>=80;
            if(visible){facebookBrowser.Bounds=target;facebookBrowser.BringToFront();}
            if(!visible&&DateTime.UtcNow<facebookMirrorUntil){facebookBrowser.Visible=true;facebookBrowser.SendToBack();}else facebookBrowser.Visible=visible;
        }
        private void CloseFacebookBrowser(){StopBrowserReturnAudio();facebookRemoteController=null;facebookBrowserGeneration++;facebookBrowserWanted=false;facebookBrowserOpening=false;var view=facebookBrowser;facebookBrowser=null;if(view!=null){Controls.Remove(view);view.Dispose();}facebookBrowserFocused=false;if(!closing){ConfigureShortcuts(!editingSettings&&devices.Snapshot().ShortcutsEnabled);FacebookBrowserStatus("closed","Built-in browser unloaded. External Chrome is still available.");}}
        private async Task OpenFacebookBrowser(){
            if(facebookBrowserOpening)return;
            if(facebookBrowser!=null){LayoutFacebookBrowser();FacebookBrowserStatus("ready","Facebook Live Producer is open. Switching Studio tabs does not close it.");return;}
            facebookBrowserOpening=true;int generation=++facebookBrowserGeneration;FacebookBrowserStatus("opening","Starting isolated Chromium browser…");
            try{
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,".state","facebook-webview-profile"),new CoreWebView2EnvironmentOptions("--disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows --disable-features=CalculateNativeWinOcclusion"));
                if(closing||generation!=facebookBrowserGeneration)return;
                var view=new WebView2{Visible=false,TabStop=true,Bounds=new Rectangle(0,0,960,540)};facebookBrowser=view;Controls.Add(view);view.BringToFront();
                view.Enter+=(s,e)=>{facebookBrowserFocused=true;ConfigureShortcuts(false);};
                view.Leave+=(s,e)=>{facebookBrowserFocused=false;if(!closing)ConfigureShortcuts(!editingSettings&&devices.Snapshot().ShortcutsEnabled);};
                await view.EnsureCoreWebView2Async(env);
                if(closing||generation!=facebookBrowserGeneration||view.IsDisposed)return;
                var core=view.CoreWebView2;
                core.Settings.IsWebMessageEnabled=false;core.Settings.AreHostObjectsAllowed=false;core.Settings.AreDevToolsEnabled=false;
                // Separate profile, no Studio host mapping, no host objects, messages or shared buffers.
                core.NavigationStarting+=(s,e)=>{if(!FacebookSite(e.Uri)){e.Cancel=true;FacebookBrowserStatus("ready","Off-Facebook navigation was blocked. Use external Chrome if sign-in requires another site.");}};
                core.FrameNavigationStarting+=(s,e)=>{if(e.Uri.StartsWith("https://studio.iowo.local",StringComparison.OrdinalIgnoreCase)||e.Uri.StartsWith("https://led.iowo.local",StringComparison.OrdinalIgnoreCase)||e.Uri.StartsWith("file:",StringComparison.OrdinalIgnoreCase))e.Cancel=true;};
                core.NewWindowRequested+=(s,e)=>{e.Handled=true;FacebookBrowserStatus("ready","Facebook requested a new window. Use Chrome if this workflow cannot continue here.");};
                core.PermissionRequested+=(s,e)=>{if(!FacebookSite(e.Uri)||(e.PermissionKind!=CoreWebView2PermissionKind.Camera&&e.PermissionKind!=CoreWebView2PermissionKind.Microphone))e.State=CoreWebView2PermissionState.Deny;};
                core.NavigationCompleted+=(s,e)=>{if(!e.IsSuccess&&e.WebErrorStatus!=CoreWebView2WebErrorStatus.OperationCanceled)FacebookBrowserStatus("ready","Facebook page could not load ("+e.WebErrorStatus+"). Retry or use Chrome.");else if(e.IsSuccess)FacebookBrowserStatus("ready","Facebook website · select IOWO Virtual Camera and virtual microphone. Verify landscape replay after a test.");};
                core.ProcessFailed+=(s,e)=>FacebookBrowserStatus("ready","Embedded browser reported a process failure. End any live session safely, then reopen or use Chrome.");
                core.Navigate(FacebookProducerUrl);facebookBrowserOpening=false;LayoutFacebookBrowser();FacebookBrowserStatus("ready","Facebook Live Producer loading…");
            }catch(Exception){if(!closing&&generation==facebookBrowserGeneration){CloseFacebookBrowser();FacebookBrowserStatus("error","Built-in browser could not start. Check WebView2 or open Chrome.");}}
            finally{if(generation==facebookBrowserGeneration)facebookBrowserOpening=false;}
        }
        private void OpenFacebookChrome(){
            string[] candidates={Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Google","Chrome","Application","chrome.exe"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Google","Chrome","Application","chrome.exe"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Google","Chrome","Application","chrome.exe")};
            foreach(string candidate in candidates)if(File.Exists(candidate)){Process.Start(new ProcessStartInfo(candidate,FacebookProducerUrl){UseShellExecute=true});FacebookBrowserStatus("external","Opened Google Chrome. Keep this browser open while broadcasting.");return;}
            FacebookBrowserStatus("external","Google Chrome was not found. Open the default browser or install Chrome for the previously verified landscape workflow.");
        }
        private async Task<bool> HandleFacebookBrowserMessage(Dictionary<string,object> message){
            string type=Json.Text(message,"type");
            if(type=="facebookRemote"){await HandleFacebookRemote(message);return true;}
            if(type=="facebookBrowserOpen"){await OpenFacebookBrowser();return true;}
            if(type=="facebookBrowserChrome"){OpenFacebookChrome();return true;}
            if(type=="facebookBrowserDefault"){Process.Start(new ProcessStartInfo(FacebookProducerUrl){UseShellExecute=true});return true;}
            if(type=="facebookBrowserClose"){CloseFacebookBrowser();return true;}
            if(type=="facebookBrowserReload"){if(facebookBrowser!=null&&facebookBrowser.CoreWebView2!=null)facebookBrowser.CoreWebView2.Reload();return true;}
            if(type=="facebookBrowserBack"){if(facebookBrowser!=null&&facebookBrowser.CoreWebView2!=null&&facebookBrowser.CoreWebView2.CanGoBack)facebookBrowser.CoreWebView2.GoBack();return true;}
            if(type=="facebookBrowserLayout"){
                facebookBrowserWanted=Convert.ToBoolean(message["visible"]);
                if(facebookBrowserWanted){float x=(float)Convert.ToDouble(message["x"]),y=(float)Convert.ToDouble(message["y"]),w=(float)Convert.ToDouble(message["width"]),h=(float)Convert.ToDouble(message["height"]);if(x>=0&&y>=0&&w>0&&h>0&&x+w<=1.001f&&y+h<=1.001f)facebookBrowserRect=new RectangleF(x,y,w,h);else facebookBrowserWanted=false;}
                LayoutFacebookBrowser();return true;
            }
            return false;
        }
        private FacebookLive facebookLive;
        private Timer facebookTimer;
        private bool facebookBusy;
        private int facebookGeneration,facebookFailures;
        private FacebookLive Facebook(){if(facebookLive==null){facebookLive=new FacebookLive(System.IO.Path.Combine(root,".state"));facebookTimer=new Timer{Interval=15000};facebookTimer.Tick+=async(s,e)=>await RefreshFacebook();FormClosed+=(s,e)=>facebookTimer.Dispose();}return facebookLive;}
        private async Task RefreshFacebook(){var client=Facebook();if(facebookBusy||closing)return;if(!client.Connected){Post(new{type="facebookState",state=new{connected=false,id=client.VideoId,message="Connect an authorized Meta account to read live information."}});return;}facebookBusy=true;int generation=facebookGeneration;object result=null;string error=null;bool expired=false;try{result=await Task.Run(()=>client.Read());}catch(UnauthorizedAccessException e){error=e.Message;expired=true;}catch(Exception e){error=e is System.IO.IOException||e is InvalidOperationException?e.Message:"Could not read Facebook information. Check the connection and reconnect.";}finally{facebookBusy=false;}if(closing||generation!=facebookGeneration)return;if(error==null){facebookFailures=0;facebookTimer.Interval=15000;Post(new{type="facebookState",state=result});}else{facebookFailures=Math.Min(3,facebookFailures+1);facebookTimer.Interval=15000*(1<<facebookFailures);Post(new{type="facebookError",id=client.VideoId,connected=client.Connected,message=error,authorizationRequired=expired,retrySeconds=expired?0:facebookTimer.Interval/1000});if(expired)facebookTimer.Stop();}}
        private bool ConfigureFacebook(){var client=Facebook();using(var dialog=new Form{Text="Facebook Live information",Size=new Size(570,365),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            var hint=new Label{Left=18,Top=15,Width=520,Height=70,Text="Advanced Meta API connection\r\nUse an access token authorized for your own live video. A Facebook password is never needed. Some personal-profile broadcasts may not expose these statistics."};
            var idLabel=new Label{Left=18,Top=91,Width=510,Text="Numeric Live Video ID (from Live Producer)"};var video=new TextBox{Left=18,Top=114,Width=515,Text=client.VideoId};
            var tokenLabel=new Label{Left=18,Top=149,Width=510,Text="Meta access token"};var tokenBox=new TextBox{Left=18,Top=172,Width=515,UseSystemPasswordChar=true,MaxLength=8192};
            var remember=new CheckBox{Left=18,Top=207,Width=515,Text="Remember securely for this Windows user (Windows encryption)"};
            var note=new Label{Left=18,Top=236,Width=515,Height=35,Text="This connection only reads statistics. Start and stop your broadcast in Facebook Live Producer."};
            var connect=new Button{Left=341,Top=283,Width=92,Text="Connect",DialogResult=DialogResult.OK};var cancel=new Button{Left=441,Top=283,Width=92,Text="Cancel",DialogResult=DialogResult.Cancel};dialog.Controls.AddRange(new Control[]{hint,idLabel,video,tokenLabel,tokenBox,remember,note,connect,cancel});dialog.AcceptButton=connect;dialog.CancelButton=cancel;
            if(dialog.ShowDialog(this)!=DialogResult.OK)return false;try{client.Configure(video.Text,tokenBox.Text,remember.Checked);}catch(ArgumentException error){Post(new{type="facebookError",id=client.VideoId,connected=client.Connected,message=error.Message,authorizationRequired=false,retrySeconds=0});return false;}finally{tokenBox.Clear();}facebookGeneration++;facebookFailures=0;facebookTimer.Interval=15000;facebookTimer.Start();Post(new{type="facebookState",state=new{connected=true,id=client.VideoId,message="Checking authorization and loading live statistics..."}});return true;}}
        private async Task<bool> HandleFacebookMessage(Dictionary<string,object> message){string type=Json.Text(message,"type");if(await HandleFacebookBrowserMessage(message))return true;if(!type.StartsWith("facebook",StringComparison.Ordinal)||type=="facebookProducer")return false;var client=Facebook();if(type=="facebookInit"){if(client.Connected)facebookTimer.Start();await RefreshFacebook();}else if(type=="facebookConnect"){if(facebookBusy){Post(new{type="facebookError",message="An update is in progress. Please wait a moment."});return true;}if(ConfigureFacebook())await RefreshFacebook();}else if(type=="facebookRefresh"){if(facebookBusy)return true;if(client.Connected)facebookTimer.Start();await RefreshFacebook();}else if(type=="facebookDisconnect"){if(facebookBusy){Post(new{type="facebookError",message="An update is in progress. Please wait a moment."});return true;}facebookGeneration++;facebookTimer.Stop();client.Disconnect();await RefreshFacebook();}else return false;return true;}
    }
}
