'use strict';
(()=>{
 if(iowoRemote.role()!=='facebook')return;
 const $=id=>document.getElementById(id),node=(tag,text='',attrs={})=>{const n=document.createElement(tag);n.textContent=text;for(const [k,v]of Object.entries(attrs))n.setAttribute(k,v);return n;};
 let state=null,meters=null,bank=0,groupFilter='all',token='',permitted=false,signature='',listening=false,autoAttempted=false,monitorSource='studio',syncRetry=null,permPromptShown=false;
 const dragging=new Set(),pending=new Map();
 const tabs=node('nav','',{id:'streamingRemoteTabs',class:'row',hidden:''}),visual=node('button','Visuals',{'aria-selected':'true'}),audio=node('button','Audio mixer',{'aria-selected':'false'}),panel=node('section','',{id:'streamingAudioPanel',hidden:''});
 tabs.append(visual,audio);$('visual').before(tabs);$('visual').after(panel);
 panel.innerHTML=
  '<div class="remote-listen-row"><button id="remoteListen" class="primary">Enable sound</button><p id="remoteListenStatus">Sound starts when this browser allows playback.</p></div>'+
  '<div class="streaming-mixer-toolbar">'+
   '<p id="remoteAudioStatus">Connecting to mixer…</p>'+
   '<div id="remoteAudioGroups" class="row remote-group-pills"></div>'+
   '<div id="remoteAudioBanks" class="row"></div>'+
   '<button id="remoteClearSolo" type="button" class="remote-clear-solo" hidden>Clear Solo</button>'+
   '<button id="remoteAutoMixBtn" type="button" class="remote-automix-btn" title="Open Auto Mix wizard on the laptop">✨ Auto Mix</button>'+
   '<button id="remoteAudioRefresh" type="button" title="Refresh mixer state now">Refresh</button>'+
  '</div>'+
  '<div class="remote-console">'+
   '<div id="remoteAudioChannels"></div>'+
   '<aside id="remoteAudioMaster">'+
    '<strong>MASTER</strong>'+
    '<div class="remote-master-fx">'+
     '<button id="remoteMasterEq" type="button" title="Toggle Master EQ">EQ</button>'+
     '<button id="remoteMasterComp" type="button" title="Toggle Master Compressor">CMP</button>'+
     '<button id="remoteMasterFx" type="button" title="Toggle Master FX (Reverb / Delay)">FX</button>'+
     '<button id="remoteMasterLim" type="button" title="Toggle Broadcast Limiter">LIM</button>'+
    '</div>'+
    '<div class="remote-master-meters"><i></i><i></i></div>'+
    '<input id="remoteMasterFader" class="remote-fader" type="range" min="-90" max="10" step=".1" aria-label="Broadcast master dB">'+
    '<output id="remoteMasterDb">−∞ dB</output>'+
    '<button id="remoteMasterMute">Mute</button>'+
   '</aside>'+
  '</div>'+
  '<div class="remote-delay"><h2>Broadcast sync delay</h2><input id="remoteBroadcastDelay" type="number" min="0" max="3000" step="1" value="0" aria-label="Broadcast audio delay in milliseconds"><span>ms</span><button id="remoteDelayLess">−10 ms</button><button id="remoteDelayMore">+10 ms</button><button id="remoteDelayReset">Reset</button></div>';
 const mediaStrip=node('aside','',{id:'remoteMediaMaster'});
 mediaStrip.innerHTML='<strong>MEDIA</strong><div class="remote-media-meters"><i></i><i></i></div><input id="remoteMediaFader" class="remote-fader" type="range" min="-90" max="10" step=".1" aria-label="Sermon media volume in dB"><output id="remoteMediaDb">0.0 dB</output><button id="remoteMediaMute">Mute</button>';
 $('remoteAudioMaster').before(mediaStrip);

 function listenButton(){$('remoteListen').hidden=listening;$('remoteListen').textContent='Enable sound';}
 const player=new IOWOAudioPlayer(text=>$('remoteListenStatus').textContent=(monitorSource==='facebook'?'Facebook return · ':state?.mix.master.mute?'Master muted · ':'')+text,phase=>{listening=['connecting','waiting','listening'].includes(phase);listenButton();});
 function chooseTab(which){if(permitted&&!listening&&player.context?.state==='running')startMonitoring();$('visual').hidden=which!=='visual';panel.hidden=which!=='audio';visual.setAttribute('aria-selected',String(which==='visual'));audio.setAttribute('aria-selected',String(which==='audio'));if(which==='audio'&&!state)requestSync();}
 visual.onclick=()=>chooseTab('visual');audio.onclick=()=>chooseTab('audio');

 function allowed(value){
  return value.op==='sync'||value.op==='automix'||value.op==='clearSolo'
   ||value.op==='channel'&&['faderDb','mute','solo'].includes(value.parameter)
   ||value.op==='group'&&['faderDb','mute'].includes(value.parameter)
   ||value.op==='master'&&['faderDb','mute','delayMs','mediaDb','mediaMute','limiter','eqBypass','compBypass','effectsBypass'].includes(value.parameter);
 }
 function command(value,immediate=false){
  if(!permitted||!allowed(value))return;
  const key=value.op+':'+(value.groupId??value.index??'')+':'+(value.parameter??'');
  clearTimeout(pending.get(key));
  const send=()=>{pending.delete(key);iowoRemote.command('audio',value);};
  if(immediate)send();else pending.set(key,setTimeout(send,65));
 }
 function requestSync(){
  if(!permitted)return;
  $('remoteAudioStatus').textContent='Syncing mixer channels…';
  command({op:'sync'},true);
 }
 $('remoteAudioRefresh').onclick=requestSync;
 $('remoteAutoMixBtn').onclick=()=>{if(permitted)openRemoteAutoMix();};
 $('remoteClearSolo').onclick=()=>{if(!state)return;for(const ch of state.mix.channels||[])ch.solo=false;command({op:'clearSolo'},true);render();};

 function wireFader(input,change){IOWOAudioFader.attach(input);input.addEventListener('pointerdown',()=>dragging.add(input));input.addEventListener('pointerup',()=>{change(true);dragging.delete(input);});input.addEventListener('pointercancel',()=>dragging.delete(input));input.addEventListener('lostpointercapture',e=>{if(!e.buttons)dragging.delete(input);});input.oninput=()=>change(false);input.onchange=()=>change(true);}

 function channel(c,index){
  const box=node('article','',{class:'remote-channel','data-channel':index});
  const name=node('strong',(c.input+1)+' · '+c.name,{class:'remote-channel-name',title:c.name});
  const meter=node('div','',{class:'remote-channel-meter'});meter.appendChild(node('i'));
  const fader=node('input','',{class:'remote-fader',type:'range',min:'-90',max:'10',step:'.1',value:c.faderDb,'aria-label':c.name+' volume','aria-orientation':'vertical'});
  const value=node('output',Number(c.faderDb).toFixed(1)+' dB');
  const switches=node('div','',{class:'remote-ch-switches'});
  const mute=node('button',c.mute?'Unm':'M',{'data-channel-mute':'','aria-pressed':String(!!c.mute),title:'Mute channel'});
  const solo=node('button','S',{'data-channel-solo':'','aria-pressed':String(!!c.solo),title:'Solo / PFL (headphones only)'});
  box.style.setProperty('--channel-color',/^#[a-f0-9]{6}$/i.test(c.color)?c.color:'#38bdf8');
  wireFader(fader,final=>{const current=state.mix.channels[index];if(!current)return;current.faderDb=Number(fader.value);value.textContent=current.faderDb.toFixed(1)+' dB';command({op:'channel',index,parameter:'faderDb',value:current.faderDb},final);});
  mute.onclick=()=>{const current=state.mix.channels[index];if(!current)return;current.mute=!current.mute;mute.setAttribute('aria-pressed',String(current.mute));mute.textContent=current.mute?'Unm':'M';command({op:'channel',index,parameter:'mute',value:current.mute},true);};
  solo.onclick=()=>{const current=state.mix.channels[index];if(!current)return;current.solo=!current.solo;solo.setAttribute('aria-pressed',String(current.solo));command({op:'channel',index,parameter:'solo',value:current.solo},true);syncClearSolo();};
  switches.append(mute,solo);
  box.append(name,meter,fader,value,switches);
  return box;
 }

 function groupStrip(g){
  const box=node('article','',{class:'remote-channel remote-group-strip','data-group-id':g.id});
  const name=node('strong',g.name,{class:'remote-channel-name',title:g.name+' (Group)'});
  const tag=node('span','GRP · '+(g.members||[]).length,{class:'remote-group-tag'});
  const meter=node('div','',{class:'remote-channel-meter remote-group-meter'});meter.append(node('i'),node('i'));
  const fader=node('input','',{class:'remote-fader',type:'range',min:'-90',max:'10',step:'.1',value:g.faderDb??0,'aria-label':g.name+' group volume','aria-orientation':'vertical'});
  const value=node('output',Number(g.faderDb??0).toFixed(1)+' dB');
  const mute=node('button',g.mute?'Unmute':'Mute',{'data-group-mute':'','aria-pressed':String(!!g.mute),title:'Mute group'});
  box.style.setProperty('--channel-color',/^#[a-f0-9]{6}$/i.test(g.color)?g.color:'#a855f7');
  wireFader(fader,final=>{const current=(state.mix.groups||[]).find(x=>x.id===g.id);if(!current)return;current.faderDb=Number(fader.value);value.textContent=current.faderDb.toFixed(1)+' dB';command({op:'group',groupId:g.id,parameter:'faderDb',value:current.faderDb},final);});
  mute.onclick=()=>{const current=(state.mix.groups||[]).find(x=>x.id===g.id);if(!current)return;current.mute=!current.mute;mute.setAttribute('aria-pressed',String(current.mute));mute.textContent=current.mute?'Unmute':'Mute';command({op:'group',groupId:g.id,parameter:'mute',value:current.mute},true);};
  box.append(name,tag,meter,fader,value,mute);
  return box;
 }

 function syncClearSolo(){
  const anySolo=!!state?.mix?.channels?.some(c=>!!c.solo);
  $('remoteClearSolo').hidden=!anySolo;
 }

 const channelsPerBank=()=>{const width=parseFloat(document.body.style.getPropertyValue('--controller-width'))||Math.max(innerWidth,innerHeight);return Math.max(4,Math.min(16,Math.floor((width-(width>=1000?width*.23:0)-180)/66)));};

 function render(){
  if(!state)return;
  const all=state.mix.channels||[],groups=state.mix.groups||[];
  if(groupFilter!=='all'&&!groups.some(g=>g.id===groupFilter))groupFilter='all';
  const activeGroup=groupFilter==='all'?null:groups.find(g=>g.id===groupFilter);
  const filtered=activeGroup?all.map((c,i)=>({c,i})).filter(x=>(activeGroup.members||[]).includes(x.c.id)):all.map((c,i)=>({c,i}));
  const visibleGroups=activeGroup?[activeGroup]:groups;
  const size=channelsPerBank();
  document.body.dataset.audioMediaOnly=String(all.length===0&&state.status==='running');
  bank=Math.max(0,Math.min(bank,Math.max(0,Math.ceil(filtered.length/size)-1)));
  $('remoteAudioChannels').style.setProperty('--remote-channel-count',Math.min(size,filtered.length+visibleGroups.length)||size);
  $('remoteAudioStatus').textContent=(state.simulated?'SIM · ':'')+state.status+' · '+(state.source||state.profileName||'No source');

  const next=JSON.stringify([all.map(c=>[c.name,c.color]),groups.map(g=>[g.id,g.name,g.color,(g.members||[]).length]),groupFilter,bank,size]);
  if(next!==signature){
   signature=next;
   const grpBox=$('remoteAudioGroups');grpBox.replaceChildren();
   if(groups.length){
    const allBtn=node('button','All',{'aria-pressed':String(groupFilter==='all')});
    allBtn.onclick=()=>{groupFilter='all';bank=0;signature='';render();};
    grpBox.appendChild(allBtn);
    for(const g of groups){
     const b=node('button',g.name,{'aria-pressed':String(groupFilter===g.id)});
     b.style.setProperty('--grp-color',/^#[a-f0-9]{6}$/i.test(g.color)?g.color:'#a855f7');
     b.onclick=()=>{groupFilter=g.id;bank=0;signature='';render();};
     grpBox.appendChild(b);
    }
   }
   $('remoteAudioBanks').replaceChildren();
   const nodes=filtered.map(x=>channel(x.c,x.i));
   if(activeGroup)nodes.unshift(...visibleGroups.map(groupStrip));
   else nodes.push(...visibleGroups.map(groupStrip));
   $('remoteAudioChannels').replaceChildren(...nodes);
  }

  for(const box of $('remoteAudioChannels').children){
   if(box.dataset.groupId){
    const g=groups.find(x=>x.id===box.dataset.groupId);if(!g)continue;
    const fader=box.querySelector('.remote-fader');
    if(!dragging.has(fader)){fader.value=g.faderDb??0;box.querySelector('output').textContent=Number(g.faderDb??0).toFixed(1)+' dB';}
    const mute=box.querySelector('[data-group-mute]');mute.setAttribute('aria-pressed',String(!!g.mute));mute.textContent=g.mute?'Unmute':'Mute';
   }else{
    const c=all[Number(box.dataset.channel)];if(!c)continue;
    const fader=box.querySelector('.remote-fader');
    if(!dragging.has(fader)){fader.value=c.faderDb;box.querySelector('output').textContent=Number(c.faderDb).toFixed(1)+' dB';}
    const mute=box.querySelector('[data-channel-mute]');mute.setAttribute('aria-pressed',String(!!c.mute));mute.textContent=c.mute?'Unm':'M';
    const solo=box.querySelector('[data-channel-solo]');if(solo)solo.setAttribute('aria-pressed',String(!!c.solo));
   }
  }
  syncClearSolo();

  const master=state.mix.master;
  if(!dragging.has($('remoteMediaFader'))){$('remoteMediaFader').value=master.mediaDb??0;$('remoteMediaDb').textContent=Number(master.mediaDb??0).toFixed(1)+' dB';}
  $('remoteMediaMute').setAttribute('aria-pressed',String(!!master.mediaMute));$('remoteMediaMute').textContent=master.mediaMute?'Unmute':'Mute';
  if(!dragging.has($('remoteMasterFader'))){$('remoteMasterFader').value=master.faderDb;$('remoteMasterDb').textContent=Number(master.faderDb).toFixed(1)+' dB';}
  $('remoteMasterMute').setAttribute('aria-pressed',String(!!master.mute));$('remoteMasterMute').textContent=master.mute?'Unmute':'Mute';

  const eqOn=!master.eq?.bypass,compOn=!master.compressor?.bypass,fxOn=!master.effectsBypass,limOn=!!master.limiter;
  $('remoteMasterEq').setAttribute('aria-pressed',String(eqOn));
  $('remoteMasterComp').setAttribute('aria-pressed',String(compOn));
  $('remoteMasterFx').setAttribute('aria-pressed',String(fxOn));
  $('remoteMasterLim').setAttribute('aria-pressed',String(limOn));

  if(document.activeElement!==$('remoteBroadcastDelay')&&window.iowoStreamingControls?.editing?.()!==$('remoteBroadcastDelay'))$('remoteBroadcastDelay').value=master.delayMs;
  drawMeters();
 }

 $('remoteMasterEq').onclick=()=>{if(!state)return;const next=!!state.mix.master.eq?.bypass;state.mix.master.eq.bypass=!next;render();command({op:'master',parameter:'eqBypass',value:!next},true);};
 $('remoteMasterComp').onclick=()=>{if(!state)return;const next=!!state.mix.master.compressor?.bypass;state.mix.master.compressor.bypass=!next;render();command({op:'master',parameter:'compBypass',value:!next},true);};
 $('remoteMasterFx').onclick=()=>{if(!state)return;const next=!!state.mix.master.effectsBypass;state.mix.master.effectsBypass=!next;render();command({op:'master',parameter:'effectsBypass',value:!next},true);};
 $('remoteMasterLim').onclick=()=>{if(!state)return;const next=!state.mix.master.limiter;state.mix.master.limiter=next;render();command({op:'master',parameter:'limiter',value:next},true);};

 wireFader($('remoteMediaFader'),final=>{if(!state)return;const value=Number($('remoteMediaFader').value);state.mix.master.mediaDb=value;$('remoteMediaDb').textContent=value.toFixed(1)+' dB';command({op:'master',parameter:'mediaDb',value},final);});
 $('remoteMediaMute').onclick=()=>{if(state)command({op:'master',parameter:'mediaMute',value:!state.mix.master.mediaMute},true);};

 const level=value=>Math.max(0,Math.min(100,(20*Math.log10(Math.max(1e-6,value))+60)/60*100));
 function drawMeters(){
  if(!meters)return;
  for(const box of $('remoteAudioChannels').children){
   if(box.dataset.groupId){
    const gm=meters.groups?.find(x=>x.id===box.dataset.groupId);
    const bars=box.querySelectorAll('.remote-group-meter i');
    if(bars.length>=2){bars[0].style.height='100%';bars[1].style.height='100%';bars[0].style.clipPath='inset('+(100-level(gm?.left||0))+'% 0 0 0)';bars[1].style.clipPath='inset('+(100-level(gm?.right||0))+'% 0 0 0)';}
   }else{
    const row=meters.channels?.[Number(box.dataset.channel)],bar=box.querySelector('.remote-channel-meter i');
    if(bar){bar.style.height='100%';bar.style.clipPath='inset('+(100-level(row?.raw||0))+'% 0 0 0)';}
   }
  }
  const mediaBars=$('remoteMediaMaster').querySelectorAll('.remote-media-meters i');
  for(const [i,key]of ['mediaLeft','mediaRight'].entries()){mediaBars[i].style.height='100%';mediaBars[i].style.clipPath='inset('+(100-level(meters[key]||0))+'% 0 0 0)';}
  const bars=$('remoteAudioMaster').querySelectorAll('.remote-master-meters i');
  bars[0].style.height=bars[1].style.height='100%';bars[0].style.clipPath='inset('+(100-level(meters.left||0))+'% 0 0 0)';bars[1].style.clipPath='inset('+(100-level(meters.right||0))+'% 0 0 0)';
 }

 async function startMonitoring(options={}){if(!permitted||listening)return;try{player.setVolume(1);await player.start('wss://'+location.host+'/signal',token,{...options,source:monitorSource});}catch(e){listening=false;listenButton();$('remoteListenStatus').textContent='Tap Enable sound to hear the live mix.';}}
 $('remoteListen').onclick=()=>startMonitoring();
 function autoMonitor(){if(permitted&&!autoAttempted&&(monitorSource==='facebook'||state?.status==='running'&&!state.simulated)){autoAttempted=true;startMonitoring({automatic:true});}}
 function unlockSound(event){if(!event.isTrusted||!permitted||monitorSource!=='facebook'&&(state?.status!=='running'||state.simulated))return;if(player.context?.state==='suspended')player.context.resume().catch(()=>{});if(!listening)startMonitoring();}
 document.addEventListener('pointerup',unlockSound,{capture:true});document.addEventListener('keydown',unlockSound,{capture:true});

 wireFader($('remoteMasterFader'),final=>{if(!state)return;state.mix.master.faderDb=Number($('remoteMasterFader').value);$('remoteMasterDb').textContent=state.mix.master.faderDb.toFixed(1)+' dB';command({op:'master',parameter:'faderDb',value:state.mix.master.faderDb},final);});
 $('remoteMasterMute').onclick=()=>{if(state)command({op:'master',parameter:'mute',value:!state.mix.master.mute},true);};

 function delay(value){const number=Math.max(0,Math.min(3000,Number(value)||0));$('remoteBroadcastDelay').value=number;command({op:'master',parameter:'delayMs',value:number},true);}
 $('remoteBroadcastDelay').onchange=()=>delay($('remoteBroadcastDelay').value);$('remoteDelayLess').onclick=()=>delay(Number($('remoteBroadcastDelay').value)-10);$('remoteDelayMore').onclick=()=>delay(Number($('remoteBroadcastDelay').value)+10);$('remoteDelayReset').onclick=()=>delay(0);

 const amRoles=[
  ['unused','Unused / Mute'],
  ['pastor','Pastor / Main Mic'],
  ['pulpit','Pulpit / Lectern Mic'],
  ['lapel','Lapel / Headset Mic'],
  ['lead-male','Lead Vocal — Male'],
  ['lead-female','Lead Vocal — Female'],
  ['backing-male','Backing Vocal — Male'],
  ['backing-female','Backing Vocal — Female'],
  ['backing-vocal','Backing Vocal (General)'],
  ['choir','Choir / Congregation'],
  ['kick','Kick / Bass Drum'],
  ['snare','Snare Drum'],
  ['tom1','Tom 1 (High)'],
  ['tom2','Tom 2 (Mid)'],
  ['tom3','Tom 3 (Floor)'],
  ['hihat','Hi-Hat'],
  ['cymbals','Cymbals / Ride'],
  ['oh-left','Overhead Left'],
  ['oh-right','Overhead Right'],
  ['edrum-l','Electronic Drums Left'],
  ['edrum-r','Electronic Drums Right'],
  ['edrum-mono','Electronic Drums (Mono)'],
  ['bass','Bass Guitar'],
  ['acoustic','Acoustic Guitar'],
  ['electric','Electric Guitar'],
  ['keys','Keys / Piano'],
  ['pad','Worship Pad / Synth'],
  ['track-l','Backing Track Left'],
  ['track-r','Backing Track Right'],
  ['playback','Backing Track / Media (Mono)']
 ];
 const amRooms=[['small','Small / Dry Room'],['medium','Medium Sanctuary'],['large','Large / Echoey Hall'],['outdoor','Outdoor / Open Tent']];
 const amGenres=[['contemporary','Contemporary Worship'],['gospel','Gospel / High-Energy'],['acoustic','Acoustic / Hymns'],['rock','Rock / Youth Worship'],['preaching','Preaching / Speech Only']];
 const amState={room:'medium',genre:'contemporary',priority:'vocal',createGroups:true,renameChannels:true,autoPan:true,assignments:{}};
 function amGuessRole(ch){
  const n=(ch.name||ch.driverName||'').toLowerCase();
  if(/pastor|preach|sermon|main mic/.test(n))return 'pastor';
  if(/pulpit|lectern/.test(n))return 'pulpit';
  if(/lapel|headset|lav/.test(n))return 'lapel';
  if(/lead.*fem|fem.*voc|sopran|alto/.test(n))return 'lead-female';
  if(/lead.*voc|male.*voc|worship.*voc|vox|vocal 1|mic 1/.test(n))return 'lead-male';
  if(/back.*fem|bgv.*fem|fem.*back|fem.*bgv/.test(n))return 'backing-female';
  if(/back.*male|bgv.*male|male.*back|male.*bgv/.test(n))return 'backing-male';
  if(/back.*voc|bgv|vocal|mic/.test(n))return 'backing-vocal';
  if(/choir|congreg/.test(n))return 'choir';
  if(/e[\s-]*drum|v[\s-]*drum|roland|alesis|dtx|elec.*drum/.test(n))return /\br\b|right/.test(n)?'edrum-r':/\bl\b|left/.test(n)?'edrum-l':'edrum-mono';
  if(/kick|bass\s*drum|bd\b/.test(n))return 'kick';
  if(/snare|snr/.test(n))return 'snare';
  if(/tom\s*1|high\s*tom/.test(n))return 'tom1';
  if(/tom\s*2|mid\s*tom/.test(n))return 'tom2';
  if(/tom\s*3|floor\s*tom/.test(n))return 'tom3';
  if(/hi[\s-]*hat|hh\b/.test(n))return 'hihat';
  if(/cymbal|ride|crash/.test(n))return 'cymbals';
  if(/oh\s*l|overhead.*l/.test(n))return 'oh-left';
  if(/oh\s*r|overhead.*r|overhead/.test(n))return 'oh-right';
  if(/bass/.test(n))return 'bass';
  if(/acoust/.test(n))return 'acoustic';
  if(/elec|gtr|guitar/.test(n))return 'electric';
  if(/key|piano|nord|organ/.test(n))return 'keys';
  if(/pad|synth/.test(n))return 'pad';
  if(/track|backing|multitrack|media|play|pc|laptop/.test(n))return /\br\b|right/.test(n)?'track-r':/\bl\b|left/.test(n)?'track-l':'playback';
  return ch.mute||!ch.enabled?'unused':'backing-vocal';
 }
 const amDlg=node('dialog','',{id:'remoteAutoMixDialog',class:'presentation-dialog streaming-dialog remote-automix-dialog'});
 const amHead=node('div','',{class:'panel-heading'});
 amHead.append(node('h2','✨ Live Broadcast Auto Mix'),Object.assign(node('button','Close',{type:'button'}),{onclick:()=>amDlg.close()}));
 const amBody=node('div','',{class:'remote-am-body'});
 const amStatus=node('p','Assign your channels and tap Instant Setup or Live Soundcheck.',{id:'remoteAmStatus',class:'remote-am-status'});
const amProgWrap=node('div','',{id:'remoteAmProgWrap',class:'remote-am-prog-wrap',hidden:''});
const amProgBar=node('div','',{id:'remoteAmProgBar',class:'remote-am-prog-bar'});
amProgWrap.appendChild(amProgBar);
const amReportBox=node('div','',{id:'remoteAmReport',class:'remote-am-report',hidden:''});
amDlg.append(amHead,amBody,amProgWrap,amReportBox,amStatus);
function renderRemoteAmStatus(st){
 if(!st)return;
 if(st.message)amStatus.textContent=st.message;
 if(st.phase==='running'){
  amProgWrap.hidden=false;amProgBar.style.width=(Number(st.progress)||0)+'%';
  amReportBox.hidden=true;
 }else{
  amProgWrap.hidden=true;amProgBar.style.width='0%';
 }
 if(Array.isArray(st.report)&&st.report.length){
  amReportBox.hidden=false;amReportBox.replaceChildren();
  const hdr=node('div','',{class:'remote-am-rep-hdr'});
  hdr.appendChild(node('strong','Balance Report'));
  if(st.report.some(r=>r.status==='quiet'||r.status==='hot')){
   const fix=node('button','Auto Re-Balance',{type:'button',class:'primary'});
   fix.onclick=()=>sendAutoMix('rebalance');
   hdr.appendChild(fix);
  }
  amReportBox.appendChild(hdr);
  for(const r of st.report){
   const row=node('div','',{class:'remote-am-rep-row status-'+(r.status||'ok')});
   const badge=node('span',r.status==='ok'?'OK':r.status==='quiet'?'QUIET':r.status==='hot'?'LOUD':'NONE',{class:'remote-am-badge'});
   row.append(badge,node('strong',r.name||''),node('span',r.note||''));
   amReportBox.appendChild(row);
  }
 }else if(st.phase==='undone'||st.phase==='applied'){
  amReportBox.hidden=true;
 }
}
 document.body.appendChild(amDlg);
 function sendAutoMix(action){
  if(!permitted)return;
  command({op:'automix',action,room:amState.room,genre:amState.genre,priority:amState.priority,createGroups:amState.createGroups,renameChannels:amState.renameChannels,autoPan:amState.autoPan,assignments:{...amState.assignments}},true);
 }
 function openRemoteAutoMix(){
  const chs=state?.mix?.channels||[];
  amBody.replaceChildren();
  if(!chs.length){amBody.appendChild(node('p','Connect an audio input on the laptop first so Auto Mix can see your channels.'));amStatus.textContent='';try{amDlg.showModal();}catch{}return;}
  for(const ch of chs)if(!amState.assignments[ch.id])amState.assignments[ch.id]=amGuessRole(ch);
  const grid=node('div','',{class:'remote-am-grid'});
  const mkSel=(label,list,val,onChange)=>{const l=node('label',label),s=node('select');for(const [k,v] of list)s.appendChild(new Option(v,k));s.value=val;s.onchange=()=>onChange(s.value);l.appendChild(s);return l;};
  grid.append(
   mkSel('Room / Acoustics',amRooms,amState.room,v=>{amState.room=v;}),
   mkSel('Genre / Style',amGenres,amState.genre,v=>{amState.genre=v;}),
   mkSel('Priority',[['vocal','Vocal Forward'],['balanced','Balanced Band']],amState.priority,v=>{amState.priority=v;})
  );
  const checks=node('div','',{class:'remote-am-checks'});
  const mkChk=(label,checked,onChange)=>{const l=node('label',''),i=node('input','',{type:'checkbox'});i.checked=checked;i.onchange=()=>onChange(i.checked);l.append(i,node('span',label));return l;};
  checks.append(
   mkChk('Auto-create Groups',amState.createGroups,v=>{amState.createGroups=v;}),
   mkChk('Auto-rename & color',amState.renameChannels,v=>{amState.renameChannels=v;}),
   mkChk('Auto-pan stereo',amState.autoPan,v=>{amState.autoPan=v;})
  );
  const chList=node('div','',{class:'remote-am-channels'});
  chs.forEach((ch,idx)=>{
   const row=node('div','',{class:'remote-am-row'});
   const name=node('span',(ch.input+1)+' · '+ch.name,{class:'remote-am-chname',title:ch.name});
   const solo=node('button','S',{type:'button',class:'remote-am-solo','aria-pressed':String(!!ch.solo),title:'Solo / PFL in headphones'});
   solo.onclick=()=>{ch.solo=!ch.solo;solo.setAttribute('aria-pressed',String(ch.solo));command({op:'channel',index:idx,parameter:'solo',value:ch.solo},true);render();};
   const sel=node('select',{'aria-label':'Role for '+ch.name});
   for(const [k,v] of amRoles)sel.appendChild(new Option(v,k));
   sel.value=amState.assignments[ch.id]||'unused';
   sel.onchange=()=>{amState.assignments[ch.id]=sel.value;};
   row.append(name,solo,sel);
   chList.appendChild(row);
  });
  const actions=node('div','',{class:'remote-am-actions'});
  const mkBtn=(label,cls,fn)=>{const b=node('button',label,{type:'button',class:cls});b.onclick=fn;return b;};
  actions.append(
   mkBtn('Start Soundcheck (12s)','primary',()=>{sendAutoMix('soundcheck');amStatus.textContent='Live Soundcheck running (12s)… Keep the band playing.';$('remoteAudioStatus').textContent='Auto Mix Soundcheck (12s) running…';}),
   mkBtn('Instant Setup','',()=>{sendAutoMix('apply');amStatus.textContent='Instant Auto Mix applied! Mixer will update in a moment.';$('remoteAudioStatus').textContent='Auto Mix applied.';}),
   mkBtn('Re-Check (6s)','',()=>{sendAutoMix('recheck');amStatus.textContent='Balance Re-Check running (6s) on laptop…';}),
   mkBtn('Undo','',()=>{sendAutoMix('undo');amStatus.textContent='Sent Undo / Revert to laptop mixer.';}),
   mkBtn('Open on Laptop','',()=>{sendAutoMix('open');amStatus.textContent='Opened Auto Mix window on laptop.';})
  );
  amBody.append(grid,checks,chList,actions);
  amStatus.textContent='Changes apply directly to the live broadcast mixer on the laptop.';
  try{amDlg.showModal();}catch{}
 }

 const permDlg=node('dialog','',{id:'remotePermissionDialog',class:'streaming-dialog remote-perm-dialog'});
 permDlg.innerHTML='<h2>Enable Live Audio &amp; Permissions</h2><p>Your Live Remote is connected! Tap <strong>Allow Sound &amp; Start</strong> so this browser can play the live broadcast mix and <strong>Solo / PFL</strong> channels.</p><ul><li><strong>Sound playback:</strong> Required by phones/tablets to hear the mix.</li><li><strong>Microphone / Camera:</strong> Only requested if you open a phone camera slot.</li></ul><div class="remote-perm-actions"><button id="remotePermSkip" type="button">Continue Silently</button><button id="remotePermAllow" type="button" class="primary">Allow Sound &amp; Start</button></div>';
 document.body.appendChild(permDlg);
 $('remotePermSkip').onclick=()=>{if(permDlg.open)permDlg.close();};
 $('remotePermAllow').onclick=()=>{if(permDlg.open)permDlg.close();if(player.context?.state==='suspended')player.context.resume().catch(()=>{});startMonitoring();};
 window.addEventListener('remoteconnection',e=>{
  permitted=e.detail.approved&&e.detail.role==='facebook';token=e.detail.token||'';tabs.hidden=!permitted;
  clearTimeout(syncRetry);
  if(permitted){
   chooseTab(audio.getAttribute('aria-selected')==='true'?'audio':'visual');
   // Immediately request fresh mixer state so channels appear in <1s instead of waiting
   requestSync();
   syncRetry=setTimeout(()=>{if(permitted&&!state)requestSync();},900);
   if(!permPromptShown&&!listening){permPromptShown=true;try{permDlg.showModal();}catch{}}
   autoMonitor();
  }else{
   panel.hidden=true;autoAttempted=false;permPromptShown=false;if(permDlg.open)permDlg.close();player.stop();listening=false;listenButton();
   for(const timer of pending.values())clearTimeout(timer);pending.clear();
  }
 });
 window.addEventListener('remotemessage',e=>{
  const m=e.detail;
  if(m.type==='audioState'&&permitted){clearTimeout(syncRetry);state=m.state;render();autoMonitor();}
  else if(m.type==='audioMeters'&&permitted){meters=m;if(!state)requestSync();drawMeters();}
  else if(m.type==='audioAutoMixStatus'&&permitted){renderRemoteAmStatus(m.status);}
  else if(m.type==='audioError')$('remoteAudioStatus').textContent=m.message;
 });
 window.iowoRemoteAudio={state:()=>state,meters:()=>meters,player,chooseTab,command,requestSync,listenTo:source=>{if(!['studio','facebook'].includes(source))return;player.stop();monitorSource=source;autoAttempted=false;startMonitoring();},monitorSource:()=>monitorSource,refreshLayout:()=>{if(!dragging.size)render();}};
})();
