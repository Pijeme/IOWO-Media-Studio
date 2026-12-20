window.mediaWorkspaceChecks={done:false,ok:false,checks:[]};
(async()=>{
 const result=window.mediaWorkspaceChecks,$=id=>document.getElementById(id),A=iowoSuite.visualApi,M=IOWOSceneModel,S=iowoSermon;
 const check=(ok,label)=>{result.checks.push({ok:!!ok,label});if(!ok)throw Error(label);};
 const wait=async predicate=>{for(let i=0;i<100;i++){if(predicate())return;await new Promise(r=>setTimeout(r,50));}throw Error('Timed out: '+predicate);};
 try{
  const original=JSON.stringify(A.snapshot().active),library=A.snapshot().settings['sermon-media'];
  $('songMode').click();check(getComputedStyle($('mediaWorkspace')).display==='none','Media is hidden in other workspaces');$('mediaMode').click();check(document.body.dataset.workspace==='media'&&!$('mediaWorkspace').hidden&&$('sermonWorkspace').hidden&&$('songWorkspace').hidden,'Media opens its own workspace');
  check($('sermonMode').nextElementSibling===$('mediaMode')&&$('mediaMode').nextElementSibling===$('liveMode')&&!$('sermonMediaTab'),'Media sits between Sermon and Live');
  check(JSON.stringify(A.snapshot().active)===original,'Opening Media leaves Program unchanged');
  check($('sermonMediaList').querySelectorAll('.media-card').length===5,'The existing library shows video, music and image cards');
  await wait(()=>[...$('sermonMediaList').querySelectorAll('img')].every(i=>i.complete&&i.naturalWidth>0));
  check($('sermonMediaList').querySelectorAll('img').length===3,'Images and both HEVC samples have usable thumbnails');
  const presentationAssets=S.assets;try{S.assets=()=>[...presentationAssets(),{id:'slide:generated-fixture:1',name:'Generated slide',kind:'image',sourceType:'slide',url:library.find(x=>x.kind==='image').url},{id:'copied-render',name:'Old generated slide',kind:'image',sourcePath:'C:\\Studio\\.state\\render\\sermons\\fixture\\slide1.png',url:library.find(x=>x.kind==='image').url}];iowoVisuals.setTab('backgrounds');document.querySelector('#backgroundCategories [data-category=image]').click();check(!document.querySelector('#backgroundSourceGrid [data-asset-id="slide:generated-fixture:1"]')&&!iowoVisuals.availableSources().assets.some(x=>x.id==='copied-render')&&!!document.querySelector('#backgroundSourceGrid [data-asset-id="ordinary-background"]'),'PowerPoint-generated images stay out of Backgrounds while ordinary images remain');check(S.assets().some(x=>x.id==='slide:generated-fixture:1'),'Presentation slide assets remain available to Sermon');}finally{S.assets=presentationAssets;}
  const widths=[];for(const size of ['large','medium','small','list']){$('mediaThumbnailSize').value=size;$('mediaThumbnailSize').dispatchEvent(new Event('change'));widths.push($('sermonMediaList').querySelector('.media-thumb').getBoundingClientRect().width);check($('sermonMediaList').dataset.size===size,'Thumbnail view changes to '+size);}
  check(widths[0]>widths[2]&&widths[3]<widths[0],'Thumbnail sizes change the displayed pictures');
  const order=()=>[...$('sermonMediaList').querySelectorAll('.media-card')].map(b=>b.dataset.mediaId),initialOrder=order();$('mediaArrange').click();
  $('sermonMediaList').querySelector('.media-card:last-child').click();$('mediaMoveEarlier').click();
  check(order()[3]===initialOrder[4]&&JSON.stringify(A.snapshot().active)===original,'Move earlier arranges media without publishing');
  $('mediaMoveLater').click();check(order().join()===initialOrder.join(),'Move later restores the order');
  const data=new DataTransfer(),cards=$('sermonMediaList').querySelectorAll('.media-card');cards[4].dispatchEvent(new DragEvent('dragstart',{dataTransfer:data,bubbles:true}));cards[0].dispatchEvent(new DragEvent('drop',{dataTransfer:data,bubbles:true,cancelable:true}));
  check(order()[0]===initialOrder[4],'Dragging a thumbnail arranges the media');result.order=order();
  await wait(()=>JSON.stringify(A.snapshot().settings.mediaOrder)===JSON.stringify(result.order));$('mediaArrange').click();check(getComputedStyle($('mediaArrangeTools')).display==='none','Arrangement controls hide after Done arranging');
  $('mediaTypeFilter').value='audio';$('mediaTypeFilter').dispatchEvent(new Event('change'));check($('sermonMediaList').querySelectorAll('.media-card').length===2,'Music filter shows only music');
  const audio=library.find(x=>x.kind==='audio'),video=library.filter(x=>x.kind==='video').at(-1),base=M.create('Music picture','custom');base.transition='cut';base.layers=[{...M.layer('color'),color:'#cc2211'}];
  await A.prepareTake(base,'facebook');const liveBeforeMusic=JSON.stringify(A.snapshot().active);iowoVisuals.stage({...base,name:'Unpublished edit',layers:[{...M.layer('color'),color:'#1122cc'}]});
  const previewBeforeMusic=JSON.stringify(iowoVisuals.previewComposition());S.remoteMediaSelect(audio.id);
  check(JSON.stringify(iowoVisuals.previewComposition())===previewBeforeMusic,'Selecting music preserves prepared visual edits');
  check(JSON.stringify(A.snapshot().active)===liveBeforeMusic,'Selecting music leaves Program unchanged');
  await iowoMediaAudio.prepare();$('sermonMediaPlay').click();await wait(()=>A.musicPlayer()?.video.readyState>=2&&A.musicPlayer().video.currentTime>0);
  const liveLayer=A.musicPlayer().layer;let player=A.musicPlayer().video;
  check(player.videoWidth===0&&Number.isFinite(player.duration),'MP3 plays directly when Play is clicked without Take Live');
  check(JSON.stringify(A.snapshot().active)===liveBeforeMusic,'Playing music leaves the live picture and unpublished edits unchanged');
  await wait(()=>iowoMediaAudio.attached(player));check(true,'Direct music uses the existing shared media audio worklet');
  let position=player.currentTime;iowoVisuals.chooseAsset('builtin:black');$('takeVisualLive').click();await new Promise(r=>setTimeout(r,350));
  check(A.musicPlayer().video===player&&!player.paused&&player.currentTime>position,'Changing Backgrounds keeps the same music playing without restarting it');
  position=player.currentTime;const nextScene=M.create('Another scene','custom');nextScene.layers=[{...M.layer('color'),color:'#116633'}];await A.prepareTake(nextScene,'facebook');await new Promise(r=>setTimeout(r,200));
  check(A.musicPlayer().video===player&&!player.paused&&player.currentTime>position,'Changing scenes preserves music playback');
  $('sermonMediaPause').click();check(player.paused,'Pause controls independent music');
  $('sermonMediaSeek').value=50;$('sermonMediaSeek').dispatchEvent(new Event('input'));check(Math.abs(player.currentTime-player.duration/2)<.2,'Seek controls independent music');
  $('sermonMediaLoop').checked=true;$('sermonMediaLoop').dispatchEvent(new Event('change'));check(liveLayer.loop,'Loop controls independent music');
  $('sermonMediaPlay').click();await wait(()=>!player.paused);$('songMode').click();$('sermonMode').click();$('liveMode').click();check(!player.paused,'Workspace changes preserve music');$('mediaMode').click();
  $('sermonMediaStop').click();check(player.paused&&player.currentTime===0&&!A.musicPlayer().active,'Stop resets music and releases its audio priority');
  S.remoteMediaSelect(library.filter(x=>x.kind==='audio')[1].id);$('sermonMediaPlay').click();await wait(()=>A.musicPlayer().video!==player&&!A.musicPlayer().video.paused);check(player.paused,'Playing another music track replaces the prior player');$('sermonMediaStop').click();

  $('mediaThumbnailSize').value='medium';$('mediaThumbnailSize').dispatchEvent(new Event('change'));
  S.remoteMediaSelect(video.id);check(!A.liveScene('facebook').layers.some(l=>l.source===video.id),'Selecting a video leaves current Program in place');$('sermonMediaTake').click();await wait(()=>A.liveScene('facebook')?.layers.some(l=>l.source===video.id));
  const clip=A.liveScene('facebook').layers.find(l=>l.source===video.id);player=A.video(clip,'program:facebook');await wait(()=>player.videoWidth>0&&player.currentTime>0);check(player.videoWidth<=1920&&player.videoHeight<=1080,'HEVC video plays using its compatible Full HD copy');
  $('sermonMediaPause').click();document.querySelectorAll('dialog[open]').forEach(d=>d.close());result.ok=true;
 }catch(error){result.error=error.stack||error.message;}finally{result.done=true;}
})();
