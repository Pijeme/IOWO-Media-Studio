'use strict';
// Controls bind to Program sources, independently of the selected workspace or Preview.
(()=>{
 const $=id=>document.getElementById(id),A=iowoSuite.visualApi,M=IOWOSceneModel,V=iowoVisuals,P=iowoScripture,S=iowoSermon;
 const bar=document.createElement('div');bar.id='liveContext';bar.setAttribute('role','group');bar.setAttribute('aria-label','Live source controls');
 bar.innerHTML='<label class="live-context-choice">Live <select id="liveContextSource" aria-label="Live source to control"></select></label><div id="liveContextControls"></div>';
 const capture=$('quickCapture'),heading=capture.parentElement;heading.appendChild(bar);bar.appendChild(capture);document.body.classList.add('live-context-enabled');
 const outputControls=document.createElement('div');outputControls.id='liveOutputControls';outputControls.className='live-output-controls';outputControls.setAttribute('role','group');outputControls.setAttribute('aria-label','Phone and output controls');outputControls.append($('phoneTabletControl'),$('quickOutputs'));heading.appendChild(outputControls);
 $('liveContextSource').title='Choose a live source to control. Both lists the sources from each output separately.';
 $('outputTarget').setAttribute('aria-label','Output target');$('outputTarget').title='Output target';
 let contexts=[],chosen='',route='',signature='',controlKey='',cameraKey='',manual=false;
 const outputs=()=>$('outputMode').value==='same'?['facebook']:$('outputTarget').value==='both'?['facebook','led']:[$('outputTarget').value];
 const outputName=o=>o==='led'?'Second Screen':'Facebook';
 function entry(output,layer,scene,index){
  let kind=layer.kind,deck=kind==='notes'?layer.notesSnapshot?.deckId||'':'',slide=kind==='notes'?(layer.notesSnapshot?.slideIndex||0)+1:0;const match=/^slide:(.*):(\d+)$/.exec(layer.source||'');
  if(match){kind='slides';deck=match[1];slide=Number(match[2]);}else if(kind==='powerpoint'){kind='powerpoint';deck=(layer.source||'').replace(/^native:/,'');}else if((layer.source||'').startsWith('animated:')){kind='animation';deck=layer.source.slice(9);}else if(kind==='video'&&layer.mediaSnapshot?.kind==='audio')kind='music';
  const device=kind==='camera'?devices.find(d=>d.id===layer.cameraId||!layer.cameraId&&d.slot===Number(layer.source)):null;
  const name=device?device.slot+' · '+device.name:layer.mediaSnapshot?.name||layer.mediaName||layer.name||scene?.name||({camera:'Camera '+layer.source,image:'Image',color:'Color',text:'Text'})[kind]||kind;
  const background=kind==='video'&&layer.role==='background'&&!layer.mediaAudio&&!layer.sermonMedia;
  return {key:output+':'+kind+':'+layer.id,kind,name,output,scene,index,layer,device,deck,slide,background};
 }
 function gather(){
  const result=[];
  for(const output of outputs()){
   const scene=A.liveScene(output),layers=M.renderLayers(scene,output).filter(l=>l.visible!==false&&l.opacity!==0&&l.kind!=='empty');
   if(scene&&layers.length){
    if(layers.length>1&&!String(scene.id||'').startsWith('notes:'))result.push({key:output+':scene:'+scene.id,kind:'scene',name:scene.name,output,scene});
    for(const layer of layers)result.push(entry(output,layer,scene,scene.layers.findIndex(l=>l.id===layer.id)));
   }else{
    const image=output==='led'?ledImage:facebookImage,color=output==='led'?ledColor:facebookColor,device=output==='led'?sources.get(ledDeviceId)?.device:bySlot(switcher.active)?.device;
    if(image){result.push({key:output+':legacy-media',kind:image instanceof HTMLVideoElement?'video':'image',name:image.iowoName||(image instanceof HTMLVideoElement?'Live video':'Live image'),output,element:image,legacy:true,background:image instanceof HTMLVideoElement});}
    else if(color)result.push({key:output+':legacy-color',kind:'color',name:'Live color',output,color,legacy:true});
    else if(device)result.push({key:output+':camera:'+device.id,kind:'camera',name:device.slot+' · '+device.name,output,device});
    else result.push({key:output+':standby',kind:'standby',name:'Standby',output});
   }
   const scripture=P.liveState(output);if(scripture)result.push({key:output+':scripture:'+scripture.id,kind:'scripture',name:scripture.passage.reference,output});
   const notesLive=window.iowoNotes?.live(output);if(notesLive&&!scripture)result.push({key:output+':notes:'+notesLive.deckId,kind:'notes',name:notesLive.deckName||'Notes',output,deck:notesLive.deckId,slide:(notesLive.slideIndex||0)+1});
   const lyrics=iowoSongWorkspace.liveFrame();if(lyrics?.lines?.length&&!scripture&&!notesLive)result.push({key:output+':lyrics:'+lyrics.songId,kind:'lyrics',name:'Song lyrics',output,songId:lyrics.songId});
   for(const overlay of window.iowoLiveOverlays?.active()||[])if(overlay.target==='both'||overlay.target===output)result.push({key:output+':overlay:'+overlay.id,kind:'overlay',name:overlay.name||'Announcement',output,overlay});
  }
  const music=A.musicPlayer();if(music?.active)result.push({key:'music:'+music.layer.id,kind:'music',name:music.layer.mediaSnapshot?.name||'Music',layer:music.layer,element:music.video,music:true});
  return result;
 }
 const kindName=c=>c.background?'Background video':({video:'Video',animation:'Presentation video',camera:'Camera',slides:'Slides',notes:'Notes',powerpoint:'PowerPoint',scripture:'Scripture',lyrics:'Lyrics',music:'Music',image:'Image',color:'Color',scene:'Scene',text:'Text',overlay:'Announcement',standby:'Standby'})[c.kind]||c.kind;
 const current=()=>gather().find(c=>c.key===chosen);
 function player(c){return c?.element||(c?.layer?.kind==='video'?A.video(c.layer,'program:'+c.output):null);}
 function editableLayer(c){if(c?.music)return A.musicPlayer()?.layer;if(!c?.scene||!c.layer)return null;return c.scene.presentationArea===c.layer.id&&c.scene.presentationContent?c.scene.presentationContent:c.scene.layers[c.index];}
 function patch(c,values){const layer=editableLayer(c);if(layer)Object.assign(layer,values);const retained=c?.layer&&A.videoPlayer?.(c.layer);if(retained)Object.assign(retained.layer,values);if(c?.scene&&c.layer?.kind==='video'){const rendered=M.renderLayers(c.scene,c.output).find(l=>l.id===c.layer.id);if(rendered)A.video(rendered,'program:'+c.output);}if(c?.legacy&&c.element)for(const key of ['loop','muted','volume'])if(key in values)c.element[key]=values[key];A.updateMediaPlayback();}
 function keepBackgroundPlaying(c){
  if(!c.background)return;const layer=editableLayer(c),video=player(c);
  if(layer&&(layer.playing!==true||layer.loop!==true)||c.legacy&&!video?.loop)patch(c,{playing:true,loop:true});
  if(video instanceof HTMLVideoElement&&video.readyState>=2&&video.paused&&!video.error)video.play().catch(()=>{});
 }
 function fitVideo(fit){
  const c=current();if(!c||!['video','animation'].includes(c.kind))return;
  if(c.legacy)c.element.iowoFit=fit;else{patch(c,{fit});if(c.scene?.presentationArea===c.layer?.id&&c.scene.layers[c.index])c.scene.layers[c.index].fit=fit;}
  if(c.background&&c.layer?.source)V.rememberMediaFraming?.(c.layer.source,fit);refresh();
 }
 function videoFramingControls(box,c){
  const layer=editableLayer(c)||c.layer,whole=c.legacy||layer&&Math.abs(layer.x)<.001&&Math.abs(layer.y)<.001&&Math.abs(layer.w-1)<.001&&Math.abs(layer.h-1)<.001;
  const fit=button('liveVideofit','Fit',()=>fitVideo('fit')),fill=button('liveVideofill',whole?'Fill screen':'Fill frame',()=>fitVideo('fill'));
  fit.title='Show the entire video. Side bars may remain.';fill.title='Fill the video area while preserving proportions. Some edges will be cropped.';box.append(fit,fill);
 }
 function mediaAction(action,value){const c=current(),video=player(c);if(!(video instanceof HTMLVideoElement))return;
  if(action==='loop'||action==='muted'){patch(c,{[action]:!!value});if(action==='muted'&&value)iowoMediaAudio.reset();}
  else if(action==='seek'){if(Number.isFinite(video.duration)&&video.duration>0){iowoMediaAudio.reset();video.currentTime=video.duration*Math.max(0,Math.min(100,value))/100;}}
  else{
   const playing=action!=='pause'&&action!=='stop';
   if(playing){if(editableLayer(c)?.mediaAudio&&!editableLayer(c)?.muted)iowoMediaAudio.warnIfUnavailable();iowoMediaAudio.prepare();}
   if(c.music&&action==='stop')A.stopMusic(c.layer);else patch(c,{playing});
   if((action==='stop'||action==='restart'||playing&&video.ended)&&video.readyState>=1){iowoMediaAudio.reset();video.currentTime=0;}
   if(playing)video.play().catch(()=>{});else video.pause();A.updateMediaPlayback();
  }refresh();
 }
 function scopedOutput(c){if(c?.output&&$('outputMode').value==='separate'&&$('outputTarget').value!==c.output){$('outputTarget').value=c.output;$('outputTarget').dispatchEvent(new Event('change'));}}
 function editLive(){const c=current();if(!c?.scene)return;scopedOutput(c);V.openEditor(M.clone(c.scene),c.scene.id,Math.max(0,c.index||0));}
 function moveSlide(delta){const c=current();if(!c)return;
  if(c.kind==='powerpoint'){const native=S.native.state();if(native.running&&native.ready&&native.presentation===c.deck)chrome.webview.postMessage({type:'sermonNativeCommand',action:delta>0?'next':'previous'});return;}
  const deck=S.record('presentations',c.deck),number=c.slide+delta,slide=deck?.slides.find(s=>s.number===number);if(!slide||!c.scene)return;
  const scene=M.clone(c.scene),layer=scene.presentationArea===c.layer.id&&scene.presentationContent?scene.presentationContent:scene.layers[c.index],id='slide:'+c.deck+':'+number,asset=S.assets().find(a=>a.id===id);if(!asset)return;
  Object.assign(layer,{kind:'image',source:id,mediaSnapshot:M.clone(asset),mediaName:asset.name});A.prepareTake(scene,c.output);refresh();
 }
 function button(id,text,fn){const b=document.createElement('button');b.id=id;b.type='button';b.textContent=text;b.onclick=fn;return b;}
 function checkbox(id,text,fn){const label=document.createElement('label'),input=document.createElement('input');input.id=id;input.type='checkbox';input.onchange=()=>fn(input.checked);label.append(input,document.createTextNode(text));return label;}
 function controls(c){const box=$('liveContextControls');box.replaceChildren();capture.hidden=c.kind!=='camera';
  if(c.background){
   videoFramingControls(box,c);const status=document.createElement('span');status.id='liveBackgroundPlayback';status.className='live-background-playback';box.appendChild(status);
  }else if(['video','animation','music'].includes(c.kind)){
   for(const [id,text,action] of [['liveMediaPlay','Play','play'],['liveMediaPause','Pause','pause'],['liveMediaStop','Stop','stop'],['liveMediaRestart','Restart','restart']])box.appendChild(button(id,text,()=>mediaAction(action)));
   const seek=document.createElement('input');seek.id='liveMediaSeek';seek.type='range';seek.min=0;seek.max=100;seek.step=.1;seek.setAttribute('aria-label','Live media playback position');seek.oninput=()=>mediaAction('seek',Number(seek.value));const time=document.createElement('output');time.id='liveMediaTime';box.append(seek,time,checkbox('liveMediaLoop','Loop',v=>mediaAction('loop',v)),checkbox('liveMediaMute','Mute',v=>mediaAction('muted',v)),button('liveMediaRouting','Audio output…',()=>iowoAudioMixer.openMediaRouting()));
   if(c.kind!=='music')videoFramingControls(box,c);
  }else if(c.kind==='camera'){
   const camera=c.device?.id||c.layer?.cameraId||'';if(cameraKey!==camera){cameraKey=camera;refreshQuickCapture();}
  }else if(c.kind==='notes'){
   box.append(button('liveNotesPrevious','← Previous',()=>{const x=current();if(x)iowoNotes.moveLive(x.output,-1);}),button('liveNotesNext','Next →',()=>{const x=current();if(x)iowoNotes.moveLive(x.output,1);}),button('liveNotesClear','Clear notes',()=>{const x=current();if(x)iowoNotes.clear(x.output);}),button('liveNotesStyle','Text style…',()=>{const x=current();if(x)iowoNotes.openStyle(x.deck,x.slide-1);}));const position=document.createElement('span');position.id='liveNotesPosition';box.append(position);
  }else if(['slides','powerpoint'].includes(c.kind)){
   box.append(button('liveSlidePrevious','← Previous',()=>moveSlide(-1)),button('liveSlideNext','Next →',()=>moveSlide(1)));const position=document.createElement('span');position.id='liveSlidePosition';box.append(position,button('livePresentationSettings','Presentation…',()=>{const x=current();if(!x)return;iowoSongWorkspace.workspace('sermon');iowoSermonDesign.changeTab('powerpoint');if(S.record('presentations',x.deck)){S.setPresentation(x.deck);if(x.slide)S.setSlideIndex(x.slide-1);}}));
  }else if(c.kind==='scripture'){
   box.append(button('liveScripturePrevious','← Page',()=>{const x=current();if(x)P.moveLivePage(-1,x.output);refresh();}),button('liveScriptureNext','Page →',()=>{const x=current();if(x)P.moveLivePage(1,x.output);refresh();}),button('liveScriptureClear','Clear Scripture',()=>{const x=current();if(x)P.clear(x.output);refresh();}),button('liveScriptureSettings','Scripture settings…',()=>{const x=current();if(!x)return;$('sermonScriptureSettings').click();$('sermonStyleTarget').value=$('outputMode').value==='same'?'both':x.output;$('sermonStyleTarget').dispatchEvent(new Event('change'));}));
   $('liveScripturePrevious').title=$('liveScriptureNext').title='Outputs sharing this live passage keep the same page progression.';
  }else if(c.kind==='lyrics'){
   box.append(button('liveLyricsPrevious','← Lyrics',()=>iowoSongWorkspace.command('previous')),button('liveLyricsNext','Lyrics →',()=>iowoSongWorkspace.command('next')),button('liveLyricsClear','Clear lyrics',()=>{iowoSongWorkspace.command('clear');refresh();}),button('liveLyricsSettings','Lyrics settings…',()=>{const x=current();if(x)iowoSuite.lyricsApi.setTarget($('outputMode').value==='same'?'both':x.output);$('lyricStyleButton').click();}));
  }else if(c.kind==='standby')box.appendChild(button('liveStandbySettings','Standby settings…',()=>$('standby').click()));
  else if(c.kind==='overlay')box.appendChild(button('liveOverlaySettings','Announcement settings…',()=>{const x=current();if(x)iowoLiveOverlays.open(x.overlay);}));
  else if(c.kind==='color'){
   const color=document.createElement('input');color.id='liveBackgroundColor';color.type='color';color.setAttribute('aria-label','Live background color');color.onchange=()=>{const x=current();if(!x)return;if(x.legacy){if(x.output==='led')ledColor=color.value;else facebookColor=color.value;}else patch(x,{color:color.value});};box.appendChild(color);if(c.scene)box.appendChild(button('liveSceneEdit','Edit color…',editLive));
  }else{
   if(c.kind==='image'&&c.scene){for(const fit of ['fit','fill'])box.appendChild(button('liveImage'+fit,fit==='fit'?'Fit':'Fill',()=>{const x=current();if(x)patch(x,{fit});}));}
   if(c.scene)box.appendChild(button('liveSceneEdit',c.kind==='scene'?'Edit live scene…':c.kind==='image'?'Edit image…':'Edit text…',editLive));
   else box.appendChild(button('liveBackgroundSettings','Backgrounds…',()=>V.setTab('backgrounds')));
  }
 }
 const time=value=>{value=Number.isFinite(value)?Math.max(0,Math.floor(value)):0;return Math.floor(value/60)+':'+String(value%60).padStart(2,'0');};
 function refresh(){
  const nextRoute=$('outputMode').value+'|'+$('outputTarget').value;if(route!==nextRoute){route=nextRoute;chosen='';manual=false;}
  contexts=gather();for(const c of contexts)keepBackgroundPlaying(c);if(!manual||!contexts.some(c=>c.key===chosen)){manual=false;const preferred=['camera','video','animation','powerpoint','slides','notes','music','scripture','lyrics','image','color','scene','text','overlay','standby'].map(k=>contexts.find(c=>c.kind===k)).find(Boolean);chosen=preferred?.key||contexts[0]?.key||'';}
  const labels=contexts.map(c=>[c.key,($('outputMode').value==='separate'&&c.output?outputName(c.output)+' · ':'')+kindName(c)+' · '+c.name]),nextSignature=JSON.stringify(labels);
  if(nextSignature!==signature){signature=nextSignature;$('liveContextSource').replaceChildren(...labels.map(([id,label])=>new Option(label,id)));}
  $('liveContextSource').value=chosen;const c=contexts.find(c=>c.key===chosen);if(!c)return;
  bar.dataset.kind=c.kind;bar.dataset.background=String(!!c.background);bar.title='Controls for the live '+kindName(c).toLowerCase()+': '+c.name;const nextKey=c.key+'|'+c.kind+'|'+(c.device?.id||c.layer?.source||'')+'|'+!!c.background;
  if(nextKey!==controlKey){controlKey=nextKey;controls(c);if(c.kind==='camera')refreshQuickCapture();}
  if(c.background){const video=player(c);$('liveBackgroundPlayback').textContent=video?.error?'Video unavailable':video?.readyState>=2?'Always looping':'Loading background…';}
  else if(['video','animation','music'].includes(c.kind)){
   const v=player(c),layer=editableLayer(c)||c.layer,duration=v?.duration;$('liveMediaPlay').disabled=!v||!v.paused&&!v.ended;$('liveMediaPause').disabled=!v||v.paused;$('liveMediaSeek').disabled=!Number.isFinite(duration)||duration<=0;
   if(document.activeElement!==$('liveMediaSeek'))$('liveMediaSeek').value=Number.isFinite(duration)&&duration>0?v.currentTime/duration*100:0;
   $('liveMediaTime').textContent=time(v?.currentTime)+' / '+time(duration);$('liveMediaLoop').checked=layer?layer.loop!==false:!!v?.loop;$('liveMediaMute').checked=layer?!!layer.muted:!!v?.muted;
  }else if(c.kind==='notes'){
   const selected=iowoNotes.state().doc,deck=selected?.id===c.deck?selected:S.db().notes?.find(r=>r.id===c.deck)?.value,count=deck?IOWONotesModel.parse(deck.text).slides.length:0;$('liveNotesPrevious').disabled=!deck||c.slide<=1;$('liveNotesNext').disabled=!deck||c.slide>=count;$('liveNotesStyle').disabled=!deck;$('liveNotesPosition').textContent=c.slide+' / '+(count||'?');
  }else if(c.kind==='slides'){
   const deck=S.record('presentations',c.deck);$('liveSlidePrevious').disabled=!deck||c.slide<=1;$('liveSlideNext').disabled=!deck||c.slide>=deck.slides.length;$('liveSlidePosition').textContent=c.slide+' / '+(deck?.slides.length||'?');
  }else if(c.kind==='powerpoint'){
   const n=S.native.state(),ready=n.running&&n.ready&&n.presentation===c.deck;$('liveSlidePrevious').disabled=$('liveSlideNext').disabled=!ready;$('liveSlidePosition').textContent=ready?'Slide '+n.slide+' · Build '+n.click:'';
  }else if(c.kind==='scripture'){const s=P.liveState(c.output);$('liveScripturePrevious').disabled=!s?.previousPage;$('liveScriptureNext').disabled=!s?.nextPage;}
  else if(c.kind==='lyrics'){const same=iowoSongWorkspace.selectedId()===c.songId;$('liveLyricsPrevious').disabled=!same||$('previousSection').disabled;$('liveLyricsNext').disabled=!same||$('nextSection').disabled;}
  else if(c.kind==='color'&&document.activeElement!==$('liveBackgroundColor'))$('liveBackgroundColor').value=c.legacy?c.color:editableLayer(c)?.color||'#000000';
  if(['video','animation'].includes(c.kind)){const fit=c.legacy?c.element.iowoFit:editableLayer(c)?.fit||c.layer?.fit;for(const value of ['fit','fill'])$('liveVideo'+value)?.setAttribute('aria-pressed',String(value===(fit==='fill'?'fill':'fit')));}
 }
 $('liveContextSource').onchange=()=>{chosen=$('liveContextSource').value;manual=true;controlKey='';refresh();};
 bar.addEventListener('focusin',()=>chrome.webview.postMessage({type:'editingSettings',open:true}));bar.addEventListener('focusout',()=>queueMicrotask(()=>chrome.webview.postMessage({type:'editingSettings',open:!!document.querySelector('dialog[open]')||!!document.activeElement?.matches('input,select,textarea')})));
 window.iowoLiveContext={refresh,cameraIds:()=>{const c=contexts.find(c=>c.key===chosen);return c?.kind==='camera'?[c.device?.id||c.layer?.cameraId].filter(Boolean):null;},state:()=>({selected:chosen,contexts:contexts.map(({key,kind,name,output})=>({key,kind,name,output}))})};
 for(const id of ['outputMode','outputTarget'])$(id).addEventListener('change',refresh);
 window.addEventListener('scripturechange',refresh);window.addEventListener('sermonnoteschange',refresh);setInterval(refresh,200);refresh();
})();
