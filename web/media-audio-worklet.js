'use strict';
// Only a 20 ms, stereo PCM block is sent; this node produces no audible output.
class IowoMediaPcm extends AudioWorkletProcessor {
  constructor(){super();this.epoch=0;this.enabled=false;this.at=0;this.block=new Int16Array(1920);this.port.onmessage=e=>{this.epoch=e.data.epoch;this.enabled=!!e.data.enabled;this.at=0;};}
  process(inputs,outputs){for(const out of outputs)for(const ch of out)ch.fill(0);if(!this.enabled)return true;const input=inputs[0],a=input?.[0],b=input?.[1]||a;if(!a||!a.length)return true;for(let i=0;i<a.length;i++){const pcm=v=>Math.round(Math.max(-1,Math.min(1,Number.isFinite(v)?v:0))*32767);this.block[this.at++]=pcm(a[i]);this.block[this.at++]=pcm(b[i]);if(this.at===this.block.length){const buffer=this.block.buffer;this.port.postMessage({epoch:this.epoch,buffer},[buffer]);this.block=new Int16Array(1920);this.at=0;}}return true;}
}
registerProcessor('iowo-media-pcm',IowoMediaPcm);
