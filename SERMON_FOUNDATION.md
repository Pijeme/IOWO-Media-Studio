# Sermon Mode foundation and Bible-source audit

Reviewed 6 December 2026 (Asia/Singapore). This increment covers the lower
workspace design and private offline Bible reading. It does not complete Sermon Mode.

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

The Sermon button opens four lower panels: Content Library, Verse List,
Content Navigation, and Scripture / Preview. Bible / PowerPoint / Media tabs
switch their content without recreating the existing upper workspace.

Working now:

- Offline selection of NIV, CEBOCB and TCB.
- Testament and book filtering; chapter and verse grids from actual database rows.
- Exact indexed passage reading and previous/next rows within a chapter.
- Grouped verse labels retain the source's verse-end number.
- Media tab opens the existing global Backgrounds tab.
- A clearly labeled Scripture-settings design mockup with synchronized position controls.

Design only: persistent Verse Lists, full reference/keyword search, cross-chapter
navigation, passage-range selection, saved Scripture styles, Scripture scene
layers/publication, PowerPoint import/playback, OCR, detected-reference hotspots,
Return to Slide, and Sermon remote controls. Their publication/import actions are
disabled. Bible reading and settings mockups do not change the live output.

## Integration approach for subsequent work

Keep `BibleLibrary` independent of account-scoped songs and use canonical
book/chapter/verse anchors with an explicit translation identity. Add versioned
Sermon workspace storage for Verse Lists, slide metadata and OCR results without
modifying the Bible corpus or existing song tables. A later shared progression
controller should drive both output windows at one content anchor, respecting
different pagination sizes without skipping text.

Reuse `IOWOSceneEngine`, Preview draft/Program copies, source picking, transforms,
Take Live, output targeting and the separate LED transport. The provider hook
needs explicit schema support for dynamic Scripture and slides before those
layer types are accepted. Scripture styles should have their own preset namespace.
Extend the existing remote permission whitelist only when Sermon actions are
implemented and tested. OCR/import work belongs on bounded background workers.

## Validation

- `BibleLibraryTests.exe`: three translations, 66-book import, read-only source,
  exact Unicode wording, actual chapter counts, bridged verses, private-table
  exclusion, and atomic rejection of changed source files.
- `SongStudioIntegration.exe --installed-bible`: actual private installed Bible
  reading through the desktop bridge; exact displayed wording for all three
  translations; shared monitor/camera/lyrics preservation; design tabs/settings.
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

## Changed files

| Area | Files |
|---|---|
| Bible-only storage and importer | `src/desktop/BibleLibrary.cs`, `src/desktop/StudioBible.cs`, `scripts/BibleImportTool.cs` |
| Shared SQLite / host integration | `src/desktop/SongLibrary.cs`, `src/desktop/StudioForm.cs`, `scripts/Build.ps1` |
| Sermon layout and navigation | `web/sermon-design.js`, `web/sermon-design.css`, `web/song.js`, `web/studio.html` |
| Tests | `tests/BibleLibraryTests.cs`, `tests/BrowserTests.cs`, `tests/SongStudioIntegration.cs`, `tests/HdmiOutputTests.cs`, `tests/sermon-design-checks.js`, `tests/sermon-layout-checks.js` |
| Documentation | `SERMON_FOUNDATION.md`, `README.md`, `ARCHITECTURE.md` |

The Bible storage/import milestone is local commit `7f436f4`. The interface and
audit form the following separate commit on `feature/sermon-design`.

Local screenshots are saved in ignored build output as
`build/sermon-bible-design.png` and `build/sermon-powerpoint-design.png`.
