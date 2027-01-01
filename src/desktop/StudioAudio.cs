using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using NAudio.CoreAudioApi;

namespace Iowo {
    internal sealed partial class StudioForm {
        private AudioEngine audioEngine;private Timer audioMeterTimer,audioDeviceTimer;private bool audioScanBusy;private bool audioTickBusy;private int lastAudioListeners=-1;
        private string ScopedAudioPath(){
            string account=Songs().WorkAccount;if(account.Length==0)return null;
            string key;using(var sha=System.Security.Cryptography.SHA256.Create())key=BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(account))).Replace("-","");
            string state=Path.Combine(root,".state"),folder=Path.Combine(state,"accounts",key,"audio"),legacy=Path.Combine(state,"audio","workspace.json"),destination=Path.Combine(folder,"workspace.json"),owner=Path.Combine(state,"workspace-owner.txt");
            Directory.CreateDirectory(folder);if(!File.Exists(destination)&&File.Exists(legacy)&&File.Exists(owner)&&File.ReadAllText(owner).Trim()==key)File.Copy(legacy,destination,false);
            return destination;
        }
        private AudioEngine Audio(){if(audioEngine==null){audioEngine=new AudioEngine(root,ScopedAudioPath());var engine=audioEngine;AttachAudioServer();FormClosed+=(s,e)=>{if(audioMeterTimer!=null)audioMeterTimer.Dispose();if(audioDeviceTimer!=null)audioDeviceTimer.Dispose();audioEngine.Dispose();};}return audioEngine;}
        private void AttachAudioServer(){if(audioEngine==null)return;var engine=audioEngine;if(server!=null){engine.PhoneSourceRequested=id=>server.SetPhoneAudioSource(id);engine.PhoneName=id=>{var phone=devices.FindId(id);if(phone==null||!phone.Paired)throw new InvalidOperationException("Pair this phone before choosing its microphone.");return phone.Name;};server.PhoneAudioPacket=engine.FeedPhoneAudio;engine.WantsListen=()=>server!=null&&server.AudioListenerCount>0;engine.ListenPacket=packet=>{if(server!=null)server.PublishAudioPacket(packet);};server.AudioStateRequested=()=>{if(!closing)try{BeginInvoke(new Action(async()=>{try{await PostAudio();}catch{}}));}catch{}};server.RemoteAutoMixRequested=payload=>{if(!closing)try{BeginInvoke(new Action(()=>{if(!closing)Post(new{type="remoteAutoMix",payload});}));}catch{}};server.AudioCommand=command=>{engine.OnOwner(()=>{engine.RemoteControl(command);return true;}).GetAwaiter().GetResult();if(!closing)BeginInvoke(new Action(async()=>await PostAudio()));};}}
        private async Task PostAudio(int revision=0){if(closing)return;var engine=Audio();var state=await engine.OnOwner(()=>engine.State());Post(new{type="audioState",state,revision});if(server!=null){var remote=await engine.OnOwner(()=>engine.RemoteState());server.PublishAudioState(remote);}}
        private void StartAudioMeters(){if(audioMeterTimer!=null)return;audioMeterTimer=new Timer{Interval=100};audioMeterTimer.Tick+=async(s,e)=>{if(closing||audioTickBusy)return;audioTickBusy=true;try{var engine=Audio();var meters=await engine.OnOwner(()=>engine.Meters());Post(meters);int listeners=server==null?0:server.AudioListenerCount;if(listeners!=lastAudioListeners){lastAudioListeners=listeners;Post(new{type="audioListenCount",count=listeners});}if(server!=null)server.PublishAudioMeters(meters);}catch(Exception error){if(!closing)Post(new{type="audioError",message=error.Message});}finally{audioTickBusy=false;}};audioMeterTimer.Start();}
        private async Task<bool> HandleAudioMessage(Dictionary<string,object> m){string type=Json.Text(m,"type");if(!type.StartsWith("audio",StringComparison.Ordinal)&&type!="facebookProducer"&&type!="remoteAutoMixStatus")return false;
            if(type=="facebookProducer"){Process.Start(new ProcessStartInfo("https://www.facebook.com/live/producer"){UseShellExecute=true});return true;}
            if(type=="audioCableSetup"){string script=Path.Combine(root,"scripts","Setup-VBCable.ps1");if(!File.Exists(script))throw new IOException("The VB-CABLE setup helper is missing. Reinstall the application package.");Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"WindowsPowerShell\\v1.0\\powershell.exe"),"-NoProfile -ExecutionPolicy Bypass -File "+QuoteArgument(script)){UseShellExecute=false,CreateNoWindow=true});return true;}
            if(type=="audioMediaPcm"){string pcm=Json.Text(m,"pcm");if(audioEngine!=null&&pcm!=null&&pcm.Length==5120)try{audioEngine.FeedMediaAudio(Convert.FromBase64String(pcm));}catch(FormatException){}return true;}
            if(type=="audioMediaReset"){if(audioEngine!=null)audioEngine.ResetMediaAudio();return true;}
            if(type=="remoteAutoMixStatus"){if(server!=null&&m.ContainsKey("status"))server.PublishAudioAutoMix(m["status"]);return true;}
            var engine=Audio();bool failed=false;string controlError=null;try{
                if(type=="audioInit"){StartAudioMeters();await PostAudio();Post(new{type="audioOverlayPresets",presets=await engine.OnOwner(()=>engine.OverlayPresets())});Post(new{type="audioDevices",catalogue=await Task.Run(()=>AudioDevices.Scan())});if(audioDeviceTimer==null){audioDeviceTimer=new Timer{Interval=30000};audioDeviceTimer.Tick+=async(s,e)=>{if(closing||audioScanBusy)return;audioScanBusy=true;try{Post(new{type="audioDevices",catalogue=await Task.Run(()=>AudioDevices.Scan())});}catch(Exception error){Debug.WriteLine(error.Message);}finally{audioScanBusy=false;}};audioDeviceTimer.Start();}}
                else if(type=="audioStateRequest")await PostAudio();
                else if(type=="audioMediaRouting"){await engine.OnOwner(()=>{engine.SetMediaRouting(Json.Text(m,"route"),Json.Text(m,"endpoint"));return true;});await PostAudio();}
                else if(type=="audioDevices")Post(new{type="audioDevices",catalogue=await Task.Run(()=>AudioDevices.Scan())});
                else if(type=="audioProbe"){
                    string driver=Json.Text(m,"driver");if(MessageBox.Show(this,"Read the channel capabilities of "+driver+"? This temporarily initializes its ASIO driver and can affect another application using it. No capture, playback, or hardware settings are changed.","Audio device inspection",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return true;
                    await engine.OnOwner(()=>engine.Probe(driver));await PostAudio();
                }
                else if(type=="audioListenInfo"){if(server==null)throw new InvalidOperationException("Local network server is unavailable. Check the Ethernet configuration in Settings.");using(var enumeration=new MMDeviceEnumerator())using(var output=enumeration.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia)){string name=output.FriendlyName.ToUpperInvariant();foreach(string brand in new[]{"ZOOM","BEHRINGER","SOUNDCRAFT","PRESONUS","YAMAHA","ALLEN","FOCUSRITE","SCARLETT","STEINBERG","TASCAM","MOTU","CABLE","VOICEMEETER"})if(name.Contains(brand))throw new InvalidOperationException("Choose laptop headphones or speakers as the Windows playback device before listening. Current output is "+output.FriendlyName+"; sending the mix back there is blocked.");}Post(new{type="audioListenInfo",url="wss://"+server.Config.Address+":"+server.Config.Port+"/signal",token=server.OperatorToken});}
                else if(type=="audioListen"){await engine.OnOwner(()=>{engine.SetListening(m.ContainsKey("enable")&&Convert.ToBoolean(m["enable"]));return true;});await PostAudio();}
                else if(type=="audioRouting"){var serializer=new JavaScriptSerializer{MaxJsonLength=8*1024*1024};var incoming=(Dictionary<string,object>)m["profile"];incoming.Remove("modified");var profile=serializer.Deserialize<AudioProfile>(serializer.Serialize(incoming));await engine.OnOwner(()=>{engine.ConfigureRouting(profile);return true;});await PostAudio();}
                else if(type=="audioConnect"){await engine.OnOwner(()=>{engine.Connect(Json.Text(m,"device"),Json.Text(m,"mode"));return true;});await PostAudio();}
                else if(type=="audioSelect"){await engine.OnOwner(()=>{engine.Select(Json.Text(m,"device"),Json.Text(m,"mode"));return true;});await PostAudio();}
                else if(type=="audioConfigure"){var serializer=new JavaScriptSerializer{MaxJsonLength=8*1024*1024};var incoming=(Dictionary<string,object>)m["profile"];incoming.Remove("modified");var profile=serializer.Deserialize<AudioProfile>(serializer.Serialize(incoming));await engine.OnOwner(()=>{if(profile!=null&&profile.mix!=null&&profile.mix.master!=null)profile.mix.master.monitorMute=engine.Workspace.working.mix.master.monitorMute;engine.Apply(profile);engine.AcknowledgeRevision(m.ContainsKey("revision")?Convert.ToInt32(m["revision"]):0);return true;});await PostAudio(m.ContainsKey("revision")?Convert.ToInt32(m["revision"]):0);}
                else if(type=="audioStart"){await engine.OnOwner(()=>{engine.Start();return true;});await PostAudio();}
                else if(type=="audioStop"){await engine.OnOwner(()=>{engine.Stop();return true;});await PostAudio();}
                else if(type=="audioMute"){bool mute=!m.ContainsKey("mute")||Convert.ToBoolean(m["mute"]);await engine.OnOwner(()=>{engine.SetMute(mute);return true;});await PostAudio();}
                else if(type=="audioOutputs"){
                    bool enable=m.ContainsKey("enable")&&Convert.ToBoolean(m["enable"]);if(enable&&MessageBox.Show(this,"Enable the explicitly selected virtual broadcast/headphone outputs? Verify that the headphone device is actually connected to headphones. Mixer hardware return outputs are blocked. Each bus keeps its current software mute state.","Enable audio output routing",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return true;
                    await engine.OnOwner(()=>{engine.Outputs(enable);return true;});await PostAudio();
                }
                else if(type=="audioOverlayPreset"){var value=(Dictionary<string,object>)m["preset"];bool delete=m.ContainsKey("delete")&&Convert.ToBoolean(m["delete"]);await engine.OnOwner(()=>{engine.SaveOverlay(value,delete);return true;});Post(new{type="audioOverlayPresets",presets=await engine.OnOwner(()=>engine.OverlayPresets())});}
                else if(type=="audioDriverPanel"){if(MessageBox.Show(this,"Open the selected driver's control panel? Capture must be stopped. Any sample-rate or buffer change you make there affects the device and other audio applications.","Driver settings",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning)!=DialogResult.OK)return true;var handle=Handle;await engine.OnOwner(()=>{engine.DriverPanel(handle);return true;});await PostAudio();}
                else if(type=="audioResetMix"){await engine.OnOwner(()=>{engine.ResetMix();return true;});await PostAudio();}
                else if(type=="audioExportDiagnostics"){using(var dialog=new SaveFileDialog{Filter="JSON report|*.json",FileName="IOWO-audio-diagnostics.json"})if(dialog.ShowDialog(this)==DialogResult.OK){var state=await engine.OnOwner(()=>engine.State());File.WriteAllText(dialog.FileName,Json.Encode(new{state,catalogue=await Task.Run(()=>AudioDevices.Scan()),microphoneAudioIncluded=false}),new System.Text.UTF8Encoding(false));}}
                else if(type=="audioProfile"){await engine.OnOwner(()=>{engine.SaveProfile(Json.Text(m,"action"),Json.Text(m,"id"),Json.Text(m,"name"));return true;});await PostAudio();}
                else return false;
            }catch(Exception error){controlError=error.Message;failed=true;}if(failed){int revision=m.ContainsKey("revision")?Convert.ToInt32(m["revision"]):0;await engine.OnOwner(()=>{engine.AcknowledgeRevision(revision);return true;});await PostAudio(revision);Post(new{type="audioError",message=controlError,revision});}return true;
        }
    }
}
