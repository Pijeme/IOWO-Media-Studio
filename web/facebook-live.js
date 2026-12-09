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
})();
