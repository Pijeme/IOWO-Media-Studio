using System;
using System.IO;
using System.Xml;
using Iowo;
internal static class WifiShareTests {
    private static void Check(bool value,string message){if(!value)throw new Exception(message);Console.WriteLine(message+": PASS");}
    private static string Profile(string auth,string encryption,string key,bool encrypted,bool enterprise){return "<WLANProfile xmlns='http://www.microsoft.com/networking/WLAN/profile/v1'><SSIDConfig><SSID><name>Church &amp; Worship</name></SSID><nonBroadcast>true</nonBroadcast></SSIDConfig><MSM><security><authEncryption><authentication>"+auth+"</authentication><encryption>"+encryption+"</encryption><useOneX>"+(enterprise?"true":"false")+"</useOneX></authEncryption><sharedKey><protected>"+(encrypted?"true":"false")+"</protected><keyMaterial>"+key+"</keyMaterial></sharedKey></security></MSM></WLANProfile>";}
    private static int Main(){try{
        var personal=WifiShare.Parse(Profile("WPA2PSK","AES","synthetic-test-password",false,false));Check(personal.ssid=="Church & Worship"&&personal.password=="synthetic-test-password"&&personal.security=="WPA"&&personal.hidden&&personal.passwordAvailable,"Read selected personal profile and XML-escaped SSID");
        var protectedKey=WifiShare.Parse(Profile("WPA2PSK","AES","encrypted-fixture",true,false));Check(protectedKey.password==""&&!protectedKey.passwordAvailable,"An encrypted key is never mistaken for a joinable Wi-Fi password");
        var open=WifiShare.Parse(Profile("open","none","",true,false));Check(open.security=="nopass"&&open.passwordAvailable,"Open networks need no password");
        var sae=WifiShare.Parse(Profile("WPA3SAE","AES","synthetic-wpa3-password",false,false));Check(sae.security=="SAE"&&!sae.enterprise,"WPA3 personal uses its own QR authentication type");
        var enterprise=WifiShare.Parse(Profile("WPA2","AES","not-shareable",false,true));Check(enterprise.enterprise&&enterprise.password==""&&!enterprise.passwordAvailable,"Enterprise credentials are not shared as a personal password");
        var hex=WifiShare.Parse(Profile("WPA2PSK","AES","synthetic-test-password",false,false).Replace("<name>Church &amp; Worship</name>","<hex>436875726368</hex>"));Check(hex.ssid=="Church","SSID hex profiles decode without using the Windows profile name as the network name");
        bool rejected=false;try{WifiShare.Parse("<!DOCTYPE root [<!ENTITY x SYSTEM 'file:///unreachable'>]><WLANProfile>&x;</WLANProfile>");}catch(XmlException){rejected=true;}Check(rejected,"Profile parsing rejects document types and external entities");
        rejected=false;try{WifiShare.Read("invalid-profile");}catch(ArgumentException){rejected=true;}Check(rejected,"Invalid profile identifiers are rejected before native credential access");
        Console.WriteLine("Wi-Fi tests used synthetic profile XML only; no real saved passwords were read.");return 0;
    }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
