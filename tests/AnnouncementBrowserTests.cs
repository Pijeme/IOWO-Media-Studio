using System;
using System.IO;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

// Runs the real announcement UI/renderer in an isolated WebView profile.
internal static class AnnouncementBrowserTests {
    static string webRoot;static bool videoTests,downloadTests;
    [STAThread] static int Main(string[] args){videoTests=Array.IndexOf(args,"--video-tests")>=0;downloadTests=Array.IndexOf(args,"--download-tests")>=0;webRoot=args.Length>0&&!args[0].StartsWith("--")?Path.GetFullPath(args[0]):null;Application.EnableVisualStyles();Application.Run(new Checks());return Environment.ExitCode;}
    sealed class Checks:Form {
        readonly WebView2 web=new WebView2();
        readonly string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));
        readonly JavaScriptSerializer json=new JavaScriptSerializer();
        object preset;bool restart,downloadComplete;Timer timeout;
        public Checks(){Width=1440;Height=980;ShowInTaskbar=false;Opacity=0;web.Dock=DockStyle.Fill;Controls.Add(web);Load+=async(s,e)=>await Run();}
        async Task Run(){try{
            timeout=new Timer{Interval=45000};timeout.Tick+=(s,e)=>{Console.Error.WriteLine("Announcement checks timed out.");Environment.ExitCode=1;Close();};timeout.Start();
            Console.WriteLine("Initializing isolated WebView announcement checks...");
            string profile=Path.Combine(root,"build","announcement-test-profile-"+Guid.NewGuid().ToString("N"));
            var env=await CoreWebView2Environment.CreateAsync(null,profile,new CoreWebView2EnvironmentOptions("--disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows --autoplay-policy=no-user-gesture-required"));
            Console.WriteLine("WebView environment created.");await web.EnsureCoreWebView2Async(env);Console.WriteLine("WebView initialized.");
            web.CoreWebView2.SetVirtualHostNameToFolderMapping("studio.iowo.local",webRoot??Path.Combine(root,"web"),CoreWebView2HostResourceAccessKind.DenyCors);
            if(downloadTests)await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Network.setBlockedURLs",json.Serialize(new{urls=new[]{"*drive.google.com/*"}}));
            web.CoreWebView2.WebMessageReceived+=async(s,e)=>{try{
                var m=json.Deserialize<System.Collections.Generic.Dictionary<string,object>>(e.WebMessageAsJson);string type=Convert.ToString(m["type"]);
                if(type=="ready")web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"config\",\"network\":null,\"installed\":false}");
                if(downloadTests&&type=="backgroundCatalogue")PostDownloadCatalogue();
                if(downloadTests&&type=="backgroundDownload"){
                    var ids=(System.Collections.IList)m["ids"];if(ids.Count!=1||Convert.ToString(ids[0])!="fixture-pending")throw new Exception("Only the not-downloaded fixture should be requested.");
                    Post(new{type="backgroundDownloadProgress",running=true,message="Downloading fixture",percent=50});downloadComplete=true;Post(new{type="backgroundDownloadProgress",running=false,message="1 background downloaded and ready.",percent=100});
                }
                if(downloadTests&&type=="downloadTestMissing"){downloadComplete=false;PostDownloadCatalogue();}
                if(downloadTests&&type=="downloadIndicatorChecks"){
                    Console.WriteLine(e.WebMessageAsJson);File.WriteAllText(Path.Combine(root,"build","download-indicator-results.json"),e.WebMessageAsJson);
                    using(var file=File.Create(Path.Combine(root,"build","download-indicators.png")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
                    Environment.ExitCode=Convert.ToBoolean(m["ok"])?0:1;Close();return;
                }
                if(type=="audioInit"&&preset!=null)Post(new{type="audioOverlayPresets",presets=new[]{preset}});
                if(type=="audioOverlayPreset"){preset=m["preset"];Post(new{type="audioOverlayPresets",presets=new[]{preset}});}
                if(type=="announcementMedia")Post(new{type="announcementMediaImported",requestId=m["requestId"],kind=m["kind"],source="fixture-image"});
                if(type=="videoTestViewport"){await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Emulation.setDeviceMetricsOverride",json.Serialize(new{width=m["width"],height=m["height"],deviceScaleFactor=m.ContainsKey("scale")?Convert.ToDouble(m["scale"]):1,mobile=false}));Post(new{type="videoTestViewportDone",requestId=m["requestId"]});}
                if(type=="videoTestCapture"){
                    string name=Convert.ToString(m["name"]);if(name!="compact-toolbar-background"&&name!="compact-toolbar-standby")throw new ArgumentException("Invalid test capture name.");
                    using(var file=File.Create(Path.Combine(root,"build",name+".png")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);Post(new{type="videoTestCaptureDone",requestId=m["requestId"]});
                }
                if(type=="videoFramingChecks"){
                    Console.WriteLine(e.WebMessageAsJson);File.WriteAllText(Path.Combine(root,"build","video-framing-results.json"),e.WebMessageAsJson);
                    using(var file=File.Create(Path.Combine(root,"build","video-background-toolbar.png")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
                    Environment.ExitCode=Convert.ToBoolean(m["ok"])?0:1;Close();return;
                }
                if(type=="announcementPointer"){
                    string requestId=Convert.ToString(m["requestId"]);
                    try{foreach(object step in (System.Collections.IEnumerable)m["steps"]){var input=(System.Collections.Generic.Dictionary<string,object>)step;await web.CoreWebView2.CallDevToolsProtocolMethodAsync(input.ContainsKey("key")?"Input.dispatchKeyEvent":"Input.dispatchMouseEvent",json.Serialize(input));}Post(new{type="announcementPointerResult",requestId});}
                    catch(Exception error){Post(new{type="announcementPointerResult",requestId,error=error.Message});}
                }
                if(type=="announcementGallery"){string encoded=Convert.ToString(m["image"]);File.WriteAllBytes(Path.Combine(root,"build","countdown-style-gallery.png"),Convert.FromBase64String(encoded.Substring(encoded.IndexOf(',')+1)));}
                if(type=="announcementChecks"){
                    Console.WriteLine(e.WebMessageAsJson);
                    File.WriteAllText(Path.Combine(root,"build",restart?"announcement-restart-results.json":"announcement-results.json"),e.WebMessageAsJson);
                    if(!Convert.ToBoolean(m["ok"])){using(var file=File.Create(Path.Combine(root,"build","announcement-failure.png")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);Environment.ExitCode=1;Close();return;}
                    if(!restart){
                        using(var file=File.Create(Path.Combine(root,"build","announcement-countdown-preview.png")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
                        await web.CoreWebView2.ExecuteScriptAsync("document.querySelector('[data-announcement-kind=image]').click();document.querySelector('.announcement-page').scrollTop=0;");await Task.Delay(100);
                        using(var file=File.Create(Path.Combine(root,"build","announcement-image-editor-preview.png")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
                        await web.CoreWebView2.ExecuteScriptAsync("document.querySelector('[data-announcement-kind=ticker]').click();document.querySelector('.announcement-page').scrollTop=0;");await Task.Delay(100);
                        using(var file=File.Create(Path.Combine(root,"build","announcement-scrolling-preview.png")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
                        restart=true;web.CoreWebView2.Reload();
                    }
                    else{Environment.ExitCode=0;Close();}
                }
            }catch(Exception error){Console.Error.WriteLine(error);Environment.ExitCode=1;Close();}};
            web.CoreWebView2.NavigationCompleted+=async(s,e)=>{try{
                Console.WriteLine("Studio navigation completed: "+e.IsSuccess+" "+e.WebErrorStatus);
                string fixture="data:video/mp4;base64,"+Convert.ToBase64String(File.ReadAllBytes(Path.Combine(root,"build",videoTests?"video-framing-test.mp4":"announcement-test.mp4")));
                web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"suiteData\",\"account\":\"announcement-test\",\"settings\":[{\"id\":\"setupComplete\",\"value\":true},{\"id\":\"media\",\"value\":[{\"id\":\"fixture-image\",\"kind\":\"image\",\"name\":\"Fixture image\",\"url\":\"announcement-art/service-countdown.png\"},{\"id\":\"fixture-video\",\"kind\":\"video\",\"name\":\"Fixture video\",\"url\":\""+fixture+"\"}]}],\"scenes\":[],\"presets\":[],\"conflicts\":[]}");
                await Task.Delay(600);await web.CoreWebView2.ExecuteScriptAsync(downloadTests?File.ReadAllText(Path.Combine(root,"tests","download-indicator-checks.js")):videoTests?File.ReadAllText(Path.Combine(root,"tests","video-background-checks.js")):"window.announcementRestart="+(restart?"true":"false")+";"+File.ReadAllText(Path.Combine(root,"tests","announcement-interaction-checks.js"))+"\n"+File.ReadAllText(Path.Combine(root,"tests","announcement-checks.js")));
            }catch(Exception error){Console.Error.WriteLine(error);Environment.ExitCode=1;Close();}};
            web.Source=new Uri("https://studio.iowo.local/studio.html");
        }catch(Exception error){Console.Error.WriteLine(error);Environment.ExitCode=1;Close();}}
        void Post(object value){web.CoreWebView2.PostWebMessageAsJson(json.Serialize(value));}
        void PostDownloadCatalogue(){Post(new{type="backgroundCatalogue",updatedUtc="2026-12-27",items=new[]{new{id="fixture-downloaded",name="Golden light.wmv",size=1048576,kind="video",downloaded=true},new{id="fixture-pending",name="Blue waves.mp4",size=2097152,kind="video",downloaded=downloadComplete}}});}
    }
}
