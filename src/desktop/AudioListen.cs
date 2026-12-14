using System;
using System.Threading;

namespace Iowo {
    // One bounded copy of the final stereo broadcast bus, never raw multitrack audio.
    internal sealed class AudioListenBuffer {
        private readonly object gate=new object();private readonly float[] data;private int read,write,count;private uint sequence;
        public readonly int Rate;public volatile bool Enabled;public long Dropped;
        public AudioListenBuffer(int rate){Rate=rate;data=new float[rate*2/2];}
        public void Push(float[] samples,int frames){if(!Enabled||!Monitor.TryEnter(gate))return;try{if(!Enabled)return;int capacity=data.Length/2,maximum=Rate/5;if(count+frames>maximum){int skip=Math.Min(count,count+frames-maximum);read=(read+skip)%capacity;count-=skip;Dropped+=skip;}for(int i=0;i<frames;i++){data[write*2]=samples[i*2];data[write*2+1]=samples[i*2+1];write=(write+1)%capacity;count=Math.Min(capacity,count+1);}}finally{Monitor.Exit(gate);}}
        public void Clear(){lock(gate){count=read=write=0;}}
        public byte[] Packet(){
            int frames=Rate/50;float[] samples;uint number;
            // Only copy under the real-time lock; PCM conversion must not make Push skip a block.
            lock(gate){if(count<frames)return null;samples=new float[frames*2];int capacity=data.Length/2,first=Math.Min(frames,capacity-read);Array.Copy(data,read*2,samples,0,first*2);if(first<frames)Array.Copy(data,0,samples,first*2,(frames-first)*2);read=(read+frames)%capacity;count-=frames;number=++sequence;}
            var bytes=new byte[16+frames*4];Write(bytes,0,0x41574f49);Write(bytes,4,(uint)Rate);Write(bytes,8,number);Write(bytes,12,(uint)frames);int position=16;
            foreach(float sample in samples){short value=(short)Math.Round(Math.Max(-1,Math.Min(1,sample))*32767);bytes[position++]=(byte)value;bytes[position++]=(byte)(value>>8);}return bytes;
        }
        private static void Write(byte[] bytes,int at,uint value){for(int i=0;i<4;i++)bytes[at+i]=(byte)(value>>(i*8));}
    }
}
