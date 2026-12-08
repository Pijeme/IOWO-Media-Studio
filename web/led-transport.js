'use strict';
// One Second Screen snapshot in flight. TV readback/ack never gates Facebook publication.
(()=>{
 let worker=null,busy=false,generation=0,active=false,nativePending=false;
 const stats={submitted:0,acknowledged:0,skipped:0,readbackMs:0,copyMs:0,errors:0,mode:'worker'};
 function release(){busy=false;nativePending=false;}
 function write(frame){if(frame.generation!==generation||!active)return;if(frame.error){stats.errors++;release();return;}const started=performance.now();ledShared.set(frame.pixels);stats.copyMs=performance.now()-started;stats.readbackMs=frame.readbackMs||0;nativePending=true;host.postMessage({type:'ledFrame',width:frame.width,height:frame.height,generation});stats.submitted++;}
 function openWorker(){if(worker)return worker;const created=new Worker('led-readback-worker.js');worker=created;created.onmessage=e=>write(e.data);created.onerror=()=>{if(worker!==created)return;stats.errors++;created.terminate();worker=null;stats.mode='fallback';release();};return worker;}
 async function submit(surface){if(!active||!ledShared||busy){stats.skipped++;return false;}busy=true;const version=generation;
  try{if(stats.mode==='worker'&&typeof Worker!=='undefined'&&typeof OffscreenCanvas!=='undefined'&&typeof createImageBitmap==='function'){const bitmap=await createImageBitmap(surface);if(version!==generation||!active){bitmap.close();return false;}openWorker().postMessage({bitmap,generation:version},[bitmap]);}else{stats.mode='fallback';const started=performance.now(),pixels=surface.getContext('2d').getImageData(0,0,surface.width,surface.height).data;write({generation:version,width:surface.width,height:surface.height,pixels,readbackMs:performance.now()-started});}return true;}catch(error){if(version!==generation)return false;stats.errors++;stats.mode='fallback';release();return false;}
 }
 function configure(value){if(active===value)return;active=value;generation++;if(worker){worker.terminate();worker=null;}release();}
 host.addEventListener('message',e=>{const m=e.data;if(m.type==='ledFrameAck'&&m.generation===generation){stats.acknowledged++;release();}});
 window.iowoLedTransport={submit,configure,ready:()=>active&&!busy,snapshot:()=>({...stats,busy,nativePending,generation,active})};
 window.addEventListener('pagehide',()=>{active=false;if(worker)worker.terminate();});
})();
