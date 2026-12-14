(async()=>{
 const api=iowoSuite.visualApi,original=api.snapshot,refresh=iowoSuite.refreshRemoteState,base=original(),M=IOWOSceneModel;
 iowoSuite.refreshRemoteState=()=>{};
 const asset={id:'still-video',name:'Video still fixture',kind:'video',url:'https://studio.iowo.local/media/still-fixture.mp4',thumbnail:'https://studio.iowo.local/media/missing.jpg'};
 const scene=M.create('Video scene fixture','custom');scene.layers=[M.layer('video',asset.id)];
 api.snapshot=()=>({...base,media:[asset],scenes:[{id:'still-scene',value:scene}]});
 try{
  const before=document.querySelectorAll('video').length,decoders=api===iowoSuite.visualApi?iowoSuite.test.mediaInfo().length:0;
  const image=data=>new Promise((resolve,reject)=>{const img=new Image();img.onload=()=>resolve(img);img.onerror=reject;img.src=data;});
  iowoTest.toggleDemo(true);await new Promise(r=>setTimeout(r,100));
  for(const [kind,id] of [['media',asset.id],['scenes','still-scene'],['cameras','0'],['cameras','1']]){const frame=await image(await iowoRemoteVisuals.thumbnail(kind,id,'facebook'));if(frame.naturalWidth!==320||frame.naturalHeight!==180)throw Error(kind+' thumbnail was not decoded.');}
  const draft={kind:'scene',scene};iowoRemoteVisuals.preview('fixture',draft);
  let first='';for(let i=0;i<60&&!first;i++){await new Promise(r=>setTimeout(r,25));first=iowoRemoteVisuals.preview('fixture',draft);}
  if(!first)throw Error('Preview still never completed.');await new Promise(r=>setTimeout(r,1600));
  if(iowoRemoteVisuals.preview('fixture',draft)!==first)throw Error('Preview frame changed without a new source selection.');
  if(document.querySelectorAll('video').length!==before||iowoSuite.test.mediaInfo().length!==decoders)throw Error('Thumbnail/Preview opened a video decoder.');
  window.visualStillChecks={ok:true,media:true,scene:true,camera:true,frozenPreview:true,noExtraPlayers:true};
 }finally{iowoTest.toggleDemo(false);api.snapshot=original;iowoSuite.refreshRemoteState=refresh;}
})().catch(error=>{window.visualStillChecks={error:error.message};});
