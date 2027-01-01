'use strict';
// Song Mode — Offline Voice Lyrics Auto-Follow (Open Song / Active Setlist only; never guesses from 1k+ DB)
(() => {
  const $ = id => document.getElementById(id);
  const h = chrome.webview;
  const SW = window.iowoSongWorkspace;
  const S = window.iowoSermon;
  if (!SW || !S) return;

  const DEFAULT_CFG = {
    tested: false,
    engine: 'cpu',
    model: 'ggml-small-q5_1.bin',
    language: 'auto',
    scope: 'setlist',      // 'setlist' (Active Setlist) | 'song' (Open Song Only)
    timing: 'auto',        // 'auto' (Adaptive Tempo) | 'standard' (End of Line 2) | 'predictive' (Early Line 2)
    autoClearIdle: true,   // auto-clear lyrics during instrumental / narration after 18s
    vadThreshold: 0.012,
    lastDeviceId: '',
    lastDeviceName: '',
    lastBenchMs: 0,
    lastVerdict: '',
    betaIncludeText: true
  };

  let cfg = { ...DEFAULT_CFG };
  let hostInfo = null;
  let listening = false;
  let sessionSourceConfirmed = false;
  let activeDeviceId = '';
  let activeDeviceName = '';
  let manualOverrideUntil = 0;
  let lastAdvanceAt = 0;
  let lastOpenSongHitAt = 0;
  let lastLyricActivityAt = 0;
  let cursorState = { songKey: '', flatPageIdx: -1, wordIdx: 0, lastMoveAt: 0 };
  let estimatedWps = 1.6; // live singing pace (words/sec): <1.4 Slow, 1.4-2.2 Medium, >2.2 Fast
  let pendingSetlistCandidate = null; // { id, at } for 2-chunk confirmation during active song
  let armedAdvance = null; // { match, armedAt, maxWaitMs } for prolonged-note hold in Standard mode
  let latestRms = 0;
  let latestSpeaking = false;
  let idleClearTimer = null;
  let recentChunks = []; // 2-chunk rolling window for slow/split singing lines
  let setlistLyricsCache = []; // [{ songId, title, sections: [{ index, label, lyrics }] }]
  let setlistCacheKey = '';
  let pendingSongJump = null; // { id, section, page, at }
  let betaLog = [];
  let betaStats = { chunks: 0, advanced: 0, jumps: 0, dropped: 0, errors: 0, totalMs: 0 };
  let pendingRpc = new Map();

  function rpc(type, payload = {}) {
    return new Promise((resolve, reject) => {
      const requestId = 'songvoice-' + crypto.randomUUID();
      const timer = setTimeout(() => {
        pendingRpc.delete(requestId);
        reject(new Error('Voice request timed out.'));
      }, 600000);
      pendingRpc.set(requestId, { resolve, reject, timer });
      h.postMessage({ type, requestId, ...payload });
    });
  }

  function loadSavedConfig() {
    // Completely independent from Sermon Mode's voiceBibleConfig!
    const saved = S.setting('voiceLyricsConfig');
    if (saved && typeof saved === 'object') {
      cfg = { ...DEFAULT_CFG, ...saved };
    } else {
      cfg = { ...DEFAULT_CFG };
    }
    if ($('songVoiceScopeSelect')) $('songVoiceScopeSelect').value = cfg.scope;
    if ($('songVoiceTimingSelect')) $('songVoiceTimingSelect').value = cfg.timing || 'auto';
  }

  function persistConfig() {
    S.save('settings', 'voiceLyricsConfig', { ...cfg });
  }

  // --- 1. Build Compact Song Voice Bar at Top of #songWorkspace ---
  const songBar = document.createElement('section');
  songBar.id = 'songVoiceBar';
  songBar.className = 'song-voice-bar';
  songBar.setAttribute('aria-label', 'Voice Lyrics Auto-Follow');
  songBar.innerHTML = `
    <div class="song-voice-row">
      <button id="songVoiceToggleBtn" type="button" class="sermon-voice-toggle" aria-pressed="false" title="Start or stop offline Voice Lyrics Auto-Follow">
        <span id="songVoiceDot" class="sermon-voice-dot"></span>
        <span id="songVoiceToggleLabel">Voice Lyrics: OFF</span>
      </button>
      <select id="songVoiceScopeSelect" aria-label="Lyrics matching scope" title="Match only the open song or automatically switch across the active worship setlist">
        <option value="setlist">Scope: Active Setlist</option>
        <option value="song">Scope: Open Song Only</option>
      </select>
      <select id="songVoiceTimingSelect" aria-label="Slide advance timing" title="Switch slide timing live without stopping Voice Lyrics">
        <option value="auto">Timing: Auto (Adaptive Tempo)</option>
        <option value="standard">Timing: Standard (End of Line 2)</option>
        <option value="predictive">Timing: Early / Predictive</option>
      </select>
      <span id="songVoiceTempoBadge" class="song-voice-tempo" hidden>Tempo: Auto</span>
      <div class="sermon-voice-meter" title="Vocal / media input level"><div id="songVoiceMeterFill" class="sermon-voice-meter-fill"></div></div>
      <span id="songVoiceInfo" class="sermon-voice-info">Audio source: Not active</span>
      <button id="songVoiceSettingsBtn" type="button">Lyrics Voice settings…</button>
    </div>
  `;

  const songWorkspace = $('songWorkspace');
  if (songWorkspace) songWorkspace.prepend(songBar);

  function escapeHtml(s) {
    return String(s || '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  }

  function shortSourceName(name) {
    const raw = String(name || '').replace(/^★\s*/, '').trim();
    if (!raw) return '';
    // Keep studio labels intact; strip long parenthetical Windows driver suffixes like "(Intel Smart Sound...)"
    if (raw.startsWith('Studio')) return raw.replace(/^Studio\s+Mixer\s*·\s*/i, 'Mixer · ').replace(/^Studio\s*·\s*/i, '');
    const stripped = raw.replace(/\s*\([^)]{8,}\)\s*$/, '').trim();
    return stripped.length > 26 ? stripped.slice(0, 25) + '…' : stripped;
  }

  function updateIndicators() {
    $('songVoiceToggleBtn').setAttribute('aria-pressed', String(listening));
    $('songVoiceToggleLabel').textContent = listening ? 'Voice Lyrics: ON' : 'Voice Lyrics: OFF';
    $('songVoiceDot').className = 'sermon-voice-dot' + (listening ? ' live' : '');
    const info = $('songVoiceInfo');
    const tempoBadge = $('songVoiceTempoBadge');
    if (listening) {
      const eng = cfg.engine === 'cuda' ? 'GPU' : 'CPU';
      const tempoLabel = estimatedWps < 1.45 ? 'Slow' : estimatedWps > 2.25 ? 'Fast' : 'Med';
      if (tempoBadge) {
        tempoBadge.hidden = cfg.timing !== 'auto';
        tempoBadge.textContent = `Tempo: ${tempoLabel} (${estimatedWps.toFixed(1)} w/s)`;
      }
      info.textContent = `Source: ${shortSourceName(activeDeviceName) || 'Active audio'} · ${eng}`;
      info.title = `${activeDeviceName || 'Active audio'} · ${eng} (${cfg.model.replace('ggml-', '').replace('.bin', '')})`;
    } else {
      if (tempoBadge) tempoBadge.hidden = true;
      info.textContent = cfg.lastDeviceName ? `Last source: ${shortSourceName(cfg.lastDeviceName)} (Off)` : 'Audio source: Not active';
      info.title = cfg.lastDeviceName || '';
      $('songVoiceMeterFill').style.width = '0%';
    }
    const badge = $('mixerVoiceBadge');
    if (badge) {
      if (listening) {
        badge.hidden = false;
        badge.textContent = `Voice Lyrics Input: ${activeDeviceName || 'Active Audio'}`;
        badge.title = 'Audio source currently used by Song Mode Voice Lyrics Auto-Follow';
      } else if (!window.iowoVoice?.state?.().listening) {
        badge.hidden = true;
      }
    }
  }

  // --- 2. Settings & Confirm Source Dialogs (mirroring Sermon Mode) ---
  const setupDlg = S.dialog('songVoiceSetupDialog', 'Voice Lyrics Auto-Follow — Setup & Settings', `
    <div class="voice-setup-layout">
      <div class="voice-dialog-body">
        <div id="svHwBox" class="voice-hw-box">Checking your laptop hardware…</div>
        <div class="sermon-form-grid">
          <label>Audio Source (Mixer Group / Media / Mic)
            <select id="svSourceSelect"></select>
          </label>
          <label>Language Detection
            <select id="svLangSelect">
              <option value="auto">Auto-detect (EN / Tagalog / Cebuano)</option>
              <option value="tl">Tagalog / Cebuano / Bisaya (tl)</option>
              <option value="en">English (en)</option>
            </select>
          </label>
          <label>Compute Engine
            <select id="svEngineSelect">
              <option value="cuda">GPU: NVIDIA RTX CUDA</option>
              <option value="cpu">CPU Only</option>
            </select>
          </label>
          <label>Speech Model
            <select id="svModelSelect">
              <option value="ggml-large-v3-turbo-q5_0.bin">large-v3-turbo (574 MB · Best GPU EN/TL/CEB)</option>
              <option value="ggml-small-q5_1.bin">small-q5_1 (190 MB · Fast GPU / Balanced CPU)</option>
              <option value="ggml-base-q5_1.bin">base-q5_1 (60 MB · Lightest CPU)</option>
            </select>
          </label>
          <label>Slide Advance Timing
            <select id="svTimingSelect">
              <option value="auto">Auto (Adaptive Tempo — measures singing speed live)</option>
              <option value="standard">Standard (End of Line 2)</option>
              <option value="predictive">Early / Predictive (advance earlier on Line 2)</option>
            </select>
          </label>
        </div>
        <label>Input Sensitivity (<span id="svSensLabel">0.012</span>)
          <input id="svSensSlider" type="range" min="0.006" max="0.050" step="0.002" value="0.012" />
        </label>
        <label class="sermon-voice-check">
          <input id="svAutoClearChk" type="checkbox" checked />
          <span>Auto-clear lyrics during instrumental or narration (after 18s of no matching lyrics)</span>
        </label>
        <div class="voice-meter-row">
          <span>Signal test:</span>
          <div class="sermon-voice-meter"><div id="svSetupMeterFill" class="sermon-voice-meter-fill"></div></div>
          <button id="svRefreshBtn" type="button">Refresh sources</button>
        </div>
        <div id="svVerdictBox" class="voice-verdict" hidden></div>
        <div class="voice-actions">
          <button id="svRunTestBtn" type="button">Run Laptop Suitability Test</button>
          <button id="svSaveStartBtn" type="button" class="primary">Save &amp; Start Listening</button>
          <button id="svSaveOnlyBtn" type="button">Save Settings</button>
        </div>
      </div>
      <aside class="voice-side-col">
        <div id="svGuidePanel" class="voice-guide-panel"></div>
        <div class="voice-guide-panel">
          <h3>Lyrics Beta Diagnostics</h3>
          <div id="svBetaSummary" style="font-size:11px;color:#94a3b8;">0 chunks · 0 auto-adv · 0 jumps</div>
          <label class="sermon-voice-check">
            <input id="svBetaIncludeChk" type="checkbox" checked />
            <span>Include short heard lyrics (for tuning)</span>
          </label>
          <div style="display:flex;gap:6px;flex-wrap:wrap;">
            <button id="svCopyBetaBtn" type="button">Copy Report</button>
            <button id="svSaveBetaBtn" type="button">Save .txt</button>
            <button id="svClearBetaBtn" type="button">Clear</button>
          </div>
        </div>
      </aside>
    </div>
  `);

  const confirmDlg = S.dialog('songVoiceConfirmDialog', 'Confirm Lyrics Audio Source', `
    <div class="voice-dialog-body">
      <p style="margin:0;font-size:13px;color:#cbd5e1;">Choose your vocal audio source for Song Mode (e.g., <strong>Worship Vocals</strong> mixer group, <strong>Media Playback</strong>, or a Windows microphone):</p>
      <label>Audio Source
        <select id="svConfirmSelect"></select>
      </label>
      <div class="voice-meter-row">
        <span>Signal check:</span>
        <div class="sermon-voice-meter"><div id="svConfirmMeterFill" class="sermon-voice-meter-fill"></div></div>
        <button id="svConfirmRefreshBtn" type="button">Refresh</button>
      </div>
      <div class="voice-actions">
        <button id="svConfirmSettingsBtn" type="button">Lyrics Voice settings…</button>
        <button id="svConfirmStartBtn" type="button" class="primary">Start Listening</button>
      </div>
    </div>
  `);

  function syncCustomChannelPicker(selectEl, channels) {
    const pickerId = selectEl.id + '_customChPicker';
    let box = $(pickerId);
    const val = selectEl.value || '';
    const selectedText = selectEl.selectedOptions?.[0]?.textContent || '';
    const isCustom = val.startsWith('studio:channels:') || (channels.length > 0 && /zoom\s*l-?20|asio/i.test(selectedText));
    if (!channels || !channels.length || !isCustom) {
      if (box) box.hidden = true;
      return;
    }
    if (!box) {
      box = document.createElement('div');
      box.id = pickerId;
      box.style.cssText = 'margin-top:6px;padding:8px;border:1px solid #2c4668;border-radius:8px;background:#0a1322;display:grid;gap:6px';
      selectEl.after(box);
    }
    box.hidden = false;
    const picked = [];
    for (const s of val.slice('studio:channels:'.length).split(',')) {
      const n = Number(s.trim());
      if (Number.isInteger(n) && n >= 0 && picked.length < 1) picked.push(n);
    }
    const updateOption = () => {
      const nextVal = 'studio:channels:' + picked.join(',');
      const opt = selectEl.querySelector('option[data-custom-channels="1"]');
      if (opt && picked.length) {
        const found = channels.find((c, p) => (Number.isInteger(c.index) ? c.index : p) === picked[0]);
        opt.value = nextVal;
        opt.textContent = `Studio Mixer · Ch ${picked[0] + 1}${found ? ' · ' + found.name : ''}`;
        opt.selected = true;
      } else if (opt) {
        opt.value = nextVal;
        opt.textContent = 'Studio Mixer · Choose 1 Channel…';
        opt.selected = true;
      }
      selectEl.dispatchEvent(new Event('change', { bubbles: true }));
    };
    const render = () => {
      box.replaceChildren();
      const hdr = document.createElement('div');
      hdr.style.cssText = 'display:flex;justify-content:space-between;align-items:center;gap:6px;font-size:11px;color:#7dd3fc;font-weight:700';
      const title = document.createElement('span');
      title.textContent = picked.length
        ? `Following 1 isolated channel: Ch ${picked[0] + 1}`
        : 'Choose 1 mixer channel to follow:';
      hdr.appendChild(title);
      const grid = document.createElement('div');
      grid.style.cssText = 'display:grid;grid-template-columns:repeat(auto-fill,minmax(145px,1fr));gap:4px;max-height:155px;overflow-y:auto';
      channels.forEach((ch, pos) => {
        const key = Number.isInteger(ch.index) ? ch.index : pos;
        const active = picked[0] === key;
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.style.cssText = `display:flex;align-items:center;justify-content:space-between;gap:5px;font-size:11px;padding:4px 7px;min-height:26px;border-radius:6px;text-align:left;border:1px solid ${active?'#10b981':'#243652'};background:${active?'#0e2d26':'#0d1829'};color:#e2e8f0;cursor:pointer`;
        const name = document.createElement('span');
        name.textContent = `${key + 1} · ${ch.name}`;
        name.style.cssText = 'white-space:nowrap;overflow:hidden;text-overflow:ellipsis;flex:1';
        btn.appendChild(name);
        if (active) {
          const badge = document.createElement('span');
          badge.textContent = 'ON';
          badge.style.cssText = 'font-size:9px;font-weight:800;padding:1px 5px;border-radius:99px;background:#10b981;color:#06101c;flex:none';
          btn.appendChild(badge);
        }
        btn.onclick = () => {
          picked.length = 0;
          picked.push(key);
          updateOption();
          render();
        };
        grid.appendChild(btn);
      });
      box.append(hdr, grid);
    };
    render();
  }

  function populateSources(selectEl, preferredId) {
    selectEl.replaceChildren();
    const ms = hostInfo?.mixerSources;
    const mixerChannels = ms?.channels || [];
    const studioGrp = document.createElement('optgroup');
    studioGrp.label = 'Studio Audio (Mixer Groups & Media)';
    const mediaOpt = new Option('Studio · Media Playback Only', 'studio:media');
    if (preferredId === 'studio:media') mediaOpt.selected = true;
    studioGrp.appendChild(mediaOpt);
    if (mixerChannels.length) {
      const initIds = (preferredId || '').startsWith('studio:channels:')
        ? preferredId.slice('studio:channels:'.length).split(',').map(s => Number(s.trim())).filter(n => Number.isInteger(n) && n >= 0).slice(0, 3)
        : [];
      const customVal = 'studio:channels:' + initIds.join(',');
      const customOpt = new Option(
        initIds.length ? `Studio Mixer · Ch ${initIds[0] + 1}` : 'Studio Mixer · Choose 1 Channel…',
        customVal
      );
      customOpt.dataset.customChannels = '1';
      if ((preferredId || '').startsWith('studio:channels:')) customOpt.selected = true;
      studioGrp.appendChild(customOpt);
    }
    if (ms && Array.isArray(ms.groups)) {
      for (const g of ms.groups) {
        const val = 'studio:group:' + g.id;
        const opt = new Option(`Studio Mixer · Group: ${g.name} (${g.members} ch)`, val);
        if (preferredId === val) opt.selected = true;
        studioGrp.appendChild(opt);
      }
    }
    const masterOpt = new Option('Studio Mixer · Active Master Mix', 'studio:master');
    if (preferredId === 'studio:master') masterOpt.selected = true;
    studioGrp.appendChild(masterOpt);
    selectEl.appendChild(studioGrp);

    const micGrp = document.createElement('optgroup');
    micGrp.label = 'Windows Microphones';
    const mics = hostInfo?.mics || [];
    if (!mics.length) {
      micGrp.appendChild(new Option('No active microphone found', ''));
    } else {
      for (const m of mics) {
        const val = 'mic:' + m.Id;
        const opt = new Option((m.IsDefault ? '★ ' : '') + m.Name, val);
        if (preferredId === val || preferredId === m.Id) opt.selected = true;
        micGrp.appendChild(opt);
      }
    }
    selectEl.appendChild(micGrp);
    if (!selectEl.value) {
      // Auto-prefer Worship Vocals group if present, else Media Playback or default mic
      const worshipOpt = [...selectEl.options].find(o => /worship|vocal/i.test(o.textContent));
      if (worshipOpt) selectEl.value = worshipOpt.value;
    }
    if (!selectEl.dataset.customChWired) {
      selectEl.dataset.customChWired = '1';
      selectEl.addEventListener('change', () => syncCustomChannelPicker(selectEl, hostInfo?.mixerSources?.channels || []));
    }
    syncCustomChannelPicker(selectEl, mixerChannels);
  }

  function updateGuide() {
    const panel = $('svGuidePanel');
    if (!panel) return;
    const src = $('svSourceSelect').value || '';
    const srcTip = src.startsWith('studio:channels:')
      ? 'Taps only the 1–3 mixer input channels you selected (ignoring drums and instruments).'
      : src.startsWith('studio:group:')
      ? 'Best for live worship! Taps only the channels in this Mixer Group (e.g. lead + backup vocals) while ignoring drums and instruments.'
      : src === 'studio:media'
        ? 'Taps Studio Media Playback directly — ideal for testing with worship MP3/video tracks or vocal backing tracks.'
        : src === 'studio:master'
          ? 'Taps the active Stereo/Master mix. Works best on softer/acoustic songs; use 1-Click Suggest for loud full-band songs.'
          : 'Uses a direct Windows microphone (great for testing with your laptop mic or a dedicated vocal mic).';
    panel.innerHTML = `
      <h3>Lyrics Selection Guide</h3>
      <div class="voice-guide-item">
        <strong>Audio Source</strong>
        <span>${escapeHtml(srcTip)}</span>
      </div>
      <div class="voice-guide-item">
        <strong>Open Song / Setlist Scope</strong>
        <span>Never guesses from your 1,000+ song database — matches only the currently open song's sections (or active setlist) and feeds that song's lyrics to Whisper for higher accuracy.</span>
      </div>
      <div class="voice-guide-item">
        <strong>Shared Voice Packages</strong>
        <span>Shares the same downloaded Whisper engines &amp; models with Sermon Mode (manage downloads in Sermon Voice settings).</span>
      </div>
    `;
  }

  function updateBetaSummary() {
    const el = $('svBetaSummary');
    if (!el) return;
    const avg = betaStats.chunks ? Math.round(betaStats.totalMs / betaStats.chunks) : 0;
    el.textContent = `${betaStats.chunks} chunks · ${betaStats.advanced} auto-adv · ${betaStats.jumps} jumps · ${betaStats.dropped} dropped · avg ${avg} ms`;
  }

  function buildBetaReport() {
    const avg = betaStats.chunks ? Math.round(betaStats.totalMs / betaStats.chunks) : 0;
    const head = [
      '=== IOWO MEDIA STUDIO · VOICE LYRICS BETA DIAGNOSTICS ===',
      `Generated: ${new Date().toISOString()}`,
      `Source: ${activeDeviceName || cfg.lastDeviceName || 'None'} (${cfg.lastDeviceId})`,
      `Engine: ${cfg.engine} | Model: ${cfg.model} | Scope: ${cfg.scope} | Mode: instant`,
      `Summary: ${betaStats.chunks} chunks | ${betaStats.advanced} auto-adv | ${betaStats.jumps} jumps | ${betaStats.dropped} dropped | ${betaStats.errors} err | avg ${avg} ms`,
      '---------------------------------------------------------'
    ].join('\n');
    const lines = betaLog.map((e, i) => {
      const heard = cfg.betaIncludeText !== false && e.text ? `\n  HEARD:  ${JSON.stringify(e.text)}` : '';
      return `#${i + 1} [${e.t}] (${e.audioSec || 0}s, ${e.elapsedMs || 0}ms) SONG=${e.song || '-'}${heard}\n  ACTION: ${e.action || 'NONE'}`;
    });
    return head + '\n' + (lines.length ? lines.join('\n') : '(No lyrics events yet)');
  }

  async function refreshStatus() {
    const res = await rpc('voiceStatus');
    if (!res.ok) throw new Error(res.error || 'Could not query voice status.');
    hostInfo = res.data;
    return hostInfo;
  }

  // --- 3. Dynamic Song & Active Setlist Vocabulary Prompt + Setlist Cache ---
  function getActiveSetlist(st) {
    if (!st || !Array.isArray(st.setlists) || !st.setlists.length) return null;
    return st.setlists.find(s => s && s.id === st.selectedSetlist) || st.setlists[0];
  }

  async function syncSetlistLyrics(force = false) {
    const st = SW.state();
    const activeList = getActiveSetlist(st);
    const ids = (activeList && Array.isArray(activeList.items)) ? activeList.items.filter(Boolean) : [];
    const key = (activeList?.id || '') + ':' + ids.join(',');
    if (!ids.length) { setlistLyricsCache = []; setlistCacheKey = ''; return; }
    if (!force && key === setlistCacheKey && setlistLyricsCache.length) return;
    setlistCacheKey = key;
    try {
      const res = await rpc('voiceGetSetlistSongs', { ids });
      if (res && res.ok && Array.isArray(res.songs)) {
        if (SW.cacheSetlistSongs) SW.cacheSetlistSongs(res.songs);
        setlistLyricsCache = res.songs.map(song => {
          const arr = Array.isArray(song.arrangement) ? song.arrangement : [];
          const secs = Array.isArray(song.sections) ? song.sections : [];
          return {
            songId: song.songId,
            title: song.title || '',
            sections: arr.map((sid, index) => {
              const found = secs.find(x => x && x.id === sid);
              return { index, label: found?.label || sid, lyrics: Array.isArray(found?.lyrics) ? found.lyrics : [] };
            })
          };
        });
      }
    } catch { }
  }

  function buildOpenSongPrompt() {
    const st = SW.state();
    const parts = [];
    const seen = new Set();
    const addLine = t => {
      const clean = String(t || '').replace(/\s+/g, ' ').trim();
      const key = clean.toLowerCase();
      if (clean.length >= 3 && !seen.has(key)) {
        seen.add(key);
        parts.push(clean);
      }
    };
    if (st && st.title) {
      addLine(st.title + '.');
      for (const sec of (st.sections || [])) {
        for (const line of (sec.lyrics || [])) addLine(line);
      }
    }
    // Add titles & chorus/opening lines from other setlist songs so song transitions are caught immediately
    if (cfg.scope === 'setlist' && setlistLyricsCache.length) {
      for (const s of setlistLyricsCache) {
        if (st && s.songId === st.selectedId) continue;
        addLine(s.title + '.');
        for (const sec of (s.sections || []).slice(0, 2)) {
          for (const line of (sec.lyrics || []).slice(0, 2)) addLine(line);
        }
      }
    }
    return parts.length ? parts.join(' ').slice(0, 760) : '';
  }

  function syncSongPrompt() {
    if (pendingSongJump && Date.now() - pendingSongJump.at <= 5000) {
      const st = SW.state();
      if (st && st.selectedId === pendingSongJump.id && st.sections && st.sections.length) {
        const target = pendingSongJump;
        pendingSongJump = null;
        SW.command('sectionPage', { section: target.section, page: target.page });
      }
    }
    if (!listening) return;
    syncSetlistLyrics().then(() => {
      rpc('voiceSetPrompt', { prompt: buildOpenSongPrompt() }).catch(() => {});
    });
  }

  // --- 4. Smart Phonetic + Trigram Worship Lyrics Matcher (EN / Tagalog / Cebuano) ---
  function phoneticNorm(text) {
    return String(text || '')
      .normalize('NFD').replace(/[\u0300-\u036f]/g, '')
      .toLowerCase()
      .replace(/[^a-z0-9]/g, '')
      .replace(/ti([aeiou])/g, 's$1') // presentia -> presensia
      .replace(/sh|ch|zh/g, 's')     // loksho / presesha -> lokso / presesa
      .replace(/x/g, 'ks')           // loxo -> lokso
      .replace(/wh/g, 'w')           // why -> wi
      .replace(/ph/g, 'p')
      .replace(/ng/g, 'n')           // ang akong <-> ang akon
      .replace(/h/g, '')             // drop silent/breathy h (paghigugma -> pagigugma, dinhi -> dini)
      .replace(/[ou]/g, 'u')         // Filipino/Cebuano o <-> u
      .replace(/[ei]/g, 'i')         // e <-> i
      .replace(/y/g, 'i')            // way <-> wai
      .replace(/[cq]/g, 'k')
      .replace(/f/g, 'p')
      .replace(/v/g, 'b')
      .replace(/d/g, 't')            // Dahunog <-> Tahunog
      .replace(/z/g, 's')
      .replace(/(.)\1+/g, '$1');     // collapse doubled letters
  }

  function trigrams(s) {
    const set = new Set();
    for (let i = 0; i <= s.length - 3; i++) set.add(s.slice(i, i + 3));
    return set;
  }

  // Containment-weighted trigram similarity: handles merged/split words AND partial singing chunks
  function phraseScore(spokenRaw, targetRaw) {
    const a = phoneticNorm(spokenRaw);
    const b = phoneticNorm(targetRaw);
    if (a.length < 5 || b.length < 5) return { score: 0, matchedChars: 0 };
    if (b.includes(a) && a.length >= 6) return { score: Math.min(1, 0.72 + a.length / Math.max(b.length, 1) * 0.28), matchedChars: a.length };
    if (a.includes(b) && b.length >= 6) return { score: Math.min(1, 0.75 + b.length / Math.max(a.length, 1) * 0.25), matchedChars: b.length };
    const ta = trigrams(a);
    const tb = trigrams(b);
    if (!ta.size || !tb.size) return { score: 0, matchedChars: 0 };
    let hits = 0;
    for (const g of ta) if (tb.has(g)) hits++;
    const minSize = Math.min(ta.size, tb.size);
    const containment = hits / minSize;
    const dice = (2 * hits) / (ta.size + tb.size);
    // Blend containment (for short sung chunks against a longer line) and dice (to avoid tiny-string false hits)
    return { score: containment * 0.68 + dice * 0.32, matchedChars: hits + 2 };
  }

  function pageSizeForLayout(layout) {
    const l = String(layout || 'lower2');
    return l.endsWith('1') ? 1 : l === 'full' ? 6 : 2;
  }

  function splitSectionPages(lyrics, layout) {
    const lines = (lyrics || []).filter(x => String(x || '').trim());
    const size = pageSizeForLayout(layout);
    const pages = [];
    for (let i = 0; i < lines.length; i += size) pages.push(lines.slice(i, i + size));
    return pages.length ? pages : [[]];
  }

  function bestLineScore(spokenText, lines) {
    let best = { score: 0, matchedChars: 0 };
    const arr = (lines || []).filter(x => String(x || '').trim());
    const candidates = arr.length > 1 ? [...arr, arr.join(' ')] : arr;
    for (const c of candidates) {
      const sc = phraseScore(spokenText, c);
      if (sc.score > best.score) best = sc;
    }
    return best;
  }

  function phoneticTokens(text) {
    return String(text || '')
      .normalize('NFD').replace(/[\u0300-\u036f]/g, '')
      .toLowerCase()
      .replace(/[^a-z0-9\s]/g, ' ')
      .split(/\s+/)
      .map(w => phoneticNorm(w))
      .filter(w => w.length >= 2);
  }

  function wordSimilar(a, b) {
    if (!a || !b) return false;
    if (a === b) return true;
    const min = Math.min(a.length, b.length);
    if (min >= 4 && (a.startsWith(b.slice(0, 4)) || b.startsWith(a.slice(0, 4)))) return true;
    if (min >= 4 && (a.includes(b) || b.includes(a))) return true;
    if (min >= 5) {
      const sc = phraseScore(a, b);
      if (sc.score >= 0.65) return true;
    }
    return false;
  }

  function buildSongWordMap(songState) {
    const pages = [];
    const words = [];
    for (const sec of (songState.sections || [])) {
      const secPages = splitSectionPages(sec.lyrics, songState.layout);
      for (let pIdx = 0; pIdx < secPages.length; pIdx++) {
        const flatIdx = pages.length;
        const lines = secPages[pIdx];
        const startWord = words.length;
        const pageWords = [];
        lines.forEach((line, lineInPage) => {
          for (const tok of phoneticTokens(line)) {
            pageWords.push({ norm: tok, lineInPage });
          }
        });
        const pageWordCount = pageWords.length;
        pageWords.forEach((pw, wordInPage) => {
          words.push({
            norm: pw.norm,
            flatIdx,
            section: sec.index,
            page: pIdx,
            lineInPage: pw.lineInPage,
            wordInPage,
            pageWordCount
          });
        });
        pages.push({
          flatIdx,
          section: sec.index,
          page: pIdx,
          label: `${sec.label}${secPages.length > 1 ? ' · p.' + (pIdx + 1) : ''}`,
          lines,
          startWord,
          endWord: Math.max(startWord, words.length - 1),
          wordCount: pageWordCount
        });
      }
    }
    return { pages, words };
  }

  function matchLyricsUtterance(spokenText, songState, setlistSongs = setlistLyricsCache) {
    const spNorm = phoneticNorm(spokenText);
    if (spNorm.length < 3 || !songState) return null;

    const hasOpenSong = Array.isArray(songState.sections) && songState.sections.length > 0;
    const curLines = (songState.current || []).filter(x => String(x || '').trim());
    const curFullText = curLines.join(' ');

    if (hasOpenSong) {
      const map = buildSongWordMap(songState);
      const songKey = (songState.selectedId || songState.songId || songState.title || '') + '|' + (songState.layout || 'lower2') + '|' + map.pages.length;
      const curFlatIdx = map.pages.findIndex(p => p.section === (songState.section || 0) && p.page === ((songState.page || 1) - 1));
      const curPage = curFlatIdx >= 0 ? map.pages[curFlatIdx] : null;
      const nextPage = (curFlatIdx >= 0 && curFlatIdx + 1 < map.pages.length) ? map.pages[curFlatIdx + 1] : null;

      // Sync cursor whenever song or displayed page changed externally (or on first chunk)
      if (curPage && (cursorState.songKey !== songKey || cursorState.flatPageIdx !== curFlatIdx)) {
        const songChanged = cursorState.songKey !== songKey;
        cursorState = { songKey, flatPageIdx: curFlatIdx, wordIdx: curPage.startWord, lastMoveAt: Date.now() };
        if (songChanged) estimatedWps = 1.6; // reset pace cleanly for a new song
      }

      // 1. FORWARD WORD-CURSOR WINDOW (current slide + immediate next slide)
      //    Walks monotonically forward so repeated phrases ("I worship You", "Kitang tanan")
      //    and overlap echoes ("Peace.") NEVER jump to the wrong page or double-advance!
      if (curPage && curLines.length > 0 && map.words.length > 0) {
        const winStart = Math.max(curPage.startWord, cursorState.wordIdx - 1);
        const winEnd = nextPage ? nextPage.endWord : curPage.endWord;
        const spokenToks = phoneticTokens(spokenText);

        // Sequential monotonic word alignment inside [winStart..winEnd]
        let scanPtr = winStart;
        let matchedCount = 0;
        let maxMatchedIdx = -1;
        let distinctiveHit = false;
        for (const st of spokenToks) {
          // Search a small lookahead from scanPtr (preferring nearest word forward!)
          const lookLimit = Math.min(winEnd, scanPtr + 10);
          for (let wi = scanPtr; wi <= lookLimit; wi++) {
            if (wordSimilar(st, map.words[wi].norm)) {
              matchedCount++;
              if (st.length >= 5) distinctiveHit = true;
              maxMatchedIdx = wi;
              scanPtr = wi + 1;
              break;
            }
          }
        }

        // Also check phrase-level trigram match against current page lines (for merged Cebuano words)
        const curPhraseSc = bestLineScore(spokenText, curPage.lines);
        const nextPhraseSc = nextPage ? bestLineScore(spokenText, nextPage.lines) : { score: 0, matchedChars: 0 };

        const wordHit = matchedCount >= 2 || (matchedCount === 1 && distinctiveHit && spokenToks.length <= 2);
        if (wordHit && maxMatchedIdx >= 0) {
          // Overlap echo guard: if the furthest matched word is AT or BEHIND our current cursor, do NOT advance again!
          const progressed = maxMatchedIdx > cursorState.wordIdx;
          const nowTs = Date.now();
          if (progressed) {
            // Update live singing tempo (words per second) using exponential moving average
            const deltaWords = maxMatchedIdx - cursorState.wordIdx;
            const dtSec = cursorState.lastMoveAt ? (nowTs - cursorState.lastMoveAt) / 1000 : 0;
            if (dtSec >= 0.45 && dtSec <= 7.0 && deltaWords >= 1 && deltaWords <= 14) {
              const instWps = Math.max(0.5, Math.min(4.5, deltaWords / dtSec));
              estimatedWps = estimatedWps * 0.65 + instWps * 0.35;
              if (listening) updateIndicators();
            }
            cursorState.wordIdx = maxMatchedIdx;
            cursorState.lastMoveAt = nowTs;
          }
          lastOpenSongHitAt = nowTs;
          lastLyricActivityAt = nowTs;

          const mw = map.words[cursorState.wordIdx];
          if (mw && mw.flatIdx > curFlatIdx && matchedCount >= 2) {
            return { kind: 'next', immediate: true, score: 0.9, label: 'Next page (cursor)' };
          }
          if (mw && mw.flatIdx === curFlatIdx && progressed) {
            const avgLatMs = betaStats.chunks ? Math.min(1800, betaStats.totalMs / betaStats.chunks) : 600;
            let needWord;
            let holdMs = 0;
            let tag = 'on-beat cursor';
            if (cfg.timing === 'standard') {
              needWord = Math.max(1, curPage.wordCount - 1);
              holdMs = 650;
              tag = 'end-of-slide cursor';
            } else if (cfg.timing === 'predictive') {
              needWord = Math.max(2, Math.min(curPage.wordCount - 2, Math.ceil(curPage.wordCount * 0.72)));
              holdMs = 0;
              tag = 'predictive cursor';
            } else {
              // Adaptive Tempo: calculate lead words from live singing pace (words/sec) + Whisper latency
              const leadWords = Math.max(1, Math.min(3, Math.round(estimatedWps * ((avgLatMs + 500) / 1000))));
              needWord = Math.max(2, curPage.wordCount - leadWords);
              holdMs = estimatedWps < 1.45 ? 600 : estimatedWps < 2.15 ? 280 : 0;
              tag = `adaptive ${estimatedWps < 1.45 ? 'slow' : estimatedWps > 2.25 ? 'fast' : 'med'} (${estimatedWps.toFixed(1)} w/s)`;
            }
            if (mw.wordInPage >= needWord) {
              return { kind: 'next', immediate: holdMs === 0, holdMs, score: 0.85, label: `Next page (${tag})` };
            }
          }
          // Matched inside the current slide — STAY PUT (never let repeated phrases jump to another page!)
          return null;
        }

        // Phrase fallback for heavily merged Cebuano/Tagalog words on the immediate next page or current slide tail
        if (nextPhraseSc.score >= 0.62 && nextPhraseSc.matchedChars >= 7 && nextPhraseSc.score >= curPhraseSc.score + 0.06) {
          lastOpenSongHitAt = Date.now();
          lastLyricActivityAt = Date.now();
          return { kind: 'next', immediate: true, score: nextPhraseSc.score, label: 'Next page' };
        }
        if (curPhraseSc.score >= 0.56) {
          lastOpenSongHitAt = Date.now();
          lastLyricActivityAt = Date.now();
          // Only trigger phrase-fallback advance on the TAIL (last 2 words) of Line 2 so it never fires too early
          const lastLine = curPage.lines[curPage.lines.length - 1];
          const lWords = lastLine.trim().split(/\s+/).filter(Boolean);
          const tailOnly = lWords.length >= 3 ? lWords.slice(-2).join(' ') : lastLine.slice(Math.floor(lastLine.length * 0.5));
          const tailSc = phoneticNorm(tailOnly).length >= 5 ? phraseScore(spokenText, tailOnly) : { score: 0, matchedChars: 0 };
          if (tailSc.score >= 0.66 && tailSc.matchedChars >= 6) {
            return { kind: 'next', immediate: cfg.timing !== 'standard', score: tailSc.score, label: 'Next page (on-beat tail)' };
          }
          return null;
        }
      }

      // 2. SPONTANEOUS SECTION JUMP (only runs when the forward window did NOT match!)
      //    Requires a strong, distinctive match (0.72+, 9+ chars) with proximity priority.
      if (spNorm.length >= 6) {
        let best = null;
        for (const p of map.pages) {
          if (curLines.length > 0 && p.flatIdx === curFlatIdx) continue;
          if (curLines.length > 0 && p.flatIdx === curFlatIdx + 1) continue;
          if (curFullText && phraseScore(p.lines.join(' '), curFullText).score >= 0.82) continue;
          const delta = p.section - (songState.section || 0);
          const proxBonus = delta === 1 ? 0.14
            : delta === 0 ? 0.08
            : delta === 2 ? 0.08
            : delta === -1 ? 0.05
            : -0.04 * Math.min(4, Math.abs(delta) - 1);
          const sc = bestLineScore(spokenText, p.lines);
          if (sc.score >= 0.72 && sc.matchedChars >= 9) {
            const rank = sc.score + proxBonus;
            if (!best || rank > best.rank || (Math.abs(rank - best.rank) < 0.01 && Math.abs(delta) < Math.abs(best.delta))) {
              best = { kind: 'sectionPage', section: p.section, page: p.page, score: sc.score, rank, delta, label: p.label };
            }
          }
        }
        if (best) return best;
      }
    }

    // 3. Active Setlist auto-switch: if the open song didn't match (or NO song is open yet),
    //    search ONLY the songs in the active setlist (by lyrics AND title).
    //    When a song is actively playing (< 15s since last hit), require either a very strong match (0.78+)
    //    or 2 consecutive chunks pointing to the same other song so it NEVER falsely jumps mid-song!
    if (cfg.scope === 'setlist' && Array.isArray(setlistSongs) && setlistSongs.length) {
      const openId = songState.selectedId || songState.songId || '';
      const activeList = getActiveSetlist(songState);
      const listIds = (activeList && Array.isArray(activeList.items)) ? activeList.items : [];
      const openSongQuiet = !hasOpenSong || (Date.now() - lastOpenSongHitAt > 15000);
      const minSetlistScore = openSongQuiet ? 0.62 : 0.68;
      let bestSong = null;
      for (const s of setlistSongs) {
        if (!s || !s.songId || (hasOpenSong && s.songId === openId)) continue;
        const listIdx = listIds.indexOf(s.songId);
        // Check song title
        if (s.title) {
          const tsc = phraseScore(spokenText, s.title);
          if (tsc.score >= 0.70 && tsc.matchedChars >= 7 && (!bestSong || tsc.score > bestSong.score)) {
            bestSong = { kind: 'song', id: s.songId, index: listIdx >= 0 ? listIdx : null, section: 0, page: 0, score: tsc.score, matchedChars: tsc.matchedChars, label: `Setlist -> ${s.title}` };
          }
        }
        // Check lyrics of every section/page in this setlist song (prefer earlier sections on ties)
        for (const sec of (s.sections || [])) {
          const pages = splitSectionPages(sec.lyrics, songState.layout);
          for (let pIdx = 0; pIdx < pages.length; pIdx++) {
            const sc = bestLineScore(spokenText, pages[pIdx]);
            if (sc.score >= minSetlistScore && sc.matchedChars >= 8) {
              const rank = sc.score - sec.index * 0.015;
              if (!bestSong || rank > (bestSong.rank ?? bestSong.score)) {
                bestSong = { kind: 'song', id: s.songId, index: listIdx >= 0 ? listIdx : null, section: sec.index, page: pIdx, score: sc.score, matchedChars: sc.matchedChars, rank, label: `Setlist -> ${s.title} (${sec.label}${pages.length > 1 ? ' · p.' + (pIdx + 1) : ''})` };
              }
            }
          }
        }
      }
      if (bestSong) {
        const now = Date.now();
        const confirmed = openSongQuiet
          || (bestSong.score >= 0.78 && (bestSong.matchedChars || 0) >= 12)
          || (pendingSetlistCandidate && pendingSetlistCandidate.id === bestSong.id && now - pendingSetlistCandidate.at <= 10000);
        if (confirmed) {
          pendingSetlistCandidate = null;
          return bestSong;
        }
        pendingSetlistCandidate = { id: bestSong.id, at: now };
        return null;
      }
    }
    return null;
  }

  function applyMatch(match) {
    if (!match) return false;
    armedAdvance = null;
    recentChunks = [];
    cursorState = { songKey: '', flatPageIdx: -1, wordIdx: 0, lastMoveAt: Date.now() };
    lastOpenSongHitAt = Date.now();
    lastLyricActivityAt = Date.now();
    if (match.kind === 'next') {
      SW.command('next');
      betaStats.advanced++;
      lastAdvanceAt = Date.now();
      return true;
    }
    if (match.kind === 'sectionPage') {
      SW.command('sectionPage', { section: match.section, page: match.page });
      betaStats.jumps++;
      lastAdvanceAt = Date.now();
      return true;
    }
    if (match.kind === 'song' && match.id) {
      pendingSongJump = { id: match.id, section: match.section || 0, page: match.page || 0, at: Date.now() };
      SW.command('song', { id: match.id, index: match.index });
      betaStats.jumps++;
      lastAdvanceAt = Date.now();
      return true;
    }
    return false;
  }

  function handleUtterance(msg) {
    if (!listening) return;
    betaStats.chunks++;
    betaStats.totalMs += (msg.elapsedMs || 0);
    const st = SW.state();
    let action = '';
    const now = Date.now();
    const text = String(msg.text || '').trim();
    const hasSubstance = phoneticNorm(text).length >= 4;
    if (hasSubstance) {
      recentChunks = recentChunks.filter(c => now - c.t <= 8000);
      recentChunks.push({ t: now, text });
      if (recentChunks.length > 3) recentChunks.shift();
    }

    if (hasSubstance && now >= manualOverrideUntil && now - lastAdvanceAt >= 1400) {
      let match = matchLyricsUtterance(text, st);
      if (!match && recentChunks.length >= 2) {
        const combined = recentChunks.map(c => c.text).join(' ');
        match = matchLyricsUtterance(combined, st);
      }
      if (match) {
        const holdMs = typeof match.holdMs === 'number' ? match.holdMs : (cfg.timing === 'standard' ? 650 : 0);
        const shouldHoldNote = match.kind === 'next'
          && !match.immediate
          && holdMs > 0
          && latestSpeaking
          && latestRms >= Math.max(0.015, (cfg.vadThreshold || 0.012) * 1.45);
        if (shouldHoldNote) {
          armedAdvance = { match, armedAt: now, maxWaitMs: holdMs };
          action = 'Armed (holding note) -> ' + match.label;
        } else if (applyMatch(match)) {
          action = 'Auto -> ' + match.label;
        }
      }
    }

    betaLog.push({
      t: new Date().toLocaleTimeString([], { hour12: false }),
      audioSec: msg.audioSec,
      elapsedMs: msg.elapsedMs,
      song: st?.title || '-',
      text: msg.text,
      action
    });
    if (betaLog.length > 150) betaLog.shift();
    if (setupDlg.open) updateBetaSummary();
  }

  async function startLyricsVoice(sourceId, sourceLabel) {
    if (!sourceId) {
      S.status('Select an audio source first.');
      return false;
    }
    // Stop Sermon Voice if active so only one detector runs at a time
    if (window.iowoVoice?.state?.().listening) await window.iowoVoice.stop();

    $('songVoiceToggleBtn').disabled = true;
    $('songVoiceInfo').textContent = 'Starting lyrics engine…';
    try {
      await syncSetlistLyrics(true);
      const res = await rpc('voiceStart', {
        scope: 'song',
        deviceId: sourceId,
        deviceLabel: sourceLabel,
        engine: cfg.engine,
        model: cfg.model,
        language: cfg.language,
        vadThreshold: cfg.vadThreshold,
        prompt: buildOpenSongPrompt()
      });
      if (!res.ok) throw new Error(res.error || 'Could not start Lyrics Voice.');
      listening = true;
      sessionSourceConfirmed = true;
      lastLyricActivityAt = Date.now();
      if (idleClearTimer) clearInterval(idleClearTimer);
      idleClearTimer = setInterval(() => {
        if (!listening || cfg.autoClearIdle === false) return;
        const st = SW.state();
        const live = st && Array.isArray(st.current) && st.current.length > 0;
        const now = Date.now();
        if (live && now >= manualOverrideUntil && now - lastLyricActivityAt >= 18000) {
          SW.command('clear');
          lastLyricActivityAt = now;
          betaLog.push({
            t: new Date().toLocaleTimeString([], { hour12: false }),
            audioSec: 0, elapsedMs: 0, song: st?.title || '-', text: '(instrumental / narration)',
            action: 'Auto -> Clear lyrics'
          });
          if (betaLog.length > 150) betaLog.shift();
          if (setupDlg.open) updateBetaSummary();
        }
      }, 1500);
      activeDeviceId = res.deviceId || sourceId;
      activeDeviceName = res.deviceName || sourceLabel || sourceId;
      cfg.lastDeviceId = activeDeviceId;
      cfg.lastDeviceName = activeDeviceName;
      persistConfig();
      updateIndicators();
      return true;
    } catch (err) {
      listening = false;
      updateIndicators();
      $('songVoiceInfo').textContent = 'Error: ' + err.message;
      return false;
    } finally {
      $('songVoiceToggleBtn').disabled = false;
    }
  }

  async function stopLyricsVoice() {
    listening = false;
    armedAdvance = null;
    if (idleClearTimer) { clearInterval(idleClearTimer); idleClearTimer = null; }
    try { await rpc('voiceStop'); } catch { }
    updateIndicators();
  }

  async function openSetupDialog() {
    await refreshStatus();
    const hw = hostInfo.hardware;
    const cleanNote = (hw?.RecommendationNote || '').replace(/\bNVIDIA\s+NVIDIA\b/gi, 'NVIDIA');
    $('svHwBox').innerHTML = hw
      ? `<strong>Laptop hardware:</strong> ${hw.CpuCores} threads · ${hw.RamGb} GB RAM${hw.HasNvidiaGpu ? ` · ${hw.GpuName} (driver ${hw.DriverVersion})` : ' · No NVIDIA GPU'}<br><span style="color:#5eead4;">${cleanNote}</span>`
      : 'Hardware info unavailable.';
    $('svEngineSelect').value = cfg.engine;
    $('svModelSelect').value = cfg.model;
    $('svLangSelect').value = cfg.language;
    if ($('svTimingSelect')) $('svTimingSelect').value = cfg.timing || 'auto';
    $('svSensSlider').value = String(cfg.vadThreshold);
    $('svSensLabel').textContent = Number(cfg.vadThreshold).toFixed(3);
    if ($('svAutoClearChk')) $('svAutoClearChk').checked = cfg.autoClearIdle !== false;
    $('svBetaIncludeChk').checked = cfg.betaIncludeText !== false;
    populateSources($('svSourceSelect'), cfg.lastDeviceId);
    updateGuide();
    updateBetaSummary();
    S.open(setupDlg);
    if (!listening && $('svSourceSelect').value) {
      rpc('voicePreviewMic', {
        deviceId: $('svSourceSelect').value,
        deviceLabel: $('svSourceSelect').selectedOptions[0]?.textContent || ''
      }).catch(() => {});
    }
  }

  async function openConfirmDialog() {
    await refreshStatus();
    populateSources($('svConfirmSelect'), cfg.lastDeviceId);
    S.open(confirmDlg);
    if ($('svConfirmSelect').value) {
      rpc('voicePreviewMic', {
        deviceId: $('svConfirmSelect').value,
        deviceLabel: $('svConfirmSelect').selectedOptions[0]?.textContent || ''
      }).catch(() => {});
    }
  }

  setupDlg.addEventListener('close', () => { if (!listening) rpc('voiceStopPreview').catch(() => {}); });
  confirmDlg.addEventListener('close', () => { if (!listening) rpc('voiceStopPreview').catch(() => {}); });

  // --- 5. Event Bindings ---
  $('songVoiceToggleBtn').onclick = async () => {
    if (listening) { await stopLyricsVoice(); return; }
    loadSavedConfig();
    await refreshStatus();
    if (!cfg.tested) await openSetupDialog();
    else if (!sessionSourceConfirmed) await openConfirmDialog();
    else await startLyricsVoice(cfg.lastDeviceId, cfg.lastDeviceName);
  };
  $('songVoiceScopeSelect').onchange = () => {
    cfg.scope = $('songVoiceScopeSelect').value;
    persistConfig();
    if (listening) syncSongPrompt();
  };
  $('songVoiceTimingSelect').onchange = () => {
    cfg.timing = $('songVoiceTimingSelect').value;
    if ($('svTimingSelect')) $('svTimingSelect').value = cfg.timing;
    persistConfig();
  };
  $('songVoiceSettingsBtn').onclick = openSetupDialog;
  $('svSourceSelect').onchange = () => {
    updateGuide();
    if (!listening && $('svSourceSelect').value) {
      rpc('voicePreviewMic', { deviceId: $('svSourceSelect').value, deviceLabel: $('svSourceSelect').selectedOptions[0]?.textContent || '' }).catch(() => {});
    }
  };
  $('svConfirmSelect').onchange = () => {
    if (!listening && $('svConfirmSelect').value) {
      rpc('voicePreviewMic', { deviceId: $('svConfirmSelect').value, deviceLabel: $('svConfirmSelect').selectedOptions[0]?.textContent || '' }).catch(() => {});
    }
  };
  $('svEngineSelect').onchange = () => {
    $('svModelSelect').value = $('svEngineSelect').value === 'cuda' ? 'ggml-large-v3-turbo-q5_0.bin' : 'ggml-small-q5_1.bin';
  };
  $('svSensSlider').oninput = () => {
    const v = parseFloat($('svSensSlider').value);
    $('svSensLabel').textContent = v.toFixed(3);
    cfg.vadThreshold = v;
    if (listening) rpc('voiceSetVad', { vadThreshold: v }).catch(() => {});
  };
  $('svRefreshBtn').onclick = async () => { await refreshStatus(); populateSources($('svSourceSelect'), $('svSourceSelect').value || cfg.lastDeviceId); updateGuide(); };
  $('svConfirmRefreshBtn').onclick = async () => { await refreshStatus(); populateSources($('svConfirmSelect'), $('svConfirmSelect').value || cfg.lastDeviceId); };
  $('svRunTestBtn').onclick = async () => {
    const engine = $('svEngineSelect').value, model = $('svModelSelect').value;
    const vbox = $('svVerdictBox');
    $('svRunTestBtn').disabled = true;
    vbox.hidden = false; vbox.className = 'voice-verdict moderate'; vbox.textContent = 'Running 5-second laptop suitability test…';
    try {
      const res = await rpc('voiceBenchmark', { engine, model });
      if (!res.ok) throw new Error(res.error || 'Benchmark failed.');
      cfg.tested = true; cfg.engine = engine; cfg.model = model;
      cfg.lastBenchMs = res.data.steadyMs; cfg.lastVerdict = res.data.verdict;
      persistConfig();
      vbox.className = 'voice-verdict ' + res.data.verdict;
      vbox.textContent = res.data.summary;
    } catch (err) {
      vbox.className = 'voice-verdict slow'; vbox.textContent = 'Test failed: ' + err.message;
    } finally {
      $('svRunTestBtn').disabled = false;
    }
  };
  $('svSaveOnlyBtn').onclick = () => {
    cfg.engine = $('svEngineSelect').value;
    cfg.model = $('svModelSelect').value;
    cfg.language = $('svLangSelect').value;
    cfg.timing = $('svTimingSelect') ? $('svTimingSelect').value : 'auto';
    if ($('songVoiceTimingSelect')) $('songVoiceTimingSelect').value = cfg.timing;
    cfg.vadThreshold = parseFloat($('svSensSlider').value);
    cfg.autoClearIdle = $('svAutoClearChk') ? $('svAutoClearChk').checked : true;
    cfg.lastDeviceId = $('svSourceSelect').value;
    cfg.lastDeviceName = $('svSourceSelect').selectedOptions[0]?.textContent?.replace(/^★\s*/, '') || '';
    persistConfig();
    setupDlg.close();
    updateIndicators();
  };
  $('svSaveStartBtn').onclick = async () => {
    cfg.engine = $('svEngineSelect').value;
    cfg.model = $('svModelSelect').value;
    cfg.language = $('svLangSelect').value;
    cfg.timing = $('svTimingSelect') ? $('svTimingSelect').value : 'auto';
    if ($('songVoiceTimingSelect')) $('songVoiceTimingSelect').value = cfg.timing;
    cfg.vadThreshold = parseFloat($('svSensSlider').value);
    cfg.autoClearIdle = $('svAutoClearChk') ? $('svAutoClearChk').checked : true;
    cfg.tested = true;
    const id = $('svSourceSelect').value;
    const label = $('svSourceSelect').selectedOptions[0]?.textContent?.replace(/^★\s*/, '') || '';
    persistConfig();
    setupDlg.close();
    await startLyricsVoice(id, label);
  };
  $('svConfirmSettingsBtn').onclick = () => { confirmDlg.close(); openSetupDialog(); };
  $('svConfirmStartBtn').onclick = async () => {
    const id = $('svConfirmSelect').value;
    const label = $('svConfirmSelect').selectedOptions[0]?.textContent?.replace(/^★\s*/, '') || '';
    confirmDlg.close();
    await startLyricsVoice(id, label);
  };
  $('svBetaIncludeChk').onchange = () => { cfg.betaIncludeText = $('svBetaIncludeChk').checked; persistConfig(); };
  $('svCopyBetaBtn').onclick = async () => {
    try { await navigator.clipboard.writeText(buildBetaReport()); } catch { }
    $('svCopyBetaBtn').textContent = 'Copied!';
    setTimeout(() => { $('svCopyBetaBtn').textContent = 'Copy Report'; }, 1500);
  };
  $('svSaveBetaBtn').onclick = () => {
    const blob = new Blob([buildBetaReport()], { type: 'text/plain;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a'); a.href = url; a.download = `iowo-lyrics-beta-${new Date().toISOString().slice(0, 10)}.txt`;
    document.body.appendChild(a); a.click(); a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 2000);
  };
  $('svClearBetaBtn').onclick = () => { betaLog = []; betaStats = { chunks: 0, advanced: 0, jumps: 0, dropped: 0, errors: 0, totalMs: 0 }; updateBetaSummary(); };

  // User override: manual clicks / arrow keys in Song mode win immediately
  for (const id of ['songSections', 'previousSection', 'nextSection', 'clearLyrics', 'setlistItems']) {
    $(id)?.addEventListener('click', () => { armedAdvance = null; manualOverrideUntil = Date.now() + 3500; lastLyricActivityAt = Date.now(); }, true);
  }
  window.addEventListener('keydown', e => {
    if (document.body.dataset.workspace === 'song' && ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'].includes(e.key)) {
      armedAdvance = null;
      manualOverrideUntil = Date.now() + 3500;
      lastLyricActivityAt = Date.now();
    }
  });
  window.addEventListener('songcontentchange', syncSongPrompt);
  $('setlistSelect')?.addEventListener('change', () => { if (listening) syncSongPrompt(); });

  // Keep Voice Lyrics running when switching between Song, Media, and Live tabs!
  // It only stops when the user clicks Voice Lyrics: ON or starts Sermon Voice.

  h.addEventListener('message', e => {
    const m = e.data;
    if (!m || !m.type) return;
    if (m.requestId && pendingRpc.has(m.requestId)) {
      const entry = pendingRpc.get(m.requestId);
      clearTimeout(entry.timer);
      pendingRpc.delete(m.requestId);
      entry.resolve(m);
      return;
    }
    if (m.type === 'voiceLevel') {
      latestRms = Number(m.rms || 0);
      latestSpeaking = !!m.speaking;
      if (listening && armedAdvance) {
        const now = Date.now();
        const dipped = !latestSpeaking || latestRms < Math.max(0.011, (cfg.vadThreshold || 0.012) * 1.15);
        const timedOut = now - armedAdvance.armedAt >= armedAdvance.maxWaitMs;
        if (now >= manualOverrideUntil && (dipped || timedOut)) {
          const pending = armedAdvance.match;
          armedAdvance = null;
          applyMatch(pending);
        }
      }
      const scale = String(activeDeviceId || cfg.lastDeviceId || '').startsWith('studio:') ? 0.35 : 0.10;
      const pct = Math.min(100, Math.round((m.rms / scale) * 100)) + '%';
      if (listening) {
        $('songVoiceMeterFill').style.width = pct;
        $('songVoiceDot').className = 'sermon-voice-dot ' + (m.speaking ? 'speaking' : 'live');
      }
      if (setupDlg.open) $('svSetupMeterFill').style.width = pct;
      if (confirmDlg.open) $('svConfirmMeterFill').style.width = pct;
    } else if (m.type === 'voiceUtterance' && m.scope === 'song') {
      handleUtterance(m);
    } else if (m.type === 'voiceDropped' && listening) {
      betaStats.dropped++;
    } else if (m.type === 'voiceError' && listening) {
      betaStats.errors++;
    }
  });

  window.addEventListener('sermonlibrarychange', () => { loadSavedConfig(); updateIndicators(); });
  setTimeout(() => { loadSavedConfig(); updateIndicators(); }, 450);

  window.iowoSongVoice = {
    state: () => ({ listening, cfg: { ...cfg }, activeDeviceName }),
    stop: stopLyricsVoice,
    testMatch: matchLyricsUtterance
  };
})();
