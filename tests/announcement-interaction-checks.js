'use strict';
window.runAnnouncementInteractionChecks=async()=>{
 const O=iowoLiveOverlays,$=id=>document.getElementById(id),canvas=$('announcementWritePreview'),checks=[],original=O.test.draft(),saved=[],created=[],
  check=(ok,label)=>{if(!ok)throw Error(label);checks.push(label);},sleep=ms=>new Promise(resolve=>setTimeout(resolve,ms)),
  field=key=>document.querySelector('[data-overlay="'+key+'"]'),
  input=(key,value)=>{field(key).value=value;field(key).dispatchEvent(new Event('input'));},
  geometry=value=>({x:value.x,y:value.y,w:value.w,h:value.h,fontSize:value.fontSize}),
  near=(a,b)=>Math.abs(a-b)<.006,
  point=(x,y)=>{const r=canvas.getBoundingClientRect(),scale=Math.min(canvas.clientWidth/canvas.width,canvas.clientHeight/canvas.height),w=canvas.width*scale,h=canvas.height*scale;return {x:r.left+canvas.clientLeft+(canvas.clientWidth-w)/2+x*w,y:r.top+canvas.clientTop+(canvas.clientHeight-h)/2+y*h};},
  sendPointer=steps=>new Promise((resolve,reject)=>{
   const requestId=crypto.randomUUID(),timer=setTimeout(()=>{chrome.webview.removeEventListener('message',listener);reject(Error('Pointer driver timed out'));},5000);
   function listener(event){if(event.data.type!=='announcementPointerResult'||event.data.requestId!==requestId)return;clearTimeout(timer);chrome.webview.removeEventListener('message',listener);if(event.data.error)reject(Error(event.data.error));else resolve();}
   chrome.webview.addEventListener('message',listener);chrome.webview.postMessage({type:'announcementPointer',requestId,steps});
  }),
  start=async(x,y)=>{const p=point(x,y);await sendPointer([{type:'mouseMoved',...p},{type:'mousePressed',...p,button:'left',buttons:1,clickCount:1}]);},
  move=async(x,y)=>sendPointer([{type:'mouseMoved',...point(x,y),button:'left',buttons:1}]),
  end=async(x,y)=>sendPointer([{type:'mouseReleased',...point(x,y),button:'left',buttons:0,clickCount:1}]),
  drag=async(x,y,dx,dy)=>{await start(x,y);await move(x+dx,y+dy);await end(x+dx,y+dy);};
 try{
  for(const kind of ['lower-third','text','image']){
   document.querySelector('[data-announcement-kind="'+kind+'"]').click();saved.push(O.test.draft());
   const config={...O.test.draft(),id:'monitor-'+kind,kind,text:kind==='image'?'':'Interactive '+kind,subtitle:'',source:kind==='image'?'fixture-image':'',target:'both',x:.18,y:.2,w:.4,h:kind==='image'?.4:.18,fontSize:36,backgroundOpacity:1,animation:'none',duration:0};
   O.test.set(config);O.open();created.push(config.id);await sleep(140);
   check(['x','y','w','h','position'].every(key=>field(key).closest('label').hidden)&&$('positionLiveOverlay').hidden&&document.querySelector('.announcement-layout-details').hidden,kind+' uses monitor editing instead of numeric placement controls');
   check($('announcementPreviewMode').textContent.includes('PREVIEW')&&O.active().every(value=>value.id!==config.id),kind+' off-air preview never publishes itself');
   await drag(.38,.29,.08,.06);let changed=O.test.draft();
   check(near(changed.x,.26)&&changed.y>config.y+.04&&O.active().every(value=>value.id!==config.id),kind+' preview moves with real pointer events without going live');
   $('showLiveOverlay').click();await sleep(100);const before=O.test.draft(),elapsed=O.test.elapsed(config.id);
   await drag(before.x+before.w/2,before.y+before.h/2,.04,.03);changed=O.test.draft();let live=O.active().find(value=>value.id===config.id);
   check(near(live.x,before.x+.04)&&near(live.y,before.y+.03)&&O.test.elapsed(config.id)>=elapsed,kind+' live drag updates the overlay without restarting it');
   const sizeBefore=geometry(changed);await drag(changed.x+changed.w,changed.y+changed.h,.07,.055);changed=O.test.draft();live=O.active().find(value=>value.id===config.id);
   check(changed.w>sizeBefore.w&&changed.h>sizeBefore.h&&near(live.w,changed.w)&&near(live.h,changed.h),kind+' corner handle resizes the live overlay');
   if(kind==='image')check(near(changed.w/changed.h,sizeBefore.w/sizeBefore.h),'Image resize preserves its visible proportions');
   else check(changed.fontSize>sizeBefore.fontSize,'Resizing '+kind+' also scales its text');
   $('pauseLiveOverlay').click();const frozen=O.test.elapsed(config.id),pausedBefore=O.test.draft();await drag(pausedBefore.x+pausedBefore.w/2,pausedBefore.y+pausedBefore.h/2,-.03,-.02);
   check(near(O.test.elapsed(config.id),frozen)&&$('pauseLiveOverlay').textContent==='Resume',kind+' remains paused while its live layout changes');
   const cancelBefore=geometry(O.test.draft()),center={x:cancelBefore.x+cancelBefore.w/2,y:cancelBefore.y+cancelBefore.h/2};await start(center.x,center.y);await move(center.x+.04,center.y+.04);
   await sendPointer([{type:'keyDown',key:'Escape',code:'Escape',windowsVirtualKeyCode:27},{type:'keyUp',key:'Escape',code:'Escape',windowsVirtualKeyCode:27}]);await end(center.x+.04,center.y+.04);
   check(JSON.stringify(geometry(O.test.draft()))===JSON.stringify(cancelBefore)&&$('liveOverlayDialog').open,kind+' Escape cancels the drag without closing Announcements');
   const clamped=O.test.draft();await drag(clamped.x+clamped.w/2,clamped.y+clamped.h/2,2,2);changed=O.test.draft();
   check(changed.x>=0&&changed.y>=0&&changed.x+changed.w<=1.00001&&changed.y+changed.h<=1.00001,kind+' pointer capture keeps an outside drag within the output');
   const published=document.createElement('canvas');published.width=1280;published.height=720;const publishedContext=published.getContext('2d');O.draw(publishedContext,'facebook');const pixel=publishedContext.getImageData(Math.min(1279,Math.round(changed.x*1280)),Math.min(719,Math.round(changed.y*720)),1,1).data;
   check(!(pixel[0]===99&&pixel[1]===229&&pixel[2]===195),kind+' editor handles are absent from the broadcast overlay');
   O.test.flush();const remembered=JSON.parse(localStorage.getItem('iowo-announcement-drafts-v1:announcement-test')).drafts.find(value=>value.id===config.id);check(near(remembered.x,changed.x)&&near(remembered.w,changed.w),kind+' dragged layout is remembered');
   $('hideLiveOverlay').click();await sleep(120);check($('announcementPreviewMode').textContent.includes('PREVIEW')&&!O.active().some(value=>value.id===config.id),kind+' stops broadcasting independently of its editing preview');
  }
  const first={...saved[0],id:'monitor-pick-first',text:'First layer',subtitle:'',kind:'lower-third',target:'both',x:.1,y:.1,w:.25,h:.15,duration:0,animation:'none'},second={...saved[1],id:'monitor-pick-second',text:'Second layer',subtitle:'',kind:'text',target:'both',x:.6,y:.55,w:.25,h:.2,duration:0,animation:'none'};
  for(const value of [first,second]){O.test.set(value);O.test.publish();created.push(value.id);}O.open(first);await sleep(120);await drag(.725,.65,.03,.02);
  const picked=O.active().find(value=>value.id===second.id);if(O.test.draft().id!==second.id||!near(picked.x,.63))throw Error('Visible layer selection: '+JSON.stringify({draft:O.test.draft().id,picked:geometry(picked)}));check(true,'Clicking another visible announcement selects it for dragging');
  check(near(O.active().find(value=>value.id===first.id).x,.1),'Dragging one selected announcement preserves the other layers');for(const value of [first,second])O.test.hide(value.id);
  // A preview edit must leave every other live overlay and the output composition unchanged.
  const remaining=O.active();check(remaining.length===1&&remaining[0].id===original.id,'Editing announcements leaves the running countdown untouched');
 }finally{
  for(const id of created)O.test.hide(id);for(const value of saved){O.test.set(value);O.test.flush();}O.test.set(original);O.open();O.test.flush();
 }
 return checks;
};
