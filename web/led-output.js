'use strict';
(()=>{
 const host=chrome.webview,canvas=document.getElementById('output'),context=canvas.getContext('2d',{alpha:false});let buffer=null;
 host.addEventListener('sharedbufferreceived',event=>{buffer=event.getBuffer();host.postMessage({type:'bufferReady'});});
 host.addEventListener('message',event=>{const frame=event.data;if(frame.type!=='frame'||!buffer)return;
  try{if(frame.width<1||frame.height<1||frame.width>3840||frame.height>2160||frame.width*frame.height*4>buffer.byteLength)throw Error('Invalid Second Screen dimensions.');
   if(canvas.width!==frame.width||canvas.height!==frame.height){canvas.width=frame.width;canvas.height=frame.height;}
   context.putImageData(new ImageData(new Uint8ClampedArray(buffer,0,frame.width*frame.height*4),frame.width,frame.height),0,0);
   requestAnimationFrame(()=>host.postMessage({type:'painted',sequence:frame.sequence}));
  }catch(error){host.postMessage({type:'painted',sequence:frame.sequence,error:error.message});}
 });
 document.addEventListener('keydown',event=>{if(event.key==='Escape')host.postMessage({type:'close'});});
 host.postMessage({type:'ready'});
})();
