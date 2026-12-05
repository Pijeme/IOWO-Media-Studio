'use strict';
// A GPU snapshot arrives without blocking the studio on full-resolution readback.
let surface=null,context=null;
self.onmessage=event=>{
 const {bitmap,generation}=event.data;
 try{
  const width=bitmap.width,height=bitmap.height;
  if(!surface||surface.width!==width||surface.height!==height){surface=new OffscreenCanvas(width,height);context=surface.getContext('2d',{alpha:false,willReadFrequently:true});}
  const started=performance.now();context.drawImage(bitmap,0,0);bitmap.close();
  const pixels=context.getImageData(0,0,width,height).data;
  self.postMessage({generation,width,height,pixels,readbackMs:performance.now()-started},[pixels.buffer]);
 }catch(error){bitmap.close();self.postMessage({generation,error:error.message});}
};
