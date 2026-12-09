using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Iowo;
internal sealed class SplashStartupTests : Form {
    private StudioForm app;private SplashForm splash;private string sandbox;
    [STAThread] private static int Main(){Application.EnableVisualStyles();Application.Run(new SplashStartupTests());return Environment.ExitCode;}
    public SplashStartupTests(){Opacity=0;ShowInTaskbar=false;Load+=async(s,e)=>await Run();}
    private async Task Run(){try{string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));sandbox=Path.Combine(Path.GetTempPath(),"iowo-splash-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(Path.Combine(sandbox,"web"));Directory.CreateDirectory(Path.Combine(sandbox,".state"));foreach(string file in Directory.GetFiles(Path.Combine(root,"web")))File.Copy(file,Path.Combine(sandbox,"web",Path.GetFileName(file)));File.WriteAllText(Path.Combine(sandbox,".state","network.json"),"invalid json");
        splash=new SplashForm(sandbox,0){Opacity=0,ShowInTaskbar=false};splash.Show();app=new StudioForm(sandbox,false,false,splash){Opacity=0,ShowInTaskbar=false,WindowState=FormWindowState.Minimized};if(splash.Stage<4)throw new Exception("Local preparation stages did not complete.");app.Show();for(int i=0;i<80&&!splash.IsDisposed;i++)await Task.Delay(100);if(!splash.IsDisposed||splash.Stage!=6)throw new Exception("Splash did not close when the desktop became ready.");if(!File.Exists(Path.Combine(sandbox,".state","songs.db")))throw new Exception("Local library was not prepared.");Console.WriteLine("Real startup advances and closes splash despite network configuration error: PASS");Environment.ExitCode=0;Close();
    }catch(Exception error){Console.Error.WriteLine("FAIL "+error);Environment.ExitCode=1;Close();}}
    protected override void OnFormClosed(FormClosedEventArgs e){if(app!=null)app.Close();if(splash!=null&&!splash.IsDisposed)splash.Close();base.OnFormClosed(e);try{if(!String.IsNullOrEmpty(sandbox)&&Path.GetFileName(sandbox).StartsWith("iowo-splash-test-",StringComparison.Ordinal))Directory.Delete(sandbox,true);}catch(IOException){}}
}
