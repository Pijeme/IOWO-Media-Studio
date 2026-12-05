# Song Mode delivery and verification

Verified on this Windows laptop on 2026-12-03. This is one integrated Song Mode
build; the feature list is not a sequence of deferred implementation stages.

## Delivered workflows

- Offline song library, search, language/artist filters and automatic pasted
  sections; required title, optional artist; edit/delete with confirmation.
- Reorderable song sections and setlists, repeated song entries, immediate lyric
  navigation, keyboard shortcuts and automatic continuation to the next song.
- Saved lyric presets with fonts, size, colors, weight, italic, alignment,
  spacing, outline, shadow, opacity, line count and optional drag positioning.
- Shared lyric progression with independently styled Facebook and LED outputs.
- Reusable multi-camera, PIP, split and custom scenes; layer bounds, crop,
  stacking, visibility and locks; background Take Live with cut/crossfade.
- Camera/scene numpad banks, retained camera zoom/lock/return behavior and
  on-air tally, including camera layers in scenes.
- Indexed local image/video folders, thumbnails, private persistent media,
  muted loops and pausing of unused videos.
- Pastor/AO accounts, protected tokens, private account databases, migration of
  existing IDs/data, offline operation and account switching.
- Verified online lyric download, archived replacement edits, versioned setlist
  sync, durable retries, tombstones and explicit conflict review.
- Private song submission/review status, with immutable retry requests.
- Three local browser remotes with QR pairing, laptop approval, remembered roles,
  revocation, server permissions and lightweight live previews.
- Expanded settings, startup workspace restoration, setup guide, performance
  profiles, host CPU/RAM and camera dropped frames, optional battery telemetry.
- Presentation Only stops broadcasting and actual phone camera tracks; Full
  Studio can resume the same approved phones.
- Existing splash/progress and Windows 11 virtual camera remain intact.

## Automated verification

All checks below passed in the working Windows environment:

| Check | Evidence |
| --- | --- |
| SQLite/import/metadata | 26 checks, including all 1,384 private source records and each language pack |
| Protocol and frame IPC | 28 checks covering LAN filtering, persistent phone identities, framing, fragmented WebSockets and frame integrity |
| Cloud catalog | 7 checks for changed revisions, complete batches, stable catalog and invalid data rejection |
| Cloud lyric application | 7 checks for atomic changes, replacement archives, account revisions and retained setlists |
| Church account | 7 checks for protected storage, status and offline deactivation behavior |
| Account setlist storage | 11 checks for scoping, durable queue, conflicts, concurrent edits, tombstones, presets and consistent backups |
| Native app integration | Editor, repeated-song progression, deletion, both output buffers, images/loops, saved styles/scenes/media, reload persistence and Presentation Only |
| Account/API integration | Fake API round trips, version conflicts, lost acknowledgement retries, stable migration and switching between physically separate databases |
| Remote protocol | 15 local TLS checks for all three approvals/roles, forbidden commands, reconnect identity, large frames and revocation |
| Remote browsers | Actual browser approval/reconnect, live JPEG preview, Facebook and LED Take Live isolation, song selection, Next and matching current lyrics |
| Layout/input regressions | 984×600, 1024×640, 1280×720 and 1600×900 with 0/1/2/4/9 assigned sources; original zoom/return, crossfade, pairing and keyboard behavior |
| Two-phone simulation | Two independent local WebRTC senders, portrait/landscape frame changes, phone zoom/fallback, capture settings, dim mode, server restart and shared-link reconnect |
| Presentation Only simulation | Phone media tracks actually stop; the same paired phones resume after returning to Full Studio |
| Production startup | Splash on the real Windows message loop, WebView UI thread startup and 60 published frames |

The two-phone synthetic test reported approximately 24 FPS on this laptop. This
is a local synthetic measurement, not a guarantee for nine physical phones or
Facebook upload performance. Screenshot artifacts are written to
`build/song-mode-workspace.png` and `build/song-mode-scenes.png` using original
test lyrics and generated test imagery.

Run the tests after `scripts/Build.ps1 -SkipNative`:

```powershell
.\build\SongLibraryTests.exe
.\build\CloudCatalogTests.exe
.\build\CloudSyncTests.exe
.\build\ChurchAccountTests.exe
.\build\SuiteStorageTests.exe
.\build\ProtocolTests.exe
.\build\SongStudioIntegration.exe
.\build\BrowserTests.exe
powershell -ExecutionPolicy Bypass -File scripts\Test-Loopback.ps1 -Remotes
powershell -ExecutionPolicy Bypass -File scripts\Test-Loopback.ps1 -RemoteBrowser
powershell -ExecutionPolicy Bypass -File scripts\Test-Loopback.ps1 -Two
powershell -ExecutionPolicy Bypass -File tests\Test-SplashLaunch.ps1
```

Loopback tests require this user's existing local CA setup. They create and
remove a test leaf certificate and use isolated phone/remote identities. They
do not activate real church accounts or write test setlists into the online
church account. The full importer fixture remains private and is optional.

## Practical boundaries

The subsequent global Scenes/Backgrounds and interactive Preview upgrade is
documented in [SCENES_AND_BACKGROUNDS.md](SCENES_AND_BACKGROUNDS.md), including its
native folder-button tests, temporary-edit/save/reset checks and camera peer reuse.

The implementation is ready for operator acceptance testing. A real Facebook
broadcast, physical LED wall and iPhone/Safari/Oppo interoperability must still be
checked with those actual devices. The automation uses Windows WebView2 and local
simulated cameras; it does not claim physical device or live service validation.

The working virtual camera remains the existing Windows 11 backend. Windows 10
DirectShow broadcasting is not implemented or hardware-tested. Windows 10
presentation compatibility likewise requires a Windows 10 machine. GPU utilization
is unavailable in the built-in monitor; Windows Task Manager can inspect the
separate browser/GPU processes. Video codec support depends on WebView2.

Sermon Mode, audio mixing, automated installer updates, alternate Facebook
orientations and complete service preparation remain the explicitly reserved
future products from the plan. They are not pending Song Mode implementations.
