using System;
using System.Diagnostics;
using System.Threading;
using System.Web.Script.Serialization;
using Iowo;

internal static class AudioCaptureSmoke {
    // Run only with explicit operator approval. No output device or audio-file writer exists here.
    [STAThread] private static int Main(string[] args) {
        if(args.Length<2||args[0]!="--approved-capture"){Console.Error.WriteLine("Use --approved-capture DRIVER only after operator approval.");return 2;}
        try {using(var input=new AsioInput()){
            input.Prepare(args[1]);var peaks=new double[input.Channels];long nonzero=0;
            input.Block=(samples,frames)=>{for(int f=0;f<frames;f++)for(int c=0;c<input.Channels;c++){double v=Math.Abs(samples[f*input.Channels+c]);if(v>peaks[c])peaks[c]=v;if(v>0.0000001)nonzero++;}};
            var watch=Stopwatch.StartNew();input.Start();while(watch.Elapsed.TotalSeconds<15&&input.Failure==null)Thread.Sleep(50);
            if(input.Failure!=null)throw new Exception(input.Failure);if(input.Blocks<10)throw new Exception("No usable ASIO input callbacks were received.");
            Console.WriteLine(new JavaScriptSerializer().Serialize(new{seconds=watch.Elapsed.TotalSeconds,channels=input.Channels,sampleRate=input.SampleRate,framesPerBuffer=input.Frames,blocks=input.Blocks,frames=input.FramesCaptured,nonzeroSamples=nonzero,peak=peaks,hardwareOutputBuffers=0,playbackStarted=false,audioFilesWritten=false,sampleRateChanged=false}));return 0;
        }}catch(Exception error){Console.Error.WriteLine(error.Message);return 1;}
    }
}
