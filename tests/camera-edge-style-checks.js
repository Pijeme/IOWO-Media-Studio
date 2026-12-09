'use strict';
const fs=require('fs'),vm=require('vm'),assert=require('assert'),path=require('path');
const box={window:{},crypto:{randomUUID:()=>Math.random().toString(36)}};vm.createContext(box);
vm.runInContext(fs.readFileSync(path.join(__dirname,'../web/scene-model.js'),'utf8'),box);
const M=box.window.IOWOSceneModel,E=box.window.IOWOSceneEngine.test;
let l=M.normalizeLayer({kind:'camera',id:'sample',edgeStyle:'torn-paper',borderAlpha:0,tearDepth:42,tearTop:true,tearRight:false,tearBottom:false,tearLeft:false});
assert.equal(l.borderAlpha,0);assert.equal(l.tearDepth,42);assert.equal(l.tearRight,false);
let s=M.create('Test','custom');s.layers=[l];s.lyricsAreas.facebook=l.id;s=M.normalize(JSON.parse(JSON.stringify(s)));assert.equal(s.layers[0].borderAlpha,0);assert.equal(s.layers[0].tearRight,false);assert.equal(s.lyricsAreas.facebook,l.id);
const p=E.tearPaths(l,640,360);assert(p[0].length>2);for(const side of p.slice(1)){assert.equal(side.length,2);assert(side.every(pt=>pt[1]===0));}assert.deepEqual(p,E.tearPaths(l,640,360));
for(const k of ['tearTop','tearRight','tearBottom','tearLeft'])l[k]=true;
const all=E.tearPaths(l,400,400);assert(all.every(side=>side.length>2));assert.notDeepEqual(all[0],all[1]);assert.notDeepEqual(all[0],all[2]);
for(const style of ['paint-splash','brush-stroke']){l.edgeStyle=style;const marks=E.roughMarks(l,400,400,8);assert(marks.every(side=>side.length>2));assert.notDeepEqual(marks[0],marks[1]);assert.deepEqual(marks,E.roughMarks(l,400,400,8));assert.notDeepEqual(marks,E.roughMarks({...l,id:'another'},400,400,8));}
assert.equal(M.normalizeLayer({kind:'camera'}).borderAlpha,1);assert.equal(M.resetCameraFrame(l).borderAlpha,1);assert.equal(l.edgeStyle,'plain');console.log('PASS: independent torn sides, stable randomized brush and splash, transparent border persistence, legacy and reset.');
