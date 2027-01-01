using System;
using System.Runtime.InteropServices;
using System.Threading;
using NAudio.Wave.Asio;

namespace Iowo {
    // This host deliberately bypasses AsioDriverExt.CreateBuffers: that helper allocates
    // all hardware outputs even for record-only use. We request input buffers ONLY.
    internal sealed class AsioInput : IDisposable {
        [StructLayout(LayoutKind.Sequential,Pack=4)] private struct InputBuffer {
            public int input,channel;public IntPtr first,second;
        }
        private AsioDriver driver;private AsioCallbacks callbacks;private InputBuffer[] buffers;private GCHandle pinned;
        private AsioSampleType[] types;private float[] samples,floatScratch;private int[] intScratch;private short[] shortScratch;private byte[] byteScratch;
        private bool created,started;private volatile bool accepting;private long startedTick;
        public int Channels {get;private set;}public int Frames {get;private set;}public int SampleRate {get;private set;}
        public string[] Names {get;private set;}public long Blocks,FramesCaptured;public volatile string Failure;public volatile int ResyncCount;
        public Action<float[],int> Block;
        public void Prepare(string driverName) {
            if(driver!=null)throw new InvalidOperationException("The ASIO input is already prepared.");
            try {
                driver=AsioDriver.GetAsioDriverByName(driverName);if(!driver.Init(IntPtr.Zero))throw new InvalidOperationException("The selected ASIO driver is unavailable or occupied.");
                int inputs,outputs,min,max,preferred,granularity;driver.GetChannels(out inputs,out outputs);driver.GetBufferSize(out min,out max,out preferred,out granularity);
                Channels=inputs;SampleRate=checked((int)Math.Round(driver.GetSampleRate()));Frames=preferred;
                if(Channels<1||SampleRate<8000||SampleRate>384000||Frames<1||Frames>1048576)throw new InvalidOperationException("The driver reported invalid audio dimensions.");
                Names=new string[Channels];types=new AsioSampleType[Channels];buffers=new InputBuffer[Channels];
                for(int i=0;i<Channels;i++){var info=driver.GetChannelInfo(i,true);types[i]=info.type;Names[i]=info.name;
                    if(info.type!=AsioSampleType.Int32LSB&&info.type!=AsioSampleType.Int16LSB&&info.type!=AsioSampleType.Int24LSB&&info.type!=AsioSampleType.Float32LSB)throw new NotSupportedException("Input format "+info.type+" is not supported by this capture adapter.");
                    buffers[i]=new InputBuffer{input=1,channel=i};
                }
                samples=new float[checked(Channels*Frames)];floatScratch=new float[Frames];intScratch=new int[Frames];shortScratch=new short[Frames];byteScratch=new byte[checked(Frames*3)];
                callbacks=new AsioCallbacks{pbufferSwitch=Switch,psampleRateDidChange=RateChanged,pasioMessage=Message,pbufferSwitchTimeInfo=TimeSwitch};
                pinned=GCHandle.Alloc(buffers,GCHandleType.Pinned);driver.CreateBuffers(pinned.AddrOfPinnedObject(),Channels,Frames,ref callbacks);created=true;
                // There are no setSampleRate, setClockSource, outputReady, future or controlPanel calls.
            }catch{Dispose();throw;}
        }
        public void Start(){if(driver==null||!created)throw new InvalidOperationException("Prepare the selected input first.");startedTick=Environment.TickCount;accepting=true;driver.Start();started=true;}
        private void Switch(int index,bool direct) {
            if(!accepting)return;
            try {
                for(int c=0;c<Channels;c++){
                    IntPtr source=index==0?buffers[c].first:buffers[c].second;if(source==IntPtr.Zero)throw new InvalidOperationException("The ASIO input buffer is unavailable.");
                    switch(types[c]){
                        case AsioSampleType.Int32LSB:Marshal.Copy(source,intScratch,0,Frames);for(int f=0;f<Frames;f++)samples[f*Channels+c]=(float)(intScratch[f]/2147483648.0);break;
                        case AsioSampleType.Int16LSB:Marshal.Copy(source,shortScratch,0,Frames);for(int f=0;f<Frames;f++)samples[f*Channels+c]=shortScratch[f]/32768f;break;
                        case AsioSampleType.Int24LSB:Marshal.Copy(source,byteScratch,0,byteScratch.Length);for(int f=0;f<Frames;f++){int n=f*3,value=byteScratch[n]|byteScratch[n+1]<<8|byteScratch[n+2]<<16;if((value&0x800000)!=0)value|=unchecked((int)0xff000000);samples[f*Channels+c]=value/8388608f;}break;
                        case AsioSampleType.Float32LSB:Marshal.Copy(source,floatScratch,0,Frames);for(int f=0;f<Frames;f++)samples[f*Channels+c]=floatScratch[f];break;
                    }
                }
                var handler=Block;if(handler!=null)handler(samples,Frames);Interlocked.Increment(ref Blocks);Interlocked.Add(ref FramesCaptured,Frames);
            }catch(Exception error){Failure=error.Message;accepting=false;}
        }
        private IntPtr TimeSwitch(IntPtr time,int index,bool direct){Switch(index,direct);return IntPtr.Zero;}
        private void RateChanged(double rate){if((int)Math.Round(rate)!=SampleRate){Failure="The audio device sample rate changed. Reconnect the selected input.";accepting=false;}}
        private int Message(AsioMessageSelector selector,int value,IntPtr message,IntPtr opt){
            if(selector==AsioMessageSelector.kAsioEngineVersion)return 2;
            if(selector==AsioMessageSelector.kAsioSelectorSupported)return value==(int)AsioMessageSelector.kAsioResetRequest||value==(int)AsioMessageSelector.kAsioResyncRequest||value==(int)AsioMessageSelector.kAsioLatenciesChanged?1:0;
            if(selector==AsioMessageSelector.kAsioResyncRequest){
                // Zoom L-20 and similar USB ASIO drivers routinely emit resync during clock lock/startup.
                // Count and absorb it instead of immediately tearing down the stream.
                ResyncCount++;return 1;
            }
            if(selector==AsioMessageSelector.kAsioResetRequest){
                // Ignore transient reset requests during the first 2.5s of driver startup/handshake.
                int elapsed=unchecked(Environment.TickCount-(int)startedTick);
                if(elapsed>=0&&elapsed<2500&&Interlocked.Read(ref Blocks)<5){ResyncCount++;return 1;}
                Failure="The audio driver requested a reset. Reconnect the selected input.";accepting=false;return 1;
            }
            return 0;
        }
        public void Dispose(){accepting=false;try{if(driver!=null){try{if(started)driver.Stop();}finally{try{if(created)driver.DisposeBuffers();}finally{try{driver.ReleaseComAsioDriver();}finally{driver=null;}}}}}finally{if(pinned.IsAllocated)pinned.Free();created=started=false;if(samples!=null)Array.Clear(samples,0,samples.Length);}}
    }
}
