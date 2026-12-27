'use strict';
(async()=>{
 const checks=[],$=id=>document.getElementById(id),cards=()=>[...$('onlineBackgroundGrid').children],
  check=(ok,label)=>{if(!ok)throw Error(label);checks.push(label);},
  wait=async(fn)=>{for(let n=0;n<100;n++){if(fn())return;await new Promise(resolve=>setTimeout(resolve,30));}throw Error('Download catalogue did not update');};
 try{
  iowoVisuals.setTab('backgrounds');$('downloadBackgrounds').click();await wait(()=>cards().length===2);
  check($('backgroundDownloadDialog').open,'Download opens the catalogue');
  check(cards()[0].querySelector('.background-download-badge').textContent==='\u2713 Downloaded','Existing downloads show a prominent checkmark and Downloaded label');
  check(cards()[1].querySelector('.background-download-badge').textContent==='Not downloaded','Videos not available locally have an explicit Not downloaded label');
  check(cards()[0].querySelector('input').disabled&&!cards()[1].querySelector('input').disabled,'Already downloaded videos cannot be selected for duplicate downloads');
  check($('backgroundCatalogInfo').textContent.startsWith('1 downloaded · 1 not downloaded'),'Catalogue summary counts both statuses');
  $('selectAllOnlineBackgrounds').click();check($('startBackgroundDownloads').textContent.includes('(1)'),'Select all selects only videos that need downloading');
  $('onlineBackgroundSearch').value='Golden';$('onlineBackgroundSearch').dispatchEvent(new Event('input'));
  check(cards().length===1&&cards()[0].classList.contains('downloaded'),'Searching preserves the downloaded status');
  $('onlineBackgroundSearch').value='';$('onlineBackgroundSearch').dispatchEvent(new Event('input'));$('startBackgroundDownloads').click();
  await wait(()=>$('backgroundCatalogInfo').textContent.startsWith('2 downloaded'));
  check(cards().every(card=>card.classList.contains('downloaded')),'Completed downloads refresh their indicators automatically');
  check($('startBackgroundDownloads').disabled&&$('startBackgroundDownloads').textContent.includes('(0)'),'Completed downloads are cleared from selection');
  chrome.webview.postMessage({type:'downloadTestMissing'});await wait(()=>$('backgroundCatalogInfo').textContent.startsWith('1 downloaded'));
  check(cards()[1].querySelector('.background-download-badge').textContent==='Not downloaded'&&!cards()[1].querySelector('input').disabled,'A refreshed missing download becomes available to download again');
  const badge=cards()[0].querySelector('.background-download-badge'),bounds=badge.getBoundingClientRect();check(bounds.width>80&&bounds.height>=20,'The status is visibly sized within the real download dialog');
  chrome.webview.postMessage({type:'downloadIndicatorChecks',ok:true,checks});
 }catch(error){chrome.webview.postMessage({type:'downloadIndicatorChecks',ok:false,checks,error:error.stack||String(error)});}
})();
