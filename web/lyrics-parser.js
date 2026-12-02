'use strict';
// Only treat a whole line (or a colon-delimited prefix) as a heading so lyric
// phrases containing words such as "chorus" are not silently removed.
window.IOWOLyricsParser={parse(text){
  const lines=String(text||'').replace(/\r\n?/g,'\n').split('\n'),sections=[],arrangement=[],used=new Set();let current=null,verseNumber=0;
  const names={verse:'Verse',vers:'Verse',chorus:'Chorus',cho:'Chorus',bridge:'Bridge',br:'Bridge','pre chorus':'Pre-Chorus',prechorus:'Pre-Chorus',refrain:'Refrain',intro:'Intro',outro:'Outro',ending:'Ending',tag:'Tag',section:'Section'};
  function start(label,number){let base=label;if(label==='Verse'){if(number){verseNumber=Math.max(verseNumber,Number(number));base+=' '+number;}else base+=' '+(++verseNumber);}else if(number)base+=' '+number;let id=base,n=2;while(used.has(id))id=base+' ('+(n++)+')';used.add(id);current={id,label:id,type:label.toLowerCase().replace(/\s+/g,'-'),lyrics:[]};sections.push(current);arrangement.push(id);}
  for(const raw of lines){const trimmed=raw.trim();const match=trimmed.match(/^(?:\[\s*|\(\s*)?(pre[\s-]*chorus|prechorus|chorus|cho|verse|vers|bridge|br|refrain|intro|outro|ending|tag|section)(?:\s*(\d+))?\.?\s*(?:\]|\))?\s*(?::\s*(.*))?$/i);
    if(match){const key=match[1].toLowerCase().replace(/[-\s]+/g,' ');start(names[key],match[2]);if(match[3])current.lyrics.push(match[3]);continue;}
    if(!current){if(!trimmed)continue;start('Verse');}current.lyrics.push(raw);
  }
  for(const section of sections){while(section.lyrics.length&&!section.lyrics[0].trim())section.lyrics.shift();while(section.lyrics.length&&!section.lyrics[section.lyrics.length-1].trim())section.lyrics.pop();}
  return {sections,arrangement};
}};
