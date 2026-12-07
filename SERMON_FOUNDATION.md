# Sermon Mode foundation and Bible-source audit

Reviewed 6 December 2026 (Asia/Singapore). The source audit is retained below;
the current scope and operator guide describe the integrated Sermon workspace.

## Verified source references

- District 4 Tool default branch: `main`, commit
  [`3d50c0d4ca691ac93b3cbf79090796448e17b7fb`](https://github.com/Pijeme/district4-tool/commit/3d50c0d4ca691ac93b3cbf79090796448e17b7fb).
  Live GitHub branch references, repository tree and files were read through the
  GitHub connector. An old local website checkout was not used as the code reference.
- Website code inspected: `bible_study.py`, `pastor_resources.py`, `.gitignore`,
  `compose.yml`, and the Bible mobile route definitions. Website access was read-only.
- Latest remote desktop development branch reviewed: `feature/song-mode`,
  `cbe48dd78cadecf63477489ccce0b0e8d33651ed`. Its remote `main` remained at
  `fd8fc763fded17af98b2a4e004bfb456c2873996`, behind that development branch.
- Desktop base: local `f176a76ef399d78a517aa6056b59f467245cca06`, a descendant
  of that remote development commit containing the working GPU-backed HDMI fix.
  Work is isolated on `feature/sermon-design`; nothing is merged to main.

## Actual translations

| ID | Website/source identity | Installed active verse rows |
|---|---|---:|
| NIV | New International Version; indexed edition: NIV, Thompson Chain-Reference Bible (Zondervan) | 31,087 |
| CEBOCB | Biblica® Open Cebuano Contemporary Bible 2024; Ang Pulong sa Dios | 30,552 |
| TCB | Biblica® Open Tagalog Contemporary Bible 2025; Ang Salita ng Diyos | 30,868 |

These are database row counts, not a claim that each translation has identical
verse segmentation. Source rows can bridge verse numbers. All three contain all
66 canonical books; `verse_end` is preserved and shown in the reader.

## Storage and retrieval findings

The Bible database is excluded from GitHub. The latest code defaults to
`<website root>/bible_study_data/bible_study.db`; the checked deployment config
sets `BIBLE_STUDY_DATABASE=/data/bible_study_data/bible_study.db` in the
`district4-data` Docker volume. This is configured location evidence, not a claim
that the production server was accessed or its current runtime state audited.

The upstream schema is version 9 with application ID `0x4249424C`.
Relevant tables are `bible_books`, `bible_sources`, `bible_import_runs`,
`bible_editions`, and `bible_verses`. The website selects only active verses from
active, ready editions whose import runs are validated. Its reading endpoints
are under `/pastor-resources/bible-study/api/translations`, `/api/chapter`, and
`/api/verse`, within the existing authenticated Bible Study routes.

The configured Cebuano/Tagalog Drive source folder is
[`1ew6gje-IGqNJ9J5wR2NGYV0_dUVJ5vIM`](https://drive.google.com/drive/folders/1ew6gje-IGqNJ9J5wR2NGYV0_dUVJ5vIM).
Its current files are `cebocb_usfm.zip` and
`Biblica® Open Tagalog Contemporary Bible 2025.zip`. The NIV edition's recorded
source is a PDF, not an assumed EPUB. Its exact private file reference and all
source hashes are recorded in `.state/bibles/provenance.json`.

For this local installation, fresh copies of all three source files were fetched
through the connected Drive account. Their SHA-256 fingerprints match the source
records in the existing local Bible index. Only Bible tables were read from that
index, using a read-only connection and one snapshot transaction. The importer
preserves its exact indexed wording, revisions, hashes, footnotes, headings and
verse segmentation. It does not re-OCR the NIV PDF or reparse the USFM archives.
The production server's current index revisions were not compared.

The standalone result is `.state/bibles/bible.db` (schema version 1). Its tables
are `metadata`, `translations`, `books`, and `verses`. It contains no accounts,
personal notes, saved sermons, highlights, tokens, or website database tables.
The existing Song database is not migrated or replaced. Reinstallation stages
and validates a new database, then atomically replaces the old one with a backup.
Mismatched source hashes or missing translations reject installation.

## Rights and privacy boundary

The website's CEBOCB attribution names CC BY-SA 4.0. TCB and NIV attribution are
preserved verbatim in private storage. Public redistribution permission for all
three datasets has not been established by this audit. The user's authorization
is used for this private local installation only. No Bible corpus, source
PDF/ZIP, private file link, or production credential is committed or bundled into
a public installer. `.state/` is ignored by Git. Public tests use original
synthetic wording rather than Bible excerpts.

Future distribution must review the actual source terms and obtain any required
permission. A future authorized server export should select only the Bible
metadata and text tables; copying the complete study database would also copy
personal data and is not the proposed transfer method.

## Current interface and behavior

The integrated Sermon workspace retains the existing upper Preview/Program,
camera, scene, background, virtual camera and independent LED rendering paths.
Bible uses three lower columns; PowerPoint adds its slide/detection navigation
column. Old/New Testament tabs remain visible above categorized book buttons.

Working implementation:

- Three private offline translations, real chapter/verse counts, bridged source
  rows, complete ranges and cross-chapter passages.
- Reference/abbreviation and keyword searches, canonical multilingual book aliases,
  immediate verse publication and complete synchronized pagination.
- Persistent canonical Verse Lists, metadata, notes, reordering, duplication,
  per-item presets and presentation associations, restart recovery and DB backup.
- Separate Scripture formatting/default presets, live style preview, automatic
  bounded fitting and dynamic Scripture scene panels with the existing editor.
- PPTX/PPT through installed PowerPoint, Windows PDF rendering and sermon-image
  import; original artwork remains independent of OCR.
- Background import/OCR, cancellation, progress, content-hash identities,
  immutable image generations, native text coordinates and Windows offline OCR.
- Validated detected references, operator-only Preview hotspots, corrections,
  current-slide/all-slide Verse List generation and original slide associations.
- Original PowerPoint animation builds and transitions through a windowed native
  slideshow and Windows GPU capture. Rendered-video playback remains a distinct
  timing-based fallback; static slide mode is identified separately.
- Sermon media transport, Return to slide, configurable desktop shortcuts and
  approved Presentation Remote controls with server-enforced role boundaries.

Take Live changes visual compositions. Clicking Scripture publishes it immediately
to the chosen output. Clear leaves other visual sources in place. Both outputs
can share one content anchor while using different line counts and formatting.
Switching Same/Separate initializes the LED composition from the visible program
instead of reviving a stale hidden scene.

See SERMON_MODE_TEST_GUIDE.md for operation and the morning acceptance checks.
Native PowerPoint playback requires Microsoft PowerPoint and an active desktop
window; minimizing that source can suspend Windows capture. Native capture is
1280×720; static page export and animated video are Full HD. Advanced effects,
legacy PPT and embedded-media codecs need testing with the operator's real decks.
OCR does not expose reliable numeric confidence here, so uncertain source/context
is identified for review rather than assigned invented confidence scores.
## Shared implementation boundaries

`BibleLibrary` remains independent of account-scoped songs and uses canonical
book/chapter/verse anchors with an explicit translation identity. Versioned
`SermonLibrary` storage holds Verse Lists, presets, slide metadata and OCR results
without modifying the Bible corpus or existing song tables. The Scripture
controller drives both outputs from a shared text anchor and accounts for
different pagination sizes without skipping text.

The implementation reuses `IOWOSceneEngine`, Preview draft/Program copies, source
picking, transforms, Take Live, output targeting and the separate LED transport.
Explicit Scripture and native PowerPoint providers use that engine. Scripture
styles have their own preset namespace. Presentation Remote Sermon actions are
server-allowlisted; visual remotes cannot change Scripture progression. Import,
OCR and native PowerPoint automation run outside the UI rendering loop.

## Validation

- `BibleLibraryTests.exe`: three translations, 66-book import, read-only source,
  exact Unicode wording, actual chapter counts, bridged verses, private-table
  exclusion, and atomic rejection of changed source files.
- `SongStudioIntegration.exe --installed-bible --sermon-imports --physical-native`: actual private installed Bible
  reading through the desktop bridge; exact displayed wording for all three
  translations; complete range retrieval, multilingual reference search, Verse
  Lists, presets and dynamic panels; shared monitor/camera/lyrics preservation;
  actual PowerPoint import/OCR, reference hotspots, rendered export, native click
  builds, intermediate animation frames, slide transitions and Return to Slide.
- `SermonLibraryTests.exe`: versioned preparation storage, stable lists,
  repeated references, restart persistence, CRUD, backup and table boundaries.
- `Test-Loopback.ps1 -Remotes` and `-RemoteBrowser`: TLS pairing/approval,
  role boundaries, real remote reconnect and immediate remote Scripture display.
- `BrowserTests.exe`: existing camera/lyrics/output checks and Sermon layout at
  984×600, 1024×640, 1280×720 and 1600×900 without page scrolling.
- Existing integration checks cover crop/resize/rotation, independent targets,
  source playback, account/song persistence, and 4K still-frame fidelity.
- `HdmiOutputTests.exe --physical --sermon`: the installed Bible reader stays
  open during the physical 4K-display comparison. The repeated run measured
  about 28.9 camera FPS on the laptop / 28.0 on TV, and 27.6 moving-video FPS
  on the laptop / 25.1 on TV. One earlier sample fell below the retention
  threshold; an unchanged Song baseline and repeated Sermon run both passed.
  This is a local synthetic workload, not certification of every phone/codec.

## Integrated validation — 6 December 2026

The full Song/Sermon integration suite passed, including original click-triggered
PowerPoint animation frames, original slide transitions and preservation of the
native session/build when returning from a temporary visual composition.

With the secondary 4K display connected, native animated PowerPoint measured
24.5 desktop FPS / 19.7 TV FPS. The final camera/video comparison measured
28.9 desktop / 27.9 TV FPS for camera and 28.0 desktop / 25.8 TV FPS for moving
1080p video. Camera and moving-video retention with LED enabled were 101% and 98%.
An earlier sample with the old Studio still running failed the moving-TV threshold;
the old instance was closed gracefully before this isolated final comparison.
These measurements describe this machine and synthetic fixtures.

Browser checks passed at 984×600, 1024×640, 1280×720 and 1600×900. The populated
Bible grid also has a dedicated minimum row-height check. Production launch
passed splash initialization, WebView creation and 60 published program frames.

New implementation files are grouped by purpose:

| Area | Files |
|---|---|
| Offline queries | BibleLibrary.cs, StudioBible.cs, bible-references.js |
| Preparation storage | SermonLibrary.cs, StudioSermon.cs, sermon.js |
| Dynamic Scripture | scripture.js, sermon-design.js/css, source-picker.js |
| Presentation import and OCR | Import-Sermon.ps1, sermon-media.js |
| Original animation playback | Play-PowerPoint.ps1, SlideCapture.cpp, sermon-native.js |
| Shared outputs and remotes | suite.js, visual-studio.js, sermon-remote.js, remote-sermon.js |
| Verification | SermonLibraryTests.cs, Create-SermonFixtures.ps1, scripture-checks.js, sermon-feature-checks.js and existing integration/browser/remote/HDMI tests |

Private Bible data, imported presentations, render caches, credentials and generated
test fixtures remain excluded from version control. The existing virtual-camera
driver configuration was not replaced.

Local screenshots are saved in ignored build output:
build/sermon-bible-design.png, build/sermon-powerpoint-design.png and
build/sermon-native-playback.png. See SERMON_MODE_TEST_GUIDE.md for operator checks.

## Follow-up verification — 6 December 2026

The follow-up fixes preserve individual IDs and metadata when repeated Verse List
entries are edited, provide confirmed duplicate cleanup and manual slide
references, and navigate across actual book/chapter boundaries. Range selectors
follow the selected verse. Pagination now includes every visible Scripture panel.

Scripture scene layers render text at the output resolution with separate
Preview/Program cache entries and a 96 MiB cache limit. Oversized panels draw
directly instead of allocating oversized textures. A 4K pixel comparison checks
the glyph regions against directly rendered text, independently of a physical TV.

Native PowerPoint validates slide dimensions before starting its show and uses
manual slide advancement. It rewinds the first build explicitly, holds the last
slide, retries transient COM rejections and writes status atomically. Selecting
another presentation cannot control the deck already live. Static/native controls
are tested with populated thumbnails at 984×600, 1280×720 and 1536×864.

Read-only compatibility testing used two existing 4:3 PPTX presentations (9 and 16
slides) and one existing legacy PPT (10 slides). All imported, produced offline
OCR results and native scene sources, and passed first/final-slide navigation.
The legacy deck also passed captured click-triggered animation playback. Original
file SHA-256 hashes were unchanged. One PPTX exposed a native startup division by
zero; dimension validation before showing the presentation fixed the failing case.
Private filenames, inventory and screenshots remain in ignored build output.

The full Song/Sermon integration suite, browser layouts, real remote browsers and
16 local TLS/permission checks passed. A physical HDMI repeat was unavailable
because Windows detected only the primary laptop screen during this follow-up;
the earlier measurements above are not presented as a new hardware test.

For a private local compatibility run, use
`SongStudioIntegration.exe --installed-bible --sermon-only --sermon-file "PATH"`.
The test uses a temporary copy and checks the source hash again afterward.

An original three-slide fixture containing an embedded MP4 also passed native
playback: multiple changing video frames reached the shared scene source. Generate
it with `Create-SermonFixtures.ps1 -WithEmbeddedVideo`. This verifies that fixture's
video codec, not every external media codec or native audio routing.

## Simpler presentation operation — 7 December 2026

PowerPoint now uses three working columns by default: presentation library,
larger slide navigation, and Scripture controls. The prepared Verse List can be
shown from **Options**. Rescan, rescan current slide, remove, timed video export
and static-slide instant publication also remain available there.

Choose **Slide images** to prepare static Preview, or **PowerPoint · animations**
and **Start PowerPoint** to run the original deck. Use the shared **Take Live**
above Preview to publish. One visible Previous / Next pair advances static slides
or original PowerPoint animation builds, according to the actual active player.
The slide / build indicator follows native playback. Thumbnail clicks still jump
directly to slides. End PowerPoint and Return to Slide remain readily available.
Keyboard and remote commands keep their established behavior.

Returning from the first animation build now resets the current slide explicitly;
this avoids PowerPoint reporting build zero while retaining the completed visual.
The original animation/transition fixture passes through the new visible transport,
including intermediate captured frames, reverse build, final-slide hold, returning
to the same native session, and browsing a different deck without touching Program.
Populated controls fit 984×600, 1280×720 and 1536×864. No private deck was committed.
