(()=>{
 const checks=[],check=(ok,label)=>{checks.push({ok:!!ok,label});if(!ok)throw Error(label);};
 try{
  const d=document,t=iowoTest,$=id=>d.getElementById(id),deck=d.querySelector('.monitor-deck'),program=t.canvas,lyrics=JSON.stringify(iowoSongWorkspace.state().current);
  t.toggleDemo(true);t.select(1);t.render(t.switcher.started+251,true);const peers=[...d.querySelectorAll('#sourceGrid video')];
  $('sermonMode').click();check(d.body.dataset.workspace==='sermon'&&!$('sermonWorkspace').hidden&&$('songWorkspace').hidden,'Sermon replaces only the lower Song workspace');
  check(d.querySelector('.monitor-deck')===deck&&t.canvas===program&&t.switcher.active===1,'Sermon navigation retains the existing monitors, camera and canvas');
  check($('sermonTranslation').options.length===3,'The Bible workspace identifies NIV, CEBOCB and TCB');
  $('sermonPowerPointTab').click();check(!$('sermonPowerPointPanel').hidden&&!$('sermonSlideNavigation').hidden&&$('sermonBiblePanel').hidden,'PowerPoint shows the presentation library and slide navigation');
  const list=$('sermonVerseListTitle').closest('.sermon-column'),preview=$('sermonScriptureTitle').closest('.sermon-column');check(!list.hidden&&list.parentElement===preview.parentElement&&list.getBoundingClientRect().right<=preview.getBoundingClientRect().left,'Verse List stays to the left of Scripture Preview');
  const visualBefore=JSON.stringify(iowoSuite.visualApi.snapshot().active);$('presentationOptions').click();check($('presentationOptionsDialog').open&&$('presentationOptionsDialog').contains($('sermonRescan')),'Presentation maintenance remains accessible');$('closePresentationOptions').click();check(JSON.stringify(iowoSuite.visualApi.snapshot().active)===visualBefore,'Opening presentation options preserves Program');
  $('sermonDetectedTab').click();check(!$('sermonDetectedView').hidden&&$('sermonSlidesView').hidden,'Detected Scriptures is accessible beside slide controls');
  check(!$('sermonImport').disabled,'PowerPoint import is available');
  $('mediaMode').click();check(d.body.dataset.workspace==='media'&&!$('mediaWorkspace').hidden&&$('sermonWorkspace').hidden&&!$('sermonMediaTab'),'Media has its own workspace between Sermon and Live');$('sermonMode').click();
  $('sermonBibleTab').click();check($('sermonNavigationColumn').hidden&&$('sermonBibleBack')&&$('sermonBibleBreadcrumbs'),'Bible navigation is consolidated in one panel with Back and breadcrumbs');$('sermonScriptureSettings').click();check($('sermonStyleDialog').open,'The labeled Scripture settings opens its live formatting controls');
  $('sermonStylePosition').value='upper2';$('sermonStylePosition').dispatchEvent(new Event('change'));check($('sermonScriptureLayout').value==='upper2','Settings position updates the lower quick-position control');
  $('sermonScriptureLayout').value='full';$('sermonScriptureLayout').dispatchEvent(new Event('change'));check($('sermonStylePosition').value==='full','Quick position updates the settings design');$('closeSermonStyle').click();
  check(!d.querySelector('[aria-labelledby=sermonScriptureTitle] button[title*=publishing]')&&$('sermonClearScripture')&&$('sermonPreviousPage')&&$('sermonNextPage'),'Scripture uses direct verse clicks and page controls instead of Take Live');
  $('songMode').click();$('sermonMode').click();$('liveMode').click();check(JSON.stringify(iowoSongWorkspace.state().current)===lyrics&&t.switcher.active===1,'Switching Song/Sermon/Live preserves the live camera and lyric cursor');
  check(peers.every((video,i)=>d.querySelectorAll('#sourceGrid video')[i]===video),'The design does not recreate camera elements');
  iowoVisuals.setTab('cameras');t.toggleDemo(false);return {ok:true,checks};
 }catch(error){return {ok:false,error:error.message,checks};}
})()
