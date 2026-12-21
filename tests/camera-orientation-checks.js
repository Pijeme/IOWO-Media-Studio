(()=>{
 const checks=[],check=(value,label)=>{checks.push({ok:!!value,label});if(!value)throw Error(label);},$=id=>document.getElementById(id),M=IOWOSceneModel,V=iowoVisuals,A=iowoSuite.visualApi;
 const change=(input,value)=>{input.value=value;input.dispatchEvent(new Event('change'));};
 try{
  const program=JSON.stringify(A.snapshot().active);iowoTest.toggleDemo(true);
  const legacy=M.normalizeLayer({kind:'camera',rotation:90,w:.4,h:.7,edgeStyle:'bevel'});check(legacy.rotation===90&&legacy.w===.4&&legacy.h===.7&&legacy.edgeStyle==='bevel','Existing saved scene geometry and rotation remain unchanged until edited');
  const scene=M.create('Camera modes','pip',iowoTest.devices());scene.layers[1].edgeStyle='torn-paper';scene.layers[1].tearLeft=false;
  V.openEditor(scene,null,1);iowoLayerControls.refresh();
  check(!$('layerCameraModeControl').hidden&&$('layerRotateRight').hidden&&!document.querySelector('[data-property=rotation]'),'Camera controls offer Landscape/Portrait in place of layer rotation');
  change($('layerCameraMode'),'portrait');let l=V.test.editor().layers[1];
  check(l.cameraOrientation==='portrait'&&l.rotation===0&&Math.abs(l.w*1280/(l.h*720)-9/16)<1e-9&&l.fit==='fill','Portrait makes a 9:16 upright panel and matching frame');
  check(l.edgeStyle==='torn-paper'&&!l.tearLeft&&document.querySelector('[data-property=cameraOrientation]').value==='portrait','Orientation preserves frame styling and synchronizes properties');
  const framed=M.exportScene(V.test.editor());check(M.importScene(framed).layers[1].cameraOrientation==='portrait','Portrait mode survives scene export/import');
  change(document.querySelector('[data-property=cameraOrientation]'),'landscape');l=V.test.editor().layers[1];
  check($('layerCameraMode').value==='landscape'&&Math.abs(l.w*1280/(l.h*720)-16/9)<1e-9&&l.rotation===0,'Landscape returns to a 16:9 upright panel');
  $('undoScene').click();check(V.test.editor().layers[1].cameraOrientation==='portrait','Camera mode changes support Undo');$('redoScene').click();
  $('layerLock').click();check($('layerCameraMode').disabled&&document.querySelector('[data-property=cameraOrientation]').disabled,'Locked cameras protect both mode controls');$('layerLock').click();
  const off={...M.layer('camera'),x:.9,y:.9,w:.5,h:.5};M.orientCamera(off,'portrait');check(off.x>=0&&off.y>=0&&off.x+off.w<=1.00001&&off.y+off.h<=1.00001,'Portrait panels stay inside the scene near its edges');
  const source=document.createElement('canvas');source.width=90;source.height=160;const sx=source.getContext('2d');sx.fillStyle='#ff0000';sx.fillRect(0,0,90,80);sx.fillStyle='#0000ff';sx.fillRect(0,80,90,80);
  const output=document.createElement('canvas');output.width=1280;output.height=720;const ctx=output.getContext('2d'),portrait={...M.layer('camera'),cameraOrientation:'portrait',fit:'fill',w:405/1280},landscape={...M.layer('camera'),x:.5,y:0,w:.5,h:.5};
  const bindings={stamp:()=>1,camera:()=>({id:'shared-portrait-source',element:source,zoom:1.2})};
  IOWOSceneEngine.render(ctx,{layers:[portrait,landscape]},bindings);
  const pixel=(x,y)=>ctx.getImageData(x,y,1,1).data;
  check(pixel(200,100)[0]>240&&pixel(200,620)[2]>240,'Native portrait camera stays upright while the same camera is used in Landscape');
  const wide=document.createElement('canvas');wide.width=160;wide.height=90;const wx=wide.getContext('2d');wx.fillStyle='#ff0000';wx.fillRect(0,0,160,45);wx.fillStyle='#0000ff';wx.fillRect(0,45,160,45);
  IOWOSceneEngine.render(ctx,{layers:[portrait]},{stamp:()=>2,camera:()=>({id:'wide-source',element:wide,zoom:1})});check(pixel(200,100)[0]>240&&pixel(200,620)[2]>240,'Landscape source is center-cropped upright into Portrait');
  change($('sceneLayout'),'main-portrait');check(V.test.editor().layers.length===2&&V.test.editor().layout==='main-portrait','New preset creates exactly one main panel and one portrait camera');
  const preset=V.test.editor();l=preset.layers[1];check(l.kind==='camera'&&l.cameraOrientation==='portrait'&&l.edgeStyle==='torn-paper'&&l.tearLeft&&!l.tearTop&&!l.tearRight&&!l.tearBottom,'Preset applies torn paper only along the dividing edge and preserves the selected camera');
  $('undoScene').click();check(V.test.editor().layout==='pip','Applying the preset remains undoable');$('redoScene').click();
  const empty=M.create('Empty preset','main-portrait');empty.layers[0]={...empty.layers[0],kind:'color',color:'#193454'};V.openEditor(empty,null,1);V.chooseLayerSource('editor',false,'camera','1');l=V.test.editor().layers[1];check(l.kind==='camera'&&l.edgeStyle==='torn-paper'&&l.cameraOrientation==='portrait','Assigning a camera to an empty preset retains its portrait border and torn seam');
  const rendered=M.create('Torn seam','main-portrait');rendered.layers[0]={...rendered.layers[0],kind:'color',color:'#22aa33'};rendered.layers[1]={...rendered.layers[1],kind:'camera'};
  IOWOSceneEngine.render(ctx,rendered,{stamp:()=>3,camera:()=>({id:'seam-source',element:wide})});check(pixel(100,300)[1]===170&&pixel(1100,100)[0]>240,'The two-layer preset renders the main picture and upright portrait camera');
  let green=0,white=0,black=0;for(let y=20;y<700;y++)for(let x=875;x<911;x++){const p=pixel(x,y);if(p[1]>140&&p[0]<60)green++;if(p[0]>200&&p[1]>200&&p[2]>200)white++;if(p[0]+p[1]+p[2]<15)black++;}
  check(green>1000&&white>100&&black===0,'Torn-paper divider reveals the main layer and its white rim without a black gap');
  check(JSON.stringify(A.snapshot().active)===program,'Camera modes and preset edits preserve Program');
  change($('sceneName'),'Portrait preset persistence');$('saveScene').click();
  return {ok:true,checks};
 }catch(error){return {ok:false,error:error.stack,checks};}
})()
