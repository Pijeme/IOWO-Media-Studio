'use strict';
(()=>{
 let requested=false,session='',version=-1,context=null,microphone=null,node=null,starting=false;
 const button=document.createElement('button');button.id='phoneMicrophone';button.type='button';button.hidden=true;document.getElementById('cameraStage').appendChild(button);
 function text(value){button.textContent=value;button.setAttribute('aria-pressed',String(!!microphone));}
 async function stop(){const old=context;context=null;if(node){node.port.onmessage=null;node.disconnect();}node=null;microphone?.getTracks().forEach(t=>t.stop());microphone=null;text('Enable microphone for Studio');if(old)try{await old.close();}catch{}}
 async function start(){if(starting||microphone||!requested)return;starting=true;const expected=session;text('Allow microphone access…');let acquired=null,created=null;
  try{const Audio=window.AudioContext||window.webkitAudioContext;try{created=new Audio({sampleRate:48000,latencyHint:'interactive'});}catch{created=new Audio();}await created.resume();acquired=await navigator.mediaDevices.getUserMedia({audio:{channelCount:1,echoCancellation:false,noiseSuppression:false,autoGainControl:false},video:false});if(!requested||session!==expected){acquired.getTracks().forEach(t=>t.stop());await created.close();return;}await created.audioWorklet.addModule('phone-audio-worklet.js');if(!requested||session!==expected){acquired.getTracks().forEach(t=>t.stop());await created.close();return;}
   context=created;microphone=acquired;node=new AudioWorkletNode(context,'iowo-phone-microphone',{numberOfInputs:1,numberOfOutputs:1,outputChannelCount:[1]});context.createMediaStreamSource(microphone).connect(node);node.connect(context.destination);
   node.port.onmessage=e=>{if(!requested||!microphone||socket?.readyState!==WebSocket.OPEN||socket.bufferedAmount>16000)return;const bytes=new Uint8Array(e.data);let binary='';for(const b of bytes)binary+=String.fromCharCode(b);send({type:'phoneAudioFrame',session,pcm:btoa(binary)});};
   microphone.getAudioTracks()[0].onended=()=>stop();text('Microphone ON · tap to stop');
  }catch(error){acquired?.getTracks().forEach(t=>t.stop());if(created&&created!==context)try{await created.close();}catch{}await stop();text('Microphone blocked · tap to retry');send({type:'phoneAudioStatus',message:'Microphone permission or audio capture failed.'});}finally{starting=false;}
 }
 button.onclick=()=>{if(microphone)stop();else start();};
 window.iowoPhoneAudio={request(message){if(Number(message.version)<version)return;version=Number(message.version);requested=!!message.enabled;session=message.session||'';button.hidden=!requested;if(!requested)stop();else text(microphone?'Microphone ON · tap to stop':'Enable microphone for Studio');},disconnect(){requested=false;session='';version=-1;button.hidden=true;stop();},state:()=>({requested,active:!!microphone,starting})};
 window.addEventListener('pagehide',()=>window.iowoPhoneAudio.disconnect());
})();
