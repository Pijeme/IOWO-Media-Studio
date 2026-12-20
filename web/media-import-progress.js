'use strict';
(()=>{
 const $=id=>document.getElementById(id),host=chrome.webview,center=$('studioFooterStatus');if(!center)return;
 const panel=document.createElement('div');panel.id='mediaImportFooter';panel.hidden=true;panel.setAttribute('role','status');panel.setAttribute('aria-label','Media import progress');
 panel.innerHTML='<div class="media-import-file-row"><strong id="mediaImportFile"></strong><span id="mediaImportCount"></span><button id="mediaImportCancel" type="button">Cancel</button><button id="mediaImportDismiss" type="button" aria-label="Dismiss import result" hidden>×</button></div><div class="media-import-step-row"><span id="mediaImportStage"></span><span id="mediaImportPercent"></span><span id="mediaImportElapsed"></span></div><progress id="mediaImportBar" max="100" aria-label="Current import step progress"></progress>';
 center.prepend(panel);
 const labels={checking:'Checking format',reading:'Reading file',copying:'Copying file',converting:'Converting for playback',finalizing:'Finalizing playback copy',reusing:'Reusing prepared copy',thumbnail:'Creating thumbnail',ready:'File ready',skipped:'File skipped','exceeds-8k':'Video exceeds the 8K input limit','decoder-needed':'Decoder needed',failed:'Conversion failed',unavailable:'File unavailable'};
 let running=false,progress=null,received=0;
 function elapsed(){if(running)$('mediaImportElapsed').textContent=((progress?.elapsedSeconds||0)+Math.floor((performance.now()-received)/1000))+'s';}
 function receive(message){
  if(message.type!=='sermonMediaImport'||!message.running&&!running)return;
  panel.hidden=false;center.classList.add('media-import-visible');
  if(message.running){
   if(!running){progress=null;received=performance.now();$('mediaImportFile').textContent='Finding media files…';$('mediaImportCount').textContent='';$('mediaImportStage').textContent=message.message||'Reading folder';$('mediaImportPercent').textContent='';$('mediaImportBar').removeAttribute('value');}
   running=true;$('mediaImportCancel').hidden=false;$('mediaImportCancel').disabled=false;$('mediaImportCancel').textContent='Cancel';$('mediaImportDismiss').hidden=true;
   if(message.progress){progress=message.progress;received=performance.now();$('mediaImportFile').textContent=progress.file;$('mediaImportFile').title=progress.file;$('mediaImportCount').textContent=progress.index+' / '+progress.total+' · '+(message.ready??progress.ready??0)+' ready';$('mediaImportStage').textContent=labels[progress.stage]||progress.stage;
    const percent=progress.percent;if(typeof percent==='number'&&Number.isFinite(percent)){$('mediaImportBar').value=percent;$('mediaImportPercent').textContent=Math.floor(percent)+'%';}else{$('mediaImportBar').removeAttribute('value');$('mediaImportPercent').textContent='';}
   }elapsed();
  }else{
   running=false;$('mediaImportFile').textContent=message.status==='cancelled'?'Import cancelled':message.status==='error'?'Import stopped':'Import complete';$('mediaImportFile').title=message.message;$('mediaImportStage').textContent=message.message;$('mediaImportCancel').hidden=true;$('mediaImportDismiss').hidden=false;$('mediaImportElapsed').textContent='';
   $('mediaImportBar').hidden=message.status!=='complete';$('mediaImportPercent').textContent=message.status==='complete'?'100%':'';if(message.status==='complete')$('mediaImportBar').value=100;
  }
  if(running)$('mediaImportBar').hidden=false;
 }
 host.addEventListener('message',event=>receive(event.data));
 $('mediaImportCancel').onclick=()=>{$('mediaImportCancel').disabled=true;$('mediaImportCancel').textContent='Cancelling…';host.postMessage({type:'mediaCancel'});};
 $('mediaImportDismiss').onclick=()=>{panel.hidden=true;center.classList.remove('media-import-visible');};
 setInterval(elapsed,250);
})();
