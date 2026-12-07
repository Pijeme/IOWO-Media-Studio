(()=>{
 for(const rate of [44100,48000,96000]){
  let Processor;const packets=[];
  class Base{constructor(){this.port={postMessage:b=>packets.push(new Int16Array(b))};}}
  new Function('AudioWorkletProcessor','registerProcessor','sampleRate',window.phoneAudioWorkletSource)(Base,(name,type)=>Processor=type,rate);
  const mic=new Processor(),output=new Float32Array(128);let offset=0;
  while(offset<rate){const count=Math.min(128,rate-offset),input=new Float32Array(count);for(let i=0;i<count;i++)input[i]=.5*Math.sin(2*Math.PI*440*(offset+i)/rate);output.fill(1);mic.process([[input]],[[output]]);if(output.some(x=>x!==0))throw Error('Phone capture played its microphone through its own speaker.');offset+=count;}
  const count=packets.reduce((sum,p)=>sum+p.length,0)+mic.used;if(Math.abs(count-48000)>2||packets.some(p=>p.length!==960))throw Error('Microphone resampling or packet duration failed at '+rate);
  let sample=0,error=0;for(const p of packets)for(const value of p){error=Math.max(error,Math.abs(value/32767-.5*Math.sin(2*Math.PI*440*sample/48000)));sample++;}if(error>.003)throw Error('Microphone pitch/level changed at '+rate+': '+error);
 }
 return {ok:true,rates:[44100,48000,96000],monoPcm16:true,packetFrames:960,noSpeakerOutput:true};
})()
