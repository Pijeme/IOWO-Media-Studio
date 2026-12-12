using System;using System.IO;using System.Net;using System.Net.Sockets;using System.Threading.Tasks;using System.Web.Script.Serialization;using System.Windows.Forms;using Microsoft.Web.WebView2.Core;using Microsoft.Web.WebView2.WinForms;using Iowo;
class PhoneConnectionChecks:Form {
 string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));WebView2 browser=new WebView2();LocalServer server;
 [STAThread] static int Main(){Application.EnableVisualStyles();Application.Run(new PhoneConnectionChecks());return Environment.ExitCode;}
 PhoneConnectionChecks(){Opacity=0;ShowInTaskbar=false;browser.Dock=DockStyle.Fill;Controls.Add(browser);Load+=async(s,e)=>await Run();}
 int Port(string address){var listener=new TcpListener(IPAddress.Parse(address),0);listener.Start();int p=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();return p;}
 async Task<bool> Until(string expression){for(int i=0;i<50;i++){if(await browser.CoreWebView2.ExecuteScriptAsync(expression)=="true")return true;await Task.Delay(100);}return false;}
 async Task Run(){try{
 var config=new JavaScriptSerializer().Deserialize<NetworkConfig>(File.ReadAllText(Path.Combine(root,".state","network.json")));
 if((config.Mode!="wifi"&&config.Mode!="hotspot")||!LanConnection.HasNetwork(config.Address,config.Mode))throw new Exception("The project wireless configuration is not active.");
 config.Port=Port(config.Address);do{config.CertificatePort=Port(config.Address);}while(config.CertificatePort==config.Port);
 string temporary=Path.Combine(Path.GetTempPath(),"iowo-wifi-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temporary);
 var store=new DeviceStore(Path.Combine(temporary,"devices.json"));server=new LocalServer(config,Path.Combine(root,"web"),Path.Combine(root,".state","root.cer"),store,Path.Combine(temporary,"remotes.json"));server.Start();
 var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(temporary,"browser"),new CoreWebView2EnvironmentOptions("--use-fake-device-for-media-stream --use-fake-ui-for-media-stream"));await browser.EnsureCoreWebView2Async(env);browser.CoreWebView2.PermissionRequested+=(s,e)=>e.State=e.PermissionKind==CoreWebView2PermissionKind.Camera?CoreWebView2PermissionState.Allow:CoreWebView2PermissionState.Deny;
 browser.Source=new Uri("http://"+config.Address+":"+config.CertificatePort+"/");if(!await Until("document.body?.textContent.includes('Step 1 passed')===true"))throw new Exception("HTTP reachability page missing.");Console.WriteLine("Wi-Fi-bound HTTP reachability page: PASS (same laptop).");
 browser.Source=new Uri("https://"+config.Address+":"+config.Port+"/network-check.html");if(!await Until("document.getElementById('signalCheck')?.textContent.includes('Secure connection passed')===true"))throw new Exception("HTTPS diagnostic / WebSocket check failed.");if(server.ConnectionChecks!=1)throw new Exception("Connection probe was not counted.");Console.WriteLine("Trusted HTTPS, diagnostic scripts and read-only WebSocket probe: PASS.");
 await browser.CoreWebView2.ExecuteScriptAsync("document.getElementById('checkCamera').click()");if(!await Until("document.getElementById('cameraCheck')?.textContent.includes('Camera permission passed')===true"))throw new Exception("Synthetic camera permission test failed.");await browser.CoreWebView2.ExecuteScriptAsync("document.getElementById('stopCamera').click()");if(!await Until("document.getElementById('testCamera').srcObject===null"))throw new Exception("Camera stop failed.");
 Console.WriteLine("Synthetic camera access and stop: PASS; no physical camera or microphone used.");Console.WriteLine("Physical phone-to-router Wi-Fi traversal still requires the user's phone test.");Environment.ExitCode=0;
 }catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}finally{if(server!=null)server.Dispose();browser.Dispose();Close();}}
}
