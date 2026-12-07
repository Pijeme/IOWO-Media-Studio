'use strict';
(()=>{
 const L=iowoLiveStudio,$=id=>document.getElementById(id);
 const button=L.node('button','🎧 Headphones: Off',{id:'laptopListen','aria-label':'Headphone listening','aria-pressed':'false',title:'Listen through the headphone device selected in Audio setup. Does not mute Facebook.'});
 const label=L.node('label','Headphone Volume',{class:'headphone-volume-label'});
 const volume=L.node('input','',{id:'laptopListenVolume',type:'range',min:'-60',max:'0',step:'.5',value:'-30','aria-label':'Headphone volume in dB'});
 const reference=L.node('button','0 dB',{id:'laptopListenUnity',type:'button',title:'Remove headphone attenuation only. Facebook level stays unchanged.'});
 const caption=L.node('span','Headphone Volume'),heading=L.node('span','',{class:'headphone-volume-heading'});label.textContent='';heading.append(caption,reference);
 const status=L.node('span','Listening off',{id:'laptopListenStatus','aria-live':'polite'});label.append(heading,volume);
 function refresh(){if(!button.isConnected)$('audioMaster').append(button,label,status);const state=L.state(),m=state.profile?.mix.master,on=!!state.monitorActive&&!m?.monitorMute;button.textContent=on?'🎧 Headphones: On':'🎧 Headphones: Off';button.setAttribute('aria-pressed',String(on));if(!volume.matches(':active')&&document.activeElement!==volume)volume.value=m?.monitorDb??-30;status.textContent=on?(state.profile.mix.channels.some(c=>c.enabled&&c.solo)?'PFL · selected channels':'Live mix')+' · '+Number(m.monitorDb).toFixed(1)+' dB':'Listening off · '+Number(m?.monitorDb??-30).toFixed(1)+' dB';}
 button.onclick=()=>L.send('audioListen',{enable:!(L.state().monitorActive&&!L.state().profile?.mix.master.monitorMute)});
 volume.oninput=()=>{const p=L.state().profile;if(!p)return;p.mix.master.monitorDb=Number(volume.value);L.profileChanged();status.textContent=Number(volume.value).toFixed(1)+' dB';};
 reference.onclick=()=>{const p=L.state().profile;if(!p)return;p.mix.master.monitorDb=0;volume.value=0;L.profileChanged();refresh();};
 volume.title='Headphone attenuation only: 0 dB is full software level. Facebook volume is separate.';
 window.addEventListener('audiostatechange',refresh);refresh();
 window.iowoLaptopListen={stop:()=>L.send('audioListen',{enable:false})};
})();
