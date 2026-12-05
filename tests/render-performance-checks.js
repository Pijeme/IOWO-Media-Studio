(()=>{
 const source=document.createElement('canvas');source.width=3840;source.height=2160;const s=source.getContext('2d');s.fillStyle='#124b62';s.fillRect(0,0,3840,2160);s.fillStyle='#ffcc44';s.fillRect(0,0,1920,1080);const results=[];
 for(const [read,quality] of [[true,'high'],[true,'low'],[false,'low'],[false,'high']]){const c=document.createElement('canvas');c.width=1280;c.height=720;const ctx=c.getContext('2d',{alpha:false,willReadFrequently:read});ctx.imageSmoothingQuality=quality;const start=performance.now();for(let i=0;i<16;i++){s.fillStyle=i%2?'#aa2255':'#22aa55';s.fillRect(i*10,0,10,10);ctx.drawImage(source,0,0,1280,720);ctx.getImageData(0,0,1280,720);}results.push({read,quality,msPerFrame:Math.round((performance.now()-start)/16*100)/100});c.width=c.height=1;}
 return {source:'changing 4K canvas to 720p + frame readback',results};
})()
