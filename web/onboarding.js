'use strict';
(()=>{
 const $=id=>document.getElementById(id),h=window.chrome.webview,L=window.iowoLiveStudio;
 // This optional startup module is independent from rendering, audio and scene initialization.
 if(!L||!$('setupWizardButton'))return;
 const send=(type,extra={})=>h.postMessage({type,...extra});
 const wizard=L.dialog('firstRunWizard','Welcome to IOWO Media Studio');
 const support=L.dialog('dailyMissionSupport','Support the mission');
 wizard.classList.add('onboarding-dialog');support.classList.add('mission-support-dialog');
 const pages=[
 ['Welcome','Prepare your church for lyrics, Scripture, PowerPoint, announcements and live production. You can skip optional setup and return later.'],
 ['Hardware','Review your laptop’s detected specifications and optional recommendations. No features are removed because of hardware ratings.'],
 ['Church account','Connect using your authorized IOWO District 4 Tool account to download protected worship lyrics. You may continue offline without connecting.'],
 ['Offline libraries','Your installed Bible library needs no download. Download worship lyrics for offline use when you have an internet connection.'],
 ['Operating mode','Full Media Studio keeps all supported features enabled. Presentation Only is optional and can be changed later.'],
 ['Equipment','Connect the laptop by Ethernet LAN cable to the router. Phones must join the same router’s Wi-Fi, not guest Wi-Fi or mobile data.'],
 ['Finish','Review your setup. You can change every setting later.']
 ];
 let info=null,step=0,connected=false,busy=false,autoAfterLogin=false,shownWizard=false,shownSupport=false,finished=false,mode='full',songMessage='',downloaded=false;
 const node=(tag,text='',attrs={})=>L.node(tag,text,attrs);
 const progress=node('div','',{class:'onboard-progress'}),content=node('section','',{class:'onboard-content'}),foot=node('div','',{class:'onboard-footer'}),back=node('button','Back'),next=node('button','Next',{class:'primary'}),later=node('button','Finish later');foot.append(back,later,next);wizard.append(progress,content,foot);
 function line(t,kind=''){content.appendChild(node('p',t,kind?{class:kind}:{}));}
 function action(label,fn){const b=node('button',label,{type:'button'});b.onclick=fn;content.appendChild(b);return b;}
 function render(){if(!wizard.open)return;progress.textContent='Step '+(step+1)+' of '+pages.length+' · '+pages[step][0];content.replaceChildren(node('h3',pages[step][0]));line(pages[step][1]);
 if(step===1){line($('setupHardware')?.textContent||'Detecting hardware…');line($('setupRecommendation')?.textContent||'Recommendations available in Settings → Performance.');action('Apply recommended settings',()=>$('setupApplyHardware')?.click());}
 if(step===2){line(connected?'Church account connected.':'No account connected.');const label=node('label',''),cb=node('input','',{type:'checkbox'});cb.checked=true;label.append(cb,document.createTextNode(' Download online songs after successful login (archive matching local edits).'));content.appendChild(label);const b=action(connected?'Account already connected':'Connect church account',()=>{autoAfterLogin=cb.checked;send('accountConnect');});b.disabled=connected||busy;line(songMessage,'onboard-note');}
 if(step===3){line(info?.bibleInstalled?'Bible database included on this computer — available offline.':'Bible database not found. Contact the distributor for the authorized installation package.','onboard-note');line(songMessage||'English, Cebuano and Tagalog lyrics can be downloaded after login.');const b=action('Download online songs',()=>{if(confirm('Download verified lyrics? Matching local edits are archived; setlists are kept.')){busy=true;send('accountSync');render();}});b.disabled=!connected||busy;if(downloaded)line('Download completed. Your songs are available offline.');}
 if(step===4){const select=node('select');select.append(new Option('Full Media Studio','full'),new Option('Presentation Only','presentation'));select.value=$('operatingMode')?.value||mode;select.onchange=()=>{mode=select.value;const existing=$('operatingMode');if(existing){existing.value=mode;existing.dispatchEvent(new Event('change'));}};content.appendChild(select);if(info?.windowsBuild>0&&info.windowsBuild<22000)line('Windows 10: IOWO virtual webcam is not yet supported. Other compatible features remain accessible.','onboard-note');}
 if(step===5){line(info?.networkReady?'Local network configured. Install and trust the Studio certificate on each phone before camera pairing.':'Local phone network is not configured. Connect Ethernet to the router, then run the Network Setup shortcut.','onboard-note');line('Second Screen: extend Windows displays. Audio: choose the mixer and, for Facebook audio, install VB-CABLE if needed. Facebook: choose the built-in browser or Chrome in Live mode.');}
 if(step===6){line('Church account: '+(connected?'connected':'not connected')+' · Bible: '+(info?.bibleInstalled?'installed':'not installed')+' · Lyrics: '+(downloaded?'download completed':'download later if needed'));line('Operating mode: '+($('operatingMode')?.selectedOptions[0]?.textContent||mode));line('Use Settings for phone pairing, displays, audio and performance.');}
 back.disabled=step===0;next.textContent=step===pages.length-1?'Finish setup':'Next';next.disabled=busy;
 }
 function openWizard(){step=0;shownWizard=true;if(!wizard.open)L.open(wizard);render();send('accountInfo');}
 back.onclick=()=>{step=Math.max(0,step-1);render();};
 later.onclick=()=>{wizard.close();};
 next.onclick=()=>{if(busy)return;if(step<pages.length-1){step++;render();return;}finished=true;send('onboardingFinish');const old=$('finishSetup');if(old)old.click();wizard.close();};
 $('setupWizardButton').onclick=()=>{if($('settingsDialog').open)$('settingsDialog').close();openWizard();};
 // Daily reminder is independent of login, account and payment. Never blocks access to the app.
 const supportBody=node('div','',{class:'mission-support-body'});
 supportBody.innerHTML='<div class="mission-eyebrow">SUPPORT THE MISSION</div><h3>Help keep this ministry tool moving forward.</h3><p>IOWO Media Studio is free to use. If it has been a blessing to your church, you may consider supporting its continued development. Voluntary gifts help cover hosting, domain, maintenance and other service costs.</p><p class="mission-voluntary">Completely voluntary — access is never paywalled.</p><div class="mission-gcash"><strong>GCash</strong><div class="mission-number">0917 165 5575</div><div>Pijeme Franco Walawala</div></div><div class="mission-actions"><button id="missionCopy" type="button">Copy GCash number</button><button id="missionContinue" type="button" class="primary">Continue to Studio</button></div><p id="missionCopyStatus" role="status"></p><p class="mission-thanks">Your prayers and support are greatly appreciated. To God be all the glory!</p>';
 support.appendChild(supportBody);$('missionCopy').onclick=()=>send('supportCopy');$('missionContinue').onclick=()=>support.close();
 function maybeShow(){if(!info||document.querySelector('dialog[open]'))return;if(info.firstRun&&!shownWizard&&!finished){openWizard();return;}if(info.supportDue&&!shownSupport){shownSupport=true;L.open(support);send('supportShown');}}
 wizard.addEventListener('close',()=>{if(autoAfterLogin&&!connected)autoAfterLogin=false;setTimeout(maybeShow,120);});
 h.addEventListener('message',e=>{const m=e.data;if(m.type==='onboardingState'){startupDeadline=Date.now()+30000;info=m;connected=!!m.connected;setTimeout(maybeShow,500);}else if(m.type==='onboardingFinished'){finished=true;if(info)info.firstRun=false;}else if(m.type==='accountBusy'){busy=true;songMessage=m.message||'Working…';if(wizard.open)render();}else if(m.type==='accountState'){busy=false;connected=!!m.connected;songMessage=m.message||'';if(autoAfterLogin){autoAfterLogin=false;if(connected){busy=true;step=3;send('accountSync');}}if(wizard.open)render();}else if(m.type==='accountDownloadResult'){busy=false;downloaded=!!m.ok;songMessage=m.message||'';if(wizard.open)render();}else if(m.type==='hardwareAssessment'||m.type==='performance'){if(wizard.open&&step===1)render();}else if(m.type==='supportCopyResult')$('missionCopyStatus').textContent=m.ok?'GCash number copied.':'Could not copy. Select the displayed number manually.';});
 let startupDeadline=0;const startupTimer=setInterval(()=>{if(startupDeadline&&Date.now()>startupDeadline){clearInterval(startupTimer);return;}maybeShow();if(info&&(!info.firstRun||shownWizard||finished)&&(!info.supportDue||shownSupport))clearInterval(startupTimer);},500);
})();