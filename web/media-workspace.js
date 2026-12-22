'use strict';
// Media has its own workspace; existing library IDs remain valid for saved scenes and remotes.
(()=>{
 const $=id=>document.getElementById(id),host=chrome.webview;
 const panel=document.createElement('section');panel.id='mediaWorkspace';panel.hidden=document.body.dataset.workspace!=='media';panel.setAttribute('aria-label','Media playback');
 panel.innerHTML=`<div class="sermon-workspace-heading"><strong>MEDIA</strong><div class="media-quality-tools"><label>Quality <select id="mediaImportQuality" aria-label="Video import quality"><option value="original">Original · up to 8K</option><option value="4k">4K playback copy</option><option value="1080p">1080p playback copy</option></select></label><button id="mediaApplyQuality" disabled title="Prepare the selected video at this quality. Use Take live to publish it.">Apply to selected</button></div></div>
 <div id="sermonMediaPanel" class="media-columns">
 <section class="sermon-column media-library" aria-labelledby="mediaLibraryTitle"><header><h2 id="mediaLibraryTitle">1 · CHOOSE MEDIA</h2><button id="sermonMediaFolders">Add folder</button><button id="sermonMediaFiles">Add files</button><button id="mediaArrange" aria-pressed="false">Arrange</button></header>
 <div class="sermon-row"><input id="sermonMediaSearch" type="search" placeholder="Find video, music or images" aria-label="Search media"><select id="mediaTypeFilter" aria-label="Media type"><option value="">All media</option><option value="video">Videos</option><option value="audio">Music</option><option value="image">Images</option></select><label class="media-size">Size <select id="mediaThumbnailSize" aria-label="Media thumbnail size"><option value="large">Large</option><option value="medium" selected>Medium</option><option value="small">Small</option><option value="list">List</option></select></label></div>
 <div id="mediaArrangeTools" class="sermon-row" hidden><button id="mediaMoveEarlier" disabled>← Move earlier</button><button id="mediaMoveLater" disabled>Move later →</button><span id="mediaArrangeHint" class="sermon-note" hidden>Drag a thumbnail before another, or select one and move it.</span></div>
 <div id="sermonMediaList" class="sermon-scroll media-grid" data-size="medium" aria-label="Media library"></div>
 <div class="sermon-row media-library-tools"><select id="sermonMediaFolderFilter" aria-label="Media folder"><option value="">All folders</option></select><button id="sermonMediaRefresh">Refresh</button><button id="sermonMediaRemove">Remove folder</button><button id="sermonMediaDelete" class="danger" disabled>Remove file</button><button id="sermonMediaConverter">Decoder…</button><button id="sermonMediaCancel" hidden>Cancel import</button></div>
 <p id="sermonMediaImportStatus" class="sermon-note" role="status">Add video, music or images. Choose a thumbnail to prepare Preview.</p></section>
 <section class="sermon-column media-playback" aria-labelledby="mediaPlaybackTitle"><header><h2 id="mediaPlaybackTitle">2 · PLAY LIVE</h2><span id="mediaPlaybackState" role="status">No media selected</span></header>
 <strong id="mediaSelectedName">Choose a thumbnail</strong><p id="mediaSelectionHint" class="sermon-note">Selection prepares Preview. Take live starts it on the selected output.</p><p id="mediaDecodeFailure" class="sermon-note" role="status" hidden></p>
 <button id="sermonMediaTake" class="primary" disabled>Take live</button>
 <div class="sermon-row media-transport"><button id="sermonMediaPlay" disabled>Play</button><button id="sermonMediaPause" disabled>Pause</button><button id="sermonMediaStop" disabled>Stop</button><button id="sermonMediaRestart" disabled>Restart</button></div>
 <div class="media-position"><input id="sermonMediaSeek" type="range" min="0" max="100" value="0" aria-label="Playback position" disabled><output id="mediaPlaybackTime">0:00 / 0:00</output></div>
 <div class="sermon-row"><label><input id="sermonMediaLoop" type="checkbox" disabled> Loop</label><label><input id="sermonMediaMute" type="checkbox" disabled> Mute</label><button id="sermonMediaOutput">Audio output…</button></div>
 <div class="sermon-row"><label class="media-volume">Volume <input id="sermonMediaVolume" type="range" min="-90" max="10" step=".1" value="0" aria-label="Media volume in dB"><output id="sermonMediaDb">0.0 dB</output></label><button id="sermonMediaUnity" title="Set media volume to 0 dB">0 dB</button></div>
 <p id="sermonMediaAudioStatus" class="sermon-note" role="status">Preview is silent. Live media follows the selected audio output.</p></section></div>`;
 $('sermonWorkspace').after(panel);
 const now=document.createElement('div');now.className='media-now';$('mediaSelectedName').before(now);now.append($('mediaSelectedName'),$('sermonMediaTake'));
 const sizes=['large','medium','small','list'];
 function size(value){if(!sizes.includes(value))value='medium';$('mediaThumbnailSize').value=value;$('sermonMediaList').dataset.size=value;}
 $('mediaThumbnailSize').onchange=()=>{size($('mediaThumbnailSize').value);host.postMessage({type:'suiteSave',table:'settings',id:'mediaThumbnailSize',value:$('mediaThumbnailSize').value});};
 $('mediaImportQuality').onchange=()=>host.postMessage({type:'suiteSave',table:'settings',id:'mediaImportQuality',value:$('mediaImportQuality').value});
 host.addEventListener('message',e=>{if(e.data.type==='suiteData'){const settings=iowoSuite.visualApi.snapshot().settings;size(settings.mediaThumbnailSize);$('mediaImportQuality').value=['original','4k','1080p'].includes(settings.mediaImportQuality)?settings.mediaImportQuality:'original';}});
 panel.addEventListener('focusin',e=>{if(e.target.matches('input,select,textarea'))host.postMessage({type:'editingSettings',open:true});});
 panel.addEventListener('focusout',()=>queueMicrotask(()=>host.postMessage({type:'editingSettings',open:!!document.querySelector('dialog[open]')||!!document.activeElement?.matches('input,select,textarea')})));
})();
