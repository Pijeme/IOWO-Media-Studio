'use strict';
(()=>{
 const L=iowoLiveStudio,$=id=>document.getElementById(id);
 const button=L.node('button','🎧 Headphones: Off',{id:'laptopListen','aria-label':'Headphone listening','aria-pressed':'false',title:'Listen through the headphone device selected in Audio setup. Does not mute Facebook.'});
 const label=L.node('label','Headphone Volume',{class:'headphone-volume-label'});
 const volume=L.node('input','',{id:'laptopListenVolume',type:'range',min:'-60',max:'0',step:'.5',value:'-30','aria-label':'Headphone volume in dB'});
 const status=L.node('span','Listening off',{id:'laptopListenStatus','aria-live':'polite'});label.appendChild(volume);
 function refresh(){if(!button.isConnected)$('audioMaster').append(button,label,status);const state=L.state(),m=state.profile?.mix.master,on=!!state.monitorActive&&!m?.monitorMute;button.textContent=on?'🎧 Headphones: On':'🎧 Headphones: Off';button.setAttribute('aria-pressed',String(on));if(!volume.matches(':active')&&document.activeElement!==volume)volume.value=m?.monitorDb??-30;status.textContent=on?(state.profile.mix.channels.some(c=>c.enabled&&c.solo)?'PFL · selected channels':'Live mix')+' · '+Number(m.monitorDb).toFixed(1)+' dB':'Listening off';}
 button.onclick=()=>L.send('audioListen',{enable:!(L.state().monitorActive&&!L.state().profile?.mix.master.monitorMute)});
 volume.oninput=()=>{const p=L.state().profile;if(!p)return;p.mix.master.monitorDb=Number(volume.value);L.profileChanged();status.textContent=Number(volume.value).toFixed(1)+' dB';};
 window.addEventListener('audiostatechange',refresh);refresh();
 window.iowoLaptopListen={stop:()=>L.send('audioListen',{enable:false})};
})();
