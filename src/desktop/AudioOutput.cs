using System;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Iowo {
    // A bounded stereo bus. The capture callback never waits for the playback/UI thread.
    internal sealed class AudioBus : IWaveProvider {
        private readonly object gate=new object();private readonly float[] data;private readonly int inputRate,capacity,target;private readonly double baseRatio;private int read,write,count;private double fraction;private bool primed;private volatile bool muted=true;
        public WaveFormat WaveFormat {get;private set;}public long Underruns,Overruns;public double DriftRatio=1;
        public AudioBus(int rate,int outputRate=0){inputRate=Math.Max(8000,rate);int outRate=outputRate>0?outputRate:inputRate;baseRatio=(double)inputRate/outRate;WaveFormat=WaveFormat.CreateIeeeFloatWaveFormat(outRate,2);capacity=Math.Max(inputRate/2,24000);target=Math.Max(512,inputRate*60/1000);data=new float[capacity*2];}
        public void Mute(bool value){muted=value;if(value)lock(gate){read=write=count=0;fraction=0;primed=false;}}
        public void Push(float[] block,int frames){if(muted)return;if(!Monitor.TryEnter(gate)){Interlocked.Increment(ref Overruns);return;}try{if(muted)return;int maximum=Math.Max(inputRate/4,target+2048);if(count+frames>maximum){int drop=Math.Min(count,count+frames-maximum);read=(read+drop)%capacity;count-=drop;Interlocked.Increment(ref Overruns);}for(int i=0;i<frames;i++){data[write*2]=block[i*2];data[write*2+1]=block[i*2+1];write=(write+1)%capacity;if(count<capacity)count++;else{read=(read+1)%capacity;Interlocked.Increment(ref Overruns);}}}finally{Monitor.Exit(gate);}}
        public int Read(byte[] output,int offset,int bytes){Array.Clear(output,offset,bytes);if(muted)return bytes;lock(gate){if(muted)return bytes;int frames=bytes/8;if(!primed){if(count<target+Math.Max(frames,(int)Math.Ceiling(frames*baseRatio)))return bytes;primed=true;}DriftRatio=baseRatio*(1+AudioMath.Clamp((count-target)/(double)target*.001,-.002,.002));var converter=new FloatBytes();for(int i=0;i<frames;i++){if(count<2){Interlocked.Increment(ref Underruns);primed=false;break;}int next=(read+1)%capacity;for(int c=0;c<2;c++){converter.sample=(float)(data[read*2+c]*(1-fraction)+data[next*2+c]*fraction);int p=offset+i*8+c*4;output[p]=converter.a;output[p+1]=converter.b;output[p+2]=converter.c;output[p+3]=converter.d;}fraction+=DriftRatio;int consume=(int)fraction;fraction-=consume;consume=Math.Min(consume,count);read=(read+consume)%capacity;count-=consume;}}return bytes;}
        public double BufferedMs {get{lock(gate)return count*1000.0/inputRate;}}
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Explicit)] private struct FloatBytes {
            [System.Runtime.InteropServices.FieldOffset(0)]public float sample;[System.Runtime.InteropServices.FieldOffset(0)]public byte a;[System.Runtime.InteropServices.FieldOffset(1)]public byte b;[System.Runtime.InteropServices.FieldOffset(2)]public byte c;[System.Runtime.InteropServices.FieldOffset(3)]public byte d;
        }
    }
    internal sealed class AudioOutput : IDisposable {
        private MMDevice device;private WasapiOut output;public AudioBus Bus {get;private set;}public volatile string Failure;public string Name {get;private set;}
        public static bool IsHeadphoneOutput(string name){string upper=(name??"").ToUpperInvariant();foreach(string blocked in new[]{"ZOOM","BEHRINGER","SOUNDCRAFT","PRESONUS","YAMAHA","ALLEN","FOCUSRITE","SCARLETT","STEINBERG","TASCAM","MOTU","CABLE","VOICEMEETER","VIRTUAL"})if(upper.Contains(blocked))return false;return true;}
        public void Open(string id,int rate,bool broadcast,string inputName,bool mediaOnly=false){
            using(var enumeration=new MMDeviceEnumerator())device=enumeration.GetDevice(id);
            if(device.State!=DeviceState.Active||device.DataFlow!=DataFlow.Render){Dispose();throw new InvalidOperationException("The selected output is unavailable.");}
            Name=device.FriendlyName;
            bool virtualCable=Name.IndexOf("CABLE",StringComparison.OrdinalIgnoreCase)>=0||Name.IndexOf("Virtual",StringComparison.OrdinalIgnoreCase)>=0||Name.IndexOf("VoiceMeeter",StringComparison.OrdinalIgnoreCase)>=0;
            if(broadcast&&!virtualCable){Dispose();throw new InvalidOperationException("Select an installed virtual audio cable for the broadcast bus. Hardware speaker/mixer outputs are not used for broadcast routing.");}
            if(mediaOnly&&virtualCable){Dispose();throw new InvalidOperationException("Choose a physical Windows playback endpoint for media. Use Broadcast for virtual cables.");}
            if(!mediaOnly&&!broadcast&&!IsHeadphoneOutput(Name)){Dispose();throw new InvalidOperationException("Select laptop headphones or a separate headphone device. Mixer and virtual-cable returns are blocked.");}
            if(!mediaOnly&&!String.IsNullOrEmpty(inputName)&&Name.IndexOf(inputName,StringComparison.OrdinalIgnoreCase)>=0){Dispose();throw new InvalidOperationException("Routing back to the selected input mixer is blocked. Use a separate headphone device or virtual audio cable.");}
            int mixRate=rate;try{int r=device.AudioClient.MixFormat.SampleRate;if(r>=8000&&r<=384000)mixRate=r;}catch{}
            Bus=new AudioBus(rate,mixRate);
            Exception firstError=null;
            foreach(bool eventSync in new[]{true,false}){
                WasapiOut candidate=null;
                try{
                    candidate=new WasapiOut(device,AudioClientShareMode.Shared,eventSync,eventSync?60:100);
                    candidate.PlaybackStopped+=(s,e)=>{if(e.Exception!=null)Failure=e.Exception.Message;};
                    candidate.Init(Bus);candidate.Play();
                    output=candidate;firstError=null;break;
                }catch(Exception ex){
                    firstError=ex;
                    if(candidate!=null){try{candidate.Dispose();}catch{}}
                }
            }
            if(firstError!=null){Dispose();throw firstError;}
        }
        public void Dispose(){if(Bus!=null)Bus.Mute(true);try{if(output!=null){try{output.Stop();}finally{try{output.Dispose();}finally{output=null;}}}}finally{if(device!=null){try{device.Dispose();}finally{device=null;}}}}
    }
}
