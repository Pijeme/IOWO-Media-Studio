'use strict';
window.IOWOBattery={display(source,now=performance.now()){
 if(!source?.connected&&!source?.live)return {text:'Phone offline',title:'Battery status is available while the phone is connected.'};
 const fresh=Number.isFinite(source.batteryAt)&&now-source.batteryAt<45000;
 if(fresh&&Number.isFinite(source.battery))return {text:Math.round(source.battery)+'%'+(source.charging?' ⚡':''),title:'Phone-reported battery'+(source.charging?' · Charging':''),low:source.battery<=20&&!source.charging};
 if(fresh&&source.batteryReason==='unsupported')return {text:'Battery unavailable',title:source.batteryBrowser==='iOS browser'?'Safari and iOS browsers do not expose battery percentage to this camera page. Check the phone itself.':'This browser does not expose battery percentage.'};
 if(fresh&&source.batteryReason==='blocked')return {text:'Battery unavailable',title:'The browser blocked battery reporting.'};
 return {text:'Battery pending',title:'Waiting for a current battery report from the phone.'};
}};
