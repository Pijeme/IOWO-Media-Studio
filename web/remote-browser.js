'use strict';
// An authenticated view of the existing laptop browser. No Facebook credentials
// or browser cookies are copied to the phone, and input is enforced by the host.
(()=>{
 if(iowoRemote.role()!=='facebook')return;
 const $=id=>document.getElementById(id),node=(tag,text='',attrs={})=>{const n=document.createElement(tag);n.textContent=text;for(const [k,v]of Object.entries(attrs))n.setAttribute(k,v);return n;};
 const rpc=(method,value={})=>iowoRemote.rpc('browser',{method,...value});let dialog=null,timer=null,requesting=false,control=false,gesture=null,zoom=1;
 const trigger=node('button','Facebook monitor',{id:'openRemoteFacebook',type:'button'}),heading=$('streamingProgramPanel').querySelector('h2');heading.after(trigger);
 function status(text){if($('remoteBrowserStatus'))$('remoteBrowserStatus').textContent=text;}
 function actionsEnabled(on){for(const n of dialog?.querySelectorAll('[data-browser-input]')||[])n.disabled=!on;const image=$('remoteBrowserImage');if(image)image.style.touchAction=on?'none':'auto';}
 async function action(method,value){try{const result=await rpc(method,value);if(method==='control'){control=!!result.control;$('remoteBrowserControl').checked=control;actionsEnabled(control);}if(dialog?.open)status(control?'Control browser is on · taps and scrolling affect the laptop page.':'View only · enable Control browser to interact.');return result;}catch(error){status(error.message);if(method==='control'){$('remoteBrowserControl').checked=control;}return null;}}
 async function frame(){if(!dialog?.open||requesting)return;requesting=true;try{
  const board=$('remoteBrowserBoard'),result=await rpc('frame',{width:Math.max(480,Math.min(1600,Math.round(board.clientWidth||960))),height:Math.max(240,Math.min(1000,Math.round(board.clientHeight||540)))});if(!dialog?.open)return;
  if(result.status==='ready'){const image=$('remoteBrowserImage');if(image.src!==result.data)image.src=result.data;image.hidden=false;control=!!result.control;$('remoteBrowserControl').checked=control;actionsEnabled(control);$('remoteBrowserOpen').hidden=true;status(result.audioMessage||(control?'Control browser is on · taps and scrolling affect the laptop page.':'View only · the laptop’s Facebook browser.'));$('remoteBrowserAudioNote').textContent=result.audioSupported?'Facebook return hears the browser’s playback. Unmute the video in Facebook to hear it.':'Facebook return audio is unavailable on this Windows version; Studio mix remains available.';$('remoteBrowserAudioFacebook').disabled=!result.audioSupported;}
  else{$('remoteBrowserOpen').hidden=false;status(result.message||'Facebook is loading…');}
 }catch(error){status(error.message);}finally{requesting=false;if(dialog?.open)timer=setTimeout(frame,400);}}
 function point(event){const r=$('remoteBrowserImage').getBoundingClientRect();return document.body.dataset.rotated==='true'?{x:Math.max(0,Math.min(1,(event.clientY-r.top)/r.height)),y:Math.max(0,Math.min(1,(r.right-event.clientX)/r.width))}:{x:Math.max(0,Math.min(1,(event.clientX-r.left)/r.width)),y:Math.max(0,Math.min(1,(event.clientY-r.top)/r.height))};}
 async function open(){if(dialog?.open)return;
  control=false;zoom=1;dialog=node('dialog','',{id:'remoteBrowserDialog',class:'presentation-dialog remote-browser-dialog'});
  const top=node('div','',{class:'panel-heading'}),title=node('h2','Facebook browser'),close=node('button','Close',{type:'button'});close.onclick=()=>dialog.close();top.append(title,close);
  const tools=node('div','',{class:'browser-tools'}),toggle=node('label','Control browser '),check=node('input','',{id:'remoteBrowserControl',type:'checkbox'});toggle.append(check);check.onchange=()=>action('control',{enabled:check.checked});
  const start=node('button','Open browser',{id:'remoteBrowserOpen',type:'button'});start.onclick=()=>action('open');const text=node('input','',{id:'remoteBrowserText',type:'text',placeholder:'Tap a field in Facebook, then type here','aria-label':'Type in Facebook',maxlength:'2000','data-browser-input':''}),type=node('button','Type',{type:'button','data-browser-input':''});type.onclick=async()=>{if(text.value){await action('text',{text:text.value});text.value='';}};
  const enter=node('button','Enter',{type:'button','data-browser-input':''});enter.onclick=()=>action('key',{key:'Enter'});const backspace=node('button','⌫',{type:'button','data-browser-input':''});backspace.onclick=()=>action('key',{key:'Backspace'});
  const scale=node('button','Zoom 1×',{id:'remoteBrowserZoom',type:'button'});scale.onclick=()=>{zoom=zoom===1?1.5:zoom===1.5?2:1;$('remoteBrowserImage').style.width=zoom*100+'%';scale.textContent='Zoom '+zoom+'×';};tools.append(toggle,start,text,type,enter,backspace,scale);
  const board=node('div','',{id:'remoteBrowserBoard'}),image=node('img','',{id:'remoteBrowserImage',alt:'Facebook browser on the laptop',hidden:'',draggable:'false'});board.append(image);
  image.addEventListener('pointerdown',e=>{if(!control)return;e.preventDefault();image.setPointerCapture(e.pointerId);gesture={id:e.pointerId,start:point(e),x:e.clientX,y:e.clientY};});
  image.addEventListener('pointerup',e=>{if(!control||!gesture||gesture.id!==e.pointerId)return;e.preventDefault();const g=gesture;gesture=null;const rotated=document.body.dataset.rotated==='true',dx=rotated?g.y-e.clientY:g.x-e.clientX,dy=rotated?e.clientX-g.x:g.y-e.clientY;if(Math.abs(dx)+Math.abs(dy)>8)action('scroll',{...g.start,dx:Math.max(-1000,Math.min(1000,dx*2)),dy:Math.max(-1000,Math.min(1000,dy*2))});else action('tap',point(e));});
  image.addEventListener('pointercancel',()=>gesture=null);image.addEventListener('wheel',e=>{if(!control)return;e.preventDefault();action('scroll',{...point(e),dx:Math.max(-1000,Math.min(1000,e.deltaX)),dy:Math.max(-1000,Math.min(1000,e.deltaY))});},{passive:false});
  const audio=node('div','',{class:'browser-audio'}),studio=node('button','Studio mix',{id:'remoteBrowserAudioStudio',type:'button'}),facebook=node('button','Facebook return',{id:'remoteBrowserAudioFacebook',type:'button'});studio.onclick=()=>{iowoRemoteAudio.listenTo('studio');studio.setAttribute('aria-selected','true');facebook.setAttribute('aria-selected','false');};facebook.onclick=()=>{iowoRemoteAudio.listenTo('facebook');studio.setAttribute('aria-selected','false');facebook.setAttribute('aria-selected','true');};audio.append(node('span','Listen to:'),studio,facebook,node('small','',{id:'remoteBrowserAudioNote'}));
  dialog.append(top,tools,node('p','Connecting to the laptop’s Facebook browser…',{id:'remoteBrowserStatus',role:'status'}),board,audio,node('small','Local browser mirror · Facebook needs internet. Close returns to Studio audio.'));
  document.body.append(dialog);iowoStreamingControls.sync();dialog.showModal();actionsEnabled(false);
  const current=dialog;current.addEventListener('close',()=>{clearTimeout(timer);gesture=null;control=false;rpc('control',{enabled:false}).catch(()=>{});current.remove();if(dialog===current)dialog=null;iowoRemoteAudio.listenTo('studio');});
  iowoRemoteAudio.listenTo('facebook');facebook.setAttribute('aria-selected','true');frame();
 }
 trigger.onclick=open;addEventListener('remoteconnection',e=>{if(!e.detail.approved&&dialog?.open)dialog.close();});
 window.iowoRemoteBrowser={open,control:()=>control};
})();
