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
 let selectedId=null;
 function state(){const n=S.native.state();return {n,native:n.running&&n.ready&&S.presentation()===S.record('presentations',n.presentation)};}
 function refresh(){const p=S.presentation(),{n,native}=state(),id=p&&S.db().presentations.find(r=>r.value===p)?.id;
  if(id!==selectedId){selectedId=id;$('presentationPlayback').value=native?'native':'images';}
  const animation=$('presentationPlayback').value==='native';
  $('presentationPlayback').querySelector('[value=native]').disabled=!p||!['.ppt','.pptx'].includes(p.format);
  $('presentationPlayback').disabled=!p;
  $('presentationStart').hidden=!animation||native;$('presentationStart').disabled=$('sermonNativeStart').disabled;
  $('presentationStart').textContent=n.running&&!n.ready?'Opening PowerPoint…':'Start PowerPoint';
  $('presentationEnd').hidden=!n.running;
  playbackNote.textContent=native?'Original PowerPoint player · animations, transitions and embedded video.':p?'Slides change live immediately. Choose PowerPoint for original animations.':'Import PowerPoint, PDF or a sermon image.';
  $('presentationPosition').textContent=!p?'No presentation selected':native?'Slide '+n.slide+' / '+p.slides.length+' · Build '+n.click+' / '+n.clicks:'Slide '+(S.slideIndex()+1)+' / '+p.slides.length;
  $('presentationPrevious').disabled=!p||(native?false:$('sermonPreviousSlide').disabled);
  $('presentationNext').disabled=!p||(native?false:$('sermonNextSlide').disabled);
  $('presentationHint').textContent=native?'Previous / Next advances original builds and transitions. Click a thumbnail to jump to a slide.':animation?'Start PowerPoint to show it live with original animations. Office PowerPoint must be installed.':'Click a thumbnail or use Previous / Next to change the live slide immediately.';
 }
 $('presentationPlayback').onchange=()=>{const {native}=state();if($('presentationPlayback').value==='images'){if(native){S.status('End PowerPoint before switching to slide images. The live frame is preserved.');$('presentationPlayback').value='native';}else if(S.presentation())S.stageSlide(S.slideIndex());}refresh();};
 $('presentationStart').onclick=()=>$('sermonNativeStart').click();$('presentationEnd').onclick=()=>$('sermonNativeStop').click();
 for(const [id,delta,command] of [['presentationPrevious',-1,'previous'],['presentationNext',1,'next']])$(id).onclick=()=>{if(state().native)S.native.command(command);else S.stageSlide(S.slideIndex()+delta);refresh();};
 window.addEventListener('sermonlibrarychange',refresh);window.addEventListener('sermonpresentationchange',refresh);
 chrome.webview.addEventListener('message',e=>{if(['sermonNativeState','suiteData'].includes(e.data.type)){if(state().native)$('presentationPlayback').value='native';refresh();}});
 const originalRefresh=S.refreshPresentationControls;S.refreshPresentationControls=()=>{originalRefresh();if(state().native)$('presentationPlayback').value='native';refresh();};
 new MutationObserver(refresh).observe($('sermonSlideNumber'),{childList:true,subtree:true,characterData:true});
 // A slide's detected Scripture can still be sent to the saved Verse List.
 window.iowoPresentationControls={refresh};refresh();
})();
