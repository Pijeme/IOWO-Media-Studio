(()=>{
 const checks=[],check=(value,label)=>{checks.push({ok:!!value,label});if(!value)throw Error(label);};
 try{
  const d=document,t=iowoTest,m=iowoMonitors,pixel=c=>[...c.getContext('2d').getImageData(16,16,1,1).data];
  t.toggleDemo(true);t.select(1);t.render(t.switcher.started+251,true);
  const live=pixel(t.canvas),lyrics=JSON.stringify(iowoSongWorkspace.state().current);
  d.querySelector('#source2 [data-camera]').dispatchEvent(new PointerEvent('pointerover',{bubbles:true}));
  const prep=pixel(m.canvas);
  check(t.switcher.active===1&&pixel(t.canvas).every((n,i)=>n===live[i])&&prep.some((n,i)=>n!==live[i]),'Camera preview is independent of the live output');
  const a=d.getElementById('source1').getBoundingClientRect(),b=d.getElementById('source2').getBoundingClientRect();
  check(Math.abs(a.top-b.top)<1&&a.right<=b.left,'Camera thumbnails show two in each row');
  const left=d.querySelector('.monitor-preview').getBoundingClientRect(),right=d.querySelector('.monitor-live').getBoundingClientRect();
  check(left.right<=right.left&&Math.abs(left.top-right.top)<1,'Preview is left of Live at the same height');
  d.getElementById('sceneSourcesTab').click();
  check(d.getElementById('cameraSourcePanel').hidden&&!d.getElementById('sceneSourcePanel').hidden&&t.switcher.active===1,'Source tabs change the browser without switching live');
  const scene=d.querySelector('.scene-source-card');check(!!scene,'Saved scenes appear in the Scene tab');scene.click();
  const color=pixel(m.canvas);check(color[0]===0&&color[1]===0&&color[2]===255&&pixel(t.canvas).every((n,i)=>n===live[i])&&t.switcher.active===1,'Selecting a scene thumbnail previews without taking it live');
  d.getElementById('sceneSourcesTab').dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowLeft',bubbles:true}));
  check(d.getElementById('cameraSourcesTab').getAttribute('aria-selected')==='true'&&JSON.stringify(iowoSongWorkspace.state().current)===lyrics,'Tab keyboard navigation does not advance lyrics');
  m.previewCameraSlot(2);t.render(performance.now()+300,true);
  check(t.canvas.width===1280&&t.canvas.height===720,'Live broadcast remains at its original landscape resolution');
  return {ok:true,checks};
 }catch(e){return {ok:false,error:e.message,checks};}
})()
