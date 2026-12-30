'use strict';
// One operator transport. Original PowerPoint playback remains in sermon-native.js.
(()=>{
 const S=iowoSermon,$=id=>document.getElementById(id),panel=$('sermonWorkspace');
 const library=$('sermonPowerPointPanel'),slides=$('sermonSlidesView');
 const toolbar=document.createElement('div');toolbar.className='sermon-row presentation-toolbar';
 toolbar.innerHTML='<label for="presentationPlayback">Playback</label><select id="presentationPlayback"><option value="images">Slide images</option><option value="native">PowerPoint · animations</option></select><button id="presentationOptions">⚙ Options</button>';
 library.insertBefore(toolbar,$('sermonPresentationList'));
 const transport=document.createElement('div');transport.className='presentation-transport';
 transport.innerHTML='<div class="sermon-row"><button id="presentationPrevious">← Previous</button><output id="presentationPosition">No presentation selected</output><button id="presentationNext">Next →</button></div><div class="sermon-row"><button id="presentationStart" class="primary">Start PowerPoint</button><button id="presentationEnd">End PowerPoint</button></div><p id="presentationHint" class="sermon-note"></p>';
 slides.insertBefore(transport,$('sermonSlidesGrid'));
 // Keep the established commands for remotes and shortcuts, with one visible transport.
 for(const id of ['sermonPreviousSlide','sermonTakeSlide','sermonNativeStart'])$(id).parentElement.classList.add('presentation-legacy-transport');
 transport.querySelectorAll('.sermon-row')[1].appendChild($('sermonReturnSlide'));
 const glowStyle=document.createElement('style');
 glowStyle.textContent='@keyframes returnSlidePulse{0%,100%{box-shadow:0 0 8px #f59e0b88,0 0 18px #f59e0b44}50%{box-shadow:0 0 14px #fbbf24dd,0 0 28px #f59e0b88}}#sermonReturnSlide.return-slide-glow{background:linear-gradient(180deg,#d97706,#b45309);border-color:#fbbf24;color:#fff;font-weight:700;animation:returnSlidePulse 1.8s ease-in-out infinite}#sermonReturnSlide.return-slide-glow:hover{background:linear-gradient(180deg,#f59e0b,#d97706)}';
 document.head.appendChild(glowStyle);
 const sizeWrap=document.createElement('label');sizeWrap.className='presentation-thumb-size';sizeWrap.innerHTML='Size <select id="presentationThumbSize" aria-label="PowerPoint thumbnail size"><option value="small">Small</option><option value="medium">Medium</option><option value="large">Large</option></select>';
 transport.querySelectorAll('.sermon-row')[1].appendChild(sizeWrap);
 const thumbSel=$('presentationThumbSize'),slidesGrid=$('sermonSlidesGrid');
 const applyThumbSize=sz=>{const v=['small','medium','large'].includes(sz)?sz:'medium';thumbSel.value=v;if(slidesGrid)slidesGrid.dataset.thumbSize=v;try{localStorage.setItem('iowoSlideThumbSize',v);}catch{}};
 applyThumbSize((()=>{try{return localStorage.getItem('iowoSlideThumbSize')||'medium';}catch{return 'medium';}})());
 thumbSel.onchange=()=>applyThumbSize(thumbSel.value);
 const options=document.createElement('dialog');options.className='sermon-dialog';options.id='presentationOptionsDialog';
 options.innerHTML='<div class="dialog-heading"><h2>Presentation options</h2><button id="closePresentationOptions">Close</button></div><p>Click a slide or use Previous / Next to show it live immediately. Start PowerPoint for original animations, transitions and embedded videos. Take Live is for background and scene changes.</p><div id="presentationAdvanced" class="presentation-options"></div>';
 document.body.appendChild(options);
 const advanced=$('presentationAdvanced');
 for(const id of ['sermonRescan','sermonRescanSlide','sermonRemovePresentation','sermonAnimated'])advanced.appendChild($(id));
 $('sermonAnimated').textContent='Prepare timed video';
 const notes=document.createElement('h3');notes.textContent='Import / compatibility notes';advanced.append(notes,$('sermonPlaybackMode'));
 const playbackNote=document.createElement('p');playbackNote.className='sermon-note';library.appendChild(playbackNote);
 $('presentationOptions').onclick=()=>{options.showModal();chrome.webview.postMessage({type:'editingSettings',open:true});};
 $('closePresentationOptions').onclick=()=>options.close();options.addEventListener('close',()=>chrome.webview.postMessage({type:'editingSettings',open:!!document.querySelector('dialog[open]')}));
 let selectedId=null,pendingAutoSlide=null,autoStarting=false;
 function state(){const n=S.native.state();return {n,native:n.running&&n.ready&&S.presentation()===S.record('presentations',n.presentation)};}
 function isPpt(p){return !!p&&['.ppt','.pptx'].includes(p.format);}
 function isSlideLive(){
  const A=window.iowoSuite?.visualApi;if(!A)return false;
  const outputs=$('outputMode')?.value==='same'?['facebook']:['facebook','led'];
  return outputs.some(out=>{const s=A.liveScene?.(out);if(!s)return false;if(s.presentationContent)return true;return (s.layers||[]).some(l=>l.visible!==false&&(l.kind==='powerpoint'||l.source?.startsWith('slide:')||l.source?.startsWith('animated:')));});
 }
 function syncReturnButton(){
  const btn=$('sermonReturnSlide');if(!btn)return;
  const p=S.presentation(),{native}=state(),live=isSlideLive();
  const shouldShow=!!p&&!live&&(native||hasShownSlide);
  btn.hidden=!shouldShow;
  btn.classList.toggle('return-slide-glow',shouldShow);
 }
 let hasShownSlide=false;
 function refresh(){const p=S.presentation(),{n,native}=state(),id=p&&S.db().presentations.find(r=>r.value===p)?.id;
  if(id!==selectedId){selectedId=id;pendingAutoSlide=null;autoStarting=false;hasShownSlide=false;$('presentationPlayback').value=isPpt(p)?'native':'images';}
  if(isSlideLive())hasShownSlide=true;
  const animation=$('presentationPlayback').value==='native'&&isPpt(p);
  $('presentationPlayback').querySelector('[value=native]').disabled=!isPpt(p);
  $('presentationPlayback').disabled=!p;
  $('presentationStart').hidden=!isPpt(p)||native;$('presentationStart').disabled=$('sermonNativeStart').disabled;
  $('presentationStart').textContent=n.running&&!n.ready?'Opening PowerPoint…':'Start PowerPoint';
  $('presentationEnd').hidden=!n.running;
  playbackNote.textContent=native?'Original PowerPoint player · animations, transitions and embedded video.':isPpt(p)?'Click a slide or Start PowerPoint to play with original animations & transitions.':'Import PowerPoint, PDF or a sermon image.';
  $('presentationPosition').textContent=!p?'No presentation selected':native?'Slide '+n.slide+' / '+p.slides.length+' · Build '+n.click+' / '+n.clicks:'Slide '+(S.slideIndex()+1)+' / '+p.slides.length;
  $('presentationPrevious').disabled=!p||(native?false:$('sermonPreviousSlide').disabled);
  $('presentationNext').disabled=!p||(native?false:(!animation&&$('sermonNextSlide').disabled));
  $('presentationHint').textContent=native?'Previous / Next (or PowerPoint clicker PageDown / PageUp) advances original animations and transitions. Click a thumbnail to jump to a slide.':animation?'Click any slide or Start PowerPoint to play with original animations & transitions. Clicker PageDown / PageUp works in both modes.':'Click a thumbnail or use Previous / Next (or clicker PageDown / PageUp) to change slides.';
  syncReturnButton();
 }
 function ensureNativeAndGo(slideIndex){
  const p=S.presentation(),{n,native}=state();
  if(!isPpt(p)||$('presentationPlayback').value!=='native')return false;
  if(native)return false;
  pendingAutoSlide=typeof slideIndex==='number'&&slideIndex>=0?slideIndex:null;
  if(!n.running){autoStarting=true;$('sermonNativeStart').click();refresh();}
  return true;
 }
 $('presentationPlayback').onchange=()=>{const {native}=state();if($('presentationPlayback').value==='images'){if(native){S.status('End PowerPoint before switching to slide images. The live frame is preserved.');$('presentationPlayback').value='native';}else if(S.presentation())S.stageSlide(S.slideIndex());}refresh();};
 $('presentationStart').onclick=()=>{if($('presentationPlayback').value!=='native')$('presentationPlayback').value='native';pendingAutoSlide=null;autoStarting=true;$('sermonNativeStart').click();refresh();};$('presentationEnd').onclick=()=>{pendingAutoSlide=null;autoStarting=false;$('sermonNativeStop').click();};
 function stepPresentation(delta,command){if(!S.presentation())return;if(state().native)S.native.command(command);else if(!ensureNativeAndGo(Math.max(0,S.slideIndex())))S.stageSlide(S.slideIndex()+delta);refresh();}
 $('sermonSlidesGrid').addEventListener('click',e=>{
  const button=e.target.closest('button');if(!button)return;
  const index=[...$('sermonSlidesGrid').children].indexOf(button);if(index<0)return;
  if(ensureNativeAndGo(index)){e.stopImmediatePropagation();e.preventDefault();}
 },true);
 for(const [id,delta,command] of [['presentationPrevious',-1,'previous'],['presentationNext',1,'next']])$(id).onclick=()=>stepPresentation(delta,command);
 window.addEventListener('keydown',event=>{
  if(event.altKey||event.ctrlKey||event.metaKey||document.querySelector('dialog[open]'))return;
  if(/INPUT|TEXTAREA|SELECT/.test(document.activeElement?.tagName||'')||document.activeElement?.isContentEditable)return;
  const {native}=state(),inPptTab=document.body.dataset.workspace==='sermon'&&$('sermonPowerPointTab')?.getAttribute('aria-selected')==='true';
  if(!native&&!inPptTab)return;
  const nextKeys=inPptTab?['PageDown','ArrowRight','ArrowDown']:['PageDown'];
  const prevKeys=inPptTab?['PageUp','ArrowLeft','ArrowUp']:['PageUp'];
  if(nextKeys.includes(event.key)){event.preventDefault();stepPresentation(1,'next');}
  else if(prevKeys.includes(event.key)){event.preventDefault();stepPresentation(-1,'previous');}
 });
 window.addEventListener('sermonlibrarychange',refresh);window.addEventListener('sermonpresentationchange',refresh);
 chrome.webview.addEventListener('message',e=>{
  if(e.data.type==='nativeSlideFrame'&&pendingAutoSlide!==null&&state().native){const target=pendingAutoSlide;pendingAutoSlide=null;autoStarting=false;if(target>0)S.stageSlide(target);refresh();return;}
  if(e.data.type==='sermonNativeState'){
   if(e.data.running&&state().native){autoStarting=false;$('presentationPlayback').value='native';if(pendingAutoSlide!==null){const target=pendingAutoSlide;pendingAutoSlide=null;if(target>0)S.stageSlide(target);}}
   else if(!e.data.running&&autoStarting){const fallback=pendingAutoSlide;autoStarting=false;pendingAutoSlide=null;$('presentationPlayback').value='images';if(fallback!==null&&S.presentation())S.stageSlide(fallback);}
   refresh();return;
  }
  if(e.data.type==='suiteData'){if(state().native)$('presentationPlayback').value='native';refresh();}
 });
 const originalRefresh=S.refreshPresentationControls;S.refreshPresentationControls=()=>{originalRefresh();if(state().native)$('presentationPlayback').value='native';refresh();};
 new MutationObserver(refresh).observe($('sermonSlideNumber'),{childList:true,subtree:true,characterData:true});
 window.addEventListener('visualbeforetake',()=>{setTimeout(()=>{if(isSlideLive())hasShownSlide=true;syncReturnButton();},80);});
 setInterval(()=>{if(isSlideLive())hasShownSlide=true;syncReturnButton();},500);
 // A slide's detected Scripture can still be sent to the saved Verse List.
 window.iowoPresentationControls={refresh};refresh();
})();
