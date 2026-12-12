'use strict';
window.visibleViewportChecks={done:false,ok:false};
(async()=>{
 const original=Object.getOwnPropertyDescriptor(window,'visualViewport');
 const wait=()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)));
 try{
  const width=(document.documentElement.clientWidth||innerWidth)-18,height=innerHeight-28,left=8,top=12;
  Object.defineProperty(window,'visualViewport',{configurable:true,value:{width,height,offsetLeft:left,offsetTop:top}});window.dispatchEvent(new Event('resize'));await wait();
  const r=document.body.getBoundingClientRect();if(Math.abs(r.left-left)>2||Math.abs(r.top-top)>2||Math.abs(r.width-width)>2||Math.abs(r.height-height)>2)throw new Error('Controller ignores the visible viewport.');
  for(const selector of ['[data-command=previous]','[data-command=next]','[data-command=clear]']){const b=document.querySelector(selector),rect=b.getBoundingClientRect(),x=rect.left+rect.width/2,y=rect.top+rect.height/2;if(x<left||x>left+width||y<top||y>top+height||document.elementFromPoint(x,y)?.closest('button')!==b)throw new Error('Live controls are clipped by browser chrome.');}
  iowoPresentationControls.openPicker(document.getElementById('layout'));await wait();const dialog=document.querySelector('.landscape-picker-dialog[open]'),box=dialog.getBoundingClientRect();if(box.left<left-2||box.top<top-2||box.right>left+width+2||box.bottom>top+height+2)throw new Error('Picker is outside the visible viewport.');dialog.close();visibleViewportChecks.ok=true;
 }catch(e){visibleViewportChecks.error=e.stack||e.message;}finally{if(original)Object.defineProperty(window,'visualViewport',original);else delete window.visualViewport;window.dispatchEvent(new Event('resize'));await wait();visibleViewportChecks.done=true;}
})();
