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
 const dlg=document.createElement('dialog');
 dlg.id='phoneMicPrompt';
 dlg.style.cssText='max-width:340px;width:90vw;padding:18px;border-radius:14px;border:1px solid #38bdf8;background:#0f172a;color:#f1f5f9;box-shadow:0 20px 50px rgba(0,0,0,.7)';
 dlg.innerHTML='<h2 style="margin:0 0 8px;font-size:17px;color:#fff">Allow Microphone for Studio</h2><p style="margin:0 0 14px;font-size:13px;line-height:1.5;color:#cbd5e1">The laptop requested this phone\u2019s microphone for live audio. Tap <strong>Allow Microphone</strong> below and choose Allow on your browser prompt to send sound.</p><div style="display:flex;gap:8px;justify-content:flex-end"><button id="phoneMicLater" type="button" style="padding:9px 14px;border-radius:8px;border:1px solid #334155;background:#1e293b;color:#cbd5e1;font-weight:600">Not now</button><button id="phoneMicAllow" type="button" style="padding:9px 14px;border-radius:8px;border:0;background:linear-gradient(135deg,#0ea5e9,#6366f1);color:#fff;font-weight:700">Allow Microphone</button></div>';
 document.body.appendChild(dlg);
 dlg.querySelector('#phoneMicLater').onclick=()=>{if(dlg.open)dlg.close();};
 dlg.querySelector('#phoneMicAllow').onclick=()=>{if(dlg.open)dlg.close();start();};
 button.onclick=()=>{if(microphone)stop();else start();};
 window.iowoPhoneAudio={request(message){if(Number(message.version)<version)return;const wasRequested=requested;version=Number(message.version);requested=!!message.enabled;session=message.session||'';button.hidden=!requested;if(!requested){if(dlg.open)dlg.close();stop();}else{text(microphone?'Microphone ON · tap to stop':'Enable microphone for Studio');if(!microphone&&!wasRequested&&!dlg.open)try{dlg.showModal();}catch{}}},disconnect(){requested=false;session='';version=-1;button.hidden=true;if(dlg.open)dlg.close();stop();},state:()=>({requested,active:!!microphone,starting})};
 window.addEventListener('pagehide',()=>window.iowoPhoneAudio.disconnect());
})();
