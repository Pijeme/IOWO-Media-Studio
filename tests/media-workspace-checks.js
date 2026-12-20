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
  const audio=library.find(x=>x.kind==='audio'),video=library.filter(x=>x.kind==='video').at(-1),base=M.create('Music picture','custom');base.transition='cut';base.layers=[{...M.layer('color'),color:'#cc2211'}];iowoVisuals.stage(base);
  S.remoteMediaSelect(audio.id);const staged=iowoVisuals.previewComposition(),layer=staged.layers.find(l=>l.source===audio.id);
  check(staged.layers[0].color==='#cc2211'&&layer.mediaAudio&&layer.kind==='video'&&layer.mediaSnapshot.kind==='audio','Music keeps the prepared picture and joins the shared audio path');
  check(JSON.stringify(A.snapshot().active)===original,'Selecting music stays in Preview');
  await iowoMediaAudio.prepare();$('sermonMediaTake').click();await wait(()=>A.liveScene('facebook')?.layers.some(l=>l.source===audio.id));
  const liveLayer=A.liveScene('facebook').layers.find(l=>l.source===audio.id);let player=A.video(liveLayer,'program:facebook');await wait(()=>player.readyState>=2&&player.currentTime>0&&!player.paused);
  check(player.videoWidth===0&&Number.isFinite(player.duration),'MP3-derived music decodes as audio');
  await wait(()=>iowoMediaAudio.attached(player));check(true,'Music reaches the existing media audio worklet');
  const canvas=document.createElement('canvas');canvas.width=128;canvas.height=72;const ctx=canvas.getContext('2d');A.render(ctx,A.liveScene('facebook'),'program:facebook');const pixel=ctx.getImageData(64,36,1,1).data;check(pixel[0]===204&&pixel[1]===34&&pixel[2]===17,'Music leaves the live picture visible');
  $('sermonMediaPause').click();check(player.paused,'Pause controls live music');
  $('sermonMediaSeek').value=50;$('sermonMediaSeek').dispatchEvent(new Event('input'));check(Math.abs(player.currentTime-player.duration/2)<.2,'Seek controls live music');
  $('sermonMediaLoop').checked=true;$('sermonMediaLoop').dispatchEvent(new Event('change'));check(liveLayer.loop,'Loop controls live music');
  $('sermonMediaPlay').click();await wait(()=>!player.paused);$('songMode').click();$('sermonMode').click();$('liveMode').click();check(!player.paused,'Workspace changes preserve media playback');$('mediaMode').click();
  $('songMode').click();iowoVisuals.stage(M.create('Other workspace edit','single'));$('mediaMode').click();check(iowoVisuals.previewComposition().layers.some(l=>l.source===audio.id),'Media remembers its prepared composition across other workspaces');
  $('sermonMediaStop').click();check(player.paused&&player.currentTime===0,'Stop resets live music');
  $('mediaThumbnailSize').value='medium';$('mediaThumbnailSize').dispatchEvent(new Event('change'));
  S.remoteMediaSelect(video.id);check(A.liveScene('facebook').layers.some(l=>l.source===audio.id),'Selecting a video leaves current Program in place');$('sermonMediaTake').click();await wait(()=>A.liveScene('facebook')?.layers.some(l=>l.source===video.id));
  const clip=A.liveScene('facebook').layers.find(l=>l.source===video.id);player=A.video(clip,'program:facebook');await wait(()=>player.videoWidth>0&&player.currentTime>0);check(player.videoWidth<=1920&&player.videoHeight<=1080,'HEVC video plays using its compatible Full HD copy');
  $('sermonMediaPause').click();document.querySelectorAll('dialog[open]').forEach(d=>d.close());result.ok=true;
 }catch(error){result.error=error.stack||error.message;}finally{result.done=true;}
})();
