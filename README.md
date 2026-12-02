# IOWO Media Studio

IOWO Media Studio is a Windows desktop prototype for switching local phone
cameras into one landscape virtual webcam. It uses Windows Media Foundation
and WebView2; it does not require OBS or a streaming key.

## Features

- Up to nine phone cameras on the local network, with the laptop on Ethernet.
- Shared phone pairing link and saved camera assignments.
- Numpad 1–9 camera switching, 0 for standby, and adjustable crossfades.
- 1280 × 720 landscape virtual-camera output for applications such as Facebook Live.
- Phone-camera zoom when the browser supports it, with digital-zoom fallback.
- Phone preview, program zoom, and configurable capture quality.
- Startup screen showing completed preparation steps and rotating tips.

This is a prototype. Physical phone/browser behavior, performance, and actual
broadcast continuity should be tested before relying on it for a live event.
Phone-to-laptop video is designed to stay on the local network; broadcasting
to Facebook requires internet access.

## Song Mode: library and initial lyric presentation

Song Mode provides an offline SQLite song library, text/language/artist search,
song editing, sections and arrangements, and local worship setlists. Import a
version-1 Master Lyrics JSON or an individual language pack via **Import JSON**;
choose the language to import or select all languages present in the file.
When a compatible `manifest.json` is alongside the file, its size and checksum
are checked. Imports reject conflicting existing IDs to protect local edits.

Select a song and section to display the lyrics on the program immediately.
Previous and Next navigate lyric pages and update the program. While the Song
workspace has keyboard focus, Left/Right (or </>) move between pages and
Up/Down select sections; shortcuts do not run while editing text or a dialog
is open. After the final page, Next advances to the following setlist entry;
select the desired setlist entry when a song appears more than once.
Select a song and use **Edit selected song** below Add Song to correct lyrics.
In the song editor, paste complete lyrics to detect section headings such as
`Verse 1`, `Cho.` and `Chorus:`. The detected order is shown automatically and
saved with the song. A title is required, while the artist is optional.
**Delete selected song** asks for confirmation before removing the song and its
entries from local setlists. Deleting a song also deletes its local edits.
**Clear** removes the words while keeping the current background.
Camera switches retain the live lyrics. The upper, lower and full-screen
layouts are fixed; the customizable preset editor is still planned.

For LED output, connect an extended Windows display, select it in the output
toolbar and choose **Show LED**. The picture is fit with bars at up to about
15 frames per second. Stop it using **Stop LED** or Escape on that display.

Above the program picture, choose **Same output** to mirror the Facebook program,
or **Separate outputs** to choose a different camera for the LED wall.
In separate mode, set the camera switch target to Facebook, LED wall
or Both before using the camera buttons or numpad. Lyrics, their layout, and
their pages remain the same on both outputs. Separate LED camera switches currently cut rather
than crossfade, and output selections reset to Same output on restart. Custom
layouts, independently selected line counts, multi-layer scenes and video backgrounds,
remote controllers, church-account sync and Sermon Mode remain future work.

**Backgrounds** opens the initial background editor. Preview a color, save it
locally for reuse, then choose **Take Live** to apply it to the current output
target. You can also preview and take a PNG, JPEG, or WebP image or an MP4/WebM
video loop live. Media fits with bars and is available for the current session
only; video loops are muted and depend on the installed browser's codecs. A loop
pauses when it is not being previewed or used by an active output. Camera buttons
or numpad keys return that output to a camera. Saved colors are local; image and
video folder indexing, persistent media presets and multi-layer scenes are not
yet implemented. Under **Settings → Church account**, you can connect a Pastor
or Area Overseer account, check it online, or disconnect this device. The password is entered in
a Windows dialog and is not saved; the device token is protected by Windows
DPAPI for the current user. Disconnect requires internet access and retains the
local token if server revocation fails. The website accepts Pastor and Area
Overseer accounts. **Check online songs** checks available catalog counts.
**Download online songs** downloads missing or changed records, verifies the
catalog again, and applies a complete update in one SQLite transaction. Matching
local edits use the online version after confirmation; previous local records
are archived in the private database. Setlists and songs absent from the online
catalog remain available locally. A failed download retains the last library.
Setlist cloud synchronization and automatic startup synchronization are not yet
implemented.

Private song packs are not part of the repository or installer. The database,
like pairing credentials, lives in the ignored local `.state` directory.
See [ARCHITECTURE.md](ARCHITECTURE.md) for implemented boundaries and planned
extension points.

## Build and setup

Windows 11, Microsoft Edge WebView2 Runtime and PowerShell are required. From
the project directory:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Get-Dependencies.ps1
powershell -ExecutionPolicy Bypass -File .\scripts\Build.ps1
```

Run `Setup.cmd` for initial setup, including the local HTTPS certificate,
firewall and virtual-camera registration. Follow its prompts and use the
laptop's current Ethernet address. The HTTPS certificate must be installed and
trusted on each phone before its browser can access the camera. Then launch
`Launch.cmd`, open Settings and use **Pair phone** to show the shared QR code.
Approve each phone on the laptop and assign its camera number.

The project keeps existing installation compatibility by retaining its previous
internal Windows camera and data paths. The webcam is named **IOWO Virtual
Camera**. Build tools and the WebView2 SDK are downloaded by the dependency
script and are excluded from the repository.

## Verification

After building, run `build\ProtocolTests.exe` and `build\BrowserTests.exe`.
Run `build\SongLibraryTests.exe` for offline database/import checks.
The network tests require the local network and certificate setup; see
`scripts\Test-Loopback.ps1` for the local simulated-phone test.

Local runtime data in `.state` includes pairing credentials and private HTTPS
keys. It is excluded from version control. Do not publish those files.

See [THIRD_PARTY_NOTICES.txt](THIRD_PARTY_NOTICES.txt) for dependency licenses.
