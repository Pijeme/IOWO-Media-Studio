# IOWO Media Studio architecture

The camera transport, phone pairing, Media Foundation virtual camera and shared
frame mailbox remain the original live path. Song/Live workspace navigation does
not recreate camera decoders or outputs.

PowerPoint navigation uses the documented
[GotoSlide reset behavior](https://learn.microsoft.com/en-us/office/vba/api/powerpoint.slideshowview.gotoslide)
for the first build and [GotoClick](https://learn.microsoft.com/en-us/office/vba/api/powerpoint.slideshowview.gotoclick)
for subsequent build positions. Native playback owns manual slide advancement;
rendered-video playback retains the separate recorded-timing behavior.

## Presentation and outputs

`web/song.js` owns song selection and the shared section/line cursor. Lyrics go
live immediately. `web/suite.js` draws independently styled windows at that same
cursor for Facebook and LED; the smaller selected line count determines progress
steps when outputs are separate. Clearing lyrics does not change backgrounds.
Presentation selection, lyric formatting and visual composition are distinct
services. Existing upper/lower/full layouts remain available alongside saved
custom formatting and optional drag positioning.

`studio.js` renders Facebook at 1280 × 720 and publishes the existing RGBA frame
mailbox. HDMI/LED uses a separate bounded 3840 × 2160 RGBA buffer in both modes.
Its canvas fits a 16:9 image inside the selected display's configured physical
dimensions, up to 4K. Automatic TV quality caps moving sources at 1920 × 1080;
stills retain native resolution. Native quality keeps full resolution for all
content. The saved `ledQuality` setting does not change Windows display modes.
Same Output rerenders the Facebook composition from original sources;
Separate uses the LED composition. The TV is never fed
an enlarged 720p program as its normal render path. Targets are approximately
30 FPS through 1080p and 15 FPS above it, also bounded by the selected performance
profile. Facebook and LED have independent bounded frame/ack transactions.
`led-transport.js` transfers one GPU snapshot to `led-readback-worker.js`, which
performs full-resolution pixel readback off the studio renderer thread. Generation
IDs reject stale work after stopping/restarting. There is no queued frame backlog.
`LedOutputWindow` owns an STA thread and `AcceleratedLedForm` owns its own WebView2
environment, readonly shared buffer and GPU-backed canvas (`led-output.html/js`).
Native copying happens on the TV thread; it acknowledges the source buffer only
after snapshotting it. The viewer uploads RGBA without color conversion, then
acknowledges its own buffer after an animation frame. Slow/busy presentation drops
frames, independently of Facebook. Browser/controller members stay on their owning
UI thread. GPU scaling replaces the expensive GDI bitmap scaling path. The old
bitmap form remains as a conversion/fidelity test fixture, outside production LED
presentation. Display removal, Escape and configuration changes are handled.
The executable opts into per-monitor DPI awareness through its manifest to avoid
Windows bitmap enlargement ([Microsoft manifest guidance](https://learn.microsoft.com/en-gb/windows/win32/hidpi/setting-the-default-dpi-awareness-for-a-process)).
Camera/scene changes retain lyrics. Crossfades affect backgrounds before text composition.

## Scenes and media

`scene-model.js` owns schema-versioned composition normalization, portable export,
nine layout presets, snapshot undo/redo, rotation-aware resizing and snapping.
Layers have normalized bounds, stable camera IDs with legacy slot fallback,
content-hashed media references, crop, fit/fill, zoom, rotation, opacity, borders,
visibility, locking and optional background roles. Static text is separate from
the shared dynamic lyric renderer. The provider-registration hook now supports
dynamic Scripture and captured native PowerPoint frames. Unsupported types are
rejected at import until their schema/provider is implemented.

Source-neutral presets create named empty panels. `source-picker.js` shares one
thumbnail chooser between editor additions, editor panel replacements and Preview.
Camera thumbnails reuse the existing decoded feeds. Source replacement preserves
the layer ID and framing. Preset changes retain assigned sources where panel slots
remain; old saved camera compositions continue to load.

`layer-controls.js` provides the selected editor layer's floating Move/resize,
Crop, rotation and reset controls. It shares the existing editor object/history
and never writes Program. Crop handles use rotation-aware source crop fractions;
normal handles still resize the layer. Property changes and toolbar controls
synchronize through editor-change notifications. Reset framing restores normal
framing; Reset layer uses a per-session/per-save layer baseline, including for
newly added layers. Both changes remain in Undo/Redo history. Resolution reporting
uses decoded source dimensions and actual fit/fill scale; originals stay intact.

`lyrics-controls.js` shares output targets, position presets, percentages and area
selectors between Lyrics / Live and the existing settings dialog. Per-output
formatting remains in `style-facebook` / `style-led`; scene `lyricsAreas` references
stable layer IDs or `whole`. Editor/Preview area edits do not mutate committed
output scenes. Duplicate scenes remap destination IDs. The dynamic renderer clips
lyrics to the target panel and falls back to the whole output when it disappears.
The common song cursor stays independent. Settings render the prepared/current
composition beneath real lyrics, with sample text confined to an empty preview.

`visual-studio.js` owns the unified Cameras/Scenes/Backgrounds panel, quick Preview
editing and full layer editor. Preview drafts, editor history, saved definitions
and each output's committed scene are separate copies. Updating SQLite never
publishes. Take Live freezes media references and targets Facebook, LED or Both;
saved definitions retain a small private JPEG thumbnail reference as well as
live-rendered thumbnails in the resource panel.
Same Output rerenders the Facebook composition at the TV's resolution. Saved-scene
reset retains its baseline even when the temporary draft passes through the full editor.
`live-controls.js` routes numpad keys using the active resource tab. Scene shortcuts
and the first nine ordered favorite backgrounds publish immediately; thumbnail
clicks retain Preview/Take Live behavior. Per-output generation counters cancel
superseded preparations. New media decodes muted before publication; an existing
compatible Program decoder is reused. Failed loading preserves Program, repeated
active choices preserve playback, and transitions snapshot the current blend.
The shared quick-transition controls select cut, crossfade or fade through black.
Standby respects the selected output target and can render a saved design with
custom text; its editing draft stays independent of Program until Save.
The operator can independently monitor LED without opening the physical LED window.
Visual transitions run before dynamic lyrics: cut, crossfade or fade through black.

Camera layers reuse existing decoded video elements and per-camera orientation
surfaces; no new WebRTC peers are created for a layout. Video timelines are cached
by purpose/layer/asset so editor transport controls cannot pause Program. Read-only
Preview, thumbnails and lyric-settings draws reuse compatible active Program video
decoders without modifying their playback. Editor timelines remain independent.
Separate preview decoders are muted; Program local audio requires explicit unmuting.
Unused videos pause and stale video elements are released.
Motion canvases use low-cost smoothing and GPU-preferred contexts; static images
retain high-quality smoothing. Editor controls cache geometry/property signatures
to avoid repeated layout work. Native-resolution source detail is preserved.

`MediaCatalog` scans PNG/JPEG/WebP and MP4/WebM recursively on a worker thread,
skips inaccessible files and directory reparse points, reports progress and accepts
cancellation. Limits are 512 MB per file and 2,000 unique assets per workspace.
Multiple configured roots and asset membership persist in account SQLite settings;
removing a root never deletes original files or the live scene's cached media.
Files are content-hashed and copied into private `.state/render/media`. Desktop
JSON allows the larger local catalog while WebSocket frame bounds remain unchanged.
Images get small native thumbnails; videos/WebP use bounded browser thumbnail jobs.
The browser receives same-origin URLs under `studio.iowo.local/media/`; no media
folder, absolute source path or private lyrics enter the public `web` tree or
portable scene export. Legacy quick file backgrounds remain temporary.

## Storage and accounts

`SongLibrary` and `SuiteStorage` own SQLite with bound parameters, transactions,
source JSON preservation and version checks. Song/section IDs and arrangements
retain source metadata. Settings, lyric presets, compositions, account setlists,
queued mutations, conflict snapshots and private submissions are persisted.
Backups use SQLite `VACUUM INTO` rather than copying an open database file.

Device activation tokens belong to `ChurchAccount`, protected using current-user
Windows DPAPI. Passwords are native-dialog inputs and are not persisted or sent
to WebView. Requests use fixed HTTPS routes with normal certificate validation.

Each account has its own database under `.state/accounts/<account-hash>/songs.db`.
On first upgrade, the original library and setlists are consistently copied to
the first saved account, retaining their IDs. New accounts start independently.
Disconnect returns to a separate offline workspace; logging back in restores the
account's work. The pre-upgrade database remains as a private recovery copy.
Media files are shared only within this laptop's private cache; scene definitions
and lyrics remain in the owning account database.

Song download stages changed records, re-verifies the complete selected catalog,
and commits one transaction. Previous local edits are archived before replacing
matching IDs with online content. Missing master references are retained locally
so prepared setlists and edits are not silently destroyed.

Setlists use a durable account-scoped outbox, base versions, stable mutation IDs
and tombstones. Pending writes retry before applying fetched snapshots, so a lost
acknowledgement is idempotent. Version conflicts retain both payloads until the
operator explicitly chooses one. Concurrent local edits are never cleared by an
older acknowledgement. Account status/setlists reconcile once at startup; offline
failure retains work. Manual song download and setlist sync remain available.
Private submissions keep an immutable request/payload for retry and expose review
status. Nothing is automatically published into the master collection.

## Local remotes

The existing HTTPS/WebSocket server serves three browser remote roles.
Unpaired browsers wait for laptop approval; approved random tokens remember a
specific role. The server whitelists allowed commands before forwarding them.
Presentation owns shared progression and lyric styling; Facebook/LED roles own
only their output's visual preview/Take Live, scene, camera, transition and zoom.
Independent visual control requires Separate outputs. QR URLs carry a requested
role, never a token. Tokens stay in the remote browser's own local storage and a
private registry on the laptop. Revoke-all does not reset camera pairings.

Only approved remotes receive bounded song/title lists, current/next lyrics,
composition metadata and lightweight 256 × 144 JPEG previews. There are no church
passwords, device bearer tokens or filesystem paths in remote state. Same-subnet,
Origin, Host, message-size and command-rate checks remain enforced. Remotes use
local transport; internet is required only for cloud operations and broadcasting.

## Settings and resource use

Settings expose General, Performance, Display & outputs, Cameras, Scenes,
Lyrics, Remotes, Audio, Database & sync, Church account, Shortcuts and System.
Presentation Only stops virtual broadcasting, closes WebRTC peers and stops phone
tracks while keeping their local signaling identity for resumption. General has
a first-time setup guide. Performance profiles select 10–30 FPS; Custom permits
5–30. Automatic considers logical cores and detected physical RAM. The CPU/RAM
monitor describes the desktop host; browser/GPU processes are separate. WebRTC
provides actual camera dropped frames. Unsupported battery/GPU telemetry remains
explicitly unknown. The working Windows 11 virtual camera configuration is kept.

## Future extension boundaries

Shared output identities, content/provider hooks, preview/program composition,
Take Live, scene layers, presets, local remotes, permissions and SQLite stores can
be reused by Scripture, slides and media presentation. Announcement overlays must
remain independent of the shared content cursor. Sermon reads its separate,
private Bible corpus through StudioBible / BibleLibrary; search/range queries run
off the UI thread. SermonLibrary owns a versioned SQLite preparation database,
separate from account songs. Scripture uses shared character anchors and the
existing canvas/scene provider registry. Quick layout edits still own Preview
copies. Native PowerPoint uses an isolated STA PowerShell automation helper and
a D3D11 Windows Graphics Capture process; a bounded acknowledged shared-buffer
handoff supplies a reusable canvas source. This never replaces the Facebook or
LED mailboxes. Import/OCR uses background helpers, immutable content-hash storage
and generation-specific image URLs. Presentation remotes alone receive the
Sermon command permission. Full audio mixing, virtual microphone routing, update
installation, alternate broadcast shapes and whole-service preparation remain
future work. Windows 10 presentation compatibility and a separate DirectShow
virtual-camera backend require testing on Windows 10 hardware; no claim of a
working Windows 10 broadcast backend is made.
