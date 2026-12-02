using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Iowo;
internal static class SplashTests {
    [STAThread] private static int Main(){try{Application.EnableVisualStyles();string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));using(var splash=new SplashForm(root)){splash.ShowInTaskbar=false;splash.Opacity=0;splash.Show();splash.Report(1,"User settings loaded");if(splash.Stage!=1)throw new Exception("Settings stage was not recorded.");splash.Report(4,"Song library prepared");splash.Report(2,"Older event");if(splash.Stage!=4)throw new Exception("Progress moved backwards.");using(var image=new Bitmap(splash.Width,splash.Height)){splash.DrawToBitmap(image,new Rectangle(0,0,image.Width,image.Height));image.Save(Path.Combine(root,"build","splash-test.png"));}splash.Report(6,"Studio ready");if(splash.Stage!=6)throw new Exception("Ready stage was not recorded.");splash.Close();}Console.WriteLine("Splash artwork, completed startup stages and progress: PASS");return 0;}catch(Exception error){Console.Error.WriteLine("FAIL "+error);return 1;}}
}
