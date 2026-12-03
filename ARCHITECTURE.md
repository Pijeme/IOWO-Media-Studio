# IOWO Media Studio architecture

The camera transport, phone pairing, Media Foundation virtual camera and shared
frame mailbox remain the original live path. Song/Live workspace navigation does
not recreate camera decoders or outputs.

## Presentation and outputs

`web/song.js` owns song selection and the shared section/line cursor. Lyrics go
live immediately. `web/suite.js` draws independently styled windows at that same
cursor for Facebook and LED; the smaller selected line count determines progress
steps when outputs are separate. Clearing lyrics does not change backgrounds.
Presentation selection, lyric formatting and visual composition are distinct
services. Existing upper/lower/full layouts remain available alongside saved
custom formatting and optional drag positioning.

`studio.js` renders Facebook at 1280 × 720 and publishes the existing RGBA frame
mailbox. LED receives a second shared buffer in Separate mode, or the Facebook
buffer in Same mode. The native fullscreen LED window fits the entire frame,
throttles to approximately 15 FPS and handles display removal. Camera/scene
changes retain lyrics. Crossfades affect backgrounds before text composition.

## Scenes and media

Saved composition records contain ordered layers with normalized bounds, crop
fractions, visibility and locking. Layers refer to camera slots, content-hashed
media IDs, or colors. The same scene model supports single, split, PIP and custom
compositions. Preview drafts and each output's committed scene are deep copies.
Take Live is a visual-only operation, with cut or crossfade. Camera and scene
numpad banks share the existing native global shortcut handler.

Camera layers reuse existing decoded video elements. Orientation/zoom surfaces
are reused, not separate streams. One cached video element serves a media ID on
both outputs. Unused loops pause. Folder indexing supports PNG/JPEG/WebP and
MP4/WebM (top-level folder, up to 500 supported files per folder, up to 512 MB each, 2,000 per workspace).
Indexed files are content-hashed and copied into private `.state/render/media`.
The browser receives same-origin URLs under `studio.iowo.local/media/`; no media
folder or private lyrics are copied into the public `web` tree. Thumbnails are
generated in the browser in small pages. Quick file backgrounds remain temporary.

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
remain independent of the shared content cursor. Sermon Mode, full audio mixing,
update installation, alternate broadcast shapes and service preparation are not
implemented here. Windows 10 presentation compatibility and a separate DirectShow
virtual-camera backend require testing on Windows 10 hardware; no claim of a
working Windows 10 broadcast backend is made.