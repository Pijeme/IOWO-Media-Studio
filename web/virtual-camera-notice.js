'use strict';
(()=>{
 const KEY='wms.virtualCameraNotice.v0224';
 try{if(localStorage.getItem(KEY)==='seen')return;}catch{}
 const host=window.chrome?.webview;
 const style=document.createElement('style');
 style.textContent=`
#vcamNoticeDialog{width:min(540px,calc(100vw - 32px));max-height:90vh;overflow:auto;padding:22px 24px;background:linear-gradient(180deg,#111b2b 0%,#0b1220 100%);border:1px solid #3b82f6;border-radius:16px;color:#edf3fc;box-shadow:0 24px 64px #000b}
#vcamNoticeDialog::backdrop{background:#02060fcc}
#vcamNoticeDialog .vcam-eyebrow{font-size:11px;font-weight:700;letter-spacing:.14em;text-transform:uppercase;color:#67e4ff;margin-bottom:6px}
#vcamNoticeDialog h2{margin:0;font-size:20px;font-weight:700;color:#fff}
#vcamNoticeDialog .vcam-sub{margin:10px 0 16px;font-size:13px;color:#c2d2e6;line-height:1.55}
#vcamNoticeDialog .vcam-points{list-style:none;margin:0 0 18px;padding:0;display:grid;gap:9px}
#vcamNoticeDialog .vcam-points li{padding:11px 13px;border-radius:10px;background:#101a2a;border:1px solid #243752;font-size:13px;line-height:1.5;color:#dbe7f5}
#vcamNoticeDialog .vcam-points li.is-highlight{background:#122436;border-color:#38bdf8}
#vcamNoticeDialog code{font:600 12px Consolas,monospace;padding:2px 6px;border-radius:5px;background:#091322;color:#7de9ff;border:1px solid #254768}
#vcamNoticeDialog .vcam-actions{display:flex;justify-content:flex-end;gap:10px}
#vcamNoticeDialog .vcam-actions button.primary{padding:10px 20px;font-size:13.5px;background:linear-gradient(90deg,#22d3ee,#8b5cf6);border:0;color:#050b16;font-weight:700;border-radius:8px;cursor:pointer}
`;
 document.head.appendChild(style);
 const dialog=document.createElement('dialog');
 dialog.id='vcamNoticeDialog';
 dialog.setAttribute('aria-labelledby','vcamNoticeTitle');
 dialog.innerHTML=`
  <div class="dialog-heading">
   <div>
    <div class="vcam-eyebrow">Important Update · v0.2.24</div>
    <h2 id="vcamNoticeTitle">Virtual Camera Renamed to WMS Virtual Camera</h2>
   </div>
   <button id="vcamNoticeClose" type="button" aria-label="Close">Close</button>
  </div>
  <p class="vcam-sub">To match <strong>Worship Media Studio</strong> and avoid confusion for volunteers, <code>IOWO Virtual Camera</code> has been renamed to <code>WMS Virtual Camera</code>.</p>
  <ul class="vcam-points">
   <li class="is-highlight"><strong>Restart Recommended:</strong> Please restart your laptop once so Windows, Chrome/Edge, Facebook Live, Zoom, and OBS cleanly refresh the new camera name.</li>
   <li><strong>One-Time Re-Select:</strong> After restarting, if your streaming app shows no video, simply select <code>WMS Virtual Camera</code> in your camera settings.</li>
   <li><strong>Old Name Removed:</strong> The previous <code>IOWO Virtual Camera</code> entry is removed automatically during installation to prevent duplicates.</li>
  </ul>
  <div class="vcam-actions">
   <button id="vcamNoticeOk" type="button" class="primary">Restart Later (Got it)</button>
  </div>
 `;
 document.body.appendChild(dialog);
 let shown=false;
 function markSeen(){try{localStorage.setItem(KEY,'seen');}catch{}}
 function closeDialog(){markSeen();if(dialog.open)dialog.close();}
 dialog.querySelector('#vcamNoticeOk').onclick=closeDialog;
 dialog.querySelector('#vcamNoticeClose').onclick=closeDialog;
 dialog.addEventListener('close',()=>{
  markSeen();
  host?.postMessage({type:'editingSettings',open:!!document.querySelector('dialog[open]')});
 });
 function tryShow(){
  if(shown||dialog.open||document.querySelector('dialog[open]'))return;
  shown=true;
  dialog.showModal();
  host?.postMessage({type:'editingSettings',open:true});
 }
 setTimeout(tryShow,1100);
 new MutationObserver(()=>{if(!shown)setTimeout(tryShow,250);}).observe(document.body,{subtree:true,attributes:true,attributeFilter:['open']});
})();
