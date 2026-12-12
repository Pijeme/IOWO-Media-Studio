window.audioPlayerChecks={done:false};
(async()=>{
 const checks=[],check=(ok,text)=>{if(!ok)throw Error(text);checks.push(text);},events=[];
 class Context{constructor(){this.state='suspended';this.currentTime=0;this.destination={output:true};this.audioWorklet={addModule:async path=>events.push(path)};}async resume(){events.push('resume');this.state='running';}async suspend(){this.state='suspended';}createGain(){return {gain:{value:0,setTargetAtTime(value){this.value=value;}},connect:target=>{this.output=target;return target;}};}}
 class Worklet{constructor(context,name,options){this.options=options;this.port={postMessage:message=>events.push(message)};}connect(target){this.target=target;return target;}}
 class Socket{static OPEN=1;constructor(){this.readyState=1;Socket.latest=this;}send(text){this.sent=JSON.parse(text);}close(){this.readyState=3;this.onclose?.();}}
 const fakeWindow={AudioContext:Context},Player=new Function('window','AudioWorkletNode','WebSocket',audioPlayerSource+';return window.IOWOAudioPlayer;')(fakeWindow,Worklet,Socket),phases=[],player=new Player(()=>{},phase=>phases.push(phase));
 await player.start('wss://local.test/signal','approved-test-token');const ws=Socket.latest;ws.onopen();check(ws.sent.role==='audioListen'&&ws.sent.token==='approved-test-token','Listen authenticates the approved monitor stream');
 check(events[0]==='resume'&&events[1]==='audio-worklet.js'&&player.node.options.outputChannelCount[0]===2&&player.context.output===player.context.destination,'A Listen tap resumes audio before worklet loading and routes stereo to the phone output');
 ws.onmessage({data:JSON.stringify({type:'audioApproved'})});ws.onmessage({data:new ArrayBuffer(32)});check(phases.includes('waiting')&&player.phase==='listening'&&player.packets===1,'Monitor status reflects approval and actual incoming audio');
 player.setVolume(.25);check(player.gain.gain.value===.25,'Listening volume controls only the local output gain');player.stop();check(player.phase==='off'&&player.context.state==='suspended'&&player.socket===null,'Stop resets buffered sound, suspends playback and closes the monitor connection');
 await player.start('wss://local.test/signal','approved-test-token');Socket.latest.onclose();check(player.phase==='disconnected'&&player.socket===null,'Connection loss clears active listening instead of leaving a false On indicator');
 await player.start('wss://local.test/signal','revoked-test-token');Socket.latest.onmessage({data:JSON.stringify({type:'unavailable',message:'Approval required'})});check(player.phase==='error'&&player.socket===null,'Revoked monitoring access stops playback and reports the error');
 const cancelled=new Player();let ready;cancelled.prepare=()=>new Promise(resolve=>ready=resolve);const pending=cancelled.start('wss://local.test/signal','cancelled');cancelled.stop();ready();check(await pending===false&&cancelled.socket===null,'Stopping during startup cannot reopen audio later');
 window.audioPlayerChecks={done:true,ok:true,checks};
})().catch(error=>window.audioPlayerChecks={done:true,ok:false,error:error.message,stack:error.stack});
