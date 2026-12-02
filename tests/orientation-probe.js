(async()=>{
  const video=document.getElementById('localVideo'),original=video.srcObject;
  const sender=pc.getSenders().find(s=>s.track?.kind==='video'),originalTrack=sender.track;
  const picture=document.createElement('canvas');picture.width=180;picture.height=320;
  const paint=()=>{const c=picture.getContext('2d');c.fillStyle='#ff0000';c.fillRect(0,0,picture.width,picture.height);c.fillStyle='#00ff00';if(picture.width>picture.height)c.fillRect(picture.width/2,0,picture.width/2,picture.height);else c.fillRect(0,0,picture.width,picture.height/2);c.fillStyle='#fff';for(const x of [0,.92])for(const y of [0,.92])c.fillRect(picture.width*x,picture.height*y,picture.width*.08,picture.height*.08);};
  paint();const generated=picture.captureStream(15),timer=setInterval(paint,60);
  window.iowoOrientationProbe={ready:false,landscape(){picture.width=320;picture.height=180;paint();},async restore(){clearInterval(timer);await sender.replaceTrack(originalTrack);video.srcObject=original;await video.play();generated.getTracks().forEach(t=>t.stop());}};
  video.srcObject=generated;await video.play();await sender.replaceTrack(generated.getVideoTracks()[0]);window.iowoOrientationProbe.ready=true;
})();
