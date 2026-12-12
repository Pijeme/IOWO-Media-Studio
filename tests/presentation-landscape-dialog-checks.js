'use strict';
window.landscapeDialogChecks={done:false,ok:false};
(async()=>{
 try{
  document.getElementById('remoteNewVerseList').click();
  await new Promise(r=>setTimeout(r,150));
  const dialog=document.querySelector('.presentation-dialog[open]'),input=dialog?.querySelector('input[type=text]');
  if(!dialog||!input)throw new Error('Verse List editor did not open.');
  const rectangle=dialog.getBoundingClientRect(),r=input.getBoundingClientRect();
  if(rectangle.left< -2||rectangle.top< -2||rectangle.right>innerWidth+2||rectangle.bottom>innerHeight+2)throw new Error('Rotated editor extends outside the phone display.');
  if(document.elementFromPoint(r.left+r.width/2,r.top+r.height/2)!==input)throw new Error('Editor input hit target does not follow its visual position.');
  dialog.close();
  const search=document.getElementById('search');if(!search.readOnly||search.inputMode!=='none')throw new Error('Rotated search still allows the native portrait keyboard.');
  search.dispatchEvent(new PointerEvent('pointerdown',{bubbles:true,cancelable:true}));
  const keyboard=document.querySelector('.landscape-keyboard-dialog[open]');if(!keyboard)throw new Error('Landscape keyboard did not open.');
  const bounds=keyboard.getBoundingClientRect();if(bounds.left< -2||bounds.top< -2||bounds.right>innerWidth+2||bounds.bottom>innerHeight+2)throw new Error('Landscape keyboard is outside the phone display.');
  keyboard.querySelector('[data-key=clear]').click();for(const key of 'adlaw')keyboard.querySelector('[data-key="'+key+'"]').click();if(search.value!=='adlaw')throw new Error('Landscape keyboard did not type into song search.');keyboard.querySelector('[data-key=done]').click();
  search.value='';search.dispatchEvent(new Event('input',{bubbles:true}));
  const layout=document.getElementById('layout');if(!layout.hidden)throw new Error('Native portrait dropdown is still visible.');layout.parentElement.querySelector('.landscape-select').click();
  const picker=document.querySelector('.landscape-picker-dialog[open]');if(!picker)throw new Error('Landscape picker did not open.');const option=[...picker.querySelectorAll('[role=option]')].find(b=>b.textContent.includes('Upper one line'));if(!option)throw new Error('Picker options are missing.');option.click();if(layout.value!=='upper1')throw new Error('Picker did not apply its value.');
  landscapeDialogChecks.ok=true;
 }catch(e){landscapeDialogChecks.error=e.message;}finally{landscapeDialogChecks.done=true;}
})();
