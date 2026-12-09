using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Iowo;
internal static class FacebookLiveTests {
    private static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
    private static void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine(label+": PASS");}
    private static Dictionary<string,object> Map(object value){return Json.Deserialize<Dictionary<string,object>>(Json.Serialize(value));}
    private static int Main(){string folder=Path.Combine(Path.GetTempPath(),"iowo-facebook-test-"+Guid.NewGuid().ToString("N"));try{
        Directory.CreateDirectory(folder);const string secret="test-only-authorized-token-123456789";int viewers=7;string failure="";bool denyComments=false,denyCombined=false;int calls=0;
        Func<string,string,string> transport=(route,token)=>{calls++;Check(token==secret&&!route.Contains(secret)&&!route.Contains("access_token"),"Token is separate from the request URL");if(failure.Length>0)return failure;if(denyCombined&&route.Contains("fields=id,title,status,live_views"))return "{\"error\":{\"code\":100}}";if(denyCombined&&route.EndsWith("fields=live_views"))return "{\"error\":{\"code\":200}}";if(denyCombined&&route.EndsWith("fields=id"))return "{\"id\":\"123456789\"}";if(denyCombined&&route.EndsWith("fields=title"))return "{\"title\":\"Test service\"}";if(denyCombined&&route.EndsWith("fields=status"))return "{\"status\":\"LIVE\"}";if(route.Contains("/comments"))return denyComments?"{\"error\":{\"code\":200,\"message\":\"private details\"}}":"{\"summary\":{\"total_count\":9},\"data\":[{\"message\":\"<b>Church comment</b>\",\"created_time\":\"2026-12-07T12:00:00Z\"}]}";if(route.Contains("/reactions"))return "{\"summary\":{\"total_count\":21}}";return Json.Serialize(new{id="123456789",title="Test service",status="LIVE",live_views=viewers});};
        var client=new FacebookLive(folder,transport);Check(!client.Connected&&!(bool)Map(client.Read())["connected"]&&calls==0,"Offline local production makes no Facebook request");
        bool rejected=false;try{client.Configure("https://untrusted.invalid/12345",secret,false);}catch(ArgumentException){rejected=true;}Check(rejected,"Only numeric Live Video IDs are accepted");
        client.Configure("123456789",secret,false);var first=Map(client.Read());Check((int)first["viewers"]==7&&(int)first["observedPeak"]==7&&(int)first["reactions"]==21&&(int)first["comments"]==9&&((System.Collections.IList)first["recentComments"]).Count==1,"Authorized statistics and recent comments are parsed");Check(!Json.Serialize(first).Contains(secret)&&!File.Exists(Path.Combine(folder,"facebook-live.dat")),"Session-only credentials stay outside files and UI state");
        viewers=2;denyComments=true;var second=Map(client.Read());Check((int)second["observedPeak"]==7&&second["comments"]==null&&((System.Collections.IList)second["recentComments"]).Count==0,"Observed peak is labelled separately and denied metrics remain unavailable");
        denyCombined=true;var partial=Map(client.Read());Check((bool)partial["connected"]&&partial["viewers"]==null&&(string)partial["title"]=="Test service"&&(int)partial["reactions"]==21&&!(bool)partial["commentsAvailable"],"Denied optional viewer and comment fields do not block authorized metadata");denyCombined=false;
        client.Configure("987654321",secret,true);string path=Path.Combine(folder,"facebook-live.dat");Check(!Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains(secret),"Remembered token is protected by Windows DPAPI");var restored=new FacebookLive(folder,transport);Check(restored.Connected&&restored.VideoId=="987654321","Remembered connection restores for the same Windows user");Check((int)Map(restored.Read())["observedPeak"]==2,"New connection does not inherit another video's peak");
        failure="{\"error\":{\"code\":190,\"message\":\""+secret+"\"}}";rejected=false;try{restored.Read();}catch(UnauthorizedAccessException e){rejected=!e.Message.Contains(secret);}Check(rejected,"Expired authorization reports reconnect without echoing token or raw API error");
        failure="{\"error\":{\"code\":613}}";rejected=false;try{restored.Read();}catch(IOException e){rejected=e.Message.Contains("rate limit");}Check(rejected,"Rate limits produce a retryable error");
        client.Disconnect();Check(!client.Connected&&!File.Exists(path),"Disconnect removes remembered credentials");return 0;
    }catch(Exception e){Console.Error.WriteLine(e);return 1;}finally{if(Directory.Exists(folder))foreach(var file in Directory.GetFiles(folder))File.Delete(file);if(Directory.Exists(folder))Directory.Delete(folder);}}
}
