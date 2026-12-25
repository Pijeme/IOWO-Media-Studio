using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;

namespace Iowo {
    internal sealed partial class StudioForm {
        private string sermonCancelFile;
        private Process nativePowerPoint;
        private readonly List<Process> nativeRetiring=new List<Process>();
        private string nativeSessionFolder,nativeSessionId,nativeStatus;
        private Timer nativeSlideTimer;
        private MemoryMappedFile nativeMapping;
        private MemoryMappedViewAccessor nativeView;
        private CoreWebView2SharedBuffer nativeShared;
        private readonly List<CoreWebView2SharedBuffer> nativeBuffers=new List<CoreWebView2SharedBuffer>();
        private readonly Dictionary<string,CoreWebView2SharedBuffer> nativeBufferSessions=new Dictionary<string,CoreWebView2SharedBuffer>();
        private readonly byte[] nativePixels=new byte[1280*720*4];
        private int nativeSequence;
        private long nativeCommandSequence;
        private bool nativeBusy;
        internal Func<string> SelectSermonFile;
        private SermonLibrary Sermons(){
            string state=Path.Combine(root,".state"),legacy=Path.Combine(state,"sermons","sermons.db"),account=Songs().WorkAccount;
            if(account.Length==0)return new SermonLibrary(legacy);
            string key;using(var sha=SHA256.Create())key=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(account))).Replace("-","");
            string folder=Path.Combine(state,"accounts",key),destination=Path.Combine(folder,"sermons.db"),owner=Path.Combine(state,"workspace-owner.txt");
            Directory.CreateDirectory(folder);
            if(!File.Exists(destination)&&File.Exists(legacy)&&File.Exists(owner)&&File.ReadAllText(owner).Trim()==key)new SermonLibrary(legacy).Backup(destination);
            return new SermonLibrary(destination);
        }
        private void PostSermon(){var db=Sermons();Post(new{type="sermonData",lists=db.Records("verse_lists"),presets=db.Records("presets"),presentations=db.Records("presentations"),notes=db.Records("notes"),settings=db.Records("settings")});}
        private async Task<bool> HandleSermonMessage(Dictionary<string,object> m){
            string type=Json.Text(m,"type");if(type=="nativeSlideAck"){if(Json.Text(m,"session")==nativeSessionId)nativeBusy=false;return true;}
            if(type=="nativeSlideRelease"){string released=Json.Text(m,"session");CoreWebView2SharedBuffer old;if(nativeBufferSessions.TryGetValue(released,out old)){nativeBufferSessions.Remove(released);nativeBuffers.Remove(old);old.Dispose();}return true;}
            if(type=="sermonNativeStop"){StopNativePowerPoint();return true;}
            if(type=="sermonNativeCommand"){if(nativePowerPoint!=null&&!nativePowerPoint.HasExited){string action=Json.Text(m,"action");if(Array.IndexOf(new[]{"next","previous","slide","pause","play","restart"},action)>=0)WriteNativeCommand(action,m.ContainsKey("slide")?Convert.ToInt32(m["slide"]):0);}return true;}
            if(type=="sermonNativeStart"){StartNativePowerPoint(Json.Text(m,"id"));return true;}
            if(type=="sermonInit"){PostSermon();return true;}
            if(type=="sermonSave"||type=="sermonDelete"){string table=Json.Text(m,"table"),recordId=Json.Text(m,"id");if(type=="sermonSave")Sermons().Put(table,recordId,m["value"]);else Sermons().Remove(table,recordId);PostSermon();return true;}
            if(type=="sermonCancel"){if(sermonCancelFile!=null)File.WriteAllText(sermonCancelFile,"cancel");return true;}
            if(type=="sermonBackup"){using(var picker=new SaveFileDialog{Title="Back up sermon preparation",Filter="SQLite database|*.db",FileName="IOWO-sermons-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".db"})if(picker.ShowDialog(this)==DialogResult.OK){Sermons().Backup(picker.FileName);Post(new{type="sermonStatus",message="Sermon backup saved."});}return true;}
            if(type!="sermonImport"&&type!="sermonRescan")return false;
            if(sermonCancelFile!=null)throw new InvalidOperationException("Wait for the current presentation scan or cancel it.");
            string source=null;
            if(type=="sermonRescan"){
                string wanted=Json.Text(m,"id");var serializer=new JavaScriptSerializer{MaxJsonLength=16*1024*1024};foreach(object record in Sermons().Records("presentations")){var row=serializer.Deserialize<Dictionary<string,object>>(serializer.Serialize(record));if(Json.Text(row,"id")==wanted)source=Json.Text((Dictionary<string,object>)row["value"],"source");}
                if(String.IsNullOrEmpty(source)||!File.Exists(source))throw new IOException("The saved presentation copy is missing. Import the original again.");
            }else if(m.ContainsKey("uploadedPath"))source=Json.Text(m,"uploadedPath");else if(SelectSermonFile!=null)source=SelectSermonFile();else using(var picker=new OpenFileDialog{Title="Import sermon presentation or image",Filter="Presentations and images|*.pptx;*.ppt;*.pdf;*.png;*.jpg;*.jpeg|PowerPoint|*.pptx;*.ppt|PDF|*.pdf|Images|*.png;*.jpg;*.jpeg",CheckFileExists=true})if(picker.ShowDialog(this)==DialogResult.OK)source=picker.FileName;
            if(String.IsNullOrEmpty(source)){Post(new{type="sermonStatus",message="Import cancelled."});return true;}
            string input=Path.GetFullPath(source),id;using(var hash=SHA256.Create())using(var stream=File.OpenRead(input))id=BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
            string folder=Path.Combine(root,".state","render","sermons",id),cancel=Path.Combine(root,".state","sermons","cancel-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);sermonCancelFile=cancel;Post(new{type="sermonProgress",running=true,message="Preparing import…"});
            try{
                string script=Path.Combine(root,"scripts","Import-Sermon.ps1"),args="-NoProfile -ExecutionPolicy Bypass -File "+QuoteArgument(script)+" -InputFile "+QuoteArgument(input)+" -OutputFolder "+QuoteArgument(folder)+" -CancelFile "+QuoteArgument(cancel);
                if(type=="sermonRescan"&&m.ContainsKey("slide"))args+=" -OnlySlide "+Math.Max(0,Convert.ToInt32(m["slide"]));
                await Task.Run(()=>{
                    using(var process=new Process{StartInfo=new ProcessStartInfo("powershell.exe",args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8}}){
                        process.OutputDataReceived+=(s,e)=>{if(e.Data==null||closing)return;try{var value=new JavaScriptSerializer().DeserializeObject(e.Data);BeginInvoke((Action)(()=>Post(new{type="sermonProgress",running=true,progress=value})));}catch{}};
                        process.Start();process.BeginOutputReadLine();var errors=process.StandardError.ReadToEndAsync();if(!process.WaitForExit(15*60*1000)){try{process.Kill();}catch{}throw new IOException("Import exceeded 15 minutes. Try fewer slides.");}process.WaitForExit();string detail=errors.Result;if(process.ExitCode!=0)throw new IOException(File.Exists(cancel)?"Scan cancelled. The existing live output and saved presentation remain unchanged.":"Presentation import failed: "+detail.Substring(0,Math.Min(900,detail.Length)));
                    }
                });
                if(File.Exists(cancel))throw new IOException("Scan cancelled. Existing presentation retained.");
                var json=new JavaScriptSerializer{MaxJsonLength=16*1024*1024};var manifest=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(folder,"manifest.json"),Encoding.UTF8));manifest["id"]=id;Sermons().Put("presentations",id,manifest);PostSermon();Post(new{type="sermonImported",id});Post(new{type="sermonStatus",message="Presentation ready. Static slides preserve artwork; animations and embedded media are not played in static mode."});
            }catch(Exception error){Post(new{type="sermonStatus",message=error.Message});if(m.ContainsKey("uploadedPath"))throw;}finally{sermonCancelFile=null;if(File.Exists(cancel))File.Delete(cancel);Post(new{type="sermonProgress",running=false});}return true;
        }
        private static string QuoteArgument(string value){return "\""+value.Replace("\"","\\\"")+"\"";}
        private void WriteNativeCommand(string action,int slide=0){if(nativeSessionFolder==null)return;string folder=Path.Combine(nativeSessionFolder,"commands");Directory.CreateDirectory(folder);string destination=Path.Combine(folder,(action=="exit"?"000000000000-exit":(++nativeCommandSequence).ToString("D12"))+".json"),stage=destination+".tmp";File.WriteAllText(stage,Json.Encode(new{action,slide}));File.Move(stage,destination);}
        private void StopNativePowerPoint(bool wait=false){if(nativeSlideTimer!=null){nativeSlideTimer.Stop();nativeSlideTimer.Dispose();nativeSlideTimer=null;}try{WriteNativeCommand("exit");}catch{}if(nativePowerPoint!=null)nativeRetiring.Add(nativePowerPoint);nativePowerPoint=null;if(wait){foreach(var retired in nativeRetiring)try{if(!retired.HasExited)retired.WaitForExit(3000);}catch{}}for(int i=nativeRetiring.Count-1;i>=0;i--)try{if(nativeRetiring[i].HasExited){nativeRetiring[i].Dispose();nativeRetiring.RemoveAt(i);}}catch{}if(nativeView!=null){nativeView.Dispose();nativeView=null;}if(nativeMapping!=null){nativeMapping.Dispose();nativeMapping=null;}nativeBusy=false;Post(new{type="sermonNativeState",running=false,session=nativeSessionId});}
        private void StartNativePowerPoint(string id){
            if(nativePowerPoint!=null&&!nativePowerPoint.HasExited)throw new InvalidOperationException("Stop the current native presentation before opening another one.");
            string input=null;var serializer=new JavaScriptSerializer{MaxJsonLength=16*1024*1024};foreach(object record in Sermons().Records("presentations")){var row=serializer.Deserialize<Dictionary<string,object>>(serializer.Serialize(record));if(Json.Text(row,"id")==id)input=Json.Text((Dictionary<string,object>)row["value"],"source");}
            if(String.IsNullOrEmpty(input)||!File.Exists(input)||Array.IndexOf(new[]{".pptx",".ppt"},Path.GetExtension(input).ToLowerInvariant())<0)throw new IOException("Choose an imported PowerPoint presentation.");
            string capture=Path.Combine(root,"build","IOWOSlideCapture.exe");if(!File.Exists(capture))throw new IOException("The native slideshow capture helper is missing. Re-run Setup.");
            StopNativePowerPoint();nativeSessionId=Guid.NewGuid().ToString("N");nativeSessionFolder=Path.Combine(root,".state","sermons","native-"+nativeSessionId);Directory.CreateDirectory(nativeSessionFolder);nativeSequence=0;nativeCommandSequence=0;nativeStatus="";
            nativeShared=browser.CoreWebView2.Environment.CreateSharedBuffer((ulong)nativePixels.Length);nativeBuffers.Add(nativeShared);nativeBufferSessions[nativeSessionId]=nativeShared;browser.CoreWebView2.PostSharedBufferToScript(nativeShared,CoreWebView2SharedBufferAccess.ReadOnly,Json.Encode(new{output="native-slide",session=nativeSessionId,presentation=id}));
            nativePowerPoint=Process.Start(new ProcessStartInfo("powershell.exe","-NoProfile -ExecutionPolicy Bypass -File "+QuoteArgument(Path.Combine(root,"scripts","Play-PowerPoint.ps1"))+" -InputFile "+QuoteArgument(input)+" -SessionFolder "+QuoteArgument(nativeSessionFolder)+" -CaptureExe "+QuoteArgument(capture)+" -OperatorHandle "+Handle.ToInt64()){UseShellExecute=false,CreateNoWindow=true});
            nativeSlideTimer=new Timer{Interval=50};nativeSlideTimer.Tick+=(s,e)=>{try{
                if(closing)return;if(nativePowerPoint!=null&&nativePowerPoint.HasExited){Post(new{type="sermonStatus",message="Native PowerPoint stopped. The last slide frame is retained."});StopNativePowerPoint();return;}string error=Path.Combine(nativeSessionFolder,"error.txt");if(File.Exists(error)){Post(new{type="sermonStatus",message="Native PowerPoint: "+File.ReadAllText(error)});StopNativePowerPoint();return;}
                string state=Path.Combine(nativeSessionFolder,"status.json");if(File.Exists(state)){string value=File.ReadAllText(state);if(value!=nativeStatus){try{var parsed=serializer.DeserializeObject(value);Post(new{type="sermonNativeState",running=true,session=nativeSessionId,state=parsed});nativeStatus=value;}catch{}}}
                string file=Path.Combine(nativeSessionFolder,"native.frame");if(nativeView==null&&File.Exists(file)&&new FileInfo(file).Length>=64+nativePixels.Length){var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);nativeMapping=MemoryMappedFile.CreateFromFile(stream,null,0,MemoryMappedFileAccess.Read,HandleInheritability.None,false);nativeView=nativeMapping.CreateViewAccessor(0,0,MemoryMappedFileAccess.Read);}
                if(nativeView==null||nativeBusy)return;int before=nativeView.ReadInt32(8);if(before==0||before==nativeSequence||(before&1)!=0)return;nativeView.ReadArray(64,nativePixels,0,nativePixels.Length);int after=nativeView.ReadInt32(8);if(before!=after)return;Marshal.Copy(nativePixels,0,nativeShared.Buffer,nativePixels.Length);nativeSequence=after;nativeBusy=true;Post(new{type="nativeSlideFrame",session=nativeSessionId,sequence=after,width=1280,height=720});
            }catch(IOException){}catch(Exception ex){Post(new{type="sermonStatus",message="Native slide capture: "+ex.Message});StopNativePowerPoint();}};nativeSlideTimer.Start();
        }
    }
}
