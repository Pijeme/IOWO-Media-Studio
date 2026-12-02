# Media Studio architecture and staged work

The active camera compositor, phone pairing, network transport and virtual
camera remain the live path. The Song workspace runs in the same WebView and
does not restart that path when switching workspaces. A basic lyric layer is
composited over the existing camera program before it is published to the
virtual camera. It is drawn after camera transitions so the lyrics stay stable.

## Implemented boundaries

- **Song library:** `SongLibrary` owns versioned local SQLite storage. Songs
  retain their stable IDs and complete source JSON; sections and arrangement
  order are also indexed separately. Local setlists reference song IDs, not
  copied lyric strings. Import validates the full input before a transaction,
  checks an accompanying version-1 manifest when present, and rejects changes
  that would overwrite existing song edits.
- **Desktop bridge:** `StudioForm` owns file selection and database calls.
  The web workspace asks for song/list operations through the existing local
  host message bridge. File paths and private database contents are not sent
  to remote phones.
- **Song workspace:** `web/song.js` manages library, song editor, local
  setlists and a paginated live lyric layer. Selecting a song or section and
  navigating pages updates that layer immediately; Clear removes it without
  changing the camera. The initial
  fixed layouts do not yet implement custom or saved lyric presets.
- **LED output:** a dedicated fullscreen window displays a throttled 16:9
  program on a selected non-primary Windows display. Same mode copies the
  Facebook frame; separate mode composes a selected camera and shared
  lyric layout into a second shared frame. Camera buttons and numpad shortcuts
  can target Facebook, LED or both. It reuses decoded phone streams, and the
  lyric lines always come from the same progression. Separate LED switching is
  currently a cut; custom styles, independent page sizes and scenes are future
  work. Output choices reset to Same output at startup.
- **Schema extension points:** SQLite tables are reserved for lyric presets,
  scenes, settings, sync queue/history and pending submissions. Reserved tables
  do not imply those features or online synchronization are implemented.
- **Backgrounds:** saved color backgrounds are local `scenes` records with a
  `color` kind. A color preview is applied only by Take Live and respects the
  Facebook/LED/Both target. PNG, JPEG and WebP images and muted MP4/WebM loops
  can be previewed and taken live for the current session; they are not yet
  persisted. Unused video loops pause. Live lyrics remain a separate composited
  layer. Multi-layer scenes and media folder indexing are not yet implemented.

## Future contracts

Later phases should use stable, typed content references (song section, Bible
verse, slide or media item) and a shared progression cursor. Preview state
should be separate from each output's committed background state. Background
Take Live must be an explicit transition. LED and Facebook outputs should each have their own
composition and styling while following the same approved content progression.
Scene layers and background sources should be independent of content progression
so camera changes and announcements cannot advance or clear lyrics.

Remote controllers should receive only the commands permitted for their role:
presentation progression, Facebook composition, or LED composition. Pairing
must use laptop approval and local transport. Account tokens belong in
Windows-protected storage, never the browser, camera signaling or logs.
Setlist synchronization needs account scoping, an outbox, version checks and
visible conflict handling. The desktop can activate and check one Pastor
account over HTTPS and stores its device token using current-user Windows
DPAPI. Account disconnect requires confirmed server revocation. These flows
include a manual lyrics download path verified against the live catalog. Song
downloads stage all batches and recheck the manifest before a single database
transaction. Revision metadata is account scoped. Replaced local versions are
archived, and missing online references do not remove setlist material. Full
account-specific workspaces, setlist synchronization and automatic background
sync are not yet implemented.

Sermon, announcements, additional output orientations, audio, updates and
service preparation should build on those boundaries in later phases, after
their individual behaviors and compatibility are tested. Windows 10 virtual
camera support has not been implemented.
