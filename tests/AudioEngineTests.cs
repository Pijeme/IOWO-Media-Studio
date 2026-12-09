using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;
using Iowo;
internal static class AudioEngineTests {
    private static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
    private static void Check(bool ok,string text){if(!ok)throw new Exception(text);Console.WriteLine(text+": PASS");}
    private static T On<T>(AudioEngine engine,Func<T> work){return engine.OnOwner(work).GetAwaiter().GetResult();}
    private static int Main(){string root=Path.Combine(Path.GetTempPath(),"iowo-audio-tests-"+Guid.NewGuid().ToString("N"));try{
        var portableFixtureA=Json.DeserializeObject("{\"name\":\"Test\",\"device\":\"local hardware\",\"mix\":{\"input\":1,\"faderDb\":-6}}");
        var portableFixtureB=Json.DeserializeObject("{\"mix\":{\"faderDb\":-6,\"input\":3},\"name\":\"Test\",\"device\":\"other hardware\"}");
        Check(PortableWorkspaceValue.PortableFingerprint(portableFixtureA)==PortableWorkspaceValue.PortableFingerprint(portableFixtureB),"Portable fingerprint excludes hardware and canonicalizes property order");
        Check(!PortableWorkspaceValue.PortableFingerprint(portableFixtureA).Contains("local hardware"),"Portable fingerprint excludes device routing");
        using(var engine=new AudioEngine(root)){
            Check(Json.Serialize(On(engine,engine.State)).Contains("\"status\":\"stopped\""),"Startup opens no capture or playback");
            On(engine,()=>{engine.CacheCapabilities("asio:Offline metadata fixture",new{channels=new[]{new{direction="input",driverName="In 1"},new{direction="input",driverName="In 2"},new{direction="input",driverName="Master L"},new{direction="input",driverName="Master R"},new{direction="output",driverName="Out 1"}}});engine.Select("asio:Offline metadata fixture","multitrack");return true;});Check(On(engine,()=>engine.Workspace.working.mix.channels.Count(c=>c.enabled))==2,"Cached driver metadata generates input strips and excludes the master pair");
            On(engine,()=>{engine.Select("simulation","multitrack");return true;});
            var p=On(engine,()=>engine.Workspace.working);Check(p.mix.channels.Length==8&&p.mix.master.mute,"Explicit simulation creates eight muted test channels");
            p.routingPolicyVersion=0;p.mix.channels[0].enabled=false;p.mix.channels[0].mute=false;On(engine,()=>{engine.Apply(p);return true;});p=On(engine,()=>engine.Workspace.working);Check(p.mix.channels[0].enabled&&p.mix.channels[0].mute,"Legacy hidden channel disable migrates to visible mute without sounding it");
            p.mix.channels[0].enabled=false;p.mix.channels[0].mute=false;On(engine,()=>{engine.Apply(p);return true;});p=On(engine,()=>engine.Workspace.working);Check(p.mix.channels[0].enabled&&!p.mix.channels[0].mute,"Independent channels have one operator mute and cannot be secretly disabled");
            p.mix.channels[0].name="Pastor test";p.mix.channels[0].link=1;p.mix.channels[1].link=0;p.mix.channels[0].faderDb=-21;p.mix.channels[0].eq.bypass=false;p.mix.channels[0].eq.midDb=3;
            p.mix.channels[0].eq.presetName="Pastor / sermon voice";p.mix.channels[0].eq.presetSignature="EQ signature fixture";p.mix.channels[0].compressor.presetName="Choir / congregation";p.mix.channels[0].gate.presetName="Kick drum";p.mix.channels[0].effectsPresetName="Reverb send fixture";p.mix.channels[0].effectsPresetSignature="Channel FX signature fixture";p.mix.master.effectsPresetName="Delay bus fixture";p.mix.master.effectsPresetSignature="Master FX signature fixture";
            On(engine,()=>{engine.Apply(p);engine.SaveProfile("save","","Test mix");return true;});p=On(engine,()=>engine.Workspace.working);
            Check(p.mix.channels[1].faderDb==-21&&p.mix.channels[1].eq.midDb==3,"Stereo linking shares fader and processing while retaining separate inputs");
            string id=On(engine,()=>engine.Workspace.profiles[0].id);On(engine,()=>{engine.SaveProfile("default",id,"");engine.Start();return true;});Thread.Sleep(220);
            var first=Json.DeserializeObject(Json.Serialize(On(engine,engine.Meters))) as System.Collections.Generic.Dictionary<string,object>;
            Check(Convert.ToBoolean(first["running"])&&Convert.ToBoolean(first["simulated"])&&Convert.ToInt64(first["frames"])>0,"Native simulation runs independently of the visual interface");
            Check(Convert.ToDouble(first["left"])==0,"Input startup forces emergency master mute");
            bool listenBlocked=false;try{On(engine,()=>{engine.SetListening(true);return true;});}catch(InvalidOperationException){listenBlocked=true;}Check(listenBlocked,"Headphone listening cannot open physical playback during simulation");
            On(engine,()=>{engine.SetMute(false);return true;});Thread.Sleep(150);var meter=Json.DeserializeObject(Json.Serialize(On(engine,engine.Meters))) as System.Collections.Generic.Dictionary<string,object>;Check(Convert.ToDouble(meter["left"])>0,"Software stereo bus receives the processed mix");
            On(engine,()=>{typeof(AudioEngine).GetField("monitor",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(engine,new AudioOutput{Failure="Offline headphone-disconnect fixture"});return true;});Thread.Sleep(250);Check(!On(engine,()=>engine.Workspace.working.mix.master.mute),"A headphone output failure does not mute the broadcast master");
            bool blocked=false;try{On(engine,()=>{engine.Outputs(true);return true;});}catch(InvalidOperationException){blocked=true;}Check(blocked,"Simulation cannot open physical playback");
            p=On(engine,()=>engine.Workspace.working);p.device="asio:another device";blocked=false;try{On(engine,()=>{engine.Apply(p);return true;});}catch(InvalidOperationException){blocked=true;}Check(blocked,"Running input cannot be silently replaced by a different device");
            On(engine,()=>{engine.Stop();engine.Select("","stereo");engine.Select("simulation","multitrack");return true;});Check(On(engine,()=>engine.Workspace.working.mix.channels[0].name)=="Pastor test","Per-device channel organization survives input selection");
        }
        using(var restored=new AudioEngine(root)){var p=On(restored,()=>restored.Workspace.working);Check(p.mix.channels[0].name=="Pastor test"&&p.mix.master.mute&&p.mix.master.monitorMute,"Default profile restores without starting capture and with muted outputs");Check(p.mix.channels[0].eq.presetName=="Pastor / sermon voice"&&p.mix.channels[0].eq.presetSignature=="EQ signature fixture"&&p.mix.channels[0].compressor.presetName=="Choir / congregation"&&p.mix.channels[0].gate.presetName=="Kick drum"&&p.mix.channels[0].effectsPresetName=="Reverb send fixture"&&p.mix.master.effectsPresetName=="Delay bus fixture","Processor and FX preset identity survives profile storage and application restart");}
        using(var phone=new AudioEngine(Path.Combine(root,"phone"))){
            string requested=null;phone.PhoneSourceRequested=id=>requested=id;phone.PhoneName=id=>"Fixed phone test";
            On(phone,()=>{phone.Select("phone:selected-phone","master");phone.Start();phone.SetMute(false);return true;});
            Check(requested=="selected-phone"&&On(phone,()=>phone.Workspace.working.mode)=="multitrack"&&On(phone,()=>phone.Workspace.working.mix.channels.Length)==1,"Selected phone creates one fixed microphone channel without hardware capture");
            var pcm=new byte[1920];for(int i=0;i<960;i++){pcm[i*2]=0;pcm[i*2+1]=32;}for(int i=0;i<12;i++){phone.FeedPhoneAudio("other-phone",pcm);Thread.Sleep(20);}
            Check(Json.Serialize(On(phone,phone.Meters)).Contains("\"left\":0"),"Another phone cannot feed the selected microphone");
            for(int i=0;i<18;i++){phone.FeedPhoneAudio("selected-phone",pcm);Thread.Sleep(20);}var m=Json.DeserializeObject(Json.Serialize(On(phone,phone.Meters))) as System.Collections.Generic.Dictionary<string,object>;
            Check(Convert.ToDouble(m["left"])>0,"Phone PCM reaches the existing processed stereo bus");
            Thread.Sleep(550);m=Json.DeserializeObject(Json.Serialize(On(phone,phone.Meters))) as System.Collections.Generic.Dictionary<string,object>;
            Check(Convert.ToDouble(m["left"])==0,"A stalled phone silences its queue instead of replaying stale audio");
            On(phone,()=>{phone.Stop();return true;});Check(requested==null,"Stopping audio releases the selected phone microphone request");
        }
        var bus=new AudioBus(48000);bus.Mute(false);var block=new float[1024];for(int i=0;i<block.Length;i++)block[i]=.1f;for(int i=0;i<100;i++)bus.Push(block,512);Check(bus.BufferedMs<=250&&bus.Overruns>0,"Output buffer remains bounded when playback stalls");var bytes=new byte[4096];bus.Read(bytes,0,bytes.Length);Check(bus.DriftRatio>=.998&&bus.DriftRatio<=1.002,"Clock correction remains bounded");bus.Mute(true);bus.Read(bytes,0,bytes.Length);Check(bytes.All(b=>b==0)&&bus.BufferedMs==0,"Emergency output mute clears queued samples");
        var tap=new AudioListenBuffer(48000);tap.Enabled=true;var stereo=new float[1920];for(int i=0;i<stereo.Length;i++)stereo[i]=.25f;tap.Push(stereo,960);var packet=tap.Packet();Check(packet!=null&&BitConverter.ToUInt32(packet,0)==0x41574f49&&BitConverter.ToUInt32(packet,4)==48000&&BitConverter.ToUInt32(packet,12)==960&&Math.Abs(BitConverter.ToInt16(packet,16)/32768.0-.25)<.001,"Stereo monitor packets preserve sample rate, channel order and real sample values");for(int i=0;i<30;i++)tap.Push(stereo,960);Check(tap.Dropped>0,"Remote monitoring drops stale buffered audio instead of accumulating delay");
        Check(AudioOutput.IsHeadphoneOutput("Headset (Realtek Audio)")&&!AudioOutput.IsHeadphoneOutput("Line (ZOOM L-20 Audio)")&&!AudioOutput.IsHeadphoneOutput("IOWO Virtual Cable"),"Headphone destination guard rejects mixer and virtual cable returns");
        Console.WriteLine("Audio engine and routing tests passed. No real audio streams were opened.");return 0;
    }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}
