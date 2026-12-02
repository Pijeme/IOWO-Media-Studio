'use strict';
(()=>{
  const byId=id=>document.getElementById(id);
  let songs=[],selectedId='',selectedSong=null,setlists=[],selectedSetlist='',setlistIndex=null,loadingSong=false,draft=null,arrangement=[],previewIndex=0,previewPage=0,liveLyrics=null;
  const host=window.chrome.webview;
  function displaySongs(){
    const query=byId('songSearch').value.trim().toLocaleLowerCase(),language=byId('songLanguage').value,artist=byId('songArtist').value;
    const matches=songs.filter(s=>(!language||s.language===language)&&(!artist||s.artist===artist)&&(!query||(s.title+' '+s.artist).toLocaleLowerCase().includes(query)));
    const list=byId('songList');list.replaceChildren();
    if(!matches.length){const p=document.createElement('p');p.className='song-empty';p.textContent=songs.length?'No matching songs.':'Your library is empty. Import a Master Lyrics JSON file.';list.appendChild(p);return;}
    for(const song of matches){const button=document.createElement('button');button.className='song-item';button.draggable=true;button.ondragstart=e=>e.dataTransfer.setData('application/x-iowo-song',song.id);button.classList.toggle('selected',song.id===selectedId);button.title=song.artist+' · '+song.language;button.textContent=song.title;button.onclick=()=>selectSong(song.id);list.appendChild(button);}
  }
  function selectedList(){return setlists.find(x=>x.id===selectedSetlist);}
  function positionInSetlist(){const list=selectedList();if(!list)return -1;if(setlistIndex!==null&&list.items[setlistIndex]===selectedId)return setlistIndex;const matches=list.items.map((id,i)=>id===selectedId?i:-1).filter(i=>i>=0);return matches.length===1?matches[0]:-1;}
  function hasNextSong(){const list=selectedList(),index=positionInSetlist();return !!list&&index>=0&&index<list.items.length-1;}
  function selectSong(id,index=null){selectedId=id;setlistIndex=index;loadingSong=true;byId('editSong').disabled=true;byId('deleteSong').disabled=true;byId('nextSection').disabled=true;byId('previousSection').disabled=true;displaySongs();showSetlists();host.postMessage({type:'songGet',id});}
  function showSong(song){
    if(!song||song.songId!==selectedId)return;loadingSong=false;selectedSong=song;byId('editSong').disabled=false;byId('deleteSong').disabled=false;
    byId('selectedSongTitle').textContent=song.title||'';
    previewIndex=0;previewPage=0;renderSongPreview();publishLyrics();
  }
  function pageSize(){const layout=byId('lyricLayout').value;return layout.endsWith('1')?1:layout==='full'?6:2;}
  function sectionPages(section){const lines=(section?.lyrics||[]).filter(line=>line.trim());const size=pageSize(),pages=[];for(let i=0;i<lines.length;i+=size)pages.push(lines.slice(i,i+size));return pages.length?pages:[[]];}
  function renderSongPreview(){
    const song=selectedSong;if(!song)return;
    const list=byId('songSections');list.replaceChildren();const sections=new Map((song.sections||[]).map(s=>[s.id,s]));
    (song.arrangement||[]).forEach((id,index)=>{const section=sections.get(id);if(!section)return;const box=document.createElement('button');box.type='button';box.className='song-section';box.classList.toggle('selected',index===previewIndex);const title=document.createElement('strong');title.textContent=section.name||section.label||id;const lines=document.createElement('div');lines.textContent=(section.lyrics||[]).join('\n');box.append(title,lines);box.onclick=()=>{previewIndex=index;previewPage=0;renderSongPreview();publishLyrics();};list.appendChild(box);});
    const section=sections.get((song.arrangement||[])[previewIndex]),pages=sectionPages(section);previewPage=Math.min(previewPage,pages.length-1);byId('previewSection').textContent=(section?.name||section?.label||section?.id||'No section')+(pages.length>1?' · '+(previewPage+1)+' / '+pages.length:'');byId('previewLyric').textContent=pages[previewPage].join('\n');byId('previousSection').disabled=loadingSong||(previewIndex<=0&&previewPage<=0);byId('nextSection').disabled=loadingSong||(previewIndex>=(song.arrangement||[]).length-1&&previewPage>=pages.length-1&&!hasNextSong());
  }
  byId('previousSection').onclick=()=>{if(!selectedSong)return;if(previewPage>0)previewPage--;else if(previewIndex>0){previewIndex--;const id=selectedSong.arrangement[previewIndex];previewPage=sectionPages(selectedSong.sections.find(s=>s.id===id)).length-1;}renderSongPreview();publishLyrics();};
  byId('nextSection').onclick=()=>{if(!selectedSong||loadingSong)return;const id=selectedSong.arrangement[previewIndex],pages=sectionPages(selectedSong.sections.find(s=>s.id===id));if(previewPage<pages.length-1)previewPage++;else if(previewIndex<selectedSong.arrangement.length-1){previewIndex++;previewPage=0;}else if(hasNextSong()){const index=positionInSetlist()+1;selectSong(selectedList().items[index],index);return;}renderSongPreview();publishLyrics();};
  byId('lyricLayout').onchange=()=>{previewPage=0;if(selectedSong){renderSongPreview();if(liveLyrics)publishLyrics();}};
  function publishLyrics(){if(!selectedSong)return;const id=selectedSong.arrangement[previewIndex],section=selectedSong.sections.find(s=>s.id===id),lines=sectionPages(section)[previewPage];liveLyrics=lines.length?{songId:selectedSong.songId,lines:[...lines],layout:byId('lyricLayout').value}:null;byId('lyricLiveStatus').textContent=liveLyrics?'LYRICS LIVE · '+selectedSong.title:'LYRICS CLEAR';byId('clearLyrics').disabled=!liveLyrics;}
  byId('clearLyrics').onclick=()=>{liveLyrics=null;byId('lyricLiveStatus').textContent='LYRICS CLEAR';byId('clearLyrics').disabled=true;};
  window.addEventListener('keydown',event=>{if(document.body.dataset.workspace!=='song'||!selectedSong||loadingSong||event.altKey||event.ctrlKey||event.metaKey||document.querySelector('dialog[open]')||event.target.closest('input,textarea,select,[contenteditable="true"]'))return;const key=event.key;if(key==='ArrowLeft'||key==='<'||key===','){event.preventDefault();if(!byId('previousSection').disabled)byId('previousSection').click();}else if(key==='ArrowRight'||key==='>'||key==='.'){event.preventDefault();if(!byId('nextSection').disabled)byId('nextSection').click();}else if(key==='ArrowUp'||key==='ArrowDown'){event.preventDefault();const next=previewIndex+(key==='ArrowUp'?-1:1);if(next>=0&&next<selectedSong.arrangement.length){previewIndex=next;previewPage=0;renderSongPreview();publishLyrics();}}});
  function drawLyrics(context){if(!liveLyrics)return;const {lines,layout}=liveLyrics;context.save();let size=layout==='full'?64:58;context.textAlign='center';context.textBaseline='middle';context.lineJoin='round';context.font='bold '+size+'px Segoe UI';const widest=Math.max(...lines.map(line=>context.measureText(line).width),1);size=Math.max(20,Math.min(size,size*1120/widest));context.font='bold '+size+'px Segoe UI';const spacing=size*1.22,height=(lines.length-1)*spacing,start=layout.startsWith('upper')?85:layout==='full'?(720-height)/2:635-height;context.lineWidth=Math.max(3,size*.10);context.strokeStyle='rgba(0,0,0,.95)';context.fillStyle='#fff';context.shadowColor='rgba(0,0,0,.85)';context.shadowBlur=8;lines.forEach((line,i)=>{context.strokeText(line,640,start+i*spacing,1120);context.fillText(line,640,start+i*spacing,1120);});context.restore();}
  function saveSetlist(list){setlistIndex=null;host.postMessage({type:'songSetlistSave',id:list.id,name:list.name,items:list.items});}
  function showSetlists(){
    const picker=byId('setlistSelect');picker.replaceChildren(new Option('Choose a setlist',''));
    for(const list of setlists)picker.add(new Option(list.name,list.id));
    if(!setlists.some(x=>x.id===selectedSetlist)){selectedSetlist=setlists[0]?.id||'';setlistIndex=null;}
    picker.value=selectedSetlist;const current=setlists.find(x=>x.id===selectedSetlist),box=byId('setlistItems');box.replaceChildren();
    byId('addToSetlist').disabled=!current||!selectedId;byId('renameSetlist').disabled=!current;byId('deleteSetlist').disabled=!current;
    if(!current||!current.items.length){const p=document.createElement('p');p.className='song-empty';p.textContent=current?'Select a song and add it here.':'Create a setlist to prepare songs.';box.appendChild(p);return;}
    current.items.forEach((id,index)=>{const row=document.createElement('div');row.className='setlist-item';row.classList.toggle('selected',index===positionInSetlist());row.draggable=true;const title=document.createElement('button');title.type='button';title.className='setlist-song';title.textContent=(index+1)+'. '+(songs.find(s=>s.id===id)?.title||id);title.title='Show this song’s lyrics live';title.onclick=()=>selectSong(id,index);row.appendChild(title);
      for(const [symbol,delta] of [['↑',-1],['↓',1]]){const move=document.createElement('button');move.textContent=symbol;move.title=delta<0?'Move up':'Move down';move.disabled=index+delta<0||index+delta>=current.items.length;move.onclick=()=>{const next={...current,items:[...current.items]},item=next.items.splice(index,1)[0];next.items.splice(index+delta,0,item);saveSetlist(next);};row.appendChild(move);}
      const remove=document.createElement('button');remove.textContent='×';remove.title='Remove from setlist';remove.onclick=()=>{const next={...current,items:[...current.items]};next.items.splice(index,1);saveSetlist(next);};row.appendChild(remove);
      row.ondragstart=e=>e.dataTransfer.setData('application/x-iowo-setlist-index',String(index));row.ondragover=e=>e.preventDefault();row.ondrop=e=>{e.preventDefault();e.stopPropagation();const songId=e.dataTransfer.getData('application/x-iowo-song'),next={...current,items:[...current.items]};if(songId&&songs.some(s=>s.id===songId)){next.items.splice(index,0,songId);saveSetlist(next);return;}const raw=e.dataTransfer.getData('application/x-iowo-setlist-index');if(raw==='')return;const from=Number(raw);if(!Number.isInteger(from)||from<0||from>=current.items.length)return;const moved=next.items.splice(from,1)[0];next.items.splice(index,0,moved);saveSetlist(next);};box.appendChild(row);
    });
  }
  const editor=document.createElement('dialog');editor.id='songEditor';
  editor.innerHTML='<div class="editor-actions"><h2>Song editor</h2><button id="closeSongEditor" type="button">Close</button></div><div class="editor-grid"><label>Title<input id="editTitle" maxlength="200"></label><label>Artist<input id="editArtist" maxlength="150"></label><label>Language<select id="editLanguage"><option>English</option><option>Cebuano</option><option>Tagalog</option></select></label></div><div class="editor-section-head"><strong>Sections</strong><button id="addSection" type="button">+ Section</button></div><div id="editSections"></div><div class="editor-section-head"><strong>Arrangement</strong><div><select id="arrangementChoice"></select><button id="addArrangement" type="button">+ Add to arrangement</button></div></div><div id="editArrangement"></div><p class="song-empty">Drag arrangement rows to change the order. Repeat a section by adding it again.</p><p id="songEditorError" class="editor-message" role="status"></p><div class="editor-actions"><span></span><button id="saveSong" class="primary" type="button">Save song</button></div>';
  document.body.appendChild(editor);
  function renderArrangement(){
    const choice=byId('arrangementChoice'),previous=choice.value;choice.replaceChildren();for(const s of draft.sections)choice.add(new Option(s.id,s.id));if([...choice.options].some(o=>o.value===previous))choice.value=previous;
    const list=byId('editArrangement');list.replaceChildren();arrangement.forEach((id,index)=>{const row=document.createElement('div');row.className='arrangement-item';row.draggable=true;const label=document.createElement('span');label.textContent=(index+1)+'. '+id;row.appendChild(label);const del=document.createElement('button');del.textContent='×';del.onclick=()=>{arrangement.splice(index,1);renderArrangement();};row.appendChild(del);row.ondragstart=e=>e.dataTransfer.setData('text/plain',String(index));row.ondragover=e=>e.preventDefault();row.ondrop=e=>{e.preventDefault();const from=Number(e.dataTransfer.getData('text/plain'));if(Number.isInteger(from)&&from>=0&&from<arrangement.length){const moved=arrangement.splice(from,1)[0];arrangement.splice(index,0,moved);renderArrangement();}};list.appendChild(row);});
  }
  function renderEditorSections(){
    const box=byId('editSections');box.replaceChildren();draft.sections.forEach((section,index)=>{const row=document.createElement('div');row.className='editor-section';const head=document.createElement('div');head.className='editor-section-head';const label=document.createElement('label');label.textContent='Section ID (e.g. Verse 1, Chorus)';const id=document.createElement('input');id.value=section.id;id.onchange=()=>{const old=section.id;section.id=id.value.trim();arrangement=arrangement.map(x=>x===old?section.id:x);renderArrangement();};label.appendChild(id);const remove=document.createElement('button');remove.textContent='Remove';remove.onclick=()=>{draft.sections.splice(index,1);arrangement=arrangement.filter(x=>x!==section.id);renderEditorSections();renderArrangement();};head.append(label,remove);const lines=document.createElement('textarea');lines.setAttribute('aria-label','Lyrics for '+section.id);lines.value=(section.lyrics||[]).join('\n');lines.oninput=()=>section.lyrics=lines.value.replace(/\r/g,'').split('\n');row.append(head,lines);box.appendChild(row);});
  }
  function openEditor(song){
    draft=song?JSON.parse(JSON.stringify(song)):{songId:crypto.randomUUID(),title:'',artist:'',language:'English',sections:[{id:'Verse 1',lyrics:['']}],arrangement:['Verse 1']};
    arrangement=[...draft.arrangement];byId('editTitle').value=draft.title;byId('editArtist').value=draft.artist;byId('editLanguage').value=draft.language;byId('songEditorError').textContent='';renderEditorSections();renderArrangement();host.postMessage({type:'editingSettings',open:true});editor.showModal();
  }
  byId('addSong').onclick=()=>openEditor(null);byId('editSong').onclick=()=>{if(selectedSong)openEditor(selectedSong);};
  byId('deleteSong').onclick=()=>{if(!selectedSong||loadingSong||selectedSong.songId!==selectedId)return;const id=selectedId,title=selectedSong.title,count=setlists.filter(list=>list.items.includes(id)).length;if(window.confirm('Delete "'+title+'" from the library?\n\nIt will also be removed from '+count+' setlist(s). Local lyric edits will be deleted.')){byId('deleteSong').disabled=true;host.postMessage({type:'songDelete',id});}};
  byId('closeSongEditor').onclick=()=>editor.close();editor.addEventListener('close',()=>host.postMessage({type:'editingSettings',open:['settingsDialog','pairDialog','lanDialog','phoneRequestDialog'].some(id=>byId(id)?.open)}));
  byId('addSection').onclick=()=>{let n=draft.sections.length+1,id='Section '+n;while(draft.sections.some(s=>s.id===id))id='Section '+(++n);draft.sections.push({id,lyrics:['']});renderEditorSections();renderArrangement();};
  byId('addArrangement').onclick=()=>{if(byId('arrangementChoice').value){arrangement.push(byId('arrangementChoice').value);renderArrangement();}};
  byId('saveSong').onclick=()=>{draft.title=byId('editTitle').value.trim();draft.artist=byId('editArtist').value.trim();draft.language=byId('editLanguage').value;draft.arrangement=[...arrangement];
    if(!draft.title||!draft.artist||!draft.sections.length||!arrangement.length||draft.sections.some(s=>!s.id.trim())||new Set(draft.sections.map(s=>s.id)).size!==draft.sections.length){byId('songEditorError').textContent='Enter a title and artist, unique section IDs, and an arrangement.';return;}
    host.postMessage({type:'songSave',song:draft});byId('songEditorError').textContent='Saving…';
  };
  byId('setlistSelect').onchange=()=>{selectedSetlist=byId('setlistSelect').value;setlistIndex=null;showSetlists();if(selectedSong&&!loadingSong)renderSongPreview();};
  byId('newSetlist').onclick=()=>{const name=window.prompt('Setlist name:');if(name?.trim()){selectedSetlist=crypto.randomUUID();saveSetlist({id:selectedSetlist,name:name.trim(),items:[]});}};
  byId('renameSetlist').onclick=()=>{const list=setlists.find(x=>x.id===selectedSetlist);if(!list)return;const name=window.prompt('Setlist name:',list.name);if(name?.trim())saveSetlist({...list,name:name.trim()});};
  byId('deleteSetlist').onclick=()=>{const list=setlists.find(x=>x.id===selectedSetlist);if(list&&window.confirm('Delete the setlist "'+list.name+'"? Songs will remain in the library.')){selectedSetlist='';host.postMessage({type:'songSetlistDelete',id:list.id});}};
  byId('addToSetlist').onclick=()=>{const list=setlists.find(x=>x.id===selectedSetlist);if(list&&selectedId)saveSetlist({...list,items:[...list.items,selectedId]});};
  byId('setlistItems').ondragover=e=>e.preventDefault();
  byId('setlistItems').ondrop=e=>{e.preventDefault();const id=e.dataTransfer.getData('application/x-iowo-song'),list=setlists.find(x=>x.id===selectedSetlist);if(list&&id&&songs.some(s=>s.id===id))saveSetlist({...list,items:[...list.items,id]});};
  function workspace(name){
    document.body.dataset.workspace=name;
    byId('songWorkspace').hidden=name!=='song';
    byId('songMode').setAttribute('aria-pressed',String(name==='song'));
    byId('liveMode').setAttribute('aria-pressed',String(name==='live'));
    if(name==='song')host.postMessage({type:'songList'});
  }
  byId('songMode').onclick=()=>workspace('song');
  byId('liveMode').onclick=()=>workspace('live');
  const panel=byId('songWorkspace');panel.addEventListener('focusin',event=>{if(event.target.matches('input,select,textarea'))host.postMessage({type:'editingSettings',open:true});});
  panel.addEventListener('focusout',()=>queueMicrotask(()=>{if(!panel.contains(document.activeElement)&&!editor.open&&!['settingsDialog','pairDialog','lanDialog','phoneRequestDialog'].some(id=>byId(id)?.open))host.postMessage({type:'editingSettings',open:false});else if(panel.contains(document.activeElement)&&!document.activeElement.matches('input,select,textarea'))host.postMessage({type:'editingSettings',open:false});}));
  byId('importSongs').onclick=()=>host.postMessage({type:'songImport',language:byId('importLanguage').value});
  for(const id of ['songSearch','songLanguage','songArtist'])byId(id).addEventListener(id==='songSearch'?'input':'change',displaySongs);
  host.addEventListener('message',event=>{const m=event.data;
    if(m.type==='songLibrary'){songs=Array.isArray(m.songs)?m.songs:[];setlists=Array.isArray(m.setlists)?m.setlists:[];const select=byId('songArtist'),previous=select.value;select.replaceChildren(new Option('Artist',''));for(const artist of [...new Set(songs.map(s=>s.artist))].sort((a,b)=>a.localeCompare(b)))select.add(new Option(artist,artist));select.value=[...select.options].some(o=>o.value===previous)?previous:'';displaySongs();showSetlists();if(selectedSong&&!loadingSong)renderSongPreview();byId('songStatus').textContent=songs.length+' songs';}
    else if(m.type==='songDetails'){showSong(m.song);showSetlists();}
    else if(m.type==='songSaved'){selectedId=m.id;editor.close();host.postMessage({type:'songGet',id:m.id});}
    else if(m.type==='songDeleted'){if(liveLyrics?.songId===m.id)byId('clearLyrics').click();if(selectedId===m.id){selectedId='';selectedSong=null;setlistIndex=null;loadingSong=false;byId('editSong').disabled=true;byId('deleteSong').disabled=true;byId('selectedSongTitle').textContent='';byId('songSections').replaceChildren();byId('previewSection').textContent='No song selected';byId('previewLyric').textContent='Choose a song to display its lyrics.';byId('nextSection').disabled=true;byId('previousSection').disabled=true;}byId('songStatus').textContent='Song deleted.';}
    else if(m.type==='songImportResult'){byId('songStatus').textContent=m.message;if(editor.open)byId('songEditorError').textContent=m.message;if(selectedSong&&selectedSong.songId===selectedId&&!loadingSong)byId('deleteSong').disabled=false;}
  });
  window.iowoSongWorkspace={workspace,drawLyrics};
})();
