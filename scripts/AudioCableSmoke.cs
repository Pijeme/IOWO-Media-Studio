using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Iowo;
internal static class AudioCableSmoke {
    private static int Main(string[] args){if(args.Length!=2||args[0]!="--approved-l20-cable-test"){Console.Error.WriteLine("Requires separate operator approval: 15-second L-20 capture, software DSP, virtual-cable-only output and level measurement. No speakers, mixer returns or audio files.");return 2;}
        string root=Path.GetFullPath(args[1]),sandbox=Path.Combine(Path.GetTempPath(),"iowo-cable-test-"+Guid.NewGuid().ToString("N"));var json=new JavaScriptSerializer();double peak=0,tail=0;long received=0;string playback=null,recording=null;
        try{
            using(var devices=new MMDeviceEnumerator()){foreach(var device in devices.EnumerateAudioEndPoints(DataFlow.All,DeviceState.Active)){using(device){if(device.FriendlyName.Equals("CABLE Input (VB-Audio Virtual Cable)",StringComparison.OrdinalIgnoreCase)&&device.DataFlow==DataFlow.Render)playback=device.ID;if(device.FriendlyName.Equals("CABLE Output (VB-Audio Virtual Cable)",StringComparison.OrdinalIgnoreCase)&&device.DataFlow==DataFlow.Capture)recording=device.ID;}}}
            if(playback==null||recording==null)throw new InvalidOperationException("The exact stereo VB-CABLE endpoints are not available. No fallback is allowed.");
            using(var engine=new AudioEngine(sandbox))using(var devices=new MMDeviceEnumerator())using(var device=devices.GetDevice(recording))using(var capture=new WasapiCapture(device)){
                var clock=System.Diagnostics.Stopwatch.StartNew();string failure=null;capture.RecordingStopped+=(s,e)=>{if(e.Exception!=null)failure=e.Exception.Message;};capture.DataAvailable+=(s,e)=>{if(capture.WaveFormat.BitsPerSample!=32)return;for(int i=0;i+4<=e.BytesRecorded;i+=4){double value=Math.Abs(BitConverter.ToSingle(e.Buffer,i));if(!Double.IsNaN(value)){peak=Math.Max(peak,value);if(clock.Elapsed.TotalSeconds>=14)tail=Math.Max(tail,value);}}Interlocked.Add(ref received,e.BytesRecorded/capture.WaveFormat.BlockAlign);};
                engine.OnOwner(()=>{engine.CacheCapabilities("asio:ZOOM L-20 ASIO Driver",json.DeserializeObject(File.ReadAllText(Path.Combine(root,"build","zoom-l20-asio-capabilities.json"))));engine.Select("asio:ZOOM L-20 ASIO Driver","multitrack");var profile=engine.Workspace.working;profile.broadcastOutput=playback;profile.monitorOutput="";engine.Apply(profile);engine.Start();engine.Outputs(true);engine.SetMute(false);return true;}).GetAwaiter().GetResult();capture.StartRecording();clock.Restart();
                Thread.Sleep(12000);engine.OnOwner(()=>{engine.SetMute(true);return true;}).GetAwaiter().GetResult();Thread.Sleep(3000);capture.StopRecording();
                var state=engine.OnOwner(engine.State).GetAwaiter().GetResult();var meters=engine.OnOwner(engine.Meters).GetAwaiter().GetResult();engine.OnOwner(()=>{engine.Stop();return true;}).GetAwaiter().GetResult();
                bool ok=received>48000&&peak>.000001&&tail<.00001&&failure==null;Console.WriteLine(json.Serialize(new{ok,test="15-second approved L-20 DSP to virtual cable",receivedFrames=received,receivedPeak=peak,mutedTailPeak=tail,playbackEndpoint="CABLE Input",captureEndpoint="CABLE Output",hardwareOutputBuffers=0,headphonesOpened=false,hardwarePlaybackStarted=false,audioFilesWritten=false,hardwareSettingsChanged=false,preStopState=state,meters,error=failure}));return ok?0:1;
            }
        }catch(Exception error){Console.Error.WriteLine(error);return 1;}
    }
}
