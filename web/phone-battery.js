'use strict';
(()=>{
 let manager=null,reason=typeof navigator.getBattery==='function'?'pending':'unsupported';
 const browser=/iPhone|iPad|iPod/.test(navigator.userAgent)?'iOS browser':/Android/.test(navigator.userAgent)?'Android browser':'browser';
 function report(){const valid=manager&&Number.isFinite(manager.level)&&manager.level>=0&&manager.level<=1;send({type:'batteryStatus',supported:!!valid,reason:valid?'available':reason,browser,level:valid?Math.round(manager.level*100):null,charging:valid&&typeof manager.charging==='boolean'?manager.charging:null});}
 window.iowoPhoneBattery={report};
 if(typeof navigator.getBattery==='function')Promise.resolve().then(()=>navigator.getBattery()).then(value=>{manager=value;reason='unavailable';manager.addEventListener('levelchange',report);manager.addEventListener('chargingchange',report);report();}).catch(()=>{manager=null;reason='blocked';report();});
 report();setInterval(report,15000);document.addEventListener('visibilitychange',()=>{if(document.visibilityState==='visible')report();});
})();
