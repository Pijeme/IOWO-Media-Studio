using System;
using System.Diagnostics;
using System.Threading;

namespace Iowo {
    // User-mode local-network input. No Windows driver or microphone device opens.
    internal sealed class AudioPhoneInput : IDisposable {
        private readonly AudioBus queue=new AudioBus(48000);private readonly object decodeGate=new object();
        private readonly float[] incoming=new float[1920];private Thread reader;private volatile bool running;private long lastPacket;
        public readonly string DeviceId;public long Dropped {get{return queue.Overruns;}}
        public bool Recent {get{long last=Interlocked.Read(ref lastPacket);return last!=0&&(Stopwatch.GetTimestamp()-last)/(double)Stopwatch.Frequency<.3;}}
        public AudioPhoneInput(string id){DeviceId=id;queue.Mute(false);}
        public bool Push(byte[] pcm){if(pcm==null||pcm.Length!=1920||!running)return false;lock(decodeGate){if(!running)return false;for(int f=0;f<960;f++)incoming[f*2]=incoming[f*2+1]=BitConverter.ToInt16(pcm,f*2)/32768f;queue.Push(incoming,960);Interlocked.Exchange(ref lastPacket,Stopwatch.GetTimestamp());return true;}}
        public void Start(Action<float[],int> process){if(running)throw new InvalidOperationException("Phone input is already running.");running=true;reader=new Thread(()=>{try{var bytes=new byte[7680];var mono=new float[960];long next=Stopwatch.GetTimestamp(),period=Stopwatch.Frequency/50;while(running){if(!Recent){queue.Mute(true);queue.Mute(false);}queue.Read(bytes,0,bytes.Length);for(int f=0;f<960;f++)mono[f]=BitConverter.ToSingle(bytes,f*8);process(mono,960);next+=period;long now=Stopwatch.GetTimestamp();if(now-next>period*2)next=now;int wait=(int)((next-now)*1000/Stopwatch.Frequency);if(wait>0)Thread.Sleep(wait);}}catch(Exception e){Failure=e.Message;}}){IsBackground=true,Name="IOWO selected phone microphone"};reader.Start();}
        public volatile string Failure;
        public void Dispose(){running=false;queue.Mute(true);if(reader!=null&&reader!=Thread.CurrentThread)reader.Join(2000);}
    }
}
