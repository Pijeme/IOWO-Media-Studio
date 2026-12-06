using System;
using System.IO;
using System.Web.Script.Serialization;
using Iowo;

internal static class AudioProbe {
    [STAThread] private static int Main(string[] args) {
        try {
            object report=args.Length>=2&&args[0]=="--probe-asio"?AudioDevices.ProbeAsio(args[1],IntPtr.Zero):AudioDevices.Scan();
            string json=new JavaScriptSerializer{MaxJsonLength=8*1024*1024}.Serialize(report);
            Console.OutputEncoding=new System.Text.UTF8Encoding(false);Console.WriteLine(json);return 0;
        }catch(Exception error){Console.Error.WriteLine(error.Message);return 1;}
    }
}
