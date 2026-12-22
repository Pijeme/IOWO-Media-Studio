# Media 0.2.12 validation

Passed on the maintainer Windows/WebView2 environment:

- Desktop compilation (`Build.ps1 -SkipNative -Staged`). Native camera components are unchanged.
- `SongStudioIntegration.exe --live-context`: existing music/import/arrangement workflow; continuous video behind cameras and images; returning without restarting; pause/seek/mute/stop; visible filtered numpad order and native shortcut dispatch; both outputs sharing a video timeline; replacement video stopping the earlier clip.
- All twelve original WAV samples decode and play offline; overlapping pads mix alongside music; Stop all preserves music; right-click volume/loop/delete/restore; native custom-file import and private copy; assignments/settings survive WebView2 reload.
- Playback controls and the complete pad grid fit 984×600, 1280×720 and 1536×864.
- Live toolbar controls, independent output targeting, mixed scenes, images, music, Scripture, slides, lyrics and announcements; selected background image import, refresh and reload.
- `SongStudioIntegration.exe --phone-network`: current connection/pairing workflow using isolated fixtures without network changes.
- `SongStudioIntegration.exe --camera-orientation`: portrait modes, shared-camera rendering and Torn Paper layout.
- `AudioEngineTests.exe`, `AudioDspTests.exe`, `MediaCatalogTests.exe`, `MediaImportTests.exe` (four local musical fixtures, fresh destination and optional FFmpeg), and `AppUpdateTests.exe`.
- Application update package/installer checks: runtime detection, all payload hashes, preservation of state and Bibles, malformed-package rejection, and setup EXE self-test.

The older `BrowserTests.exe` aggregate is not a passing release check. Its existing
assertions assume a permanently visible capture toolbar, count all footer buttons
as camera keys and expect obsolete LAN/QR dialogs. A diagnostic run also exposed
dependent timing/pixel comparisons after an early test failure. The three legacy
test files were left unchanged. The current toolbar, pairing, scene and media
behaviors are covered by the passing integration runs listed above.

Physical speaker/virtual cable/Facebook listening and subjective cue quality need
an operator listening check at the intended performance volume. The tests do not
open physical capture streams or claim a live broadcast was performed.
