'use strict';
// One effect plays at a time; music and video keep their independent native media bus playback.
(()=>{
 const $=id=>document.getElementById(id),A=iowoSuite.visualApi,host=chrome.webview;
 const names=['Door knock','Telephone ring','Doorbell','Footsteps','Rain','Thunder','Wind','Birds','Heartbeat','Clock ticking','Church bell','Applause'];
 const bankRevision='recorded-1';
 const cueUrl=url=>/^https:\/\/studio\.iowo\.local\/sound-effects\/pad-(?:[1-9]|1[0-2])\.wav(?:\?.*)?$/.test(url)?url.split('?')[0]+'?v='+bankRevision:url;
 const defaults=()=>names.map((name,i)=>({name,url:cueUrl('https://studio.iowo.local/sound-effects/pad-'+(i+1)+'.wav'),volume:.6,loop:false}));
 let pads=defaults(),editIndex=0,cueEpoch=0,requestedPad=null;const players=new Map();
 const panel=document.createElement('section');panel.id='soundPads';panel.setAttribute('aria-label','Sound effect pads');
 panel.innerHTML='<div class="sound-pad-heading"><strong>SOUND PADS</strong><span>Right-click to edit</span><button id="soundPadsStop" type="button">Stop all</button></div><div id="soundPadGrid"></div><p id="soundPadStatus" role="status">Effects use Media Audio output.</p>';
 $('sermonMediaAudioStatus').before(panel);
 const dialog=document.createElement('dialog');dialog.id='soundPadDialog';dialog.innerHTML='<div class="dialog-heading"><h2 id="soundPadTitle">Sound pad</h2><button id="soundPadClose" type="button">Close</button></div><label>Name <input id="soundPadName" maxlength="60"></label><label>Volume <input id="soundPadVolume" type="range" min="0" max="100" step="1"><output id="soundPadVolumeValue"></output></label><label><input id="soundPadLoop" type="checkbox"> Loop until stopped</label><div class="sermon-row"><button id="soundPadFile" type="button">Add / change file…</button><button id="soundPadStop" type="button">Stop pad</button><button id="soundPadDelete" type="button">Delete effect</button><button id="soundPadRestore" type="button">Restore sample</button></div><p>Click a pad to play or retrigger it. Each pad stops the previous effect; music and video continue. Stop pad or Stop all ends a looping cue. Volume also follows the shared Media bus.</p>';document.body.appendChild(dialog);
 const playing=()=>[...players.values()].filter(p=>!p.video.paused&&!p.video.ended);
 function status(text){$('soundPadStatus').textContent=text;}
 function save(){host.postMessage({type:'suiteSave',table:'settings',id:'soundPads',value:pads});}
 function stopPlayer(index){const player=players.get(index);if(player){player.layer.playing=false;player.video.pause();if(player.video.readyState>=1)player.video.currentTime=0;}}
 function stop(index){if(requestedPad===index){cueEpoch++;requestedPad=null;}stopPlayer(index);draw();A.updateMediaPlayback();}
 function stopAll(){cueEpoch++;requestedPad=null;for(const index of players.keys())stopPlayer(index);draw();A.updateMediaPlayback();status('All sound pads stopped.');}
 function release(index){stop(index);const player=players.get(index);if(player){player.video.removeAttribute('src');player.video.load();players.delete(index);}A.updateMediaPlayback();}
 function draw(){const grid=$('soundPadGrid');grid.replaceChildren();pads.forEach((pad,index)=>{const button=document.createElement('button'),player=players.get(index);button.type='button';button.className='sound-pad';button.dataset.pad=index;button.setAttribute('aria-pressed',String(!!player&&!player.video.paused&&!player.video.ended));button.title=(pad?.name||'Empty pad')+' · Stops the previous effect · Right-click to edit';const number=document.createElement('b'),label=document.createElement('span');number.textContent=String(index+1).padStart(2,'0');label.textContent=pad?.name||'Add effect';button.append(number,label);button.onclick=()=>pad?.url?play(index):(stopAll(),edit(index));button.oncontextmenu=e=>{e.preventDefault();edit(index);};grid.appendChild(button);});}
 async function play(index){
  const pad=pads[index];if(!pad?.url)return;
  const request=++cueEpoch;requestedPad=index;for(const other of players.keys())stopPlayer(other);draw();A.updateMediaPlayback();
  // Start context activation during the click, before awaiting setup.
  const prepared=iowoMediaAudio.prepare();iowoMediaAudio.warnIfUnavailable();
  let player=players.get(index);if(!player){const video=document.createElement('video');video.playsInline=true;video.preload='auto';video.muted=true;video.src=pad.url;player={video,layer:{id:'sound-pad-'+index,source:'sound-pad-'+index,playing:true,muted:false,volume:pad.volume,loop:pad.loop}};players.set(index,player);video.onended=()=>{draw();A.updateMediaPlayback();};video.onerror=()=>{status('Could not play '+pad.name+'. Right-click to choose another audio file.');draw();A.updateMediaPlayback();};}
  player.layer.playing=true;player.layer.volume=pad.volume;player.video.loop=pad.loop;if(player.video.readyState>=1)player.video.currentTime=0;
  const ready=await prepared;if(request!==cueEpoch||requestedPad!==index||players.get(index)!==player)return;
  if(!ready){player.layer.playing=false;status('Sound pad audio could not start. Check Media Audio output.');draw();A.updateMediaPlayback();return;}
  // Attach before play so no sample escapes directly to the browser output.
  iowoMediaAudio.connect(player.video);
  try{await player.video.play();if(request!==cueEpoch)return;status(pad.name+' · '+Math.round(pad.volume*100)+'%');}catch(error){if(request!==cueEpoch)return;status('Could not play '+pad.name+': '+error.message);}draw();A.updateMediaPlayback();
 }
 function edit(index){editIndex=index;const pad=pads[index];$('soundPadTitle').textContent='Sound pad '+(index+1);$('soundPadName').value=pad?.name||'';$('soundPadVolume').value=Math.round((pad?.volume??.6)*100);$('soundPadVolumeValue').textContent=$('soundPadVolume').value+'%';$('soundPadLoop').checked=!!pad?.loop;dialog.showModal();host.postMessage({type:'editingSettings',open:true});}
 function update(){if(!pads[editIndex])return;const pad=pads[editIndex];pad.name=$('soundPadName').value.trim()||'Sound '+(editIndex+1);pad.volume=Number($('soundPadVolume').value)/100;pad.loop=$('soundPadLoop').checked;$('soundPadVolumeValue').textContent=Math.round(pad.volume*100)+'%';const player=players.get(editIndex);if(player){player.layer.volume=pad.volume;player.video.loop=pad.loop;}draw();A.updateMediaPlayback();save();}
 $('soundPadName').onchange=update;$('soundPadVolume').oninput=update;$('soundPadLoop').onchange=update;
 $('soundPadClose').onclick=()=>dialog.close();dialog.addEventListener('close',()=>host.postMessage({type:'editingSettings',open:!!document.querySelector('dialog[open]')}));
 $('soundPadFile').onclick=()=>host.postMessage({type:'sermonMediaPadFile',pad:editIndex});
 $('soundPadStop').onclick=()=>stop(editIndex);$('soundPadsStop').onclick=stopAll;
 $('soundPadDelete').onclick=()=>{release(editIndex);pads[editIndex]=null;save();draw();dialog.close();};
 $('soundPadRestore').onclick=()=>{release(editIndex);pads[editIndex]=defaults()[editIndex];save();draw();dialog.close();};
 host.addEventListener('message',event=>{const m=event.data;if(m.type==='suiteData'){const saved=A.snapshot().settings.soundPads;if(Array.isArray(saved)&&saved.length===12){const next=saved.map(p=>p&&typeof p.url==='string'&&p.url.startsWith('https://studio.iowo.local/')?{name:String(p.name||'Sound').slice(0,60),url:cueUrl(p.url),volume:Math.max(0,Math.min(1,Number(p.volume)||0)),loop:!!p.loop}:null);for(const [index,player] of players){if(next[index]?.url!==player.video.src)release(index);else{player.layer.volume=next[index].volume;player.video.loop=next[index].loop;}}pads=next;draw();}}else if(m.type==='soundPadFile'&&Number.isInteger(m.pad)&&m.pad>=0&&m.pad<12){release(m.pad);pads[m.pad]={name:m.name,url:m.url,volume:pads[m.pad]?.volume??.6,loop:pads[m.pad]?.loop??false};save();draw();if(dialog.open&&editIndex===m.pad){$('soundPadName').value=m.name;}}});
 window.iowoSoundPads={playing,play,stop,stopAll,edit,state:()=>pads.map((pad,index)=>{const pl=players.get(index);return {index,name:pad?.name||'',hasAudio:!!pad?.url,active:!!pl&&!pl.video.paused&&!pl.video.ended};})};draw();
})();
