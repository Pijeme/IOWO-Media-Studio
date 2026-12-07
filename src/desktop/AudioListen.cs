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
        public byte[] Packet(){lock(gate){int frames=Math.Min(count,Rate/50);if(frames<Rate/100)return null;var bytes=new byte[16+frames*4];Write(bytes,0,0x41574f49);Write(bytes,4,(uint)Rate);Write(bytes,8,++sequence);Write(bytes,12,(uint)frames);int position=16,capacity=data.Length/2;for(int i=0;i<frames;i++){for(int c=0;c<2;c++){short value=(short)Math.Round(Math.Max(-1,Math.Min(1,data[read*2+c]))*32767);bytes[position++]=(byte)value;bytes[position++]=(byte)(value>>8);}read=(read+1)%capacity;count--;}return bytes;}}
        private static void Write(byte[] bytes,int at,uint value){for(int i=0;i<4;i++)bytes[at+i]=(byte)(value>>(i*8));}
    }
}
