'use strict';
// Use the same pointer behavior on Windows, Android and iOS; keep native keyboard input.
window.IOWOAudioFader={attach(input){if(input.iowoFaderBound)return;input.iowoFaderBound=true;let pointer=null,startY=0,startValue=0;
 const update=e=>{const r=input.getBoundingClientRect(),padding=Math.min(10,r.height/5),min=Number(input.min),max=Number(input.max),step=Number(input.step)||.1,fraction=(startY-e.clientY)/Math.max(1,r.height-padding*2);input.value=String(Math.max(min,Math.min(max,Math.round((startValue+fraction*(max-min))/step)*step)));input.dispatchEvent(new Event('input',{bubbles:true}));};
 input.addEventListener('pointerdown',e=>{if(e.button!==0&&e.pointerType==='mouse')return;e.preventDefault();e.stopPropagation();pointer=e.pointerId;startY=e.clientY;startValue=Number(input.value);input.iowoDragging=true;input.focus({preventScroll:true});input.setPointerCapture(e.pointerId);});
 input.addEventListener('pointermove',e=>{if(pointer!==e.pointerId)return;e.preventDefault();e.stopPropagation();update(e);});
 const finish=e=>{if(pointer!==e.pointerId)return;pointer=null;input.iowoDragging=false;if(input.hasPointerCapture(e.pointerId))input.releasePointerCapture(e.pointerId);input.dispatchEvent(new Event('change',{bubbles:true}));};input.addEventListener('pointerup',finish);input.addEventListener('pointercancel',finish);
}};
