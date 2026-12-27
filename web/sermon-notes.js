'use strict';
(()=>{
 const $=id=>document.getElementById(id),S=iowoSermon,N=IOWONotesModel,M=IOWOSceneModel,A=iowoSuite.visualApi,V=iowoVisuals,P=iowoScripture,copy=M.clone;
 let doc=null,index=0,outline={theme:'',slides:[]},dirty=false,timer=null,stylePreviewTimer=null,revision=0,first=true,account=A.snapshot().settings._account||'';
 const live={facebook:null,led:null},suspended={facebook:null,led:null};
 const listPanel=$('sermonNotesPanel');
 listPanel.innerHTML='<div class="sermon-row"><button id="sermonNotesNew" class="primary">+ New notes</button><button id="sermonNotesDuplicate">Duplicate</button></div><input id="sermonNotesSearch" type="search" placeholder="Find sermon notes" aria-label="Find sermon notes"><div id="sermonNotesList"></div><button id="sermonNotesDelete" class="danger">Delete notes</button>';
 const workspace=document.createElement('section');workspace.id='sermonNotesWorkspace';workspace.hidden=true;workspace.setAttribute('aria-label','Notes slide composer');
 workspace.innerHTML='<section class="sermon-column notes-editor"><header><h2>WRITE NOTES</h2><span id="sermonNotesSaveState" role="status">Saved locally</span></header><label>Title <input id="sermonNotesTitle" maxlength="100" placeholder="Sermon notes"></label><div id="sermonNotesText" class="notes-rich-editor" contenteditable="true" spellcheck="true" role="textbox" aria-multiline="true" aria-label="Sermon notes text" data-placeholder="Paste from Word or ChatGPT, or type notes here.&#10;&#10;Press Enter twice for a new slide."></div><p class="notes-help">Blank line = new slide. Paste from Word or ChatGPT to keep formatting. Uses your Cameras, Scenes &amp; Backgrounds.</p><label class="notes-live-edit"><input id="sermonNotesLiveEdit" type="checkbox"> Update the on-air slide while typing</label><span id="sermonNotesTheme"></span></section><section class="sermon-column notes-slides"><header><h2>NOTES SLIDES</h2><button id="sermonNotesStyle">Text style…</button></header><div class="sermon-row"><button id="sermonNotesPrevious">← Previous</button><button id="sermonNotesShow" class="primary">Show live</button><button id="sermonNotesNext">Next →</button><button id="sermonNotesClear">Clear</button></div><div id="sermonNotesSlides"></div><span id="sermonNotesSlideState" role="status">Type or paste notes to create slides.</span></section>';
 $('sermonWorkspace').querySelector('.sermon-columns').appendChild(workspace);
 const editor=$('sermonNotesText');
 Object.defineProperty(editor,'value',{
  get:()=>doc?.text||'',
  set:val=>{
   const parsed=N.parse(val);
   editor.innerHTML=N.toEditorHtml(parsed);
   if(doc){doc.text=N.toPlainText(parsed);doc.rich=copy(parsed.slides);}
  }
 });
 editor.setSelectionRange=()=>{};

 const styleDialog=S.dialog('sermonNotesStyleDialog','Notes text style','<div class="notes-style-layout"><div class="notes-style-fields"><label>Font <select id="notesFont"></select></label><label>Alignment <select id="notesAlign"><option value="left">Left</option><option value="center">Center</option><option value="right">Right</option></select></label><div class="notes-style-roles"><span>Recognized text</span><span>Size</span><span>Color</span><span>Bold</span><label for="notesTitleSize">Theme / title</label><input id="notesTitleSize" type="number" min="16" max="160"><input id="notesTitleColor" type="color" aria-label="Theme color"><input id="notesTitleBold" type="checkbox" aria-label="Bold theme"><label for="notesPointSize">Main point</label><input id="notesPointSize" type="number" min="16" max="160"><input id="notesPointColor" type="color" aria-label="Main point color"><input id="notesPointBold" type="checkbox" aria-label="Bold main points"><label for="notesSubSize">Subpoint</label><input id="notesSubSize" type="number" min="16" max="160"><input id="notesSubColor" type="color" aria-label="Subpoint color"><input id="notesSubBold" type="checkbox" aria-label="Bold subpoints"><label for="notesBodySize">Body text</label><input id="notesBodySize" type="number" min="16" max="160"><input id="notesColor" type="color" aria-label="Body text color"><input id="notesBodyBold" type="checkbox" aria-label="Bold body text"></div><label>Backdrop dim % <input id="notesBgDim" type="number" min="0" max="95" step="5"></label><label>Text outline <span class="notes-inline-pair"><input id="notesOutline" type="number" min="0" max="16" step="1"><input id="notesOutlineColor" type="color" aria-label="Text outline color"></span></label><label>Text shadow <input id="notesShadow" type="number" min="0" max="30" step="1"></label><label><input id="notesItalic" type="checkbox"> Italic text</label><label>Line spacing <input id="notesSpacing" type="number" min="1" max="1.8" step=".05"></label><label>Margin % <input id="notesMargin" type="number" min="3" max="16" step="1"></label></div><div class="notes-style-preview"><canvas id="sermonNotesStylePreview" width="640" height="360" aria-label="Notes style preview"></canvas><p>Notes appear over your active Camera, Scene, or Background — just like Song Lyrics. Changes apply live immediately.</p><button id="notesClearPasted">Clear pasted formatting</button><button id="notesStyleDefault">Use for new notes</button><button id="notesStyleReset">Reset text style</button></div></div>');
 IOWOFonts.populate($('notesFont'),false,N.defaults().font);
 const fields={notesFont:'font',notesAlign:'align',notesTitleSize:'titleSize',notesPointSize:'pointSize',notesSubSize:'subSize',notesBodySize:'bodySize',notesTitleColor:'titleColor',notesPointColor:'pointColor',notesSubColor:'subColor',notesColor:'color',notesBgDim:'bgDim',notesOutline:'outline',notesOutlineColor:'outlineColor',notesShadow:'shadow',notesItalic:'italic',notesTitleBold:'titleBold',notesPointBold:'pointBold',notesSubBold:'subBold',notesBodyBold:'bodyBold',notesSpacing:'spacing',notesMargin:'margin'};

 function records(){return S.db().notes||[];}
 function get(id){return doc?.id===id?doc:records().find(r=>r.id===id)?.value;}
 function outputName(value='facebook'){return $('outputMode').value==='same'?'facebook':value==='led'?'led':'facebook';}
 function selectedOutputs(value=P.target()){return $('outputMode').value==='same'?['facebook']:value==='both'?['facebook','led']:[value==='led'?'led':'facebook'];}
 function outlineFor(value){
  if(!value)return {theme:'',slides:[]};
  if(value===doc&&outline.slides.length)return outline;
  if(Array.isArray(value.rich)&&value.rich.length){
   const slides=N.cleanSlides(value.rich),theme=slides.flatMap(s=>s.blocks).find(b=>b.role==='theme')?.text||'';
   return {theme,slides};
  }
  return N.parse(value.text);
 }
 function snapshot(value,slideIndex){
  const parsed=outlineFor(value),slide=parsed.slides[slideIndex];
  return slide?N.cleanSnapshot({deckId:value.id,deckName:value.name,slideIndex,slide,style:value.style}):null;
 }
 function changed(){lastLedPaint=0;window.dispatchEvent(new Event('sermonnoteschange'));}

 function boxFor(scene){
  const id=scene?.presentationArea,layer=id?scene.layers?.find(l=>l.id===id&&l.visible!==false):null;
  return layer?{x:layer.x,y:layer.y,w:layer.w,h:layer.h,rotation:layer.rotation||0}:{x:0,y:0,w:1,h:1,rotation:0};
 }
 function hasVisualSource(output='facebook'){
  const name=outputName(output);
  if(A.liveScene(name))return true;
  return name==='led'?(!!ledImage||!!ledColor||!!(ledDeviceId&&sources.get(ledDeviceId)&&switcher.available(sources.get(ledDeviceId).device.slot))):(!!facebookImage||!!facebookColor||!!(switcher.active&&switcher.available(switcher.active)));
 }
 function paintOver(context,snap,scene,transparent=true){
  if(!snap)return false;
  const box=boxFor(scene),cw=context.canvas.width,ch=context.canvas.height;
  context.save();
  context.scale(cw/1280,ch/720);
  context.translate((box.x+box.w/2)*1280,(box.y+box.h/2)*720);
  context.rotate((box.rotation||0)*Math.PI/180);
  const w=box.w*1280,h=box.h*720;
  context.translate(-w/2,-h/2);
  context.beginPath();context.rect(0,0,w,h);context.clip();
  N.draw(context,snap,w,h,transparent);
  context.restore();
  return true;
 }
 function wantsDraft(){return document.body.dataset.workspace==='sermon'&&iowoSermonDesign.tab()==='notes'&&!!doc&&!!outline.slides[index];}
 function drawLive(context,output='facebook'){
  const name=outputName(output),snap=live[name];
  if(!snap)return false;
  return paintOver(context,snap,A.liveScene(name),hasVisualSource(name));
 }
 function drawPreview(context,scene,output='facebook'){
  const name=outputName(output),transparent=!!scene||hasVisualSource(name);
  if(wantsDraft()){const snap=snapshot(doc,index);if(snap)return paintOver(context,snap,scene??A.liveScene(name),transparent);}
  const snap=live[name];if(!snap)return false;
  return paintOver(context,snap,scene??A.liveScene(name),transparent);
 }

 async function show(slideIndex=index,value=doc,target=P.target(),stage=true){
  const data=value&&snapshot(value,slideIndex);if(!data)return false;
  flush();
  if(value===doc){index=slideIndex;}
  const outputs=selectedOutputs(target);
  P.clear(target);
  for(const output of outputs){live[output]=data;suspended[output]=null;}
  drawSlides();changed();
  return true;
 }
 async function clear(target=P.target()){
  for(const output of selectedOutputs(target)){live[output]=null;suspended[output]=null;}
  drawSlides();changed();
 }
 function clearAll(){live.facebook=live.led=suspended.facebook=suspended.led=null;drawSlides();changed();}
 function suspendForScripture(target=P.target()){
  let any=false;
  for(const output of selectedOutputs(target)){if(live[output]){suspended[output]=copy(live[output]);live[output]=null;any=true;}}
  if(any){drawSlides();changed();}
 }
 function restoreSuspended(target=P.target()){
  let restored=false;
  for(const output of selectedOutputs(target)){if(!live[output]&&suspended[output]){live[output]=copy(suspended[output]);suspended[output]=null;restored=true;}}
  if(restored){drawSlides();changed();}
  return restored;
 }

 function activeSlideIndexFromCaret(){
  const sel=window.getSelection();if(!sel||!sel.rangeCount||!editor.contains(sel.anchorNode))return null;
  let node=sel.anchorNode;while(node&&node.parentNode!==editor)node=node.parentNode;
  if(!node)return null;
  let slideIdx=0,sawLine=false;
  for(const child of editor.childNodes){
   const isBreak=child.nodeType===1&&(child.classList?.contains('notes-break')||!child.textContent.trim());
   if(child===node)return slideIdx;
   if(isBreak){if(sawLine){slideIdx++;sawLine=false;}}
   else if(child.textContent.trim())sawLine=true;
  }
  return slideIdx;
 }
 const blockTags=new Set(['DIV','P','H1','H2','H3','H4','H5','H6','LI','BLOCKQUOTE']);
 let knownLines=null;
 function wrapLooseEditorNodes(){
  const hasLoose=[...editor.childNodes].some(n=>n.nodeType===3?n.nodeValue.length>0:(n.nodeType===1&&!blockTags.has(n.tagName)&&n.tagName!=='BR'));
  if(!hasLoose)return;
  const sel=window.getSelection();
  const saved=sel&&sel.rangeCount&&editor.contains(sel.anchorNode)?{an:sel.anchorNode,ao:sel.anchorOffset,fn:sel.focusNode,fo:sel.focusOffset}:null;
  let node=editor.firstChild;
  while(node){
   if(node.nodeType===1&&blockTags.has(node.tagName)){node=node.nextSibling;continue;}
   if(node.nodeType===1&&node.tagName==='BR'){const next=node.nextSibling,div=document.createElement('div');div.className='notes-line notes-break';editor.insertBefore(div,node);div.appendChild(node);node=next;continue;}
   const div=document.createElement('div');div.className='notes-line';editor.insertBefore(div,node);
   while(node&&!(node.nodeType===1&&(blockTags.has(node.tagName)||node.tagName==='BR'))){const next=node.nextSibling;div.appendChild(node);node=next;}
   if(node&&node.nodeType===1&&node.tagName==='BR'){const next=node.nextSibling;node.remove();node=next;}
  }
  if(saved&&editor.contains(saved.an)&&editor.contains(saved.fn)){try{sel.setBaseAndExtent(saved.an,saved.ao,saved.fn,saved.fo);}catch{}}
 }
 function activeLineFromCaret(){
  const sel=window.getSelection();if(!sel||!sel.rangeCount||!editor.contains(sel.anchorNode))return null;
  let node=sel.anchorNode;while(node&&node.parentNode!==editor)node=node.parentNode;
  return node&&node.nodeType===1?node:null;
 }
 function syncFromEditor(fromCaret=true){
  if(!doc)return;
  if(fromCaret){
   wrapLooseEditorNodes();
   const activeLine=activeLineFromCaret();
   if(activeLine)delete activeLine.dataset.pasted;
  }
  if(knownLines){
   for(const child of editor.children){if(!knownLines.has(child))delete child.dataset.pasted;}
   knownLines=null;
  }
  const parsed=N.parseElement(editor);
  for(const child of editor.children){
   if(!blockTags.has(child.tagName))continue;
   const info=parsed.lineRoles?.get(child);
   child.classList.add('notes-line');
   if(info){
    child.classList.remove('notes-break');
    if(child.dataset.role!==info.role)child.dataset.role=info.role;
    if(info.kind)child.dataset.kind=info.kind;else delete child.dataset.kind;
   }else{
    child.classList.add('notes-break');
    delete child.dataset.role;delete child.dataset.kind;delete child.dataset.pasted;
   }
  }
  outline={theme:parsed.theme,slides:parsed.slides};
  doc.text=parsed.plainText;doc.rich=copy(parsed.slides);
  if(fromCaret){const caretSlide=activeSlideIndexFromCaret();if(caretSlide!==null)index=caretSlide;}
  index=Math.max(0,Math.min(index,Math.max(0,outline.slides.length-1)));
  $('sermonNotesTheme').textContent=outline.theme?'Theme: '+outline.theme:'';
  if(doc.autoName){doc.name=(outline.theme||'Sermon notes').slice(0,100);$('sermonNotesTitle').value=doc.name;}
  drawSlides();
  if($('sermonNotesLiveEdit').checked)patchLive(true);
  touch();drawList();changed();
 }

 function drawSlides(){
  const box=$('sermonNotesSlides');box.replaceChildren();
  const activeSnaps=['facebook','led'].map(o=>live[o]).filter(Boolean);
  for(const slide of outline.slides){
   const b=S.node('button','',{class:'notes-slide-card','aria-pressed':String(slide.index===index),'data-slide':slide.index}),canvas=document.createElement('canvas');
   canvas.width=320;canvas.height=180;N.draw(canvas.getContext('2d'),snapshot(doc,slide.index),320,180,false);
   const labels=S.node('span'),first=slide.blocks[0];
   labels.append(S.node('strong',(slide.index+1)+'. '+first.prefix+first.text),S.node('small',slide.blocks.map(bl=>({theme:'Theme',main:'Main point',sub:'Subpoint',body:'Text'})[bl.role]).filter((v,i,a)=>a.indexOf(v)===i).join(' · ')));
   b.append(canvas,labels);
   b.classList.toggle('notes-on-air',activeSnaps.some(s=>s.deckId===doc?.id&&s.slideIndex===slide.index));
   b.onclick=()=>show(slide.index);
   box.appendChild(b);
  }
  const ready=!!doc&&!!outline.slides.length;
  $('sermonNotesShow').disabled=!ready;$('sermonNotesPrevious').disabled=!ready||index<=0;$('sermonNotesNext').disabled=!ready||index>=outline.slides.length-1;$('sermonNotesStyle').disabled=!doc;$('sermonNotesClear').disabled=!activeSnaps.length;
  let state=ready?'Slide '+(index+1)+' / '+outline.slides.length+' · Click a thumbnail to show live.':'Type or paste notes to create slides.';
  if(ready&&N.layout($('sermonNotesStylePreview').getContext('2d'),snapshot(doc,index),1280,720).small)state+=' Crowded slide: add a blank line for larger text.';
  $('sermonNotesSlideState').textContent=state;
 }
 function drawList(){
  const filter=$('sermonNotesSearch').value.toLowerCase(),box=$('sermonNotesList'),all=records().map(r=>({id:r.id,value:r.id===doc?.id?doc:r.value}));
  if(doc&&!all.some(r=>r.id===doc.id))all.unshift({id:doc.id,value:doc});
  box.replaceChildren();
  for(const r of all.filter(r=>((r.value.name||'')+' '+(r.value.text||'')).toLowerCase().includes(filter))){
   const b=S.node('button','',{'aria-pressed':String(r.id===doc?.id)});
   b.append(S.node('span',r.value.name||'Sermon notes'),S.node('small',outlineFor(r.value).slides.length+' slides'));
   b.onclick=()=>select(r.id);box.appendChild(b);
  }
  $('sermonNotesDuplicate').disabled=$('sermonNotesDelete').disabled=!doc;
 }
 function fill(){
  for(const id of ['sermonNotesTitle','sermonNotesLiveEdit'])$(id).disabled=!doc;
  editor.contentEditable=doc?'true':'false';
  $('sermonNotesTitle').value=doc?.name||'';
  outline=doc?outlineFor(doc):{theme:'',slides:[]};
  index=Math.max(0,Math.min(index,Math.max(0,outline.slides.length-1)));
  editor.innerHTML=doc?N.toEditorHtml(outline):'';
  $('sermonNotesTheme').textContent=outline.theme?'Theme: '+outline.theme:'';
  $('sermonNotesSaveState').textContent=doc?'Saved locally':'New notes to begin';
  drawSlides();drawList();
 }
 function touch(){if(!doc)return;doc.revision=revision=Math.max(Date.now(),revision+1);dirty=true;$('sermonNotesSaveState').textContent='Saving…';clearTimeout(timer);timer=setTimeout(flush,400);}
 function flush(){clearTimeout(timer);timer=null;if(!doc||!dirty)return;dirty=false;S.save('notes',doc.id,copy(doc));S.save('settings','lastNotes',{id:doc.id,slide:index});}
 function select(id,slideIndex=0){
  flush();const value=get(id);if(!value)return false;
  doc={...copy(value),id,name:String(value.name||'Sermon notes'),text:String(value.text||''),rich:Array.isArray(value.rich)?N.cleanSlides(value.rich):null,style:N.cleanStyle(value.style)};
  const parsed=outlineFor(doc);
  if(!doc.rich&&doc.text){doc.rich=copy(parsed.slides);doc.text=N.toPlainText(parsed);}
  if(doc.autoName&&parsed.theme)doc.name=parsed.theme.slice(0,100);
  index=slideIndex;fill();S.save('settings','lastNotes',{id,slide:index});changed();return true;
 }
 function create(duplicate=false){
  flush();
  doc={id:crypto.randomUUID(),name:duplicate&&doc?doc.name+' copy':'Sermon notes',autoName:!duplicate,text:duplicate&&doc?doc.text:'',rich:duplicate&&doc?.rich?copy(doc.rich):null,style:N.cleanStyle(duplicate&&doc?doc.style:S.setting('notesDefaultStyle')),revision:Date.now()};
  index=0;touch();fill();flush();editor.focus();
 }
 function patchLive(text=false){
  if(!doc)return;
  for(const output of ['facebook','led']){
   const active=live[output];if(!active||active.deckId!==doc.id)continue;
   if(text){if(active.slideIndex!==index)continue;const updated=snapshot(doc,index);if(updated)live[output]=updated;}
   else active.style=copy(doc.style);
  }
  changed();
 }
 function applyStylePatch(patch){
  if(!doc)return;
  doc.style=N.cleanStyle({...doc.style,...patch});
  patchLive(false);touch();drawSlides();if(styleDialog.open)drawStyle();
 }
 function fillStyle(){const s=doc?.style||N.defaults();IOWOFonts.populate($('notesFont'),false,s.font);for(const [id,key] of Object.entries(fields)){if($(id).type==='checkbox')$(id).checked=s[key];else $(id).value=s[key];}drawStyle();}
 function drawStyle(){
  const canvas=$('sermonNotesStylePreview'),ctx=canvas.getContext('2d'),out=outputName(P.target());
  if(hasVisualSource(out)){ctx.save();ctx.scale(.5,.5);A.background(ctx,out,'lyrics-settings');ctx.restore();}
  else{ctx.fillStyle='#000000';ctx.fillRect(0,0,640,360);}
  const sampleValue=doc&&outline.slides[index]?doc:{id:'preview',name:'Sample',text:'Theme: Sermon theme\n1. Main point\n  - A supporting point',style:doc?.style||N.defaults()};
  const sampleIndex=doc&&outline.slides[index]?index:0,snap=snapshot(sampleValue,sampleIndex);
  if(snap)N.draw(ctx,snap,640,360,hasVisualSource(out));
 }
 function openStyle(id=doc?.id,slideIndex=index){if(!id)return;if(id!==doc?.id&&!select(id,slideIndex))return;if(!doc)return;fillStyle();S.open(styleDialog);clearInterval(stylePreviewTimer);stylePreviewTimer=setInterval(()=>{if(styleDialog.open)drawStyle();},140);}

 // Safe rich paste from Microsoft Word, Google Docs, ChatGPT, or Markdown plain text.
 editor.addEventListener('paste',e=>{
  if(!doc)return;
  e.preventDefault();
  const html=e.clipboardData?.getData('text/html')||'',plain=e.clipboardData?.getData('text/plain')||'';
  const pasted=html?N.fromHtml(html):N.parse(plain);
  const cleanHtml=N.toEditorHtml(pasted);
  if(!cleanHtml)return;
  const sel=window.getSelection();
  if(!editor.textContent.trim()){editor.innerHTML=cleanHtml;}
  else if(sel&&sel.rangeCount&&editor.contains(sel.anchorNode)){
   const range=sel.getRangeAt(0);range.deleteContents();
   const frag=document.createRange().createContextualFragment(cleanHtml);
   const last=frag.lastChild;range.insertNode(frag);
   if(last){const r=document.createRange();r.setStartAfter(last);r.collapse(true);sel.removeAllRanges();sel.addRange(r);}
  }else{editor.insertAdjacentHTML('beforeend','<div class="notes-line notes-break"><br></div>'+cleanHtml);}
  syncFromEditor(false);
 });
 editor.addEventListener('keydown',e=>{if(e.key==='Enter')knownLines=new Set(editor.children);});
 editor.addEventListener('input',()=>syncFromEditor(true));
 editor.addEventListener('click',()=>{const s=activeSlideIndexFromCaret();if(s!==null&&s!==index&&s<outline.slides.length){index=s;drawSlides();changed();}});
 editor.addEventListener('keyup',()=>{const s=activeSlideIndexFromCaret();if(s!==null&&s!==index&&s<outline.slides.length){index=s;drawSlides();changed();}});

 for(const [id,key] of Object.entries(fields))$(id).oninput=()=>applyStylePatch({[key]:$(id).type==='checkbox'?$(id).checked:$(id).value});
 $('notesClearPasted').onclick=()=>{if(!doc)return;outline=N.stripFormatting(outline);doc.rich=copy(outline.slides);doc.text=N.toPlainText(outline);editor.innerHTML=N.toEditorHtml(outline);patchLive(true);touch();drawSlides();drawStyle();S.status('Cleared pasted formatting.');};
 $('notesStyleReset').onclick=()=>{if(doc){doc.style=N.defaults();patchLive(false);touch();fillStyle();drawSlides();}};
 $('notesStyleDefault').onclick=()=>{if(doc){S.save('settings','notesDefaultStyle',doc.style);S.status('Notes text style saved for new sermons.');}};
 $('sermonNotesTitle').oninput=()=>{if(doc){doc.name=$('sermonNotesTitle').value.trim()||'Sermon notes';doc.autoName=false;touch();drawList();}};
 $('sermonNotesNew').onclick=()=>create();$('sermonNotesDuplicate').onclick=()=>create(true);$('sermonNotesSearch').oninput=drawList;
 $('sermonNotesDelete').onclick=()=>{if(!doc||!confirm('Delete “'+doc.name+'” from saved notes? A live slide stays on air until cleared or replaced.'))return;clearTimeout(timer);dirty=false;const id=doc.id;doc=null;outline={theme:'',slides:[]};S.remove('notes',id);fill();};
 $('sermonNotesShow').onclick=()=>show();$('sermonNotesPrevious').onclick=()=>show(index-1);$('sermonNotesNext').onclick=()=>show(index+1);$('sermonNotesClear').onclick=()=>clear();$('sermonNotesStyle').onclick=()=>openStyle();
 workspace.addEventListener('focusout',flush);styleDialog.addEventListener('close',()=>{clearInterval(stylePreviewTimer);flush();});window.addEventListener('beforeunload',flush);
 let previousOutputMode=$('outputMode').value;
 $('outputMode').addEventListener('change',()=>{const mode=$('outputMode').value;if(previousOutputMode==='same'&&mode==='separate')live.led=live.facebook?copy(live.facebook):null;previousOutputMode=mode;changed();});
 window.addEventListener('scripturechange',()=>{for(const output of ['facebook','led'])if(P.liveState(output)&&live[output]){suspended[output]=copy(live[output]);live[output]=null;drawSlides();changed();}});
 window.addEventListener('sermoncontenttabchange',()=>{workspace.hidden=iowoSermonDesign.tab()!=='notes';if(!workspace.hidden){if(!doc&&S.db().loaded){const saved=S.setting('lastNotes'),item=records().find(r=>r.id===saved?.id)||records()[0];if(item)select(item.id,saved?.id===item.id?saved.slide||0:0);else create();}changed();S.status('Notes: blank line = new slide. Uses your active Camera, Scene, or Background.');}else flush();});
 window.addEventListener('sermonlibrarychange',()=>{if(first){first=false;const saved=S.setting('lastNotes'),item=records().find(r=>r.id===saved?.id);if(item)select(item.id,saved.slide||0);else if(iowoSermonDesign.tab()==='notes'){if(records()[0])select(records()[0].id);else create();}}const stored=doc&&records().find(r=>r.id===doc.id)?.value;if(stored&&Number(stored.revision)>=Number(doc.revision)&&!dirty)$('sermonNotesSaveState').textContent='Saved locally';drawList();});
 chrome.webview.addEventListener('message',event=>{if(event.data.type!=='suiteData')return;const next=A.snapshot().settings._account||'';if(next===account)return;account=next;clearTimeout(timer);dirty=false;doc=null;first=true;index=0;clearAll();fill();chrome.webview.postMessage({type:'sermonInit'});});

 function controlsSlides(){const t=iowoSermonDesign.tab();if(t==='notes')return true;if(t==='powerpoint')return false;return selectedOutputs().some(o=>!!live[o]||!!suspended[o]);}
 async function step(delta){if(iowoSermonDesign.tab()==='notes')return show(index+delta);let handled=false;for(const o of selectedOutputs()){const snap=live[o]||suspended[o],value=snap&&get(snap.deckId);if(value){handled=true;await show(snap.slideIndex+delta,value,o,false);}}return handled?true:show(index+delta);}
 window.iowoNotes={show,clear,clearAll,suspendForScripture,restoreSuspended,drawLive,drawPreview,wantsDraft,select,create,flush,openStyle,controlsSlides,step,move:delta=>show(index+delta),moveLive:(output,delta)=>{const name=outputName(output),snap=live[name],value=snap&&get(snap.deckId);return value?show(snap.slideIndex+delta,value,output,false):false;},state:()=>({id:doc?.id,index,slides:copy(outline.slides),theme:outline.theme,dirty,doc:doc?copy(doc):null}),live:output=>live[outputName(output)]||null,test:{snapshot,patchLive,syncFromEditor}};
 workspace.hidden=iowoSermonDesign.tab()!=='notes';fill();
})();
