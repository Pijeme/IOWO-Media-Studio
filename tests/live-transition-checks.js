'use strict';
// Real local video decode, cancellation and rapid transition continuity.
window.liveTransitionChecks={done:false};
(async()=>{
 try{
  const A=iowoSuite.visualApi,M=IOWOSceneModel;
  const assert=(ok,message)=>{if(!ok)throw Error(message);};
  const color=(name,value)=>{const s=M.create(name,'custom');s.transition='cut';s.layers=[{...M.layer('color'),color:value}];return s;};
  const previous=color('Keep this picture','#1a2b3c');A.take(previous,'facebook');
  const asset=A.snapshot().media.find(m=>m.name==='loop.webm');assert(asset,'Original video fixture missing.');
  const video=M.create('Prepared video','custom');video.transition='crossfade';video.layers=[M.layer('video',asset.id)];
  const pending=A.prepareTake(video,'facebook');
  assert(pending instanceof Promise&&A.liveScene('facebook').id===previous.id,'Unready video replaced Program.');
  A.prepareTake(previous,'facebook');
  assert(await pending===false&&A.liveScene('facebook').id===previous.id,'An older video request overrode a newer choice of the current scene.');
  assert(await A.prepareTake(video,'facebook')===true,'Ready video was not published.');
  const active=A.liveScene('facebook'),source=A.video(active.layers[0],'program:facebook');
  assert(source.readyState>=2,'Video published before decoded pixels were available.');
  assert(A.prepareTake(video,'facebook')===true&&A.liveScene('facebook')===active&&A.video(active.layers[0],'program:facebook')===source,'Repeated active shortcut restarted Program.');
  const first=color('Red','#ff0000'),second=color('Blue','#0000ff'),third=color('Green','#00ff00');second.transition=third.transition='crossfade';second.duration=third.duration=1000;
  A.take(first,'facebook');A.take(second,'facebook');
  await new Promise(r=>setTimeout(r,180));
  const before=document.createElement('canvas');before.width=1280;before.height=720;iowoSuite.drawScene(before.getContext('2d'),'facebook',performance.now());
  const p=before.getContext('2d').getImageData(10,10,1,1).data;
  A.take(third,'facebook');
  const after=document.createElement('canvas');after.width=1280;after.height=720;iowoSuite.drawScene(after.getContext('2d'),'facebook',performance.now());
  const q=after.getContext('2d').getImageData(10,10,1,1).data;
  assert(Math.abs(p[0]-q[0])<16&&Math.abs(p[2]-q[2])<16,'Rapid scene change jumped to the unfinished destination.');
  const blend=document.createElement('canvas');blend.width=1280;blend.height=720;const context=blend.getContext('2d');context.fillStyle='#00ff00';context.fillRect(0,0,1280,720);iowoLiveControls.blend(context,before,.5);
  const b=context.getImageData(10,10,1,1).data;assert(b[1]>110&&b[1]<145&&b[0]>20,'Crossfade did not blend the outgoing and incoming visuals.');
  document.getElementById('quickTransitionMode').value='cut';document.getElementById('quickTransitionMode').dispatchEvent(new Event('change'));iowoTest.toggleDemo(true);document.getElementById('cameraSourcesTab').click();document.getElementById('switch1').click();assert(!iowoTest.switcher.transitioning,'Cut still started a camera crossfade.');
  document.getElementById('quickTransitionMode').value='crossfade';document.getElementById('quickTransitionMode').dispatchEvent(new Event('change'));iowoTest.toggleDemo(false);
  window.liveTransitionChecks={done:true,ok:true};
 }catch(error){window.liveTransitionChecks={done:true,ok:false,error:error.message};}
})();
