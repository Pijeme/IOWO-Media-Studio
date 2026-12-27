'use strict';
(async()=>{
 const checks=[],$=id=>document.getElementById(id),A=iowoSuite.visualApi,V=iowoVisuals,M=IOWOSceneModel,C=iowoLiveContext,
  check=(ok,label)=>{if(!ok)throw Error(label);checks.push(label);},sleep=ms=>new Promise(resolve=>setTimeout(resolve,ms)),
  wait=async(fn,label)=>{for(let n=0;n<120;n++){if(fn())return;await sleep(40);}throw Error(label);},
  change=(id,value)=>{$(id).value=value;$(id).dispatchEvent(new Event('change'));C.refresh();},
  rpc=(type,fields)=>new Promise(resolve=>{const requestId=crypto.randomUUID();function listener(event){if(event.data.type===type+'Done'&&event.data.requestId===requestId){chrome.webview.removeEventListener('message',listener);resolve();}}chrome.webview.addEventListener('message',listener);chrome.webview.postMessage({type,requestId,...fields});}),
  viewport=(width,height,scale=1)=>rpc('videoTestViewport',{width,height,scale});
 try{
  change('outputMode','same');iowoSongWorkspace.workspace('song');V.setTab('backgrounds');
  V.chooseAsset('fixture-video');check(V.previewComposition().layers[0].fit==='fill'&&$('previewMediafill').getAttribute('aria-pressed')==='true','Video backgrounds default to Fill screen in Preview');
  document.querySelector('[data-asset-id="fixture-video"] .favorite-background').click();document.activeElement?.blur();iowoLiveControls.shortcut(1);check(V.previewComposition().layers[0].fit==='fill','Favorite background keyboard shortcuts also default to Fill screen');
  const replacementScene=M.create('Replace background','custom');replacementScene.layers=[{...M.layer('color'),role:'background',fit:'fit',x:.1,y:.1,w:.8,h:.8}];V.stage(replacementScene);V.chooseAsset('fixture-video','background');const replacement=V.previewComposition().layers[0];check(replacement.fit==='fill'&&replacement.x===.1&&replacement.w===.8,'Replacing a scene background defaults to Fill while preserving its area');
  const scene=M.create('4:3 background video','custom');scene.transition='cut';scene.layers=[{...M.layer('video','fixture-video'),role:'background',loop:false,playing:false,muted:true}];A.take(scene,'facebook');C.refresh();
  const layer=A.liveScene('facebook').layers[0],video=A.video(layer,'program:facebook');await wait(()=>video.readyState>=2,'4:3 video loads');C.refresh();A.updateMediaPlayback();await wait(()=>!video.paused,'Background auto-plays');
  check(video.videoWidth/video.videoHeight<1.4,'The test reproduces a video narrower than the 16:9 output');
  check(layer.playing&&layer.loop&&video.loop&&!video.paused,'Background videos automatically play and loop');
  check(!$('liveMediaPlay')&&!$('liveMediaPause')&&!$('liveMediaStop')&&!$('liveMediaRestart')&&!$('liveMediaSeek'),'Background toolbar has no redundant transport or seek controls');
  check($('liveBackgroundPlayback').textContent==='Always looping','Background toolbar explains automatic looping');
  const canvas=document.createElement('canvas');canvas.width=1280;canvas.height=720;const c=canvas.getContext('2d'),render=()=>{A.render(c,A.liveScene('facebook'),'program:facebook');return c.getImageData(15,360,1,1).data;};
  let pixel=render();check(pixel[0]<5&&pixel[1]<5&&pixel[2]<5,'Fit preserves the whole 4:3 picture with side bars');
  V.chooseAsset('fixture-image');const prepared=JSON.stringify(V.previewComposition());video.currentTime=.5;await wait(()=>video.readyState>=2&&!video.seeking,'Video seek settles');const time=video.currentTime,player=video;$('liveVideofill').click();pixel=render();
  check(layer.fit==='fill'&&pixel[1]>40&&pixel[2]>40,'Fill screen actually removes the side bars in rendered output');
  check(A.video(layer,'program:facebook')===player&&video.currentTime>=time-.05&&!video.paused,'Live framing keeps the same player and timeline');
  check(JSON.stringify(V.previewComposition())===prepared,'Changing live framing preserves a different prepared Preview');
  $('liveVideofit').click();pixel=render();check(layer.fit==='fit'&&pixel[1]<5,'Fit reverses the framing change');
  $('liveVideofill').click();V.chooseAsset('fixture-video');check(V.previewComposition().layers[0].fit==='fill','The chosen background framing is remembered for the next selection');
  check(!$('previewMediafill').hidden&&!$('previewMediafit').hidden,'Preview offers direct Fit and Fill controls for video');
  $('previewMediafit').click();check(V.previewComposition().layers[0].fit==='fit'&&layer.fit==='fill','Preview framing edits stay off air until Take Live');V.chooseAsset('fixture-video');check(V.previewComposition().layers[0].fit==='fit','An explicit Fit choice overrides the Fill default on later selections');document.activeElement?.blur();iowoLiveControls.shortcut(1);check(V.previewComposition().layers[0].fit==='fit','Favorite background shortcuts respect an explicitly remembered Fit choice');
  $('previewMediafill').click();check(V.previewComposition().layers[0].fit==='fill','Preview can prepare a full-frame video');
  change('outputMode','separate');change('outputTarget','facebook');const led=M.create('Independent Second Screen','custom');led.layers=[{...M.layer('color'),color:'#284050'}];A.take(led,'led');const other=JSON.stringify(A.liveScene('led'));C.refresh();$('liveVideofit').click();check(JSON.stringify(A.liveScene('led'))===other,'Framing changes only the selected output');
  const panel=M.create('Panel video','custom');panel.transition='cut';panel.layers=[{...M.layer('video','fixture-video'),role:'background',x:.1,y:.15,w:.5,h:.6,muted:true}];A.take(panel,'facebook');C.refresh();$('liveVideofill').click();
  check($('liveVideofill').textContent==='Fill frame'&&A.liveScene('facebook').layers[0].w===.5,'Video panels fill their own area without replacing the scene layout');
  const media=M.create('Media-mode video','custom');media.transition='cut';media.layers=[{...M.layer('video','fixture-video'),role:'background',mediaAudio:true,sermonMedia:true,muted:true,playing:false,loop:false}];A.take(media,'facebook');C.refresh();
  check(!!$('liveMediaPlay')&&!!$('liveMediaPause')&&!!$('liveMediaStop')&&!!$('liveMediaRestart'),'Media-mode videos retain their playback controls');
  $('liveMediaPause').click();const mediaVideo=A.video(A.liveScene('facebook').layers[0],'program:facebook');$('liveVideofill').click();check(mediaVideo.paused&&!A.liveScene('facebook').layers[0].loop,'Framing a Media-mode video preserves pause and loop choices');
  const legacy=document.createElement('video');legacy.muted=true;legacy.src=A.snapshot().media.find(value=>value.id==='fixture-video').url;await wait(()=>legacy.readyState>=2,'Legacy video loads');iowoSuite.clearScene('facebook');facebookImage=legacy;C.refresh();$('liveVideofill').click();await sleep(100);c.fillStyle='#000';c.fillRect(0,0,1280,720);IOWOFraming.draw(c,legacy);pixel=c.getImageData(15,360,1,1).data;check(pixel[1]>40&&legacy.iowoFit==='fill','Legacy background videos also support Fill screen');facebookImage=null;legacy.pause();
  A.take(scene,'facebook');change('outputMode','same');C.refresh();$('liveVideofill').click();V.chooseAsset('fixture-video');$('previewMediafill').click();
  for(const state of ['background','standby']){
   if(state==='standby'){selectTarget(0);C.refresh();}
   for(const width of [1024,1280,1536,1920]){
    await viewport(width,900);await sleep(100);C.refresh();const header=document.querySelector('.program-heading').getBoundingClientRect(),outputs=$('liveOutputControls').getBoundingClientRect(),tools=document.querySelector('.program-heading .program-tools').getBoundingClientRect(),bar=$('liveContext').getBoundingClientRect(),choice=$('liveContextSource').getBoundingClientRect(),controls=$('liveContextControls').getBoundingClientRect();
    const compact=header.height<=38&&Math.abs(outputs.top-tools.top)<5&&Math.abs(choice.top-tools.top)<5&&outputs.left>=tools.right-1&&bar.left>=outputs.right-1&&controls.height<=25;
    if(!compact)throw Error('Toolbar geometry '+state+' '+width+': '+JSON.stringify({height:header.height,tools:tools.toJSON(),outputs:outputs.toJSON(),bar:bar.toJSON(),choice:choice.toJSON(),controls:controls.toJSON()}));check(compact,state+' controls stay on one compact line at '+width+'px');
   }
   await viewport(1536,820,1.25);await sleep(100);C.refresh();await rpc('videoTestCapture',{name:'compact-toolbar-'+state});
  }
  chrome.webview.postMessage({type:'videoFramingChecks',ok:true,checks});
 }catch(error){chrome.webview.postMessage({type:'videoFramingChecks',ok:false,checks,error:error.stack||String(error)});}
})();
