'use strict';
(()=>{
 const KEY='wms.rebrandNotice.v0221';
 try{if(localStorage.getItem(KEY)==='seen')return;}catch{}
 const host=window.chrome?.webview;
 const style=document.createElement('style');
 style.textContent=`
#rebrandNoticeDialog{width:min(620px,calc(100vw - 32px));max-height:90vh;overflow:auto;padding:24px 26px;background:linear-gradient(180deg,#111b2b 0%,#0b1220 100%);border:1px solid #355078;border-radius:16px;color:#edf3fc;box-shadow:0 24px 64px #000b}
#rebrandNoticeDialog::backdrop{background:#02060fcc}
#rebrandNoticeDialog .rebrand-eyebrow{font-size:11px;font-weight:700;letter-spacing:.14em;text-transform:uppercase;color:#67e4ff;margin-bottom:6px}
#rebrandNoticeDialog h2{margin:0;font-size:21px;font-weight:700;color:#fff}
#rebrandNoticeDialog .rebrand-sub{margin:8px 0 18px;font-size:13px;color:#b8cae0;line-height:1.5}
#rebrandNoticeDialog .rebrand-compare{display:grid;grid-template-columns:1fr auto 1fr;align-items:center;gap:14px;margin:16px 0 20px;padding:16px;border-radius:12px;background:#080e1a;border:1px solid #243652}
#rebrandNoticeDialog .rebrand-card{display:flex;flex-direction:column;align-items:center;text-align:center;gap:8px;padding:12px 10px;border-radius:10px;background:#0e1726;border:1px solid #22324a}
#rebrandNoticeDialog .rebrand-card.is-new{background:linear-gradient(180deg,#121d33 0%,#0e1629 100%);border-color:#4fb8e8;box-shadow:0 0 20px #38bdf826}
#rebrandNoticeDialog .rebrand-card img{width:76px;height:76px;object-fit:contain;border-radius:14px;display:block}
#rebrandNoticeDialog .rebrand-card .rebrand-tag{font-size:10px;font-weight:700;letter-spacing:.1em;text-transform:uppercase;color:#8fa4bf}
#rebrandNoticeDialog .rebrand-card.is-new .rebrand-tag{color:#67e4ff}
#rebrandNoticeDialog .rebrand-card strong{font-size:14px;color:#fff;line-height:1.3}
#rebrandNoticeDialog .rebrand-arrow{font-size:28px;font-weight:700;background:linear-gradient(90deg,#22d3ee,#a855f7);-webkit-background-clip:text;background-clip:text;color:transparent;user-select:none}
#rebrandNoticeDialog .rebrand-points{list-style:none;margin:0 0 20px;padding:0;display:grid;gap:10px}
#rebrandNoticeDialog .rebrand-points li{padding:11px 13px;border-radius:10px;background:#101a2a;border:1px solid #23344d;font-size:13px;line-height:1.5;color:#d6e3f3}
#rebrandNoticeDialog .rebrand-points li strong{color:#fff}
#rebrandNoticeDialog .rebrand-points li.is-important{background:#122436;border-color:#3b82f6}
#rebrandNoticeDialog .rebrand-points code{font:600 12px Consolas,monospace;padding:2px 6px;border-radius:5px;background:#091322;color:#7de9ff;border:1px solid #254768}
#rebrandNoticeDialog .rebrand-actions{display:flex;justify-content:flex-end;gap:10px;margin-top:8px}
#rebrandNoticeDialog .rebrand-actions button.primary{padding:10px 20px;font-size:14px;background:linear-gradient(90deg,#22d3ee,#8b5cf6);border:0;color:#050b16;font-weight:700}
#rebrandNoticeDialog .rebrand-actions button.primary:hover{filter:brightness(1.08)}
@media(max-width:520px){#rebrandNoticeDialog .rebrand-compare{grid-template-columns:1fr;gap:8px}#rebrandNoticeDialog .rebrand-arrow{transform:rotate(90deg);text-align:center}}
`;
 document.head.appendChild(style);
 const dialog=document.createElement('dialog');
 dialog.id='rebrandNoticeDialog';
 dialog.setAttribute('aria-labelledby','rebrandNoticeTitle');
 dialog.innerHTML=`
  <div class="dialog-heading">
   <div>
    <div class="rebrand-eyebrow">What’s New · Rebrand Update</div>
    <h2 id="rebrandNoticeTitle">IOWO Media Studio is now Worship Media Studio</h2>
   </div>
   <button id="rebrandNoticeClose" type="button" aria-label="Close">Close</button>
  </div>
  <p class="rebrand-sub">Thank you for updating! We refreshed our software name and appearance so any church can use it comfortably — while keeping your setup 100% compatible.</p>
  <div class="rebrand-compare" aria-label="Brand transition from IOWO Media Studio to Worship Media Studio">
   <div class="rebrand-card">
    <span class="rebrand-tag">Previous</span>
    <img src="camera-logo.png" alt="Previous IOWO Media Studio icon">
    <strong>IOWO Media Studio</strong>
   </div>
   <div class="rebrand-arrow" aria-hidden="true">→</div>
   <div class="rebrand-card is-new">
    <span class="rebrand-tag">New</span>
    <img src="wms-icon.png" alt="New Worship Media Studio icon">
    <strong>Worship Media Studio</strong>
   </div>
  </div>
  <ul class="rebrand-points">
   <li><strong>New Look &amp; Shortcut:</strong> Your Desktop shortcut, app icon, splash screen, header logo, and default Standby screen now display <strong>Worship Media Studio</strong>.</li>
   <li class="is-important"><strong>Facebook Live Camera Stays the Same:</strong> In Facebook Live Producer (or OBS), continue selecting <code>IOWO Virtual Camera</code>. We intentionally kept the virtual camera driver name unchanged so your broadcast setup keeps working with no reconfiguration needed.</li>
   <li><strong>Everything Else Is Preserved:</strong> All your songs, worship setlists, offline Bible library, mixer profiles, paired phones, and church account remain exactly as you left them.</li>
  </ul>
  <div class="rebrand-actions">
   <button id="rebrandNoticeOk" type="button" class="primary">Got it — Continue to Studio</button>
  </div>
 `;
 document.body.appendChild(dialog);
 let shown=false;
 function markSeen(){try{localStorage.setItem(KEY,'seen');}catch{}}
 function closeDialog(){markSeen();if(dialog.open)dialog.close();}
 dialog.querySelector('#rebrandNoticeOk').onclick=closeDialog;
 dialog.querySelector('#rebrandNoticeClose').onclick=closeDialog;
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
 setTimeout(tryShow,900);
 new MutationObserver(()=>{if(!shown)setTimeout(tryShow,200);}).observe(document.body,{subtree:true,attributes:true,attributeFilter:['open']});
})();
