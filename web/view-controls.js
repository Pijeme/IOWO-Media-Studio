'use strict';
window.IOWOView={
  create:()=>({zoom:1,panX:0,panY:0,locked:false,interacting:false}),
  zoomFromSlider:value=>Math.pow(2,Number(value)/50),
  sliderFromZoom:zoom=>Math.log2(zoom)*50,
  step(view,seconds,normalZoom=1){
    if(view.locked||view.interacting)return;
    // Unlocked framing removes 70% of the remaining offset each second.
    const keep=Math.pow(.3,Math.max(0,seconds));
    for(const [key,normal] of [['zoom',normalZoom],['panX',0],['panY',0]]){
      view[key]=normal+(view[key]-normal)*keep;
      if(Math.abs(view[key]-normal)<.001)view[key]=normal;
    }
  },
  reset(view,normalZoom=1){view.zoom=normalZoom;view.panX=0;view.panY=0;}
};
