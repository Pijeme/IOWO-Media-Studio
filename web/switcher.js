'use strict';
// Transition state is separate from transport and rendering. Repeated presses
// do not restart a transition; unavailable sources never replace good output.
class CameraSwitcher {
  constructor(available, duration=250) { this.available=available; this.duration=duration; this.active=0; this.started=0; this.transitioning=false; }
  select(camera, now) {
    if(camera===this.active)return {changed:false};
    if(camera!==0 && !this.available(camera))return {changed:false,error:'That camera is not connected. The current output is unchanged.'};
    const previous=this.active;this.active=camera;this.started=now;this.transitioning=true;
    return {changed:true,previous,camera};
  }
  progress(now) {if(!this.transitioning)return 1;const t=Math.min(1,Math.max(0,(now-this.started)/this.duration));if(t===1)this.transitioning=false;return t;}
}
window.CameraSwitcher=CameraSwitcher;
