'use strict';
(async()=>{
 const checks=[],$=id=>document.getElementById(id),O=window.iowoLiveOverlays,L=window.iowoLiveStudio,
  check=(ok,label)=>{if(!ok)throw Error(label);checks.push(label);},
  wait=async(fn,label)=>{for(let n=0;n<100;n++){if(fn())return;await new Promise(r=>setTimeout(r,40));}throw Error(label);},
  choose=kind=>document.querySelector('[data-announcement-kind="'+kind+'"]').click(),
  field=key=>document.querySelector('[data-overlay="'+key+'"]'),
  input=(key,value)=>{field(key).value=value;field(key).dispatchEvent(new Event('input'));},
  button=kind=>document.querySelector('[data-announcement-kind="'+kind+'"]');
 try{
  check(!!O,'Announcement script loads in the real Studio page');O.open();
  if(window.announcementRestart){
   choose('ticker');check(O.test.draft().text==='Welcome to the service','Scrolling draft survives a full page restart');
   choose('lower-third');check(O.test.draft().text==='Ptr. Juan'&&O.test.draft().subtitle==='Senior Pastor','Speaker and subtitle survive restart');
   choose('image');check(O.test.draft().source==='fixture-image','Local media selection survives restart');
   choose('countdown');check(O.test.draft().seconds===300&&O.test.draft().artwork==='service','Countdown duration and artwork survive restart');
   check(O.test.draft().countdownStyle==='gold'&&O.test.draft().countdownBackground===false&&O.test.draft().countdownAnimation==='none','Artistic number style, numbers-only mode and animation choice survive restart');
   check(O.test.draft().x===0&&O.test.draft().y===0&&O.test.draft().w===1&&O.test.draft().h===1,'Restored countdown occupies the whole output');
   check(['ticker','lower-third','countdown','image','text'].every(kind=>button(kind).classList.contains('is-configured')),'Configured colors survive restart');
   check(O.active().length===0,'Restart restores content without putting announcements on air');
  }else{
   check(document.querySelectorAll('[data-announcement-kind]').length===6,'All six type buttons are below the main tabs');
   input('text','Welcome to the service');const tickerId=O.test.draft().id;
   check(button('ticker').textContent.includes('Configured'),'Typed content highlights its type');
   $('showLiveOverlay').click();check(button('ticker').textContent.includes('Playing'),'Playing indicator appears');
   choose('lower-third');input('text','Ptr. Juan');input('subtitle','Pastor');$('showLiveOverlay').click();input('subtitle','Senior Pastor');
   check(O.active().find(v=>v.kind==='lower-third').subtitle==='Senior Pastor','Speaker subtitle edits update the live overlay');
   choose('ticker');check(O.test.draft().id===tickerId&&O.test.draft().text==='Welcome to the service','Switching types preserves independent drafts');
   check(O.active().length===2&&button('lower-third').textContent.includes('Playing'),'Multiple types can play together');
   $('pauseLiveOverlay').click();check(button('ticker').textContent.includes('Paused'),'Paused stays highlighted with a separate label');
   const clock=O.test.elapsed(tickerId);await new Promise(r=>setTimeout(r,150));check(Math.abs(O.test.elapsed(tickerId)-clock)<.02,'Pause freezes scrolling time');
   $('hideLiveOverlay').click();check(button('ticker').textContent.includes('Configured')&&!button('ticker').textContent.includes('Playing'),'Stopping keeps configured color');
   choose('countdown');document.querySelector('[data-countdown-minutes="3"]').click();input('text','Service starts in');input('artwork','service');
   check(O.test.draft().seconds===180&&!$('resetLiveCountdown').hidden,'Countdown presets and reset are in the main editor');
   $('announcementMinutes').value='1';$('announcementMinutes').dispatchEvent(new Event('input'));$('announcementSeconds').value='30';$('announcementSeconds').dispatchEvent(new Event('input'));
   check(O.test.draft().seconds===90,'Minutes and seconds combine into one timer');
   $('showLiveOverlay').click();const timerId=O.test.draft().id;await new Promise(r=>setTimeout(r,150));$('pauseLiveOverlay').click();
   check(O.test.elapsed(timerId)>.1,'Countdown advances before pause');$('resetLiveCountdown').click();check(O.test.elapsed(timerId)===0&&button('countdown').textContent.includes('Paused'),'Reset keeps the timer paused at its original duration');
   const layer=O.test.layers(O.test.draft(),500)[0];check(layer.clock===500,'Renderer receives elapsed countdown time');
   const timerCanvas=document.createElement('canvas');timerCanvas.width=1280;timerCanvas.height=720;const timerContext=timerCanvas.getContext('2d'),painted=[],fillText=timerContext.fillText.bind(timerContext);timerContext.fillText=(text,...args)=>{painted.push(text);fillText(text,...args);};
   iowoSuite.visualApi.renderOverlay(timerContext,{layers:O.test.layers(O.test.draft(),500)},'announcement-zero-test');
   check(painted.includes('0:00')&&painted.includes('Service starts in'),'Countdown clamps at zero and renders its editable label');
   document.querySelector('[data-countdown-minutes="5"]').click();$('resetLiveCountdown').click();check(O.active().find(v=>v.kind==='countdown').seconds===300,'Reset applies a newly selected duration to the paused timer');
   $('pauseLiveOverlay').click();await new Promise(r=>setTimeout(r,100));$('resetLiveCountdown').click();check(O.test.elapsed(timerId)<.05&&button('countdown').textContent.includes('Playing'),'Reset restarts a running timer without pausing it');
   choose('image');check(!field('source').closest('label').hidden&&field('text').closest('label').hidden,'Image editor shows a library picker instead of text');
   $('announcementImportMedia').click();await wait(()=>O.test.draft().source==='fixture-image','Imported local image is selected by its request ID');
   check(document.querySelector('.announcement-placements').hidden,'Image placement is edited directly in the monitor');
   $('showLiveOverlay').click();check(O.active().some(v=>v.kind==='image'),'Image overlay publishes from the library');
   choose('video');input('source','fixture-video');$('showLiveOverlay').click();let config=O.test.draft();
   const videoLayer=O.test.layers(config)[0];check(videoLayer.muted&&videoLayer.loop&&videoLayer.playing,'Video layer is silent and loops');
   const canvas=document.createElement('canvas');canvas.width=1280;canvas.height=720;const c=canvas.getContext('2d');O.draw(c,'facebook');
   const video=iowoSuite.visualApi.video(videoLayer,'overlay:facebook');await wait(()=>video.readyState>=2,'Silent video fixture loads');iowoSuite.visualApi.updateMediaPlayback();await wait(()=>!video.paused,'Silent video actually plays');
   $('pauseLiveOverlay').click();O.draw(c,'facebook');iowoSuite.visualApi.updateMediaPlayback();check(video.paused&&video.muted,'Pause stops the actual silent video decoder');
   $('pauseLiveOverlay').click();O.draw(c,'facebook');iowoSuite.visualApi.updateMediaPlayback();await wait(()=>!video.paused,'Silent video resumes');check(video.muted,'Resuming video preserves mute');
   $('hideLiveOverlay').click();
   for(const value of O.active())O.test.hide(value.id);
   $('outputMode').value='separate';O.test.set({kind:'text',text:'Routing fixture',target:'led',background:'#ff0000',backgroundOpacity:1,opacity:1,x:.1,y:.1,w:.2,h:.2,animation:'none'});O.test.publish();
   c.fillStyle='#00ff00';c.fillRect(0,0,1280,720);O.draw(c,'facebook');let pixel=c.getImageData(160,100,1,1).data;check(pixel[0]===0&&pixel[1]===255,'Second Screen overlay leaves Facebook untouched');
   O.draw(c,'led');pixel=c.getImageData(160,100,1,1).data;check(pixel[0]===255&&pixel[1]===0,'Second Screen receives its targeted overlay');
   pixel=c.getImageData(1000,600,1,1).data;check(pixel[0]===0&&pixel[1]===255,'Overlay preserves the composition outside its bounds');
   O.test.hide(O.test.draft().id);input('name','Saved routing fixture');$('saveLiveOverlay').click();await wait(()=>$('liveOverlayPresets').textContent.includes('Saved routing fixture'),'Native preset response refreshes the saved library');
   O.test.set({kind:'text',text:'Temporary notice',duration:.1,animation:'none'});O.test.publish();const expiring=O.test.draft().id;await new Promise(r=>setTimeout(r,150));O.draw(c,'facebook');await new Promise(r=>setTimeout(r,300));O.draw(c,'facebook');check(!O.active().some(v=>v.id===expiring)&&button('text').textContent.includes('Configured'),'Automatic hiding removes Playing while retaining configured content');
   choose('countdown');document.querySelector('[data-countdown-minutes="5"]').click();$('showLiveOverlay').click();
   const image=new Image();image.src='announcement-art/service-countdown.png';await wait(()=>image.complete&&image.naturalWidth>0,'Bundled countdown artwork decodes');
   await new Promise(r=>setTimeout(r,350));O.draw(c,'facebook');
   check(O.active().some(v=>v.kind==='countdown'&&v.artwork==='service'),'Countdown publishes with the bundled artwork');
   const D=O.test.countdown,designs=D.designs(),stylesCanvas=document.createElement('canvas');stylesCanvas.width=1280;stylesCanvas.height=360;const stylesContext=stylesCanvas.getContext('2d');
   check(designs.length===5&&document.querySelectorAll('[data-countdown-style]').length===5,'Five artistic styles have visual selection buttons');
   for(const design of designs){
    const atlas=D.asset(design.id,'digits'),backdrop=D.asset(design.id,'background');await wait(()=>atlas.complete&&atlas.naturalWidth&&backdrop.complete&&backdrop.naturalWidth,design.name+' assets decode');
    const artwork=O.test.draft(),base={...artwork,countdownStyle:design.id,countdownBackground:false,countdownAnimation:'none',seconds:300,clock:1.1,text:'',backgroundOpacity:1};
    stylesContext.clearRect(0,0,1280,360);D.render(stylesContext,base,1280,360);const transparent=stylesContext.getImageData(0,0,1280,360).data;
    check(transparent[3]===0&&transparent.some((value,index)=>index%4===3&&value>0),design.name+' draws artistic digits with transparent background');
    stylesContext.clearRect(0,0,1280,360);D.render(stylesContext,{...base,countdownBackground:true},1280,360);check(stylesContext.getImageData(0,0,1,1).data[3]===255,design.name+' matching background can be enabled');
    const snapshot=config=>{stylesContext.clearRect(0,0,1280,360);D.render(stylesContext,config,1280,360);return stylesCanvas.toDataURL();};
    check(snapshot({...base,clock:1.1})===snapshot({...base,clock:1.4}),design.name+' still-number mode has no transition');
    check(snapshot({...base,countdownAnimation:'auto',clock:1.1})!==snapshot({...base,countdownAnimation:'auto',clock:1.4}),design.name+' animated digit transition changes the rendered frame');
    check(snapshot({...base,countdownAnimation:'auto',countdownPaused:true,clock:1.1})===snapshot({...base,countdownAnimation:'auto',countdownPaused:true,clock:1.4}),design.name+' paused animation settles on the current number');
   }
   const fullCanvas=document.createElement('canvas');fullCanvas.width=1280;fullCanvas.height=720;const fullContext=fullCanvas.getContext('2d');
   for(const style of ['plain',...designs.map(design=>design.id)]){
    const oldPreset={...O.test.draft(),countdownStyle:style,countdownBackground:true,backgroundOpacity:1,artwork:'service',x:.2,y:.25,w:.6,h:.5},fullLayer=O.test.layers(oldPreset)[0];
    check(fullLayer.x===0&&fullLayer.y===0&&fullLayer.w===1&&fullLayer.h===1,style+' old inset countdown renders full screen');
    fullContext.clearRect(0,0,1280,720);iowoSuite.visualApi.renderOverlay(fullContext,{layers:[fullLayer]},'full-countdown-test');
    check([[0,0],[1279,0],[0,719],[1279,719]].every(([x,y])=>fullContext.getImageData(x,y,1,1).data[3]===255),style+' artwork covers all four output corners');
   }
   const activeCountdown=O.active().find(value=>value.kind==='countdown'),clockBeforeOpen=O.test.elapsed(activeCountdown.id);O.open({...O.test.draft(),x:.2,y:.25,w:.6,h:.5});
   check(O.test.draft().x===0&&O.test.draft().y===0&&O.test.draft().w===1&&O.test.draft().h===1&&O.test.elapsed(activeCountdown.id)>=clockBeforeOpen,'Opening an old countdown normalizes its layout without restarting');
   check(field('x').closest('label').hidden&&$('positionLiveOverlay').hidden,'Countdown settings omit inset positioning controls');
   check(D.frame({seconds:3601,clock:0}).text==='01:00:01'&&D.frame({seconds:5,clock:10}).text==='00:00','Artistic timer supports hours and clamps at zero');
   const gallery=document.createElement('canvas');gallery.width=1280;gallery.height=1140;const g=gallery.getContext('2d');g.fillStyle='#0b1220';g.fillRect(0,0,1280,1140);g.fillStyle='#f4f5f8';g.font='bold 24px Segoe UI';g.fillText('COUNTDOWN ART COLLECTION',30,35);g.font='15px Segoe UI';g.fillStyle='#b8c9df';g.fillText('Matching background',30,63);g.fillText('Numbers only · transparent over your live picture',660,63);
   designs.forEach((design,index)=>{const y=85+index*210;g.fillStyle='#edf3fa';g.font='bold 17px Segoe UI';g.fillText(design.name,30,y+18);for(const showBackground of [true,false]){const x=showBackground?30:660,top=y+30;g.save();g.translate(x,top);g.beginPath();g.rect(0,0,590,165);g.clip();if(!showBackground)for(let row=0;row<9;row++)for(let col=0;col<30;col++){g.fillStyle=(row+col)%2?'#253547':'#1a293b';g.fillRect(col*20,row*20,20,20);}D.render(g,{...O.test.draft(),countdownStyle:design.id,countdownBackground:showBackground,countdownAnimation:'none',clock:0,seconds:300,fontSize:100,backgroundOpacity:1,text:'Service starts in'},590,165);g.restore();}});
   chrome.webview.postMessage({type:'announcementGallery',image:gallery.toDataURL()});
   const beforeStyleSwitch=O.test.elapsed(O.test.draft().id);document.querySelector('[data-countdown-style="gold"]').click();check(O.active().find(v=>v.kind==='countdown').countdownStyle==='gold'&&O.test.elapsed(O.test.draft().id)>=beforeStyleSwitch,'Changing artwork live preserves the running clock');
   field('countdownBackground').checked=false;field('countdownBackground').dispatchEvent(new Event('input'));input('countdownAnimation','none');
   check(O.active().find(v=>v.kind==='countdown').countdownBackground===false&&O.active().find(v=>v.kind==='countdown').countdownAnimation==='none','Background and animation choices update live without restarting');
   input('name','Artistic countdown');$('saveLiveOverlay').click();await wait(()=>$('liveOverlayPresets').textContent.includes('Artistic countdown'),'Artistic countdown saves through the native bridge');
   checks.push(...await runAnnouncementInteractionChecks());
   $('liveOverlayDialog').close();check(O.active().some(v=>v.kind==='countdown'),'Closing Announcements keeps the countdown on air');O.open();
   O.test.flush();
  }
  chrome.webview.postMessage({type:'announcementChecks',ok:true,restart:!!window.announcementRestart,checks});
 }catch(error){chrome.webview.postMessage({type:'announcementChecks',ok:false,checks,error:error.stack||String(error)});}
})();
