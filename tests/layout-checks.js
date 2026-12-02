(()=>{
 const inside=r=>r.left>=-1&&r.top>=-1&&r.right<=innerWidth+1&&r.bottom<=innerHeight+1;
 const visible=e=>!e.hidden&&e.getClientRects().length>0;
 const targets=[document.querySelector('.program-wrap'),document.querySelector('.output-toolbar'),document.querySelector('.status-row'),document.getElementById('notice'),document.querySelector('footer'),document.getElementById('settingsButton'),document.getElementById('onAir'),...document.querySelectorAll('#quickCapture select'),...[...document.querySelectorAll('#sourceGrid .source,#switchControls button')].filter(visible)];
 const outside=targets.filter(e=>!inside(e.getBoundingClientRect())).map(e=>e.id||e.className||e.tagName);
 const clipped=[...document.querySelectorAll('#sourceGrid .source')].filter(visible).filter(e=>{const r=e.getBoundingClientRect(),meta=e.querySelector('.source-meta').getBoundingClientRect(),stats=e.querySelector('.source-stats').getBoundingClientRect(),picture=e.querySelector('.source-preview').getBoundingClientRect();return meta.bottom>r.bottom+1||stats.bottom>r.bottom+1||picture.height<20;}).map(e=>e.id);
 const heading=document.querySelector('.program-heading').getBoundingClientRect();for(const control of document.querySelectorAll('#quickCapture select,#onAir')){const r=control.getBoundingClientRect();if(r.left<heading.left-1||r.right>heading.right+1)outside.push(control.id);}
 const page=document.documentElement,preview=document.querySelector('.program-wrap').getBoundingClientRect();
 for(const control of document.querySelectorAll('.view-zoom,.view-pan,.view-zoom input,.view-pan input,#viewLock,#viewReset,#zoomMode')){const r=control.getBoundingClientRect();if(r.left<preview.left-1||r.right>preview.right+1||r.top<preview.top-1||r.bottom>preview.bottom+1)outside.push(control.id||control.className);}
 return {ok:outside.length===0&&clipped.length===0&&page.scrollHeight<=innerHeight+1&&page.scrollWidth<=innerWidth+1&&preview.width>200&&preview.height>100,outside,clipped,viewport:[innerWidth,innerHeight],page:[page.scrollWidth,page.scrollHeight],preview:[preview.width,preview.height]};
})()
