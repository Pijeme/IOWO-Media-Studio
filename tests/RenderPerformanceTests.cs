using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;
internal sealed class RenderPerformanceTests:Form {
    private readonly WebView2 web=new WebView2();private string profile;
    [STAThread] private static int Main(){Application.EnableVisualStyles();Application.Run(new RenderPerformanceTests());return Environment.ExitCode;}
    public RenderPerformanceTests(){Opacity=0;ShowInTaskbar=false;Width=800;Height=600;web.Dock=DockStyle.Fill;Controls.Add(web);Load+=async(s,e)=>await Run();}
    private async Task Run(){try{profile=Path.Combine(Path.GetTempPath(),"iowo-render-perf-"+Guid.NewGuid().ToString("N"));var environment=await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null,profile);await web.EnsureCoreWebView2Async(environment);web.CoreWebView2.NavigateToString("<!doctype html><html><body>Isolated rendering benchmark</body></html>");await Task.Delay(200);string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));Console.WriteLine(await web.CoreWebView2.ExecuteScriptAsync(File.ReadAllText(Path.Combine(root,"tests","render-performance-checks.js"))));Environment.ExitCode=0;}catch(Exception error){Console.Error.WriteLine(error);Environment.ExitCode=1;}Close();}
    protected override void OnFormClosed(FormClosedEventArgs e){web.Dispose();base.OnFormClosed(e);try{if(profile!=null&&Path.GetFileName(profile).StartsWith("iowo-render-perf-",StringComparison.Ordinal))Directory.Delete(profile,true);}catch(IOException){}}
}
