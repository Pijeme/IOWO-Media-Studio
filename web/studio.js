'use strict';
const $=id=>document.getElementById(id),host=window.chrome.webview;
const slots=Array.from({length:9},(_,i)=>i+1),canvas=$('program'),ctx=canvas.getContext('2d',{alpha:false,willReadFrequently:false});
const previous=document.createElement('canvas');previous.width=1280;previous.height=720;const old=previous.getContext('2d',{alpha:false});
const background=document.createElement('canvas');background.width=1280;background.height=720;const backgroundContext=background.getContext('2d',{alpha:false});
const ledCanvas=document.createElement('canvas');ledCanvas.width=1280;ledCanvas.height=720;const ledContext=ledCanvas.getContext('2d',{alpha:false,willReadFrequently:false});
const sources=new Map(),demos={},sourceColors=['#124b62','#5b2749','#254e37','#553e21','#303b70','#4c315f','#275258','#644144','#3b4e28'];
let devices=slots.map(slot=>({id:'slot-'+slot,slot,name:'Camera '+slot,rotation:0,landscape:true,framing:'fit',paired:false}));
let config=null,socket=null,shared=null,frameBusy=false,demo=false,closed=false,lastRender=0,frames=0,published=0,rateStart=performance.now(),settingsDirty=false,totalPublished=0;
let ledShared=null,ledActive=false,ledDeviceId=null,lastLedPaint=0,ledFrameReady=false,ledFrameDirty=false,ledInterval=67,ledNativeWidth=1280,ledNativeHeight=720;
let facebookColor=null,ledColor=null,facebookImage=null,ledImage=null,draftImage=null,draftVideo=null,imageLoadVersion=0,videoLoadVersion=0,backgrounds=[];
const backgroundVideos=new Map();
let quickDeviceId=null,quickSaving=false,pendingPairSlot=null;
let lastViewTime=0,dragView=null,sliderView=null,lastViewControlsKey=null;
const bySlot=slot=>sources.get(devices.find(d=>d.slot===slot)?.id);
const switcher=new CameraSwitcher(slot=>!!bySlot(slot)&&(demo||(bySlot(slot).live&&performance.now()-bySlot(slot).lastFrame<2500)));
let noticeTimer=null;
const notice=(text,error=false)=>{const box=$('notice');if(!error&&!box.hidden&&box.classList.contains('error'))return;clearTimeout(noticeTimer);$('noticeText').textContent=text;box.classList.toggle('error',error);box.hidden=false;if(!error)noticeTimer=setTimeout(()=>{box.hidden=true;},4000);};
$('noticeClose').onclick=()=>{clearTimeout(noticeTimer);$('notice').hidden=true;};
const send=message=>{if(socket?.readyState===WebSocket.OPEN)socket.send(JSON.stringify(message));};
function buildCards(){for(const slot of slots){
  const card=document.createElement('article');card.className='source';card.id='source'+slot;
  card.innerHTML=`<button class="source-preview" data-camera="${slot}" title="Switch to camera ${slot}"><div class="source-media" id="media${slot}"></div><span class="empty" id="empty${slot}">${String(slot).padStart(2,'0')}<small>Waiting for phone</small></span><span class="source-tally" id="tally${slot}">STANDBY</span></button><div class="source-meta"><strong class="source-name" id="name${slot}"></strong><div class="source-meta-bottom"><small id="status${slot}">Disconnected</small></div></div><div class="source-stats" id="stats${slot}">Waiting for phone</div>`;
  card.querySelector('[data-camera]').onclick=()=>selectTarget(slot);$('sourceGrid').appendChild(card);
  const test=document.createElement('canvas');test.width=640;test.height=360;test.id='demo'+slot;test.hidden=true;demos[slot]=test;
  const button=document.createElement('button');button.id='switch'+slot;button.title='Camera '+slot;button.innerHTML=`<kbd>${slot}</kbd>`;button.onclick=()=>selectTarget(slot);$('switchControls').appendChild(button);
  const option=document.createElement('option');option.value=slot;option.textContent=slot;$('legacySlot').appendChild(option);
}}
function sourceFor(device){let source=sources.get(device.id);if(!source){const video=document.createElement('video');video.autoplay=true;video.playsInline=true;video.muted=true;video.disablePictureInPicture=true;video.setAttribute('playsinline','');video.setAttribute('muted','');source={id:device.id,device,video,demo:demos[device.slot],patternSlot:device.slot,view:IOWOView.create(),previewRotation:null,pc:null,live:false,lastFrame:0,queue:[],lastStats:null,generation:0,signalQueue:Promise.resolve()};video.addEventListener('resize',()=>orientSource(source));video.addEventListener('loadedmetadata',()=>orientSource(source));sources.set(device.id,source);}source.device=device;return source;}
function orientSource(source){
  for(const element of [source.video,source.demo]){const rotation=IOWOFraming.rotation(element,{landscape:true}),sideways=rotation===90;
    const transform=`translate(-50%,-50%) rotate(${rotation}deg)`;
    if(element.style.transform!==transform){element.style.width=sideways?'100cqh':'100%';element.style.height=sideways?'100cqw':'100%';element.style.transform=transform;}
  }
}
function applyDevices(next){
  const activeDevice=bySlot(switcher.active)?.id;
  if(!Array.isArray(next)||next.length!==9)return;
  devices=next.map(d=>({...d,slot:Number(d.slot),rotation:0,landscape:true,framing:'fit'}));
  for(const device of devices){const source=sourceFor(device),slot=device.slot,container=$('media'+slot);
    if(source.video.parentElement!==container)container.replaceChildren(source.video,source.demo);
    source.video.style.objectFit='contain';
    orientSource(source);
    source.video.hidden=demo;source.demo.hidden=!demo;
    if(source.video.srcObject)source.video.play().catch(()=>{});
    $('name'+slot).textContent=device.name||'Camera '+slot;$('name'+slot).title=device.name;
    $('source'+slot).title=device.name;
    $('switch'+slot).title=`${slot}: ${device.name}`;
  }
  for(const [id,source] of sources)if(!devices.some(d=>d.id===id)){if(source.pc)source.pc.close();sources.delete(id);}
  if(activeDevice){const active=sources.get(activeDevice);switcher.active=active?active.device.slot:0;}
  for(const slot of slots)displaySource(slot);refreshVisibleSources();tally();window.dispatchEvent(new Event('cameradeviceschange'));
}
function tally(){
  const active=bySlot(switcher.active)?.device;$('onAir').textContent=facebookImage instanceof HTMLVideoElement?'VIDEO':facebookImage?'IMAGE':facebookColor?'COLOR':active?`${active.slot} · ${active.name}`:'STANDBY';$('onAir').classList.toggle('live',!!active||!!facebookColor||!!facebookImage||!!window.iowoSuite?.programLabel());
  for(const slot of slots){const s=bySlot(slot);$('source'+slot).classList.toggle('active',switcher.active===slot||!!window.iowoSuite?.isOnAir(slot));if(!window.iowoLiveControls)$('switch'+slot).classList.toggle('active',switcher.active===slot||!!window.iowoSuite?.isOnAir(slot));$('tally'+slot).textContent=(switcher.active===slot||window.iowoSuite?.isOnAir(slot))?'ON AIR':'STANDBY';if(s)send({type:'tally',deviceId:s.id,camera:slot,onAir:switcher.active===slot||!!window.iowoSuite?.isOnAir(slot)});}
  refreshQuickCapture();
  if(window.iowoSuite?.programLabel())$('onAir').textContent=window.iowoSuite.programLabel();
  refreshViewControls();refreshPhoneZoom();updateOutputControls();
}
function currentViewSource(){if(window.iowoVisuals?.monitorLed())return window.iowoVisuals.focusedSource();return bySlot(switcher.active)||window.iowoSuite?.focusedSource();}function activeView(){return currentViewSource()?.view;}
function usesPhoneZoom(source){return !!source&&!demo&&!source.zoomFailed&&source.phoneZoom?.supported&&source.pc?.connectionState==='connected';}
function normalZoom(source){return usesPhoneZoom(source)?Math.max(source.phoneZoom.min,Math.min(source.phoneZoom.max,1)):1;}
function sliderToZoom(source,value){
  if(!usesPhoneZoom(source))return IOWOView.zoomFromSlider(value);
  const v=Number(value),z=source.phoneZoom,n=normalZoom(source),end=v<0?z.min:z.max;
  return n*Math.pow(end/n,Math.abs(v)/100);
}
function zoomToSlider(source,value){
  if(!usesPhoneZoom(source))return IOWOView.sliderFromZoom(value);
  const z=source.phoneZoom,n=normalZoom(source),end=value<n?z.min:z.max;
  if(Math.abs(end-n)<1e-9)return 0;
  return (value<n?-1:1)*100*Math.log(value/n)/Math.log(end/n);
}
function sendPhoneZoom(source,now){
  if(!usesPhoneZoom(source)||source.zoomPending||now-(source.zoomSentAt||0)<150)return;
  const zoom=source.phoneZoom,desired=Math.max(zoom.min,Math.min(zoom.max,source.view.zoom));
  const step=Math.max(zoom.step||.01,.001),target=Math.max(zoom.min,Math.min(zoom.max,zoom.min+Math.round((desired-zoom.min)/step)*step));
  if(Math.abs(target-zoom.value)<step*.45)return;
  source.zoomPending=true;source.zoomSentAt=now;send({type:'cameraZoomSet',deviceId:source.id,value:target});
  clearTimeout(source.zoomTimer);source.zoomTimer=setTimeout(()=>{source.zoomPending=false;source.zoomFailed=true;source.view.zoom=1;if(bySlot(switcher.active)===source){notice('Phone zoom did not respond. Using digital zoom.',true);refreshViewControls();refreshPhoneZoom();}},5000);
}
function refreshPhoneZoom(){
  const source=currentViewSource(),label=$('zoomMode');
  if(source&&usesPhoneZoom(source)&&!source.zoomModeInitialized){source.zoomModeInitialized=true;source.view.zoom=source.phoneZoom.value;lastViewControlsKey=null;notice('Using phone camera zoom.');refreshViewControls();}
  label.textContent=source?(usesPhoneZoom(source)?'Phone zoom':'Digital zoom'):'';
  label.title=usesPhoneZoom(source)?'Phone camera zoom; optical zoom is not guaranteed.':'Zoom applied by the laptop.';
}
function refreshViewControls(){const view=activeView();
  const source=currentViewSource(),phone=usesPhoneZoom(source)?source.phoneZoom:null;
  const key=[source?.id||'',view?.zoom,view?.panX,view?.panY,view?.locked,phone?.min,phone?.max].join('|');
  if(key===lastViewControlsKey)return;lastViewControlsKey=key;
  for(const id of ['zoomSlider','viewLock'])$(id).disabled=!view;
  $('zoomSlider').min=-100;$('zoomSlider').max=100;
  $('zoomSlider').value=view?zoomToSlider(source,view.zoom):0;
  $('zoomValue').textContent=(view?.zoom||1).toFixed(2)+'×';$('viewLock').setAttribute('aria-pressed',String(!!view?.locked));
  $('viewLock').setAttribute('aria-label',view?.locked?'Unlock zoom':'Lock zoom');
  $('viewLock').title=view?.locked?'Locked · zoom stays where you set it':'Unlocked · zoom returns to normal at 70% per second';
  $('viewLockShackle').setAttribute('d',view?.locked?'M8 10V6a4 4 0 0 1 8 0v4':'M8 10V6a4 4 0 0 1 8 0');
  $('programWrap').classList.toggle('view-active',!!view);
}
function endViewInteraction(){if(sliderView)sliderView.interacting=false;if(dragView)dragView.view.interacting=false;sliderView=null;dragView=null;$('programWrap').classList.remove('dragging');}
function refreshQuickCapture(){
  const liveIds=window.iowoLiveContext?.cameraIds();const available=devices.filter(d=>(d.paired||!!sources.get(d.id)?.pc)&&(!liveIds||liveIds.includes(d.id))).sort((a,b)=>a.slot-b.slot);
  if(!available.some(d=>d.id===quickDeviceId))quickDeviceId=available[0]?.id||null;
  const picker=$('quickCamera');picker.replaceChildren();
  if(!available.length)picker.appendChild(option('','No phone'));
  for(const device of available)picker.appendChild(option(device.id,'Cam '+device.slot));
  picker.value=quickDeviceId||'';const device=devices.find(d=>d.id===quickDeviceId);
  picker.title=device?`Adjust ${device.slot} · ${device.name}`:'Pair a phone in Camera settings';
  $('quickResolution').value=device?.resolution||720;$('quickBitrate').value=device?.bitrate||2500000;$('quickFps').value=device?.frameRate||30;$('quickLens').value=device?.facingMode||'environment';
  for(const control of $('quickCapture').querySelectorAll('select'))control.disabled=!device||quickSaving;
}
function saveQuickCapture(){if(!quickDeviceId||quickSaving)return;const device=devices.find(d=>d.id===quickDeviceId);if(!device)return;
  const change={type:'saveCapture',deviceId:device.id,resolution:Number($('quickResolution').value),bitrate:Number($('quickBitrate').value),frameRate:Number($('quickFps').value),facingMode:$('quickLens').value};
  quickSaving=true;for(const control of $('quickCapture').querySelectorAll('select'))control.disabled=true;
  notice(`Applying camera settings to ${device.slot} · ${device.name}…`);host.postMessage(change);
}
function select(slot){if(!Number.isInteger(slot)||slot<0||slot>9)return;const now=performance.now(),result=switcher.select(slot,now);if(result.error){notice(result.error,true);return;}const wasScene=!!window.iowoSuite?.programLabel();window.iowoSuite?.clearScene('facebook');const fromBackground=!!(facebookColor||facebookImage)||wasScene;facebookColor=null;facebookImage=null;if(fromBackground&&!result.changed){switcher.started=now;switcher.transitioning=true;}if(result.changed||fromBackground){endViewInteraction();old.drawImage(background,0,0);if(slot)quickDeviceId=bySlot(slot)?.id;tally();if(slot)notice(usesPhoneZoom(bySlot(slot))?'Using phone camera zoom.':'Using digital zoom.');}if(window.iowoLiveControls?.transition().type==='cut')switcher.transitioning=false;updateBackgroundVideos();}
function selectTarget(slot){if(window.iowoVisuals?.previewCamera(slot))return;if(!Number.isInteger(slot)||slot<0||slot>9)return;const separate=$('outputMode').value==='separate',target=separate?$('outputTarget').value:'facebook';if(slot&&!switcher.available(slot)){notice('That camera is not connected. The current output is unchanged.',true);return;}if(target==='facebook'||target==='both')select(slot);if(separate&&(target==='led'||target==='both')){window.iowoSuite?.beforeLedChange();ledColor=null;ledImage=null;ledDeviceId=slot?bySlot(slot).id:null;lastLedPaint=0;updateOutputControls();notice(slot?'Second Screen camera '+slot+' selected.':'Second Screen set to standby.');}updateBackgroundVideos();}
function updateOutputControls(){const separate=$('outputMode').value==='separate',source=ledDeviceId?sources.get(ledDeviceId):null,kind=value=>value instanceof HTMLVideoElement?'video':value?'image':null;$('outputTarget').disabled=!separate;$('outputQuick').textContent=separate?'FB '+(kind(facebookImage)|| (facebookColor?'color':switcher.active||'–'))+' · Second Screen '+(kind(ledImage)||(ledColor?'color':source?.device.slot||'–'))+' · Target: '+$('outputTarget').selectedOptions[0].textContent:'';}
function takeVisual(color,image){if(!image&&!/^#[0-9a-f]{6}$/i.test(color))return;window.iowoSuite?.clearTargetScenes();const separate=$('outputMode').value==='separate',target=separate?$('outputTarget').value:'facebook';if(target==='facebook'||target==='both'){old.drawImage(background,0,0);facebookColor=image?null:color;facebookImage=image||null;switcher.active=0;switcher.started=performance.now();switcher.transitioning=true;tally();}if(separate&&(target==='led'||target==='both')){ledColor=image?null:color;ledImage=image||null;ledDeviceId=null;lastLedPaint=0;}updateBackgroundVideos();updateOutputControls();notice((image instanceof HTMLVideoElement?'Video':image?'Image':'Color')+' background is live.');}
function updateBackgroundVideos(){for(const [video,url] of backgroundVideos){const live=video===facebookImage||(ledActive&&$('outputMode').value==='separate'&&video===ledImage),preview=$('backgroundsDialog').open&&$('backgroundKind').value==='video'&&video===draftVideo;if(live||preview){if(video.paused)video.play().catch(()=>notice('The video could not play in this browser.',true));}else video.pause();if(video!==draftVideo&&video!==facebookImage&&video!==ledImage){video.onerror=null;video.onloadeddata=null;video.remove();video.removeAttribute('src');video.load();URL.revokeObjectURL(url);backgroundVideos.delete(video);}}}
function configureLedSize(width,height){ledNativeWidth=Math.max(16,Math.min(3840,Math.round(width)));ledNativeHeight=Math.max(9,Math.min(2160,Math.round(height)));updateLedRenderSize();}
function updateLedRenderSize(){const output=$('outputMode').value==='same'?'facebook':'led',motion=window.iowoSuite?.visualApi.hasMotion(output)??true,quality=window.iowoSuite?.visualApi.ledQuality()||'automatic',automatic=quality==='automatic',limit=quality==='720'?720:quality==='1080'?1080:automatic&&motion?1080:0,scale=limit?Math.min(1,limit*16/9/ledNativeWidth,limit/ledNativeHeight):1;let width=Math.round(ledNativeWidth*scale),height=Math.round(ledNativeHeight*scale);if(ledShared&&width*height*4>ledShared.length){width=1280;height=720;}if(ledCanvas.width!==width||ledCanvas.height!==height){ledCanvas.width=width;ledCanvas.height=height;ledContext.imageSmoothingEnabled=true;ledContext.imageSmoothingQuality='high';ledFrameReady=false;ledFrameDirty=false;lastLedPaint=0;}ledInterval=width*height>1920*1080?67:33;const hint='TV renders from original media at '+width+' × '+height+(automatic?' · Automatic motion quality':limit?' · '+limit+'p cap':' · Native quality')+'; Facebook remains 1280 × 720.';if($('startLed').title!==hint)$('startLed').title=hint;const status=$('ledRenderInfo'),label='TV rendering '+width+' × '+height+' · Display '+ledNativeWidth+' × '+ledNativeHeight+(automatic?' · Automatic':' · Native');if(status&&status.textContent!==label)status.textContent=label;}
function drawBackgroundMedia(context,media){context.imageSmoothingEnabled=true;context.imageSmoothingQuality=media instanceof HTMLVideoElement?'low':'high';context.fillStyle='#000';context.fillRect(0,0,context.canvas.width,context.canvas.height);if(media instanceof HTMLVideoElement&&media.readyState<2)return;try{IOWOFraming.draw(context,media);}catch(error){/* Keep publishing a safe frame if a local media source fails. */}}
function paintStandby(context){if(window.iowoStandby?.draw(context))return;context.save();context.scale(context.canvas.width/1280,context.canvas.height/720);context.fillStyle='#0b1422';context.fillRect(0,0,1280,720);context.strokeStyle='#1d3047';context.lineWidth=1;for(let x=0;x<1280;x+=80){context.beginPath();context.moveTo(x,0);context.lineTo(x,720);context.stroke();}context.fillStyle='#67e4c2';context.fillRect(570,237,140,5);context.textAlign='center';context.fillStyle='#eef5ff';context.font='600 56px Segoe UI';context.fillText('WORSHIP MEDIA STUDIO',640,340);context.fillStyle='#9aadc6';context.font='24px Segoe UI';context.fillText('STANDBY',640,395);context.font='18px Segoe UI';context.fillText('16:9 LANDSCAPE · SELECT NUMPAD 1–9',640,450);context.restore();}
function paintDemo(source,now){const slot=source.patternSlot,d=source.demo.getContext('2d');d.fillStyle=sourceColors[slot-1];d.fillRect(0,0,640,360);d.fillStyle=slot%2?'#4cd9c0':'#ffbd7b';d.beginPath();d.arc(320+Math.sin(now/1100+slot)*180,175,65,0,Math.PI*2);d.fill();d.fillStyle='#fff';d.font='600 34px Segoe UI';d.fillText('TEST CAMERA '+slot,32,57);d.font='18px Segoe UI';d.fillText('16:9 landscape',32,310);d.fillText((now/1000).toFixed(1)+' s',510,310);}
function render(now,force=false){
  if(!force&&now-lastRender<1000/(window.iowoSuite?.fps()||30)-1)return;lastRender=now;if(demo)for(const source of sources.values())paintDemo(source,now);
  const elapsed=lastViewTime?Math.max(0,now-lastViewTime)/1000:0;lastViewTime=now;for(const source of sources.values()){IOWOView.step(source.view,elapsed,normalZoom(source));sendPhoneZoom(source,now);}refreshViewControls();
  if(switcher.active&&!switcher.available(switcher.active)){select(0);notice('On-air phone lost. Showing standby while it reconnects.',true);}
  ctx.globalAlpha=1;const current=bySlot(switcher.active);
  if(window.iowoSuite?.drawScene(ctx,'facebook',now)){}else if(facebookImage){drawBackgroundMedia(ctx,facebookImage);}else if(facebookColor){ctx.fillStyle=facebookColor;ctx.fillRect(0,0,1280,720);}else if(current){ctx.fillStyle='#000';ctx.fillRect(0,0,1280,720);IOWOFraming.draw(ctx,demo?current.demo:current.video,{...current.device,...current.view,zoom:usesPhoneZoom(current)?1:current.view.zoom});}else paintStandby(ctx);
  const progress=switcher.progress(now);if(progress<1){if(window.iowoLiveControls)window.iowoLiveControls.blend(ctx,previous,progress);else{ctx.globalAlpha=1-progress;ctx.drawImage(previous,0,0);ctx.globalAlpha=1;}}
  backgroundContext.drawImage(canvas,0,0);window.iowoSongWorkspace?.drawLyrics(ctx);window.iowoLiveOverlays?.draw(ctx,'facebook');
  const separate=$('outputMode').value==='separate';if(ledActive)updateLedRenderSize();
  if((ledActive&&window.iowoLedTransport?.ready()||!ledActive&&separate&&window.iowoVisuals?.monitorLed())&&(!ledFrameReady||now-lastLedPaint>=ledInterval-4||force)){const output=separate?'led':'facebook',ledSource=separate?(ledDeviceId?sources.get(ledDeviceId):null):current,image=separate?ledImage:facebookImage,color=separate?ledColor:facebookColor;if(window.iowoSuite?.drawScene(ledContext,output,now)){}else if(image)drawBackgroundMedia(ledContext,image);else if(color){ledContext.fillStyle=color;ledContext.fillRect(0,0,ledCanvas.width,ledCanvas.height);}else if(ledSource&&switcher.available(ledSource.device.slot)){ledContext.fillStyle='#000';ledContext.fillRect(0,0,ledCanvas.width,ledCanvas.height);IOWOFraming.draw(ledContext,demo?ledSource.demo:ledSource.video,{...ledSource.device,...ledSource.view,zoom:usesPhoneZoom(ledSource)?1:ledSource.view.zoom});}else paintStandby(ledContext);if(!separate&&progress<1){if(window.iowoLiveControls)window.iowoLiveControls.blend(ledContext,previous,progress);else{ledContext.globalAlpha=1-progress;ledContext.drawImage(previous,0,0,ledCanvas.width,ledCanvas.height);ledContext.globalAlpha=1;}}window.iowoSongWorkspace?.drawLyrics(ledContext,output);window.iowoLiveOverlays?.draw(ledContext,output);lastLedPaint=now;ledFrameReady=true;ledFrameDirty=true;}
  if(ledActive&&ledFrameDirty&&window.iowoLedTransport?.ready()){ledFrameDirty=false;window.iowoLedTransport.submit(ledCanvas);}
  if(shared&&!frameBusy&&window.iowoSuite?.broadcastRequired()!==false){shared.set(ctx.getImageData(0,0,1280,720).data);frameBusy=true;host.postMessage({type:'frame'});published++;totalPublished++;}
  window.iowoMonitors?.render(now,force);
  frames++;if(now-rateStart>=1000){$('frameRate').textContent=`Program ${(frames*1000/(now-rateStart)).toFixed(1)} FPS · Published ${(published*1000/(now-rateStart)).toFixed(1)} FPS`;frames=0;published=0;rateStart=now;}
}
function loop(now){render(now);requestAnimationFrame(loop);}
function displaySource(slot){const s=bySlot(slot);if(!s)return;const live=switcher.available(slot);$('empty'+slot).style.display=live?'none':'';$('status'+slot).textContent=live?(demo?'● Test':'● Connected'):(s.device.paired?'Remembered':'Not paired');$('status'+slot).classList.toggle('connected',live);$('connectionCount').textContent=demo?'9 TEST SOURCES':`${devices.filter(d=>switcher.available(d.slot)).length} / 9 cameras`;}
function refreshVisibleSources(){let count=0;for(const slot of slots){const source=bySlot(slot),assigned=!!source&&(demo||source.device.paired||!!source.pc);$('source'+slot).hidden=!assigned;$('switch'+slot).hidden=!assigned;if(assigned)count++;}const columns=2;document.body.dataset.sourceCount=count;$('sourceGrid').style.setProperty('--source-columns',columns);$('sourceGrid').style.setProperty('--source-rows',Math.max(1,Math.ceil(count/columns)));if($('cameraSourcesEmpty'))$('cameraSourcesEmpty').hidden=count>0;refreshQuickCapture();}
function closePeer(source){source.generation++;if(source.pc)source.pc.close();source.pc=null;source.queue=[];source.live=false;source.lastStats=null;clearTimeout(source.zoomTimer);source.zoomPending=false;source.zoomFailed=false;source.zoomModeInitialized=false;source.phoneZoom=null;source.view.zoom=1;source.video.srcObject=null;displaySource(source.device.slot);refreshVisibleSources();refreshPhoneZoom();}
function hostCandidate(candidate){return !candidate||!candidate.candidate||/\styp host(?:\s|$)/.test(candidate.candidate);}
function checkSdp(sdp){return typeof sdp==='string'&&!sdp.split(/\r?\n/).some(line=>line.startsWith('a=candidate:')&&!/\styp host(?:\s|$)/.test(line));}
async function receiveOffer(source,description){
  if(!description||description.type!=='offer'||!checkSdp(description.sdp))throw Error('Rejected a nonlocal camera offer.');
  if(demo)toggleDemo(false);const early=source.pc?[]:source.queue;closePeer(source);source.queue=early;const generation=source.generation;
  const pc=new RTCPeerConnection({iceServers:[],bundlePolicy:'max-bundle'});source.pc=pc;
  pc.onicecandidate=e=>{if(e.candidate&&hostCandidate(e.candidate))send({type:'candidate',deviceId:source.id,candidate:e.candidate.toJSON()});};
  pc.ontrack=e=>{if(source.generation!==generation)return;source.video.srcObject=e.streams[0]||new MediaStream([e.track]);source.video.play().catch(()=>{});send({type:'cameraZoomRequest',deviceId:source.id});
    const mark=()=>{if(source.generation!==generation)return;source.live=true;source.lastFrame=performance.now();displaySource(source.device.slot);source.video.requestVideoFrameCallback(mark);};
    if(source.video.requestVideoFrameCallback)source.video.requestVideoFrameCallback(mark);else source.video.onplaying=()=>{source.live=true;source.lastFrame=performance.now();displaySource(source.device.slot);};
  };
  pc.onconnectionstatechange=()=>{if(source.pc!==pc)return;refreshPhoneZoom();if(['failed','closed','disconnected'].includes(pc.connectionState)){source.live=false;displaySource(source.device.slot);if(pc.connectionState!=='closed')setTimeout(()=>{if(source.pc===pc&&['failed','disconnected'].includes(pc.connectionState))send({type:'restart',deviceId:source.id});},1500);}};
  await pc.setRemoteDescription(description);if(source.pc!==pc)return;
  for(const candidate of source.queue)await pc.addIceCandidate(candidate);source.queue=[];
  await pc.setLocalDescription(await pc.createAnswer());if(source.pc===pc)send({type:'answer',deviceId:source.id,description:pc.localDescription});tally();
}
async function signal(message){
  if(window.iowoSuite?.signal(message))return;
  if(message.type==='pairRequest'){showPhoneRequest(message);return;}
  if(message.type==='presence'){
    if(message.devices)applyDevices(message.devices);
    for(const source of sources.values()){const connected=message.connectedDevices?message.connectedDevices.includes(source.id):(message.cameras||[]).includes(source.device.slot);source.connected=connected;source.hotspotHost=connected&&(message.hotspotHostDevices||[]).includes(source.id);if(!connected){source.batteryAt=null;if(source.pc)closePeer(source);}}
    refreshPairingRows();
    return;
  }
  if(message.type==='authError'){notice(message.message,true);return;}
  const source=sources.get(message.deviceId)||bySlot(Number(message.camera));if(!source)return;
  if(message.type==='batteryStatus'){source.batteryAt=performance.now();source.battery=Number.isFinite(message.level)&&message.level>=0&&message.level<=100?message.level:null;source.batteryReason=['unsupported','blocked','pending','unavailable','available'].includes(message.reason)?message.reason:'pending';source.batteryBrowser=message.browser==='iOS browser'?'iOS browser':'browser';source.charging=typeof message.charging==='boolean'?message.charging:null;return;}
  if(message.type==='cameraZoomStatus'){
    clearTimeout(source.zoomTimer);
    const wasPhone=usesPhoneZoom(source),wasPending=source.zoomPending;source.zoomPending=false;
    const valid=message.supported&&Number.isFinite(message.min)&&Number.isFinite(message.max)&&message.min>0&&message.max>message.min&&Number.isFinite(message.value);
    source.phoneZoom=valid?{supported:true,min:message.min,max:message.max,step:Number.isFinite(message.step)&&message.step>0?message.step:.01,value:message.value,error:message.error||''}:{supported:false,error:message.error||''};
    if(message.error&&wasPending){source.zoomFailed=true;source.view.zoom=1;if(bySlot(switcher.active)===source)notice('Phone zoom could not be applied. Using digital zoom.',true);}
    else if(!wasPhone&&usesPhoneZoom(source)){source.zoomModeInitialized=true;source.view.zoom=message.value;if(bySlot(switcher.active)===source)notice('Using phone camera zoom.');}
    else if(wasPhone&&!usesPhoneZoom(source)){source.view.zoom=1;if(bySlot(switcher.active)===source)notice('Phone zoom unavailable. Using digital zoom.');}
    refreshPhoneZoom();refreshViewControls();return;
  }
  source.signalQueue=source.signalQueue.catch(()=>{}).then(async()=>{
    if(message.type==='offer')await receiveOffer(source,message.description);
    else if(message.type==='candidate'){if(!hostCandidate(message.candidate))throw Error('Rejected a nonlocal candidate.');if(source.pc?.remoteDescription)await source.pc.addIceCandidate(message.candidate);else source.queue.push(message.candidate);}
  }).catch(error=>notice(`${source.device.name}: ${error.message}`,true));
}
const phoneRequests=[];let activePhoneRequest=null;
const phoneRequestDialog=document.createElement('dialog');
phoneRequestDialog.id='phoneRequestDialog';
phoneRequestDialog.innerHTML='<div class="dialog-heading"><h2>Phone wants to connect</h2></div><p id="requestPhoneName"></p><label for="requestCamera">Assign camera number</label><select id="requestCamera"></select><p id="requestPairHint"></p><div class="request-actions"><button id="rejectRequest">Cancel</button><button id="approveRequest" class="primary">Connect phone</button></div>';
document.body.appendChild(phoneRequestDialog);
function showPhoneRequest(request){phoneRequests.push(request);nextPhoneRequest();}
function nextPhoneRequest(){
  if(activePhoneRequest||!phoneRequests.length)return;activePhoneRequest=phoneRequests.shift();
  $('requestPhoneName').textContent=(activePhoneRequest.name||'A phone')+' is waiting for approval.';
  const choices=$('requestCamera');choices.replaceChildren();const ordered=[...devices].sort((a,b)=>a.slot-b.slot);
  for(const d of ordered)choices.appendChild(option(d.slot,d.slot+' · '+d.name+(d.paired?' (already paired)':'')));
  choices.value=(ordered.find(d=>!d.paired)||ordered[0]).slot;
  updatePairHint();editing(true);phoneRequestDialog.showModal();
}
function updatePairHint(){const d=devices.find(x=>x.slot===Number($('requestCamera').value));$('requestPairHint').textContent=d?.paired?'This replaces the existing phone link for '+d.name+'.':'This assigns an available camera number.';}
$('requestCamera').onchange=updatePairHint;
$('approveRequest').onclick=()=>{if(!activePhoneRequest)return;const slot=Number($('requestCamera').value),d=devices.find(x=>x.slot===slot);
  if(d?.paired&&!window.confirm('Replace the saved phone for '+d.name+'? Its old link will stop working.'))return;
  if(socket?.readyState!==WebSocket.OPEN){notice('Studio connection is unavailable. Ask the phone to try again.',true);return;}
  send({type:'approvePair',requestId:activePhoneRequest.requestId,slot,name:activePhoneRequest.name});phoneRequestDialog.close();
};
$('rejectRequest').onclick=()=>phoneRequestDialog.close();
phoneRequestDialog.addEventListener('close',()=>{if(activePhoneRequest)send({type:'rejectPair',requestId:activePhoneRequest.requestId});activePhoneRequest=null;editing(['settingsDialog','pairDialog','lanDialog'].some(key=>$(key).open));nextPhoneRequest();});
function connectionLabel(mode){return ({lan:'LAN',wifi:'All Wi-Fi',hotspot:'Hotspot'})[mode]||'LAN';}
function connect(){if(closed||!config?.network||config.error||socket&&[WebSocket.OPEN,WebSocket.CONNECTING].includes(socket.readyState))return;const n=config.network;const current=new WebSocket(`wss://${n.Address}:${n.Port}/signal`);socket=current;
  current.onopen=()=>{send({type:'hello',role:'studio',token:config.operatorToken});notice(`${connectionLabel(n.Mode)} ${n.Address} · Phone links and camera assignments are remembered.`);};
  current.onmessage=event=>Promise.resolve().then(()=>{if(socket===current)return signal(JSON.parse(event.data));}).catch(error=>notice(error.message,true));
  current.onclose=()=>{if(socket!==current)return;for(const source of sources.values())closePeer(source);if(!closed){notice('Local connection interrupted. Reconnecting…',true);setTimeout(connect,1500);}};
  current.onerror=()=>notice('Cannot open local HTTPS. Check certificate trust and network setup.',true);
}
function toggleDemo(enabled=!demo){if(enabled&&[...sources.values()].some(s=>s.pc)){notice('Disconnect phone feeds before enabling test sources.',true);return;}select(0);demo=enabled;for(const slot of slots){bySlot(slot).demo.hidden=!demo;bySlot(slot).video.hidden=demo;displaySource(slot);$('stats'+slot).textContent=demo?'Generated locally':'Waiting for phone';}refreshVisibleSources();$('demoButton').textContent=demo?'Disable test sources':'Enable test sources';notice(demo?'Nine test sources ready. Try numpad 1–9; 0 is standby.':'Test sources off. Saved phones can reconnect.');}
function pair(slot,newPhone=false){if(!Number.isInteger(slot)||slot<1||slot>9)return;pendingPairSlot=slot;host.postMessage({type:'pairPhone',slot,newPhone});}
function showPairing(m){if($('lanDialog').open)$('lanDialog').close();$('pairTitle').textContent=m.title;$('phoneUrl').textContent=m.url;
  let hidden=false;try{hidden=localStorage.getItem('iowo.pairGuide.hidden')==='yes';}catch{}$('pairQuickGuide').hidden=hidden;$('hidePairInstructions').checked=hidden;
  $('pairExplanation').textContent=m.reconnect?'Scan this QR on the saved phone to restore its camera number at the current connection. No reset or new approval is needed.':'Scan this shared link, then approve the phone on the laptop and choose its camera number.';
  $('pairDifferentPhone').hidden=!m.reconnect;$('pairDifferentPhone').onclick=()=>pair(m.slot,true);
  const qr=qrcode(0,'M');qr.addData(m.url);qr.make();$('qr').innerHTML=qr.createSvgTag(3,0);editing(true);if(!$('pairDialog').open)$('pairDialog').showModal();
}
function showPairGuide(){try{localStorage.removeItem('iowo.pairGuide.hidden');}catch{}$('pairQuickGuide').hidden=false;$('hidePairInstructions').checked=false;if(!$('pairDialog').open)pair((devices.find(d=>d.paired)||devices[0]).slot);}
$('hidePairInstructions').onchange=()=>{try{if($('hidePairInstructions').checked)localStorage.setItem('iowo.pairGuide.hidden','yes');else localStorage.removeItem('iowo.pairGuide.hidden');}catch{}};
$('pairShowGuide').onclick=showPairGuide;$('pairHelp').onclick=()=>window.iowoPhoneNetwork?.open();window.iowoPairGuide={show:showPairGuide};
function option(value,text){const result=document.createElement('option');result.value=value;result.textContent=text;return result;}
function refreshPairingRows(){for(const row of $('deviceRows').rows){const device=devices.find(d=>d.id===row.dataset.deviceId);if(!device)continue;row.querySelector('.pairing-state').textContent=device.paired?'Remembered':'Not paired';const button=row.querySelector('.pair-phone-setting');button.textContent=device.paired?'Reconnect phone':'Pair phone';button.title=device.paired?'Restore this saved assignment at the current LAN or Wi-Fi address.':'';}}
function renderSettings(){const body=$('deviceRows');body.replaceChildren();settingsDirty=false;
  for(const device of [...devices].sort((a,b)=>a.slot-b.slot)){
    const row=document.createElement('tr');row.dataset.deviceId=device.id;
    const cell=element=>{const td=document.createElement('td');td.appendChild(element);row.appendChild(td);};
    const number=document.createElement('select');number.className='slot-select';for(const slot of slots)number.appendChild(option(slot,slot));number.value=device.slot;number.dataset.previous=device.slot;
    number.onchange=()=>{const duplicate=[...body.querySelectorAll('.slot-select')].find(s=>s!==number&&s.value===number.value);if(duplicate){duplicate.value=number.dataset.previous;duplicate.dataset.previous=duplicate.value;}number.dataset.previous=number.value;settingsDirty=true;};cell(number);
    const input=document.createElement('input');input.className='name';input.value=device.name||'';input.maxLength=80;input.setAttribute('aria-label','Name for camera '+device.slot);input.oninput=()=>settingsDirty=true;cell(input);
    for(const [key,label,values,current] of [['resolution','Resolution',[[720,'720p'],[540,'540p'],[360,'360p']],device.resolution||720],['bitrate','Bitrate',[[500000,'0.5 Mbps'],[1000000,'1 Mbps'],[1500000,'1.5 Mbps'],[2500000,'2.5 Mbps'],[3000000,'3 Mbps']],device.bitrate||2500000],['capture-fps','FPS',[[15,'15 FPS'],[20,'20 FPS'],[24,'24 FPS'],[30,'30 FPS']],device.frameRate||30],['facing-mode','Camera lens',[['environment','Rear camera'],['user','Front camera']],device.facingMode||'environment']]){const select=document.createElement('select');select.className=key;select.setAttribute('aria-label',label+' for camera '+device.slot);for(const [value,text] of values)select.appendChild(option(value,text));select.value=current;select.onchange=()=>settingsDirty=true;cell(select);}
    const pairButton=document.createElement('button');pairButton.className='pair-phone-setting';pairButton.textContent='Pair phone';pairButton.onclick=()=>{if(settingsDirty){$('settingsStatus').textContent='Save your assignments first, then pair this phone.';return;}pair(devices.find(d=>d.id===device.id).slot);};cell(pairButton);
    const pairing=document.createElement('div'),state=document.createElement('span');state.className='pairing-state';state.textContent=device.paired?'Remembered':'Not paired';pairing.appendChild(state);
    const reset=document.createElement('button');reset.className='reset-phone';reset.textContent='Reset link';reset.onclick=()=>{if(window.confirm(`Reset the saved link for ${device.name}? That phone will need a new pairing link.`))host.postMessage({type:'resetPairing',deviceId:device.id});};pairing.appendChild(reset);cell(pairing);body.appendChild(row);
  }
  refreshPairingRows();
}
function saveSettings(){const changes=[...$('deviceRows').rows].map(row=>({Id:row.dataset.deviceId,Name:row.querySelector('.name').value,Slot:Number(row.querySelector('.slot-select').value),Rotation:0,Framing:'fit',Resolution:Number(row.querySelector('.resolution').value),Bitrate:Number(row.querySelector('.bitrate').value),FrameRate:Number(row.querySelector('.capture-fps').value),FacingMode:row.querySelector('.facing-mode').value}));$('settingsStatus').textContent='Saving…';host.postMessage({type:'saveDevices',devices:changes,fadeDuration:Number($('fadeDuration').value),shortcutsEnabled:$('shortcutsEnabled').checked});}
async function readStats(){for(const source of sources.values()){
  const pc=source.pc;if(!pc||pc.connectionState!=='connected')continue;
  try{const reports=await pc.getStats();if(source.pc!==pc)continue;let video,pair;
    reports.forEach(r=>{if(r.type==='inbound-rtp'&&(r.kind==='video'||r.mediaType==='video'))video=r;if(r.type==='transport'&&r.selectedCandidatePairId)pair=reports.get(r.selectedCandidatePairId);});if(!video)continue;
    const prev=source.lastStats,dt=prev?(video.timestamp-prev.timestamp)/1000:0,bitrate=dt>0?(video.bytesReceived-prev.bytesReceived)*8/dt/1e6:0,fps=video.framesPerSecond??(dt>0?(video.framesDecoded-prev.framesDecoded)/dt:0);
    if(prev&&video.framesDecoded>prev.framesDecoded){source.lastFrame=performance.now();source.live=true;}
    const remote=pair?reports.get(pair.remoteCandidateId):null,local=pair?reports.get(pair.localCandidateId):null,jitter=video.jitterBufferEmittedCount>0?1000*video.jitterBufferDelay/video.jitterBufferEmittedCount:0;
    const slot=source.device.slot;$('stats'+slot).textContent=`${fps?.toFixed(0)||'—'} FPS · ${bitrate.toFixed(1)} Mbps`;$('stats'+slot).title=`${video.frameWidth}×${video.frameHeight}; buffer ${jitter.toFixed(0)} ms (not total latency). ICE ${local?.address||'masked local'} → ${remote?.address||'masked phone'}`;
    if((local?.candidateType&&local.candidateType!=='host')||(remote?.candidateType&&remote.candidateType!=='host')){closePeer(source);notice('Closed a camera using a nonlocal ICE path.',true);continue;}
    source.networkFps=fps;source.lastStats=video;displaySource(slot);
  }catch(error){$('stats'+source.device.slot).textContent='Diagnostics unavailable';}
}}
function loadPreferences(m){if(m.phoneTokens)config.phoneTokens=m.phoneTokens;if(m.devices)applyDevices(m.devices);if(m.fadeDuration){switcher.duration=Number(m.fadeDuration);$('fadeDuration').value=m.fadeDuration;$('fadeLabel').textContent=m.fadeDuration+' ms crossfade';}if(typeof m.shortcutsEnabled==='boolean')$('shortcutsEnabled').checked=m.shortcutsEnabled;}
function editing(open){host.postMessage({type:'editingSettings',open});}
function settingsTab(name){for(const key of ['cameras','recovery','account']){$('panel-'+key).hidden=key!==name;$('tab-'+key).setAttribute('aria-selected',String(key===name));}if(name==='account')host.postMessage({type:'accountInfo'});}
function openSettings(){renderSettings();settingsTab('cameras');$('settingsStatus').textContent='';editing(true);$('settingsDialog').showModal();}
// Wait for host configuration AND the saved operating mode before starting.
let virtualCameraMode=null,virtualCameraPending=null,virtualCameraActual=null,virtualCameraAttempt=null,virtualCameraError='';
function setVirtualCameraMode(mode){
 const next=mode==='presentation'?'presentation':'full';
 if(virtualCameraMode!==next){virtualCameraMode=next;virtualCameraAttempt=null;virtualCameraError='';}
 syncVirtualCamera();
}
function syncVirtualCamera(retry=false){
 const start=$('startCamera'),stop=$('stopCamera'),label=$('cameraStatus');
 const presentation=virtualCameraMode==='presentation',command=presentation?'stop':'start';
 start.hidden=true;stop.hidden=true;start.disabled=true;stop.disabled=true;
 if(!config||virtualCameraMode===null){label.textContent='Preparing automatic virtual camera…';return;}
 if(!config.installed){label.textContent=presentation?'Presentation Only · virtual camera disabled':config.windowsBuild>0&&config.windowsBuild<22000?'Windows 10 · IOWO virtual camera unavailable; other features remain enabled':'Virtual camera component not installed';return;}
 if(virtualCameraPending){label.textContent=virtualCameraPending==='start'?'Starting virtual camera automatically…':'Stopping virtual camera…';return;}
 if(virtualCameraActual===command){label.textContent=presentation?'Presentation Only · virtual camera disabled':'Running automatically · 16:9 landscape output';return;}
 if(virtualCameraAttempt===command&&!retry){
  label.textContent=(virtualCameraError||'Virtual camera operation failed')+' · Retry available';
  const button=presentation?stop:start;button.hidden=false;button.disabled=false;button.textContent=presentation?'Retry stop':'Retry virtual camera';return;
 }
 virtualCameraAttempt=command;virtualCameraPending=command;virtualCameraError='';
 label.textContent=presentation?'Stopping virtual camera…':'Starting virtual camera automatically…';
 host.postMessage({type:'camera',command});
}
function message(m){
  if(m.type==='config'){config=m;loadPreferences(m);$('networkInfo').textContent=m.error||`${connectionLabel(m.network?.Mode)} ${m.network?.Address} · Saved phones reconnect at this address`;syncVirtualCamera();if(m.error)notice(m.error,true);else connect();}
  else if(m.type==='suiteData'){if(virtualCameraMode===null){const mode=(m.settings||[]).find(s=>s.id==='operatingMode')?.value;setVirtualCameraMode(mode);}}
  else if(m.type==='devices'){loadPreferences(m);renderSettings();}
  else if(m.type==='cameraProfileChanged'){const previousSocket=socket;socket=null;previousSocket?.close();config={...(config||{}),network:null,error:'Prepare the selected connection to use its camera memory.'};for(const source of sources.values())closePeer(source);phoneRequests.length=0;activePhoneRequest=null;if(phoneRequestDialog.open)phoneRequestDialog.close();if($('pairDialog').open)$('pairDialog').close();settingsDirty=false;loadPreferences(m);renderSettings();$('networkInfo').textContent=connectionLabel(m.profileMode)+' camera memory';$('settingsStatus').textContent=connectionLabel(m.profileMode)+' - '+devices.filter(d=>d.paired).length+' saved phones';}
  else if(m.type==='pairingBlocked'){$('lanTitle').textContent=m.lanMissing?'LAN connection required':'Phone network needs attention';$('lanMessage').textContent=m.message;editing(true);if(!$('lanDialog').open)$('lanDialog').showModal();}
  else if(m.type==='networkReady'){if(config?.error&&$('noticeText').textContent===config.error)$('notice').hidden=true;config={...(config||{}),error:'',network:m.network,operatorToken:m.operatorToken};$('networkInfo').textContent=`${connectionLabel(m.network.Mode)} ${m.network.Address} · Saved phones reconnect at this address`;const previousSocket=socket;socket=null;previousSocket?.close();connect();}
  else if(m.type==='pairingReady')showPairing(m);
  else if(m.type==='frameAck')frameBusy=false;
  else if(m.type==='switch'){if(!window.iowoSuite?.shortcut(m.camera))selectTarget(m.camera);}
  else if(m.type==='shortcuts')$('shortcutStatus').textContent=m.status;
  else if(m.type==='settingsSaved'){$('settingsStatus').textContent=m.message;notice(m.message);settingsDirty=false;}
  else if(m.type==='captureSaved'){quickSaving=false;applyDevices(devices.map(d=>d.id===m.deviceId?{...d,resolution:m.resolution,bitrate:m.bitrate,frameRate:m.frameRate||30,facingMode:m.facingMode}:d));notice(m.message);}
  else if(m.type==='error'){quickSaving=false;refreshQuickCapture();notice(m.message,true);$('settingsStatus').textContent=m.message;}
  else if(m.type==='cameraResult'){if(m.command===virtualCameraPending){virtualCameraPending=null;const desired=virtualCameraMode==='presentation'?'stop':'start';if(m.ok){virtualCameraActual=m.command;virtualCameraError='';}else{virtualCameraActual=null;virtualCameraError=m.message||'Virtual camera operation failed';if(m.command===desired)virtualCameraAttempt=m.command;notice(virtualCameraError,true);}syncVirtualCamera();}else if(!m.ok)notice(m.message,true);}
  else if(m.type==='accountState'){$('accountStatus').textContent=m.message;$('connectAccount').disabled=!!m.connected;for(const id of ['checkAccount','checkCatalog','syncSongs','disconnectAccount'])$(id).disabled=!m.connected;}
  else if(m.type==='accountBusy'){$('accountStatus').textContent=m.message;for(const id of ['connectAccount','checkAccount','checkCatalog','syncSongs','disconnectAccount'])$(id).disabled=true;}
  else if(m.type==='backgrounds'){backgrounds=Array.isArray(m.items)?m.items:[];const picker=$('backgroundSelect'),selected=picker.value;picker.replaceChildren(option('','Select saved color'));for(const item of backgrounds)picker.appendChild(option(item.id,item.name));picker.value=backgrounds.some(item=>item.id===selected)?selected:'';$('deleteBackground').disabled=!picker.value;if($('backgroundKind').value==='color')$('backgroundStatus').textContent=backgrounds.length+' saved colors';}
  else if(m.type==='ledDisplays'){ledActive=!!m.active;window.iowoLedTransport?.configure(ledActive);configureLedSize(m.width||1280,m.height||720);lastLedPaint=0;const picker=$('ledDisplay'),selected=m.selected||picker.value;picker.replaceChildren();if(!m.displays.length)picker.appendChild(option('','No second screen'));for(const display of m.displays)picker.appendChild(option(display.id,display.name));if([...picker.options].some(o=>o.value===selected))picker.value=selected;$('startLed').disabled=!!m.active||!picker.value;$('stopLed').disabled=!m.active;picker.disabled=!!m.active;updateBackgroundVideos();checkExtendPrompt(m);}
}
host.addEventListener('sharedbufferreceived',event=>{if(event.additionalData?.output==='native-slide')return;if(event.additionalData?.output==='led')ledShared=new Uint8Array(event.getBuffer());else shared=new Uint8Array(event.getBuffer());});host.addEventListener('message',event=>message(event.data));
buildCards();applyDevices(devices);$('standby').onclick=()=>selectTarget(0);$('demoButton').onclick=()=>toggleDemo();$('settingsButton').onclick=openSettings;$('saveSettings').onclick=saveSettings;
$('outputMode').onchange=()=>{if($('outputMode').value==='separate'){ledDeviceId=bySlot(switcher.active)?.id||null;ledColor=facebookColor;ledImage=facebookImage;}else{ledDeviceId=null;ledColor=null;ledImage=null;}lastLedPaint=0;updateBackgroundVideos();updateOutputControls();};$('outputTarget').onchange=updateOutputControls;updateOutputControls();
$('backgroundsButton').onclick=()=>{host.postMessage({type:'backgroundList'});$('backgroundPreview').style.background=$('backgroundColor').value;$('backgroundStatus').textContent='';editing(true);$('backgroundsDialog').showModal();updateBackgroundVideos();};
$('backgroundColor').oninput=()=>{$('backgroundPreview').style.background=$('backgroundColor').value;};
$('backgroundKind').onchange=()=>{const kind=$('backgroundKind').value,image=kind==='image',video=kind==='video';for(const id of ['colorChoice','savedColorChoice','colorNameChoice','saveBackground','deleteBackground'])$(id).hidden=kind!=='color';$('imageChoice').hidden=!image;$('videoChoice').hidden=!video;$('backgroundPreviewImage').hidden=!image||!draftImage;for(const item of backgroundVideos.keys())item.hidden=!video||item!==draftVideo;$('takeBackground').disabled=image?!draftImage:video?!draftVideo||draftVideo.readyState<2:false;$('backgroundStatus').textContent=image||video?'Media is available for this session.':'';updateBackgroundVideos();};
$('backgroundImage').onchange=()=>{const version=++imageLoadVersion,file=$('backgroundImage').files[0];draftImage=null;$('backgroundPreviewImage').hidden=true;$('takeBackground').disabled=true;if(!file)return;if(!['image/jpeg','image/png','image/webp'].includes(file.type)||file.size>16*1024*1024){$('backgroundStatus').textContent='Choose a PNG, JPEG or WebP image up to 16 MB.';return;}const url=URL.createObjectURL(file),image=new Image();image.onload=()=>{if(version!==imageLoadVersion){URL.revokeObjectURL(url);return;}if(image.naturalWidth*image.naturalHeight>40000000){URL.revokeObjectURL(url);$('backgroundStatus').textContent='Image is too large to display.';return;}draftImage=image;const preview=$('backgroundPreviewImage');preview.onload=()=>URL.revokeObjectURL(url);preview.src=url;preview.hidden=$('backgroundKind').value!=='image';if($('backgroundKind').value==='image')$('takeBackground').disabled=false;$('backgroundStatus').textContent='Image ready. Take Live to show it.';};image.onerror=()=>{URL.revokeObjectURL(url);if(version===imageLoadVersion)$('backgroundStatus').textContent='Could not open this image.';};image.src=url;};
$('backgroundVideo').onchange=()=>{const version=++videoLoadVersion,file=$('backgroundVideo').files[0];draftVideo=null;updateBackgroundVideos();$('takeBackground').disabled=true;if(!file)return;if(!/\.(mp4|webm)$/i.test(file.name)||file.size>512*1024*1024){$('backgroundStatus').textContent='Choose an MP4 or WebM video up to 512 MB.';return;}const video=document.createElement('video'),url=URL.createObjectURL(file);video.muted=true;video.loop=true;video.playsInline=true;video.preload='auto';video.hidden=$('backgroundKind').value!=='video';draftVideo=video;backgroundVideos.set(video,url);$('backgroundPreview').appendChild(video);video.onloadeddata=()=>{if(version!==videoLoadVersion)return;if($('backgroundKind').value==='video')$('takeBackground').disabled=false;$('backgroundStatus').textContent='Video ready. It will loop without audio.';updateBackgroundVideos();};video.onerror=()=>{if(version!==videoLoadVersion)return;draftVideo=null;updateBackgroundVideos();$('backgroundStatus').textContent='Could not open this video; its format may not be supported.';};video.src=url;video.load();};
$('backgroundSelect').onchange=()=>{const item=backgrounds.find(x=>x.id===$('backgroundSelect').value);$('deleteBackground').disabled=!item;if(item){$('backgroundColor').value=item.color;$('backgroundName').value=item.name;$('backgroundPreview').style.background=item.color;}};
$('saveBackground').onclick=()=>{const name=$('backgroundName').value.trim();if(!name){$('backgroundStatus').textContent='Enter a name for this color.';return;}host.postMessage({type:'backgroundSave',id:crypto.randomUUID(),name,color:$('backgroundColor').value});};
$('deleteBackground').onclick=()=>{const item=backgrounds.find(x=>x.id===$('backgroundSelect').value);if(item&&window.confirm('Delete saved background "'+item.name+'"? The live picture will remain unchanged.'))host.postMessage({type:'backgroundDelete',id:item.id});};
$('takeBackground').onclick=()=>{const kind=$('backgroundKind').value;if(kind==='image'){if(!draftImage)return;takeVisual(null,draftImage);}else if(kind==='video'){if(!draftVideo||draftVideo.readyState<2)return;takeVisual(null,draftVideo);}else takeVisual($('backgroundColor').value,null);$('backgroundsDialog').close();};
$('backgroundsDialog').addEventListener('close',updateBackgroundVideos);
$('quickOutputs').addEventListener('focusin',()=>editing(true));$('quickOutputs').addEventListener('focusout',finishQuickEditing);
document.querySelectorAll('[data-settings-tab]').forEach(button=>button.onclick=()=>settingsTab(button.dataset.settingsTab));
$('syncSongs').onclick=()=>{if(window.confirm('Download the online song library? Matching songs will use the online lyrics. Previous local versions will be archived on this computer. Setlists and other songs will be kept.'))host.postMessage({type:'accountSync'});};
$('connectAccount').onclick=()=>host.postMessage({type:'accountConnect'});$('checkAccount').onclick=()=>host.postMessage({type:'accountCheck'});$('checkCatalog').onclick=()=>host.postMessage({type:'accountCatalog'});$('renewStudioLicense').onclick=()=>host.postMessage({type:'accountRenew'});$('disconnectAccount').onclick=()=>{if(window.confirm('Disconnect this laptop from the church account? This requires an internet connection. Local songs and setlists will remain.'))host.postMessage({type:'accountDisconnect'});};
$('quickCamera').onchange=()=>{quickDeviceId=$('quickCamera').value;refreshQuickCapture();};
for(const id of ['quickResolution','quickBitrate','quickFps','quickLens'])$(id).onchange=saveQuickCapture;
function finishQuickEditing(){queueMicrotask(()=>{if(!document.activeElement.matches('input,select,textarea,[contenteditable="true"]')&&!document.querySelector('dialog[open]'))editing(false);});}
$('quickCapture').addEventListener('focusin',()=>editing(true));$('quickCapture').addEventListener('focusout',finishQuickEditing);
for(const id of ['zoomSlider']){
  $(id).addEventListener('pointerdown',()=>{sliderView=activeView();if(sliderView)sliderView.interacting=true;});
  $(id).addEventListener('keydown',()=>{sliderView=activeView();if(sliderView)sliderView.interacting=true;});
  $(id).addEventListener('keyup',endViewInteraction);
  $(id).addEventListener('input',()=>{const view=activeView();if(!view)return;view.zoom=sliderToZoom(currentViewSource(),$(id).value);refreshViewControls();});
}
$('viewLock').onclick=()=>{const view=activeView();if(view){view.locked=!view.locked;refreshViewControls();}};
canvas.addEventListener('wheel',event=>{const view=activeView(),source=currentViewSource();if(!view)return;event.preventDefault();const range=usesPhoneZoom(source)?source.phoneZoom:{min:.25,max:4};view.zoom=Math.max(range.min,Math.min(range.max,view.zoom*Math.exp(-event.deltaY*.001)));refreshViewControls();},{passive:false});
window.addEventListener('pointerup',endViewInteraction);window.addEventListener('pointercancel',endViewInteraction);window.addEventListener('blur',endViewInteraction);canvas.addEventListener('lostpointercapture',endViewInteraction);
for(const id of ['settingsDialog','pairDialog','lanDialog','backgroundsDialog'])$(id).addEventListener('close',()=>editing(!!document.querySelector('dialog[open]')));document.addEventListener('click',event=>{const button=event.target.closest?.('[data-close]');if(button){const dialog=$(button.dataset.close);if(dialog?.open){event.preventDefault();dialog.close();}}});
$('checkLan').onclick=()=>{if(pendingPairSlot)pair(pendingPairSlot);};
$('importPhone').onclick=()=>host.postMessage({type:'importPhone',slot:Number($('legacySlot').value),link:$('legacyLink').value.trim()});
for(const command of ['start','stop'])$(command+'Camera').onclick=()=>syncVirtualCamera(true);
$('startLed').onclick=()=>host.postMessage({type:'ledStart',display:$('ledDisplay').value});$('stopLed').onclick=()=>host.postMessage({type:'ledStop'});$('ledDisplay').onfocus=()=>host.postMessage({type:'ledRefresh'});
let extendPromptShown=false;
const extendDialog=document.createElement('dialog');extendDialog.id='displayExtendDialog';extendDialog.className='suite-dialog';
extendDialog.innerHTML='<div class="dialog-heading"><h2 id="extendDialogTitle">Extended Desktop Not Active</h2><button type="button" id="extendDialogClose">Close</button></div><p id="extendDialogMessage"></p><p id="extendDialogStatus" class="extend-status" role="status"></p><div class="suite-row extend-actions"><button type="button" id="extendDisplaysNow" class="primary">Extend Displays Now</button><button type="button" id="openWindowsDisplaySettings">Open Windows Display Settings</button><button type="button" id="refreshExtendDisplays">Refresh</button><button type="button" id="skipExtendDisplays">Continue without 2nd screen</button></div><label class="extend-mute-check"><input type="checkbox" id="suppressExtendPrompt"> Don’t show this reminder on startup</label>';
document.body.appendChild(extendDialog);
$('extendDialogClose').onclick=$('skipExtendDisplays').onclick=()=>extendDialog.close();
$('openWindowsDisplaySettings').onclick=()=>host.postMessage({type:'ledOpenDisplaySettings'});
$('refreshExtendDisplays').onclick=()=>{$('extendDialogStatus').textContent='Checking connected displays…';host.postMessage({type:'ledRefresh'});};
$('extendDisplaysNow').onclick=()=>{$('extendDialogStatus').textContent='Switching Windows to Extended Desktop…';$('extendDisplaysNow').disabled=true;host.postMessage({type:'ledExtendDisplays'});setTimeout(()=>{if(extendDialog.open){$('extendDisplaysNow').disabled=false;}},2600);};
$('suppressExtendPrompt').onchange=()=>{try{if($('suppressExtendPrompt').checked)localStorage.setItem('iowo.skipExtendPrompt','1');else localStorage.removeItem('iowo.skipExtendPrompt');}catch{}};
extendDialog.addEventListener('close',()=>editing(!!document.querySelector('dialog[open]')));
function checkExtendPrompt(m){
 if(m.displays&&m.displays.length){if(extendDialog.open){extendDialog.close();notice('Extended second screen detected and ready! Click Show screen to display.');}return;}
 if(extendDialog.open){$('extendDisplaysNow').disabled=false;$('extendDialogStatus').textContent=m.topology==='clone'?'Still in Duplicate (mirror) mode. Click Extend Displays Now or open Windows Display Settings.':'Still no extended second screen detected. Check your HDMI/USB-C cable and projector power, then click Refresh.';return;}
 if(extendPromptShown||m.interactive===false)return;
 extendPromptShown=true;
 try{if(localStorage.getItem('iowo.skipExtendPrompt')==='1')return;}catch{}
 const isClone=m.topology==='clone';
 $('extendDialogTitle').textContent=isClone?'Second Screen is in Duplicate Mode':'Extended Desktop Not Detected';
 $('extendDialogMessage').textContent=isClone?'A projector or TV is connected, but Windows is currently mirroring your laptop screen. Switch to Extended Desktop so your audience sees lyrics and slides while you keep controls on your laptop.':'Windows is not currently in Extended Desktop mode. If a projector, TV, or LED wall is connected, click Extend Displays Now below—or plug in your HDMI/USB-C cable and click Refresh.';
 $('extendDialogStatus').textContent='';$('extendDisplaysNow').disabled=false;
 setTimeout(()=>{if(!$('ledDisplay').value&&!document.querySelector('dialog[open]')){editing(true);extendDialog.showModal();}},400);
}
setInterval(()=>send({type:'ping'}),10000);setInterval(readStats,1000);setInterval(()=>{if(!demo)for(const slot of slots)displaySource(slot);},1000);window.addEventListener('beforeunload',()=>{closed=true;socket?.close();});
window.iowoTest={select,selectTarget,toggleDemo,render,switcher,canvas,ledCanvas,outputBuffersReady:()=>!!shared&&!!ledShared,applyDevices,devices:()=>devices.map(d=>({...d})),cameraSettingsDirty:()=>settingsDirty,pair,openSettings,saveSettings,activeView,published:()=>totalPublished,connections:()=>[...sources.values()].map(s=>({camera:s.device.slot,deviceId:s.id,live:s.live,state:s.pc?.connectionState,hotspotHost:!!s.hotspotHost,stats:s.lastStats?{frames:s.lastStats.framesDecoded,width:s.lastStats.frameWidth,height:s.lastStats.frameHeight,fps:s.networkFps||0}:null}))};
paintStandby(ctx);backgroundContext.drawImage(canvas,0,0);requestAnimationFrame(loop);host.postMessage({type:'ready'});
