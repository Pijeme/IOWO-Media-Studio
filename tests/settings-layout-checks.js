(()=>{
 const dialog=document.getElementById('settingsDialog'),panel=[...dialog.querySelectorAll('.settings-panel')].find(p=>!p.hidden),r=dialog.getBoundingClientRect(),p=panel.getBoundingClientRect();
 const rows=[...panel.querySelectorAll('tr')],outside=rows.filter(row=>{const b=row.getBoundingClientRect();return b.bottom>p.bottom+1||b.right>p.right+1||b.top<p.top-1;}).length;
 const footer=dialog.querySelector('.settings-footer').getBoundingClientRect();
 const clipped=[...panel.querySelectorAll('td input,td select,td button')].filter(e=>{const b=e.getBoundingClientRect(),c=e.closest('td').getBoundingClientRect();return b.left<c.left-1||b.right>c.right+1||b.top<c.top-1||b.bottom>c.bottom+1;}).length;
 return {ok:r.left>=0&&r.top>=0&&r.right<=innerWidth+1&&r.bottom<=innerHeight+1&&dialog.scrollHeight<=dialog.clientHeight+1&&panel.scrollHeight<=panel.clientHeight+1&&outside===0&&clipped===0&&footer.bottom<=r.bottom+1,outside,clipped,panel:[panel.clientWidth,panel.clientHeight,panel.scrollWidth,panel.scrollHeight],dialog:[dialog.clientWidth,dialog.clientHeight,dialog.scrollHeight]};
})()
