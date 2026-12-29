'use strict';
const $=id=>document.getElementById(id),params=new URLSearchParams(location.hash.slice(1));
const connectionParam=new URLSearchParams(location.search).get('connection'),connectionMode=['wifi','hotspot'].includes(connectionParam)?connectionParam:'lan';
const storeKey='iowo.pairing.v1'+(connectionMode==='lan'?'':'.'+connectionMode);let stored={};try{stored=JSON.parse(localStorage.getItem(storeKey)||'{}');}catch{}
let token=params.get('token')||stored.token||'';
let camera=Number(params.get('camera'))||stored.camera||0,deviceId=params.get('device')||stored.deviceId||'',stream=null,pc=null,socket=null,running=false,starting=false,studioReady=false,makingOffer=false,retry=null,wakeLock=null,iceQueue=[],authError=false,signalQueue=Promise.resolve(),dimmed=false,statusTimer=null,dimTimer=null,pairSocket=null;
function saveIdentity(){try{localStorage.setItem(storeKey,JSON.stringify({token,deviceId,camera}));}catch{status('Browser storage is unavailable; this phone may need pairing again.',true);}}
if(/^[a-f0-9]{64}$/.test(token))saveIdentity();
function requestPair(){if(pairSocket&&[WebSocket.OPEN,WebSocket.CONNECTING].includes(pairSocket.readyState))return;status('Waiting for approval on the laptop…');
  const ws=new WebSocket('wss://'+location.host+'/signal');pairSocket=ws;
  ws.onopen=()=>ws.send(JSON.stringify({type:'hello',role:'requestPair',name:/iPhone|iPad/.test(navigator.userAgent)?'iPhone camera':/Android/.test(navigator.userAgent)?'Android camera':'Phone camera'}));
  const keepAlive=setInterval(()=>{if(ws.readyState===WebSocket.OPEN)ws.send(JSON.stringify({type:'ping'}));},10000);
  ws.onmessage=e=>{const m=JSON.parse(e.data);if(m.type==='pairApproved'){token=m.token;deviceId=m.deviceId;camera=m.slot;saveIdentity();ws.close();status('Approved. Tap Start camera to connect.');}
    else if(m.type==='pairingUnavailable')status(m.message,true);};
  ws.onclose=()=>{clearInterval(keepAlive);if(pairSocket===ws)pairSocket=null;};ws.onerror=()=>status('Could not reach Studio. Check the selected phone network and router Wi-Fi.',true);
}
function saved(key,value){const storageKey='iowo.phone.'+(deviceId||token?.slice(0,16)||'unknown');try{if(value!==undefined)localStorage.setItem(storageKey+'.'+key,value);return localStorage.getItem(storageKey+'.'+key);}catch{return null;}}
function normalize(value={}){return {resolution:[360,540,720].includes(Number(value.resolution))?Number(value.resolution):720,bitrate:Number(value.bitrate)>=500000&&Number(value.bitrate)<=6000000?Number(value.bitrate):2500000,frameRate:[15,20,24,30].includes(Number(value.frameRate))?Number(value.frameRate):30,facingMode:value.facingMode==='user'?'user':'environment'};}
let capture=normalize();try{capture=normalize(JSON.parse(saved('capture')||'{}'));}catch{}
function status(message,error=false){$('phoneStatus').textContent=message;$('phoneStatus').classList.toggle('error',error);$('phoneStatus').classList.remove('quiet');clearTimeout(statusTimer);if(!error)statusTimer=setTimeout(()=>$('phoneStatus').classList.add('quiet'),4000);}
const send=message=>{if(socket?.readyState===WebSocket.OPEN)socket.send(JSON.stringify(message));};
const hostCandidate=c=>!c||!c.candidate||/\styp host(?:\s|$)/.test(c.candidate);
function closePeer(){if(pc)pc.close();pc=null;iceQueue=[];makingOffer=false;$('phoneTally').textContent='STANDBY';document.body.classList.remove('on-air');}
async function wake(){try{if(running&&document.visibilityState==='visible'&&'wakeLock' in navigator&&(!wakeLock||wakeLock.released)){wakeLock=await navigator.wakeLock.request('screen');wakeLock.addEventListener('release',()=>{if(running&&document.visibilityState==='visible')setTimeout(wake,1000);});}}catch{}}
async function enterFullscreen(){try{if(!document.fullscreenElement&&document.documentElement.requestFullscreen)await document.documentElement.requestFullscreen();}catch{}}
function dim(){if(!running)return;dimmed=true;$('dimOverlay').hidden=false;$('dimOverlay').classList.remove('quiet');clearTimeout(dimTimer);dimTimer=setTimeout(()=>$('dimOverlay').classList.add('quiet'),2500);wake();}
function restore(){dimmed=false;$('dimOverlay').hidden=true;clearTimeout(dimTimer);wake();}
function constraints(){return {facingMode:{ideal:capture.facingMode},width:{ideal:Math.round(capture.resolution*16/9)},height:{ideal:capture.resolution},aspectRatio:{ideal:16/9},frameRate:{ideal:capture.frameRate,max:capture.frameRate}};}
async function acquire(){return navigator.mediaDevices.getUserMedia({audio:false,video:constraints()});}
async function tune(sender){try{const settings=sender.getParameters();if(!settings.encodings?.length)settings.encodings=[{}];settings.encodings[0].maxBitrate=capture.bitrate;settings.encodings[0].maxFramerate=capture.frameRate;await sender.setParameters(settings);}catch{}}
function reportCameraZoom(error=''){
  const track=stream?.getVideoTracks()[0];
  try{
    const range=track?.getCapabilities?.().zoom,settings=track?.getSettings?.();
    if(range&&Number.isFinite(range.min)&&Number.isFinite(range.max)&&range.min>0&&range.max>range.min){
      send({type:'cameraZoomStatus',supported:true,min:range.min,max:range.max,step:range.step||0.01,value:settings?.zoom??range.min,error});return;
    }
  }catch{}
  send({type:'cameraZoomStatus',supported:false,error});
}
async function setCameraZoom(value){
  const track=stream?.getVideoTracks()[0];if(!track){reportCameraZoom('Camera is not running.');return;}
  try{
    const range=track.getCapabilities?.().zoom;
    if(!range||!Number.isFinite(range.min)||!Number.isFinite(range.max)||range.max<=range.min||!Number.isFinite(value))throw Error('Phone camera zoom is not available.');
    const desired=Math.min(range.max,Math.max(range.min,value));
    const current=track.getConstraints?.()||{};
    const advanced=(current.advanced||[]).map(item=>{const copy={...item};delete copy.zoom;return copy;}).filter(item=>Object.keys(item).length);
    await track.applyConstraints({...current,advanced:[...advanced,{zoom:desired}]});
    const actual=track.getSettings?.().zoom;
    if(!Number.isFinite(actual)||Math.abs(actual-desired)>Math.max(.02,(range.step||0)*1.1))throw Error('The phone did not confirm this zoom setting.');
    reportCameraZoom();
  }catch(error){reportCameraZoom(error.message||'Unable to change phone zoom.');}
}
async function applyCapture(value){const next=normalize(value),previous=capture;capture=next;saved('capture',JSON.stringify(capture));if(!running||!stream)return;
  try{
    if(previous.facingMode!==next.facingMode){stream.getTracks().forEach(t=>t.stop());const replacement=await acquire();if(!running){replacement.getTracks().forEach(t=>t.stop());return;}stream=replacement;$('localVideo').srcObject=stream;const sender=pc?.getSenders().find(s=>s.track?.kind==='video');if(sender)await sender.replaceTrack(stream.getVideoTracks()[0]);await $('localVideo').play();}
    else if(previous.resolution!==next.resolution||previous.frameRate!==next.frameRate)await stream.getVideoTracks()[0].applyConstraints(constraints());
    for(const sender of pc?.getSenders()||[])if(sender.track)await tune(sender);
  }catch(error){status('Camera setting could not be applied: '+error.message,true);}finally{reportCameraZoom();}
}
async function offer(){if(!running||!stream||!studioReady||makingOffer)return;makingOffer=true;if(pc)pc.close();iceQueue=[];const current=new RTCPeerConnection({iceServers:[],bundlePolicy:'max-bundle'});pc=current;
  current.onicecandidate=e=>{if(e.candidate&&hostCandidate(e.candidate))send({type:'candidate',candidate:e.candidate.toJSON()});};
  current.onconnectionstatechange=()=>{if(pc!==current)return;const state=current.connectionState;if(state==='connected'){status('Connected');for(const sender of current.getSenders())if(sender.track)tune(sender);}if(state==='failed'){status('Reconnecting…',true);setTimeout(()=>{if(pc===current){makingOffer=false;offer();}},1500);}};
  for(const track of stream.getVideoTracks())current.addTrack(track,stream);
  try{await current.setLocalDescription(await current.createOffer());if(pc===current)send({type:'offer',description:current.localDescription});}catch(error){status(error.message,true);}finally{if(pc===current)makingOffer=false;}
}
async function signal(message){
  if(message.type==='phoneAudioRequest'){window.iowoPhoneAudio?.request(message);return;}
  if(message.type==='hello'){authError=false;deviceId=message.deviceId||deviceId;camera=Number(message.camera)||camera;saveIdentity();window.iowoPhoneBattery?.report();}
  if(message.type==='assignment'){camera=Number(message.camera);deviceId=message.deviceId;$('cameraName').textContent=`${camera} · ${message.name}${message.placement?' · '+message.placement:''}`;saved('name',message.name);await applyCapture(message);}
  else if(message.type==='studio'){const wasReady=studioReady;studioReady=message.connected;if(studioReady){reportCameraZoom();if(!wasReady||!pc)await offer();}else{closePeer();status('Waiting for Studio…');}}
  else if(message.type==='answer'&&pc){if(!message.description||message.description.type!=='answer'||message.description.sdp.split(/\r?\n/).some(line=>line.startsWith('a=candidate:')&&!/\styp host(?:\s|$)/.test(line)))throw Error('Rejected a nonlocal answer.');await pc.setRemoteDescription(message.description);for(const candidate of iceQueue)await pc.addIceCandidate(candidate);iceQueue=[];}
  else if(message.type==='candidate'){if(!hostCandidate(message.candidate))throw Error('Rejected a nonlocal candidate.');if(pc?.remoteDescription)await pc.addIceCandidate(message.candidate);else iceQueue.push(message.candidate);}
  else if(message.type==='restart')await offer();
  else if(message.type==='cameraZoomSet')await setCameraZoom(Number(message.value));
  else if(message.type==='cameraZoomRequest')reportCameraZoom();
  else if(message.type==='cameraSuspend'){if(message.enabled){closePeer();stream?.getTracks().forEach(t=>t.stop());stream=null;$('localVideo').srcObject=null;status('Presentation Only on laptop. Camera paused to save power.');}else if(running&&!stream){try{const replacement=await acquire();if(!running){replacement.getTracks().forEach(t=>t.stop());return;}stream=replacement;$('localVideo').srcObject=stream;await $('localVideo').play();await offer();}catch(error){status('Tap Start camera to resume capture.',true);stop();}}}
  else if(message.type==='tally'){$('phoneTally').textContent=message.onAir?'ON AIR':'STANDBY';document.body.classList.toggle('on-air',!!message.onAir);}
  else if(message.type==='authError'){authError=true;status('This phone needs pairing again. Open the shared link and tap Start camera.',true);try{localStorage.removeItem(storeKey);}catch{} token='';stop();requestPair();}
}
let signalActivity=0,signalStarted=0;
function checkConnection(){if(!running)return;const now=performance.now();if(socket?.readyState===WebSocket.OPEN){if(now-signalActivity>35000){status('Local connection stalled. Reconnecting…',true);socket.close();}else send({type:'ping'});}else if(socket?.readyState===WebSocket.CONNECTING){if(now-signalStarted>20000)socket.close();}else if(!socket||socket.readyState===WebSocket.CLOSED){clearTimeout(retry);connect();}}
function connect(){if(!running||socket&&[WebSocket.OPEN,WebSocket.CONNECTING].includes(socket.readyState))return;clearTimeout(retry);signalStarted=signalActivity=performance.now();const current=new WebSocket('wss://'+location.host+'/signal');socket=current;
  current.onopen=()=>send({type:'hello',role:'phone',camera,deviceId,token,name:saved('name')||(/iPhone|iPad/.test(navigator.userAgent)?'iPhone camera':/Android/.test(navigator.userAgent)?'Android camera':'Phone camera')});
  current.onmessage=e=>{if(socket!==current)return;signalActivity=performance.now();signalQueue=signalQueue.catch(()=>{}).then(()=>signal(JSON.parse(e.data))).catch(error=>status(error.message,true));};
  current.onclose=()=>{if(socket!==current)return;window.iowoPhoneAudio?.disconnect();studioReady=false;closePeer();if(running){if(!authError)status('Reconnecting to Studio…',true);retry=setTimeout(connect,authError?5000:1500);}};
  current.onerror=()=>{if(!authError)status('Waiting for the local Studio connection…',true);};
}
async function start(){if(running||starting)return;if(!/^[a-f0-9]{64}$/.test(token||'')){requestPair();return;}if(!window.isSecureContext||!navigator.mediaDevices){status('Follow the phone browser instructions in Studio. If camera access stays blocked, open Camera settings > Help.',true);return;}
  starting=true;$('startPhone').disabled=true;
  try{stream=await acquire();$('localVideo').srcObject=stream;await $('localVideo').play();running=true;$('startGate').hidden=true;$('dimScreen').hidden=false;saved('remember','yes');await wake();status('Connecting…');connect();}
  catch(error){stream?.getTracks().forEach(t=>t.stop());stream=null;status('Tap Start camera to retry: '+error.message,true);}
  finally{starting=false;$('startPhone').disabled=false;}
}
function stop(){window.iowoPhoneAudio?.disconnect();running=false;clearTimeout(retry);restore();socket?.close();closePeer();stream?.getTracks().forEach(t=>t.stop());stream=null;$('localVideo').srcObject=null;wakeLock?.release();$('startGate').hidden=false;$('dimScreen').hidden=true;}
$('startPhone').onclick=()=>{enterFullscreen();start();};$('localVideo').onclick=enterFullscreen;$('dimScreen').onclick=event=>{event.stopPropagation();enterFullscreen();dim();};$('dimOverlay').onclick=restore;
document.addEventListener('visibilitychange',()=>{if(running&&document.visibilityState==='visible'){wake();checkConnection();if(pc?.connectionState==='failed')offer();}});window.addEventListener('online',checkConnection);window.addEventListener('pagehide',stop);window.addEventListener('pageshow',()=>{if(saved('remember')==='yes')start();});setInterval(checkConnection,10000);
$('cameraName').textContent=camera?`Camera ${camera}`:'Studio Camera';
window.iowoPhoneTest={start,dim,restore,identityKey:storeKey,checkConnection,state:()=>({running,dimmed,capture:{...capture},trackState:stream?.getVideoTracks()[0]?.readyState,connectionState:pc?.connectionState}),fullscreen:enterFullscreen};
if(saved('remember')==='yes')start();
else if(!token)requestPair();
