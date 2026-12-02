(async()=>{
  let media;
  try{
    const devices=await navigator.mediaDevices.enumerateDevices();
    let camera=devices.find(d=>d.kind==='videoinput'&&d.label.includes('IOWO'));
    // Before permissions are granted labels may be empty. Request permission
    // through the host's test-only permission handler, then enumerate again.
    if(!camera){const permission=await navigator.mediaDevices.getUserMedia({audio:false,video:true});permission.getTracks().forEach(t=>t.stop());camera=(await navigator.mediaDevices.enumerateDevices()).find(d=>d.kind==='videoinput'&&d.label.includes('IOWO'));}
    if(!camera)throw Error('IOWO Virtual Camera was not enumerated.');
    media=await navigator.mediaDevices.getUserMedia({audio:false,video:{deviceId:{exact:camera.deviceId},width:{ideal:1280},height:{ideal:720},frameRate:{ideal:30}}});
    const video=document.getElementById('video');video.srcObject=media;await video.play();
    const delay=ms=>new Promise(resolve=>setTimeout(resolve,ms));
    const canvas=document.getElementById('canvas'),context=canvas.getContext('2d',{willReadFrequently:true});
    const sample=()=>{context.drawImage(video,0,0,1280,720);return Array.from(context.getImageData(640,360,1,1).data);};
    const waitColor=async channel=>{const start=performance.now();let pixel;
      do{await delay(50);pixel=sample();if(pixel[channel]>190&&pixel[channel===0?1:0]<60)return {pixel,delayMs:performance.now()-start};}while(performance.now()-start<6000);
      throw Error('Expected camera color did not arrive; latest pixel: '+pixel.join(','));
    };
    const first=await waitColor(0),red=first.pixel;chrome.webview.postMessage({type:'green'});const second=await waitColor(1),green=second.pixel;
    const steadyStart=performance.now();let steadyFrames=0;
    for(let i=0;i<30;i++){
      await new Promise(resolve=>video.requestVideoFrameCallback(resolve));
      const pixel=sample();if(pixel[1]<190||pixel[0]>60)throw Error('Steady capture flashed a different frame: '+pixel.join(','));
      steadyFrames++;
    }
    const measuredFps=steadyFrames*1000/(performance.now()-steadyStart);
    const settings=media.getVideoTracks()[0].getSettings();
    const ok=red[0]>190&&red[1]<60&&green[1]>190&&green[0]<60&&settings.width===1280&&settings.height===720;
    chrome.webview.postMessage({type:'cameraResult',ok,label:camera.label,settings,red,green,initialFrameDelayMs:first.delayMs,changeDelayMs:second.delayMs,steadyFrames,measuredFps});
  }catch(error){chrome.webview.postMessage({type:'cameraResult',ok:false,error:error.name+': '+error.message});}
  finally{media?.getTracks().forEach(t=>t.stop());}
})();
