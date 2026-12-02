using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Iowo;
internal static class CameraBrowserTests {
    [STAThread] private static int Main(){Application.EnableVisualStyles();Application.Run(new TestForm());return Environment.ExitCode;}
    private sealed class TestForm : Form {
        private readonly string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));
        private readonly WebView2 browser=new WebView2();private FrameMailbox box;private IntPtr pixels;private Timer heartbeat;
        private void Color(byte r,byte g,byte b){var bytes=new byte[FrameMailbox.Bytes];for(int i=0;i<bytes.Length;i+=4){bytes[i]=r;bytes[i+1]=g;bytes[i+2]=b;bytes[i+3]=255;}Marshal.Copy(bytes,0,pixels,bytes.Length);box.Publish(pixels);}
        public TestForm(){Width=900;Height=700;Opacity=0;ShowInTaskbar=false;browser.Dock=DockStyle.Fill;Controls.Add(browser);Load+=async(s,e)=>await Run();}
        private async Task Run(){try{
            box=new FrameMailbox(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"IOWO Live Studio","program.frame"));
            pixels=Marshal.AllocHGlobal(FrameMailbox.Bytes);Color(255,0,0);heartbeat=new Timer{Interval=33};heartbeat.Tick+=(s,e)=>box.Publish(pixels);heartbeat.Start();
            var environment=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,".state","camera-test-webview"),new CoreWebView2EnvironmentOptions("--disable-background-timer-throttling --disable-renderer-backgrounding"));
            await browser.EnsureCoreWebView2Async(environment);
            browser.CoreWebView2.SetVirtualHostNameToFolderMapping("studio.iowo.local",Path.Combine(root,"tests"),CoreWebView2HostResourceAccessKind.DenyCors);
            browser.CoreWebView2.PermissionRequested+=(s,e)=>e.State=e.PermissionKind==CoreWebView2PermissionKind.Camera?CoreWebView2PermissionState.Allow:CoreWebView2PermissionState.Deny;
            browser.CoreWebView2.WebMessageReceived+=(s,e)=>{
                var message=Json.Decode(e.WebMessageAsJson);string type=Json.Text(message,"type");
                if(type=="green")Color(0,255,0);
                else if(type=="cameraResult"){
                    File.WriteAllText(Path.Combine(root,".state","camera-results.json"),e.WebMessageAsJson);Console.WriteLine(e.WebMessageAsJson);
                    Environment.ExitCode=Convert.ToBoolean(message["ok"])?0:1;Close();
                }
            };
            browser.Source=new Uri("https://studio.iowo.local/camera-capture.html");
            var timeout=new Timer{Interval=45000};timeout.Tick+=(s,e)=>{Console.Error.WriteLine("Registered-camera capture timed out");Environment.ExitCode=1;timeout.Stop();Close();};timeout.Start();
        }catch(Exception error){Console.Error.WriteLine(error);Environment.ExitCode=1;Close();}}
        protected override void OnFormClosed(FormClosedEventArgs e){if(heartbeat!=null)heartbeat.Stop();browser.Dispose();if(box!=null)box.Dispose();if(pixels!=IntPtr.Zero)Marshal.FreeHGlobal(pixels);base.OnFormClosed(e);}
    }
}
