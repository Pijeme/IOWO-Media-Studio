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
        private static string Post(string route,string body,string token){
            if(route!="activate"&&route!="status"&&route!="deactivate"&&route!="lyrics/manifest"&&route!="lyrics/download"&&route!="setlists/list"&&route!="setlists/save"&&route!="lyrics/submit"&&route!="lyrics/submission-status")throw new InvalidOperationException("Unsupported account request.");
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var request=(HttpWebRequest)WebRequest.Create(BaseUrl+route);request.Method="POST";request.AllowAutoRedirect=false;request.Timeout=15000;request.ReadWriteTimeout=15000;request.ContentType="application/json";if(!String.IsNullOrEmpty(token))request.Headers[HttpRequestHeader.Authorization]="Bearer "+token;
            var bytes=Encoding.UTF8.GetBytes(body);request.ContentLength=bytes.Length;using(var stream=request.GetRequestStream())stream.Write(bytes,0,bytes.Length);
            HttpWebResponse received;try{received=(HttpWebResponse)request.GetResponse();}catch(WebException error){var conflict=error.Response as HttpWebResponse;if(conflict==null||conflict.StatusCode!=HttpStatusCode.Conflict)throw;received=conflict;}
            using(var response=received){if(response.ContentLength>8*1048576)throw new InvalidDataException("Account response is too large.");using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){var text=new StringBuilder();var buffer=new char[4096];int count;while((count=reader.Read(buffer,0,buffer.Length))>0){if(text.Length+count>8*1048576)throw new InvalidDataException("Account response is too large.");text.Append(buffer,0,count);}return text.ToString();}}
        }
        private static Dictionary<string,object> Object(object value){var obj=value as Dictionary<string,object>;if(obj==null)throw new InvalidDataException("Invalid account response.");return obj;}
        private static string Text(Dictionary<string,object> obj,string key){object value;if(!obj.TryGetValue(key,out value)||!(value is string)||String.IsNullOrWhiteSpace((string)value))throw new InvalidDataException("Incomplete account response.");return (string)value;}
        private Dictionary<string,object> Load(){if(!File.Exists(path))return null;var protectedData=File.ReadAllBytes(path);if(protectedData.Length>1048576)throw new InvalidDataException("Account file is too large.");var raw=ProtectedData.Unprotect(protectedData,null,DataProtectionScope.CurrentUser);try{return Object(Json().DeserializeObject(Encoding.UTF8.GetString(raw)));}finally{Array.Clear(raw,0,raw.Length);}}
        public string AccountName(){var saved=Load();return saved==null?null:Text(Object(saved["profile"]),"username");}
        public string AccountId(){var saved=Load();if(saved==null)throw new InvalidOperationException("Connect a church account first.");return Text(Object(saved["profile"]),"account_id");}
        public Dictionary<string,object> Request(string route,object value){if(route!="setlists/list"&&route!="setlists/save"&&route!="lyrics/submit"&&route!="lyrics/submission-status")throw new ArgumentException("Unsupported sync operation.");var saved=Load();if(saved==null)throw new InvalidOperationException("Connect a church account first.");return Object(Json().DeserializeObject(transport(route,Json().Serialize(value),Text(saved,"token"))));}
        public CloudSnapshot DownloadSongs(IDictionary<string,string> known,Action<int,int> progress=null){Check();var saved=Load();string token=Text(saved,"token"),accountId=Text(Object(saved["profile"]),"account_id");var languages=new[]{"Cebuano","English","Tagalog"};string request=Json().Serialize(new{languages});var catalog=CloudCatalog.Parse(transport("lyrics/manifest",request,token),languages);var batches=catalog.Batches(known);var downloaded=new List<Dictionary<string,object>>();int total=batches.Sum(batch=>batch.Length);if(progress!=null)progress(0,total);foreach(var batch in batches){var refs=batch.Select(song=>new{song_id=song.Id,revision=song.Revision}).ToArray();string response=transport("lyrics/download",Json().Serialize(new{languages,songs=refs}),token);downloaded.AddRange(CloudCatalog.ValidateBatch(response,batch));if(progress!=null)progress(downloaded.Count,total);}var verified=CloudCatalog.Parse(transport("lyrics/manifest",request,token),languages);if(!catalog.Matches(verified))throw new InvalidDataException("The online catalog changed during download. Please retry.");if(AccountId()!=accountId)throw new InvalidOperationException("Account changed during download.");return new CloudSnapshot{AccountId=accountId,Catalog=catalog,Downloaded=downloaded.ToArray()};}
        public void Activate(string username,string password,string deviceName){
            if(File.Exists(path))throw new InvalidOperationException("A church account is already connected on this computer.");
            if(String.IsNullOrWhiteSpace(username)||String.IsNullOrEmpty(password))throw new ArgumentException("Enter the account username and password.");
            var response=Object(Json().DeserializeObject(transport("activate",Json().Serialize(new{username=username.Trim(),password,device_name=deviceName}),null)));object ok;if(!response.TryGetValue("ok",out ok)||!(ok is bool)||(bool)ok==false)throw new InvalidDataException("Account activation failed.");
            string token=Text(response,"token"),device=Text(response,"device_id");object profileValue;if(!response.TryGetValue("profile",out profileValue))throw new InvalidDataException("Incomplete account response.");var profile=Object(profileValue);Text(profile,"username");Text(profile,"account_id");
            byte[] raw=Encoding.UTF8.GetBytes(Json().Serialize(new{token,device_id=device,profile}));try{var encrypted=ProtectedData.Protect(raw,null,DataProtectionScope.CurrentUser);Directory.CreateDirectory(Path.GetDirectoryName(path));using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))file.Write(encrypted,0,encrypted.Length);}finally{Array.Clear(raw,0,raw.Length);}
        }
        public string Check(){var saved=Load();if(saved==null)throw new InvalidOperationException("Connect a church account first.");string token=Text(saved,"token");var response=Object(Json().DeserializeObject(transport("status","{}",token)));object ok;if(!response.TryGetValue("ok",out ok)||!(ok is bool)||(bool)ok==false)throw new InvalidDataException("Account status was not confirmed.");var profile=Object(response["profile"]);if(Text(response,"device_id")!=Text(saved,"device_id")||Text(profile,"account_id")!=Text(Object(saved["profile"]),"account_id"))throw new InvalidDataException("The server returned a different account or device.");return Text(profile,"username");}
        public string OnlineSongCounts(){var saved=Load();if(saved==null)throw new InvalidOperationException("Connect a church account first.");var languages=new[]{"Cebuano","English","Tagalog"};string result=transport("lyrics/manifest",Json().Serialize(new{languages}),Text(saved,"token"));var manifest=CloudCatalog.Parse(result,languages);var counts=new int[languages.Length];foreach(var song in manifest.Songs){int index=Array.IndexOf(languages,song.Language);counts[index]++;}return "Online songs: "+counts[0]+" Cebuano, "+counts[1]+" English, "+counts[2]+" Tagalog. Use Download online songs to update the offline library.";}
        public void Disconnect(){var saved=Load();if(saved==null)throw new InvalidOperationException("No account is connected.");Dictionary<string,object> response;try{response=Object(Json().DeserializeObject(transport("deactivate","{}",Text(saved,"token"))));}catch(WebException error){var http=error.Response as HttpWebResponse;if(http==null||http.StatusCode!=HttpStatusCode.Unauthorized)throw;http.Dispose();File.Delete(path);return;}object ok;if(!response.TryGetValue("ok",out ok)||!(ok is bool)||(bool)ok==false)throw new InvalidDataException("Account disconnection was not confirmed.");File.Delete(path);}
    }
}
