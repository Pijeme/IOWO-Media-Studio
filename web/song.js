'use strict';
(()=>{
  const byId=id=>document.getElementById(id);
  function workspace(name){
    document.body.dataset.workspace=name;
    byId('songWorkspace').hidden=name!=='song';
    byId('songMode').setAttribute('aria-pressed',String(name==='song'));
    byId('liveMode').setAttribute('aria-pressed',String(name==='live'));
  }
  byId('songMode').onclick=()=>workspace('song');
  byId('liveMode').onclick=()=>workspace('live');
  window.iowoSongWorkspace={workspace};
})();
