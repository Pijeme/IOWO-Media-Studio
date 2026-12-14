(()=>{
 let Processor;class Base{constructor(){this.port={postMessage:()=>{}};}}
 const execute=new Function('AudioWorkletProcessor','registerProcessor','sampleRate',window.audioWorkletSource);execute(Base,(name,type)=>Processor=type,48000);const monitor=new Processor();
 function packet(sequence,frames=960,rate=48000){const buffer=new ArrayBuffer(16+frames*4),d=new DataView(buffer);d.setUint32(0,0x41574f49,true);d.setUint32(4,rate,true);d.setUint32(8,sequence,true);d.setUint32(12,frames,true);for(let i=0;i<frames;i++){d.setInt16(16+i*4,8192,true);d.setInt16(18+i*4,-8192,true);}return buffer;}
 const left=new Float32Array(128),right=new Float32Array(128),process=()=>monitor.process([],[[left,right]]),feed=i=>monitor.port.onmessage({data:{buffer:packet(i)}});
 for(let i=1;i<=6;i++)feed(i);process();process();if(!left.every(x=>Math.abs(x-.25)<.0001)||!right.every(x=>Math.abs(x+.25)<.0001))throw Error('Remote stereo decoder/resampler changed channel order or level.');
 const before=monitor.count;feed(8);if(monitor.count!==before+1920||monitor.missing!==1||!monitor.ready)throw Error('A missing packet must be concealed without flushing queued music.');
 const duplicate=monitor.count;feed(8);if(monitor.count!==duplicate)throw Error('Duplicate packet was replayed.');
 for(let i=9;i<100;i++)feed(i);if(monitor.count>48000*.35||monitor.dropped<=0)throw Error('Worklet monitoring buffer accumulated stale audio.');
 // Deliver in 60 ms bursts, while rendering continuously at the audio clock.
 monitor.reset();let seq=1;for(;seq<=9;seq++)feed(seq);
 for(let burst=0;burst<60;burst++){for(let block=0;block<22;block++)process();for(let i=0;i<3;i++)feed(seq++);}
 if(monitor.underruns||!monitor.ready)throw Error('Short network bursts interrupted playback.');
 for(let i=0;i<300;i++)process();if(!monitor.underruns||monitor.targetMs<=120)throw Error('Underrun did not increase buffering.');
 monitor.port.onmessage({data:{reset:true}});process();if(left.some(x=>x!==0)||right.some(x=>x!==0))throw Error('Stopping listening must silence buffered samples.');
 monitor.port.onmessage({data:{buffer:packet(1,882,44100)}});if(monitor.rate!==44100||monitor.count!==882)throw Error('Source sample rate was not adopted.');
 const count=monitor.count;monitor.port.onmessage({data:{buffer:packet(2,960,0)}});if(monitor.count!==count)throw Error('Invalid sample rate accepted.');
 return {ok:true,stereo:true,bounded:true,burstDelivery:true,gapConcealment:true,adaptiveBuffer:true,resetSilence:true,noAudioDeviceOpened:true};
})()
