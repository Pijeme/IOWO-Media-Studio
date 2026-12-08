'use strict';
// Run with Node.js; no hardware or DOM dependency.
const fs=require('fs'),vm=require('vm'),assert=require('assert');
const source=fs.readFileSync(require('path').join(__dirname,'../web/studio.js'),'utf8');
const fragment=source.slice(source.indexOf('let virtualCameraMode='),source.indexOf('function message(m){'));
function harness(installed=true){
 const elements={},messages=[];
 const c=vm.createContext({config:{installed},$:id=>elements[id]||(elements[id]={}),host:{postMessage:m=>messages.push(m)}});
 vm.runInContext(fragment,c);
 const run=s=>vm.runInContext(s,c);
 return {run,elements,messages};
}
let h=harness();h.run("setVirtualCameraMode('full')");assert.equal(h.messages.length,1);assert.equal(h.messages[0].command,'start');
h.run("setVirtualCameraMode('full')");assert.equal(h.messages.length,1);
h.run("virtualCameraPending=null;virtualCameraActual='start';syncVirtualCamera()");assert.equal(h.elements.startCamera.hidden,true);assert.match(h.elements.cameraStatus.textContent,/Running automatically/);
h.run("setVirtualCameraMode('presentation')");assert.equal(h.messages[1].command,'stop');
h.run("setVirtualCameraMode('full')");assert.equal(h.messages.length,2);h.run("virtualCameraPending=null;virtualCameraActual='stop';syncVirtualCamera()");assert.equal(h.messages[2].command,'start');
h.run("virtualCameraPending=null;virtualCameraActual=null;virtualCameraError='failed';syncVirtualCamera()");assert.equal(h.elements.startCamera.hidden,false);h.run('syncVirtualCamera(true)');assert.equal(h.messages.length,4);
h=harness(false);h.run("setVirtualCameraMode('full')");assert.equal(h.messages.length,0);
h=harness();h.run("config=null;setVirtualCameraMode('presentation')");assert.equal(h.messages.length,0);h.run("config={installed:true};syncVirtualCamera()");assert.equal(h.messages[0].command,'stop');
console.log('Automatic camera state tests passed');
