using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Linq;

namespace Iowo {
    // Credentials are supplied through a native dialog; only a DPAPI-protected device token is stored.
    internal sealed class ChurchAccount {
        private const string BaseUrl="https://iowod4tool.coresite.pro/api/v1/media-studio/";
        private readonly string path;
        private readonly Func<string,string,string,string> transport;
        private static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=8*1048576};}
        public ChurchAccount(string folder,Func<string,string,string,string> request=null){path=Path.Combine(folder,"church-account.dat");transport=request??Post;}
        private static string Post(string route,string body,string token){return PostWithTimeout(route,body,token,15000);}
        private static string PostWithTimeout(string route,string body,string token,int timeoutMs){
            if(route!="activate"&&route!="activate-code"&&route!="status"&&route!="deactivate"&&route!="lyrics/manifest"&&route!="lyrics/download"&&route!="setlists/list"&&route!="setlists/save"&&route!="lyrics/submit"&&route!="lyrics/submission-status"&&route!="lyrics/auto-upload"&&route!="workspace/list"&&route!="workspace/save")throw new InvalidOperationException("Unsupported account request.");
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var request=(HttpWebRequest)WebRequest.Create(BaseUrl+route);request.Method="POST";request.AllowAutoRedirect=false;request.Timeout=timeoutMs;request.ReadWriteTimeout=timeoutMs;request.ContentType="application/json";if(!String.IsNullOrEmpty(token))request.Headers[HttpRequestHeader.Authorization]="Bearer "+token;
            var bytes=Encoding.UTF8.GetBytes(body);request.ContentLength=bytes.Length;using(var stream=request.GetRequestStream())stream.Write(bytes,0,bytes.Length);
            HttpWebResponse received;try{received=(HttpWebResponse)request.GetResponse();}catch(WebException error){var conflict=error.Response as HttpWebResponse;if(conflict==null||conflict.StatusCode!=HttpStatusCode.Conflict)throw;received=conflict;}
            using(var response=received){if(response.ContentLength>8*1048576)throw new InvalidDataException("Account response is too large.");using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){var text=new StringBuilder();var buffer=new char[4096];int count;while((count=reader.Read(buffer,0,buffer.Length))>0){if(text.Length+count>8*1048576)throw new InvalidDataException("Account response is too large.");text.Append(buffer,0,count);}return text.ToString();}}
        }
        private static Dictionary<string,object> Object(object value){var obj=value as Dictionary<string,object>;if(obj==null)throw new InvalidDataException("Invalid account response.");return obj;}
        private static string Text(Dictionary<string,object> obj,string key){object value;if(!obj.TryGetValue(key,out value)||!(value is string)||String.IsNullOrWhiteSpace((string)value))throw new InvalidDataException("Incomplete account response.");return (string)value;}
        private Dictionary<string,object> Load(){if(!File.Exists(path))return null;var protectedData=File.ReadAllBytes(path);if(protectedData.Length>1048576)throw new InvalidDataException("Account file is too large.");var raw=ProtectedData.Unprotect(protectedData,null,DataProtectionScope.CurrentUser);try{return Object(Json().DeserializeObject(Encoding.UTF8.GetString(raw)));}finally{Array.Clear(raw,0,raw.Length);}}
        private static string Optional(Dictionary<string,object> obj,string key){object value;return obj.TryGetValue(key,out value)?Convert.ToString(value):"";}
        private static long UnixNow(){return (long)(DateTime.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;}
        private static string HexHash(string value){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-","").ToLowerInvariant();}
        private static string Binding(){string machine=Convert.ToString(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography","MachineGuid",null));if(String.IsNullOrWhiteSpace(machine))throw new InvalidOperationException("Windows device identity is unavailable.");return HexHash(machine+"|"+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value);}
        private static void StoreProtected(string destination,object value){
            byte[] raw=Encoding.UTF8.GetBytes(Json().Serialize(value));string temporary=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{Directory.CreateDirectory(Path.GetDirectoryName(destination));File.WriteAllBytes(temporary,ProtectedData.Protect(raw,null,DataProtectionScope.CurrentUser));if(File.Exists(destination))File.Replace(temporary,destination,null);else File.Move(temporary,destination);}
            finally{Array.Clear(raw,0,raw.Length);if(File.Exists(temporary))File.Delete(temporary);}
        }
        private static Dictionary<string,object> ReadProtected(string file){
            if(!File.Exists(file))return null;var bytes=File.ReadAllBytes(file);if(bytes.Length>1048576)throw new InvalidDataException("Invalid activation record.");var raw=ProtectedData.Unprotect(bytes,null,DataProtectionScope.CurrentUser);try{return Object(Json().DeserializeObject(Encoding.UTF8.GetString(raw)));}finally{Array.Clear(raw,0,raw.Length);}
        }
        private long VerifyLicense(Dictionary<string,object> saved){
            var license=Object(saved["license"]);var profile=Object(saved["profile"]);byte[] payload=Convert.FromBase64String(Text(license,"payload")),signature=Convert.FromBase64String(Text(license,"signature"));
            using(var rsa=new RSACryptoServiceProvider(new CspParameters(24))){rsa.PersistKeyInCsp=false;rsa.ImportParameters(new RSAParameters{Modulus=Convert.FromBase64String(Text(license,"modulus")),Exponent=Convert.FromBase64String(Text(license,"exponent"))});if(!rsa.VerifyData(payload,CryptoConfig.MapNameToOID("SHA256"),signature))throw new InvalidDataException("License signature is invalid.");}
            var data=Object(Json().DeserializeObject(Encoding.UTF8.GetString(payload)));if(Convert.ToInt32(data["v"])!=1||Text(data,"kind")!="external"||Text(data,"account_id")!=Text(profile,"account_id")||Text(data,"device_id")!=Text(saved,"device_id")||Text(data,"binding")!=Binding())throw new InvalidDataException("License is not assigned to this Windows user and computer.");
            long issued=Convert.ToInt64(data["issued"]),expires=Convert.ToInt64(data["expires"]),now=UnixNow();if(expires<=issued||now<issued-300)throw new InvalidDataException("Check the Windows date and time.");
            return expires;
        }
        public bool IsExternal(){var saved=Load();return saved!=null&&Optional(Object(saved["profile"]),"kind")=="external";}
        public bool SupportEligible(){try{var saved=Load();if(saved==null)return false;var profile=Object(saved["profile"]);return Optional(profile,"kind")!="external"&&!String.Equals(Text(profile,"username"),"pijeme",StringComparison.OrdinalIgnoreCase);}catch{return false;}}
        public string DisplayName(){var saved=Load();if(saved==null)return "";var profile=Object(saved["profile"]);return Optional(profile,"name").Length>0?Optional(profile,"name"):Text(profile,"username");}
        public bool LocalAccess(out string reason,out long expires,bool recordClock=true){
            reason="Activate Media Studio using an IOWO account or an activation code.";expires=0;
            try{var saved=Load();if(saved==null)return false;var profile=Object(saved["profile"]);Text(profile,"account_id");Text(saved,"token");Text(saved,"device_id");
                if(Optional(profile,"kind")!="external"){if(Optional(saved,"revoked")=="True"){reason="This IOWO device was deactivated. Reconnect an authorized account.";return false;}reason="";return true;}
                expires=VerifyLicense(saved);long now=UnixNow();if(now>=expires){reason="Your license has expired. Enter a renewal code to continue. Your saved workspace is retained.";return false;}
                string clock=path+".clock";var prior=ReadProtected(clock);if(prior!=null&&Optional(prior,"account_id")==Text(profile,"account_id")&&now+300<Convert.ToInt64(prior["last"])){reason="The Windows clock moved backwards. Correct the date and time before opening Studio.";return false;}
                if(recordClock){long last=prior!=null&&Optional(prior,"account_id")==Text(profile,"account_id")?Convert.ToInt64(prior["last"]):now;StoreProtected(clock,new{account_id=Text(profile,"account_id"),last=Math.Max(last,now)});}
                reason="";return true;
            }catch{reason="The saved activation could not be verified. Correct the system date or contact the administrator.";return false;}
        }
        public void ActivateCode(string code,string deviceName){
            if(String.IsNullOrWhiteSpace(code))throw new ArgumentException("Enter an activation or renewal code.");
            string binding=Binding(),digest=HexHash(code.Trim().ToUpperInvariant().Replace("-","")),pending=path+".pending-code";
            var previous=ReadProtected(pending);string nonce=previous!=null&&Optional(previous,"digest")==digest?Text(previous,"nonce"):Guid.NewGuid().ToString("N");
            StoreProtected(pending,new{digest,nonce});
            var response=Object(Json().DeserializeObject(transport("activate-code",Json().Serialize(new{code=code.Trim(),device_name=deviceName,binding,nonce}),null)));
            object ok;if(!response.TryGetValue("ok",out ok)||!(ok is bool)||!(bool)ok)throw new InvalidOperationException(Optional(response,"error").Length>0?Optional(response,"error"):"Activation code was not accepted.");
            var profile=Object(response["profile"]);var license=Object(response["license"]);var saved=new Dictionary<string,object>{{"token",Text(response,"token")},{"device_id",Text(response,"device_id")},{"profile",profile},{"license",license}};
            if(Optional(profile,"kind")!="external"||VerifyLicense(saved)<=UnixNow())throw new InvalidDataException("The server returned an invalid or expired license.");
            // The public key is received over authenticated HTTPS on initial activation; renewals pin that key.
            Dictionary<string,object> old=null;try{old=Load();}catch{}
            if(old!=null&&old.ContainsKey("license")){var pinned=Object(old["license"]);if(Text(pinned,"modulus")!=Text(license,"modulus")||Text(pinned,"exponent")!=Text(license,"exponent"))throw new InvalidDataException("The license signing key changed. Contact the developer.");}
            StoreProtected(path,saved);if(File.Exists(pending))File.Delete(pending);
        }
        public string AccountName(){var saved=Load();return saved==null?null:Text(Object(saved["profile"]),"username");}
        public string AccountId(){var saved=Load();if(saved==null)throw new InvalidOperationException("Connect a church account first.");return Text(Object(saved["profile"]),"account_id");}
        public Dictionary<string,object> Request(string route,object value){if(route!="setlists/list"&&route!="setlists/save"&&route!="lyrics/submit"&&route!="lyrics/submission-status"&&route!="lyrics/auto-upload"&&route!="workspace/list"&&route!="workspace/save")throw new ArgumentException("Unsupported sync operation.");var saved=Load();if(saved==null)throw new InvalidOperationException("Connect a church account first.");return Object(Json().DeserializeObject(transport(route,Json().Serialize(value),Text(saved,"token"))));}
        public Dictionary<string,object> RequestFast(string route,object value,int timeoutMs=4500){if(route!="status"&&route!="setlists/list"&&route!="setlists/save"&&route!="lyrics/submit"&&route!="lyrics/submission-status"&&route!="lyrics/auto-upload"&&route!="workspace/list"&&route!="workspace/save")throw new ArgumentException("Unsupported sync operation.");var saved=Load();if(saved==null)throw new InvalidOperationException("Connect a church account first.");string raw=transport==Post?PostWithTimeout(route,Json().Serialize(value),Text(saved,"token"),timeoutMs):transport(route,Json().Serialize(value),Text(saved,"token"));return Object(Json().DeserializeObject(raw));}
        public CloudSnapshot DownloadSongsFast(IDictionary<string,string> known,int timeoutMs=12000,Action<int,int> progress=null){
            var saved=Load();if(saved==null)throw new InvalidOperationException("Connect a church account first.");
            string token=Text(saved,"token"),accountId=Text(Object(saved["profile"]),"account_id");
            Func<string,string,string> call=(route,body)=>transport==Post?PostWithTimeout(route,body,token,timeoutMs):transport(route,body,token);
            var languages=new[]{"Cebuano","English","Tagalog"};string request=Json().Serialize(new{languages});
            var catalog=CloudCatalog.Parse(call("lyrics/manifest",request),languages);
            var batches=catalog.Batches(known);var downloaded=new List<Dictionary<string,object>>();int total=batches.Sum(batch=>batch.Length);
            if(progress!=null)progress(0,total);
            foreach(var batch in batches){var refs=batch.Select(song=>new{song_id=song.Id,revision=song.Revision}).ToArray();string response=call("lyrics/download",Json().Serialize(new{languages,songs=refs}));downloaded.AddRange(CloudCatalog.ValidateBatch(response,batch));if(progress!=null)progress(downloaded.Count,total);}
            if(AccountId()!=accountId)throw new InvalidOperationException("Account changed during download.");
            return new CloudSnapshot{AccountId=accountId,Catalog=catalog,Downloaded=downloaded.ToArray()};
        }
        public CloudSnapshot DownloadSongs(IDictionary<string,string> known,Action<int,int> progress=null){Check();var saved=Load();string token=Text(saved,"token"),accountId=Text(Object(saved["profile"]),"account_id");var languages=new[]{"Cebuano","English","Tagalog"};string request=Json().Serialize(new{languages});var catalog=CloudCatalog.Parse(transport("lyrics/manifest",request,token),languages);var batches=catalog.Batches(known);var downloaded=new List<Dictionary<string,object>>();int total=batches.Sum(batch=>batch.Length);if(progress!=null)progress(0,total);foreach(var batch in batches){var refs=batch.Select(song=>new{song_id=song.Id,revision=song.Revision}).ToArray();string response=transport("lyrics/download",Json().Serialize(new{languages,songs=refs}),token);downloaded.AddRange(CloudCatalog.ValidateBatch(response,batch));if(progress!=null)progress(downloaded.Count,total);}var verified=CloudCatalog.Parse(transport("lyrics/manifest",request,token),languages);if(!catalog.Matches(verified))throw new InvalidDataException("The online catalog changed during download. Please retry.");if(AccountId()!=accountId)throw new InvalidOperationException("Account changed during download.");return new CloudSnapshot{AccountId=accountId,Catalog=catalog,Downloaded=downloaded.ToArray()};}
        public void Activate(string username,string password,string deviceName,bool replace=false){
            if(File.Exists(path)&&!replace)throw new InvalidOperationException("A church account is already connected on this computer.");
            if(String.IsNullOrWhiteSpace(username)||String.IsNullOrEmpty(password))throw new ArgumentException("Enter the account username and password.");
            var response=Object(Json().DeserializeObject(transport("activate",Json().Serialize(new{username=username.Trim(),password,device_name=deviceName}),null)));object ok;if(!response.TryGetValue("ok",out ok)||!(ok is bool)||(bool)ok==false)throw new InvalidDataException("Account activation failed.");
            string token=Text(response,"token"),device=Text(response,"device_id");object profileValue;if(!response.TryGetValue("profile",out profileValue))throw new InvalidDataException("Incomplete account response.");var profile=Object(profileValue);Text(profile,"username");Text(profile,"account_id");
            StoreProtected(path,new{token,device_id=device,profile});
        }
        public string Check(){var saved=Load();if(saved==null)throw new InvalidOperationException("Connect a church account first.");string token=Text(saved,"token");Dictionary<string,object> response;try{response=Object(Json().DeserializeObject(transport("status","{}",token)));}catch(WebException ex){var http=ex.Response as HttpWebResponse;if(http!=null&&http.StatusCode==HttpStatusCode.Unauthorized&&Optional(Object(saved["profile"]),"kind")!="external"){saved["revoked"]=true;StoreProtected(path,saved);}throw;}object ok;if(!response.TryGetValue("ok",out ok)||!(ok is bool)||(bool)ok==false)throw new InvalidDataException("Account status was not confirmed.");var profile=Object(response["profile"]);if(Text(response,"device_id")!=Text(saved,"device_id")||Text(profile,"account_id")!=Text(Object(saved["profile"]),"account_id"))throw new InvalidDataException("The server returned a different account or device.");return Text(profile,"username");}
        public string OnlineSongCounts(){var saved=Load();if(saved==null)throw new InvalidOperationException("Connect a church account first.");var languages=new[]{"Cebuano","English","Tagalog"};string result=transport("lyrics/manifest",Json().Serialize(new{languages}),Text(saved,"token"));var manifest=CloudCatalog.Parse(result,languages);var counts=new int[languages.Length];foreach(var song in manifest.Songs){int index=Array.IndexOf(languages,song.Language);counts[index]++;}return "Online songs: "+counts[0]+" Cebuano, "+counts[1]+" English, "+counts[2]+" Tagalog. Use Download online songs to update the offline library.";}
        public void Disconnect(){var saved=Load();if(saved==null)throw new InvalidOperationException("No account is connected.");Dictionary<string,object> response;try{response=Object(Json().DeserializeObject(transport("deactivate","{}",Text(saved,"token"))));}catch(WebException error){var http=error.Response as HttpWebResponse;if(http==null||http.StatusCode!=HttpStatusCode.Unauthorized)throw;http.Dispose();File.Delete(path);return;}object ok;if(!response.TryGetValue("ok",out ok)||!(ok is bool)||(bool)ok==false)throw new InvalidDataException("Account disconnection was not confirmed.");File.Delete(path);}
    }
}
