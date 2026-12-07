'use strict';
// A fixed mono PCM16/48kHz/20ms packet format, resampled from the actual context rate.
class IOWOPhoneMicrophone extends AudioWorkletProcessor {
 constructor(){super();this.step=sampleRate/48000;this.at=0;this.next=0;this.previous=0;this.packet=new Int16Array(960);this.used=0;}
 process(inputs,outputs){for(const output of outputs)for(const channel of output)channel.fill(0);const input=inputs[0]?.[0];if(!input)return true;
  for(const value of input){while(this.next<=this.at){const fraction=this.at?this.next-this.at+1:1,sample=this.previous+(value-this.previous)*fraction;this.packet[this.used++]=Math.round(Math.max(-1,Math.min(1,Number.isFinite(sample)?sample:0))*32767);this.next+=this.step;if(this.used===960){this.port.postMessage(this.packet.buffer,[this.packet.buffer]);this.packet=new Int16Array(960);this.used=0;}}this.previous=value;this.at++;}return true;
 }
}
registerProcessor('iowo-phone-microphone',IOWOPhoneMicrophone);
