'use strict';
// Offline outline recognition, safe rich-text paste parsing, and cached overlay rendering.
window.IOWONotesModel=(()=>{
 const number=(v,min,max,fallback)=>Number.isFinite(Number(v))?Math.max(min,Math.min(max,Number(v))):fallback;
 const hexColor=(v,fallback)=>/^#[a-f\d]{6}$/i.test(v)?v.toLowerCase():fallback;
 const base={font:'Arial',titleSize:76,pointSize:58,subSize:46,bodySize:46,color:'#ffffff',titleColor:'#ffe49b',pointColor:'#ffffff',subColor:'#ffffff',background:'#000000',bgDim:35,outline:2,outlineColor:'#000000',shadow:6,align:'left',italic:false,titleBold:true,pointBold:true,subBold:false,bodyBold:false,spacing:1.2,margin:7};
 function cleanStyle(value={}){if(!value||typeof value!=='object')value={};const bodyColor=hexColor(value.color,base.color);return {font:window.IOWOFonts?IOWOFonts.clean(value.font,base.font):base.font,...Object.fromEntries(['titleSize','pointSize','subSize','bodySize'].map(k=>[k,number(value[k],16,160,base[k])])),color:bodyColor,titleColor:hexColor(value.titleColor,base.titleColor),pointColor:hexColor(value.pointColor,base.pointColor),subColor:hexColor(value.subColor,bodyColor),background:hexColor(value.background,base.background),bgDim:number(value.bgDim,0,95,base.bgDim),outline:number(value.outline,0,16,base.outline),outlineColor:hexColor(value.outlineColor,base.outlineColor),shadow:number(value.shadow,0,30,base.shadow),align:['left','center','right'].includes(value.align)?value.align:base.align,italic:!!value.italic,titleBold:value.titleBold!==false,pointBold:value.pointBold!==false,subBold:!!value.subBold,bodyBold:!!value.bodyBold,spacing:number(value.spacing,1,1.8,base.spacing),margin:number(value.margin,3,16,base.margin)};}

 const colorProbe=document.createElement('canvas').getContext('2d');
 function parseCssColor(raw){
  const s=String(raw||'').trim();if(!s||s==='transparent'||s==='inherit'||s==='initial'||s==='unset'||s==='none'||s==='currentcolor')return null;
  let r,g,b,a=1,m;
  if((m=/^#([a-f\d]{3})$/i.exec(s))){r=parseInt(m[1][0]+m[1][0],16);g=parseInt(m[1][1]+m[1][1],16);b=parseInt(m[1][2]+m[1][2],16);}
  else if((m=/^#([a-f\d]{6})$/i.exec(s))){r=parseInt(m[1].slice(0,2),16);g=parseInt(m[1].slice(2,4),16);b=parseInt(m[1].slice(4,6),16);}
  else if((m=/^rgba?\(\s*([\d.]+)\s*,\s*([\d.]+)\s*,\s*([\d.]+)(?:\s*[,/]\s*([\d.]+))?\s*\)$/i.exec(s))){r=Number(m[1]);g=Number(m[2]);b=Number(m[3]);a=m[4]===undefined?1:Number(m[4]);}
  else{colorProbe.fillStyle='#010203';colorProbe.fillStyle=s;const resolved=colorProbe.fillStyle;if(resolved==='#010203'&&s.toLowerCase()!=='#010203')return null;return parseCssColor(resolved);}
  if(!Number.isFinite(r)||!Number.isFinite(g)||!Number.isFinite(b)||a<=0.05)return null;
  r=Math.max(0,Math.min(255,Math.round(r)));g=Math.max(0,Math.min(255,Math.round(g)));b=Math.max(0,Math.min(255,Math.round(b)));
  const hex='#'+[r,g,b].map(n=>n.toString(16).padStart(2,'0')).join(''),max=Math.max(r,g,b)/255,min=Math.min(r,g,b)/255,lum=(0.2126*r+0.7152*g+0.0722*b)/255,sat=max===0?0:(max-min)/max;
  return {hex,lum,sat,a};
 }
 function isLightHex(hex){const c=parseCssColor(hex);return !!c&&c.lum>0.62;}
 const genericFonts=new Set(['sans-serif','serif','monospace','cursive','fantasy','system-ui','-apple-system','blinkmacsystemfont','ui-sans-serif','ui-serif','ui-monospace','inherit','initial','unset','segoe ui']);
 function parseFontFamily(raw){
  if(!raw)return '';
  for(const part of String(raw).split(',')){
   const name=part.trim().replace(/^["']|["']$/g,'').trim();
   if(!name||genericFonts.has(name.toLowerCase()))continue;
   return window.IOWOFonts?IOWOFonts.clean(name,''):name;
  }
  return '';
 }
 function cleanSpan(s){
  if(!s||typeof s!=='object')return null;
  const text=String(s.text||'').slice(0,250000);if(!text)return null;
  const out={text};
  if(s.bold)out.bold=true;if(s.italic)out.italic=true;if(s.underline)out.underline=true;
  if(hexColor(s.color,''))out.color=hexColor(s.color,'');
  if(hexColor(s.highlight,''))out.highlight=hexColor(s.highlight,'');
  if(s.font){const f=window.IOWOFonts?IOWOFonts.clean(s.font,''):String(s.font).trim();if(f)out.font=f;}
  return out;
 }
 function mergeSpans(list){
  const out=[];
  for(const item of list){
   const sp=cleanSpan(item);if(!sp)continue;
   const prev=out[out.length-1];
   if(prev&&!!prev.bold===!!sp.bold&&!!prev.italic===!!sp.italic&&!!prev.underline===!!sp.underline&&(prev.color||'')===(sp.color||'')&&(prev.highlight||'')===(sp.highlight||'')&&(prev.font||'')===(sp.font||''))prev.text+=sp.text;
   else out.push(sp);
  }
  return out;
 }
 function trimSpans(list){
  const spans=mergeSpans(list);
  while(spans.length){spans[0].text=spans[0].text.replace(/^\s+/,'');if(!spans[0].text)spans.shift();else break;}
  while(spans.length){const last=spans[spans.length-1];last.text=last.text.replace(/\s+$/,'');if(!last.text)spans.pop();else break;}
  return spans;
 }
 function sliceSpans(list,dropCount){
  let rem=dropCount;const out=[];
  for(const sp of list){
   if(rem>=sp.text.length){rem-=sp.text.length;continue;}
   out.push({...sp,text:rem>0?sp.text.slice(rem):sp.text});rem=0;
  }
  return trimSpans(out);
 }
 function hasRichFormatting(spans){return spans.some(s=>s.bold||s.italic||s.underline||s.color||s.highlight||s.font);}

 const inlineRegex=/\\([\\`*_{}[\]()#+\-.!~>|])|`([^`\n]+)`|\[([^\n\]]+)\]\((?:[^)\s]+)(?:\s+"[^"\n]*")?\)|\*\*\*(?=\S)((?:(?!\*\*\*)[^\n])+?)(?<=\S)\*\*\*|(?<!\w)___(?=\S)((?:(?!___)[^\n])+?)(?<=\S)___(?!\w)|\*\*((?:(?!\*\*)[^\n])+)\*\*|(?<!\w)__((?:(?!__)[^\n])+)__(?!\w)|~~((?:(?!~~)[^\n])+)~~|(?<!\*)\*(?!\s|\*)([^*\n]+?)(?<!\s|\*)\*(?!\*)|(?<!\w)_(?!\s|_)([^_\n]+?)(?<!\s|_)_(?!\w)/gu;
 function parseInline(input,inherit={}){
  const source=String(input||''),out=[];let last=0;
  const push=(raw,fmt)=>{const text=raw.replace(/(?:^\*{2,}(?=\S)|(?<=\S)\*{2,}$)/g,'');if(!text)return;out.push({...fmt,text});};
  for(const m of source.matchAll(inlineRegex)){
   if(m.index>last)push(source.slice(last,m.index),inherit);
   last=m.index+m[0].length;
   if(m[1]!==undefined)push(m[1],inherit);
   else if(m[2]!==undefined)push(m[2],inherit);
   else if(m[3]!==undefined)out.push(...parseInline(m[3],inherit).spans);
   else if(m[4]!==undefined||m[5]!==undefined)out.push(...parseInline(m[4]??m[5],{...inherit,bold:true,italic:true}).spans);
   else if((m[6]!==undefined||m[7]!==undefined)&&/\S/.test(m[6]??m[7]))out.push(...parseInline(m[6]??m[7],{...inherit,bold:true}).spans);
   else if(m[8]!==undefined&&/\S/.test(m[8]))out.push(...parseInline(m[8],inherit).spans);
   else if(m[9]!==undefined||m[10]!==undefined)out.push(...parseInline(m[9]??m[10],{...inherit,italic:true}).spans);
   else push(m[0],inherit);
  }
  if(last<source.length)push(source.slice(last),inherit);
  const spans=mergeSpans(out);
  return {text:spans.map(s=>s.text).join(''),spans};
 }
 function unwrapLine(value){
  let text=value.trim(),bold=false,italic=false,m;
  while(text){
   if((m=/^\*\*\*(?=\S)((?:(?!\*\*\*)[^\n])+?)(?<=\S)\*\*\*$/.exec(text))||(m=/^___(?=\S)((?:(?!___)[^\n])+?)(?<=\S)___$/.exec(text))){text=m[1].trim();bold=italic=true;}
   else if(((m=/^\*\*((?:(?!\*\*)[^\n])+)\*\*$/.exec(text))||(m=/^__((?:(?!__)[^\n])+)__$/.exec(text)))&&/\S/.test(m[1])){text=m[1].trim();bold=true;}
   else if((m=/^\*(?!\s|\*)([^*\n]+?)(?<!\s|\*)\*$/.exec(text))||(m=/^_(?!\s|_)([^_\n]+?)(?<!\s|_)_$/.exec(text))){text=m[1].trim();italic=true;}
   else if((m=/^\*{2,3}(?=\S)([^*\n]+?)(?<=\S)\*{1,3}$/.exec(text))||(m=/^\*{1,3}(?=\S)([^*\n]+?)(?<=\S)\*{2,3}$/.exec(text))){text=m[1].trim();bold=true;}
   else break;
  }
  return {text,bold,italic};
 }

 // Shared outline classifier used by both plain/Markdown text and rich-text lines.
 function boldLeadingLabel(spans,labelLen){
  if(!spans.length||labelLen<=0||spans[0].bold)return spans;
  const out=[];let rem=labelLen;
  for(const sp of spans){
   if(rem<=0){out.push(sp);continue;}
   if(sp.text.length<=rem){out.push({...sp,bold:true});rem-=sp.text.length;}
   else{out.push({...sp,text:sp.text.slice(0,rem),bold:true},{...sp,text:sp.text.slice(rem)});rem=0;}
  }
  return mergeSpans(out);
 }
 function classifyLines(slideChunks){
  const slides=[],lineRoles=new Map();let theme='';
  const setRole=(item,role,kind='')=>{if(item.el)lineRoles.set(item.el,{role,kind});};
  for(const chunk of slideChunks){
   let blocks=[],hasPoint=false,slideRank=0,hasAlpha=false;
   const flushSlide=()=>{if(blocks.length){slides.push({index:slides.length,start:chunk.start||0,end:chunk.end||0,blocks});blocks=[];hasPoint=false;slideRank=0;hasAlpha=false;}};
   for(const item of chunk.lines){
    const rawText=String(item.text||''),trimmed=rawText.trim();
    if(!trimmed||/^={3,}$/.test(trimmed))continue;
    if(/^(?:-\s*-\s*-[-\s]*|\*\s*\*\s*\*[\*\s]*|_\s*_\s*_[_\s]*)$/.test(trimmed)){flushSlide();continue;}
    const indented=!!item.indented||/^[\t ]+/.test(rawText);
    let work=trimmed.replace(/^>+\s*/,'').trim();if(!work)continue;
    const pastedRole=['theme','main','sub'].includes(item.hintRole)?item.hintRole:'';
    let mdRole='',match;
    if((match=/^(#{1,6})(?:\s+|(?=[*_`~]))(.+?)(?:\s+#+)?\s*$/.exec(work))){mdRole=match[1].length===1?'theme':match[1].length===2?'main':'sub';work=match[2].trim();}
    else if((match=/^(#{1,6})\s*$/.exec(work))){setRole(item,match[1].length===1?'theme':match[1].length===2?'main':'sub');continue;}
    const unwrapped=unwrapLine(work);work=unwrapped.text;const lineBold=unwrapped.bold,lineItalic=unwrapped.italic;
    work=work.replace(/^(?:\*{1,3}|_{1,3})\s*((?:theme|title|tema|paksa|pamagat|main\s*point|point|pangunahing\s*punto|punto|sub\s*point|subpoint)(?:\s+\d+)?\s*(?::|[-–—])?)\s*(?:\*{1,3}|_{1,3})\s*(?::|[-–—])?\s*/iu,(_,label)=>/[:\-–—]$/.test(label)?label+' ':label+': ');
    work=work.replace(/^(?:\*{1,3}|_{1,3})\s*((?:\d+(?:\.\d+)*|(?:X{1,3}(?:IX|IV|V?I{0,3})|IX|IV|V?I{1,3})|[A-Za-z])(?:[.):]|\s*[-–—]))\s*(?:\*{1,3}|_{1,3})\s+/u,'$1 ');
    let role='body',kind='',content=work,prefix='',dropPrefixLen=0,textLabelLen=0;
    if((match=/^(?:theme|title|tema|paksa|pamagat)\s*(?::\s*|[-–—]\s+)(.+)$/iu.exec(work))){role='theme';content=match[1];dropPrefixLen=work.length-match[1].length;}
    else if(/^(?:theme|title|tema|paksa|pamagat)\s*(?::|[-–—])\s*$/iu.test(work)){setRole(item,'theme');continue;}
    else if((match=/^(?:text|scripture|passage|verse|teksto)(\s*:\s*|\s*[-–—]\s+)(.+)$/iu.exec(work))){role='body';kind='text';content=work;textLabelLen=match[0].length-match[2].length;if(/\s$/.test(match[1]))textLabelLen=match[0].slice(0,textLabelLen).trimEnd().length;}
    else if(/^(?:text|scripture|passage|verse|teksto)\s*(?::|[-–—])\s*$/iu.test(work)){setRole(item,'body','text');continue;}
    else if((match=/^(?:main\s*point|point|pangunahing\s*punto|punto)(?:\s+(\d+))?\s*(?::\s*|[-–—]\s+)(.+)$/iu.exec(work))){role=mdRole||'main';content=match[2];prefix=match[1]?match[1]+'. ':'';dropPrefixLen=work.length-match[2].length;if(role==='main')slideRank=Math.max(slideRank,4);}
    else if(/^(?:main\s*point|point|pangunahing\s*punto|punto)(?:\s+\d+)?\s*(?::|[-–—])\s*$/iu.test(work)){setRole(item,mdRole||'main');continue;}
    else if((match=/^(?:sub\s*point|subpoint)\s*(?::\s*|[-–—]\s+)(.+)$/iu.exec(work))){role='sub';content=match[1];dropPrefixLen=work.length-match[1].length;}
    else if(/^(?:sub\s*point|subpoint)\s*(?::|[-–—])\s*$/iu.test(work)){setRole(item,'sub');continue;}
    else if((match=/^(\d+(?:\.\d+)+)([.):]|\s*[-–—])?\s+(.+)$/.exec(work))){role=mdRole==='theme'?'theme':'sub';content=match[3];prefix=match[1]+(match[2]||'')+' ';dropPrefixLen=work.length-match[3].length;}
    else if((match=/^(\d+|(?:X{1,3}(?:IX|IV|V?I{0,3})|IX|IV|V?I{1,3})|[A-Z])([.):]|\s*[-–—])\s+(.+)$/.exec(work))){
     const token=match[1],delim=match[2],itemRank=/^\d+$/.test(token)?2:!hasAlpha&&/^(?:X{1,3}(?:IX|IV|V?I{0,3})|IX|IV|V?I{1,3})$/.test(token)?3:/^[A-Z]$/.test(token)?(hasAlpha=true,1):3;
     if(mdRole){role=mdRole;if(role==='main')slideRank=Math.max(slideRank,itemRank,3);}
     else if(indented)role='sub';
     else if(!slideRank){role='main';slideRank=itemRank;}
     else{role=itemRank<slideRank?'sub':'main';if(role==='main'&&itemRank>slideRank)slideRank=itemRank;}
     content=match[3];prefix=token+delim+' ';dropPrefixLen=work.length-match[3].length;
    }else if((match=/^(\d+|(?:X{1,3}(?:IX|IV|V?I{0,3})|IX|IV|V?I{1,3})|[A-Z])([.):]|\s*[-–—])\s*$/.exec(work))){
     const token=match[1],itemRank=/^\d+$/.test(token)?2:!hasAlpha&&/^(?:X{1,3}(?:IX|IV|V?I{0,3})|IX|IV|V?I{1,3})$/.test(token)?3:/^[A-Z]$/.test(token)?1:3;
     setRole(item,mdRole||(indented?'sub':!slideRank?'main':itemRank<slideRank?'sub':'main'));continue;
    }else if((match=/^((?:x{0,2}(?:ix|iv|v?i{1,3})|[a-z]))([.):]|\s*[-–—])\s+(.+)$/.exec(work))){role=mdRole==='theme'?'theme':'sub';content=match[3];prefix=match[1]+match[2]+' ';dropPrefixLen=work.length-match[3].length;}
    else if((match=/^[-*+•–—▪▸◦]\s+(?:\[[ xX]\]\s+)?(.+)$/.exec(work))){role=mdRole||(hasPoint||indented?'sub':'main');content=match[1];prefix='• ';dropPrefixLen=work.length-match[1].length;}
    else if(/^[-*+•–—▪▸◦]\s*$/.test(work)){setRole(item,mdRole||(hasPoint||indented?'sub':'main'));continue;}
    else if(mdRole){role=mdRole;content=work;if(role==='main')slideRank=Math.max(slideRank,4);}
    else if(indented){role='sub';content=work;}
    else if(pastedRole){role=pastedRole;content=work;if(role==='main')slideRank=Math.max(slideRank,4);}
    else{const plainProbe=parseInline(work).text.trim();if(!blocks.length&&plainProbe.length<=100&&!/[.!?;]$/.test(plainProbe)){role=!slides.length?'theme':'main';if(role==='main')slideRank=Math.max(slideRank,4);}}

    let finalSpans;
    if(item.spans?.length&&hasRichFormatting(item.spans)){
     const rawJoined=item.spans.map(s=>s.text).join(''),leadTrim=rawJoined.length-rawJoined.trimStart().length;
     const contentIdx=dropPrefixLen>0?rawJoined.indexOf(content,leadTrim):leadTrim;
     const trimmedSpans=sliceSpans(item.spans,contentIdx>=0?contentIdx:leadTrim+dropPrefixLen);
     finalSpans=mergeSpans(trimmedSpans.flatMap(sp=>parseInline(sp.text,sp).spans));
    }else{
     finalSpans=parseInline(content,{...(lineBold?{bold:true}:{}),...(lineItalic?{italic:true}:{})}).spans;
    }
    if(textLabelLen>0)finalSpans=boldLeadingLabel(finalSpans,textLabelLen);
    const cleanText=finalSpans.map(s=>s.text).join('').trim();
    if(!kind&&/^(?:text|scripture|passage|verse|teksto)\s*(?::|[-–—])/iu.test(cleanText))kind='text';
    setRole(item,role,kind);
    if(!cleanText)continue;
    if(role==='theme'&&!theme)theme=cleanText;
    if((role==='main'||role==='theme')&&prefix!=='• ')hasPoint=true;
    blocks.push({role,text:cleanText,prefix,...(hasRichFormatting(finalSpans)?{spans:finalSpans}:{})});
   }
   flushSlide();
  }
  return {theme,slides,lineRoles};
 }

 function parse(value){
  const text=String(value||'').replace(/[\uFEFF\u200B]/g,'').replace(/\r\n?/g,'\n'),chunks=[];let offset=0;
  for(const part of text.split(/\n[\t ]*\n+/)){
   const start=offset;offset+=part.length;const separator=/^\n[\t ]*\n+/.exec(text.slice(offset));if(separator)offset+=separator[0].length;
   chunks.push({start,end:start+part.length,lines:part.split('\n').map(line=>({text:line}))});
  }
  return classifyLines(chunks);
 }

 // Safe allowlist parser for pasted Word, Google Docs, and ChatGPT HTML.
 function fromHtml(html){
  const doc=new DOMParser().parseFromString(String(html||''),'text/html');
  for(const bad of doc.body.querySelectorAll('script,style,meta,link,title,xml,noscript,iframe,object,embed'))bad.remove();
  const chunks=[];let currentLines=[];
  const breakSlide=()=>{if(currentLines.length){chunks.push({lines:currentLines});currentLines=[];}};
  const blockTags=new Set(['P','DIV','H1','H2','H3','H4','H5','H6','LI','BLOCKQUOTE','TR','PRE','SECTION','ARTICLE']);
  function styleFromElement(el,parent){
   const next={...parent},tag=el.tagName,st=el.style;
   if(tag==='B'||tag==='STRONG')next.bold=true;
   if(tag==='I'||tag==='EM')next.italic=true;
   if(tag==='U')next.underline=true;
   if(tag==='MARK')next.highlight='#fef08a';
   const fw=st?.fontWeight;if(fw&&(fw==='bold'||fw==='bolder'||Number(fw)>=600))next.bold=true;
   if(st?.fontStyle==='italic'||st?.fontStyle==='oblique')next.italic=true;
   if(st?.textDecoration?.includes('underline')||st?.textDecorationLine?.includes('underline'))next.underline=true;
   const fontRaw=st?.fontFamily||el.getAttribute?.('face');if(fontRaw){const f=parseFontFamily(fontRaw);if(f)next.font=f;}
   const colorRaw=st?.color||el.getAttribute?.('color');
   if(colorRaw){const c=parseCssColor(colorRaw);if(c&&(c.sat>0.15||c.lum>0.38))next.color=c.hex;}
   const bgRaw=st?.backgroundColor||el.getAttribute?.('bgcolor')||/(?:^|;)\s*mso-highlight\s*:\s*([^;]+)/i.exec(el.getAttribute?.('style')||'')?.[1];
   if(bgRaw){const c=parseCssColor(bgRaw);if(c&&(c.lum<0.94||c.sat>0.14))next.highlight=c.hex;}
   return next;
  }
  function collectInline(node,fmt,out){
   if(node.nodeType===3){const t=node.nodeValue.replace(/[\uFEFF\u200B\r]/g,'').replace(/\n+/g,' ');if(t)out.push({...fmt,text:t});return;}
   if(node.nodeType!==1)return;
   if(node.tagName==='BR'){out.push({br:true});return;}
   const next=styleFromElement(node,fmt);
   for(const child of node.childNodes)collectInline(child,next,out);
  }
  function pushInlineTokens(tokens,hintRole='',prefix='',indented=false){
   let buf=[];
   const flush=()=>{
    const spans=trimSpans(buf);buf=[];
    if(!spans.length)return false;
    const text=spans.map(s=>s.text).join('');
    if(prefix&&!/^(?:[-*+•–—▪▸◦]|\d+[.)]|[A-Za-z][.)])\s/.test(text)){
     const pSpan={...spans[0],text:prefix};delete pSpan.highlight;
     currentLines.push({text:prefix+text,spans:[pSpan,...spans],hintRole,indented});
    }else currentLines.push({text,spans,hintRole,indented});
    return true;
   };
   let emptyBreaks=0;
   for(const tok of tokens){
    if(tok.br){if(!flush()){emptyBreaks++;if(emptyBreaks>=1)breakSlide();}else emptyBreaks=0;}
    else{emptyBreaks=0;buf.push(tok);}
   }
   flush();
  }
  function walk(node,fmt,listDepth=0){
   if(node.nodeType===3){const t=node.nodeValue.replace(/[\uFEFF\u200B\r]/g,'');if(t.trim())currentLines.push({text:t.trim(),spans:[{...fmt,text:t.trim()}]});return;}
   if(node.nodeType!==1)return;
   const tag=node.tagName;
   if(tag==='HR'){breakSlide();return;}
   if(tag==='UL'||tag==='OL'){
    let n=0;
    for(const child of node.children){
     if(child.tagName==='LI'){
      n++;const childFmt=styleFromElement(child,fmt);
      const inlineTokens=[],nestedLists=[];
      for(const grand of child.childNodes){if(grand.nodeType===1&&(grand.tagName==='UL'||grand.tagName==='OL'))nestedLists.push(grand);else collectInline(grand,childFmt,inlineTokens);}
      pushInlineTokens(inlineTokens,listDepth>0?'sub':'',tag==='OL'?n+'. ':'• ',listDepth>0);
      for(const nl of nestedLists)walk(nl,childFmt,listDepth+1);
     }else walk(child,fmt,listDepth);
    }
    return;
   }
   const nextFmt=styleFromElement(node,fmt);
   if(blockTags.has(tag)){
    const hasBlockChild=[...node.children].some(c=>blockTags.has(c.tagName)||c.tagName==='UL'||c.tagName==='OL'||c.tagName==='HR');
    if(hasBlockChild){for(const child of node.childNodes)walk(child,nextFmt,listDepth);return;}
    const hintRole=tag==='H1'?'theme':tag==='H2'?'main':/^H[3-6]$/.test(tag)?'sub':'';
    if((tag==='H1'||tag==='H2')&&currentLines.length)breakSlide();
    const tokens=[];collectInline(node,nextFmt,tokens);
    const hasText=tokens.some(t=>!t.br&&/\S/.test(t.text||''));
    if(!hasText)breakSlide();
    else pushInlineTokens(tokens,hintRole,'',listDepth>0);
    return;
   }
   for(const child of node.childNodes)walk(child,nextFmt,listDepth);
  }
  walk(doc.body,{});breakSlide();
  return classifyLines(chunks);
 }

 // Render clean rich HTML inside the WRITE NOTES contenteditable editor (no # or ** signs).
 function toEditorHtml(outline){
  const esc=s=>String(s||'').replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;');
  const rows=[];
  for(const [si,slide] of (outline?.slides||[]).entries()){
   if(si>0)rows.push('<div class="notes-line notes-break"><br></div>');
   for(const block of slide.blocks||[]){
    const spans=block.spans?.length?block.spans:[{text:block.text}];
    const prefixHtml=block.prefix?'<span class="notes-prefix">'+esc(block.prefix)+'</span>':'';
    const bodyHtml=spans.map(sp=>{
     const styles=[];
     if(sp.color)styles.push('color:'+sp.color);
     if(sp.highlight){styles.push('background-color:'+sp.highlight);if(!sp.color&&isLightHex(sp.highlight))styles.push('color:#111827');}
     if(sp.font)styles.push('font-family:'+ (window.IOWOFonts?IOWOFonts.css(sp.font,''):'"'+esc(sp.font)+'"'));
     let h=esc(sp.text);
     if(sp.underline)h='<u>'+h+'</u>';
     if(sp.italic)h='<em>'+h+'</em>';
     if(sp.bold)h='<strong>'+h+'</strong>';
     return styles.length?'<span style="'+styles.join(';')+'">'+h+'</span>':h;
    }).join('');
    const pastedAttr=['theme','main','sub'].includes(block.role)?' data-pasted="'+esc(block.role)+'"':'';
    const kindAttr=/^(?:text|scripture|passage|verse|teksto)\s*(?::|[-–—])/iu.test(block.text)?' data-kind="text"':'';
    rows.push('<div class="notes-line" data-role="'+esc(block.role)+'"'+pastedAttr+kindAttr+'>'+prefixHtml+bodyHtml+'</div>');
   }
  }
  return rows.join('');
 }

 // Read the live contenteditable WRITE NOTES DOM back into structured slides + plain text.
 function parseElement(el){
  if(!el)return {theme:'',slides:[],plainText:'',lineRoles:new Map()};
  const chunks=[];let currentLines=[];const plainSlides=[];let currentPlain=[];
  const breakSlide=()=>{if(currentLines.length){chunks.push({lines:currentLines});currentLines=[];}if(currentPlain.length){plainSlides.push(currentPlain.join('\n'));currentPlain=[];}};
  function readInline(node,fmt,out){
   if(node.nodeType===3){const t=node.nodeValue.replace(/[\uFEFF\u200B\r]/g,'');if(t)out.push({...fmt,text:t});return;}
   if(node.nodeType!==1)return;
   if(node.tagName==='BR'){out.push({br:true});return;}
   const next={...fmt},tag=node.tagName,st=node.style;
   if(tag==='B'||tag==='STRONG')next.bold=true;
   if(tag==='I'||tag==='EM')next.italic=true;
   if(tag==='U')next.underline=true;
   if(tag==='MARK')next.highlight='#fef08a';
   if(st?.fontWeight&&(st.fontWeight==='bold'||Number(st.fontWeight)>=600))next.bold=true;
   if(st?.fontStyle==='italic')next.italic=true;
   if(st?.textDecoration?.includes('underline')||st?.textDecorationLine?.includes('underline'))next.underline=true;
   if(st?.fontFamily){const f=parseFontFamily(st.fontFamily);if(f)next.font=f;}
   if(st?.color){const c=parseCssColor(st.color);if(c&&!(c.hex==='#111827'&&st.backgroundColor))next.color=c.hex;}
   if(st?.backgroundColor){const c=parseCssColor(st.backgroundColor);if(c&&(c.lum<0.94||c.sat>0.14))next.highlight=c.hex;}
   for(const child of node.childNodes)readInline(child,next,out);
  }
  const blockTags=new Set(['DIV','P','H1','H2','H3','H4','H5','H6','LI','BLOCKQUOTE']);
  function emitTokens(tokens,hintRole='',lineEl=null){
   let buf=[];
   const flush=()=>{
    const rawText=buf.map(s=>s.text).join('');
    const spans=trimSpans(buf);buf=[];
    if(!spans.length)return false;
    const text=spans.map(s=>s.text).join('');
    currentLines.push({text:rawText,spans,hintRole,indented:/^[\t ]+/.test(rawText),el:lineEl});currentPlain.push(text);return true;
   };
   for(const tok of tokens){if(tok.br){if(!flush())breakSlide();}else buf.push(tok);}
   flush();
  }
  let loose=[];
  const flushLoose=()=>{if(loose.length){emitTokens(loose,'',null);loose=[];}};
  for(const node of el.childNodes){
   if(node.nodeType===1&&blockTags.has(node.tagName)){
    flushLoose();
    const tokens=[];readInline(node,{},tokens);
    const hasText=tokens.some(t=>!t.br&&/\S/.test(t.text||''));
    if(!hasText)breakSlide();
    else emitTokens(tokens,node.dataset?.pasted||'',node);
   }else if(node.nodeType===1&&node.tagName==='BR'){
    if(loose.length)flushLoose();else breakSlide();
   }else{
    readInline(node,{},loose);
   }
  }
  flushLoose();breakSlide();
  const outline=classifyLines(chunks);
  return {...outline,plainText:plainSlides.join('\n\n')};
 }

 function toPlainText(outline){
  return (outline?.slides||[]).map(slide=>(slide.blocks||[]).map(b=>(b.prefix||'')+(b.text||'')).join('\n')).filter(Boolean).join('\n\n');
 }
 function stripFormatting(outline){
  return {theme:outline?.theme||'',slides:(outline?.slides||[]).map(slide=>({...slide,blocks:(slide.blocks||[]).map(({role,text,prefix})=>({role,text,prefix}))}))};
 }
 function cleanSlides(slides){
  if(!Array.isArray(slides))return [];
  return slides.slice(0,2000).filter(s=>s&&typeof s==='object'&&Array.isArray(s.blocks)).map((slide,idx)=>({
   index:idx,start:0,end:0,
   blocks:slide.blocks.slice(0,1000).filter(b=>b&&typeof b==='object'&&b.text).map(b=>{
    const spans=Array.isArray(b.spans)?mergeSpans(b.spans.slice(0,2000)):[];
    return {role:['theme','main','sub','body'].includes(b.role)?b.role:'body',text:String(b.text||'').slice(0,250000),prefix:String(b.prefix||'').slice(0,30),...(hasRichFormatting(spans)?{spans}:{})};
   })
  })).filter(s=>s.blocks.length);
 }
 function cleanSnapshot(value={}){if(!value||typeof value!=='object')value={};const slide=value.slide&&typeof value.slide==='object'?value.slide:{};return {deckId:String(value.deckId||'').slice(0,150),deckName:String(value.deckName||'Notes').slice(0,100),slideIndex:number(value.slideIndex,0,9999,0),slide:{index:number(slide.index,0,9999,0),blocks:(Array.isArray(slide.blocks)?slide.blocks:[]).slice(0,10000).filter(b=>b&&typeof b==='object').map(b=>{const spans=Array.isArray(b.spans)?mergeSpans(b.spans.slice(0,2000)):[];return {role:['theme','main','sub','body'].includes(b.role)?b.role:'body',text:String(b.text||'').slice(0,250000),prefix:String(b.prefix||'').slice(0,30),...(hasRichFormatting(spans)?{spans}:{})};})},style:cleanStyle(value.style)};}

 const cache=new Map();
 function wrapRuns(context,rawRuns,width,baseFont){
  const tokens=[];let needSpace=false;
  for(const run of rawRuns){
   for(const part of String(run.text||'').split(/(\s+)/u)){
    if(!part)continue;
    if(/^\s+$/u.test(part)){if(tokens.length)needSpace=true;}
    else{tokens.push({text:part,font:run.font,color:run.color,highlight:run.highlight||'',underline:!!run.underline,explicitColor:!!run.explicitColor,space:needSpace});needSpace=false;}
   }
  }
  if(!tokens.length)return [{text:'',font:baseFont,runs:[],width:0}];
  const measure=(t,f)=>{context.font=f;return context.measureText(t).width;};
  const lines=[];let current=[],currentWidth=0;
  const append=(t,tok,w)=>{const prev=current[current.length-1];if(prev&&prev.font===tok.font&&prev.color===tok.color&&prev.highlight===tok.highlight&&prev.underline===tok.underline){prev.text+=t;prev.width+=w;}else current.push({text:t,font:tok.font,color:tok.color,highlight:tok.highlight,underline:tok.underline,explicitColor:tok.explicitColor,width:w});currentWidth+=w;};
  const flush=()=>{if(!current.length)return;lines.push({text:current.map(r=>r.text).join(''),font:baseFont,runs:current,width:currentWidth});current=[];currentWidth=0;};
  for(const tok of tokens){
   const gap=current.length&&tok.space?' ':'',gapW=gap?measure(' ',tok.font):0,tokW=measure(tok.text,tok.font);
   if(currentWidth+gapW+tokW<=width){append(gap+tok.text,tok,gapW+tokW);continue;}
   if(current.length&&(tok.space||tokW<=width)){flush();if(tokW<=width){append(tok.text,tok,tokW);continue;}}
   else if(gap){if(currentWidth+gapW<=width)append(' ',tok,gapW);else flush();}
   let chunk='',chunkW=0;
   for(const ch of tok.text){
    const next=chunk+ch,nextW=measure(next,tok.font);
    if((current.length||chunk)&&currentWidth+nextW>width){if(chunk)append(chunk,tok,chunkW);flush();chunk=ch;chunkW=measure(ch,tok.font);}
    else{chunk=next;chunkW=nextW;}
   }
   if(chunk)append(chunk,tok,chunkW);
  }
  flush();return lines.length?lines:[{text:'',font:baseFont,runs:[],width:0}];
 }
 function layout(context,snapshot,width,height){
  const value=cleanSnapshot(snapshot),s=value.style,key=JSON.stringify([value.slide.blocks,s,width,height]);if(cache.has(key))return cache.get(key);
  const scale=Math.min(width/1280,height/720),pad=Math.min(width,height)*s.margin/100,available=height-2*pad;
  function measure(fit){const lines=[];let y=0;const defaultFamily=window.IOWOFonts?IOWOFonts.css(s.font,base.font):'"'+s.font+'"';for(const block of value.slide.blocks){const role=block.role,heading=role==='theme',point=role==='main',sub=role==='sub',size=(heading?s.titleSize:point?s.pointSize:sub?s.subSize:s.bodySize)*scale*fit,roleBold=heading?s.titleBold:point?s.pointBold:sub?s.subBold:s.bodyBold,makeFont=(b,it,fam=defaultFamily)=>(it?'italic ':'')+(b?'bold ':'')+size+'px '+fam,baseFont=makeFont(roleBold,s.italic),indent=sub?32*scale*fit:0,lineColor=heading?s.titleColor:point?s.pointColor:sub?s.subColor:s.color;
   const rawRuns=block.spans?.length?[...(block.prefix?[{text:block.prefix,font:baseFont,color:lineColor}]:[]),...block.spans.map(sp=>{const fam=sp.font?(window.IOWOFonts?IOWOFonts.css(sp.font,s.font):'"'+sp.font+'"'):defaultFamily;return {text:sp.text,font:makeFont(heading||point?roleBold:roleBold||!!sp.bold,s.italic||!!sp.italic,fam),color:sp.color||lineColor,explicitColor:!!sp.color,highlight:sp.highlight||'',underline:!!sp.underline};})]:[{text:block.prefix+block.text,font:baseFont,color:lineColor}];
   for(const row of wrapRuns(context,rawRuns,Math.max(1,width-2*pad-indent),baseFont)){lines.push({...row,size,y:y+size*.84,indent,color:lineColor});y+=size*s.spacing;}y+=size*.24;}return {lines,height:y};}
  let fit=1,result=measure(fit);if(result.height>available){let low=.001,high=1;for(let i=0;i<15;i++){const mid=(low+high)/2,measured=measure(mid);if(measured.height<=available){low=mid;result=measured;}else high=mid;}fit=low;result=measure(fit);}
  const valueLayout={...result,fit,pad,style:s,width,viewportHeight:height,small:fit<.55};cache.set(key,valueLayout);if(cache.size>48)cache.delete(cache.keys().next().value);return valueLayout;
 }
 const textCache=new Map();
 function paintText(target,measured,width,height){
  const s=measured.style,scale=Math.min(width/1280,height/720),outline=s.outline*scale,shadow=s.shadow*scale;
  target.save();target.textBaseline='alphabetic';target.lineJoin='round';
  for(const row of measured.lines){
   const y=measured.pad+row.y,runs=row.runs?.length?row.runs:[{text:row.text,font:row.font,color:row.color,width:row.width||0}];
   const startX=s.align==='center'?(width-row.width)/2:s.align==='right'?width-measured.pad-row.width:measured.pad+row.indent;
   let x=startX;target.textAlign='left';
   for(const run of runs){
    const brightHl=run.highlight&&isLightHex(run.highlight);
    if(run.highlight){target.save();target.shadowBlur=0;target.shadowOffsetY=0;target.fillStyle=run.highlight;target.fillRect(x-3*scale,y-row.size*.86,run.width+6*scale,row.size*1.12);target.restore();}
    const fill=brightHl&&!run.explicitColor?'#111827':(run.color||row.color);
    target.font=run.font;target.fillStyle=fill;
    if(outline>0&&!brightHl){target.save();target.shadowBlur=0;target.shadowOffsetY=0;target.lineWidth=outline*2;target.strokeStyle=s.outlineColor;target.strokeText(run.text,x,y);target.restore();}
    target.save();
    if(shadow>0&&!brightHl){target.shadowColor='rgba(0,0,0,.78)';target.shadowBlur=shadow;target.shadowOffsetY=Math.max(1,shadow*.22);}
    target.fillText(run.text,x,y);
    target.restore();
    if(run.underline){target.save();target.strokeStyle=fill;target.lineWidth=Math.max(1,row.size*.06);target.beginPath();target.moveTo(x,y+Math.max(2,row.size*.12));target.lineTo(x+run.width,y+Math.max(2,row.size*.12));target.stroke();target.restore();}
    x+=run.width;
   }
  }
  target.restore();
 }
 function draw(context,snapshot,width=1280,height=720,transparent=true){
  const measured=layout(context,snapshot,width,height),s=measured.style;
  context.save();
  if(!transparent){context.fillStyle='#000000';context.fillRect(0,0,width,height);}
  else if(s.bgDim>0){context.save();context.globalAlpha*=Math.max(0,Math.min(1,s.bgDim/100));context.fillStyle='#000000';context.fillRect(0,0,width,height);context.restore();}
  const pw=Math.round(width),ph=Math.round(height);
  if(pw>0&&ph>0&&pw<=3840&&ph<=2160){
   const key=JSON.stringify([measured.lines.map(l=>[l.text,l.font,l.y,l.indent,l.color,l.runs]),s.align,s.outline,s.outlineColor,s.shadow,pw,ph,measured.pad]);
   let surface=textCache.get(key);
   if(!surface){surface=document.createElement('canvas');surface.width=pw;surface.height=ph;paintText(surface.getContext('2d'),measured,pw,ph);textCache.set(key,surface);if(textCache.size>24)textCache.delete(textCache.keys().next().value);}
   else{textCache.delete(key);textCache.set(key,surface);}
   context.drawImage(surface,0,0,pw,ph,0,0,width,height);
  }else paintText(context,measured,width,height);
  context.restore();return measured;
 }
 return {parse,fromHtml,toEditorHtml,parseElement,toPlainText,stripFormatting,cleanSlides,cleanStyle,cleanSnapshot,layout,draw,get fonts(){return window.IOWOFonts?IOWOFonts.list():['Arial','Segoe UI'];},defaults:()=>({...base})};
})();
