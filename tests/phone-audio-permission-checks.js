(async()=>{
 let captures=0,stops=0,closes=0,lastOptions,lastNode,reject=false,pending=null;
 const packets=[],stage=document.createElement('div'),track={stop(){stops++;}},stream={getTracks:()=>[track],getAudioTracks:()=>[track]};
 class Context{constructor(){this.audioWorklet={addModule:async()=>{}};this.destination={};}async resume(){}async close(){closes++;}createMediaStreamSource(){return {connect(){}};}}
 class Node{constructor(){this.port={};lastNode=this;}connect(){}disconnect(){}}
 const fakeWindow={AudioContext:Context,addEventListener(){}},fakeDocument={createElement:tag=>document.createElement(tag),getElementById:()=>stage};
 const fakeNavigator={mediaDevices:{getUserMedia:async options=>{captures++;lastOptions=options;if(reject)throw Error('Permission denied');if(pending)return await pending;return stream;}}};
 new Function('window','document','navigator','AudioWorkletNode','socket','WebSocket','send',window.phoneAudioScript)(fakeWindow,fakeDocument,fakeNavigator,Node,{readyState:1,bufferedAmount:0},{OPEN:1},packet=>packets.push(packet));
 const mic=fakeWindow.iowoPhoneAudio,button=stage.querySelector('button'),settle=()=>new Promise(r=>setTimeout(r,20));
 mic.request({enabled:true,session:'first',version:1});if(captures||button.hidden)throw Error('Selecting a phone must request permission without automatically capturing audio.');
 button.click();await settle();if(!mic.state().active||captures!==1||lastOptions.video!==false||lastOptions.audio.autoGainControl!==false)throw Error('Explicit microphone activation or video separation failed.');
 lastNode.port.onmessage({data:new Int16Array(960).buffer});if(packets[0]?.type!=='phoneAudioFrame'||packets[0].session!=='first'||atob(packets[0].pcm).length!==1920)throw Error('Phone PCM packet format/session failed.');
 mic.request({enabled:false,version:2});await settle();if(mic.state().active||!button.hidden||!stops||!closes)throw Error('Releasing the microphone did not stop capture.');
 mic.request({enabled:true,session:'stale',version:1});if(mic.state().requested)throw Error('Out-of-order source request re-enabled a released microphone.');
 mic.request({enabled:true,session:'retry',version:3});reject=true;button.click();await settle();if(mic.state().active||!button.textContent.includes('retry'))throw Error('Permission denial must offer a retry and leave capture stopped.');
 reject=false;let resolve;pending=new Promise(r=>resolve=r);button.click();await settle();mic.disconnect();resolve(stream);await settle();if(mic.state().active||mic.state().requested||!button.hidden||stops<2)throw Error('Late microphone permission after disconnect leaked capture.');
 return {ok:true,explicitPermission:true,videoUnchanged:true,stopAndRetry:true,staleRequestRejected:true,noRealMicrophoneOpened:true};
})().then(result=>window.phonePermissionResult=result).catch(error=>window.phonePermissionResult={ok:false,error:String(error)})
