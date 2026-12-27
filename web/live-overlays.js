'use strict';
(()=>{
 const L=iowoLiveStudio,M=IOWOSceneModel,A=iowoSuite.visualApi,V=iowoVisuals,$=id=>document.getElementById(id),{node,send}=L,clone=M.clone;
 let presets=[],draft=null,editing=false,drag=null,monitorDrag=null,persistTimer,account=null;const active=new Map(),drafts=new Map();
 const monitorEditable=kind=>['lower-third','text','image'].includes(kind);
 const kinds=[['ticker','Scrolling'],['lower-third','Lower Third'],['text','Static Text'],['countdown','Countdown'],['image','Image / Logo'],['video','Silent Video']];
 const countdownDesigns=[
  {id:'flip',name:'Classic Flip',color:'#eeeeea',label:'#f4f4f1',motion:'flip',digits:'flip-digits-clean.png'},
  {id:'gold',name:'Royal Gold',color:'#e6bf66',label:'#fff1c9',motion:'shine'},
  {id:'sapphire',name:'Neon Sapphire',color:'#66e7ff',label:'#bff5ff',motion:'slide',digits:'sapphire-digits-clean.png'},
  {id:'rose',name:'Rose Marble',color:'#b67b6a',label:'#57342f',motion:'bloom'},
  {id:'emerald',name:'Living Emerald',color:'#d7bd73',label:'#dcf6de',motion:'rise'}
 ];
 const defaults=(kind='ticker')=>({id:crypto.randomUUID(),name:'New announcement',kind,text:'',subtitle:'',target:'both',font:'Segoe UI',fontSize:36,color:'#ffffff',background:'#10263b',backgroundOpacity:.85,opacity:1,speed:90,direction:'left',x:0,y:.88,w:1,h:.1,seconds:300,countdownConfigured:false,countdownStyle:'plain',countdownBackground:true,countdownAnimation:'auto',artwork:'',duration:0,animation:'fade',source:'',logo:'',...kindLayout(kind)});
 function kindLayout(kind){return kind==='ticker'?{x:0,y:.88,w:1,h:.1}:kind==='lower-third'?{x:.05,y:.72,w:.65,h:.18}:kind==='countdown'?{x:0,y:0,w:1,h:1,fontSize:100}:['image','video'].includes(kind)?{x:.77,y:.05,w:.2,h:.2}:{x:.1,y:.35,w:.8,h:.3};}
 function fullCountdown(value){return value.kind==='countdown'?{...value,x:0,y:0,w:1,h:1}:value;}
 draft=defaults();drafts.set(draft.kind,draft);
 const dialog=L.dialog('liveOverlayDialog','Announcements'),form=node('div','',{class:'audio-form'}),preview=node('canvas','',{id:'overlayLayoutCanvas',width:1280,height:720,'aria-label':'Overlay placement preview',class:'overlay-layout-canvas'});
 const quick=node('button','Announcements',{id:'globalAnnouncements',title:'Write and control announcements in any mode'});$('standby').after(quick);quick.onclick=()=>open();
 // Single global dialog; the existing overlay renderer, presets and output routing are retained.
 $('live-overlays').remove();
 const tabs=node('nav','',{class:'announcement-tabs','aria-label':'Announcement tabs'}),write=node('section','',{class:'announcement-page'}),settingsPage=node('section','',{class:'announcement-inline-settings','aria-label':'Selected announcement settings'}),settingsHeading=node('h3','Announcement settings'),layoutDetails=node('details','',{class:'announcement-layout-details'}),layoutSummary=node('summary','Placement preview'),savedPage=node('section','',{class:'announcement-page'}),controls=node('div','',{class:'audio-toolbar announcement-controls'}),writeFields=node('div','',{class:'audio-form'}),status=node('p','',{id:'announcementStatus',role:'status'});
 const announcementReminder='Announcement is still on screen. Open Announcements and press Stop to remove it.';
 const sections={write,saved:savedPage};
 function tab(name){for(const [key,panel] of Object.entries(sections))panel.hidden=key!==name;for(const b of tabs.children)b.setAttribute('aria-selected',String(b.dataset.announcementTab===name));}
 for(const [key,label] of [['write','Announcement'],['saved','Saved Announcements']]){const b=node('button',label,{type:'button'});b.dataset.announcementTab=key;b.onclick=()=>tab(key);tabs.appendChild(b);}
 const writeEditor=node('div','',{class:'announcement-editor-column'}),writePreview=node('div','',{class:'announcement-preview-column'}),writeLayout=node('div','',{class:'announcement-write-layout'}),writeCanvas=node('canvas','',{id:'announcementWritePreview',width:640,height:360,'aria-label':'Live output monitor',class:'announcement-write-canvas'}),previewLabel=node('span','Program monitor',{id:'announcementPreviewMode',class:'announcement-preview-mode'}),previewHeading=node('div','',{class:'announcement-preview-heading'}),previewTarget=node('p','',{id:'announcementPreviewTarget'}),monitorHelp=node('p','',{id:'announcementMonitorHelp',class:'announcement-preview-help'});
 previewHeading.append(node('strong','Live monitor'),previewLabel);writePreview.append(previewHeading,writeCanvas,controls,status,previewTarget,monitorHelp);writeEditor.append(writeFields,settingsPage);writeLayout.append(writeEditor,writePreview);write.appendChild(writeLayout);layoutDetails.append(layoutSummary,preview);settingsPage.append(settingsHeading,form,layoutDetails);savedPage.append(node('h3','Saved announcements'),node('div','',{id:'liveOverlayPresets'}),node('h3','On-screen announcements'),node('div','',{id:'activeLiveOverlays'}));
 const typeTabs=node('nav','',{class:'announcement-types','aria-label':'Announcement types'});
 for(const [kind,label] of kinds){const b=node('button','',{type:'button','data-announcement-kind':kind,'aria-pressed':'false'});b.append(node('span',label),node('small','',{class:'announcement-type-status'}));b.onclick=()=>{setKind(kind);tab('write');};typeTabs.appendChild(b);}
 dialog.append(tabs,typeTabs,write,savedPage);tab('write');
 const fields=new Map();
 function field(title,key,type='text',options=null,min=null,max=null){
  const label=node('label',''),caption=node('span',title),input=node(options?'select':key==='text'?'textarea':'input','',options?{}:{type});input.dataset.overlay=key;fields.set(key,{label,caption,input});
  if(options)input.append(...options.map(([value,text])=>new Option(text,value)));if(min!==null)input.min=min;if(max!==null)input.max=max;if(type==='number')input.step=key==='backgroundOpacity'||key==='opacity'?'.05':'1';label.append(caption,input);
  (['text','name','subtitle','source','artwork','countdownStyle','countdownBackground','countdownAnimation'].includes(key)?writeFields:form).appendChild(label);
  if(type==='checkbox')label.classList.add('announcement-check-field');
  input.oninput=()=>{if(key==='kind'){setKind(input.value);return;}draft[key]=type==='checkbox'?input.checked:type==='number'?number(input.value,min??0,max??86400):input.value;if(key==='countdownStyle')draft.countdownConfigured=true;if(key==='position')draft.y=input.value==='upper'?.03:input.value==='lower'?.88:draft.y;changed();};return input;
 }
 function number(value,min,max){const n=Number(value);return Number.isFinite(n)?Math.max(min,Math.min(max,n)):min;}
 field('Preset name','name');field('Overlay type','kind','text',[['ticker','Scrolling announcement'],['lower-third','Lower third / speaker'],['text','Static text / welcome'],['countdown','Countdown'],['image','Image / logo'],['video','Silent video overlay']]);field('Output target','target','text',[['both','Both outputs'],['facebook','Facebook'],['led','Second Screen']]);field('Text / main title','text');field('Subtitle / speaker title','subtitle');IOWOFonts.populate(field('Font','font','text',IOWOFonts.list().map(x=>[x,x])),false,'Segoe UI');field('Font size (720p)','fontSize','number',null,12,160);field('Text color','color','color');field('Background color','background','color');field('Background opacity','backgroundOpacity','number',null,0,1);field('Overlay opacity','opacity','number',null,0,1);field('Speed (pixels / second)','speed','number',null,10,600);field('Scroll direction','direction','text',[['left','Right to left'],['right','Left to right']]);field('Position shortcut','position','text',[['custom','Custom'],['upper','Upper'],['lower','Lower']]);for(const [key,title] of [['x','Left %'],['y','Top %'],['w','Width %'],['h','Height %']]){const input=field(title,key,'number',null,key==='w'||key==='h'?1:0,100);input.oninput=()=>{draft[key]=Number(input.value)/100;};}field('Countdown seconds','seconds','number',null,1,86400);field('Display duration seconds (0 = until hidden)','duration','number',null,0,86400);field('Entrance / exit','animation','text',[['fade','Fade'],['slide','Slide'],['none','Instant']]);field('Image / video from library','source','text',[]);field('Optional logo','logo','text',[]);
 field('Number style','countdownStyle','text',[['plain','Plain text'],...countdownDesigns.map(design=>[design.id,design.name])]);
 const styleChoices=node('div','',{class:'countdown-style-choices','aria-label':'Artistic countdown styles'});
 for(const design of countdownDesigns){const b=node('button','',{type:'button','data-countdown-style':design.id,'aria-pressed':'false',title:design.name}),canvas=node('canvas','',{width:192,height:108,'aria-hidden':'true'});b.append(canvas,node('span',design.name));b.onclick=()=>{draft.countdownStyle=design.id;draft.countdownConfigured=true;changed();};styleChoices.appendChild(b);}
 fields.get('countdownStyle').label.after(styleChoices);
 field('Show matching background','countdownBackground','checkbox');
 const backgroundHelp=node('p','Turn off for transparent numbers over your live picture. The optional label stays visible.',{class:'announcement-field-help countdown-background-help'});fields.get('countdownBackground').label.after(backgroundHelp);
 const countdownSizeHelp=node('p','All countdown styles fill the entire output. Numbers and artwork scale to the screen.',{class:'announcement-field-help'});fields.get('countdownStyle').label.before(countdownSizeHelp);
 field('Number animation','countdownAnimation','text',[['auto','Animated · follows the selected style'],['none','Still numbers']]);
 field('Countdown artwork','artwork','text',[['','Plain background'],['service','Service · navy, teal & gold']]);
 const timerFields=node('div','',{class:'announcement-countdown-fields'}),timerInputs=node('div','',{class:'announcement-time-inputs'}),minutes=node('input','',{id:'announcementMinutes',type:'number',min:0,max:1440,step:1}),seconds=node('input','',{id:'announcementSeconds',type:'number',min:0,max:59,step:1});
 for(const [title,input] of [['Minutes',minutes],['Seconds',seconds]]){const label=node('label',title);label.appendChild(input);timerInputs.appendChild(label);input.oninput=()=>{draft.seconds=number(number(minutes.value,0,1440)*60+number(seconds.value,0,59),1,86400);draft.countdownConfigured=true;changed(false);};}
 const timerPresets=node('div','',{class:'audio-toolbar announcement-timer-presets','aria-label':'Countdown presets'});
 for(const n of [3,5,10,15]){const b=node('button',n+'m',{type:'button','data-countdown-minutes':n});b.onclick=()=>{draft.seconds=n*60;draft.countdownConfigured=true;changed();};timerPresets.appendChild(b);}
 timerFields.append(timerInputs,timerPresets,node('p','Set a duration, then Play. Reset timer restarts the selected duration and keeps Pause if paused.',{class:'announcement-field-help'}));writeFields.appendChild(timerFields);
 const mediaControls=node('div','',{class:'announcement-media-controls'}),importMedia=node('button','Choose local file…',{id:'announcementImportMedia',type:'button'}),placements=node('div','',{class:'audio-toolbar announcement-placements','aria-label':'Media placement'});
 importMedia.onclick=()=>send('announcementMedia',{kind:draft.kind,requestId:draft.id});
 for(const [key,label] of [['top-left','Top-Left'],['top-right','Top-Right'],['bottom-left','Bottom-Left'],['bottom-right','Bottom-Right'],['center','Center']]){const b=node('button',label,{type:'button','data-overlay-placement':key});b.onclick=()=>{draft.x=key==='center'?(1-draft.w)/2:key.endsWith('left')?.03:Math.max(0,.97-draft.w);draft.y=key==='center'?(1-draft.h)/2:key.startsWith('top')?.03:Math.max(0,.97-draft.h);draft.position='custom';changed();};placements.appendChild(b);}
 mediaControls.append(importMedia,placements,node('p','Uses your Backgrounds library. Videos always play silently.',{class:'announcement-field-help'}));writeFields.appendChild(mediaControls);
 for(const [id,label,action] of [['showLiveOverlay','Play',()=>play()],['pauseLiveOverlay','Pause',()=>pause(draft.id)],['hideLiveOverlay','Stop',()=>hide(draft.id)],['resetLiveCountdown','Reset timer',()=>resetCountdown()],['saveLiveOverlay','Save',()=>savePreset()],['newOverlayCopy','Save as new',()=>savePreset(true)],['deleteLiveOverlay','Delete preset',()=>{if(confirm('Delete this saved overlay preset?'))send('audioOverlayPreset',{preset:{id:draft.id},delete:true});}],['positionLiveOverlay','Edit layout in Preview',()=>{editing=!editing;dialog.close();L.notice(editing?'Drag the overlay in Preview. Drag its lower-right handle to resize. Click Announcements to finish or Play.':'Overlay layout editing is off.');}]]){const b=node('button',label,{id,type:'button'});if(id==='showLiveOverlay')b.classList.add('primary');b.onclick=action;(id==='positionLiveOverlay'?settingsPage:id==='deleteLiveOverlay'||id==='newOverlayCopy'?savedPage:controls).appendChild(b);}
 controls.insertBefore($('resetLiveCountdown'),$('saveLiveOverlay'));
 layoutDetails.before($('positionLiveOverlay'));
 dialog.addEventListener('close',()=>{finishMonitorDrag(true);if(!editing)drag=null;if([...active.values()].some(v=>!v.hiddenAt))L.notice(announcementReminder);});
 function setKind(kind){if(!kinds.some(([key])=>key===kind))return;finishMonitorDrag(true);drafts.set(draft.kind,draft);const saved=presets.find(value=>value.kind===kind&&configured(value));draft=drafts.get(kind)||(saved?clone(saved):defaults(kind));drafts.set(kind,draft);editing=false;drag=null;syncInputs();remember();updateStatus();}
 function syncInputs(all=true){
  for(const [key,{input}] of fields){if(!all&&document.activeElement===input)continue;if(key==='font')IOWOFonts.populate(input,false,draft.font||'Segoe UI');if(key==='source'||key==='logo'){const media=V.availableSources().assets.filter(a=>a.kind===(key==='logo'?'image':draft.kind));input.replaceChildren(new Option('None',''),...media.map(a=>new Option(a.name+(a.missing?' (missing)':''),a.id)));if(draft[key]&&!media.some(a=>a.id===draft[key]))input.add(new Option('Unavailable file — choose a replacement',draft[key]));}if(input.type==='checkbox')input.checked=draft[key]!==false;else input.value=['x','y','w','h'].includes(key)?Math.round(draft[key]*1000)/10:draft[key]??(key==='position'?'custom':'');}
  const kind=draft.kind,isTimer=kind==='countdown',isMedia=['image','video'].includes(kind);write.dataset.kind=kind;
  settingsHeading.textContent=(kinds.find(([key])=>key===kind)?.[1]||'Announcement')+' settings';layoutSummary.textContent=isTimer?'Countdown preview':'Placement preview';fields.get('kind').label.hidden=true;
  for(const key of ['font','fontSize','color'])fields.get(key).label.hidden=isMedia;
  for(const key of ['background','backgroundOpacity'])fields.get(key).label.hidden=isMedia||isTimer&&draft.countdownBackground===false;
  for(const key of ['speed','direction'])fields.get(key).label.hidden=kind!=='ticker';
  fields.get('seconds').label.hidden=true;
  fields.get('seconds').input.oninput=()=>{draft.seconds=number(fields.get('seconds').input.value,1,86400);draft.countdownConfigured=true;changed();};
  for(const key of ['x','y','w','h'])fields.get(key).input.oninput=()=>{draft[key]=number(fields.get(key).input.value,key==='w'||key==='h'?1:0,100)/100;if(key==='x'||key==='y')draft.position='custom';changed(false);};
  fields.get('source').label.hidden=!isMedia;fields.get('source').caption.textContent=kind==='video'?'Video from Backgrounds library':'Image / logo from Backgrounds library';
  fields.get('text').label.hidden=isMedia;fields.get('text').caption.textContent=kind==='lower-third'?'Speaker name':isTimer?'Countdown label (optional)':kind==='ticker'?'Scrolling announcement text':'Main message';
  fields.get('subtitle').label.hidden=!['lower-third','text'].includes(kind);fields.get('subtitle').caption.textContent=kind==='lower-third'?'Subtitle / role':'Subtitle (optional)';
  for(const key of ['countdownStyle','countdownBackground'])fields.get(key).label.hidden=!isTimer;
  for(const key of ['x','y','w','h','position'])fields.get(key).label.hidden=isTimer||monitorEditable(kind);
  $('positionLiveOverlay').hidden=isTimer||monitorEditable(kind);layoutDetails.hidden=monitorEditable(kind);placements.hidden=kind==='image';countdownSizeHelp.hidden=!isTimer;
  fields.get('countdownAnimation').label.hidden=!isTimer||draft.countdownStyle==='plain';
  fields.get('artwork').label.hidden=!isTimer||draft.countdownStyle!=='plain'||draft.countdownBackground===false;styleChoices.hidden=!isTimer;backgroundHelp.hidden=!isTimer;
  if(isTimer)renderStyleChoices();timerFields.hidden=!isTimer;mediaControls.hidden=!isMedia;$('resetLiveCountdown').hidden=!isTimer;
  if(all||document.activeElement!==minutes)minutes.value=Math.floor(draft.seconds/60);if(all||document.activeElement!==seconds)seconds.value=draft.seconds%60;
 }
 function open(value){finishMonitorDrag(true);if(value){draft=fullCountdown({...defaults(value.kind),...clone(active.get(value.id)?.original||value)});drafts.set(draft.kind,draft);remember();}editing=false;drag=null;syncInputs();tab('write');updateStatus();if(!dialog.open)L.open(dialog);renderAnnouncementMonitor();}
 function configured(value){return ['image','video'].includes(value.kind)?!!value.source:value.kind==='countdown'?!!(value.countdownConfigured||String(value.text||'').trim()||value.artwork):!!(String(value.text||'').trim()||String(value.subtitle||'').trim());}
 function storageKey(){return 'iowo-announcement-drafts-v1:'+String(account??'local');}
 function remember(){drafts.set(draft.kind,draft);clearTimeout(persistTimer);persistTimer=setTimeout(flushDrafts,200);}
 function flushDrafts(){clearTimeout(persistTimer);try{localStorage.setItem(storageKey(),JSON.stringify({selected:draft.kind,drafts:[...drafts.values()]}));}catch(error){L.notice('Announcement drafts could not be remembered. Use Save to keep a preset.');}}
 function restoreDrafts(){try{const saved=JSON.parse(localStorage.getItem(storageKey())||'null');for(const value of saved?.drafts||[])if(kinds.some(([kind])=>kind===value.kind))drafts.set(value.kind,fullCountdown({...defaults(value.kind),...value}));if(drafts.has(saved?.selected))draft=drafts.get(saved.selected);}catch(error){/* A damaged local draft must not prevent opening Announcements. */}}
 function changed(sync=true){remember();updateLiveText();if(sync)syncInputs(false);updateStatus();}
 function savePreset(copy=false){if(!draft.name.trim())return L.notice('Enter a preset name.');if(copy)draft={...clone(draft),id:crypto.randomUUID()};if(draft.kind==='countdown')draft.countdownConfigured=true;remember();send('audioOverlayPreset',{preset:clone(draft)});updateStatus();}
 function resetCountdown(){draft.countdownConfigured=true;const v=active.get(draft.id);if(v&&!v.hiddenAt){v.config.seconds=draft.seconds;v.original.seconds=draft.seconds;v.elapsed=0;v.started=performance.now();}remember();updateStatus();}
 function elapsed(v,now){return v.elapsed+(v.paused?0:(now-v.started)/1000);}
 // A live text edit changes the active overlay itself, not the scene or its playback state.
 function updateLiveText(){const v=active.get(draft.id);if(!v||v.hiddenAt)return;for(const key of ['text','subtitle']){v.config[key]=String(draft[key]||'');if(v.original)v.original[key]=v.config[key];}if(draft.kind==='countdown')for(const key of ['countdownStyle','countdownBackground','countdownAnimation','artwork']){v.config[key]=draft[key];if(v.original)v.original[key]=draft[key];}}
 function play(){const v=active.get(draft.id);if(v&&!v.hiddenAt&&JSON.stringify(v.original)===JSON.stringify(draft)){if(v.paused)pause(draft.id);return;}publish();}
 function publish(){if(['ticker','text','lower-third'].includes(draft.kind)&&!String(draft.text||'').trim())return L.notice('Write an announcement first.');if(['image','video'].includes(draft.kind)){const asset=V.availableSources().assets.find(a=>a.id===draft.source&&a.kind===draft.kind&&!a.missing);if(!asset)return L.notice('Choose an available library image or video.');}if(draft.kind==='countdown'){draft.seconds=number(draft.seconds,1,86400);draft.countdownConfigured=true;}remember();const config=clone(draft);config.target=$('outputMode').value==='same'?'both':config.target;active.set(config.id,{config,original:clone(draft),elapsed:0,started:performance.now(),shownAt:performance.now(),paused:false,hiddenAt:0});editing=false;list();}
 function pause(id){const v=active.get(id);if(!v)return;const now=performance.now();v.elapsed=elapsed(v,now);v.started=now;v.paused=!v.paused;list();}
 function hide(id){if(active.delete(id))list();}
 function updateStatus(){
  const v=active.get(draft.id),count=[...active.values()].filter(v=>!v.hiddenAt).length;if(count===0&&$('liveNotice').textContent===announcementReminder)L.notice('All announcements stopped.');status.textContent=(v&&!v.hiddenAt?(v.paused?'Paused — remains on screen.':'Playing LIVE — text and subtitle edits appear immediately.'):'This announcement is stopped.')+(count?' · '+count+' active. Closing this window does not stop them.':'');$('pauseLiveOverlay').disabled=!v||!!v.hiddenAt;$('pauseLiveOverlay').textContent=v?.paused?'Resume':'Pause';$('hideLiveOverlay').disabled=!v||!!v.hiddenAt;quick.textContent=count?'Announcements · '+count:'Announcements';quick.classList.toggle('announcement-active',count>0);
  for(const b of typeTabs.children){const kind=b.dataset.announcementKind,running=[...active.values()].filter(v=>v.config.kind===kind&&!v.hiddenAt),hasContent=[...drafts.values(),...presets].some(value=>value.kind===kind&&configured(value)),playing=running.some(v=>!v.paused),state=playing?'Playing':running.length?'Paused':hasContent?'Configured':'';b.classList.toggle('is-configured',hasContent||running.length>0);b.classList.toggle('is-playing',playing);b.setAttribute('aria-pressed',String(draft.kind===kind));b.querySelector('small').textContent=state;b.title=(kinds.find(([key])=>key===kind)?.[1]||kind)+(state?' · '+state:' · Empty');}
 }
 function list(){const saved=$('liveOverlayPresets'),shown=$('activeLiveOverlays');saved.replaceChildren();shown.replaceChildren();for(const value of presets){const b=node('button',value.name+' · '+value.kind);b.onclick=()=>open(value);saved.appendChild(b);}for(const [id,v] of active){if(v.hiddenAt)continue;const row=node('div','',{class:'audio-toolbar'}),edit=node('button',v.config.name+' · '+v.config.target),pauseButton=node('button',v.paused?'Resume':'Pause'),hideButton=node('button','Hide');edit.onclick=()=>open(v.original||v.config);pauseButton.onclick=()=>pause(id);hideButton.onclick=()=>hide(id);row.append(edit,pauseButton,hideButton);shown.appendChild(row);}if(!shown.children.length)shown.textContent='No live announcements.';updateStatus();}
 function layers(config,clock=0,alpha=1,paused=false){config=fullCountdown(config);const l={...M.layer('live-overlay'),...config,overlayKind:config.kind,opacity:Math.max(0,Math.min(1,config.opacity))*alpha,clock,countdownPaused:paused},result=[];if(config.kind==='image'||config.kind==='video'){result.push({...l,kind:config.kind,source:config.source,muted:true,playing:!paused,loop:true,fit:'fit'});}else result.push({...l,kind:'live-overlay'});if(config.logo)result.push({...M.layer('image',config.logo),...(config.kind==='countdown'?{x:.04,y:.04,w:.1,h:.1}:{x:config.x,y:config.y,w:Math.min(config.h*.5625,config.w*.2),h:config.h}),opacity:alpha,fit:'fit'});return result;}
 const countdownArt=new Image();countdownArt.src='announcement-art/service-countdown.png';
 const countdownImages=new Map();
 function countdownImage(design,part){
  const key=design.id+'-'+part;if(countdownImages.has(key))return countdownImages.get(key);
  const image=new Image();countdownImages.set(key,image);image.onload=()=>renderStyleChoices();image.onerror=()=>L.notice('Countdown artwork could not load. Plain numbers will be used.');image.src='announcement-art/'+(part==='digits'&&design.digits?design.digits:key+'.png');return image;
 }
 function countdownTime(seconds,hours=false,padded=false){const left=Math.max(0,Math.ceil(seconds)),part=value=>String(value).padStart(2,'0');return hours?part(Math.floor(left/3600))+':'+part(Math.floor(left/60)%60)+':'+part(left%60):(padded?part(Math.floor(left/60)):Math.floor(left/60))+':'+part(left%60);}
 function countdownFrame(l){
  const clock=Math.max(0,Number(l.clock)||0),total=Math.max(0,Number(l.seconds)||0),left=Math.max(0,Math.ceil(total-clock)),hours=total>=3600;
  return {left,text:countdownTime(left,hours,true),previous:countdownTime(left+1,hours,true),phase:Math.min(1,(clock%1)/.55),animate:l.countdownAnimation!=='none'&&!l.countdownPaused&&clock>=1&&clock<total+1};
 }
 function coverCountdownImage(c,image,w,h,zoom=1){if(!image?.complete||!image.naturalWidth)return;const scale=Math.max(w/image.naturalWidth,h/image.naturalHeight)*zoom;c.drawImage(image,(w-image.naturalWidth*scale)/2,(h-image.naturalHeight*scale)/2,image.naturalWidth*scale,image.naturalHeight*scale);}
 function paintCountdownDigit(c,atlas,digit,x,y,w,h){const n=Number(digit),sw=atlas.naturalWidth/5,sh=atlas.naturalHeight/2,inset=.025;c.drawImage(atlas,(n%5+inset)*sw,(Math.floor(n/5)+inset)*sh,sw*(1-2*inset),sh*(1-2*inset),x,y,w,h);}
 function animateCountdownDigit(c,atlas,digit,previous,x,y,w,h,design,progress){
  if(digit===previous||progress>=1){paintCountdownDigit(c,atlas,digit,x,y,w,h);return;}
  c.save();c.beginPath();c.rect(x,y,w,h);c.clip();const ease=1-Math.pow(1-progress,3);
  const paint=(value,alpha,dy=0,scale=1)=>{c.save();c.globalAlpha*=alpha;c.translate(x+w/2,y+h/2+dy);c.scale(scale,scale);paintCountdownDigit(c,atlas,value,-w/2,-h/2,w,h);c.restore();};
  if(design.motion==='flip'){
   c.translate(x+w/2,y+h/2);c.scale(1,Math.max(.015,Math.abs(1-2*progress)));paintCountdownDigit(c,atlas,progress<.5?previous:digit,-w/2,-h/2,w,h);
  }else if(design.motion==='slide'){paint(previous,1-ease,-h*.65*ease);paint(digit,ease,h*.65*(1-ease));}
  else if(design.motion==='bloom'){paint(previous,1-ease);paint(digit,ease,0,.86+.14*ease);}
  else if(design.motion==='rise'){paint(previous,1-ease,-h*.1*ease);paint(digit,ease,h*.18*(1-ease),1+.035*Math.sin(Math.PI*progress));}
  else{paint(previous,1-ease);paint(digit,ease,0,1+.045*Math.sin(Math.PI*progress));}
  c.restore();
 }
 function renderCountdown(c,l,w,h){
  const design=countdownDesigns.find(value=>value.id===l.countdownStyle),background=l.countdownBackground!==false,frame=countdownFrame(l),label=String(l.text||'').replace(/\s+/g,' ').trim(),family=IOWOFonts.css(l.font,'Segoe UI'),fontSize=Math.max(12,Math.min(160,l.fontSize||100))*Math.max(1,Math.min(w/768,h/360));
  if(background){
   c.save();c.globalAlpha*=Math.max(0,Math.min(1,l.backgroundOpacity??.85));c.fillStyle=l.background||'#10263b';c.fillRect(0,0,w,h);
   const image=design?countdownImage(design,'background'):l.artwork==='service'?countdownArt:null,zoom=design&&frame.animate?1.006+.006*Math.sin(l.clock*.35):1;coverCountdownImage(c,image,w,h,zoom);c.restore();
  }
  const atlas=design?countdownImage(design,'digits'):null;
  c.fillStyle=design?(background?design.label:l.color||'#ffffff'):l.color||'#ffffff';c.textBaseline='middle';c.textAlign='center';
  if(!design||!atlas.complete||!atlas.naturalWidth){
   const text=countdownTime(frame.left,l.seconds>=3600),size=Math.min(fontSize,h*(label ? .4 : .65));c.font='bold '+Math.max(12,size)+'px '+family;c.fillText(text,w/2,h*(label ? .58 : .5),Math.max(1,w-36));
  }else{
   const aspect=(atlas.naturalWidth/5)/(atlas.naturalHeight/2),digits=[...frame.text].filter(value=>value!==':').length,colons=frame.text.length-digits,unit=Math.min(h*(label ? .61 : .82),fontSize*1.8,(w-32)/(digits*aspect+colons*.31)),digitWidth=unit*aspect,colonWidth=unit*.31,totalWidth=digits*digitWidth+colons*colonWidth,y=h*(label ? .59 : .5)-unit/2;
   let x=(w-totalWidth)/2;
   for(let i=0;i<frame.text.length;i++){
    const digit=frame.text[i];
    if(digit===':'){
     c.save();c.fillStyle=design.color;c.shadowColor=design.color;c.shadowBlur=design.id==='sapphire'?unit*.04:0;for(const p of [.38,.64]){c.beginPath();c.arc(x+colonWidth/2,y+unit*p,Math.max(1,unit*.028),0,Math.PI*2);c.fill();}c.restore();x+=colonWidth;continue;
    }
    if(design.id==='flip'&&background){c.save();c.fillStyle='#111315';c.beginPath();c.roundRect(x+unit*.025,y+unit*.04,digitWidth-unit*.05,unit*.92,unit*.06);c.fill();c.strokeStyle='#000b';c.lineWidth=Math.max(1,unit*.012);c.beginPath();c.moveTo(x+unit*.025,y+unit*.5);c.lineTo(x+digitWidth-unit*.025,y+unit*.5);c.stroke();c.restore();}
    animateCountdownDigit(c,atlas,digit,frame.previous[i]||digit,x,y,digitWidth,unit,design,frame.animate?frame.phase:1);x+=digitWidth;
   }
  }
  if(label){c.font=Math.max(12,Math.min(fontSize*.34,h*.13))+'px '+family;c.fillText(label,w/2,h*.21,Math.max(1,w-36));}
 }
 function renderStyleChoices(){
  for(const button of styleChoices.children){const canvas=button.querySelector('canvas'),c=canvas.getContext('2d');c.clearRect(0,0,canvas.width,canvas.height);renderCountdown(c,{seconds:300,clock:0,countdownStyle:button.dataset.countdownStyle,countdownBackground:true,countdownAnimation:'none',fontSize:34,backgroundOpacity:1,color:'#fff'},canvas.width,canvas.height);button.setAttribute('aria-pressed',String(draft.countdownStyle===button.dataset.countdownStyle));}
 }
 IOWOSceneEngine.register('live-overlay',(c,l,{width:w,height:h})=>{
  if(l.overlayKind==='countdown'){renderCountdown(c,l,w,h);return;}
  c.save();c.globalAlpha*=Math.max(0,Math.min(1,l.backgroundOpacity));c.fillStyle=l.background;c.fillRect(0,0,w,h);
  c.restore();
  const family=IOWOFonts.css(l.font,'Segoe UI'),fontSize=Math.max(12,Math.min(160,l.fontSize));c.fillStyle=l.color;c.font='bold '+fontSize+'px '+family;c.textBaseline='middle';c.textAlign=l.overlayKind==='lower-third'?'left':'center';
  const padding=l.logo?Math.min(h*.5625,w*.2)+18:18,available=Math.max(1,w-padding-18);
  if(l.overlayKind==='ticker'){const text=String(l.text||'').replace(/\s+/g,' ').trim();c.textAlign='left';const width=c.measureText(text).width,distance=(l.clock*l.speed)%(w+width+70),x=l.direction==='right'?distance-width:w-distance;c.fillText(text,x,h/2);return;}
  const lines=String(l.text||'').split('\n'),size=Math.min(fontSize,(h-16)/(lines.length*1.15+(l.subtitle ? .8 : 0))),spacing=size*1.15,x=l.overlayKind==='lower-third'?padding:w/2;
  c.font='bold '+Math.max(12,size)+'px '+family;
  lines.forEach((line,i)=>c.fillText(line,x,(h-(lines.length-1)*spacing)/2+i*spacing-(l.subtitle?size*.3:0),available));
  if(l.subtitle){c.font=Math.max(12,size*.6)+'px '+family;c.fillText(l.subtitle,x,h*.8,available);}
 });
 function draw(c,output,previewOnly=false){const now=performance.now(),scene={layers:[]};for(const [id,v] of active){if(v.config.target!=='both'&&v.config.target!==output)continue;if(previewOnly&&(dialog.open||editing)&&id===draft.id)continue;const time=elapsed(v,now);if(v.config.duration>0&&time>=v.config.duration&&!v.hiddenAt)v.hiddenAt=now;const fade=v.config.animation==='none'?1:Math.min(1,(now-(v.shownAt??v.started))/250);let alpha=v.hiddenAt?1-(now-v.hiddenAt)/250:fade;if(alpha<=0){if(v.hiddenAt){active.delete(id);list();}continue;}const value=clone(v.config);if(value.animation==='slide')value.x-=(1-alpha)*Math.min(.25,value.w);scene.layers.push(...layers(value,time,alpha,v.paused));}if(previewOnly&&(dialog.open||editing)&&($('outputMode').value==='same'||draft.target==='both'||draft.target===output))scene.layers.push(...layers(draft,draft.kind==='ticker'?Math.max(0,(now/1000)%10):0));if(scene.layers.length)A.renderOverlay(c,scene,previewOnly?'overlay-preview':'overlay:'+output);if(previewOnly&&editing)outline(c,draft);}
 function outline(c,value){c.save();const w=c.canvas.width,h=c.canvas.height;c.strokeStyle='#63e5c3';c.lineWidth=2;c.strokeRect(value.x*w,value.y*h,value.w*w,value.h*h);c.fillStyle='#63e5c3';c.fillRect((value.x+value.w)*w-6,(value.y+value.h)*h-6,12,12);c.restore();}
 const mainPreview=$('previewMonitor');function down(e,canvas){if(e.button!==0||draft.kind==='countdown')return;e.preventDefault();e.stopImmediatePropagation();const point=V.test.point(e,canvas),handle=Math.abs(point.x-draft.x-draft.w)<.035&&Math.abs(point.y-draft.y-draft.h)<.05;if(!handle&&V.test.hit({layers:[draft]},point)<0)return;drag={canvas,pointer:e.pointerId,start:point,original:clone(draft),handle};canvas.setPointerCapture(e.pointerId);}
 function move(e){if(!drag||e.pointerId!==drag.pointer)return;e.preventDefault();e.stopImmediatePropagation();const point=V.test.point(e,drag.canvas),dx=point.x-drag.start.x,dy=point.y-drag.start.y;if(drag.handle)Object.assign(draft,M.resize({...drag.original,aspectLocked:false},'se',dx,dy));else{draft.x=Math.max(0,Math.min(1-draft.w,drag.original.x+dx));draft.y=Math.max(0,Math.min(1-draft.h,drag.original.y+dy));M.snapLayout(draft,[]);}syncInputs();}
 function up(e){if(!drag)return;e.stopImmediatePropagation();drag=null;remember();}
 for(const canvas of [mainPreview,preview]){canvas.addEventListener('pointerdown',e=>{if(canvas===preview||editing)down(e,canvas);},true);canvas.addEventListener('pointermove',move,true);canvas.addEventListener('pointerup',up,true);canvas.addEventListener('pointercancel',up,true);canvas.addEventListener('click',e=>{if(canvas===preview||editing){e.preventDefault();e.stopImmediatePropagation();}},true);canvas.addEventListener('dblclick',e=>{if(editing)e.stopImmediatePropagation();},true);}
 // The editor draws its handles only on this local canvas; program frames never contain them.
 function monitorOutput(config,mode,selected){return mode==='same'?'facebook':config.target==='led'?'led':config.target==='facebook'?'facebook':selected==='led'?'led':'facebook';}
 function monitorViewport(){
  const r=writeCanvas.getBoundingClientRect(),scale=Math.min(writeCanvas.clientWidth/writeCanvas.width,writeCanvas.clientHeight/writeCanvas.height);if(!scale)return null;
  const width=writeCanvas.width*scale,height=writeCanvas.height*scale;return {left:r.left+writeCanvas.clientLeft+(writeCanvas.clientWidth-width)/2,top:r.top+writeCanvas.clientTop+(writeCanvas.clientHeight-height)/2,width,height};
 }
 function monitorPoint(e){const box=monitorViewport();return box?{x:(e.clientX-box.left)/box.width,y:(e.clientY-box.top)/box.height}:null;}
 function monitorRect(config){
  const rect={x:config.x,y:config.y,w:config.w,h:config.h};if(config.kind!=='image')return rect;
  const info=A.sourceInfo(layers(config)[0],'announcement-monitor');if(!info?.width||!info.height||!rect.w||!rect.h)return rect;
  const scale=Math.min(rect.w*1280/info.width,rect.h*720/info.height),w=info.width*scale/1280,h=info.height*scale/720;
  return {x:rect.x+(rect.w-w)/2,y:rect.y+(rect.h-h)/2,w,h};
 }
 function monitorSelection(){
  const running=active.get(draft.id),live=!!running&&!running.hiddenAt,config=live?running.config:draft,output=monitorOutput(config,$('outputMode').value,$('outputTarget').value);
  if(!monitorEditable(config.kind)||!configured(config)||live&&config.target!=='both'&&config.target!==output)return null;
  return {config,running,live,output,rect:monitorRect(config)};
 }
 const monitorHandles=[['nw',0,0],['n',.5,0],['ne',1,0],['e',1,.5],['se',1,1],['s',.5,1],['sw',0,1],['w',0,.5]],monitorCursors={nw:'nwse-resize',se:'nwse-resize',ne:'nesw-resize',sw:'nesw-resize',n:'ns-resize',s:'ns-resize',w:'ew-resize',e:'ew-resize'};
 function monitorHitHandle(rect,point,touch=false){
  const box=monitorViewport();if(!box)return null;let found=null,distance=touch?15:10;
  for(const [name,x,y] of monitorHandles){const d=Math.hypot((point.x-rect.x-rect.w*x)*box.width,(point.y-rect.y-rect.h*y)*box.height);if(d<distance){distance=d;found=name;}}return found;
 }
 function monitorContains(rect,point){return point.x>=rect.x&&point.x<=rect.x+rect.w&&point.y>=rect.y&&point.y<=rect.y+rect.h;}
 function monitorLiveHit(point,output){
  return [...active.values()].reverse().find(value=>!value.hiddenAt&&monitorEditable(value.config.kind)&&(value.config.target==='both'||value.config.target===output)&&monitorContains(monitorRect(value.config),point));
 }
 function monitorGeometry(config){return Object.fromEntries(['x','y','w','h','fontSize','position'].map(key=>[key,config[key]??(key==='position'?'custom':0)]));}
 function updateMonitorGeometry(patch){
  Object.assign(draft,patch,{position:'custom'});const value=active.get(draft.id);
  if(value&&!value.hiddenAt){Object.assign(value.config,patch,{position:'custom'});Object.assign(value.original,patch,{position:'custom'});}
  remember();renderAnnouncementMonitor();
 }
 function resizeMonitorRect(original,handle,dx,dy,image=false){
  const west=handle.includes('w'),east=handle.includes('e'),north=handle.includes('n'),south=handle.includes('s'),min=.025;
  if(image){
   const cx=original.x+original.w/2,cy=original.y+original.h/2,sx=1+(east?dx:west?-dx:0)/original.w,sy=1+(south?dy:north?-dy:0)/original.h;
   let scale=(west||east)&&(north||south)?Math.abs(sx-1)>=Math.abs(sy-1)?sx:sy:west||east?sx:sy;
   const maxW=west?original.x+original.w:east?1-original.x:2*Math.min(cx,1-cx),maxH=north?original.y+original.h:south?1-original.y:2*Math.min(cy,1-cy),maxScale=Math.max(.001,Math.min(maxW/original.w,maxH/original.h));
   scale=number(scale,Math.min(maxScale,Math.max(min/original.w,min/original.h)),maxScale);
   const w=original.w*scale,h=original.h*scale;return {x:west?original.x+original.w-w:east?original.x:cx-w/2,y:north?original.y+original.h-h:south?original.y:cy-h/2,w,h};
  }
  const left=west?number(original.x+dx,0,original.x+original.w-min):original.x,right=east?number(original.x+original.w+dx,original.x+min,1):original.x+original.w,top=north?number(original.y+dy,0,original.y+original.h-min):original.y,bottom=south?number(original.y+original.h+dy,original.y+min,1):original.y+original.h;
  return {x:left,y:top,w:right-left,h:bottom-top};
 }
 function finishMonitorDrag(cancel=false){
  if(!monitorDrag)return;const value=monitorDrag;monitorDrag=null;
  if(cancel&&draft.id===value.id){Object.assign(draft,value.beforeDraft);const running=active.get(value.id);if(running&&value.beforeLive){Object.assign(running.config,value.beforeLive);Object.assign(running.original,value.beforeOriginal);}}
  try{if(writeCanvas.hasPointerCapture(value.pointer))writeCanvas.releasePointerCapture(value.pointer);}catch(error){/* Capture may already have been released by the browser. */}
  writeCanvas.style.cursor='default';remember();syncInputs(false);renderAnnouncementMonitor();
 }
 function startMonitorDrag(e){
  if(e.button!==0||monitorDrag)return;const point=monitorPoint(e);if(!point||point.x<0||point.y<0||point.x>1||point.y>1)return;
  let selection=monitorSelection(),handle=selection&&monitorHitHandle(selection.rect,point,e.pointerType==='touch');
  if(!handle&&!(selection&&!selection.live&&monitorContains(selection.rect,point))){
   const output=monitorOutput(active.get(draft.id)?.config||draft,$('outputMode').value,$('outputTarget').value),hit=monitorLiveHit(point,output);
   if(hit){drafts.set(draft.kind,draft);draft={...defaults(hit.config.kind),...clone(hit.original||hit.config)};drafts.set(draft.kind,draft);syncInputs();updateStatus();selection=monitorSelection();handle=selection&&monitorHitHandle(selection.rect,point,e.pointerType==='touch');}
  }
  if(!selection||!handle&&!monitorContains(selection.rect,point))return;
  e.preventDefault();e.stopPropagation();writeCanvas.focus({preventScroll:true});
  monitorDrag={id:draft.id,pointer:e.pointerId,start:point,original:{...monitorGeometry(selection.config),...selection.rect},beforeDraft:monitorGeometry(draft),beforeLive:selection.live?monitorGeometry(selection.config):null,beforeOriginal:selection.live?monitorGeometry(selection.running.original):null,handle};
  if(e.isTrusted)writeCanvas.setPointerCapture(e.pointerId);writeCanvas.style.cursor=handle?monitorCursors[handle]:'grabbing';renderAnnouncementMonitor();
 }
 function moveMonitorDrag(e){
  const point=monitorPoint(e);if(!point)return;
  if(!monitorDrag){const selection=monitorSelection(),handle=selection&&monitorHitHandle(selection.rect,point,e.pointerType==='touch');writeCanvas.style.cursor=handle?monitorCursors[handle]:selection&&monitorContains(selection.rect,point)?'grab':'default';return;}
  if(e.pointerId!==monitorDrag.pointer)return;e.preventDefault();e.stopPropagation();const {original,handle,start}=monitorDrag,dx=point.x-start.x,dy=point.y-start.y,box=monitorViewport();
  if(!monitorDrag.moved&&Math.hypot(dx*box.width,dy*box.height)<2)return;monitorDrag.moved=true;
  const patch=handle?resizeMonitorRect(original,handle,dx,dy,draft.kind==='image'):{x:number(original.x+dx,0,Math.max(0,1-original.w)),y:number(original.y+dy,0,Math.max(0,1-original.h)),w:original.w,h:original.h};
  if(handle&&draft.kind!=='image'&&(handle.includes('n')||handle.includes('s')))patch.fontSize=Math.round(number(original.fontSize*patch.h/original.h,12,160)*10)/10;
  updateMonitorGeometry(patch);
 }
 function drawMonitorSelection(c,selection){
  const box=monitorViewport(),rect=selection.rect,scale=box?writeCanvas.width/box.width:1,size=8*scale;c.save();c.strokeStyle=selection.live?'#63e5c3':'#ffc66d';c.fillStyle=c.strokeStyle;c.lineWidth=1.5*scale;
  if(!selection.live)c.setLineDash([5*scale,3*scale]);c.strokeRect(rect.x*writeCanvas.width,rect.y*writeCanvas.height,rect.w*writeCanvas.width,rect.h*writeCanvas.height);c.setLineDash([]);
  for(const [,x,y] of monitorHandles)c.fillRect((rect.x+rect.w*x)*writeCanvas.width-size/2,(rect.y+rect.h*y)*writeCanvas.height-size/2,size,size);c.restore();
 }
 writeCanvas.addEventListener('pointerdown',startMonitorDrag);writeCanvas.addEventListener('pointermove',moveMonitorDrag);
 writeCanvas.addEventListener('pointerup',e=>{if(monitorDrag?.pointer===e.pointerId){e.preventDefault();finishMonitorDrag();}});
 writeCanvas.addEventListener('pointercancel',()=>finishMonitorDrag(true));writeCanvas.addEventListener('lostpointercapture',()=>finishMonitorDrag());
 writeCanvas.addEventListener('keydown',e=>{
  if(e.key==='Escape'&&monitorDrag){e.preventDefault();e.stopPropagation();finishMonitorDrag(true);return;}
  const selection=monitorSelection(),directions={ArrowLeft:[-1,0],ArrowRight:[1,0],ArrowUp:[0,-1],ArrowDown:[0,1]},direction=directions[e.key];if(!selection||!direction)return;e.preventDefault();e.stopPropagation();const step=e.shiftKey?10:1;
  updateMonitorGeometry({x:number(selection.rect.x+direction[0]*step/1280,0,Math.max(0,1-selection.rect.w)),y:number(selection.rect.y+direction[1]*step/720,0,Math.max(0,1-selection.rect.h)),w:selection.rect.w,h:selection.rect.h});
 });
 dialog.addEventListener('cancel',e=>{if(monitorDrag){e.preventDefault();finishMonitorDrag(true);}});window.addEventListener('blur',()=>finishMonitorDrag(true));
 function renderAnnouncementMonitor(){
  const running=active.get(draft.id),live=running&&!running.hiddenAt,config=live?running.config:draft,output=monitorOutput(config,$('outputMode').value,$('outputTarget').value),c=writeCanvas.getContext('2d'),selection=monitorSelection();
  const source=output==='led'?ledCanvas:$('program'),available=output!=='led'||(ledActive&&ledFrameReady)||(!ledActive&&window.iowoVisuals?.monitorLed()&&ledFrameReady);c.fillStyle='#000';c.fillRect(0,0,writeCanvas.width,writeCanvas.height);
  if(available&&source?.width&&source?.height){const scale=Math.min(writeCanvas.width/source.width,writeCanvas.height/source.height),w=source.width*scale,h=source.height*scale;c.drawImage(source,(writeCanvas.width-w)/2,(writeCanvas.height-h)/2,w,h);}else{c.fillStyle='#b5c9dc';c.font='16px Segoe UI';c.textAlign='center';c.fillText('Second Screen is not being rendered',320,180);}
  if(selection){if(!live||!available)A.renderOverlay(c,{layers:layers(config,live?elapsed(running,performance.now()):0,1,!!running?.paused)},'announcement-monitor-draft');drawMonitorSelection(c,selection);}
  const mode=live?(running.paused?'LIVE · paused':'LIVE · playing'):selection?'PREVIEW · not live':'Program monitor';if(previewLabel.textContent!==mode)previewLabel.textContent=mode;previewLabel.classList.toggle('is-live',!!live);previewLabel.classList.toggle('is-preview',!!selection&&!live);writeCanvas.classList.toggle('is-interactive',!!selection);writeCanvas.tabIndex=selection?0:-1;
  writeCanvas.setAttribute('aria-label',selection?'Announcement layout editor. Drag to move, drag a handle to resize, or use arrow keys to move.':'Live output monitor');
  monitorHelp.textContent=selection?(live?'Drag the outlined announcement to move it. Drag a handle to resize. Changes appear live; Save keeps the layout.':'Preview only. Drag the announcement to move it and its handles to resize. Press Play to show it on the output.'):'Mirrors the current output. Play goes directly Live, and text edits update the running announcement.';
  const label=output==='led'?'Second Screen'+(ledActive?' · active':' · not connected'):'Facebook / Program'+($('outputMode').value==='same'?' · shared output':'');if(previewTarget.textContent!==label)previewTarget.textContent=label;
 }
 setInterval(()=>{if(!dialog.open||write.hidden)return;renderAnnouncementMonitor();if(!layoutDetails.open)return;const c=preview.getContext('2d'),output=monitorOutput(draft,$('outputMode').value,$('outputTarget').value);A.background(c,output,'overlay-layout');iowoSongWorkspace.drawLyrics(c,output);A.renderOverlay(c,{layers:layers(draft,draft.kind==='ticker'?3:0)},'overlay-settings');if(draft.kind!=='countdown')outline(c,draft);},100);
 chrome.webview.addEventListener('message',e=>{
  const m=e.data;
  if(m.type==='audioOverlayPresets'){presets=(m.presets||[]).map(value=>fullCountdown({...defaults(value.kind),...value,countdownConfigured:value.kind==='countdown'||!!value.countdownConfigured}));list();}
  if(m.type==='suiteData'){
   const next=String(A.snapshot().settings._account||'local');
   if(account!==next){if(account!==null)flushDrafts();account=next;active.clear();drafts.clear();draft=defaults();drafts.set(draft.kind,draft);restoreDrafts();list();}
   if(dialog.open)syncInputs(false);
  }
  if(m.type==='announcementMediaImported'){
   if(m.error){L.notice(m.error);return;}if(m.cancelled)return;
   const value=[...drafts.values()].find(value=>value.id===m.requestId&&value.kind===m.kind);if(!value)return;value.source=m.source;
   remember();if(value.id===draft.id)syncInputs();updateStatus();
  }
 });
 const fresh=node('button','New announcement',{type:'button'}),stopAll=node('button','Stop all announcements',{type:'button'});fresh.onclick=()=>open(defaults(draft.kind));stopAll.onclick=()=>{if(confirm('Remove all active announcements from all outputs?')){active.clear();list();}};savedPage.prepend(fresh,stopAll);
 window.addEventListener('pagehide',flushDrafts);
 document.addEventListener('keydown',e=>{if(e.key==='Escape'&&editing){editing=false;drag=null;L.notice('Overlay layout editing is off.');}});window.iowoLiveOverlays={draw,open,hasMotion:output=>[...active.values()].some(v=>(v.config.target==='both'||v.config.target===output)&&['ticker','countdown','video'].includes(v.config.kind)),active:()=>clone([...active.values()].map(v=>v.config)),test:{set:value=>{draft={...defaults(value.kind),...value};drafts.set(draft.kind,draft);syncInputs();updateStatus();},publish,pause,hide,updateText:value=>{draft.text=String(value);changed();},draft:()=>clone(draft),setKind,resetCountdown,layers,elapsed:id=>{const value=active.get(id);return value?elapsed(value,performance.now()):null;},flush:flushDrafts,countdown:{designs:()=>clone(countdownDesigns),frame:countdownFrame,render:renderCountdown,asset:(id,part)=>countdownImage(countdownDesigns.find(value=>value.id===id),part)}}};account=String(A.snapshot().settings._account||'local');restoreDrafts();list();syncInputs();
})();
