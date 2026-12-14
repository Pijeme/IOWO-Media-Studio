'use strict';
class IOWOMonitor extends AudioWorkletProcessor {
 constructor(){super();this.capacity=192000;this.left=new Float32Array(this.capacity);this.right=new Float32Array(this.capacity);this.rate=48000;this.ticks=0;this.reset();this.port.onmessage=event=>this.receive(event.data);}
 reset(){this.read=this.write=this.count=0;this.phase=0;this.ready=false;this.sequence=0;this.targetMs=120;this.blend=0;this.lastL=this.lastR=0;this.dropped=this.underruns=this.missing=0;}
 receive(m){
  if(m.reset){this.reset();return;}if(!(m.buffer instanceof ArrayBuffer))return;
  const data=new DataView(m.buffer);if(data.byteLength<16||data.getUint32(0,true)!==0x41574f49)return;
  const rate=data.getUint32(4,true),sequence=data.getUint32(8,true),frames=data.getUint32(12,true);
  if(rate<8000||rate>384000||frames<1||frames>Math.min(8192,rate/10)||data.byteLength!==16+frames*4)return;
  if(this.rate!==rate||sequence===1&&this.sequence>1){this.reset();this.rate=rate;}
  let gap=0;if(this.sequence){const delta=(sequence-this.sequence)|0;if(delta<=0)return;gap=delta-1;}
  if(gap>3){this.read=this.write;this.count=0;this.phase=0;this.ready=false;this.blend=0;this.missing+=gap;gap=0;}
  const conceal=Math.min(gap,3)*Math.round(rate/50),limit=Math.min(this.capacity-2,Math.round(rate*.35)),drop=Math.max(0,this.count+conceal+frames-limit);
  if(drop){this.read=(this.read+drop)%this.capacity;this.count=Math.max(0,this.count-drop);this.phase=0;this.blend=0;this.dropped+=drop;}
  const previous=(this.write+this.capacity-1)%this.capacity,fromL=this.count?this.left[previous]:this.lastL,fromR=this.count?this.right[previous]:this.lastR,toL=data.getInt16(16,true)/32768,toR=data.getInt16(18,true)/32768;
  for(let i=0;i<conceal;i++){const t=(i+1)/(conceal+1);this.push(fromL+(toL-fromL)*t,fromR+(toR-fromR)*t);}this.missing+=gap;
  for(let i=0;i<frames;i++)this.push(data.getInt16(16+i*4,true)/32768,data.getInt16(18+i*4,true)/32768);
  this.sequence=sequence;
 }
 push(l,r){this.left[this.write]=l;this.right[this.write]=r;this.write=(this.write+1)%this.capacity;this.count++;}
 process(inputs,outputs){
  const output=outputs[0];if(!output?.[0])return true;const target=this.rate*this.targetMs/1000;
  if(!this.ready&&this.count>=target){this.ready=true;this.blend=0;}
  const ratio=this.rate/sampleRate*(1+Math.max(-.005,Math.min(.005,(this.count-target)/Math.max(1,target)*.004)));
  for(let i=0;i<output[0].length;i++){
   if(!this.ready||this.count<2){if(this.ready){this.underruns++;this.ready=false;this.targetMs=Math.min(240,this.targetMs+30);this.blend=0;}this.lastL*=.96;this.lastR*=.96;output[0][i]=this.lastL;if(output[1])output[1][i]=this.lastR;continue;}
   const next=(this.read+1)%this.capacity,l=this.left[this.read]*(1-this.phase)+this.left[next]*this.phase,r=this.right[this.read]*(1-this.phase)+this.right[next]*this.phase;
   this.blend=Math.min(1,this.blend+1/128);this.lastL=l*this.blend+this.lastL*(1-this.blend);this.lastR=r*this.blend+this.lastR*(1-this.blend);output[0][i]=this.lastL;if(output[1])output[1][i]=this.lastR;
   this.phase+=ratio;const consumed=Math.floor(this.phase);this.phase-=consumed;const actual=Math.min(consumed,this.count);this.read=(this.read+actual)%this.capacity;this.count-=actual;
  }
  if(++this.ticks%200===0)this.port.postMessage({bufferMs:this.count*1000/this.rate,targetMs:this.targetMs,underruns:this.underruns,dropped:this.dropped,missing:this.missing,ready:this.ready});return true;
 }
}
registerProcessor('iowo-monitor',IOWOMonitor);