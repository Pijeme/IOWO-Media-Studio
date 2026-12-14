(async()=>{
 const S=iowoSermon,A=iowoSuite.visualApi,M=IOWOSceneModel,$=id=>document.getElementById(id),wait=async test=>{for(let i=0;i<100;i++){if(test())return;await new Promise(r=>setTimeout(r,50));}throw Error('Video fixture did not become ready.');};
 S.remoteMediaSelect('sermon:video');$('sermonMediaLoop').checked=true;$('sermonMediaLoop').dispatchEvent(new Event('change'));
 const prepared=iowoVisuals.previewComposition(),layer=M.renderLayers(prepared).find(l=>l.kind==='video'),preview=A.video(layer,'preview');
 if(!(preview instanceof HTMLVideoElement))throw Error('An off-air clip must still support Preview playback.');
 await wait(()=>preview.readyState>=2);await A.prepareTake(prepared,'facebook');
 const liveLayer=M.renderLayers(A.liveScene('facebook')).find(l=>l.source==='sermon:video'),program=A.video(liveLayer,'program:facebook');
 const still=A.video(layer,'preview');if(!(still instanceof HTMLCanvasElement))throw Error('On-air Sermon Preview did not switch to a thumbnail.');
 if(preview.getAttribute('src')||!preview.paused)throw Error('The duplicate Preview video decoder was retained.');
 if(A.video(liveLayer,'program:facebook')!==program||!program.getAttribute('src'))throw Error('Replacing Preview disturbed the live player.');
 await wait(()=>!program.paused&&program.currentTime>0);const first=still.toDataURL();await new Promise(r=>setTimeout(r,350));
 if(A.video(layer,'preview')!==still||still.toDataURL()!==first)throw Error('The on-air thumbnail kept refreshing.');
 if(program.paused)throw Error('Live playback stopped with Preview.');
 const another={...M.layer('video','another-off-air-clip'),sermonMedia:true,mediaSnapshot:{...layer.mediaSnapshot,id:'another-off-air-clip'}};
 if(!(A.video(another,'preview') instanceof HTMLVideoElement))throw Error('Another off-air clip lost its Preview player.');
 window.sermonPreviewStillChecks={done:true,ok:true,liveContinues:true,previewDecoderReleased:true,staticThumbnail:true,offAirPreviewRetained:true};
})().catch(error=>{window.sermonPreviewStillChecks={done:true,ok:false,error:error.message};});
