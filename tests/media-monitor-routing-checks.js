window.mediaMonitorRoutingChecks={done:false};
(async()=>{
 const checks=[],check=(ok,text)=>{if(!ok)throw Error(text);checks.push(text);},sent=[],messages=[];
 const state={status:'running',outputActive:false,simulated:false,masterMuted:false,profile:{mediaRoute:'broadcast',mix:{master:{mute:false,mediaMute:false}}}};
 class Context{constructor(){this.sampleRate=48000;this.state='running';this.currentTime=0;this.destination={};this.audioWorklet={addModule:async()=>{}};}async resume(){}async close(){}createGain(){return {gain:{value:0,setTargetAtTime(v){this.value=v;}},connect(){return this;}};}createMediaElementSource(){return {connect(){return this;},disconnect(){}};}}
 let worklet;class Worklet{constructor(){worklet=this;this.port={postMessage:m=>messages.push(m)};}connect(){return this;}}
 const fakeWindow={iowoLiveStudio:{state:()=>state},iowoSuite:{visualApi:{snapshot:()=>({settings:{'sermon-media':[]}})}}};
 const api=new Function('window','chrome','document','AudioContext','AudioWorkletNode',mediaAudioSource+';return window.iowoMediaAudio;')(fakeWindow,{webview:{postMessage:m=>sent.push(m)}},{getElementById:()=>null},Context,Worklet);
 const video={paused:false,ended:false,src:'fixture.mp4',getAttribute:()=> 'fixture.mp4'},layer={id:'fixture',source:'fixture',sermonMedia:true,muted:false,playing:true,volume:1};
 await api.prepare();api.sync([{video,layer}]);let gate=messages[messages.length-1];check(gate.enabled,'Live Sermon audio enters the software broadcast mix without an active VB-CABLE output');
 worklet.port.onmessage({data:{buffer:new ArrayBuffer(3840),epoch:gate.epoch}});check(sent.some(m=>m.type==='audioMediaPcm'),'Authorized live-video PCM reaches the native mixer bridge');
 api.sync([]);check(messages[messages.length-1].enabled===false,'Preview playback does not feed phone monitoring or the broadcast mix');
 state.profile.mix.master.mediaMute=true;api.sync([{video,layer}]);check(messages[messages.length-1].enabled===false,'Media mute remains effective without a physical output');
 state.profile.mix.master.mediaMute=false;state.profile.mix.master.mute=true;api.sync([{video,layer}]);check(messages[messages.length-1].enabled===false,'Master mute remains effective');
 state.profile.mix.master.mute=false;state.profile.mediaRoute='off';api.sync([{video,layer}]);check(messages[messages.length-1].enabled===false,'Disabled media routing remains silent');
 state.profile.mediaRoute='local';state.mediaLocalActive=true;api.sync([{video,layer}]);check(messages[messages.length-1].enabled===true,'An explicitly active local-only route remains supported');
 state.profile.mediaRoute='broadcast';state.mediaLocalActive=false;state.status='stopped';api.sync([{video,layer}]);check(messages[messages.length-1].enabled===false,'Stopped audio input is reported rather than silently opening a device');
 window.mediaMonitorRoutingChecks={done:true,ok:true,checks};
})().catch(error=>window.mediaMonitorRoutingChecks={done:true,ok:false,error:error.message,stack:error.stack});
