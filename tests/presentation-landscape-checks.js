'use strict';
(()=>{
 const body=document.body,rotated=innerHeight>innerWidth,mode=document.getElementById('remoteSongControls').hidden?'sermon':'song';
 const visible=selector=>[...document.querySelectorAll(selector)].filter(n=>n.getClientRects().length&&getComputedStyle(n).display!=='none');
 const panels=visible(mode==='song'?'.song-grid>.presentation-panel':'.sermon-grid>.presentation-panel');
 const logicalWidth=Math.max(document.documentElement.clientWidth,innerHeight),logicalHeight=Math.min(document.documentElement.clientWidth,innerHeight);
 const result={ok:true,rotated,mode,width:innerWidth,height:innerHeight,logicalWidth,logicalHeight,visiblePanels:panels.length,errors:remoteErrors};
 result.ok=body.dataset.landscape==='always'&&body.dataset.rotated===String(rotated)&&Math.abs(body.clientWidth-logicalWidth)<=2&&Math.abs(body.clientHeight-logicalHeight)<=2&&panels.length===(mode==='song'||document.getElementById('remoteSermonControls').dataset.content==='powerpoint'?4:3)&&remoteErrors.length===0;
 const rectangle=body.getBoundingClientRect();result.bounds={left:rectangle.left,top:rectangle.top,width:rectangle.width,height:rectangle.height};result.ok=result.ok&&Math.abs(rectangle.left)<=2&&Math.abs(rectangle.top)<=2&&Math.abs(rectangle.width-innerWidth)<=2&&Math.abs(rectangle.height-innerHeight)<=2;
 const commands=mode==='song'?['[data-command=previous]','[data-command=next]','[data-command=clear]']:['[data-sermon=previousPage]','[data-sermon=nextPage]','[data-sermon=clear]'];
 result.navigation=commands.map(selector=>{const b=document.querySelector(selector),r=b.getBoundingClientRect(),x=r.left+r.width/2,y=r.top+r.height/2;return {selector,x,y,visible:x>=0&&x<innerWidth&&y>=0&&y<innerHeight&&document.elementFromPoint(x,y)?.closest('button')===b};});
 result.fixed=body.scrollHeight<=body.clientHeight+2&&body.scrollWidth<=body.clientWidth+2;
 const gesture=new Event('gesturestart',{cancelable:true});document.dispatchEvent(gesture);result.zoomLocked=gesture.defaultPrevented&&document.querySelector('meta[name=viewport]').content.includes('maximum-scale=1');
 result.ok=result.ok&&result.fixed&&result.zoomLocked&&result.navigation.every(n=>n.visible);
 return result;
})();
