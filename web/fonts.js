'use strict';
// Installed Windows / Microsoft Office font catalog and safe Canvas 2D CSS quoting.
window.IOWOFonts=(()=>{
 const defaults=['Aptos','Arial','Arial Black','Bahnschrift','Book Antiqua','Bookman Old Style','Calibri','Calibri Light','Cambria','Candara','Cascadia Code','Cascadia Mono','Century','Century Gothic','Century Schoolbook','Comic Sans MS','Consolas','Constantia','Corbel','Courier New','Ebrima','Franklin Gothic Medium','Gabriola','Gadugi','Garamond','Georgia','Impact','Ink Free','Javanese Text','Leelawadee UI','Lucida Console','Lucida Sans Unicode','Malgun Gothic','Microsoft Himalaya','Microsoft JhengHei','Microsoft New Tai Lue','Microsoft PhagsPa','Microsoft Sans Serif','Microsoft Tai Le','Microsoft YaHei','Microsoft Yi Baiti','MingLiU-ExtB','Mongolian Baiti','MS Gothic','MV Boli','Myanmar Text','Nirmala UI','Palatino Linotype','Rockwell','Segoe Print','Segoe Script','Segoe UI','Segoe UI Black','Segoe UI Light','Segoe UI Semibold','Sitka Banner','Sitka Display','Sitka Heading','Sitka Small','Sitka Subheading','Sitka Text','SimSun','Sylfaen','Tahoma','Times New Roman','Trebuchet MS','Verdana','Yu Gothic'];
 let catalog=[...defaults];
 const subscribers=new Set();
 function validName(value){const name=String(value||'').trim();return name.length>0&&name.length<=120&&!name.startsWith('@')&&!/[\r\n;{}<>\\]/.test(name)?name:'';}
 function clean(value,fallback='Segoe UI',allowInherit=false){
  if(allowInherit&&value==='inherit')return 'inherit';
  const name=validName(value);if(!name)return fallback;
  return catalog.find(f=>f.toLowerCase()===name.toLowerCase())||name;
 }
 function css(value,fallback='Segoe UI'){return '"'+clean(value,fallback).replace(/"/g,'')+'"';}
 function populate(select,allowInherit=false,selected=select?.value){
  if(!select)return;
  select.dataset.allowInherit=String(!!allowInherit);
  subscribers.add(select);
  const current=selected??select.value,opts=allowInherit?[new Option('Follow text font','inherit')]:[];
  for(const font of catalog){const opt=new Option(font,font);opt.style.fontFamily='"'+font.replace(/"/g,'')+'", "Segoe UI", sans-serif';opts.push(opt);}
  select.replaceChildren(...opts);
  if(allowInherit&&current==='inherit')select.value='inherit';
  else if(current){
   const match=catalog.find(f=>f.toLowerCase()===String(current).toLowerCase());
   if(match)select.value=match;
   else if(validName(current)){const custom=new Option(current,current);select.add(custom);select.value=current;}
  }
 }
 function set(list){
  if(!Array.isArray(list)||!list.length)return;
  const map=new Map();
  for(const item of [...defaults,...list]){const name=validName(item);if(name&&!map.has(name.toLowerCase()))map.set(name.toLowerCase(),name);}
  const next=[...map.values()].sort((a,b)=>a.localeCompare(b,undefined,{sensitivity:'base'}));
  if(JSON.stringify(next)===JSON.stringify(catalog))return;
  catalog=next;
  for(const select of [...subscribers]){if(!select.isConnected){subscribers.delete(select);continue;}populate(select,select.dataset.allowInherit==='true',select.value);}
  window.dispatchEvent(new Event('iowofontschange'));
 }
 if(window.chrome?.webview){
  chrome.webview.addEventListener('message',e=>{if(e.data?.type==='suiteData'&&Array.isArray(e.data.fonts))set(e.data.fonts);});
 }
 return {list:()=>[...catalog],clean,css,set,populate};
})();
