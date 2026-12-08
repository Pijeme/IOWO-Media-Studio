'use strict';
const fs=require('fs'),path=require('path'),vm=require('vm'),assert=require('assert');
const root=path.join(__dirname,'..');
const context={window:{},crypto:{randomUUID:()=>Math.random().toString(36)}};
vm.createContext(context);vm.runInContext(fs.readFileSync(path.join(root,'web/scene-model.js'),'utf8'),context);
const M=context.window.IOWOSceneModel;
assert.equal(M.defaultCameraEdge(undefined),'soft-glow');
assert.equal(M.defaultCameraEdge('plain'),'plain');
assert.equal(M.normalizeLayer({kind:'camera'}).edgeStyle,'plain');
for(const [style] of M.edgeStyles){const l=M.applyCameraFrameDefault(M.layer('camera'),style),s=M.create('Test','custom');s.layers=[l];s.scriptureAreas.facebook=l.id;const normalized=M.normalize(JSON.parse(JSON.stringify(s)));assert.equal(normalized.layers[0].edgeStyle,style);assert.equal(normalized.scriptureAreas.facebook,l.id);}
assert.equal(M.resetCameraFrame(M.applyCameraFrameDefault(M.layer())).edgeStyle,'plain');
const code=fs.readFileSync(path.join(root,'web/studio.js'),'utf8'),from=code.indexOf('// Wait for host configuration AND the saved operating mode before starting.'),to=code.indexOf('function message(m){',from);
assert(from>=0&&to>from);const result=code.split('\n').find(s=>s.includes("else if(m.type==='cameraResult')")).trim().replace(/^else if\(m.type==='cameraResult'\)/,"if(m.type==='cameraResult')");
function scenario(installed=true){const calls=[],fields={startCamera:{},stopCamera:{},cameraStatus:{}},box={config:null,$:id=>fields[id],host:{postMessage:m=>calls.push(m.command)},notice:()=>{}};vm.createContext(box);vm.runInContext(code.slice(from,to)+'\nfunction result(m){'+result+'}',box);return {box,calls,fields,configure(){box.config={installed};box.syncVirtualCamera();},mode(v){box.setVirtualCameraMode(v);},result(command,ok=true){box.result({type:'cameraResult',command,ok,message:'test error'});}};}
let x=scenario();x.configure();assert.equal(x.calls.length,0);x.mode('full');assert.deepEqual(x.calls,['start']);x.mode('presentation');assert.deepEqual(x.calls,['start']);x.result('start');assert.deepEqual(x.calls,['start','stop']);x.result('stop');assert(x.fields.cameraStatus.textContent.includes('disabled'));x.mode('full');assert.deepEqual(x.calls,['start','stop','start']);x.result('start',false);assert.equal(x.fields.startCamera.hidden,false);x.box.syncVirtualCamera(true);assert.deepEqual(x.calls,['start','stop','start','start']);x.result('start');assert(x.fields.cameraStatus.textContent.includes('Running automatically'));
x=scenario(false);x.mode('full');x.configure();assert.equal(x.calls.length,0);assert(x.fields.cameraStatus.textContent.includes('not installed'));
x=scenario();x.mode('full');x.configure();x.mode('presentation');x.mode('full');x.result('start',false);assert.deepEqual(x.calls,['start']);assert.equal(x.fields.startCamera.hidden,false);
console.log('PASS: camera frame defaults, legacy scene preservation, seven frame styles, camera startup, mode transitions, failed start retry, missing component and in-flight mode changes.');
