'use strict';
window.IOWOFraming={rotation(source,options={}){
  const w=source.videoWidth||source.width,h=source.videoHeight||source.height;
  return options.landscape?(h>w?90:0):Number(options.rotation||0);
},draw(context,source,options={}){
  const sw=source.videoWidth || source.width,sh=source.videoHeight || source.height;
  if(!sw || !sh)return;
  const rotation=this.rotation(source,options),quarter=rotation%180!==0;
  const rw=quarter?sh:sw,rh=quarter?sw:sh,w=context.canvas.width,h=context.canvas.height;
  const scale=((options.fit||source.iowoFit)==='fill'?Math.max(w/rw,h/rh):Math.min(w/rw,h/rh))*Math.max(.25,Math.min(4,options.zoom||1));
  context.save();context.translate(w/2+(options.panX||0)*w/2,h/2+(options.panY||0)*h/2);context.rotate(rotation*Math.PI/180);context.scale(scale,scale);
  context.drawImage(source,-sw/2,-sh/2,sw,sh);context.restore();
}};
