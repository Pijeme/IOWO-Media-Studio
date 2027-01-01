'use strict';
// Live Broadcast Auto-Mix Wizard: role assignment, room & genre tuning,
// live soundcheck measurement, instant setup, group creation, and balance re-check.
(()=>{
 const L=iowoLiveStudio,$=id=>document.getElementById(id),{node,notice,profileChanged}=L;
 const ROLES=[
  {id:'unused',label:'Unused / Mute',group:null,color:'#516175',pan:0,fader:-90,targetOffset:-90,preset:null,gate:false,reverb:-90,delay:-90},
  {id:'pastor',label:'Pastor / Main Mic',group:'Vocals',color:'#38bdf8',pan:0,fader:0,targetOffset:0,preset:'Pastor — Warm & Clear',gate:false,reverb:-14,delay:-90},
  {id:'pulpit',label:'Pulpit / Lectern Mic',group:'Vocals',color:'#60a5fa',pan:0,fader:-1,targetOffset:-.5,preset:'Pulpit / Lectern Mic',gate:false,reverb:-14,delay:-90},
  {id:'lapel',label:'Lapel / Headset Mic',group:'Vocals',color:'#7dd3fc',pan:0,fader:-1,targetOffset:-.5,preset:'Lapel / Headset Mic',gate:false,reverb:-16,delay:-90},
  {id:'lead-male',label:'Lead Vocal — Male',group:'Vocals',color:'#34d399',pan:0,fader:0,targetOffset:0,preset:'Worship Lead — Male',gate:false,reverb:-5,delay:-10},
  {id:'lead-female',label:'Lead Vocal — Female',group:'Vocals',color:'#2dd4bf',pan:0,fader:0,targetOffset:0,preset:'Worship Lead — Female',gate:false,reverb:-4,delay:-9},
  {id:'backing-male',label:'Backing Vocal — Male',group:'Vocals',color:'#5eead4',pan:.22,fader:-4.5,targetOffset:-4,preset:'Backing Vocal — Male',gate:false,reverb:-4,delay:-90},
  {id:'backing-female',label:'Backing Vocal — Female',group:'Vocals',color:'#5eead4',pan:-.22,fader:-4.5,targetOffset:-4,preset:'Backing Vocal — Female',gate:false,reverb:-4,delay:-90},
  {id:'backing-vocal',label:'Backing Vocal (General)',group:'Vocals',color:'#5eead4',pan:.22,fader:-4.5,targetOffset:-4,preset:'Backing Vocals / Choir',gate:false,reverb:-4,delay:-90},
  {id:'choir',label:'Choir / Congregation',group:'Vocals',color:'#99f6e4',pan:0,fader:-6,targetOffset:-5.5,preset:'Backing Vocals / Choir',gate:false,reverb:-3,delay:-90},
  {id:'kick',label:'Kick / Bass Drum',group:'Drums',color:'#f59e0b',pan:0,fader:-3,targetOffset:-2.5,preset:'Kick Drum — Punchy Worship',gate:true,reverb:-90,delay:-90},
  {id:'snare',label:'Snare Drum',group:'Drums',color:'#fb923c',pan:0,fader:-3.5,targetOffset:-3,preset:'Snare Drum — Crisp Top',gate:true,reverb:-8,delay:-90},
  {id:'tom1',label:'Tom 1 (High)',group:'Drums',color:'#fbbf24',pan:-.35,fader:-5,targetOffset:-4.5,preset:'Tom 1 — High Tom (Punchy)',gate:true,reverb:-10,delay:-90},
  {id:'tom2',label:'Tom 2 (Mid)',group:'Drums',color:'#facc15',pan:.08,fader:-5,targetOffset:-4.5,preset:'Tom 2 — Mid Tom (Punchy)',gate:true,reverb:-10,delay:-90},
  {id:'tom3',label:'Tom 3 (Floor)',group:'Drums',color:'#eab308',pan:.42,fader:-4.5,targetOffset:-4,preset:'Tom 3 — Floor Tom (Deep Punch)',gate:true,reverb:-10,delay:-90},
  {id:'hihat',label:'Hi-Hat',group:'Drums',color:'#fde047',pan:-.32,fader:-10,targetOffset:-9.5,preset:'Hi-Hat — Clean & Crisp',gate:false,reverb:-16,delay:-90},
  {id:'cymbals',label:'Cymbals / Ride',group:'Drums',color:'#fef08a',pan:.32,fader:-9.5,targetOffset:-9,preset:'Cymbals / Ride — Smooth',gate:false,reverb:-12,delay:-90},
  {id:'oh-left',label:'Overhead Left',group:'Drums',color:'#fed7aa',pan:-.75,fader:-7.5,targetOffset:-7,preset:'Drum Overheads — Church Kit',gate:false,reverb:-12,delay:-90},
  {id:'oh-right',label:'Overhead Right',group:'Drums',color:'#fdba74',pan:.75,fader:-7.5,targetOffset:-7,preset:'Drum Overheads — Church Kit',gate:false,reverb:-12,delay:-90},
  {id:'edrum-l',label:'Electronic Drums Left',group:'Drums',color:'#fb923c',pan:-.95,fader:-4.5,targetOffset:-4,preset:'Electronic Drums — Punchy Worship',gate:false,reverb:-14,delay:-90},
  {id:'edrum-r',label:'Electronic Drums Right',group:'Drums',color:'#f97316',pan:.95,fader:-4.5,targetOffset:-4,preset:'Electronic Drums — Punchy Worship',gate:false,reverb:-14,delay:-90},
  {id:'edrum-mono',label:'Electronic Drums (Mono)',group:'Drums',color:'#f59e0b',pan:0,fader:-4,targetOffset:-3.5,preset:'Electronic Drums — Punchy Worship',gate:false,reverb:-14,delay:-90},
  {id:'bass',label:'Bass Guitar',group:'Band',color:'#a78bfa',pan:0,fader:-4,targetOffset:-3.5,preset:'Bass Guitar — Tight Low End',gate:false,reverb:-90,delay:-90},
  {id:'acoustic',label:'Acoustic Guitar',group:'Band',color:'#c084fc',pan:-.35,fader:-6.5,targetOffset:-6,preset:'Acoustic Guitar — Worship',gate:false,reverb:-8,delay:-90},
  {id:'electric',label:'Electric Guitar',group:'Band',color:'#e879f9',pan:.38,fader:-6.5,targetOffset:-6,preset:'Electric Guitar — Ambient',gate:false,reverb:-6,delay:-8},
  {id:'keys',label:'Keys / Piano',group:'Band',color:'#818cf8',pan:-.18,fader:-6,targetOffset:-5.5,preset:'Keys / Worship Pad',gate:false,reverb:-7,delay:-90},
  {id:'pad',label:'Worship Pad / Synth',group:'Band',color:'#6366f1',pan:.18,fader:-7.5,targetOffset:-7,preset:'Keys / Worship Pad',gate:false,reverb:-3,delay:-90},
  {id:'track-l',label:'Backing Track Left',group:'Band',color:'#94a3b8',pan:-1,fader:-6,targetOffset:-5.5,preset:'Backing Track — Worship Full',gate:false,reverb:-90,delay:-90},
  {id:'track-r',label:'Backing Track Right',group:'Band',color:'#64748b',pan:1,fader:-6,targetOffset:-5.5,preset:'Backing Track — Worship Full',gate:false,reverb:-90,delay:-90},
  {id:'playback',label:'Backing Track / Media (Mono)',group:'Band',color:'#94a3b8',pan:0,fader:-6,targetOffset:-5.5,preset:'Backing Track — Worship Full',gate:false,reverb:-90,delay:-90}
 ];
 const ROOMS={
  small:{label:'Small / Dry Room',reverbBoost:2.5,masterFx:'Concert Hall',masterEq:'Broadcast — Small Room / Dry Mix',hpfDelta:0,gateDelta:0},
  medium:{label:'Medium Sanctuary',reverbBoost:0,masterFx:'Worship Vocal Plate',masterEq:'Broadcast — Clean & Balanced',hpfDelta:0,gateDelta:0},
  large:{label:'Large / Echoey Hall',reverbBoost:-5,masterFx:'Tight Studio Room',masterEq:'Broadcast — Bright / Acoustic Hall',hpfDelta:10,gateDelta:3},
  outdoor:{label:'Outdoor / Open Tent',reverbBoost:2,masterFx:'Concert Hall',masterEq:'Broadcast — Worship Full & Warm',hpfDelta:20,gateDelta:2}
 };
 const GENRES={
  contemporary:{label:'Contemporary Worship (Hillsong / Bethel)',kickPreset:'Kick Drum — Punchy Worship',snarePreset:'Snare Drum — Crisp Top',tomStyle:'Punchy',drumDelta:0,bassDelta:0,bandDelta:0,reverbDelta:1,delayOn:true,masterComp:'Broadcast — Worship Full & Warm',masterFx:'Hall + Worship Delay'},
  gospel:{label:'Gospel / High-Energy Praise',kickPreset:'Kick Drum — Deep Sub / Modern',snarePreset:'Snare Drum — Gospel / Tight Crack',tomStyle:'Attack / Rock',drumDelta:1.5,bassDelta:1.5,bandDelta:.5,reverbDelta:-1,delayOn:false,masterComp:'Broadcast — Worship Loud & Punchy',masterFx:'Worship Vocal Plate'},
  acoustic:{label:'Acoustic / Intimate / Hymns',kickPreset:'Kick Drum — Acoustic / Natural',snarePreset:'Snare Drum — Warm / Fat',tomStyle:'Warm / Round',drumDelta:-2.5,bassDelta:-1,bandDelta:1,reverbDelta:0,delayOn:false,masterComp:'Broadcast — Gentle Stream Polish',masterFx:'Warm Sanctuary'},
  rock:{label:'Rock / Youth Worship',kickPreset:'Kick Drum — Deep Sub / Modern',snarePreset:'Snare Drum — Gospel / Tight Crack',tomStyle:'Attack / Rock',drumDelta:2,bassDelta:1,bandDelta:1,reverbDelta:0,delayOn:true,masterComp:'Broadcast — Worship Loud & Punchy',masterFx:'Concert Hall'},
  preaching:{label:'Preaching / Spoken Word Only',kickPreset:'Kick Drum — Acoustic / Natural',snarePreset:'Snare Drum — Warm / Fat',tomStyle:'Warm / Round',drumDelta:-4,bassDelta:-3,bandDelta:-3,reverbDelta:-6,delayOn:false,masterComp:'Broadcast — Sermon / Speech Focus',masterFx:'Tight Studio Room'}
 };
 const ROLE_MAP=Object.fromEntries(ROLES.map(r=>[r.id,r]));
 const GROUP_COLORS={Vocals:'#34d399',Drums:'#f59e0b',Band:'#a78bfa'};
 let assignments={},room='medium',genre='contemporary',priority='vocal',createGroups=true,renameChannels=true,autoPan=true;
 let undoSnapshot=null,measuring=null,lastReport=null;
 const dlg=L.dialog('audioAutoMixDialog','Live Broadcast Auto Mix');
 const body=node('div','',{class:'automix-body'});
 dlg.appendChild(body);
 const p=()=>L.state().profile,channels=()=>p()?.mix?.channels||[];
 const clamp=(v,a,b)=>Math.max(a,Math.min(b,v));
 function guessRole(ch){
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
 function presetForRole(roleId,g){
  if(roleId==='kick')return g.kickPreset;
  if(roleId==='snare')return g.snarePreset;
  if(roleId==='tom1')return 'Tom 1 — High Tom ('+g.tomStyle+')';
  if(roleId==='tom2')return 'Tom 2 — Mid Tom ('+g.tomStyle+')';
  if(roleId==='tom3')return 'Tom 3 — Floor Tom ('+(g.tomStyle==='Punchy'?'Deep Punch':g.tomStyle==='Attack / Rock'?'Thunder / Modern':'Warm / Round')+')';
  if(roleId==='edrum-l'||roleId==='edrum-r'||roleId==='edrum-mono')return genre==='acoustic'?'Electronic Drums — Warm & Natural':'Electronic Drums — Punchy Worship';
  if(roleId==='track-l'||roleId==='track-r'||roleId==='playback')return priority==='vocal'?'Backing Track — Vocal Pocket':'Backing Track — Worship Full';
  return ROLE_MAP[roleId]?.preset||null;
 }
 function isLeadRole(roleId){return roleId==='lead-male'||roleId==='lead-female'||roleId==='pastor'||roleId==='pulpit'||roleId==='lapel';}
 function isBgvRole(roleId){return roleId==='backing-vocal'||roleId==='backing-male'||roleId==='backing-female'||roleId==='choir';}
 function targetRmsFor(roleId,bgvCount=1){
  const r=ROLE_MAP[roleId],g=GENRES[genre]||GENRES.contemporary;if(!r||r.id==='unused')return -90;
  let off=r.targetOffset;
  if(r.group==='Drums')off+=g.drumDelta;
  else if(roleId==='bass')off+=g.bassDelta;
  else if(r.group==='Band')off+=g.bandDelta;
  if(isBgvRole(roleId)){
   // Attenuate backing vocals by count so multiple BGVs sum cleanly behind 1 lead vocal
   const sumCut=bgvCount>1?Math.round(10*Math.log10(bgvCount)*10)/10:0;
   off=Math.min(off,-6)-sumCut;
   if(priority==='vocal')off-=1.5;
  }else if(priority==='vocal'){
   if(isLeadRole(roleId))off+=1.5;
   else if(r.group!=='Vocals')off-=2.5;
  }
  return -16+off; // Broadcast target: Lead vocal / Pastor clearly forward around -14.5 to -16 dBFS RMS
 }
 function applyMix(stats=null){
  const profile=p();if(!profile||!profile.mix?.channels?.length)return;
  if(!undoSnapshot)undoSnapshot=JSON.stringify(profile.mix);
  const mix=profile.mix,rm=ROOMS[room]||ROOMS.medium,gn=GENRES[genre]||GENRES.contemporary;
  const activeIndices=[],bgvIndices=[],groupMembers={Vocals:[],Drums:[],Band:[]};
  const bgvCount=mix.channels.filter(ch=>isBgvRole(assignments[ch.id]||'unused')).length;
  const bgvSumCut=bgvCount>1?Math.round(10*Math.log10(bgvCount)*10)/10:0;
  mix.channels.forEach((ch,i)=>{
   const roleId=assignments[ch.id]||'unused',role=ROLE_MAP[roleId]||ROLE_MAP.unused;
   if(roleId==='unused'){ch.mute=true;return;}
   activeIndices.push(i);
   ch.mute=false;
   if(role.group&&groupMembers[role.group])groupMembers[role.group].push(ch.id);
   if(roleId==='backing-vocal'||roleId==='backing-male'||roleId==='backing-female')bgvIndices.push(i);
   if(renameChannels){
    const countSame=activeIndices.filter(idx=>(assignments[mix.channels[idx].id]||'')===roleId).length;
    ch.name=countSame>1?(role.label.split(' — ')[0]+' '+countSame):role.label.split(' — ')[0];
    ch.color=role.color;
   }
   if(autoPan)ch.pan=role.pan;
   const presetName=presetForRole(roleId,gn);
   if(presetName){
    const eq=IOWOAudioPresets.create('eq',presetName,'channel');
    if(eq.highPass&&rm.hpfDelta)eq.highPassHz=Math.min(400,Math.round(eq.highPassHz+rm.hpfDelta));
    ch.eq=eq;
    const comp=IOWOAudioPresets.create('compressor',presetName,'channel');
    // If we have live soundcheck stats, adapt compressor threshold to actual measured RMS!
    const st=stats?.[i];
    if(st&&st.activeCount>=4&&st.activeRmsDb>-55){
     comp.thresholdDb=Math.round(clamp(st.activeRmsDb-4,-48,-8)*10)/10;
    }
    ch.compressor=comp;
    if(role.gate){
     const gate=IOWOAudioPresets.create('gate',presetName,'channel');
     if(st&&st.noiseFloorDb>-85&&st.activeRmsDb>st.noiseFloorDb+8){
      gate.thresholdDb=Math.round(clamp(st.noiseFloorDb+6+rm.gateDelta,-70,-22)*10)/10;
     }else if(rm.gateDelta){
      gate.thresholdDb=Math.round(clamp(gate.thresholdDb+rm.gateDelta,-70,-22)*10)/10;
     }
     ch.gate=gate;
    }else{
     ch.gate=Object.assign(iowoAudioMixer.defaultGate(),{bypass:true});
    }
   }
   // FX sends tuned by role, room, and genre
   let rev=role.reverb;
   if(rev>-89)rev=clamp(Math.round((rev+rm.reverbBoost+gn.reverbDelta)*10)/10,-28,0);
   let del=gn.delayOn?role.delay:-90;
   ch.reverbSendDb=rev;ch.delaySendDb=del;ch.effectsBypass=(rev<=-89&&del<=-89);
   ch.effectsPresetName='';ch.effectsPresetSignature='';
   // Fader leveling: live soundcheck measurement vs smart starting fader
   const st=stats?.[i];
   if(st&&st.activeCount>=4&&st.activeRmsDb>-55){
    const desired=targetRmsFor(roleId,bgvCount);
    const neededFader=clamp(desired-st.activeRmsDb,-36,6);
    ch.faderDb=Math.round(neededFader*10)/10;
   }else{
    let f=role.fader;
    if(role.group==='Drums')f+=gn.drumDelta;
    else if(roleId==='bass')f+=gn.bassDelta;
    else if(role.group==='Band')f+=gn.bandDelta;
    if(isBgvRole(roleId)){
     f=Math.min(f,-6.5)-bgvSumCut;
     if(priority==='vocal')f-=1.5;
    }else if(priority==='vocal'){
     if(isLeadRole(roleId))f+=1.5;
     else if(role.group!=='Vocals')f-=2.5;
    }
    ch.faderDb=Math.round(clamp(f,-30,4)*10)/10;
   }
  });
  // Spread multiple backing vocals gently left/right for wide church harmonies
  if(autoPan&&bgvIndices.length>1){
   bgvIndices.forEach((idx,k)=>{mix.channels[idx].pan=Math.round((-.35+.7*(k/(bgvIndices.length-1)))*100)/100;});
  }
  // Optional auto-groups: Vocals, Drums, Band
  if(createGroups){
   const nextGroups=[];
   for(const gName of ['Vocals','Drums','Band']){
    const members=groupMembers[gName];if(!members.length)continue;
    const existing=(mix.groups||[]).find(g=>g.name.toLowerCase()===gName.toLowerCase());
    const onlyEdrums=gName==='Drums'&&members.every(id=>/^edrum-/.test(assignments[id]||''));
    const eq=gName==='Drums'&&!onlyEdrums?IOWOAudioPresets.create('eq','Drum Kit — Full Bus / Group','channel'):Object.assign(iowoAudioMixer.defaultEq(),{bypass:true});
    const comp=gName==='Drums'?IOWOAudioPresets.create('compressor','Drum Kit — Full Bus / Group','channel'):Object.assign(iowoAudioMixer.defaultCompressor(),{bypass:gName!=='Vocals',thresholdDb:-18,ratio:2,attackMs:18,releaseMs:200,makeupDb:1});
    nextGroups.push({id:existing?.id||crypto.randomUUID(),name:gName,color:GROUP_COLORS[gName],members,faderDb:0,mute:false,reverbSendDb:-90,delaySendDb:-90,effectsBypass:false,eq,compressor:comp,effectsPresetName:'',effectsPresetSignature:''});
   }
   mix.groups=nextGroups;
  }
  // Broadcast Master processing (never touches Master Mute for safety!)
  const m=mix.master;
  m.eq=IOWOAudioPresets.create('eq',rm.masterEq,'master');
  m.compressor=IOWOAudioPresets.create('compressor',gn.masterComp,'master');
  const fxPreset=room==='large'?'Tight Studio Room':gn.masterFx;
  Object.assign(m,IOWOAudioPresets.create('effects',fxPreset,'master'));
  m.limiter=true;m.ceilingDb=-1;
  if(m.faderDb<-18)m.faderDb=-3;
  profileChanged();iowoAudioMixer.render();window.dispatchEvent(new Event('audiogroupschange'));
 }
 function postRemoteStatus(status){try{chrome.webview.postMessage({type:'remoteAutoMixStatus',status});}catch{}}
 function startMeasurement(mode,seconds){
  if(measuring)stopMeasurement();
  if(L.state().status!=='running'){const msg='Connect an audio input first to run live soundcheck or re-check.';notice(msg,true);postRemoteStatus({phase:'error',mode,message:msg});return;}
  const chs=channels(),samples=chs.map(()=>({activeRmsSum:0,activeCount:0,postRmsSum:0,postCount:0,peak:0,clips:0,minFloor:1}));
  const started=performance.now(),totalMs=seconds*1000;let lastPush=0;
  postRemoteStatus({phase:'running',mode,progress:0,remaining:seconds,message:mode==='soundcheck'?'Listening to band & vocals…':'Checking live broadcast balance…'});
  const onMeter=()=>{
   const m=L.meters();if(!m?.channels)return;
   m.channels.forEach((row,i)=>{
    const s=samples[i];if(!s)return;
    const raw=row.raw||0,rms=row.rms||0,post=row.post||0;
    s.peak=Math.max(s.peak,raw);if(row.clips>0)s.clips=row.clips;
    if(rms>0.0001&&rms<s.minFloor)s.minFloor=rms;
    if(rms>0.0018){s.activeRmsSum+=rms*rms;s.activeCount++;}
    if(post>0.0008){s.postRmsSum+=post*post;s.postCount++;}
   });
  };
  const tick=()=>{
   const elapsed=performance.now()-started,pct=Math.min(100,elapsed/totalMs*100),rem=Math.max(0,Math.ceil((totalMs-elapsed)/1000));
   const bar=$('automixProgressBar'),lbl=$('automixProgressText');
   if(bar)bar.style.width=pct+'%';
   const msg=(mode==='soundcheck'?'Listening to band & vocals… ':'Checking live broadcast balance… ')+rem+'s left';
   if(lbl)lbl.textContent=msg;
   if(performance.now()-lastPush>350){lastPush=performance.now();postRemoteStatus({phase:'running',mode,progress:Math.round(pct),remaining:rem,message:msg});}
   if(elapsed>=totalMs){
    stopMeasurement();
    const stats=samples.map(s=>({
     activeCount:s.activeCount,
     activeRmsDb:s.activeCount?L.db(Math.sqrt(s.activeRmsSum/s.activeCount)):-90,
     postRmsDb:s.postCount?L.db(Math.sqrt(s.postRmsSum/s.postCount)):-90,
     peakDb:L.db(s.peak),
     noiseFloorDb:s.minFloor<1?L.db(s.minFloor):-90,
     clips:s.clips
    }));
    if(mode==='soundcheck'){
     applyMix(stats);
     lastReport=buildReport(stats,true);
     notice('Auto Mix applied from live soundcheck! Review the balance check below.');
     postRemoteStatus({phase:'done',mode,progress:100,remaining:0,message:'Auto Mix applied from live soundcheck!',report:lastReport,canUndo:!!undoSnapshot});
    }else{
     lastReport=buildReport(stats,false);
     notice('Live balance check complete.');
     postRemoteStatus({phase:'done',mode,progress:100,remaining:0,message:'Live balance check complete.',report:lastReport,canUndo:!!undoSnapshot});
    }
    renderDialog();
   }
  };
  window.addEventListener('audiometerschange',onMeter);
  const timer=setInterval(tick,100);
  measuring={mode,timer,onMeter};
  renderDialog();tick();
 }
 function stopMeasurement(){if(!measuring)return;clearInterval(measuring.timer);window.removeEventListener('audiometerschange',measuring.onMeter);measuring=null;}
 function buildReport(stats,fromSoundcheck){
  const chs=channels(),rows=[];
  chs.forEach((ch,i)=>{
   const roleId=assignments[ch.id]||'unused';if(roleId==='unused')return;
   const st=stats[i],target=targetRmsFor(roleId);
   // Estimate post-fader level right after soundcheck or use actual measured post level on re-check
   const measuredPost=fromSoundcheck?(st.activeCount?st.activeRmsDb+(ch.faderDb||0):-90):st.postRmsDb;
   const diff=measuredPost-target;
   let status='ok',note='Balanced & audible in broadcast mix';
   if(st.clips>0||st.peakDb>-1){status='hot';note='Input clipping ('+st.peakDb.toFixed(1)+' dBFS) — lower hardware gain!';}
   else if(st.activeCount<3&&st.postCount<3){status='silent';note='No signal heard during check — check mic / instrument';}
   else if(diff<-5.5){status='quiet';note=Math.abs(diff).toFixed(1)+' dB too quiet — may be buried in live stream';}
   else if(diff>5.5){status='hot';note='+'+diff.toFixed(1)+' dB too loud — overpowering the mix';}
   rows.push({index:i,name:ch.name,role:ROLE_MAP[roleId]?.label||roleId,measured:measuredPost,target,diff,status,note});
  });
  return rows;
 }
 function applyRebalance(){
  if(!lastReport)return;const chs=channels();let adjusted=0;
  for(const row of lastReport){
   if(row.status!=='quiet'&&row.status!=='hot')continue;
   const ch=chs[row.index];if(!ch||row.measured<=-85)continue;
   const delta=clamp(-row.diff,-8,8);
   ch.faderDb=Math.round(clamp((ch.faderDb||0)+delta,-36,8)*10)/10;
   row.status='ok';row.note='Re-balanced ('+(delta>=0?'+':'')+delta.toFixed(1)+' dB)';adjusted++;
  }
  if(adjusted){profileChanged();iowoAudioMixer.render();notice('Re-balanced '+adjusted+' channel(s) toward broadcast target.');renderDialog();}
 }
 function toggleSolo(ch){
  if(!ch)return;
  const next=!ch.solo;
  ch.solo=next;
  profileChanged();
  iowoAudioMixer.render();
  syncSoloButtons();
 }
 function clearAllSolo(){
  let changed=false;
  for(const ch of channels()){
   if(ch.solo){ch.solo=false;changed=true;}
  }
  if(changed){
   profileChanged();
   iowoAudioMixer.render();
   syncSoloButtons();
   notice('All Solo / PFL buttons cleared — headphones back to main mix.');
  }
 }
 function syncSoloButtons(){
  const chs=channels(),anySolo=chs.some(c=>!!c.solo);
  body.querySelectorAll('[data-am-solo]').forEach(el=>{
   const ch=chs[Number(el.dataset.amSolo)];
   const active=!!ch?.solo;
   el.setAttribute('aria-pressed',String(active));
   el.classList.toggle('is-active',active);
   el.textContent=active?'Solo ON':'Solo';
  });
  const clr=$('automixClearSolo');
  if(clr){clr.hidden=!anySolo;}
 }
 function renderDialog(){
  body.replaceChildren();
  const chs=channels();
  if(!chs.length){body.appendChild(node('p','Connect an audio input source first so Auto Mix can see your channels.'));return;}
  // Ensure every channel has an assignment
  for(const ch of chs)if(!assignments[ch.id])assignments[ch.id]=guessRole(ch);
  // Section 1: Venue, Genre & Options
  const setup=node('div','',{class:'automix-grid'});
  const mkSelect=(title,entries,val,onChange)=>{
   const lbl=node('label',title),sel=node('select');
   for(const [k,v] of entries)sel.appendChild(new Option(typeof v==='string'?v:v.label,k));
   sel.value=val;sel.onchange=()=>onChange(sel.value);lbl.appendChild(sel);return lbl;
  };
  setup.append(
   mkSelect('1. Location / Room Acoustics',Object.entries(ROOMS),room,v=>{room=v;}),
   mkSelect('2. Music Genre / Service Style',Object.entries(GENRES),genre,v=>{genre=v;}),
   mkSelect('3. Broadcast Priority',[['vocal','Pastor / Vocal Forward (Recommended)'],['balanced','Balanced Band & Vocals']],priority,v=>{priority=v;})
  );
  body.appendChild(setup);
  const opts=node('div','',{class:'automix-checks'});
  const mkCheck=(title,checked,onChange)=>{const l=node('label',''),i=node('input','',{type:'checkbox'});i.checked=checked;i.onchange=()=>onChange(i.checked);l.append(i,node('span',title));return l;};
  opts.append(
   mkCheck('Auto-create Vocals, Drums & Band groups',createGroups,v=>{createGroups=v;}),
   mkCheck('Auto-rename & color channels',renameChannels,v=>{renameChannels=v;}),
   mkCheck('Auto-pan stereo width (toms, guitars, overheads, BGVs)',autoPan,v=>{autoPan=v;})
  );
  body.appendChild(opts);
  // Section 2: Channel role table
  const chHdr=node('div','',{class:'automix-ch-hdr'});
  chHdr.append(
   node('h3','4. Assign Your Channels'),
   node('span','Solo = Headphone PFL only (broadcast stays unchanged)',{class:'automix-solo-hint'})
  );
  const clearSoloBtn=node('button','Clear All Solo',{id:'automixClearSolo',type:'button',class:'automix-clear-solo'});
  clearSoloBtn.hidden=!chs.some(c=>!!c.solo);
  clearSoloBtn.onclick=clearAllSolo;
  chHdr.appendChild(clearSoloBtn);
  body.appendChild(chHdr);
  const table=node('div','',{class:'automix-channels'});
  chs.forEach((ch,i)=>{
   const row=node('div','',{class:'automix-row'});
   const name=node('span',(ch.input+1)+' · '+(ch.name||ch.driverName),{class:'automix-ch-name'});
   const meter=node('span','',{class:'automix-mini-vu','data-am-vu':i});meter.appendChild(node('i'));
   const solo=node('button',ch.solo?'Solo ON':'Solo',{type:'button',class:'automix-solo-btn'+(ch.solo?' is-active':''),'data-am-solo':i,'aria-pressed':String(!!ch.solo),title:'Solo this channel in headphones (PFL) — live broadcast mix stays unchanged'});
   solo.onclick=()=>toggleSolo(ch);
   const sel=node('select',{'aria-label':'Role for '+ch.name});
   for(const r of ROLES)sel.appendChild(new Option(r.label,r.id));
   sel.value=assignments[ch.id]||'unused';
   sel.onchange=()=>{assignments[ch.id]=sel.value;};
   row.append(name,meter,solo,sel);table.appendChild(row);
  });
  body.appendChild(table);
  // Live progress bar if measuring
  if(measuring){
   const prog=node('div','',{class:'automix-progress'}),track=node('div','',{class:'automix-progress-track'}),bar=node('div','',{id:'automixProgressBar',class:'automix-progress-bar'}),txt=node('p','Listening…',{id:'automixProgressText'}),cancel=node('button','Cancel',{type:'button'});
   cancel.onclick=()=>{stopMeasurement();renderDialog();};
   track.appendChild(bar);prog.append(txt,track,cancel);body.appendChild(prog);
  }
  // Action buttons
  const actions=node('div','',{class:'audio-toolbar automix-actions'});
  const liveBtn=node('button','Start Live Soundcheck (12s)',{type:'button',class:'primary'});liveBtn.disabled=!!measuring;liveBtn.onclick=()=>startMeasurement('soundcheck',12);
  const instantBtn=node('button','Instant Setup (No Audio Needed)',{type:'button'});instantBtn.disabled=!!measuring;instantBtn.onclick=()=>{applyMix(null);lastReport=null;notice('Instant church broadcast mix applied! Run Live Re-Check when the band plays.');renderDialog();};
  const recheckBtn=node('button','Live Re-Check Balance (6s)',{type:'button',class:'automix-recheck'});recheckBtn.disabled=!!measuring;recheckBtn.onclick=()=>startMeasurement('recheck',6);
  actions.append(liveBtn,instantBtn,recheckBtn);
  if(undoSnapshot){
   const undoBtn=node('button','Undo / Revert Mix',{type:'button'});undoBtn.disabled=!!measuring;
   undoBtn.onclick=()=>{const prof=p();if(!prof||!undoSnapshot)return;prof.mix=JSON.parse(undoSnapshot);undoSnapshot=null;lastReport=null;profileChanged();iowoAudioMixer.render();window.dispatchEvent(new Event('audiogroupschange'));notice('Reverted to your previous mix.');renderDialog();};
   actions.appendChild(undoBtn);
  }
  body.appendChild(actions);
  // Balance & Audibility Report
  if(lastReport&&lastReport.length){
   const rep=node('div','',{class:'automix-report'});
   const hdr=node('div','',{class:'automix-report-hdr'});
   hdr.appendChild(node('h3','Live Broadcast Balance & Audibility Report'));
   if(lastReport.some(r=>r.status==='quiet'||r.status==='hot')){
    const fix=node('button','Auto Re-Balance Flagged Channels',{type:'button',class:'primary'});fix.onclick=applyRebalance;hdr.appendChild(fix);
   }
   rep.appendChild(hdr);
   for(const r of lastReport){
    const item=node('div','',{class:'automix-report-row status-'+r.status});
    const badge=node('span',r.status==='ok'?'BALANCED':r.status==='quiet'?'TOO QUIET':r.status==='hot'?'TOO LOUD':'NO SIGNAL',{class:'automix-badge'});
    const ch=chs[r.index];
    const solo=node('button',ch?.solo?'Solo ON':'Solo',{type:'button',class:'automix-solo-btn'+(ch?.solo?' is-active':''),'data-am-solo':r.index,'aria-pressed':String(!!ch?.solo),title:'Solo this channel in headphones (PFL)'});
    solo.onclick=()=>toggleSolo(ch);
    item.append(badge,node('strong',r.name),node('span',r.note,{class:'automix-note'}),solo);
    rep.appendChild(item);
   }
   body.appendChild(rep);
  }
 }
 dlg.addEventListener('close',stopMeasurement);
 // Update live mini VU bars inside the open Auto Mix dialog
 window.addEventListener('audiometerschange',()=>{
  if(!dlg.open)return;const m=L.meters();if(!m?.channels)return;
  body.querySelectorAll('[data-am-vu]').forEach(el=>{
   const row=m.channels[Number(el.dataset.amVu)],bar=el.firstElementChild;
   if(bar)bar.style.width=L.level(row?.raw||0)+'%';
  });
 });
 // Inject Auto Mix button directly to the left of Arrange in the mixer toolbar
 const btn=node('button','✨ Auto Mix',{id:'openAutoMix',type:'button',title:'Guided Live Broadcast Auto Mix & Balance Check'});
 btn.onclick=()=>{lastReport=null;renderDialog();L.open(dlg);};
 const arrange=$('arrangeAudioChannels');
 if(arrange)arrange.before(btn);
 function syncBtn(){btn.disabled=!channels().length;}
 window.addEventListener('audiostatechange',syncBtn);syncBtn();
 function applyRemoteOptions(opts){
  if(!opts||typeof opts!=='object')return;
  if(opts.room&&ROOMS[opts.room])room=opts.room;
  if(opts.genre&&GENRES[opts.genre])genre=opts.genre;
  if(opts.priority==='vocal'||opts.priority==='balanced')priority=opts.priority;
  if(typeof opts.createGroups==='boolean')createGroups=opts.createGroups;
  if(typeof opts.renameChannels==='boolean')renameChannels=opts.renameChannels;
  if(typeof opts.autoPan==='boolean')autoPan=opts.autoPan;
  if(opts.assignments&&typeof opts.assignments==='object'){
   for(const ch of channels()){
    const roleId=opts.assignments[ch.id];
    if(roleId&&ROLE_MAP[roleId])assignments[ch.id]=roleId;
   }
  }
 }
 function handleRemote(payload){
  const act=payload?.action||'open';
  if(act==='open'){renderDialog();if(!dlg.open)L.open(dlg);return;}
  applyRemoteOptions(payload);
  if(act==='apply'){
   applyMix(null);lastReport=null;
   notice('Auto Mix applied from Remote! Run Re-Check when the band plays.');
   postRemoteStatus({phase:'applied',message:'Instant Auto Mix applied! Tap Re-Check (6s) when the band plays.',canUndo:!!undoSnapshot});
   if(dlg.open)renderDialog();
  }else if(act==='soundcheck'){
   startMeasurement('soundcheck',12);
   notice('Remote started Live Soundcheck (12s)…');
  }else if(act==='recheck'){
   startMeasurement('recheck',6);
   notice('Remote started Live Balance Re-Check (6s)…');
  }else if(act==='rebalance'){
   applyRebalance();
   postRemoteStatus({phase:'done',message:'Re-balanced flagged channels toward broadcast target.',report:lastReport||[],canUndo:!!undoSnapshot});
  }else if(act==='undo'){
   const prof=p();if(!prof||!undoSnapshot){postRemoteStatus({phase:'error',message:'Nothing to undo yet.'});return;}
   prof.mix=JSON.parse(undoSnapshot);undoSnapshot=null;lastReport=null;
   profileChanged();iowoAudioMixer.render();window.dispatchEvent(new Event('audiogroupschange'));
   notice('Reverted to previous mix from Remote.');
   postRemoteStatus({phase:'undone',message:'Reverted to previous mix.',canUndo:false});
   if(dlg.open)renderDialog();
  }
 }
 window.iowoAudioAutoMix={open:()=>{renderDialog();L.open(dlg);},remote:handleRemote};
})();
