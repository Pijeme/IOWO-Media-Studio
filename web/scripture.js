'use strict';
// Dynamic Scripture shares the existing visual canvases. Drafts never mutate Program.
(()=>{
 const $=id=>document.getElementById(id),host=chrome.webview,visual=iowoSuite.visualApi,copy=x=>JSON.parse(JSON.stringify(x));
 const base={font:'Arial',size:58,color:'#ffffff',bold:true,italic:false,underline:false,autoFit:false,minSize:24,layout:'lower2',align:'center',spacing:1.22,outline:5,outlineColor:'#000000',shadow:6,shadowColor:'#000000',background:'#000000',backgroundOpacity:0,opacity:1,padding:5.5,letterSpacing:0,referenceColor:'#ffffff',translationColor:'#ffffff',numberColor:'#ffffff',referenceFont:'inherit',translationFont:'inherit',numberFont:'inherit',referenceScale:.5,referenceArt:'none',referenceAlign:'auto',referenceArtOpacity:1,referenceArtScale:1,translationScale:.5,numberScale:.35,showReference:true,showTranslation:true,showNumbers:false,area:'auto',x:.5,y:.5};
 const measure=document.createElement('canvas').getContext('2d'),cache=new Map();
 let draft=null,draftCursor=0,takeVersion=0,styleRevision=0,account,styles={facebook:{...base},led:{...base}},live={facebook:null,led:null};
 const FADE_MS=220,transitions={facebook:null,led:null};
 function snapLive(value){return value?.session?{passage:copy(value.session.passage),cursor:value.session.cursor,style:copy(value.style)}:null;}
 function startTransition(output,fromSnap){if(!fromSnap)return;transitions[output]={from:fromSnap,start:performance.now(),duration:FADE_MS};}
 const bounded=(v,min,max,fallback)=>Number.isFinite(Number(v))?Math.max(min,Math.min(max,Number(v))):fallback;
 function clean(value={}){const s={...base,...value};s.font=IOWOFonts.clean(s.font,base.font);s.size=bounded(s.size,20,120,58);for(const key of ['referenceFont','translationFont','numberFont'])s[key]=IOWOFonts.clean(s[key],'inherit',true);for(const k of ['color','outlineColor','shadowColor','background','referenceColor','translationColor','numberColor'])s[k]=/^#[a-f0-9]{6}$/i.test(s[k])?s[k]:base[k];for(const k of ['bold','italic','underline','autoFit','showReference','showTranslation','showNumbers'])s[k]=!!s[k];s.layout=['lower1','lower2','upper1','upper2','full','custom'].includes(s.layout)?s.layout:base.layout;s.align=['left','center','right'].includes(s.align)?s.align:'center';s.minSize=bounded(s.minSize,20,120,24);s.spacing=bounded(s.spacing,1,1.8,1.22);s.outline=bounded(s.outline,0,12,5);s.shadow=bounded(s.shadow,0,20,6);s.x=bounded(s.x,.05,.95,.5);s.y=bounded(s.y,.05,.95,.5);for(const [k,min,max] of [['opacity',0,1],['backgroundOpacity',0,1],['padding',1,20],['referenceScale',.25,1],['translationScale',.25,1],['numberScale',.2,.8],['letterSpacing',0,8]])s[k]=bounded(s[k],min,max,base[k]);s.referenceArt=['none','ribbon','glass','brush','corners','plaque'].includes(s.referenceArt)?s.referenceArt:'none';s.referenceAlign=['auto','left','center','right'].includes(s.referenceAlign)?s.referenceAlign:'auto';s.referenceArtOpacity=bounded(s.referenceArtOpacity,0,1,1);s.referenceArtScale=bounded(s.referenceArtScale,1,1.5,1);s.area=typeof s.area==='string'?s.area:'whole';return s;}
 function target(){return $('outputMode').value==='same'?'both':$('outputTarget').value;}
 function outputs(value=target()){return value==='both'?['facebook','led']:[value==='led'?'led':'facebook'];}
 function key(p){return JSON.stringify([p.translation,p.book,p.chapter,p.start,p.end,p.text]);}
 function changed(){lastLedPaint=0;window.dispatchEvent(new Event('scripturechange'));}
 function stage(p){if(!p||typeof p.text!=='string'||!p.text.trim()){draft=null;draftCursor=0;}else{const previous=draft&&key(draft);draft=copy(p);if(previous!==key(draft))draftCursor=0;}changed();}
 function boxFor(scene,style){const layer=style.area==='auto'?scene?.layers?.find(l=>l.kind==='scripture'&&l.visible!==false):style.area==='whole'?null:scene?.layers?.find(l=>l.id===style.area&&l.visible!==false);return layer?{x:layer.x,y:layer.y,w:layer.w,h:layer.h,rotation:layer.rotation||0}:{x:0,y:0,w:1,h:1,rotation:0};}
 function font(style,size){return (style.italic?'italic ':'')+(style.bold?'bold ':'')+size+'px '+IOWOFonts.css(style.font,'Arial');}
 // Each line owns an exact character span in the original passage, including whitespace.
 function wrap(text,start,width){const result=[];let begin=start,end=start,line='',at=start;const push=stop=>{result.push({start:begin,end:stop,text:text.slice(begin,stop).trim()});begin=stop;line='';end=stop;};
  for(const token of text.slice(start).matchAll(/\r\n|[\r\n]|[^\S\r\n]+|[^\s]+/gu)){const value=token[0],from=start+token.index;at=from+value.length;if(/^[\r\n]/.test(value)){push(at);continue;}if(/^\s+$/.test(value)){line+=value;end=at;continue;}
   if(line.trim()&&measure.measureText(line+value).width>width)push(from);
   if(measure.measureText(value).width<=width){line+=value;end=at;continue;}
   for(const character of value){if(line&&measure.measureText(line+character).width>width)push(end);line+=character;end+=character.length;}
  }if(begin<text.length)push(text.length);return result;
 }
 // These are original transparent PNG artworks, not vector recreations. Only the
 // middle of each image stretches; the illustrated ends and book icon stay intact.
 const artDefinitions={ribbon:{left:.225,right:.105,insetL:.97,insetR:.72,top:.20,bottom:.81},glass:{left:.105,right:.105,insetL:.74,insetR:.74,top:.18,bottom:.80},brush:{left:.14,right:.14,insetL:.78,insetR:.78,top:.15,bottom:.85},corners:{left:.18,right:.18,insetL:.72,insetR:.72,top:.13,bottom:.84},plaque:{left:.24,right:.10,insetL:.96,insetR:.68,top:.20,bottom:.80}};
 const artImages=new Map();let artRevision=0;
 function referenceAlignment(s){return s.referenceAlign==='auto'?(s.referenceArt==='none'?s.align:'left'):s.referenceAlign;}
 // Fit the actual glyph bounds (alphabetic baseline), not just a nominal font size.
 // Artwork-specific safe vertical bands reflect the transparent margins and gold trim.
 function artGeometry(def,iw,ih,referenceSize,textWidth,available,artScale,metrics={}){
   if(!(iw>0&&ih>0&&referenceSize>0&&available>0))return null;
   const sl=Math.round(iw*def.left),sr=Math.round(iw*def.right),sw=iw-sl-sr;if(sw<1)return null;
   const ascent=Math.max(0,metrics.ascent??referenceSize*.8),descent=Math.max(0,metrics.descent??referenceSize*.2),stroke=Math.max(0,metrics.stroke??0),shadow=Math.max(0,metrics.shadow??0);
   const safeTop=def.top??.18,safeBottom=def.bottom??.82,safeHeight=safeBottom-safeTop;
   const vpad=referenceSize*.18+shadow*.5;
   const hpad=referenceSize*.24+stroke/2+shadow*.5;
   // 100% is the minimum automatic fit; the optional slider only adds breathing room.
   let h=Math.max(referenceSize*2.12,(ascent+descent+stroke+vpad*2)/safeHeight)*Math.max(1,Math.min(1.5,artScale||1));
   const k=h/ih;let dl=sl*k,dr=sr*k;
   let insetL=dl*def.insetL+hpad,insetR=dr*def.insetR+hpad;
   let w=Math.max(dl+dr+1,insetL+Math.max(0,textWidth)+insetR);
   const fit=Math.min(1,available/w);
   h*=fit;dl*=fit;dr*=fit;insetL*=fit;insetR*=fit;w*=fit;
   const baseline=h*(safeTop+safeBottom)/2+(ascent-descent)*fit/2;
   const gap=Math.max(referenceSize*.28,stroke+shadow*.5)*fit;
   return {sl,sr,sw,dl,dr,h,w,insetL,insetR,fit,baseline,row:h+gap};
 }
 function measureReference(p,s,size,referenceSize,scale,available){
   const segments=[];if(s.showReference)segments.push({text:p.reference,color:s.referenceColor,size:size*s.referenceScale,font:s.referenceFont==='inherit'?s.font:s.referenceFont});if(s.showTranslation)segments.push({text:(s.showReference?' · ':'')+p.translation,color:s.translationColor,size:size*s.translationScale,font:s.translationFont==='inherit'?s.font:s.translationFont});
   let total=0,ascent=0,descent=0;measure.textBaseline='alphabetic';if('letterSpacing' in measure)measure.letterSpacing=s.letterSpacing*scale+'px';
   for(const segment of segments){measure.font=font({...s,bold:true,font:segment.font},segment.size);const m=measure.measureText(segment.text);segment.width=m.width;total+=m.width;ascent=Math.max(ascent,Number.isFinite(m.actualBoundingBoxAscent)?m.actualBoundingBoxAscent:segment.size*.8);descent=Math.max(descent,Number.isFinite(m.actualBoundingBoxDescent)?m.actualBoundingBoxDescent:segment.size*.2);}
   // A main-verse outline can be too heavy on the much smaller reference lettering.
   const stroke=Math.min(s.outline*scale,referenceSize*.15),shadow=Math.min(s.shadow*scale,referenceSize*.12);
   const def=artDefinitions[s.referenceArt],img=artImages.get(s.referenceArt),g=def&&img?.complete&&img.naturalWidth?artGeometry(def,img.naturalWidth,img.naturalHeight,referenceSize,total,available,s.referenceArtScale,{ascent,descent,stroke,shadow}):null;
   return {segments,total,stroke,shadow,g,row:g?g.row:referenceSize*1.8};
 }
 function drawReferenceArt(context,style,reference,referenceSize,margin,width,top){
   const {segments,total,g,stroke,shadow}=reference,alignment=referenceAlignment(style),available=Math.max(1,width-margin*2),img=artImages.get(style.referenceArt);
   const fit=g?g.fit:Math.min(1,available/Math.max(1,total)),w=g?g.w:total*fit;
   const x=alignment==='left'?margin:alignment==='right'?width-margin-w:Math.max(margin,Math.min(width-margin-w,width*style.x-w/2));
   if(g&&style.referenceArtOpacity>0){context.save();context.globalAlpha*=style.referenceArtOpacity;context.shadowBlur=0;const middle=Math.max(0,g.w-g.dl-g.dr);context.drawImage(img,0,0,g.sl,img.naturalHeight,x,top,g.dl,g.h);if(middle>0)context.drawImage(img,g.sl,0,g.sw,img.naturalHeight,x+g.dl,top,middle,g.h);context.drawImage(img,img.naturalWidth-g.sr,0,g.sr,img.naturalHeight,x+g.w-g.dr,top,g.dr,g.h);context.restore();}
   const labelX=g?x+g.insetL:x,labelY=g?top+g.baseline:style.referenceArt==='none'?top:top+(referenceSize*1.8-referenceSize*fit)/2;
   context.save();context.translate(labelX,labelY);context.scale(fit,fit);context.textAlign='left';
   if(g){context.textBaseline='alphabetic';context.lineWidth=stroke;context.shadowBlur=shadow;}
   let offset=0;for(const segment of segments){context.font=font({...style,bold:true,font:segment.font},segment.size);context.fillStyle=segment.color;if(style.outline)context.strokeText(segment.text,offset,0);context.fillText(segment.text,offset,0);offset+=segment.width;}
   context.restore();
 }
 function preloadReferenceArt(){for(const name of Object.keys(artDefinitions)){const image=new Image();artImages.set(name,image);image.onload=image.onerror=()=>{artRevision++;cache.clear();changed();};image.src='assets/scripture/'+name+'.png';}}
 function referenceArtStatus(name){const img=artImages.get(name);return name==='none'?'Original reference (no artwork).':!img?.complete?'Loading reference artwork…':img.naturalWidth?'Artwork ready · width and height auto-fit the text.':'Artwork missing. Install web/assets/scripture/'+name+'.png; plain reference is used until then.';}
 function page(p,cursor,style,scene){
  const s=clean(style),box=boxFor(scene,s),signature=JSON.stringify([key(p),cursor,s,box,artRevision]);if(cache.has(signature))return cache.get(signature);
  const width=box.w*1280,height=box.h*720,scale=Math.max(.01,Math.min(box.w,box.h)),margin=width*s.padding/100,available=Math.max(8,width-margin*2);let size=s.size*scale,referenceSize,reference,referenceRow,lineHeight,lines,capacity;
  do{referenceSize=Math.max(s.showReference?size*s.referenceScale:0,s.showTranslation?size*s.translationScale:0);reference=referenceSize?measureReference(p,s,size,referenceSize,scale,available):null;referenceRow=reference?.row||0;lineHeight=size*s.spacing;measure.font=font(s,size);if('letterSpacing' in measure)measure.letterSpacing=s.letterSpacing*scale+'px';lines=wrap(p.text,cursor,available);capacity=s.layout.endsWith('1')?1:s.layout.endsWith('2')?2:Math.max(1,Math.floor((height-40*scale-referenceRow)/lineHeight));if(!s.autoFit||!['full','custom'].includes(s.layout)||lines.length<=capacity||size<=Math.min(s.size,s.minSize)*scale)break;size=Math.max(Math.min(s.size,s.minSize)*scale,size-2*scale);}while(true);
  const selected=lines.slice(0,capacity),end=selected.length?selected[selected.length-1].end:p.text.length,value={start:cursor,end,lines:selected,size,referenceSize,reference,referenceRow,lineHeight,margin,width,height,box,style:s};cache.set(signature,value);if(cache.size>240)cache.delete(cache.keys().next().value);return value;
 }
 function draw(context,p,cursor,style,scene,viewport=null){if(!p)return;const value=page(p,cursor,style,scene),{box,size,referenceSize,reference,referenceRow,lineHeight,width,height,margin}=value,s=value.style,lines=value.lines;if(!lines.length)return;const scale=Math.max(.01,Math.min(box.w,box.h)),blockHeight=referenceRow+lineHeight*lines.length;let top=s.layout.startsWith('upper')?height*.08:s.layout.startsWith('lower')?height*.92-blockHeight:s.layout==='custom'?height*s.y-blockHeight/2:(height-blockHeight)/2;top=Math.max(12*scale,Math.min(height-blockHeight-12*scale,top));const x=s.align==='left'?margin:s.align==='right'?width-margin:width*s.x;
  context.save();context.scale((viewport?.width||context.canvas.width)/1280,(viewport?.height||context.canvas.height)/720);context.translate((box.x+box.w/2)*1280,(box.y+box.h/2)*720);context.rotate(box.rotation*Math.PI/180);context.translate(-width/2,-height/2);context.beginPath();context.rect(0,0,width,height);context.clip();context.textAlign=s.align;context.textBaseline='top';context.lineJoin='round';context.globalAlpha*=s.opacity;context.fillStyle=s.color;context.strokeStyle=s.outlineColor;context.lineWidth=s.outline*scale;context.shadowColor=s.shadowColor;context.shadowBlur=s.shadow*scale;
  if('letterSpacing' in context)context.letterSpacing=s.letterSpacing*scale+'px';
  if(s.backgroundOpacity){context.save();context.globalAlpha*=s.backgroundOpacity;context.shadowBlur=0;context.fillStyle=s.background;context.fillRect(margin/2,top-8*scale,width-margin,blockHeight+16*scale);context.restore();}
  const paint=(text,y)=>{if(s.outline)context.strokeText(text,x,y,width-margin*2);context.fillText(text,x,y,width-margin*2);};if(reference){drawReferenceArt(context,s,reference,referenceSize,margin,width,top);context.fillStyle=s.color;}context.font=font(s,size);lines.forEach((line,index)=>{const y=top+referenceRow+index*lineHeight;paint(line.text,y);if(s.underline){const textWidth=Math.min(width-margin*2,context.measureText(line.text).width),left=s.align==='left'?x:s.align==='right'?x-textWidth:x-textWidth/2;context.save();context.strokeStyle=s.color;context.lineWidth=Math.max(1,size/25);context.beginPath();context.moveTo(left,y+size);context.lineTo(left+textWidth,y+size);context.stroke();context.restore();}if(s.showNumbers&&p.rows){let offset=0;for(const row of p.rows){if(line.start<=offset&&line.end>offset){context.save();context.textAlign='left';context.font=font({...s,font:s.numberFont==='inherit'?s.font:s.numberFont},size*s.numberScale);context.fillStyle=s.numberColor;context.fillText(String(row.start)+(row.end>row.start?'–'+row.end:''),2*scale,y);context.restore();}offset+=row.text.length+1;}}});context.restore();
 }
 function outputName(value){return $('outputMode').value==='same'?'facebook':value==='led'?'led':'facebook';}
 function sceneStyle(scene,style,output){if(!style)return style;const area=scene?.scriptureAreas?.[output];return area&&scene.layers?.some(l=>l.id===area&&l.visible!==false)?{...style,area}:style;}
 function routedLayer(scene,style){return scene?.layers?.some(l=>l.kind==='scripture'&&l.visible!==false&&(style.area==='auto'||style.area===l.id));}
 function drawLive(context,output='facebook'){
  const name=outputName(output),value=live[name],tr=transitions[name];
  if(!value&&!tr)return false;
  const scene=visual.liveScene(name);
  if(tr){
    const elapsed=performance.now()-tr.start;
    if(elapsed<tr.duration){
      const t=Math.max(0,Math.min(1,elapsed/tr.duration)),ease=1-Math.pow(1-t,3);
      const fromStyle=sceneStyle(scene,tr.from.style,name);
      if(tr.from.passage&&!routedLayer(scene,fromStyle)){
        context.save();context.globalAlpha*=1-ease;draw(context,tr.from.passage,tr.from.cursor,fromStyle,scene);context.restore();
      }
      if(value?.session){
        const toStyle=sceneStyle(scene,value.style,name);
        if(!routedLayer(scene,toStyle)){
          context.save();context.globalAlpha*=ease;draw(context,value.session.passage,value.session.cursor,toStyle,scene);context.restore();
        }
      }
      return true;
    }
    transitions[name]=null;
  }
  if(!value)return false;
  const style=sceneStyle(scene,value.style,name);
  if(value.session&&!routedLayer(scene,style))draw(context,value.session.passage,value.session.cursor,style,scene);
  return true;
 }
 function wantsDraft(){return document.body.dataset.workspace==='sermon'&&!!draft;}
 function drawPreview(context,scene,output='facebook'){const name=outputName(output),actualScene=scene??visual.liveScene(name);if(wantsDraft()){const style=sceneStyle(actualScene,styles[name],name);if(!routedLayer(actualScene,style))draw(context,draft,draftCursor,style,actualScene);return true;}const value=live[name];if(!value)return false;const style=sceneStyle(actualScene,value.style,name);if(value.session&&!routedLayer(actualScene,style))draw(context,value.session.passage,value.session.cursor,style,actualScene);return true;}
 function frozenTake(value=target()){if(!wantsDraft())return null;const version=++takeVersion,passage=copy(draft),cursor=draftCursor,chosen=outputs(value),captured=Object.fromEntries(chosen.map(o=>[o,copy(styles[o])]));return ()=>{if(version!==takeVersion)return false;const existing=Object.values(live).find(v=>v?.session&&key(v.session.passage)===key(passage))?.session,session=existing||{id:crypto.randomUUID(),passage,cursor,history:[]};if(existing){session.cursor=cursor;session.history=[];}for(const output of chosen){const prev=snapLive(live[output]);if(prev&&(key(prev.passage)!==key(passage)||prev.cursor!==cursor))startTransition(output,prev);live[output]={session,style:captured[output]};}changed();return true;};}
 function publish(value=target()){const commit=frozenTake(value);if(!commit)return false;const preparation=window.iowoSermon?.prepareScriptureBackground?.(value);return preparation?Promise.resolve(preparation).then(ok=>ok!==false&&commit()):commit();}
 function clear(value=target()){takeVersion++;draft=null;draftCursor=0;for(const output of outputs(value)){const prev=snapLive(live[output]);if(prev)startTransition(output,prev);live[output]={session:null};}changed();}
 function resumeSong(){takeVersion++;live={facebook:null,led:null};changed();}
 function activeSession(){const selected=outputs().map(o=>live[o]?.session).find(Boolean);return selected&&draft&&key(selected.passage)===key(draft)?selected:null;}
 function advanceEnd(p,cursor,session){const configurations=session?Object.entries(live).filter(([,v])=>v?.session===session).map(([o,v])=>[o,v.style,visual.liveScene(o)]):outputs().map(o=>[o,styles[o],iowoVisuals.previewComposition()||visual.liveScene(o)]);return Math.min(...configurations.filter(([o])=>$('outputMode').value!=='same'||o==='facebook').flatMap(([o,raw,scene])=>{const s=sceneStyle(scene,raw,o),panels=s.area==='auto'?scene?.layers?.filter(l=>l.kind==='scripture'&&l.visible!==false&&l.opacity!==0):null;return panels?.length?panels.map(l=>page(p,cursor,{...s,area:l.id},scene).end):[page(p,cursor,s,scene).end];}));}
 function previousCursor(p,cursor,session){if(session?.history.length)return session.history[session.history.length-1];let at=0,previous=0;while(at<cursor){previous=at;const next=advanceEnd(p,at,session);if(next<=at||next>=cursor)return previous;at=next;}return previous;}
 function movePage(delta){if(!draft)return false;const session=activeSession(),cursor=session?session.cursor:draftCursor;if(delta>0){const end=advanceEnd(draft,cursor,session);if(end<=cursor||end>=draft.text.length)return false;if(session){for(const o of ['facebook','led'])if(live[o]?.session===session)startTransition(o,snapLive(live[o]));session.history.push(cursor);session.cursor=end;}draftCursor=end;}else{if(!cursor)return false;const previous=previousCursor(draft,cursor,session);if(session){for(const o of ['facebook','led'])if(live[o]?.session===session)startTransition(o,snapLive(live[o]));if(session.history.length)session.history.pop();session.cursor=previous;}draftCursor=previous;}changed();return true;}
 function state(){const session=activeSession(),cursor=session?session.cursor:draftCursor,end=draft?advanceEnd(draft,cursor,session):0;return {active:outputs().map(o=>live[o]?.session?.passage).find(Boolean)||null,draft:draft?copy(draft):null,cursor,end,live:!!session,previousPage:!!cursor,nextPage:!!draft&&end<draft.text.length&&end>cursor,outputs:outputs().filter(o=>!!live[o]?.session),canClear:outputs().some(o=>!!live[o]?.session)};}
 function liveState(value='facebook'){const session=live[outputName(value)]?.session;if(!session)return null;const end=advanceEnd(session.passage,session.cursor,session);return {id:session.id,passage:copy(session.passage),cursor:session.cursor,end,previousPage:session.cursor>0,nextPage:end>session.cursor&&end<session.passage.text.length};}
 function moveLivePage(delta,value=target()){let moved=false;for(const session of new Set(outputs(value).map(o=>live[o]?.session).filter(Boolean))){const cursor=session.cursor,next=delta>0?advanceEnd(session.passage,cursor,session):previousCursor(session.passage,cursor,session);if(next===cursor||delta>0&&next>=session.passage.text.length)continue;for(const o of ['facebook','led'])if(live[o]?.session===session)startTransition(o,snapLive(live[o]));if(delta>0)session.history.push(cursor);else if(session.history.length)session.history.pop();session.cursor=next;if(draft&&key(draft)===key(session.passage))draftCursor=next;moved=true;}if(moved)changed();return moved;}
 function patchStyle(patch,value=target()){for(const output of outputs(value)){styles[output]=clean({...styles[output],...patch});if(live[output]?.session)live[output].style=copy(styles[output]);}styleRevision=Math.max(Date.now(),styleRevision+1);host.postMessage({type:'suiteSave',table:'settings',id:'scriptureStyles',value:{revision:styleRevision,...copy(styles)}});cache.clear();changed();}
 function loadSettings(){const settings=visual.snapshot().settings,value=settings.scriptureStyles;if(account!==settings._account||Number(value?.revision)>styleRevision){account=settings._account;styleRevision=Number(value?.revision)||0;styles={facebook:clean(value?.facebook),led:clean(value?.led)};cache.clear();changed();}}
 host.addEventListener('message',e=>{if(e.data.type==='suiteData')loadSettings();});window.addEventListener('workspacechange',changed);let previousMode=$('outputMode').value;$('outputMode').addEventListener('change',()=>{const mode=$('outputMode').value;if(previousMode==='same'&&mode==='separate')live.led=live.facebook?{...live.facebook,style:copy(styles.led)}:null;previousMode=mode;changed();});$('outputTarget').addEventListener('change',changed);
 const layerCache=new Map();let layerCacheBytes=0;
 function forgetLayer(id){const old=layerCache.get(id);if(old){layerCacheBytes-=old.bytes;layerCache.delete(id);}}
 IOWOSceneEngine.register('scripture',(context,layer,info)=>{
  const output=outputName(info.purpose==='program:led'?'led':info.purpose.startsWith('program:')?'facebook':target()==='led'?'led':'facebook'),program=info.purpose.startsWith('program:'),value=live[output],p=program?value?.session?.passage:draft||value?.session?.passage,cursor=program?value?.session?.cursor||0:draft?draftCursor:value?.session?.cursor||0,style=sceneStyle(program?visual.liveScene(output):iowoVisuals.previewComposition(),program?value?.style:styles[output],output);
  if(!p||!style||style.area!=='auto'&&style.area!==layer.id)return;
  const resolution=Math.min(3,Math.max(1,context.canvas.width/1280,context.canvas.height/720));if(info.width*resolution>3840||info.height*resolution>2160){draw(context,p,cursor,{...style,area:layer.id},{layers:[{...layer,x:0,y:0,rotation:0}]},{width:1280,height:720});return;}const signature=JSON.stringify([key(p),cursor,style,layer.w,layer.h,artRevision]),id=[layer.id,output,program?'program':'draft',resolution].join('|');let cached=layerCache.get(id);
  if(!cached||cached.signature!==signature){forgetLayer(id);const canvas=document.createElement('canvas');canvas.width=Math.max(1,Math.round(info.width*resolution));canvas.height=Math.max(1,Math.round(info.height*resolution));draw(canvas.getContext('2d'),p,cursor,{...style,area:layer.id},{layers:[{...layer,x:0,y:0,rotation:0}]},{width:1280*resolution,height:720*resolution});cached={canvas,signature,bytes:canvas.width*canvas.height*4};layerCache.set(id,cached);layerCacheBytes+=cached.bytes;while(layerCache.size>64||layerCacheBytes>96*1024*1024)forgetLayer(layerCache.keys().next().value);}else{layerCache.delete(id);layerCache.set(id,cached);}
  context.drawImage(cached.canvas,0,0,cached.canvas.width,cached.canvas.height,0,0,info.width,info.height);
 });
 window.iowoScripture={defaults:()=>copy(base),stage,publish,frozenTake,clear,resumeSong,drawLive,drawPreview,wantsDraft,movePage,liveState,moveLivePage,state,target,getStyle:output=>{const name=outputName(output);return copy(sceneStyle(visual.liveScene(name),styles[name],name));},patchStyle,chooseArea:area=>{for(const o of outputs()){const scene=visual.liveScene(outputName(o));if(scene?.scriptureAreas)scene.scriptureAreas[outputName(o)]=null;}patchStyle({area});},drawSettings:(context,scene,output)=>{if(draft)draw(context,draft,draftCursor,sceneStyle(scene,styles[outputName(output)],outputName(output)),scene);},referenceArtStatus,test:{page,wrap,live:()=>live,clean,artGeometry,referenceAlignment,artDefinitions,measureReference}};loadSettings();preloadReferenceArt();
})();
