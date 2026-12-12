(()=>{
 const $=id=>document.getElementById(id),check=(ok,label)=>{if(!ok)throw Error(label);};
 check($('settingsDialog').open&&!$('panel-remotes').hidden&&$('tab-remotes').textContent==='Phone & tablet control','Shortcut opens the named device control panel');
 check(controlRequests.some(m=>m.type==='suiteRemoteDevices'),'Opening controls requests the current device list');
 check(document.querySelectorAll('[data-control-role]').length===3&&!$('remoteRole'),'All three control choices are visible without a dropdown');
 const presentation=document.querySelector('[data-control-role=presentation]'),rows=presentation.querySelectorAll('.control-device');
 check(rows.length===2&&rows[0].querySelector('strong').textContent==='Alice phone <img>'&&!presentation.querySelector('img'),'Device names render as text without interpreting markup');
 check(rows[0].textContent.includes('Connected')&&rows[1].textContent.includes('Offline · remembered')&&presentation.querySelector('.control-device-summary').textContent==='1 connected · 2 paired','Connected and remembered devices have distinct status and counts');
 for(const card of document.querySelectorAll('[data-control-role]'))card.querySelector('button').click();
 check(controlRequests.filter(m=>m.type==='suiteRemoteLink').map(m=>m.role).join(',')==='presentation,facebook,led','Each pairing button requests its own role');
 window.confirm=()=>false;rows[0].querySelector('button').click();check(!controlRequests.some(m=>m.type==='suiteRemoteRevoke'),'Cancelling Remove access preserves permissions');
 window.confirm=()=>true;rows[0].querySelector('button').click();const removed=controlRequests.filter(m=>m.type==='suiteRemoteRevoke');check(removed.length===1&&removed[0].id==='alice','Remove access targets only the selected device identifier');
 check(rows[1].querySelector('button').textContent==='Remove access'&&rows[0].querySelector('small').textContent.includes('Last connected:'),'Offline devices also have removal and connection details');
 return 'Phone/tablet role choices, live device details, safe names, pairing and individual removal: PASS';
})();
