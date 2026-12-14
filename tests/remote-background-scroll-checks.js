(async()=>{
 const $=id=>document.getElementById(id),wait=async test=>{for(let i=0;i<100;i++){if(test())return;await new Promise(r=>setTimeout(r,40));}throw Error('Background gallery did not finish loading.');};
 const cards=()=>[...document.querySelectorAll('#streamingSourceList .streaming-source-grid>button')];
 document.querySelector('[data-streaming-source=media]').click();
 await wait(()=>cards().length===24);
 if(document.querySelector('[data-background-kind=video]').getAttribute('aria-selected')!=='true'||cards().some(b=>!b.dataset.sourceId.startsWith('scroll-video-')))throw Error('Backgrounds did not default to Videos.');
 const list=$('streamingSourceList');
 for(let page=0;cards().length<257&&page<20;page++){const count=cards().length;list.scrollTop=list.scrollHeight;list.dispatchEvent(new Event('scroll'));await wait(()=>cards().length>count);}
 if(cards().length!==257||new Set(cards().map(b=>b.dataset.sourceId)).size!==257||!cards().some(b=>b.dataset.sourceId==='scroll-video-256'))throw Error('Scrolling truncated or duplicated the full video library.');
 document.querySelector('[data-background-kind=image]').click();await wait(()=>cards().length===3&&cards().every(b=>b.dataset.sourceId.startsWith('scroll-image-')));
 document.querySelector('[data-background-kind=color]').click();await wait(()=>cards().length===2&&cards().every(b=>b.dataset.sourceId.startsWith('scroll-color-')));
 if(!document.querySelector('.streaming-color-grid'))throw Error('Color selection palette is missing.');
 document.querySelector('[data-background-kind=video]').click();document.querySelector('[data-background-kind=image]').click();await wait(()=>cards().length===3&&cards().every(b=>b.dataset.sourceId.startsWith('scroll-image-')));
 if(list.querySelector('video'))throw Error('Background browsing created remote video players.');
 window.remoteBackgroundChecks={done:true,ok:true,all257Videos:true,noDuplicates:true,images:true,colors:true,rapidSwitch:true};
})().catch(error=>{window.remoteBackgroundChecks={done:true,ok:false,error:error.message};});
