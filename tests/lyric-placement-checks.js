(()=>{
 const checks=[],check=(condition,name)=>{checks.push({name,ok:!!condition});if(!condition)throw Error(name);},$=id=>document.getElementById(id),M=IOWOSceneModel,V=iowoVisuals,A=iowoSuite.visualApi;
 try{
  check(typeof iowoLyrics==='object'&&typeof iowoSourcePicker==='object','Shared lyric controls and visual source picker initialized');
  const gear=$('lyricStyleButton').getBoundingClientRect(),areaBox=$('lyricArea').getBoundingClientRect();check(gear.top>=areaBox.bottom&&$('lyricStyleButton').textContent.includes('Lyrics settings'),'Clearly labeled settings button sits below the Lyrics area dropdown');
  const program=JSON.stringify(A.snapshot().active),cursor=JSON.stringify(iowoSongWorkspace.liveFrame());
  V.openEditor(M.create('Source-neutral PIP','pip'));
  check(!document.getElementById('layerKind')&&V.test.editor().layers.every(l=>l.kind==='empty')&&[...$('sceneLayout').options].some(o=>o.text==='Six-panel grid'),'Layouts use empty panels without a permanent source-type dropdown');
  $('addSceneLayer').click();check($('sourcePicker').open,'Add Layer opens the source chooser');const pickerBox=$('sourcePicker').getBoundingClientRect();check(Math.abs(pickerBox.left+pickerBox.width/2-innerWidth/2)<2,'The editor source chooser centers after Preview picker use');[...$('sourcePickerKinds').children].find(b=>b.dataset.kind==='text').click();$('sourcePickerTextValue').value='Original event heading';$('sourcePickerUseText').click();check(! $('sourcePicker').open&&V.test.editor().layers[2].kind==='text','Choosing a source adds the correct layer immediately');
  $('sceneLayers').children[0].click();iowoSourcePicker.open('editor');[...$('sourcePickerKinds').children].find(b=>b.dataset.kind==='color').click();$('sourcePickerColorValue').value='#224466';$('sourcePickerUseColor').click();const main=V.test.editor().layers[0];check(main.kind==='color'&&main.w===1&&main.h===1,'Panel replacement keeps the existing panel dimensions');
  $('editorPlaceLyrics').click();iowoLyrics.refresh();check($('lyricArea').value===main.id&&$('styleLyricsArea').value===main.id,'Place lyrics here synchronizes both area selectors');
  check(JSON.stringify(A.snapshot().active)===program&&JSON.stringify(iowoSongWorkspace.liveFrame())===cursor,'Preparing panel sources and lyric destinations leaves Program and the lyric cursor untouched');
  $('lyricArea').value='whole';$('lyricArea').dispatchEvent(new Event('change'));check($('styleLyricsArea').value==='whole'&&V.test.editor().lyricsAreas.facebook==='whole','Whole screen removes a panel destination without replacing video sources');
  $('styleLyricsArea').value=main.id;$('styleLyricsArea').dispatchEvent(new Event('change'));check($('lyricArea').value===main.id,'Settings area changes synchronize back to Lyrics / Live');
  $('lyricQuickX').value='60';$('lyricQuickX').dispatchEvent(new Event('change'));check($('styleFields').querySelector('[data-style=x]').value==='60','Quick horizontal position synchronizes to Settings');
  const y=$('styleFields').querySelector('[data-style=y]');y.value='25';y.dispatchEvent(new Event('change'));check($('lyricQuickY').value==='25'&&iowoSuite.test.getStyle('facebook').y===.25,'Settings height synchronizes to the quick control');
  $('styleLyricLayout').value='upper2';$('styleLyricLayout').dispatchEvent(new Event('change'));check($('lyricLayout').value==='upper2'&&iowoSuite.test.getStyle('facebook').y===null,'Settings position presets synchronize and restore automatic placement');
  const c=document.createElement('canvas');c.width=1280;c.height=720;const ctx=c.getContext('2d'),scene=M.create('Pixel destination test','pip'),small=scene.layers[1];scene.lyricsAreas={facebook:small.id,led:'whole'};const style={...iowoSuite.test.cleanStyle({}),layout:'upper2',outline:0,shadow:0},frame={lines:['Live lyric placement'],layout:'upper2'};
  function bounds(target){ctx.fillStyle='#000000';ctx.fillRect(0,0,1280,720);iowoLyrics.draw(ctx,frame,target,{scene,style});const pixels=ctx.getImageData(0,0,1280,720).data;let x0=1280,y0=720,x1=0,y1=0,n=0;for(let y=0;y<720;y++)for(let x=0;x<1280;x++){const i=(y*1280+x)*4;if(pixels[i]>180&&pixels[i+1]>180&&pixels[i+2]>180){n++;x0=Math.min(x0,x);y0=Math.min(y0,y);x1=Math.max(x1,x);y1=Math.max(y1,y);}}return {x0,y0,x1,y1,n};}
  const fb=bounds('facebook'),led=bounds('led');check(fb.n>0&&fb.x0>=small.x*1280&&fb.y0>=small.y*720&&fb.x1<=(small.x+small.w)*1280,'Lyrics stay inside the chosen PIP panel');check(led.n>0&&led.y1<180&&led.x0<small.x*1280,'Whole-screen upper lyrics render independently on LED');
  scene.layers.splice(1,1);check(iowoLyrics.area(scene,'facebook').w===1,'Removing the assigned panel falls back to the whole screen');
  const portable=M.exportScene(V.test.editor());check(portable.scene.lyricsAreas.facebook===main.id,'Scene definitions retain stable lyric-area references');
  $('sceneDialog').close();return {ok:true,checks};
 }catch(error){return {ok:false,error:error.stack,checks};}
})()
