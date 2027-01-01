'use strict';
// Adjustable church broadcast starting points; never changes faders or hardware.
window.IOWOAudioPresets=(()=>{
 const eq=()=>({bypass:false,highPass:false,highPassHz:80,lowHz:120,lowDb:0,midHz:1200,midDb:0,midQ:1,mid2Hz:3500,mid2Db:0,mid2Q:1,highHz:8000,highDb:0});
 const compressor=()=>({bypass:false,thresholdDb:-26,ratio:3.5,attackMs:8,releaseMs:180,makeupDb:3});
 const gate=()=>({bypass:false,thresholdDb:-55,attackMs:5,holdMs:180,releaseMs:220,rangeDb:-12});
 const entries={
  'Pastor — Warm & Clear':{eq:{highPass:true,highPassHz:85,lowHz:110,lowDb:-1.5,midHz:280,midDb:-3.5,midQ:1.4,mid2Hz:3000,mid2Db:3.5,mid2Q:1.1,highHz:9000,highDb:2},compressor:{thresholdDb:-26,ratio:3.5,attackMs:8,releaseMs:180,makeupDb:3.5}},
  'Pastor — Strong Broadcast':{eq:{highPass:true,highPassHz:95,lowHz:110,lowDb:-2.5,midHz:300,midDb:-5,midQ:1.5,mid2Hz:2900,mid2Db:5,mid2Q:1.2,highHz:8500,highDb:3},compressor:{thresholdDb:-30,ratio:4.5,attackMs:6,releaseMs:160,makeupDb:4.5}},
  'Pulpit / Lectern Mic':{eq:{highPass:true,highPassHz:110,lowHz:120,lowDb:-1,midHz:320,midDb:-3,midQ:1.6,mid2Hz:3200,mid2Db:2.5,mid2Q:1.2,highHz:9000,highDb:1.5},compressor:{thresholdDb:-24,ratio:3,attackMs:10,releaseMs:190,makeupDb:2.5}},
  'Lapel / Headset Mic':{eq:{highPass:true,highPassHz:115,lowHz:130,lowDb:-1.5,midHz:380,midDb:-2.5,midQ:1.6,mid2Hz:2800,mid2Db:2,mid2Q:1.1,highHz:8000,highDb:1},compressor:{thresholdDb:-24,ratio:3,attackMs:8,releaseMs:170,makeupDb:2.5}},
  'Worship Lead — Male':{eq:{highPass:true,highPassHz:85,lowHz:110,lowDb:1,midHz:280,midDb:-3.5,midQ:1.5,mid2Hz:3100,mid2Db:3.5,mid2Q:1.1,highHz:9500,highDb:3},compressor:{thresholdDb:-28,ratio:4,attackMs:8,releaseMs:180,makeupDb:4}},
  'Worship Lead — Female':{eq:{highPass:true,highPassHz:115,lowHz:120,lowDb:0,midHz:340,midDb:-3,midQ:1.5,mid2Hz:2900,mid2Db:3,mid2Q:1.1,highHz:9500,highDb:3.5},compressor:{thresholdDb:-28,ratio:4,attackMs:8,releaseMs:180,makeupDb:4}},
  'Backing Vocal — Male':{eq:{highPass:true,highPassHz:100,lowHz:120,lowDb:-0.5,midHz:290,midDb:-3,midQ:1.5,mid2Hz:2600,mid2Db:-1,mid2Q:1.2,highHz:9000,highDb:1.8},compressor:{thresholdDb:-23,ratio:2.8,attackMs:12,releaseMs:200,makeupDb:2.5}},
  'Backing Vocal — Female':{eq:{highPass:true,highPassHz:135,lowHz:130,lowDb:-1,midHz:360,midDb:-2.5,midQ:1.5,mid2Hz:2700,mid2Db:-1.5,mid2Q:1.2,highHz:9500,highDb:2.5},compressor:{thresholdDb:-23,ratio:2.8,attackMs:12,releaseMs:200,makeupDb:2.5}},
  'Backing Vocals / Choir':{eq:{highPass:true,highPassHz:110,lowHz:120,lowDb:-1,midHz:350,midDb:-2,midQ:1.4,mid2Hz:2500,mid2Db:-1.5,mid2Q:1.2,highHz:8500,highDb:2},compressor:{thresholdDb:-22,ratio:2.5,attackMs:15,releaseMs:220,makeupDb:2}},
  'Acoustic Guitar — Worship':{eq:{highPass:true,highPassHz:95,lowHz:120,lowDb:-1,midHz:220,midDb:-3,midQ:1.6,mid2Hz:3500,mid2Db:1.5,mid2Q:1.0,highHz:8500,highDb:2.5},compressor:{thresholdDb:-22,ratio:2.5,attackMs:18,releaseMs:180,makeupDb:2}},
  'Electric Guitar — Ambient':{eq:{highPass:true,highPassHz:90,lowHz:120,lowDb:0,midHz:350,midDb:-2,midQ:1.3,mid2Hz:2600,mid2Db:1,mid2Q:1.0,highHz:7500,highDb:-1.5},compressor:{thresholdDb:-22,ratio:2.5,attackMs:20,releaseMs:200,makeupDb:1.5}},
  'Keys / Worship Pad':{eq:{highPass:true,highPassHz:55,lowHz:100,lowDb:1,midHz:300,midDb:-2,midQ:1.2,mid2Hz:2800,mid2Db:-1,mid2Q:1.0,highHz:9500,highDb:1.5},compressor:{thresholdDb:-20,ratio:2,attackMs:25,releaseMs:240,makeupDb:1}},
  'Bass Guitar — Tight Low End':{eq:{highPass:true,highPassHz:38,lowHz:80,lowDb:2,midHz:240,midDb:-2.5,midQ:1.5,mid2Hz:900,mid2Db:2,mid2Q:1.2,highHz:6000,highDb:-1.5},compressor:{thresholdDb:-24,ratio:4,attackMs:20,releaseMs:180,makeupDb:3}},
  'Drum Kit — Full Bus / Group':{eq:{highPass:true,highPassHz:35,lowHz:65,lowDb:1.5,midHz:350,midDb:-2,midQ:1.4,mid2Hz:3500,mid2Db:1.5,mid2Q:1.1,highHz:10000,highDb:1.5},compressor:{thresholdDb:-20,ratio:3,attackMs:20,releaseMs:140,makeupDb:2}},
  'Kick Drum — Punchy Worship':{eq:{highPass:true,highPassHz:35,lowHz:62,lowDb:3,midHz:340,midDb:-4.5,midQ:1.8,mid2Hz:3500,mid2Db:2.5,mid2Q:1.4,highHz:8000,highDb:0},compressor:{thresholdDb:-22,ratio:3.5,attackMs:22,releaseMs:110,makeupDb:2.5},gate:{thresholdDb:-42,attackMs:2,holdMs:90,releaseMs:140,rangeDb:-26}},
  'Kick Drum — Deep Sub / Modern':{eq:{highPass:true,highPassHz:30,lowHz:52,lowDb:4,midHz:280,midDb:-5,midQ:1.8,mid2Hz:4000,mid2Db:2,mid2Q:1.4,highHz:8500,highDb:0},compressor:{thresholdDb:-24,ratio:4,attackMs:18,releaseMs:120,makeupDb:3},gate:{thresholdDb:-44,attackMs:2,holdMs:100,releaseMs:160,rangeDb:-28}},
  'Kick Drum — Acoustic / Natural':{eq:{highPass:true,highPassHz:40,lowHz:75,lowDb:2,midHz:380,midDb:-2.5,midQ:1.5,mid2Hz:2800,mid2Db:1,mid2Q:1.2,highHz:7500,highDb:0},compressor:{thresholdDb:-20,ratio:2.5,attackMs:25,releaseMs:130,makeupDb:1.5},gate:{thresholdDb:-48,attackMs:3,holdMs:110,releaseMs:180,rangeDb:-18}},
  'Snare Drum — Crisp Top':{eq:{highPass:true,highPassHz:95,lowHz:190,lowDb:2,midHz:500,midDb:-3,midQ:1.8,mid2Hz:4000,mid2Db:2.5,mid2Q:1.2,highHz:9000,highDb:1.5},compressor:{thresholdDb:-22,ratio:3.5,attackMs:14,releaseMs:120,makeupDb:2.5},gate:{thresholdDb:-42,attackMs:2,holdMs:90,releaseMs:160,rangeDb:-20}},
  'Snare Drum — Warm / Fat':{eq:{highPass:true,highPassHz:85,lowHz:175,lowDb:3,midHz:450,midDb:-2.5,midQ:1.6,mid2Hz:3200,mid2Db:1.5,mid2Q:1.1,highHz:8500,highDb:1},compressor:{thresholdDb:-22,ratio:3,attackMs:18,releaseMs:140,makeupDb:2},gate:{thresholdDb:-44,attackMs:2,holdMs:100,releaseMs:180,rangeDb:-18}},
  'Snare Drum — Gospel / Tight Crack':{eq:{highPass:true,highPassHz:110,lowHz:210,lowDb:2.5,midHz:580,midDb:-4,midQ:2.0,mid2Hz:4600,mid2Db:3.5,mid2Q:1.3,highHz:9500,highDb:2.5},compressor:{thresholdDb:-24,ratio:4.5,attackMs:10,releaseMs:100,makeupDb:3.5},gate:{thresholdDb:-40,attackMs:1.5,holdMs:75,releaseMs:130,rangeDb:-24}},
  'Tom 1 — High Tom (Punchy)':{eq:{highPass:true,highPassHz:90,lowHz:140,lowDb:2.5,midHz:480,midDb:-4,midQ:1.8,mid2Hz:4500,mid2Db:2.5,mid2Q:1.2,highHz:9000,highDb:0},compressor:{thresholdDb:-22,ratio:3,attackMs:18,releaseMs:150,makeupDb:2},gate:{thresholdDb:-44,attackMs:2,holdMs:110,releaseMs:200,rangeDb:-24}},
  'Tom 1 — High Tom (Warm / Round)':{eq:{highPass:true,highPassHz:80,lowHz:135,lowDb:3.5,midHz:460,midDb:-2.5,midQ:1.5,mid2Hz:3600,mid2Db:1,mid2Q:1.1,highHz:8500,highDb:-.5},compressor:{thresholdDb:-20,ratio:2.5,attackMs:22,releaseMs:170,makeupDb:1.5},gate:{thresholdDb:-46,attackMs:2.5,holdMs:130,releaseMs:230,rangeDb:-20}},
  'Tom 1 — High Tom (Attack / Rock)':{eq:{highPass:true,highPassHz:95,lowHz:145,lowDb:3,midHz:520,midDb:-5.5,midQ:2.0,mid2Hz:5000,mid2Db:4,mid2Q:1.3,highHz:9500,highDb:1},compressor:{thresholdDb:-24,ratio:4,attackMs:14,releaseMs:130,makeupDb:3},gate:{thresholdDb:-42,attackMs:1.5,holdMs:95,releaseMs:175,rangeDb:-26}},
  'Tom 2 — Mid Tom (Punchy)':{eq:{highPass:true,highPassHz:70,lowHz:105,lowDb:2.5,midHz:420,midDb:-4,midQ:1.8,mid2Hz:4000,mid2Db:2,mid2Q:1.2,highHz:8500,highDb:0},compressor:{thresholdDb:-22,ratio:3,attackMs:20,releaseMs:160,makeupDb:2},gate:{thresholdDb:-44,attackMs:2,holdMs:130,releaseMs:240,rangeDb:-24}},
  'Tom 2 — Mid Tom (Warm / Round)':{eq:{highPass:true,highPassHz:65,lowHz:100,lowDb:3.5,midHz:400,midDb:-2.5,midQ:1.5,mid2Hz:3200,mid2Db:1,mid2Q:1.1,highHz:8000,highDb:-.5},compressor:{thresholdDb:-20,ratio:2.5,attackMs:24,releaseMs:190,makeupDb:1.5},gate:{thresholdDb:-46,attackMs:2.5,holdMs:150,releaseMs:270,rangeDb:-20}},
  'Tom 2 — Mid Tom (Attack / Rock)':{eq:{highPass:true,highPassHz:75,lowHz:110,lowDb:3,midHz:440,midDb:-5.5,midQ:2.0,mid2Hz:4500,mid2Db:3.5,mid2Q:1.3,highHz:9000,highDb:1},compressor:{thresholdDb:-24,ratio:4,attackMs:15,releaseMs:140,makeupDb:3},gate:{thresholdDb:-42,attackMs:1.5,holdMs:115,releaseMs:210,rangeDb:-26}},
  'Tom 3 — Floor Tom (Deep Punch)':{eq:{highPass:true,highPassHz:48,lowHz:75,lowDb:3,midHz:320,midDb:-4.5,midQ:1.8,mid2Hz:3500,mid2Db:2,mid2Q:1.2,highHz:8000,highDb:0},compressor:{thresholdDb:-22,ratio:3.5,attackMs:22,releaseMs:180,makeupDb:2.5},gate:{thresholdDb:-44,attackMs:2,holdMs:160,releaseMs:300,rangeDb:-24}},
  'Tom 3 — Floor Tom (Warm / Round)':{eq:{highPass:true,highPassHz:45,lowHz:72,lowDb:3.5,midHz:300,midDb:-3,midQ:1.5,mid2Hz:2800,mid2Db:1,mid2Q:1.1,highHz:7500,highDb:-.5},compressor:{thresholdDb:-20,ratio:2.5,attackMs:25,releaseMs:220,makeupDb:1.5},gate:{thresholdDb:-46,attackMs:2.5,holdMs:190,releaseMs:340,rangeDb:-20}},
  'Tom 3 — Floor Tom (Thunder / Modern)':{eq:{highPass:true,highPassHz:42,lowHz:68,lowDb:4.5,midHz:340,midDb:-6,midQ:2.0,mid2Hz:4000,mid2Db:3.5,mid2Q:1.3,highHz:8500,highDb:1},compressor:{thresholdDb:-24,ratio:4,attackMs:18,releaseMs:160,makeupDb:3},gate:{thresholdDb:-42,attackMs:1.5,holdMs:140,releaseMs:260,rangeDb:-26}},
  'Hi-Hat — Clean & Crisp':{eq:{highPass:true,highPassHz:300,lowHz:400,lowDb:-2,midHz:550,midDb:-3,midQ:1.5,mid2Hz:3200,mid2Db:-1.5,mid2Q:1.4,highHz:10000,highDb:2},compressor:{thresholdDb:-20,ratio:2,attackMs:10,releaseMs:120,makeupDb:1}},
  'Cymbals / Ride — Smooth':{eq:{highPass:true,highPassHz:250,lowHz:350,lowDb:-1.5,midHz:500,midDb:-2.5,midQ:1.4,mid2Hz:3500,mid2Db:-2,mid2Q:1.4,highHz:10000,highDb:1.5},compressor:{thresholdDb:-20,ratio:2,attackMs:12,releaseMs:150,makeupDb:1}},
  'Drum Overheads — Church Kit':{eq:{highPass:true,highPassHz:180,lowHz:250,lowDb:-1,midHz:400,midDb:-2.5,midQ:1.4,mid2Hz:3800,mid2Db:-1.5,mid2Q:1.3,highHz:10000,highDb:2},compressor:{thresholdDb:-20,ratio:2.2,attackMs:15,releaseMs:180,makeupDb:1.5}},
  'Electronic Drums — Punchy Worship':{eq:{highPass:true,highPassHz:32,lowHz:60,lowDb:2,midHz:350,midDb:-2.5,midQ:1.4,mid2Hz:3800,mid2Db:1.5,mid2Q:1.1,highHz:10000,highDb:1},compressor:{thresholdDb:-20,ratio:2.8,attackMs:18,releaseMs:140,makeupDb:2}},
  'Electronic Drums — Warm & Natural':{eq:{highPass:true,highPassHz:35,lowHz:70,lowDb:1.5,midHz:340,midDb:-1.5,midQ:1.3,mid2Hz:3200,mid2Db:-1.5,mid2Q:1.2,highHz:8500,highDb:-1},compressor:{thresholdDb:-18,ratio:2.2,attackMs:22,releaseMs:160,makeupDb:1}},
  'Backing Track — Worship Full':{eq:{highPass:true,highPassHz:35,lowHz:95,lowDb:.5,midHz:280,midDb:-1,midQ:1.2,mid2Hz:2600,mid2Db:-1.5,mid2Q:1.1,highHz:10000,highDb:.5},compressor:{thresholdDb:-18,ratio:1.8,attackMs:25,releaseMs:220,makeupDb:1}},
  'Backing Track — Vocal Pocket':{eq:{highPass:true,highPassHz:40,lowHz:95,lowDb:.5,midHz:300,midDb:-1.5,midQ:1.2,mid2Hz:2800,mid2Db:-2.5,mid2Q:1.1,highHz:10000,highDb:.5},compressor:{thresholdDb:-18,ratio:2,attackMs:20,releaseMs:200,makeupDb:1}},
  'Media / Worship Track':{eq:{highPass:true,highPassHz:35,lowHz:100,lowDb:0,midHz:300,midDb:-.5,midQ:1.0,mid2Hz:3000,mid2Db:.5,mid2Q:1.0,highHz:10000,highDb:.5},compressor:{thresholdDb:-18,ratio:1.8,attackMs:25,releaseMs:240,makeupDb:1}}
 };
 const masterEntries={
  'Broadcast — Clean & Balanced':{eq:{highPass:true,highPassHz:30,lowHz:95,lowDb:.5,midHz:260,midDb:-1.2,midQ:1.2,mid2Hz:3200,mid2Db:1.2,mid2Q:.9,highHz:10000,highDb:1.5},compressor:{thresholdDb:-16,ratio:2,attackMs:25,releaseMs:220,makeupDb:1.5}},
  'Broadcast — Sermon / Speech Focus':{eq:{highPass:true,highPassHz:45,lowHz:100,lowDb:-.5,midHz:250,midDb:-1.8,midQ:1.3,mid2Hz:2800,mid2Db:2,mid2Q:1.0,highHz:9000,highDb:1},compressor:{thresholdDb:-20,ratio:2.5,attackMs:15,releaseMs:190,makeupDb:2}},
  'Broadcast — Worship Full & Warm':{eq:{highPass:true,highPassHz:28,lowHz:85,lowDb:1.5,midHz:300,midDb:-1,midQ:1.1,mid2Hz:2600,mid2Db:.8,mid2Q:.9,highHz:10000,highDb:1.5},compressor:{thresholdDb:-15,ratio:1.8,attackMs:30,releaseMs:250,makeupDb:1}},
  'Broadcast — Worship Loud & Punchy':{eq:{highPass:true,highPassHz:32,lowHz:80,lowDb:1,midHz:280,midDb:-1.5,midQ:1.2,mid2Hz:3500,mid2Db:1.5,mid2Q:1.0,highHz:10000,highDb:2},compressor:{thresholdDb:-18,ratio:2.8,attackMs:18,releaseMs:180,makeupDb:2.5}},
  'Broadcast — Gentle Stream Polish':{eq:{highPass:true,highPassHz:30,lowHz:100,lowDb:.5,midHz:300,midDb:-.5,midQ:1.0,mid2Hz:3000,mid2Db:.5,mid2Q:1.0,highHz:10000,highDb:.5},compressor:{thresholdDb:-12,ratio:1.5,attackMs:30,releaseMs:260,makeupDb:.5}},
  'Broadcast — Small Room / Dry Mix':{eq:{highPass:true,highPassHz:35,lowHz:120,lowDb:1,midHz:400,midDb:-2,midQ:1.4,mid2Hz:3000,mid2Db:1,mid2Q:1.0,highHz:9000,highDb:1.5},compressor:{thresholdDb:-17,ratio:2.2,attackMs:20,releaseMs:210,makeupDb:1.5}},
  'Broadcast — Bright / Acoustic Hall':{eq:{highPass:true,highPassHz:30,lowHz:100,lowDb:1,midHz:280,midDb:-.5,midQ:1.1,mid2Hz:3200,mid2Db:-1.5,mid2Q:1.2,highHz:8500,highDb:-1},compressor:{thresholdDb:-16,ratio:2,attackMs:25,releaseMs:230,makeupDb:1}}
 };
 const channelFx={
  'Dry / FX off':{effectsBypass:true,reverbSendDb:-90,delaySendDb:-90},
  'Subtle Vocal Air':{effectsBypass:false,reverbSendDb:-10,delaySendDb:-90},
  'Lead Worship Vocal':{effectsBypass:false,reverbSendDb:-4,delaySendDb:-90},
  'Ambient Pad / Cloud':{effectsBypass:false,reverbSendDb:0,delaySendDb:-90},
  'Worship Delay Send':{effectsBypass:false,reverbSendDb:-90,delaySendDb:-4},
  'Lead Vocal + Delay':{effectsBypass:false,reverbSendDb:-4,delaySendDb:-6}
 };
 const masterFx={
  'Dry / FX off':{effectsBypass:true,reverbReturnDb:-90,delayReturnDb:-90,echoMs:350,echoFeedback:.25,reverbDecay:2.2,reverbDamping:.35},
  'Tight Studio Room':{effectsBypass:false,reverbReturnDb:-6,delayReturnDb:0,echoMs:180,echoFeedback:.20,reverbDecay:.9,reverbDamping:.45},
  'Warm Sanctuary':{effectsBypass:false,reverbReturnDb:-4,delayReturnDb:0,echoMs:350,echoFeedback:.28,reverbDecay:2.0,reverbDamping:.48},
  'Worship Vocal Plate':{effectsBypass:false,reverbReturnDb:-3,delayReturnDb:0,echoMs:375,echoFeedback:.30,reverbDecay:2.4,reverbDamping:.22},
  'Concert Hall':{effectsBypass:false,reverbReturnDb:-2,delayReturnDb:0,echoMs:375,echoFeedback:.32,reverbDecay:3.2,reverbDamping:.32},
  'Cathedral Cloud':{effectsBypass:false,reverbReturnDb:0,delayReturnDb:0,echoMs:400,echoFeedback:.35,reverbDecay:5.5,reverbDamping:.28},
  'Ambient Worship Shimmer':{effectsBypass:false,reverbReturnDb:0,delayReturnDb:0,echoMs:420,echoFeedback:.38,reverbDecay:7.5,reverbDamping:.20},
  'Dotted 8th Worship Delay':{effectsBypass:false,reverbReturnDb:0,delayReturnDb:-2,echoMs:375,echoFeedback:.38,reverbDecay:2.4,reverbDamping:.32},
  'Hall + Worship Delay':{effectsBypass:false,reverbReturnDb:-2,delayReturnDb:-4,echoMs:375,echoFeedback:.35,reverbDecay:3.6,reverbDamping:.30}
 };
 function table(kind,scope){return kind==='effects'?(scope==='master'?masterFx:channelFx):(scope==='master'?masterEntries:entries);}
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
