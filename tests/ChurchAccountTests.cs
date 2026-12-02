using System;
using System.IO;
using Iowo;
internal static class ChurchAccountTests {
    private static void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine(label+": PASS");}
    private static int Main(){string folder=Path.Combine(Path.GetTempPath(),"iowo-account-test-"+Guid.NewGuid().ToString("N"));try{
        Directory.CreateDirectory(folder);string token="example-test-token-do-not-use",password="example-password-do-not-use";bool failDisconnect=false;
        Func<string,string,string,string> fake=(route,body,credential)=>{if(route=="activate")return "{\"ok\":true,\"token\":\""+token+"\",\"device_id\":\"test-device\",\"profile\":{\"username\":\"test-user\",\"account_id\":\"test-id\"}}";if(credential!=token)throw new Exception("Incorrect token.");if(route=="deactivate"&&failDisconnect)throw new IOException("offline");if(route=="deactivate")return "{\"ok\":true}";if(route=="lyrics/manifest")return "{\"schema_version\":1,\"catalog_revision\":\""+new string('a',64)+"\",\"languages\":[\"Cebuano\",\"English\",\"Tagalog\"],\"counts\":{\"Cebuano\":0,\"English\":0,\"Tagalog\":0},\"songs\":[]}";return "{\"ok\":true,\"device_id\":\"test-device\",\"profile\":{\"username\":\"test-user\",\"account_id\":\"test-id\"}}";};
        var account=new ChurchAccount(folder,fake);Check(account.AccountName()==null,"No saved account initially");account.Activate("test-user",password,"test-laptop");var bytes=File.ReadAllBytes(Path.Combine(folder,"church-account.dat"));string stored=System.Text.Encoding.UTF8.GetString(bytes);Check(!stored.Contains(token)&&!stored.Contains(password),"Saved account is protected and excludes the password");Check(account.AccountName()=="test-user"&&account.Check()=="test-user","Protected token reloads for status checks");
        Check(account.OnlineSongCounts().Contains("0 Cebuano")&&account.OnlineSongCounts().Contains("Download is not available"),"Online manifest reports counts without changing local songs");
        bool refused=false;try{account.Activate("other",password,"test-laptop");}catch(InvalidOperationException){refused=true;}Check(refused&&account.AccountName()=="test-user","Existing account is not silently replaced");
        failDisconnect=true;try{account.Disconnect();}catch(IOException){}Check(account.AccountName()=="test-user","Offline disconnect retains the device token");failDisconnect=false;account.Disconnect();Check(account.AccountName()==null,"Confirmed disconnect removes the saved token");return 0;
    }catch(Exception error){Console.Error.WriteLine("FAIL "+error.Message);return 1;}finally{try{Directory.Delete(folder,true);}catch{}}}
}
