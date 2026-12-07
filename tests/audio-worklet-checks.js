(()=>{
 let Processor;class Base{constructor(){this.port={postMessage:()=>{}};}}
 const execute=new Function('AudioWorkletProcessor','registerProcessor','sampleRate',window.audioWorkletSource);execute(Base,(name,type)=>Processor=type,48000);const monitor=new Processor();
 function packet(sequence,frames=960,rate=48000){const buffer=new ArrayBuffer(16+frames*4),d=new DataView(buffer);d.setUint32(0,0x41574f49,true);d.setUint32(4,rate,true);d.setUint32(8,sequence,true);d.setUint32(12,frames,true);for(let i=0;i<frames;i++){d.setInt16(16+i*4,8192,true);d.setInt16(18+i*4,-8192,true);}return buffer;}
 for(let i=1;i<=6;i++)monitor.port.onmessage({data:{buffer:packet(i)}});const left=new Float32Array(128),right=new Float32Array(128);monitor.process([],[[left,right]]);if(!left.every(x=>Math.abs(x-.25)<.0001)||!right.every(x=>Math.abs(x+.25)<.0001))throw Error('Remote stereo decoder/resampler changed channel order or level.');
 for(let i=7;i<100;i++)monitor.port.onmessage({data:{buffer:packet(i)}});if(monitor.count>48000*.2||monitor.dropped<=0)throw Error('Worklet monitoring buffer accumulated stale audio.');monitor.port.onmessage({data:{reset:true}});monitor.process([],[[left,right]]);if(left.some(x=>x!==0)||right.some(x=>x!==0))throw Error('Stopping listening must silence buffered samples.');
 return {ok:true,stereo:true,bounded:true,resetSilence:true,noAudioDeviceOpened:true};
})()
