'use strict';
// Adjustable church broadcast starting points; never changes faders or hardware.
window.IOWOAudioPresets=(()=>{
 const eq=()=>({bypass:false,highPass:false,highPassHz:80,lowHz:120,lowDb:0,midHz:1200,midDb:0,midQ:1,mid2Hz:3500,mid2Db:0,mid2Q:1,highHz:8000,highDb:0});
 const compressor=()=>({bypass:false,thresholdDb:-26,ratio:3.5,attackMs:8,releaseMs:180,makeupDb:3});
 const gate=()=>({bypass:false,thresholdDb:-55,attackMs:5,holdMs:180,releaseMs:220,rangeDb:-12});
 const entries={
  'Pastor / sermon voice':{eq:{highPass:true,highPassHz:80,lowDb:-2,midHz:300,midDb:-4,mid2Hz:2800,mid2Db:4,highDb:2},compressor:{thresholdDb:-30,ratio:4,releaseMs:200,makeupDb:4}},
  'Lectern microphone':{eq:{highPass:true,highPassHz:100,midHz:250,midDb:-2,mid2Hz:3000,mid2Db:1.5},compressor:{thresholdDb:-20,ratio:3}},
  'Headset / lapel microphone':{eq:{highPass:true,highPassHz:100,lowDb:-1,midHz:400,midDb:-1.5,mid2Hz:2500,mid2Db:1},compressor:{thresholdDb:-20,ratio:2.5}},
  'Male worship vocal':{eq:{highPass:true,highPassHz:80,midHz:300,midDb:-4,mid2Hz:3200,mid2Db:4,highDb:3},compressor:{thresholdDb:-28,ratio:4,makeupDb:4}},
  'Female worship vocal':{eq:{highPass:true,highPassHz:110,midHz:350,midDb:-3.5,mid2Hz:3000,mid2Db:3.5,highDb:3},compressor:{thresholdDb:-28,ratio:4,makeupDb:4}},
  'Choir / congregation':{eq:{highPass:true,highPassHz:100,midHz:350,midDb:-1,highDb:1},compressor:{thresholdDb:-18,ratio:2,attackMs:20,releaseMs:250}},
  'Acoustic guitar':{eq:{highPass:true,highPassHz:90,midHz:250,midDb:-2,highDb:1},compressor:{ratio:2,attackMs:20}},
  'Electric guitar':{eq:{highPass:true,highPassHz:80,midHz:300,midDb:-1,highDb:-1},compressor:{ratio:2,attackMs:20}},
  'Keyboard / piano':{eq:{highPass:true,highPassHz:45,midHz:300,midDb:-1,highDb:.5},compressor:{ratio:2,attackMs:25,releaseMs:250}},
  'Bass guitar':{eq:{lowHz:80,lowDb:1,midHz:250,midDb:-2,mid2Hz:1200,mid2Db:1,highDb:-1},compressor:{ratio:3,attackMs:25,releaseMs:200}},
  'Kick drum':{eq:{lowHz:65,lowDb:2,midHz:350,midDb:-3,mid2Hz:3500,mid2Db:1.5},compressor:{ratio:3,attackMs:25,releaseMs:120},gate:{thresholdDb:-45,rangeDb:-24,holdMs:100,releaseMs:150}},
  'Snare drum':{eq:{highPass:true,highPassHz:90,lowHz:180,lowDb:1,midHz:500,midDb:-2,mid2Hz:4000,mid2Db:1.5},compressor:{ratio:3,attackMs:15,releaseMs:120},gate:{thresholdDb:-45,rangeDb:-18,holdMs:100,releaseMs:180}},
  'Worship track / video playback':{eq:{},compressor:{ratio:1.5,attackMs:30,releaseMs:250}},
  'Voice — clarity / strong':{eq:{highPass:true,highPassHz:85,lowDb:-3,midHz:320,midDb:-6,mid2Hz:3000,mid2Db:6,highDb:4},compressor:{thresholdDb:-32,ratio:5,attackMs:5,releaseMs:160,makeupDb:5}},
  'Worship vocal — warm / strong':{eq:{highPass:true,highPassHz:70,lowDb:2,midHz:400,midDb:-4,mid2Hz:2400,mid2Db:4,highDb:3},compressor:{thresholdDb:-30,ratio:4,attackMs:8,releaseMs:190,makeupDb:5}},
  'Broadcast master — gentle':{eq:{lowHz:100,lowDb:-.5,midHz:300,midDb:-.5,highDb:.5},compressor:{thresholdDb:-12,ratio:1.5,attackMs:30,releaseMs:250}}
 };
 const channelFx={
  'Dry / FX off':{reverbSendDb:-90,delaySendDb:-90},
  'Reverb — Gentle send':{reverbSendDb:-8,delaySendDb:-90},
  'Reverb — Worship vocal send':{reverbSendDb:-3,delaySendDb:-90},
  'Reverb — Deep hall send':{reverbSendDb:0,delaySendDb:-90},
  'Delay — Gentle send':{reverbSendDb:-90,delaySendDb:-7},
  'Reverb + Delay — Worship send':{reverbSendDb:-3,delaySendDb:-7}
 };
 const masterFx={
  'Dry / FX off':{reverbReturnDb:-90,delayReturnDb:-90,echoMs:350,echoFeedback:.25,reverbDecay:2.2,reverbDamping:.35},
  'Reverb — Gentle ambience':{reverbReturnDb:-8,delayReturnDb:-90,echoMs:350,echoFeedback:.25,reverbDecay:1.3,reverbDamping:.5},
  'Reverb — Worship ambience':{reverbReturnDb:-2,delayReturnDb:-90,echoMs:350,echoFeedback:.25,reverbDecay:2.6,reverbDamping:.35},
  'Reverb — Deep hall':{reverbReturnDb:0,delayReturnDb:-90,echoMs:350,echoFeedback:.25,reverbDecay:4.2,reverbDamping:.25},
  'Delay — Short echo · 140 ms':{reverbReturnDb:-90,delayReturnDb:-6,echoMs:140,echoFeedback:.18,reverbDecay:2.2,reverbDamping:.35},
  'Delay — Worship echo · 350 ms':{reverbReturnDb:-90,delayReturnDb:-4,echoMs:350,echoFeedback:.32,reverbDecay:2.2,reverbDamping:.35},
  'Reverb + Delay — Worship':{reverbReturnDb:-3,delayReturnDb:-7,echoMs:350,echoFeedback:.28,reverbDecay:2.8,reverbDamping:.35}
 };
 function table(kind,scope){return kind==='effects'?(scope==='master'?masterFx:channelFx):entries;}
 function keys(kind,scope){return kind==='effects'?Object.keys((scope==='master'?masterFx:channelFx)['Dry / FX off']):Object.keys(({eq,compressor,gate})[kind]());}
 function signature(kind,value,scope){return JSON.stringify(keys(kind,scope).map(key=>[key,value[key]]));}
 function names(kind='eq',scope='channel'){return Object.keys(table(kind,scope));}
 function describe(kind,value,scope='channel'){
  const name=value?.[kind==='effects'?'effectsPresetName':'presetName']||'',saved=value?.[kind==='effects'?'effectsPresetSignature':'presetSignature']||'';
  const modified=!!name&&saved!==signature(kind,value,scope);
  return {name,modified,label:name?(name+(modified?' (modified)':'')):'Custom / no preset'};
 }
 function create(kind,name,scope='channel'){
  const presets=table(kind,scope);if(!presets[name]||!['eq','compressor','gate','effects'].includes(kind))throw Error('Unknown church processing preset.');
  const value=kind==='effects'?{...presets[name]}:Object.assign(({eq,compressor,gate})[kind](),presets[name][kind]||{});
  value[kind==='effects'?'effectsPresetName':'presetName']=name;
  value[kind==='effects'?'effectsPresetSignature':'presetSignature']=signature(kind,value,scope);
  return value;
 }
 return {names,create,describe};
})();
