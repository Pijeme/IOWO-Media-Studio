'use strict';
(()=>{
 const L=iowoLiveStudio,$=id=>document.getElementById(id);let last=null,failed=false;
 for(const [id,command] of [['facebookConnect','facebookConnect'],['facebookRefresh','facebookRefresh'],['facebookDisconnect','facebookDisconnect']])$(id).onclick=()=>L.send(command);
 function render(){const target=$('facebookStatistics');target.replaceChildren();
  const missing='Not available',data=last||{},metric=value=>value==null?missing:String(value);
  for(const [label,value] of [['Video',data.title||data.id||'No video selected'],['Facebook status',data.status||missing],['Current live viewers',metric(data.viewers)],['Peak observed by this app',metric(data.observedPeak)],['Reactions',metric(data.reactions)],['Commenters (Meta Live Video summary)',metric(data.comments)],['Shares / reported duration',missing]])target.append(L.node('dt',label),L.node('dd',value));
  let recent=$('facebookRecentComments');if(!recent){recent=document.createElement('div');recent.id='facebookRecentComments';target.after(recent);}recent.replaceChildren(L.node('h3','Recent comments'));for(const c of data.recentComments||[])recent.append(L.node('p',c.message));if(!data.recentComments?.length)recent.append(L.node('p',data.commentsAvailable===false?'Facebook did not permit access to recent comments.':data.updatedUtc?'No comments returned by Facebook.':'Connect and authorize a live video to read comments.'));if(data.warnings?.length){const info=L.node('p',data.warnings.join(' · '));info.className='sermon-note';recent.append(info);}
  target.classList.toggle('facebook-stale',failed);
  $('facebookLastUpdate').textContent=data.updatedUtc?(failed?'Last successful update (stale): ':'Updated: ')+new Date(data.updatedUtc).toLocaleTimeString():'No successful API update yet.';
 }
 chrome.webview.addEventListener('message',e=>{const m=e.data;
  if(m.type==='facebookState'){const data=m.state;last=data.connected?data:null;failed=false;$('facebookConnectionState').textContent=data.message;$('facebookRefresh').disabled=!data.connected;$('facebookDisconnect').disabled=!data.connected;render();}
  else if(m.type==='facebookError'){if(m.id&&last?.id!==m.id)last=null;failed=true;$('facebookConnectionState').textContent=m.message+(m.retrySeconds?' Retrying in '+m.retrySeconds+' seconds.':'');if(typeof m.connected==='boolean'){$('facebookRefresh').disabled=!m.connected||!!m.authorizationRequired;$('facebookDisconnect').disabled=!m.connected;}render();}
 });
 render();L.send('facebookInit');
 let browserOpen=false,browserOpening=false,layoutKey='',hardware=null;
 const slot=$('facebookBrowserSlot');
 function layout(force=false){if(!browserOpen&&!browserOpening&&!force)return;const r=slot.getBoundingClientRect(),p=$('live-broadcast').getBoundingClientRect(),w=innerWidth,h=innerHeight,visible=(browserOpen||browserOpening)&&document.body.dataset.workspace==='live'&&L.tab()==='broadcast'&&!document.querySelector('dialog[open]')&&!slot.hidden;const left=Math.max(0,p.left,r.left),top=Math.max(0,p.top,r.top),right=Math.min(w,p.right,r.right),bottom=Math.min(h,p.bottom,r.bottom);const value={visible:visible&&right-left>=120&&bottom-top>=80,x:left/w,y:top/h,width:Math.max(0,right-left)/w,height:Math.max(0,bottom-top)/h};const key=JSON.stringify(value);if(force||key!==layoutKey){layoutKey=key;L.send('facebookBrowserLayout',value);}}
 function updateControls(){slot.hidden=!browserOpen&&!browserOpening;for(const id of ['facebookBrowserBack','facebookBrowserReload'])$(id).hidden=!browserOpen;$('facebookBrowserClose').hidden=!browserOpen&&!browserOpening;$('openFacebookInternal').disabled=browserOpening;layout(true);}
 $('openFacebookInternal').onclick=()=>{if(!browserOpen&&hardware&&(hardware.totalRam>0&&hardware.totalRam<=4608||hardware.cores<=2)&&!confirm('This laptop may struggle with an additional browser while broadcasting. Open the built-in browser anyway?'))return;browserOpening=!browserOpen;$('facebookAdvancedPanel').hidden=true;$('facebookAdvancedToggle').setAttribute('aria-expanded','false');updateControls();L.send('facebookBrowserOpen');};
 $('openFacebookChrome').onclick=()=>{if(browserOpen&&!confirm('Open Chrome as well? The built-in browser stays running. Do not start a second broadcast.'))return;L.send('facebookBrowserChrome');};
 $('openFacebookDefault').onclick=()=>L.send('facebookBrowserDefault');
 $('facebookBrowserClose').onclick=()=>{if(!confirm('Close the built-in browser? If it is broadcasting, this may end the live stream.'))return;L.send('facebookBrowserClose');};
 $('facebookBrowserReload').onclick=()=>{if(confirm('Reload Facebook? This may interrupt a live broadcast in the built-in browser.'))L.send('facebookBrowserReload');};
 $('facebookBrowserBack').onclick=()=>{if(confirm('Go back? This may interrupt a live broadcast in the built-in browser.'))L.send('facebookBrowserBack');};
 $('facebookAdvancedToggle').onclick=()=>{const panel=$('facebookAdvancedPanel');panel.hidden=!panel.hidden;$('facebookAdvancedToggle').setAttribute('aria-expanded',String(!panel.hidden));layout(true);};
 chrome.webview.addEventListener('message',e=>{const m=e.data;if(m.type==='performance')hardware=m;if(m.type==='facebookBrowserState'){$('facebookBrowserStatus').textContent=m.message;if(m.status==='opening'){browserOpening=true;}else if(m.status==='closed'||m.status==='error'){browserOpen=browserOpening=false;}else if(m.status==='ready'){browserOpen=true;browserOpening=false;}updateControls();}});
 for(const name of ['workspacechange','livetabchange','resize'])window.addEventListener(name,()=>requestAnimationFrame(()=>layout(true)));
 document.addEventListener('scroll',()=>layout(),true);setInterval(()=>layout(),150);if(typeof ResizeObserver!=='undefined')new ResizeObserver(()=>layout()).observe(slot);
})();
