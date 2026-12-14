using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Iowo {
    internal sealed partial class StudioForm {
        private readonly SemaphoreSlim facebookRemoteGate=new SemaphoreSlim(1,1);
        private string facebookRemoteController;
        private DateTime facebookMirrorUntil;
        private System.Windows.Forms.Timer facebookReturnTimer;
        private Process facebookAudioProcess;
        private uint facebookAudioPid;
        private DateTime facebookAudioRetry;
        private volatile string facebookAudioError="";

        private void EnsureBrowserReturnTimer(){
            if(facebookReturnTimer!=null)return;
            facebookReturnTimer=new System.Windows.Forms.Timer{Interval=300};
            facebookReturnTimer.Tick+=(s,e)=>{
                if(closing||server==null||server.BrowserAudioListenerCount==0||facebookBrowser==null||facebookBrowser.CoreWebView2==null){StopBrowserReturnAudio();return;}
                uint pid=facebookBrowser.CoreWebView2.BrowserProcessId;
                if(facebookAudioProcess!=null){if(!facebookAudioProcess.HasExited&&facebookAudioPid==pid)return;StopBrowserReturnAudio();facebookAudioRetry=DateTime.UtcNow.AddSeconds(5);}
                if(DateTime.UtcNow>=facebookAudioRetry)StartBrowserReturnAudio(pid);
            };
            facebookReturnTimer.Start();FormClosed+=(s,e)=>{facebookReturnTimer.Dispose();StopBrowserReturnAudio();};
        }
        private void StartBrowserReturnAudio(uint pid){
            if(WindowsBuild()<20348){facebookAudioError="Facebook return audio needs Windows build 20348 or newer. Browser viewing and controls remain available.";facebookAudioRetry=DateTime.UtcNow.AddMinutes(1);return;}
            string helper=Path.Combine(root,"build","IOWOBrowserAudio.exe");
            if(!File.Exists(helper)){facebookAudioError="The browser audio component is missing. Install the complete Studio update.";facebookAudioRetry=DateTime.UtcNow.AddMinutes(1);return;}
            try{
                var info=new ProcessStartInfo(helper,"--pid "+pid+" --parent "+Process.GetCurrentProcess().Id){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
                var process=Process.Start(info);facebookAudioProcess=process;facebookAudioPid=pid;facebookAudioError="";
                process.ErrorDataReceived+=(s,e)=>{if(e.Data!=null&&facebookAudioProcess==process)facebookAudioError=e.Data.Substring(0,Math.Min(300,e.Data.Length));};process.BeginErrorReadLine();
                var stream=process.StandardOutput.BaseStream;
                new Thread(()=>{try{while(facebookAudioProcess==process){var packet=new byte[3856];int offset=0;while(offset<packet.Length){int read=stream.Read(packet,offset,packet.Length-offset);if(read==0)return;offset+=read;}if(BitConverter.ToUInt32(packet,0)!=0x41574f49||BitConverter.ToUInt32(packet,4)!=48000||BitConverter.ToUInt32(packet,12)!=960)throw new IOException("Invalid Facebook audio packet.");var current=server;if(current!=null)current.PublishBrowserAudioPacket(packet);}}catch(Exception){if(facebookAudioProcess==process)facebookAudioError="Facebook audio monitoring disconnected. Reopen the browser monitor to retry.";}}){IsBackground=true,Name="IOWO Facebook return audio"}.Start();
            }catch(Exception){facebookAudioError="Facebook browser audio could not start.";facebookAudioRetry=DateTime.UtcNow.AddSeconds(5);}
        }
        private void StopBrowserReturnAudio(){var process=facebookAudioProcess;facebookAudioProcess=null;facebookAudioPid=0;if(process==null)return;try{if(!process.HasExited){process.Kill();process.WaitForExit(500);}}catch(InvalidOperationException){}finally{process.Dispose();}}

        private static double BrowserNumber(Dictionary<string,object> value,string key,double min,double max){
            object raw;double number;if(!value.TryGetValue(key,out raw)||!Double.TryParse(Convert.ToString(raw,System.Globalization.CultureInfo.InvariantCulture),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out number)||Double.IsNaN(number)||Double.IsInfinity(number)||number<min||number>max)throw new ArgumentException("Invalid browser "+key+".");return number;
        }
        private async Task<object> BrowserRemoteRequest(string remoteId,Dictionary<string,object> request){
            EnsureBrowserReturnTimer();string method=Json.Text(request,"method");
            if(facebookRemoteController!=null&&!server.StreamingRemote(facebookRemoteController))facebookRemoteController=null;
            if(method=="control"){
                bool enabled=request.ContainsKey("enabled")&&Convert.ToBoolean(request["enabled"]);
                if(enabled&&facebookRemoteController!=null&&facebookRemoteController!=remoteId)throw new InvalidOperationException("Another remote controls this browser. Turn off its Control browser switch first.");
                if(enabled)facebookRemoteController=remoteId;else if(facebookRemoteController==remoteId)facebookRemoteController=null;
                return new{control=facebookRemoteController==remoteId};
            }
            if(method=="open"){await OpenFacebookBrowser();return new{status=facebookBrowser==null?"closed":"loading"};}
            var view=facebookBrowser;var core=view==null?null:view.CoreWebView2;
            if(view==null||core==null)return new{status="closed",message="Open the built-in Facebook browser on the laptop, or choose Open browser here.",control=false};
            if(!FacebookSite(core.Source))return new{status="loading",message="Facebook is loading.",control=false};
            if(method=="frame"){
                facebookMirrorUntil=DateTime.UtcNow.AddSeconds(3);if(!facebookBrowserWanted){view.Visible=true;view.SendToBack();}
                if(!facebookBrowserWanted){int width=(int)BrowserNumber(request,"width",480,1600),height=(int)BrowserNumber(request,"height",240,1000);view.Bounds=new Rectangle(0,0,width,height);}
                var metrics=Json.Decode(await core.CallDevToolsProtocolMethodAsync("Page.getLayoutMetrics","{}"));object layout;var viewport=metrics.TryGetValue("cssLayoutViewport",out layout)?layout as Dictionary<string,object>:null;
                double w=viewport==null?view.ClientSize.Width:Convert.ToDouble(viewport["clientWidth"]),h=viewport==null?view.ClientSize.Height:Convert.ToDouble(viewport["clientHeight"]);
                string data;using(var capture=new MemoryStream()){await core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Jpeg,capture);data=Convert.ToBase64String(capture.ToArray());}if(data.Length>2500000)throw new IOException("Browser picture exceeded the capture limit.");
                // Bound image/network cost independently of the browser's desktop size.
                using(var raw=new MemoryStream(Convert.FromBase64String(data)))using(var source=Image.FromStream(raw))using(var bitmap=new Bitmap(Math.Max(1,(int)(source.Width*Math.Min(1,Math.Min(960.0/source.Width,540.0/source.Height)))),Math.Max(1,(int)(source.Height*Math.Min(1,Math.Min(960.0/source.Width,540.0/source.Height))))))using(var graphics=Graphics.FromImage(bitmap)){
                    graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;graphics.DrawImage(source,0,0,bitmap.Width,bitmap.Height);var encoder=ImageCodecInfo.GetImageEncoders().First(e=>e.MimeType=="image/jpeg");
                    for(long quality=60;quality>=20;quality-=20)using(var stream=new MemoryStream())using(var options=new EncoderParameters(1)){options.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,quality);bitmap.Save(stream,encoder,options);data=Convert.ToBase64String(stream.ToArray());if(data.Length<=110000)break;}
                }
                return new{status="ready",data="data:image/jpeg;base64,"+data,width=w,height=h,control=facebookRemoteController==remoteId,audioSupported=WindowsBuild()>=20348&&File.Exists(Path.Combine(root,"build","IOWOBrowserAudio.exe")),audioMessage=facebookAudioError};
            }
            if(facebookRemoteController!=remoteId)throw new UnauthorizedAccessException("Enable Control browser before touching the Facebook page.");
            if(method=="tap"||method=="scroll"){
                var metrics=Json.Decode(await core.CallDevToolsProtocolMethodAsync("Page.getLayoutMetrics","{}"));var viewport=(Dictionary<string,object>)metrics["cssLayoutViewport"];
                double x=BrowserNumber(request,"x",0,1)*Convert.ToDouble(viewport["clientWidth"]),y=BrowserNumber(request,"y",0,1)*Convert.ToDouble(viewport["clientHeight"]);
                if(method=="scroll")await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",Json.Encode(new{type="mouseWheel",x,y,deltaX=BrowserNumber(request,"dx",-1000,1000),deltaY=BrowserNumber(request,"dy",-1000,1000)}));
                else{await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",Json.Encode(new{type="mousePressed",x,y,button="left",clickCount=1}));await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",Json.Encode(new{type="mouseReleased",x,y,button="left",clickCount=1}));}
            }else if(method=="text"){
                string text=Json.Text(request,"text");if(text.Length>2000)throw new ArgumentException("Type up to 2000 characters at a time.");await core.CallDevToolsProtocolMethodAsync("Input.insertText",Json.Encode(new{text}));
            }else if(method=="key"){
                string key=Json.Text(request,"key");var codes=new Dictionary<string,int>{{"Enter",13},{"Backspace",8},{"Tab",9},{"Escape",27},{"ArrowLeft",37},{"ArrowUp",38},{"ArrowRight",39},{"ArrowDown",40}};if(!codes.ContainsKey(key))throw new ArgumentException("Unsupported browser key.");
                await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",Json.Encode(new{type="keyDown",key,windowsVirtualKeyCode=codes[key]}));await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",Json.Encode(new{type="keyUp",key,windowsVirtualKeyCode=codes[key]}));
            }else if(method=="back"){if(core.CanGoBack)core.GoBack();}
            else throw new ArgumentException("Unsupported browser control.");
            return new{ok=true};
        }
        private async Task HandleFacebookRemote(Dictionary<string,object> message){
            var request=message.ContainsKey("request")?message["request"] as Dictionary<string,object>:null;string remoteId=Json.Text(message,"remoteId"),id=request==null?"":Json.Text(request,"id");
            if(server==null||!server.StreamingRemote(remoteId)||request==null){Post(new{type="facebookRemoteReply",id,error="Facebook browser access requires approved Streaming / Live control."});return;}
            await facebookRemoteGate.WaitAsync();try{var result=await BrowserRemoteRequest(remoteId,request);Post(new{type="facebookRemoteReply",id,result});}catch(Exception error){Post(new{type="facebookRemoteReply",id,error=error.Message});}finally{facebookRemoteGate.Release();}
        }
    }
}
