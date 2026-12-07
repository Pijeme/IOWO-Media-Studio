(()=>{
 const checks=[],check=(ok,label)=>{checks.push({ok:!!ok,label});if(!ok)throw Error(label);};
 try{
  const root=document.documentElement,workspace=document.getElementById('sermonWorkspace'),rect=workspace.getBoundingClientRect(),columns=[...document.querySelectorAll('.sermon-column')].filter(c=>!c.hidden);
  check(!workspace.hidden&&document.body.dataset.workspace==='sermon','Sermon workspace is visible');
  check(root.scrollHeight<=innerHeight+1&&root.scrollWidth<=innerWidth+1,'The desktop has no page scrolling');
  check(rect.top>=0&&rect.bottom<=innerHeight&&rect.width>0,'The whole lower workspace fits inside the window');
  check(columns.length===(iowoSermonDesign.tab()==='powerpoint'&&document.getElementById('presentationShowVerseList').checked?4:3)&&columns.every(c=>{const r=c.getBoundingClientRect();return r.width>100&&r.height>100&&r.left>=rect.left-1&&r.right<=rect.right+1&&r.bottom<=rect.bottom+1;}),'The consolidated Bible workspace fits without a separate chapter/verse column');
  const preview=document.querySelector('.monitor-preview').getBoundingClientRect(),live=document.querySelector('.monitor-live').getBoundingClientRect();check(preview.width>100&&live.width>100&&preview.height>60&&live.height>60,'The shared Preview and Live monitors keep their working orientation');
  return {ok:true,checks};
 }catch(error){return {ok:false,error:error.message,checks};}
})()
