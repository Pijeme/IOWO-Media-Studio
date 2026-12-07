'use strict';
// Conservative starting points for a church broadcast, never changes faders or hardware.
window.IOWOAudioPresets=(()=>{
 const eq=()=>({bypass:false,highPass:false,highPassHz:80,lowHz:120,lowDb:0,midHz:1200,midDb:0,midQ:1,mid2Hz:3500,mid2Db:0,mid2Q:1,highHz:8000,highDb:0});
 const compressor=()=>({bypass:false,thresholdDb:-18,ratio:2.5,attackMs:10,releaseMs:180,makeupDb:0});
 const gate=()=>({bypass:false,thresholdDb:-55,attackMs:5,holdMs:180,releaseMs:220,rangeDb:-12});
 const entries={
  'Pastor / sermon voice':{eq:{highPass:true,highPassHz:80,lowDb:-1,midHz:300,midDb:-2,mid2Hz:2800,mid2Db:2},compressor:{thresholdDb:-20,ratio:3,releaseMs:200}},
  'Lectern microphone':{eq:{highPass:true,highPassHz:100,midHz:250,midDb:-2,mid2Hz:3000,mid2Db:1.5},compressor:{thresholdDb:-20,ratio:3}},
  'Headset / lapel microphone':{eq:{highPass:true,highPassHz:100,lowDb:-1,midHz:400,midDb:-1.5,mid2Hz:2500,mid2Db:1},compressor:{thresholdDb:-20,ratio:2.5}},
  'Male worship vocal':{eq:{highPass:true,highPassHz:80,midHz:300,midDb:-2,mid2Hz:3200,mid2Db:1.5,highDb:1}},
  'Female worship vocal':{eq:{highPass:true,highPassHz:110,midHz:350,midDb:-1.5,mid2Hz:3000,mid2Db:1,highDb:1}},
  'Choir / congregation':{eq:{highPass:true,highPassHz:100,midHz:350,midDb:-1,highDb:1},compressor:{thresholdDb:-18,ratio:2,attackMs:20,releaseMs:250}},
  'Acoustic guitar':{eq:{highPass:true,highPassHz:90,midHz:250,midDb:-2,highDb:1},compressor:{ratio:2,attackMs:20}},
  'Electric guitar':{eq:{highPass:true,highPassHz:80,midHz:300,midDb:-1,highDb:-1},compressor:{ratio:2,attackMs:20}},
  'Keyboard / piano':{eq:{highPass:true,highPassHz:45,midHz:300,midDb:-1,highDb:.5},compressor:{ratio:2,attackMs:25,releaseMs:250}},
  'Bass guitar':{eq:{lowHz:80,lowDb:1,midHz:250,midDb:-2,mid2Hz:1200,mid2Db:1,highDb:-1},compressor:{ratio:3,attackMs:25,releaseMs:200}},
  'Kick drum':{eq:{lowHz:65,lowDb:2,midHz:350,midDb:-3,mid2Hz:3500,mid2Db:1.5},compressor:{ratio:3,attackMs:25,releaseMs:120},gate:{thresholdDb:-45,rangeDb:-24,holdMs:100,releaseMs:150}},
  'Snare drum':{eq:{highPass:true,highPassHz:90,lowHz:180,lowDb:1,midHz:500,midDb:-2,mid2Hz:4000,mid2Db:1.5},compressor:{ratio:3,attackMs:15,releaseMs:120},gate:{thresholdDb:-45,rangeDb:-18,holdMs:100,releaseMs:180}},
  'Worship track / video playback':{eq:{},compressor:{ratio:1.5,attackMs:30,releaseMs:250}},
  'Broadcast master — gentle':{eq:{lowHz:100,lowDb:-.5,midHz:300,midDb:-.5,highDb:.5},compressor:{thresholdDb:-12,ratio:1.5,attackMs:30,releaseMs:250}}
 };
 return {names:()=>Object.keys(entries),create:(kind,name)=>{if(!entries[name]||!['eq','compressor','gate'].includes(kind))throw Error('Unknown church processing preset.');return Object.assign(({eq,compressor,gate})[kind](),entries[name][kind]||{});}};
})();
