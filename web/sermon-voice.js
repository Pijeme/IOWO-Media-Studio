'use strict';
// Sermon Mode — Offline Voice Bible Verse Detection (EN / Tagalog / Cebuano)
// Only validated Bible verses are retained; non-verse speech is discarded immediately in memory.
(() => {
  const $ = id => document.getElementById(id);
  const h = chrome.webview;
  const S = window.iowoSermon;
  const Parser = window.IOWOSpokenBibleParser;
  if (!S || !Parser) return;

  const DEFAULT_CFG = {
    tested: false,
    engine: 'cpu',
    model: 'ggml-small-q5_1.bin',
    language: 'auto',
    mode: 'suggest',      // 'suggest' | 'instant' | 'delay'
    autoAdvance: true,    // auto-advance 2-line / multi-page scripture while reading aloud
    autoVerseList: true,  // auto-record captured verses into today's "Voice Captured · YYYY-MM-DD" Verse List
    betaIncludeText: true,// include short spoken phrases in beta report for tuning
    vadThreshold: 0.012,
    lastDeviceId: '',
    lastDeviceName: '',
    lastBenchMs: 0,
    lastVerdict: ''
  };

  let cfg = { ...DEFAULT_CFG };
  let hostInfo = null;
  let listening = false;
  let sessionMicConfirmed = false;
  let activeDeviceId = '';
  let activeDeviceName = '';
  let parserState = { book: null, chapter: null, expecting: null };
  let lastExpectingAt = 0;
  let manualOverrideUntil = 0;
  let lastAutoAdvanceAt = 0;
  let autoListId = '';
  let pendingTimer = null;
  let capturedVerses = []; // Only validated verses (max 40)
  let recentSlowCount = 0;
  let recentDropTimes = [];
  let betaLog = []; // capped at 150 entries in memory
  let betaStats = { chunks: 0, matched: 0, advanced: 0, navs: 0, dropped: 0, errors: 0, totalMs: 0 };
  let pendingRpc = new Map();

  function recordBeta(kind, info = {}) {
    betaLog.push({
      t: new Date().toLocaleTimeString([], { hour12: false }),
      kind,
      ...info
    });
    if (betaLog.length > 150) betaLog.shift();
    if (setupDlg && setupDlg.open) updateBetaSummary();
  }

  function buildBetaReport() {
    const avgMs = betaStats.chunks ? Math.round(betaStats.totalMs / betaStats.chunks) : 0;
    const hw = hostInfo?.hardware;
    const hwLine = hw
      ? `${hw.CpuCores} threads | ${hw.RamGb} GB RAM | ${hw.HasNvidiaGpu ? `${hw.GpuName} (driver ${hw.DriverVersion}, ${hw.VramMb} MB)` : 'No NVIDIA GPU'}`
      : 'Unknown';
    const header = [
      '=== IOWO MEDIA STUDIO · VOICE BETA DIAGNOSTICS ===',
      `Generated: ${new Date().toISOString()}`,
      `Hardware: ${hwLine}`,
      `Engine: ${cfg.engine === 'cuda' ? 'GPU: RTX CUDA' : 'CPU Only'} | Model: ${cfg.model} | Lang: ${cfg.language}`,
      `Audio Input: ${activeDeviceName || cfg.lastDeviceName || 'None'} | VAD: ${cfg.vadThreshold}`,
      `Mode: ${cfg.mode} | Auto-advance: ${cfg.autoAdvance !== false} | Last Bench: ${cfg.lastBenchMs || 0} ms`,
      `Summary: ${betaStats.chunks} chunks | ${betaStats.matched} matched | ${betaStats.advanced} auto-adv | ${betaStats.navs} nav | ${betaStats.dropped} dropped | ${betaStats.errors} errors | avg ${avgMs} ms`,
      '--------------------------------------------------'
    ].join('\n');

    const lines = betaLog.map((e, i) => {
      if (e.kind === 'chunk') {
        const phrase = cfg.betaIncludeText !== false && e.text ? `\n  HEARD:  ${JSON.stringify(e.text)}` : '';
        const act = e.action ? `\n  ACTION: ${e.action}` : '';
        const rej = e.rejected && e.rejected.length ? `\n  REJECT: ${e.rejected.join('; ')}` : '';
        return `#${i + 1} [${e.t}] CHUNK (${e.audioSec}s, ${e.elapsedMs}ms)${phrase}\n  MATCH:  ${e.matched && e.matched.length ? e.matched.join(', ') : 'NONE'}${act}${rej}`;
      }
      return `#${i + 1} [${e.t}] ${e.kind.toUpperCase()}: ${e.message || ''}`;
    });
    return header + '\n' + (lines.length ? lines.join('\n') : '(No voice events recorded yet this session)');
  }

  function updateBetaSummary() {
    const el = $('voiceBetaSummary');
    if (!el) return;
    const avgMs = betaStats.chunks ? Math.round(betaStats.totalMs / betaStats.chunks) : 0;
    el.textContent = `${betaStats.chunks} chunks · ${betaStats.matched} matched · ${betaStats.advanced} auto-adv · ${betaStats.dropped} dropped · ${betaStats.errors} err · avg ${avgMs} ms`;
  }

  function rpc(type, payload = {}) {
    return new Promise((resolve, reject) => {
      const requestId = 'voice-' + crypto.randomUUID();
      const timer = setTimeout(() => {
        pendingRpc.delete(requestId);
        reject(new Error('Voice request timed out.'));
      }, 600000); // long timeout for optional large model downloads
      pendingRpc.set(requestId, { resolve, reject, timer });
      h.postMessage({ type, requestId, ...payload });
    });
  }

  function loadSavedConfig() {
    const saved = S.setting('voiceBibleConfig');
    if (saved && typeof saved === 'object') {
      cfg = { ...DEFAULT_CFG, ...saved };
      if ($('voiceModeSelect')) $('voiceModeSelect').value = cfg.mode;
      if ($('voiceAutoAdvanceChk')) $('voiceAutoAdvanceChk').checked = cfg.autoAdvance !== false;
    }
  }

  function persistConfig() {
    S.save('settings', 'voiceBibleConfig', { ...cfg });
  }

  // --- 1. Build Compact Voice Bar inside Sermon Workspace ---
  const voiceBar = document.createElement('section');
  voiceBar.id = 'sermonVoiceBar';
  voiceBar.className = 'sermon-voice-bar';
  voiceBar.setAttribute('aria-label', 'Voice Bible Verse Detection');
  voiceBar.innerHTML = `
    <div class="sermon-voice-row">
      <button id="voiceToggleBtn" type="button" class="sermon-voice-toggle" aria-pressed="false" title="Start or stop offline Voice Bible Detection">
        <span id="voiceDot" class="sermon-voice-dot"></span>
        <span id="voiceToggleLabel">Voice Bible: OFF</span>
      </button>
      <select id="voiceModeSelect" aria-label="Voice display mode" title="Choose how detected verses are shown">
        <option value="suggest">Mode: 1-Click Suggest</option>
        <option value="instant">Mode: Instant Auto-Show</option>
        <option value="delay">Mode: Auto-Show (1.5s)</option>
      </select>
      <label class="sermon-voice-check" title="Automatically advance to the next 2-line page as the preacher reads the verse aloud">
        <input id="voiceAutoAdvanceChk" type="checkbox" checked />
        <span>Auto-advance</span>
      </label>
      <div class="sermon-voice-meter" title="Voice input level"><div id="voiceBarMeterFill" class="sermon-voice-meter-fill"></div></div>
      <span id="voiceBarInfo" class="sermon-voice-info">Audio input: Not active</span>
      <button id="voiceSettingsBtn" type="button" title="Voice engine, model, audio input, and laptop readiness test">Voice settings…</button>
    </div>
    <div id="voiceOverloadBanner" class="sermon-voice-banner" hidden>
      <span id="voiceOverloadText">Your laptop is struggling to keep up with Voice Detection while streaming.</span>
      <div class="sermon-voice-banner-actions">
        <button id="voiceLighterBtn" type="button">Use lighter model</button>
        <button id="voiceStopOverloadBtn" type="button" class="danger">Stop Voice Detection</button>
      </div>
    </div>
    <div id="voicePendingBanner" class="sermon-voice-banner" hidden>
      <span id="voicePendingText">Auto-showing soon…</span>
      <div class="sermon-voice-banner-actions">
        <button id="voiceCancelPendingBtn" type="button">Cancel</button>
      </div>
    </div>
    <div id="voiceCapturedRow" class="sermon-voice-captured" hidden>
      <span class="sermon-voice-captured-label">Captured verses:</span>
      <div id="voiceCapturedChips" style="display:flex;gap:6px;flex-wrap:wrap;align-items:center;"></div>
      <button id="voiceSaveAllBtn" type="button" style="margin-left:auto;font-size:11px;padding:3px 8px;" title="Add latest captured verse to current Verse List">+ Save latest</button>
      <button id="voiceClearCapturedBtn" type="button" style="font-size:11px;padding:3px 8px;">Clear</button>
    </div>
  `;

  const sermonWorkspace = $('sermonWorkspace');
  const heading = sermonWorkspace?.querySelector('.sermon-workspace-heading');
  if (heading) {
    // Move the "Local presentation" badge next to "Stop screen" in the output toolbar
    const badge = heading.querySelector('.sermon-design-badge');
    const stopLedBtn = $('stopLed');
    if (badge && stopLedBtn && stopLedBtn.parentElement) {
      stopLedBtn.after(badge);
    }
    heading.after(voiceBar);
  } else if (sermonWorkspace) {
    sermonWorkspace.prepend(voiceBar);
  }

  // --- 2. Live Mode Audio Mixer Indicator Badge ---
  let mixerBadge = null;
  function ensureMixerBadge() {
    if (mixerBadge && document.body.contains(mixerBadge)) return mixerBadge;
    const toolbar = $('live-mixer')?.querySelector('.audio-toolbar');
    if (!toolbar) return null;
    mixerBadge = document.createElement('span');
    mixerBadge.id = 'mixerVoiceBadge';
    mixerBadge.className = 'mixer-voice-badge';
    mixerBadge.hidden = true;
    toolbar.appendChild(mixerBadge);
    return mixerBadge;
  }

  function shortSourceName(name) {
    const raw = String(name || '').replace(/^★\s*/, '').trim();
    if (!raw) return '';
    if (raw.startsWith('Studio')) return raw.replace(/^Studio\s+Mixer\s*·\s*/i, 'Mixer · ').replace(/^Studio\s*·\s*/i, '');
    const stripped = raw.replace(/\s*\([^)]{8,}\)\s*$/, '').trim();
    return stripped.length > 26 ? stripped.slice(0, 25) + '…' : stripped;
  }

  function updateIndicators() {
    const dot = $('voiceDot');
    const btn = $('voiceToggleBtn');
    const lbl = $('voiceToggleLabel');
    const info = $('voiceBarInfo');
    btn.setAttribute('aria-pressed', String(listening));
    lbl.textContent = listening ? 'Voice Bible: ON' : 'Voice Bible: OFF';
    dot.className = 'sermon-voice-dot' + (listening ? ' live' : '');
    if (listening) {
      const eng = cfg.engine === 'cuda' ? 'GPU' : 'CPU';
      info.textContent = `Input: ${shortSourceName(activeDeviceName) || 'Active mic'} · ${eng} (${cfg.model.replace('ggml-', '').replace('.bin', '')})`;
      info.title = `${activeDeviceName || 'Active mic'} · ${eng} (${cfg.model.replace('ggml-', '').replace('.bin', '')})`;
    } else {
      info.textContent = cfg.lastDeviceName ? `Last input: ${shortSourceName(cfg.lastDeviceName)} (Off)` : 'Audio input: Not active';
      info.title = cfg.lastDeviceName || '';
      $('voiceBarMeterFill').style.width = '0%';
    }
    const badge = ensureMixerBadge();
    if (badge) {
      badge.hidden = !listening;
      if (listening) {
        badge.textContent = `Voice Verse Input: ${activeDeviceName || 'Active Mic'}`;
        badge.title = 'Audio input currently used by Sermon Mode Voice Bible Detection';
      }
    }
  }

  // --- 3. Dialogs: First-Time Setup / Settings, Confirm Audio Input, Disconnect Recovery ---
  const setupDlg = S.dialog('voiceSetupDialog', 'Voice Bible Detection — Setup & Settings', `
    <div class="voice-setup-layout">
      <div class="voice-dialog-body">
        <div id="voiceHwBox" class="voice-hw-box">Checking your laptop hardware…</div>
        <div class="sermon-form-grid">
          <label>Compute Engine
            <select id="voiceEngineSelect">
              <option value="cuda">GPU: NVIDIA RTX CUDA</option>
              <option value="cpu">CPU Only</option>
            </select>
          </label>
          <label>Speech Model
            <select id="voiceModelSelect">
              <option value="ggml-large-v3-turbo-q5_0.bin">large-v3-turbo (574 MB · Best GPU EN/TL/CEB)</option>
              <option value="ggml-small-q5_1.bin">small-q5_1 (190 MB · Balanced CPU/GPU)</option>
              <option value="ggml-base-q5_1.bin">base-q5_1 (60 MB · Lightest CPU)</option>
            </select>
          </label>
          <label>Audio Input Source
            <select id="voiceSettingsMicSelect"></select>
          </label>
          <label>Language Detection
            <select id="voiceLangSelect">
              <option value="auto">Auto-detect (EN / Tagalog / Cebuano)</option>
              <option value="tl">Tagalog / Cebuano / Bisaya (tl)</option>
              <option value="en">English (en)</option>
            </select>
          </label>
        </div>
        <label>Mic Sensitivity (<span id="voiceSensLabel">0.012</span>)
          <input id="voiceSensSlider" type="range" min="0.006" max="0.050" step="0.002" value="0.012" />
        </label>
        <div class="voice-meter-row">
          <span>Mic test:</span>
          <div class="sermon-voice-meter"><div id="voiceSetupMeterFill" class="sermon-voice-meter-fill"></div></div>
          <button id="voiceRefreshMicsBtn" type="button">Refresh mics</button>
        </div>
        <div class="voice-pkg-box">
          <div class="voice-pkg-head">
            <strong>Downloadable Voice Packages</strong>
            <div style="display:flex;gap:5px;">
              <button id="voicePkgRecBtn" type="button">Recommended</button>
              <button id="voicePkgAllBtn" type="button">Select All</button>
              <button id="voicePkgDownloadBtn" type="button" class="primary">Download Selected</button>
            </div>
          </div>
          <div id="voicePkgList" class="voice-pkg-list"></div>
        </div>
        <div id="voiceDownloadBox" hidden>
          <div id="voiceDownloadText" style="font-size:12px;margin-bottom:4px;">Preparing download…</div>
          <div class="voice-progress"><div id="voiceDownloadFill" class="voice-progress-fill"></div></div>
        </div>
        <div id="voiceVerdictBox" class="voice-verdict" hidden></div>
        <div class="voice-actions">
          <button id="voiceRunTestBtn" type="button">Run Laptop Suitability Test</button>
          <button id="voiceSaveStartBtn" type="button" class="primary">Save &amp; Start Listening</button>
          <button id="voiceSaveOnlyBtn" type="button">Save Settings</button>
        </div>
      </div>
      <aside class="voice-side-col">
        <div id="voiceGuidePanel" class="voice-guide-panel" aria-label="Selected settings information"></div>
        <div class="voice-guide-panel" aria-label="Beta Diagnostics">
          <h3>Beta Diagnostics</h3>
          <div id="voiceBetaSummary" style="font-size:11px;color:#94a3b8;">0 chunks · 0 matched · 0 errors</div>
          <label class="sermon-voice-check">
            <input id="voiceBetaIncludeTextChk" type="checkbox" checked />
            <span>Include short spoken phrases (for tuning)</span>
          </label>
          <div style="display:flex;gap:6px;flex-wrap:wrap;">
            <button id="voiceCopyBetaBtn" type="button">Copy Report</button>
            <button id="voiceSaveBetaBtn" type="button">Save .txt</button>
            <button id="voiceClearBetaBtn" type="button">Clear</button>
          </div>
        </div>
      </aside>
    </div>
  `);

  const micConfirmDlg = S.dialog('voiceMicConfirmDialog', 'Confirm Voice Audio Input', `
    <div class="voice-dialog-body">
      <p style="margin:0;font-size:13px;color:#cbd5e1;">Windows audio inputs can change between sessions. Please confirm which microphone or mixer feed to use for Voice Bible Detection:</p>
      <label>Audio Input Source
        <select id="voiceConfirmMicSelect"></select>
      </label>
      <div class="voice-meter-row">
        <span>Signal check:</span>
        <div class="sermon-voice-meter"><div id="voiceConfirmMeterFill" class="sermon-voice-meter-fill"></div></div>
        <button id="voiceConfirmRefreshBtn" type="button">Refresh</button>
      </div>
      <div class="voice-actions">
        <button id="voiceConfirmSettingsBtn" type="button">Voice settings…</button>
        <button id="voiceConfirmStartBtn" type="button" class="primary">Start Listening</button>
      </div>
    </div>
  `);

  const lostDlg = S.dialog('voiceDeviceLostDialog', 'Voice Audio Input Unavailable', `
    <div class="voice-dialog-body">
      <p id="voiceLostMessage" style="margin:0;font-size:13px;color:#fde68a;">The selected audio input became unavailable.</p>
      <label>Choose another available audio input
        <select id="voiceLostMicSelect"></select>
      </label>
      <div class="voice-actions">
        <button id="voiceLostStopBtn" type="button" class="danger">Stop Voice Detection</button>
        <button id="voiceLostResumeBtn" type="button" class="primary">Switch Input &amp; Resume</button>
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

  function populateMicSelect(selectEl, mics, preferredId, mixerSources) {
    selectEl.replaceChildren();
    const ms = mixerSources || hostInfo?.mixerSources;
    const mixerChannels = ms?.channels || [];
    if (ms) {
      const studioGrp = document.createElement('optgroup');
      studioGrp.label = 'Studio Audio (Active Mixer / Media)';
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
      for (const g of (ms.groups || [])) {
        const val = 'studio:group:' + g.id;
        const opt = new Option(`Studio Mixer · Group: ${g.name} (${g.members} ch)`, val);
        if (preferredId === val) opt.selected = true;
        studioGrp.appendChild(opt);
      }
      const masterOpt = new Option('Studio Mixer · Active Master Mix', 'studio:master');
      if (preferredId === 'studio:master') masterOpt.selected = true;
      studioGrp.appendChild(masterOpt);
      selectEl.appendChild(studioGrp);
    }
    const micGrp = document.createElement('optgroup');
    micGrp.label = 'Windows Microphones';
    if (!mics || !mics.length) {
      micGrp.appendChild(new Option('No active microphone found', ''));
    } else {
      for (const m of mics) {
        const opt = new Option((m.IsDefault ? '★ ' : '') + m.Name, m.Id);
        if (preferredId && (m.Id === preferredId || ('mic:' + m.Id) === preferredId)) opt.selected = true;
        micGrp.appendChild(opt);
      }
    }
    selectEl.appendChild(micGrp);
    if (!selectEl.value && mics && mics.length) selectEl.value = mics[0].Id;
    if (!selectEl.dataset.customChWired) {
      selectEl.dataset.customChWired = '1';
      selectEl.addEventListener('change', () => syncCustomChannelPicker(selectEl, hostInfo?.mixerSources?.channels || []));
    }
    syncCustomChannelPicker(selectEl, mixerChannels);
  }

  async function refreshStatus() {
    const res = await rpc('voiceStatus');
    if (!res.ok) throw new Error(res.error || 'Could not query voice status.');
    hostInfo = res.data;
    return hostInfo;
  }

  function isSelectedAssetInstalled(engine, model) {
    if (!hostInfo) return false;
    const engineOk = engine === 'cuda' ? hostInfo.cudaInstalled : hostInfo.cpuInstalled;
    const modelOk = (hostInfo.models || []).some(m => m.file.toLowerCase() === model.toLowerCase());
    return engineOk && modelOk;
  }

  async function ensureAssetsInstalled(engine, model) {
    await refreshStatus();
    if (isSelectedAssetInstalled(engine, model)) return true;
    const box = $('voiceDownloadBox');
    box.hidden = false;
    $('voiceDownloadFill').style.width = '2%';
    $('voiceDownloadText').textContent = 'Downloading required voice files (checks IOWO website first)…';
    const res = await rpc('voiceDownload', { engine, model });
    if (!res.ok) throw new Error(res.error || 'Voice download failed.');
    hostInfo = res.data;
    box.hidden = true;
    return true;
  }

  const VOICE_PACKAGES = [
    { file: 'whisper-bin-x64.zip', label: 'CPU Engine', size: '8.5 MB', kind: 'engine', engine: 'cpu' },
    { file: 'whisper-bin-win-cuda-12.4.0-x64.zip', label: 'RTX CUDA GPU Engine', size: '729 MB', kind: 'engine', engine: 'cuda' },
    { file: 'ggml-base-q5_1.bin', label: 'base-q5_1 (Light CPU)', size: '57 MB', kind: 'model' },
    { file: 'ggml-small-q5_1.bin', label: 'small-q5_1 (Balanced)', size: '181 MB', kind: 'model' },
    { file: 'ggml-large-v3-turbo-q5_0.bin', label: 'large-v3-turbo (Best GPU)', size: '547 MB', kind: 'model' }
  ];

  function isPkgInstalled(pkg) {
    if (!hostInfo) return false;
    if (pkg.engine === 'cpu') return !!hostInfo.cpuInstalled;
    if (pkg.engine === 'cuda') return !!hostInfo.cudaInstalled;
    return (hostInfo.models || []).some(m => m.file.toLowerCase() === pkg.file.toLowerCase());
  }

  function renderPackagePicker(preselectRecommended = false) {
    const list = $('voicePkgList');
    if (!list) return;
    const hw = hostInfo?.hardware;
    const recEngineFile = (hw?.RecommendedEngine === 'cuda') ? 'whisper-bin-win-cuda-12.4.0-x64.zip' : 'whisper-bin-x64.zip';
    const recModelFile = hw?.RecommendedModel || 'ggml-small-q5_1.bin';

    list.replaceChildren();
    for (const pkg of VOICE_PACKAGES) {
      const installed = isPkgInstalled(pkg);
      const isRec = pkg.file === recEngineFile || pkg.file === recModelFile;
      const row = document.createElement('label');
      row.className = 'voice-pkg-row';
      const chk = document.createElement('input');
      chk.type = 'checkbox';
      chk.dataset.pkgFile = pkg.file;
      chk.disabled = installed;
      chk.checked = !installed && preselectRecommended && isRec;
      const text = document.createElement('span');
      text.innerHTML = `<strong>${escapeHtml(pkg.label)}</strong> <small>(${escapeHtml(pkg.size)})</small>` +
        (isRec ? ' <span class="voice-guide-badge">Recommended</span>' : '') +
        (installed ? ' <span class="voice-guide-badge">✓ Installed</span>' : '');
      row.append(chk, text);
      list.appendChild(row);
    }
    const anyMissing = VOICE_PACKAGES.some(p => !isPkgInstalled(p));
    $('voicePkgDownloadBtn').disabled = !anyMissing;
    $('voicePkgDownloadBtn').textContent = anyMissing ? 'Download Selected' : 'All Installed ✓';
  }

  function updateSelectionGuide() {
    const panel = $('voiceGuidePanel');
    if (!panel) return;
    const engine = $('voiceEngineSelect').value;
    const model = $('voiceModelSelect').value;
    const lang = $('voiceLangSelect').value;
    const sens = parseFloat($('voiceSensSlider').value);
    const hw = hostInfo?.hardware;

    const engInstalled = engine === 'cuda' ? !!hostInfo?.cudaInstalled : !!hostInfo?.cpuInstalled;
    const modInstalled = (hostInfo?.models || []).some(m => m.file.toLowerCase() === model.toLowerCase());

    const engineInfo = engine === 'cuda'
      ? {
          title: 'GPU: NVIDIA RTX CUDA',
          badge: engInstalled ? 'Installed' : 'Downloads ~735 MB',
          dl: !engInstalled,
          desc: 'Runs speech recognition on your NVIDIA GPU (~0.2–0.9s per phrase) and leaves your CPU free for cameras, video switching, and Facebook Live. Requires NVIDIA driver 550+.'
        }
      : {
          title: 'CPU Only',
          badge: engInstalled ? 'Installed' : 'Downloads ~9 MB',
          dl: !engInstalled,
          desc: 'Works on any Windows laptop without an NVIDIA GPU. Uses CPU bursts every few seconds — best paired with small-q5_1 or base-q5_1.'
        };

    const modelMap = {
      'ggml-large-v3-turbo-q5_0.bin': {
        title: 'large-v3-turbo (574 MB)',
        desc: 'Highest accuracy for mixed English, Tagalog, and Cebuano preaching (~0.8s on RTX GPU). Too heavy for CPU-only mode.'
      },
      'ggml-small-q5_1.bin': {
        title: 'small-q5_1 (190 MB)',
        desc: 'Balanced multilingual accuracy for English, Tagalog, and Cebuano. Runs ~0.2s on RTX GPU or ~1.4s on a fast CPU.'
      },
      'ggml-base-q5_1.bin': {
        title: 'base-q5_1 (60 MB)',
        desc: 'Lightest & fastest for older CPU-only laptops (~0.7s). Great for English verses; slightly less accurate on heavy Tagalog/Cebuano.'
      }
    };
    const mInfo = modelMap[model] || { title: model, desc: 'Offline Whisper speech model.' };

    const langMap = {
      auto: 'Automatically handles mixed English, Tagalog, and Cebuano (recommended for Filipino preaching).',
      tl: 'Biased toward Tagalog, Cebuano & Bisaya phrases in Latin letters (stops Asian/European hallucinations).',
      en: 'Best if the preacher speaks almost exclusively in English.'
    };

    const sensTip = sens <= 0.012
      ? 'High sensitivity — picks up quieter or distant voices cleanly.'
      : sens <= 0.024
        ? 'Balanced — good for normal room/preacher mic levels.'
        : 'Strict noise gate — ignores louder room/AC noise; speak closer to the mic.';

    let warning = '';
    if (engine === 'cpu' && model.includes('large-v3-turbo')) {
      warning = '⚠️ large-v3-turbo is too slow on CPU Only (~10+ sec). Switch Engine to GPU RTX CUDA, or pick small-q5_1 / base-q5_1 for CPU.';
    } else if (engine === 'cuda' && hw && !hw.HasNvidiaGpu) {
      warning = '⚠️ No NVIDIA GPU was detected on this laptop. Switch Compute Engine to CPU Only.';
    } else if (engine === 'cuda' && hw && hw.HasNvidiaGpu && !hw.CudaDriverReady) {
      warning = `⚠️ Your NVIDIA driver (${hw.DriverVersion}) is below 550. Update the driver to use RTX CUDA, or choose CPU Only.`;
    }

    panel.innerHTML = `
      <h3>Current Selection Guide</h3>
      ${warning ? `<div class="voice-guide-warn">${escapeHtml(warning)}</div>` : ''}
      <div class="voice-guide-item">
        <strong>${escapeHtml(engineInfo.title)}<span class="voice-guide-badge${engineInfo.dl ? ' download' : ''}">${escapeHtml(engineInfo.badge)}</span></strong>
        <span>${escapeHtml(engineInfo.desc)}</span>
      </div>
      <div class="voice-guide-item">
        <strong>${escapeHtml(mInfo.title)}<span class="voice-guide-badge${modInstalled ? '' : ' download'}">${modInstalled ? 'Installed' : 'Will download'}</span></strong>
        <span>${escapeHtml(mInfo.desc)}</span>
      </div>
      <div class="voice-guide-item">
        <strong>Language: ${escapeHtml($('voiceLangSelect').selectedOptions[0]?.textContent || lang)}</strong>
        <span>${escapeHtml(langMap[lang] || '')}</span>
      </div>
      <div class="voice-guide-item">
        <strong>Mic Sensitivity (${sens.toFixed(3)})</strong>
        <span>${escapeHtml(sensTip)}</span>
      </div>
    `;
  }

  async function openSetupDialog(firstTime = false) {
    try {
      await refreshStatus();
      const hw = hostInfo.hardware;
      if (firstTime && !cfg.tested && hw) {
        cfg.engine = hw.RecommendedEngine || 'cpu';
        cfg.model = hw.RecommendedModel || 'ggml-small-q5_1.bin';
      }
      const cleanNote = (hw?.RecommendationNote || '').replace(/\bNVIDIA\s+NVIDIA\b/gi, 'NVIDIA');
      $('voiceHwBox').innerHTML = hw
        ? `<strong>Laptop hardware:</strong> ${hw.CpuCores} threads · ${hw.RamGb} GB RAM${hw.HasNvidiaGpu ? ` · ${hw.GpuName} (driver ${hw.DriverVersion})` : ' · No NVIDIA GPU'}<br><span style="color:#5eead4;">${cleanNote}</span>`
        : 'Hardware info unavailable.';

      $('voiceEngineSelect').value = cfg.engine;
      $('voiceModelSelect').value = cfg.model;
      $('voiceLangSelect').value = cfg.language;
      $('voiceSensSlider').value = String(cfg.vadThreshold);
      $('voiceSensLabel').textContent = Number(cfg.vadThreshold).toFixed(3);
      if ($('voiceBetaIncludeTextChk')) $('voiceBetaIncludeTextChk').checked = cfg.betaIncludeText !== false;
      populateMicSelect($('voiceSettingsMicSelect'), hostInfo.mics, cfg.lastDeviceId);
      renderPackagePicker(true);
      updateSelectionGuide();
      updateBetaSummary();

      const vbox = $('voiceVerdictBox');
      if (cfg.lastVerdict && cfg.lastBenchMs) {
        vbox.hidden = false;
        vbox.className = 'voice-verdict ' + cfg.lastVerdict;
        vbox.textContent = `Last suitability test: ${cfg.lastBenchMs} ms (${cfg.engine === 'cuda' ? 'GPU CUDA' : 'CPU Only'} · ${cfg.model})`;
      } else {
        vbox.hidden = true;
      }
      $('voiceDownloadBox').hidden = true;
      S.open(setupDlg);
      if (!listening && $('voiceSettingsMicSelect').value) {
        rpc('voicePreviewMic', { deviceId: $('voiceSettingsMicSelect').value }).catch(() => {});
      }
    } catch (err) {
      S.status('Voice setup error: ' + err.message);
    }
  }

  async function openMicConfirmDialog() {
    try {
      await refreshStatus();
      populateMicSelect($('voiceConfirmMicSelect'), hostInfo.mics, cfg.lastDeviceId);
      S.open(micConfirmDlg);
      if ($('voiceConfirmMicSelect').value) {
        rpc('voicePreviewMic', { deviceId: $('voiceConfirmMicSelect').value }).catch(() => {});
      }
    } catch (err) {
      S.status('Could not load audio inputs: ' + err.message);
    }
  }

  setupDlg.addEventListener('close', () => { if (!listening) rpc('voiceStopPreview').catch(() => {}); });
  micConfirmDlg.addEventListener('close', () => { if (!listening) rpc('voiceStopPreview').catch(() => {}); });

  async function runSuitabilityTest() {
    const engine = $('voiceEngineSelect').value;
    const model = $('voiceModelSelect').value;
    const btn = $('voiceRunTestBtn');
    const vbox = $('voiceVerdictBox');
    btn.disabled = true;
    btn.textContent = 'Testing laptop…';
    vbox.hidden = false;
    vbox.className = 'voice-verdict moderate';
    vbox.textContent = 'Checking files and running 5-second laptop suitability test…';
    try {
      await ensureAssetsInstalled(engine, model);
      const res = await rpc('voiceBenchmark', { engine, model });
      if (!res.ok) throw new Error(res.error || 'Benchmark failed.');
      const b = res.data;
      cfg.tested = true;
      cfg.engine = engine;
      cfg.model = model;
      cfg.lastBenchMs = b.steadyMs;
      cfg.lastVerdict = b.verdict;
      if (b.verdict === 'great' && !cfg.mode) cfg.mode = 'instant';
      else if (b.verdict === 'moderate') cfg.mode = 'suggest';
      $('voiceModeSelect').value = cfg.mode;
      persistConfig();

      vbox.className = 'voice-verdict ' + b.verdict;
      vbox.textContent = b.summary + (b.cudaWarning ? ' ' + b.cudaWarning : '');
    } catch (err) {
      vbox.className = 'voice-verdict slow';
      vbox.textContent = 'Test failed: ' + err.message;
    } finally {
      btn.disabled = false;
      btn.textContent = 'Run Laptop Suitability Test';
    }
  }

  async function startVoice(deviceId) {
    if (!deviceId) {
      S.status('Select an active audio input source first.');
      return false;
    }
    $('voiceToggleBtn').disabled = true;
    $('voiceBarInfo').textContent = 'Starting voice engine…';
    try {
      await ensureAssetsInstalled(cfg.engine, cfg.model);
      const res = await rpc('voiceStart', {
        deviceId,
        engine: cfg.engine,
        model: cfg.model,
        language: cfg.language,
        vadThreshold: cfg.vadThreshold
      });
      if (!res.ok) throw new Error(res.error || 'Could not start voice detection.');
      listening = true;
      sessionMicConfirmed = true;
      activeDeviceId = res.deviceId || deviceId;
      activeDeviceName = res.deviceName || '';
      cfg.lastDeviceId = activeDeviceId;
      cfg.lastDeviceName = activeDeviceName;
      recentSlowCount = 0;
      recentDropTimes = [];
      $('voiceOverloadBanner').hidden = true;
      persistConfig();
      updateIndicators();
      S.status('Voice Bible Detection active on ' + activeDeviceName + '.');
      return true;
    } catch (err) {
      listening = false;
      updateIndicators();
      S.status('Voice start failed: ' + err.message);
      return false;
    } finally {
      $('voiceToggleBtn').disabled = false;
    }
  }

  async function stopVoice(quiet = false) {
    cancelPendingAutoShow();
    listening = false;
    $('voiceOverloadBanner').hidden = true;
    try { await rpc('voiceStop'); } catch { }
    updateIndicators();
    if (!quiet) S.status('Voice Bible Detection stopped.');
  }

  // --- 4. Captured Verses (ONLY validated verses; zero non-verse speech stored) ---
  function renderCapturedVerses() {
    const row = $('voiceCapturedRow');
    const chips = $('voiceCapturedChips');
    // Only show the extra chip bar in 1-Click Suggest mode so it never crowds PowerPoint/Sermon layout;
    // in Instant / Delay mode, captured verses go straight into the VERSE LIST panel automatically.
    row.hidden = cfg.mode !== 'suggest' || capturedVerses.length === 0;
    if (row.hidden) return;
    chips.replaceChildren();
    for (const item of capturedVerses) {
      const b = document.createElement('button');
      b.type = 'button';
      b.className = 'sermon-voice-chip';
      b.innerHTML = `<span>${escapeHtml(item.passage.reference)}</span><small>${escapeHtml(item.passage.translation)}</small>`;
      b.title = 'Click to show live (overrides Auto-Show)';
      b.onclick = () => {
        cancelPendingAutoShow();
        manualOverrideUntil = Date.now() + 3000;
        S.showReference(item.passage, item.passage.translation);
      };
      chips.appendChild(b);
    }
  }

  function recordToAutoVerseList(passage) {
    if (cfg.autoVerseList === false) return;
    try {
      const today = new Date().toISOString().slice(0, 10);
      const listName = 'Voice Captured · ' + today;
      const lists = S.db()?.lists || [];
      let row = (autoListId && lists.find(r => r.id === autoListId))
        || lists.find(r => r.value?.name === listName);
      if (!row) {
        autoListId = crypto.randomUUID();
        const fresh = {
          name: listName,
          sermonTitle: 'Auto-captured during sermon',
          preacher: '',
          serviceDate: today,
          notes: 'Automatically recorded by Voice Bible Detection.',
          items: [],
          created: new Date().toISOString(),
          modified: new Date().toISOString()
        };
        lists.unshift({ id: autoListId, value: fresh });
        row = lists[0];
      } else {
        autoListId = row.id;
      }

      const list = row.value;
      const canon = S.canonical(passage);
      const canonKey = JSON.stringify([canon.book, canon.chapter, canon.start, canon.endChapter, canon.end, passage.translation]);
      const alreadyExists = (list.items || []).some(it => {
        const c = S.canonical(it.reference || {});
        return JSON.stringify([c.book, c.chapter, c.start, c.endChapter, c.end, it.translation || it.fixedTranslation || '']) === canonKey;
      });
      if (!alreadyExists) {
        list.items = list.items || [];
        list.items.push({
          id: crypto.randomUUID(),
          reference: canon,
          referenceLabel: passage.reference,
          label: '',
          translation: passage.translation,
          fixedTranslation: passage.translation
        });
        list.modified = new Date().toISOString();
        S.save('verse_lists', autoListId, JSON.parse(JSON.stringify(list)));
        // Automatically open today's Voice Captured verse list in the VERSE LIST panel
        if (S.listId() !== autoListId) S.selectList(autoListId);
        else S.drawLists();
      }
    } catch { }
  }

  function addCapturedVerse(passage) {
    const key = `${passage.book}:${passage.chapter}:${passage.start}-${passage.endChapter || passage.chapter}:${passage.end}:${passage.translation}`;
    capturedVerses = capturedVerses.filter(x => x.key !== key);
    capturedVerses.unshift({ key, passage });
    if (capturedVerses.length > 40) capturedVerses.pop();
    renderCapturedVerses();
    recordToAutoVerseList(passage);
  }

  // --- Reading-Progress Early Auto-Advance (triggers by 2nd-to-last word) & Voice Navigation ---
  function normWords(text) {
    return String(text || '')
      .normalize('NFD').replace(/[\u0300-\u036f]/g, '')
      .toLowerCase()
      .replace(/[^a-z0-9\s]/g, ' ')
      .split(/\s+/)
      .filter(w => w.length >= 3);
  }

  function fuzzyWordMatch(a, b) {
    if (a === b) return true;
    const minLen = Math.min(a.length, b.length);
    if (minLen >= 4 && (a.startsWith(b.slice(0, 4)) || b.startsWith(a.slice(0, 4)))) return true;
    if (minLen >= 5 && (a.includes(b.slice(0, 4)) || b.includes(a.slice(0, 4)))) return true;
    return false;
  }

  function detectVoiceNavCommand(rawText) {
    const clean = String(rawText || '')
      .normalize('NFD').replace(/[\u0300-\u036f]/g, '')
      .toLowerCase()
      .replace(/[^a-z0-9\s]/g, ' ')
      .replace(/\s+/g, ' ')
      .trim();
    if (!clean) return null;
    const words = clean.split(' ');
    // Only trigger on short command utterances (<= 4 words) so normal preaching ("next week...", "go back to Egypt...") never false-triggers
    if (words.length > 4) return null;
    if (/^(?:please\s+|ok(?:ay)?\s+|sige\s+|go\s+)?(?:next(?:\s+(?:page|slide|verse|line|one|po))?|sun[ou]d(?:\s+(?:na|po|palihug|nga\s+bersikulo))?|susun[ou]d(?:\s+(?:na|po))?|padayon|tuloy|ituloy)$/.test(clean)) {
      return 'next';
    }
    if (/^(?:please\s+|ok(?:ay)?\s+|sige\s+)?(?:go\s+back|back(?:\s+(?:page|slide|verse|one|po))?|previous(?:\s+(?:page|slide|verse))?|balik(?:\s+(?:sa|ta|po|palihug))?|balika|ibalik|atras)$/.test(clean)) {
      return 'back';
    }
    return null;
  }

  async function executeVoiceNav(cmd) {
    const P = window.iowoScripture;
    if (!P || typeof P.state !== 'function') return false;
    const st = P.state();
    if (!st.live && !st.draft) return false;
    if (cmd === 'next') {
      if (st.nextPage) {
        if (P.movePage(1)) { lastAutoAdvanceAt = Date.now(); return true; }
      }
      if (typeof S.moveVerse === 'function') {
        await S.moveVerse(1);
        lastAutoAdvanceAt = Date.now();
        return true;
      }
      if (st.draft && st.draft.book && st.draft.chapter) {
        const nextV = (Number(st.draft.end || st.draft.start) || 1) + 1;
        try {
          const nextPassage = await S.resolveReference({ book: st.draft.book, chapter: st.draft.chapter, start: nextV, endChapter: st.draft.chapter, end: nextV }, st.draft.translation || S.translation());
          if (nextPassage) { S.showReference(nextPassage, nextPassage.translation); lastAutoAdvanceAt = Date.now(); return true; }
        } catch { }
      }
    } else if (cmd === 'back') {
      if (st.previousPage) {
        if (P.movePage(-1)) { lastAutoAdvanceAt = Date.now(); return true; }
      }
      if (typeof S.moveVerse === 'function') {
        await S.moveVerse(-1);
        lastAutoAdvanceAt = Date.now();
        return true;
      }
      if (st.draft && st.draft.book && st.draft.chapter) {
        const prevV = Math.max(1, (Number(st.draft.start) || 1) - 1);
        if (prevV < (Number(st.draft.start) || 1)) {
          try {
            const prevPassage = await S.resolveReference({ book: st.draft.book, chapter: st.draft.chapter, start: prevV, endChapter: st.draft.chapter, end: prevV }, st.draft.translation || S.translation());
            if (prevPassage) { S.showReference(prevPassage, prevPassage.translation); lastAutoAdvanceAt = Date.now(); return true; }
          } catch { }
        }
      }
    }
    return false;
  }

  function phoneticNorm(text) {
    return String(text || '')
      .normalize('NFD').replace(/[\u0300-\u036f]/g, '')
      .toLowerCase()
      .replace(/[^a-z0-9]/g, '')
      .replace(/ph/g, 'p').replace(/h/g, '')
      .replace(/[ou]/g, 'u').replace(/[ei]/g, 'i')
      .replace(/[cq]/g, 'k').replace(/f/g, 'p').replace(/v/g, 'b').replace(/z/g, 's')
      .replace(/(.)\1+/g, '$1');
  }

  function phraseOverlap(spokenRaw, targetRaw) {
    const a = phoneticNorm(spokenRaw), b = phoneticNorm(targetRaw);
    if (a.length < 5 || b.length < 5) return 0;
    if (b.includes(a) && a.length >= 6) return 0.9;
    if (a.includes(b) && b.length >= 6) return 0.9;
    const ta = new Set(), tb = new Set();
    for (let i = 0; i <= a.length - 3; i++) ta.add(a.slice(i, i + 3));
    for (let i = 0; i <= b.length - 3; i++) tb.add(b.slice(i, i + 3));
    if (!ta.size || !tb.size) return 0;
    let hits = 0;
    for (const g of ta) if (tb.has(g)) hits++;
    return (hits / Math.min(ta.size, tb.size)) * 0.7 + ((2 * hits) / (ta.size + tb.size)) * 0.3;
  }

  function shouldAdvanceReadingPage(spokenText, pageText, nextPageText) {
    const spoken = normWords(spokenText);
    if (spoken.length < 1 && phoneticNorm(spokenText).length < 5) return false;

    // 1. Early-advance zone: up to the 2nd-to-last content word (do NOT wait for the final word!)
    const pageWords = normWords(pageText);
    if (pageWords.length >= 2) {
      // Target the penultimate word(s): e.g. for 7 words [0..6], penultimate is index 5 (2nd-to-last) and 4 (3rd-to-last)
      const penultIdx = Math.max(0, pageWords.length - 2);
      const earlyStart = Math.max(0, Math.min(penultIdx - 2, Math.floor(pageWords.length * 0.45)));
      const earlyZone = pageWords.slice(earlyStart, pageWords.length); // includes 3rd-to-last, 2nd-to-last, and last

      // Direct hit on the 2nd-to-last word (or 3rd-to-last word when >= 4 chars) advances immediately!
      const penultWord = pageWords[penultIdx];
      const thirdLastWord = pageWords.length >= 3 ? pageWords[pageWords.length - 3] : null;
      const hitPenult = penultWord && penultWord.length >= 4 && spoken.some(sw => fuzzyWordMatch(sw, penultWord));
      const hitThirdLast = thirdLastWord && thirdLastWord.length >= 5 && spoken.some(sw => fuzzyWordMatch(sw, thirdLastWord));
      if (hitPenult || hitThirdLast) {
        // Confirm at least 1 other word from this page OR spoken phrase is short (1-3 words) so random words don't trigger
        const pageHits = pageWords.filter(pw => spoken.some(sw => fuzzyWordMatch(sw, pw))).length;
        if (pageHits >= 2 || (spoken.length <= 3 && hitPenult)) return true;
      }

      // Or any >= 2 matching words in the second half of the visible 2 lines
      let zoneHits = 0;
      const used = new Set();
      for (const zw of earlyZone) {
        if (spoken.some((sw, idx) => !used.has(idx) && fuzzyWordMatch(sw, zw) && (used.add(idx), true))) {
          zoneHits++;
        }
      }
      if (zoneHits >= 2) return true;

      // Phonetic trigram fallback for Cebuano/Tagalog merged or split words (e.g. "ka mo" vs "kamo", "lami ang" vs "lamiang")
      const tailText = pageText.slice(Math.floor(pageText.length * 0.42));
      if (phraseOverlap(spokenText, tailText) >= 0.48) return true;
    }

    // 2. Or check head (first 8 words) of the next page (speaker already started reading page 2)
    const nextWords = normWords(nextPageText).slice(0, 8);
    if (nextWords.length >= 2) {
      let nextHits = 0;
      const used = new Set();
      for (const nw of nextWords) {
        if (spoken.some((sw, idx) => !used.has(idx) && fuzzyWordMatch(sw, nw) && (used.add(idx), true))) {
          nextHits++;
        }
      }
      if (nextHits >= 2) return true;
      const nextHead = String(nextPageText || '').slice(0, 80);
      if (phraseOverlap(spokenText, nextHead) >= 0.50) return true;
    }
    return false;
  }

  function tryAutoAdvancePage(spokenText) {
    if (cfg.autoAdvance === false || cfg.mode === 'suggest') return false;
    if (Date.now() < manualOverrideUntil || Date.now() - lastAutoAdvanceAt < 700) return false;
    const P = window.iowoScripture;
    if (!P || typeof P.state !== 'function') return false;
    const st = P.state();
    if (!st.live || !st.nextPage || !st.draft || typeof st.draft.text !== 'string') return false;

    const currentSlice = st.draft.text.slice(st.cursor, st.end);
    const nextSlice = st.draft.text.slice(st.end, st.end + 160);
    if (shouldAdvanceReadingPage(spokenText, currentSlice, nextSlice)) {
      if (P.movePage(1)) {
        lastAutoAdvanceAt = Date.now();
        return true;
      }
    }
    return false;
  }

  function cancelPendingAutoShow() {
    if (pendingTimer) {
      clearTimeout(pendingTimer);
      pendingTimer = null;
    }
    $('voicePendingBanner').hidden = true;
  }

  function escapeHtml(s) {
    return String(s || '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  }

  // --- 5. Ephemeral Utterance Processing & Overload Monitor ---
  async function handleUtterance(msg) {
    if (!listening) return;

    betaStats.chunks++;
    betaStats.totalMs += (msg.elapsedMs || 0);

    // Overload check: 3+ consecutive slow chunks (> 4.5s)
    if (msg.elapsedMs > 4500) {
      recentSlowCount++;
      if (recentSlowCount >= 3) showOverloadWarning(`Voice processing is slow (${msg.elapsedMs} ms). Consider stopping Voice Detection or switching to a lighter model to protect live video.`);
    } else {
      recentSlowCount = 0;
    }

    const spokenTrans = Parser.detectTranslation(msg.text);
    const activeTrans = spokenTrans || S.translation();

    if (parserState.expecting && Date.now() - lastExpectingAt > 12000) {
      parserState.expecting = null;
    }

    const prevSnap = { ...parserState };
    const { references: parsed, state: nextState } = Parser.parseStateful(msg.text, parserState);

    // Standalone translation switch ("in Tagalog", "sa Bisaya", "in English")
    if (!parsed.length && spokenTrans && Date.now() >= manualOverrideUntil) {
      if (cfg.mode !== 'suggest') {
        S.setTranslation(spokenTrans);
      }
      recordBeta('chunk', { audioSec: msg.audioSec, elapsedMs: msg.elapsedMs, text: msg.text, matched: [], action: 'Switch translation -> ' + spokenTrans });
      return;
    }
    if (!parsed.length) {
      parserState = nextState;
      if (parserState.expecting) lastExpectingAt = Date.now();
      // Check short spoken navigation commands ("next", "back", "sunod", "balik", etc.)
      const navCmd = detectVoiceNavCommand(msg.text);
      if (navCmd) {
        if (Date.now() < manualOverrideUntil) {
          recordBeta('chunk', { audioSec: msg.audioSec, elapsedMs: msg.elapsedMs, text: msg.text, matched: [], action: `Nav(${navCmd}) skipped: manual override` });
          return;
        }
        const stDbg = window.iowoScripture?.state?.();
        const ok = await executeVoiceNav(navCmd);
        if (ok) betaStats.navs++;
        recordBeta('chunk', { audioSec: msg.audioSec, elapsedMs: msg.elapsedMs, text: msg.text, matched: [], action: ok ? ('Nav: ' + navCmd) : `Nav(${navCmd}) failed (live=${!!stDbg?.live}, draft=${!!stDbg?.draft}, nextPage=${!!stDbg?.nextPage})` });
        return;
      }
      // While a multi-page (e.g. 2-line lower) verse is live, auto-advance early (~2nd-to-last word)
      const advOk = tryAutoAdvancePage(msg.text);
      if (advOk) betaStats.advanced++;
      recordBeta('chunk', { audioSec: msg.audioSec, elapsedMs: msg.elapsedMs, text: msg.text, matched: [], action: advOk ? 'Auto-advance page' : '' });
      return;
    }

    let anyValid = false;
    const matchedLabels = [];
    const rejectedLabels = [];
    for (const candidate of parsed) {
      const tries = [
        {
          book: candidate.book,
          chapter: candidate.chapter,
          start: candidate.start,
          endChapter: candidate.endChapter || candidate.chapter,
          end: candidate.chapterOnly ? Math.min(candidate.start + 2, 3) : candidate.end
        },
        ...(candidate.alternatives || []).map(a => ({ book: candidate.book, ...a }))
      ];
      let passage = null;
      let lastErr = '';
      for (const t of tries) {
        try {
          passage = await S.resolveReference(t, activeTrans);
          break;
        } catch (err) { lastErr = err.message; }
      }
      if (!passage && candidate.chapterOnly) {
        try {
          passage = await S.resolveReference({ book: candidate.book, chapter: candidate.chapter, start: 1, endChapter: candidate.chapter, end: 1 }, activeTrans);
        } catch (err) { lastErr = err.message; }
      }
      if (!passage) {
        rejectedLabels.push(`${candidate.reference} (${lastErr || 'invalid'})`);
        continue;
      }

      anyValid = true;
      betaStats.matched++;
      matchedLabels.push(`${passage.reference} [${passage.translation}]`);
      addCapturedVerse(passage);

      if (Date.now() < manualOverrideUntil) continue;
      if (cfg.mode === 'instant') {
        cancelPendingAutoShow();
        if (typeof S.display === 'function') S.display(passage);
        else S.showReference(passage, passage.translation);
      } else if (cfg.mode === 'delay') {
        cancelPendingAutoShow();
        $('voicePendingText').textContent = `Auto-showing ${passage.reference} (${passage.translation}) in 1.5s…`;
        $('voicePendingBanner').hidden = false;
        const pCopy = passage;
        pendingTimer = setTimeout(() => {
          $('voicePendingBanner').hidden = true;
          pendingTimer = null;
          if (listening && Date.now() >= manualOverrideUntil) {
            if (typeof S.display === 'function') S.display(pCopy);
            else S.showReference(pCopy, pCopy.translation);
          }
        }, 1500);
      }
    }

    recordBeta('chunk', { audioSec: msg.audioSec, elapsedMs: msg.elapsedMs, text: msg.text, matched: matchedLabels, rejected: rejectedLabels });

    if (anyValid) {
      parserState = nextState;
      if (parserState.expecting) lastExpectingAt = Date.now();
    } else {
      parserState = { ...prevSnap, expecting: null };
    }
  }

  function showOverloadWarning(text) {
    $('voiceOverloadText').textContent = text;
    $('voiceOverloadBanner').hidden = false;
  }

  // --- 6. Event Wiring & Host Message Listener ---
  $('voiceToggleBtn').onclick = async () => {
    if (listening) {
      await stopVoice();
      return;
    }
    loadSavedConfig();
    try {
      await refreshStatus();
    } catch { }
    if (!cfg.tested || !isSelectedAssetInstalled(cfg.engine, cfg.model)) {
      await openSetupDialog(true);
    } else if (!sessionMicConfirmed) {
      await openMicConfirmDialog();
    } else {
      await startVoice(cfg.lastDeviceId || (hostInfo?.mics?.[0]?.Id || ''));
    }
  };

  $('voiceModeSelect').onchange = () => {
    cfg.mode = $('voiceModeSelect').value;
    if (cfg.mode !== 'delay') cancelPendingAutoShow();
    persistConfig();
  };
  $('voiceAutoAdvanceChk').onchange = () => {
    cfg.autoAdvance = $('voiceAutoAdvanceChk').checked;
    persistConfig();
  };

  $('voiceSettingsBtn').onclick = () => openSetupDialog(false);
  $('voiceEngineSelect').onchange = () => {
    const isCuda = $('voiceEngineSelect').value === 'cuda';
    $('voiceModelSelect').value = isCuda ? 'ggml-large-v3-turbo-q5_0.bin' : 'ggml-small-q5_1.bin';
    updateSelectionGuide();
  };
  $('voiceModelSelect').onchange = updateSelectionGuide;
  $('voiceLangSelect').onchange = updateSelectionGuide;
  $('voiceSensSlider').oninput = () => {
    const v = parseFloat($('voiceSensSlider').value);
    $('voiceSensLabel').textContent = v.toFixed(3);
    cfg.vadThreshold = v;
    updateSelectionGuide();
    if (listening) rpc('voiceSetVad', { vadThreshold: v }).catch(() => {});
  };
  $('voiceSettingsMicSelect').onchange = () => {
    if (!listening && $('voiceSettingsMicSelect').value) {
      rpc('voicePreviewMic', { deviceId: $('voiceSettingsMicSelect').value }).catch(() => {});
    }
  };
  $('voiceConfirmMicSelect').onchange = () => {
    if (!listening && $('voiceConfirmMicSelect').value) {
      rpc('voicePreviewMic', { deviceId: $('voiceConfirmMicSelect').value }).catch(() => {});
    }
  };
  $('voiceRefreshMicsBtn').onclick = async () => {
    const r = await rpc('voiceMics');
    if (r.ok) populateMicSelect($('voiceSettingsMicSelect'), r.mics, $('voiceSettingsMicSelect').value || cfg.lastDeviceId);
  };
  $('voicePkgRecBtn').onclick = () => renderPackagePicker(true);
  $('voicePkgAllBtn').onclick = () => {
    $('voicePkgList').querySelectorAll('input[type="checkbox"]:not(:disabled)').forEach(c => { c.checked = true; });
  };
  $('voicePkgDownloadBtn').onclick = async () => {
    const files = [...$('voicePkgList').querySelectorAll('input[type="checkbox"]:checked:not(:disabled)')].map(c => c.dataset.pkgFile);
    if (!files.length) {
      S.status('Select at least one uninstalled package to download.');
      return;
    }
    const btn = $('voicePkgDownloadBtn');
    btn.disabled = true;
    btn.textContent = 'Downloading…';
    $('voiceDownloadBox').hidden = false;
    $('voiceDownloadFill').style.width = '2%';
    $('voiceDownloadText').textContent = `Downloading ${files.length} selected package(s)…`;
    try {
      const res = await rpc('voiceDownloadPackages', { files });
      if (!res.ok) throw new Error(res.error || 'Download failed.');
      hostInfo = res.data;
      $('voiceDownloadBox').hidden = true;
      renderPackagePicker(false);
      updateSelectionGuide();
      S.status('Selected voice packages downloaded and installed.');
    } catch (err) {
      $('voiceDownloadText').textContent = 'Download error: ' + err.message;
      btn.disabled = false;
      btn.textContent = 'Download Selected';
    }
  };
  $('voiceConfirmRefreshBtn').onclick = async () => {
    const r = await rpc('voiceMics');
    if (r.ok) populateMicSelect($('voiceConfirmMicSelect'), r.mics, $('voiceConfirmMicSelect').value || cfg.lastDeviceId);
  };
  $('voiceRunTestBtn').onclick = runSuitabilityTest;
  $('voiceSaveOnlyBtn').onclick = () => {
    cfg.engine = $('voiceEngineSelect').value;
    cfg.model = $('voiceModelSelect').value;
    cfg.language = $('voiceLangSelect').value;
    cfg.vadThreshold = parseFloat($('voiceSensSlider').value);
    cfg.lastDeviceId = $('voiceSettingsMicSelect').value;
    cfg.lastDeviceName = $('voiceSettingsMicSelect').selectedOptions[0]?.textContent?.replace(/^★\s*/, '') || '';
    persistConfig();
    setupDlg.close();
    updateIndicators();
    S.status('Voice Bible Detection settings saved.');
  };
  $('voiceSaveStartBtn').onclick = async () => {
    cfg.engine = $('voiceEngineSelect').value;
    cfg.model = $('voiceModelSelect').value;
    cfg.language = $('voiceLangSelect').value;
    cfg.vadThreshold = parseFloat($('voiceSensSlider').value);
    cfg.tested = true;
    const chosenId = $('voiceSettingsMicSelect').value;
    persistConfig();
    setupDlg.close();
    await startVoice(chosenId);
  };
  $('voiceConfirmSettingsBtn').onclick = () => {
    micConfirmDlg.close();
    openSetupDialog(false);
  };
  $('voiceConfirmStartBtn').onclick = async () => {
    const chosenId = $('voiceConfirmMicSelect').value;
    micConfirmDlg.close();
    await startVoice(chosenId);
  };
  $('voiceLostStopBtn').onclick = () => {
    lostDlg.close();
    stopVoice();
  };
  $('voiceLostResumeBtn').onclick = async () => {
    const chosenId = $('voiceLostMicSelect').value;
    lostDlg.close();
    await startVoice(chosenId);
  };
  $('voiceCancelPendingBtn').onclick = cancelPendingAutoShow;
  $('voiceStopOverloadBtn').onclick = () => stopVoice();
  $('voiceLighterBtn').onclick = async () => {
    $('voiceOverloadBanner').hidden = true;
    cfg.model = cfg.model.includes('large-v3-turbo') ? 'ggml-small-q5_1.bin' : 'ggml-base-q5_1.bin';
    persistConfig();
    await startVoice(activeDeviceId || cfg.lastDeviceId);
  };
  $('voiceClearCapturedBtn').onclick = () => {
    capturedVerses = [];
    renderCapturedVerses();
  };
  $('voiceSaveAllBtn').onclick = () => {
    if (capturedVerses.length) S.addPassageToList(capturedVerses[0].passage);
  };
  $('voiceBetaIncludeTextChk').onchange = () => {
    cfg.betaIncludeText = $('voiceBetaIncludeTextChk').checked;
    persistConfig();
  };
  $('voiceCopyBetaBtn').onclick = async () => {
    const report = buildBetaReport();
    try {
      await navigator.clipboard.writeText(report);
    } catch {
      const ta = document.createElement('textarea');
      ta.value = report;
      document.body.appendChild(ta);
      ta.select();
      document.execCommand('copy');
      ta.remove();
    }
    $('voiceCopyBetaBtn').textContent = 'Copied!';
    setTimeout(() => { $('voiceCopyBetaBtn').textContent = 'Copy Report'; }, 1500);
  };
  $('voiceSaveBetaBtn').onclick = () => {
    const report = buildBetaReport();
    const blob = new Blob([report], { type: 'text/plain;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `iowo-voice-beta-${new Date().toISOString().slice(0, 10)}.txt`;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 2000);
  };
  $('voiceClearBetaBtn').onclick = () => {
    betaLog = [];
    betaStats = { chunks: 0, matched: 0, advanced: 0, navs: 0, dropped: 0, errors: 0, totalMs: 0 };
    updateBetaSummary();
  };

  // User override hooks: manual clicks in Bible / Verse List / Page / Clear always win immediately
  for (const id of ['sermonBiblePanel', 'verseListItems', 'sermonPreviousVerse', 'sermonNextVerse', 'sermonPreviousPage', 'sermonNextPage', 'sermonClearScripture']) {
    $(id)?.addEventListener('click', e => {
      if (!e.isTrusted) return;
      cancelPendingAutoShow();
      manualOverrideUntil = Date.now() + 4000;
    }, true);
  }

  // Keep Voice Bible Detection running when switching to Media, Live, or Song tabs.
  // It only stops when the user clicks Voice Bible: ON or starts Song Voice Lyrics.

  // Step 1: Move Transition (Crossfade, ms) + Enable test sources to top-left of PROGRAM OUTPUT bar
  // Step 2: Move all status notes, messages & warnings (#studioFooterStatus) to top <header> beside IOWO MEDIA STUDIO
  function dockTransitionTopLeft() {
    const header = document.querySelector('body.studio > header');
    const anchor = header?.querySelector('.workspace-tabs, nav, .header-actions');
    const footerStatus = $('studioFooterStatus');
    if (header && footerStatus && footerStatus.parentElement !== header) {
      footerStatus.classList.add('header-docked-status');
      if (anchor) header.insertBefore(footerStatus, anchor);
      else header.appendChild(footerStatus);
    }

    const programTools = document.querySelector('.program-heading .program-tools');
    if (!programTools) return;
    let transDock = $('topTransitionDock');
    if (!transDock) {
      transDock = document.createElement('div');
      transDock.id = 'topTransitionDock';
      transDock.className = 'top-transition-dock';
      // Replace/prepend right at the left edge where "PROGRAM OUTPUT · 1280 × 720" was
      const titleSpan = programTools.querySelector('span[title*="Program output"]');
      if (titleSpan) titleSpan.hidden = true;
      programTools.prepend(transDock);
    }
    for (const el of [$('quickTransitions'), $('demoButton')]) {
      if (el && el.parentElement !== transDock) transDock.appendChild(el);
    }
  }
  setTimeout(dockTransitionTopLeft, 0);
  window.addEventListener('load', dockTransitionTopLeft);

  // Host messages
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
      const pct = Math.min(100, Math.round((m.rms / 0.10) * 100)) + '%';
      if (listening) {
        $('voiceBarMeterFill').style.width = pct;
        $('voiceDot').className = 'sermon-voice-dot ' + (m.speaking ? 'speaking' : 'live');
      }
      if (setupDlg.open) $('voiceSetupMeterFill').style.width = pct;
      if (micConfirmDlg.open) $('voiceConfirmMeterFill').style.width = pct;
    } else if (m.type === 'voiceDownloadProgress') {
      $('voiceDownloadBox').hidden = false;
      $('voiceDownloadText').textContent = m.message || 'Downloading…';
      $('voiceDownloadFill').style.width = Math.max(2, m.percent || 0) + '%';
    } else if (m.type === 'voiceUtterance') {
      if (m.scope !== 'song') handleUtterance(m);
    } else if (m.type === 'voiceDropped') {
      betaStats.dropped++;
      recordBeta('dropped', { message: `Dropped ${m.droppedSec}s chunk` });
      const now = Date.now();
      recentDropTimes.push(now);
      recentDropTimes = recentDropTimes.filter(t => now - t < 30000);
      if (recentDropTimes.length >= 3) {
        showOverloadWarning('Your laptop dropped several voice chunks while busy. Consider switching to a lighter model or stopping Voice Detection.');
      }
    } else if (m.type === 'voiceDeviceLost') {
      betaStats.errors++;
      recordBeta('device_lost', { message: `${m.deviceName}: ${m.reason}` });
      listening = false;
      cancelPendingAutoShow();
      updateIndicators();
      $('voiceLostMessage').textContent = `Audio input "${m.deviceName || 'Microphone'}" became unavailable (${m.reason || 'disconnected'}). Choose another audio input or stop Voice Detection.`;
      populateMicSelect($('voiceLostMicSelect'), m.mics || [], '');
      S.open(lostDlg);
    } else if (m.type === 'voiceError') {
      betaStats.errors++;
      recordBeta('error', { message: m.message });
      S.status('Voice: ' + m.message);
    }
  });

  window.addEventListener('sermonlibrarychange', () => {
    loadSavedConfig();
    updateIndicators();
  });

  // Ensure mixer badge initializes when Live mode renders
  setTimeout(() => { loadSavedConfig(); updateIndicators(); }, 400);

  window.iowoVoice = {
    state: () => ({ listening, cfg: { ...cfg }, activeDeviceName, capturedCount: capturedVerses.length }),
    openSettings: () => openSetupDialog(false),
    stop: () => stopVoice(true),
    testUtterance: text => handleUtterance({ text, elapsedMs: 400, audioSec: 2.0 }),
    testShouldAdvance: shouldAdvanceReadingPage,
    testNavCommand: detectVoiceNavCommand
  };
})();
