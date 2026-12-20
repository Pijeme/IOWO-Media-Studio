(()=>{
 const L=iowoLiveStudio,A=iowoMediaAudio,$=id=>document.getElementById(id),original=L.state;
 try{
  const state=original(),controlled={...state,status:'stopped',simulated:false,profile:{...state.profile,mediaRoute:'broadcast'}};L.state=()=>controlled;
  if(!A.warnIfUnavailable()||!$('mediaAudioWarning')?.open)throw Error('Missing audio source did not open the media warning.');
  A.warnIfUnavailable();if(document.querySelectorAll('#mediaAudioWarning').length!==1)throw Error('Repeated warning duplicated the dialog.');
  $('mediaWarningMixer').click();if($('mediaAudioWarning').open||document.body.dataset.workspace!=='live'||L.tab()!=='mixer'||controlled.status!=='stopped')throw Error('Open Mixer did not navigate safely without starting an audio device.');
  controlled.status='running';if(A.warnIfUnavailable())throw Error('Media-only software monitoring was incorrectly treated as disconnected.');
  controlled.status='stopped';controlled.profile.mediaRoute='both';controlled.mediaLocalActive=true;if(A.warnIfUnavailable())throw Error('Working local sound with Both routing incorrectly prompted a disconnected warning.');
  controlled.status='stopped';controlled.profile.mediaRoute='off';if(A.warnIfUnavailable())throw Error('Intentionally silent media routing prompted a warning.');
  window.mediaAudioWarningChecks={ok:true,warning:true,mixerShortcut:true,noDeviceActivation:true,runningMediaAllowed:true};
 }finally{L.state=original;iowoSongWorkspace.workspace('sermon');}
})();
