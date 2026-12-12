# Presentation Remote — project test build

This change is in the project only. It has not been copied to the installed application, published as an update, or pushed to GitHub.

1. Open `build/IOWOLiveStudio.exe` from this project.
2. In **Settings → Remote controllers**, open the **Presentation Remote** link on the phone or tablet and approve it on the laptop. An existing approved browser can reconnect; refresh its page to load the new design.
3. Test both **Song** and **Sermon**, holding the device upright and sideways. The controller should remain landscape in either position.

## Layouts

- Song uses the desktop's four panels on phones, tablets and iPads: Song Library, Worship Setlist, Song Sections, and Lyrics / Live. When held upright, the entire controller rotates sideways, including its pop-up editors.
- Bible uses Content Library, Verse List and Scripture Preview. PowerPoint adds a dedicated Content Navigation panel in the center with Slides / Detected Scriptures tabs, thumbnails and Previous / Next slide controls. Playback mode and Options remain beside the presentation library, like the desktop.
- The controller fits the available screen without page scrolling or magnification. Pinch, double-tap and browser zoom shortcuts are suppressed. Inputs use 16px text to avoid Safari's automatic field zoom. Song lists, sections, thumbnails and settings can scroll inside their own areas.
- Previous / Next / Clear stay outside the scrollable content so the lyrics controls remain visible. The tablet live preview has a bounded height and can be toggled from the header.
- Setlist rows have only the song title and ×. Hold a title briefly, then drag it to change the order on a phone; drag normally with a mouse. A short tap still selects the song. Reordering preserves the currently live song occurrence, including repeated songs in the setlist.
- Verse List rows use the same drag interaction and display the Scripture reference plus × only. The remote has no Find Saved Verse Lists field, per-passage gear/label editor or up/down buttons. Existing labels, notes, translation choices and slide associations remain stored. Reordering preserves the live Scripture and selected list entry.
- The circled Bible Back/breadcrumb and previous/next verse/chapter controls are removed from the remote. Old/New Testament buttons remain available to return to the book grid; clicking a book, chapter and verse still navigates directly.
- Lyric lines fit the card width, and the current Lyrics / Live page reserves space for all of its displayed lines. Safari's visual viewport and browser-toolbar offsets determine the usable controller area.
- **Live output preview** is available on tablets/iPads with at least 600px in both layout dimensions. It shows the actual composite from the laptop, including lyrics or Scripture over the current background. Choose Facebook or Second Screen, or collapse the preview to recover space. Phones have neither the preview panel nor its button, and do not load its preview images.
- **Full screen** requests native landscape locking on supported browsers. The page itself rotates when needed, so landscape layout does not depend on Safari supporting orientation locking. Browser chrome remains controlled by the operating system.
- Dropdowns use landscape dialogs instead of the iPhone's portrait system picker. When the device is held upright and the page is rotated, text and number fields use an in-app landscape keyboard with letters, numbers, cursor controls, Backspace, Clear and Paste. When the device is physically landscape, text fields can use its native keyboard.

## Functional checks

- Song search, language/artist filters, sections, live Previous/Next/Clear, and setlist creation/reordering. Additional songs load automatically near the bottom of the list. The remote has no Add, More, Import, Edit, Delete or song-details controls; song text and library edits stay on the laptop. Older remote clients are also prevented from changing or deleting song lyrics.
- Bible testament/book/chapter/verse navigation, search, verse ranges, Verse List management, passage details, copy and duplicate removal.
- PowerPoint library and slide thumbnails, immediate slide navigation, native animation/build controls, and detected Scripture choices. PowerPoint rendering and animation still run on the laptop.
- Sermon image/video selection, play/pause/restart, seek, volume, loop and mute. **Take visual live** publishes prepared media; it does not advance lyrics or Scripture.
- The Media gallery keeps reserved space on smaller screens, with playback settings scrolling separately. Images and cached video frames are used for thumbnails. A labelled tile remains available when a thumbnail cannot be generated. Video-frame extraction uses the configured FFmpeg decoder, reads only an imported cached file, starts no audio playback, and does not modify the video.
- Lyrics/Scripture settings and shared presets. Separate output styles remain independent unless **Both outputs** is selected.
- Presentation and media uploads support files up to 256 MB and require an approved Presentation Remote. Content stays on the laptop. Lyrics JSON import and larger files are handled on the laptop.

Preparing a Verse List does not select it live. Setlist and Verse List deletes require confirmation. Conflicting setlist and Verse List saves are rejected so a stale editor cannot overwrite another operator's changes. Song creation, lyric editing, import and deletion are performed on the laptop; the remote follows the laptop's library updates.

## Automated validation

`scripts/Build.ps1 -SkipNative -Staged`

`scripts/Test-Loopback.ps1 -Remotes`

`scripts/Test-Loopback.ps1 -RemoteBrowser`

`scripts/Test-Loopback.ps1 -Presentation`

The Presentation test uses an isolated copy of the actual native app and SQLite libraries, synthetic songs and Verse Lists, authenticated file upload, and browser viewports for phone, tablet and iPad sizes. It does not open audio input or camera capture. Temporary loopback certificate setup leaves the production network configuration unchanged.
