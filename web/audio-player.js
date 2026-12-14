'use strict';
window.IOWOAudioPlayer=class {
 constructor(status=()=>{},onState=()=>{}){this.status=status;this.onState=onState;this.context=null;this.node=null;this.gain=null;this.socket=null;this.packets=0;this.volume=.6;this.timer=null;this.generation=0;this.phase='off';this.preparing=null;}
 phaseChanged(value,message){this.phase=value;if(message)this.status(message);this.onState(value);}
 async prepare({automatic=false}={}){
  if(!this.context||this.context.state==='closed'){this.context=new (window.AudioContext||window.webkitAudioContext)({latencyHint:'interactive'});this.node=null;this.gain=null;this.preparing=null;this.context.onstatechange=()=>{if(this.socket&&this.context.state!=='running')this.phaseChanged('paused','Phone audio paused · tap Listen to resume');};}
  // Resume directly from the Listen tap before loading the worklet (Safari gesture requirement).
  const resume=this.context.resume();if(automatic){let timer;try{await Promise.race([resume,new Promise((_,reject)=>{timer=setTimeout(()=>reject(Error('Tap any control to enable sound.')),400);})]);}finally{clearTimeout(timer);}}else await resume;if(!this.context.audioWorklet)throw Error('This browser needs an update for audio monitoring.');
  if(!this.node){if(!this.preparing)this.preparing=(async()=>{await this.context.audioWorklet.addModule('audio-worklet.js');this.node=new AudioWorkletNode(this.context,'iowo-monitor',{numberOfInputs:0,numberOfOutputs:1,outputChannelCount:[2]});this.gain=this.context.createGain();this.gain.gain.value=this.volume;this.node.connect(this.gain).connect(this.context.destination);this.node.port.onmessage=e=>{this.lastStats=e.data;};})();try{await this.preparing;}finally{this.preparing=null;}}
  if(this.context.state!=='running')throw Error('Tap Listen again to allow sound on this device.');
 }
 async start(url,token,options={}){const version=++this.generation;this.phaseChanged('connecting','Connecting to local mix…');try{await this.prepare(options);}catch(error){if(version===this.generation)this.phaseChanged('error',error.message);throw error;}if(version!==this.generation)return false;this.stopSocket();this.node.port.postMessage({reset:true});this.packets=0;const ws=this.socket=new WebSocket(url);ws.binaryType='arraybuffer';
  ws.onopen=()=>ws.send(JSON.stringify({type:'hello',role:'audioListen',token,source:options.source||'studio'}));
  ws.onmessage=e=>{if(this.socket!==ws)return;if(e.data instanceof ArrayBuffer){this.packets++;this.node.port.postMessage({buffer:e.data},[e.data]);if(this.packets===1)this.phaseChanged('listening','Listening · phone speaker / connected headphones');return;}let m;try{m=JSON.parse(e.data);}catch{return;}if(m.type==='audioApproved')this.phaseChanged('waiting','Connected · waiting for the laptop’s broadcast audio');else if(m.type==='unavailable'){this.stopSocket();this.node.port.postMessage({reset:true});this.context.suspend().catch(()=>{});this.phaseChanged('error',m.message);}};
  ws.onclose=()=>{if(this.socket===ws){this.stopSocket();this.node.port.postMessage({reset:true});this.context.suspend().catch(()=>{});this.phaseChanged('disconnected','Listening disconnected · tap Listen to reconnect');}};
  ws.onerror=()=>{if(this.socket===ws){this.stopSocket();this.node.port.postMessage({reset:true});this.context.suspend().catch(()=>{});this.phaseChanged('error','Cannot listen. Check the local connection and pairing.');}};
  this.timer=setInterval(()=>{if(ws.readyState===WebSocket.OPEN)ws.send(JSON.stringify({type:'ping'}));},10000);return true;
 }
 setVolume(value){this.volume=Math.max(0,Math.min(1,Number(value)||0));if(this.gain)this.gain.gain.setTargetAtTime(this.volume,this.context.currentTime,.015);}
 stopSocket(){clearInterval(this.timer);this.timer=null;if(this.socket){const ws=this.socket;this.socket=null;ws.onclose=ws.onerror=ws.onmessage=null;ws.close();}}
 stop(){this.generation++;this.stopSocket();if(this.node)this.node.port.postMessage({reset:true});if(this.context&&this.context.state!=='closed')this.context.suspend().catch(()=>{});this.phaseChanged('off','Listening off · speaker or headphones available');}
};
