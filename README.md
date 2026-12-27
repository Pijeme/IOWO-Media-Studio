# IOWO Media Studio

IOWO Media Studio is a Windows desktop prototype for switching local phone
cameras into one landscape virtual webcam. It uses Windows Media Foundation
and WebView2; it does not require OBS or a streaming key.

## Features

- Up to nine local phone cameras using recommended Ethernet/router Wi-Fi, All Wi-Fi or a phone hotspot.
- Shared phone pairing links and independent saved assignments for LAN, All Wi-Fi and Hotspot.
- Guided phone connection help, selected-network Wi-Fi sharing and recovery after a stalled local connection.
- Numpad 1–9 follows the Cameras, Scenes or Backgrounds tab; 0 shows standby.
- Adjustable live transitions and a customizable standby screen.
- 1280 × 720 landscape virtual-camera output for applications such as Facebook Live.
- Phone-camera zoom when the browser supports it, with digital-zoom fallback.
- Phone preview, program zoom, and configurable capture quality.
- Startup screen showing completed preparation steps and rotating tips.

This is a prototype. Physical phone/browser behavior, performance, and actual
broadcast continuity should be tested before relying on it for a live event.
Phone-to-laptop video is designed to stay on the local network; broadcasting
to Facebook requires internet access.

## Live audio and broadcast information

Live Mode includes an independent multitrack software mix, church processing
presets, laptop headphone monitoring and audio mixing/listening in the approved
Streaming / Live remote. Physical mixer controls remain separate. The working
Facebook microphone route currently uses an installed virtual cable such as
VB-CABLE; see [audio operation and tests](AUDIO_LIVE_TEST_GUIDE.md).

Custom audio-driver development has stopped. Setup offers the original standard
VB-CABLE installer with VB-Audio credit, donationware information, licensing links
and a skip option. Existing installations are preserved. See
[VB-CABLE setup and distribution](VBCABLE_SETUP.md).

Choose a paired **Phone microphone** in the mixer to use one fixed phone's audio.
On that phone, tap **Enable microphone for Studio** and grant permission. Switching
visual cameras keeps that microphone selected. EQ, compressor, gate and FX preset
names persist on the laptop and Streaming / Live remote, with manual edits marked.
Headphone **0 dB** and phone **100% reference** remove local listening attenuation
without changing Facebook volume.

Facebook Live & Monitoring offers an optional embedded Chromium browser, Chrome or the default browser. Advanced settings can read authorized Facebook statistics and recent
comments through a protected Meta API connection. Connecting your own permitted
Live Video ID and token is still required; unavailable metrics remain labelled.
See [Facebook setup and limitations](FACEBOOK_LIVE_SETUP.md).

## Wi-Fi sharing and Second Screen

**Settings > Camera settings > Share Wi-Fi** shows a local QR code for joining
Wi-Fi before phone pairing. It uses the connected Windows Wi-Fi profile when
available. On Ethernet, choose the router's saved Wi-Fi profile or enter its
SSID/password manually. Windows may restrict saved password access; manual entry
still works. The dialog clears its details and QR when closed. Sharing does not
create a mobile hotspot or change the laptop's Ethernet configuration.

The display output is labelled **Second Screen** for TVs, projectors and LED
walls. Use **Show screen / Stop screen** and the existing output target controls.
Saved scenes, remote pairing and output settings retain their existing IDs.

## Live controls and scenes

The top **Live** toolbar follows the published source, independently of the item
prepared in Preview or the open workspace. Camera sources show capture settings;
background videos show Fit/Fill and play continuously; Media videos/music show
transport, seek, Loop, Mute and audio routing. Images, colors,
scenes, presentations, Scripture, lyrics, announcements and standby expose their
own controls. Use the Live selector for sources in mixed scenes or separate outputs.
Phone & Tablet Control and the output mode/target selectors remain visible.

In **Backgrounds → Images → Add image**, select individual PNG, JPG/JPEG or WebP
files. They appear in the background library without importing their entire folder
or changing Live. Originals and the separate Media library are preserved.

In **Scenes → New scene / Edit**, camera layers now use **Camera mode →
Landscape / Portrait**, with borders that follow the panel shape. For a prepared
two-panel layout, choose **Main + portrait camera · Torn Paper** under **Layout**,
then choose a source for each panel. Save the scene and Take Live when ready.

## Announcements

Open **Announcements** in any workspace. Six type buttons provide scrolling text,
speaker lower thirds, static messages, countdowns, images/logos and silent video.
Configured types share a green highlight, with separate Playing/Paused labels and
an outline for the editing selection. Each type remembers its own draft.
Countdowns include timer presets, pause/reset and five animated artistic number
styles with matching backgrounds or transparent numbers-only display.
Images and silent videos can use Backgrounds or a local file picker. Each type's
settings sit below its editor, with playback controls below the live monitor.
See the [announcement controls and test guide](ANNOUNCEMENTS_TEST_GUIDE.md).

## Media playback

Videos keep their audio and timeline running when a camera, image or scene goes
live. Selecting and taking the same video live again returns to its current position.
Pause, Stop and Restart remain explicit. Media numpad 1–9 follows the first nine
visible thumbnails in the arranged/filtered order, shown as N1–N9.

Twelve sound pads below Media volume trigger effects alongside music/video. Pads
1 and 2 contain Door knock and Telephone ring. Right-click to load a file, rename,
adjust volume/loop, stop, delete or restore a sample. Each pad stops the previous
effect immediately; music and video continue. Stop all stops only effects.
Assignments and imported offline copies are retained. The bundled sounds are
matching recordings from the owner's cleared Mixcraft library used by Bible Race.

**Media**, between **Sermon** and **Live**, has a dedicated video, music and image
library. Add files or folders. Select a video or image, then **Take live**.
For music, select a track and press **Play** directly. Music continues when
backgrounds, scenes or cameras change. Play, pause, stop, restart, seek, loop, mute,
volume and audio destination controls are beside the library. Thumbnail sizes
and drag arrangements are remembered. Existing imported media remains available.
Completed imports appear immediately. The footer shows the current file, processing
step, measured progress and elapsed seconds; cancellation retains finished files.
Video quality defaults to **Original · up to 8K**, preserving the source without
re-encoding. Playback depends on the Windows codecs and hardware. Choose a
**4K** or **1080p playback copy** for compatibility, and **Apply to selected** to
prepare an existing video. Existing live output stays unchanged until Take live.
MP3 songs are copied directly; the optional FFmpeg decoder prepares compatible
video and AAC audio copies when needed. PowerPoint slide renders remain in
Sermon and are excluded from Backgrounds. See the
[Media workflow and tests](MEDIA_MODE_TEST_GUIDE.md).

## Song Mode

**Sermon → Notes** turns typed or pasted notes into a saved slide deck. A blank
line starts a new slide. Short headings, `Theme:`, numbered main points and
indented/bulleted subpoints receive automatic formatting. Click a slide or use
Previous/Next to show it live. **Text style…** applies fonts, sizes, colors and
other text settings immediately to live Notes slides. Optional live text editing,
scene presentation panels and local Sermon backups are supported. See the
[Notes workflow](SERMON_MODE_TEST_GUIDE.md).

The upper workspace has **Preview** on the left and **Live** on the right.
**Cameras / Scenes / Backgrounds** fill the right side in Song and Sermon modes.
The Size control offers Large (the original two columns), Medium, Small and List;
the choice is remembered across the three tabs. Previewing
a source leaves the live output unchanged. **Instant camera switching** preserves
direct switching; turn it off to prepare cameras before **Take Live**. The main
window opens maximized every time.

The **Sermon** workspace includes offline NIV, CEBOCB and TCB, categorized book
navigation, reference/keyword search, verse ranges, immediate Scripture display,
persistent Verse Lists, Scripture styles/presets, scene panels, PowerPoint/image/PDF
import, offline OCR and detected-reference Preview controls. Clicking a slide or
using Previous / Next updates live output immediately, like lyrics. Native PowerPoint
playback preserves original click-triggered builds and slide transitions through
Windows GPU capture; installed Microsoft PowerPoint is required. A separate
animated-video option follows recorded timings. Background and scene changes
still use Take Live. The existing virtual camera and Second Screen pipeline are retained. Private Bible datasets and imported sermon materials
are not included in public builds. Read the [operator test guide](SERMON_MODE_TEST_GUIDE.md)
and [Bible source audit](SERMON_FOUNDATION.md).
The complete Song workspace includes searchable offline lyrics, automatic section
recognition while pasting, song editing, drag arrangements and worship setlists.
Artist is optional; title is required. Previous / Next changes the live lyrics
immediately. At the last page, Next continues to the following setlist entry.
Up / Down navigates sections; Left / Right or < / > navigates pages.

**⚙ Lyrics settings** saves typography, outline, shadow, opacity, alignment, line
spacing and custom text position. Drag positioning is optional. Facebook and LED
may use different styles and line counts while sharing one lyric progression.
Lyrics / Live and Settings share the same output, position and **Lyrics area**
controls. Choose **Whole screen** or a scene panel; **Place lyrics here** assigns
the selected panel without replacing its video. The settings preview shows the
current composition and live lyrics. Position changes apply immediately; Apply
style commits appearance changes. Prepared scene destinations require Take Live.
The labeled **⚙ Lyrics settings** button sits directly below **Lyrics area**.

**Scenes** provides nine editable panel layouts and a large layer editor for cameras,
images, videos, colors and static text. Empty panels say **Choose source**. Click a
panel, or **+ Layer**, to open the visual source picker. Right-click or use **Menu**
for framing, visibility, locking and
saving. Double-click opens the full editor. **Edit layout** enables drag/resize
and starts disabled. Temporary changes require **Take Live** and never overwrite
a saved scene. Use **Update saved scene**, **Save as new**, or **Reset Preview**
explicitly. Numpad keys follow the visible resource tab automatically: Cameras
selects cameras, Scenes publishes its numbered scenes, and Backgrounds publishes
the first nine favorites. Scene/background keys switch live immediately with the
footer's transition, while thumbnail clicks still prepare Preview. Star a
background and use **Favorite order** to choose its key. Numpad 0 remains targeted standby.
Transitions include cut, crossfade and fade through black; lyrics remain stable.
New media decodes before publication; failed or superseded loads leave Program
unchanged. Rapid switching continues from the currently blended picture.
Selecting a layer in the editor shows adjacent crop, rotation and reset controls.
Crop mode changes the edge handles to crop handles without moving the panel.
Both sets of controls stay synchronized. Reset framing clears crop/rotation/zoom;
Reset layer restores its editor-session baseline and can be undone.

**Backgrounds → Add folder** indexes supported files recursively, including
subfolders, and copies them into private offline storage. Add multiple folders,
filter by folder/type, mark favorites or locate missing files. Removing a folder
never deletes originals. Choose **Replace fullscreen visual** or **Replace scene
background only** before selecting a resource. Videos start muted. See
[scene controls and validation](SCENES_AND_BACKGROUNDS.md).

Backgrounds also recognizes WMV, AVI, MPG/MPEG, MOV, MKV and the other video
formats supported by the shared video decoder. A separately installed FFmpeg
prepares H.264/AAC MP4 playback copies in private storage. Originals, names and
folder associations are preserved; prepared copies are reused on Refresh.
The scan reports the current filename and elapsed conversion time and can be
cancelled without publishing anything or leaving partial playback files.
Use **Settings → Scenes & backgrounds → Video decoder…** to select an existing trusted ffmpeg.exe;
this setting is shared with Media. To obtain the optional separate
decoder, run `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Get-VideoDecoder.ps1`
from the Studio folder, then use **Refresh background library** in the same settings panel. The script verifies the download
checksum and preserves the decoder's own license/build notices. FFmpeg binaries
are excluded from public release packages. Without the decoder, the scan tells
you how many older videos need it instead of silently ignoring them.

**Backgrounds → Download** offers the public IOWO Drive library. Select videos,
review their combined size and download with progress and cancellation. Completed
files appear in the Downloaded backgrounds folder and play offline; downloads
never publish to Live. The bundled catalog contains the 111 complete videos
listed on December 11, 2026; an unfinished `.crdownload` upload is excluded.
New Drive uploads require an updated catalog. Check downloads refreshes local
download status. Internet access is required only while downloading.

If phone setup is missing or the Ethernet address changes, use **Set up phone
network** in the pairing warning, finish the certificate/firewall setup and click
**Check again**. This repairs phone networking without running the full installer.

Use **Standby…** in the footer, or Settings → General → Customize standby screen,
to change its title, subtitle, colors and text size. **Use Preview design** captures
a prepared image, muted video loop or scene. Inspect the draft before saving;
**Restore default** returns to the original standby. Lyrics remain independently controlled.

Use **Same output** to mirror the Facebook program, or **Separate outputs** with
Facebook, LED or Both targeting. Facebook retains the existing 1280 × 720 virtual
camera. Show LED on an extended Windows display; Escape closes the LED window.
HDMI/LED renders directly from original sources in Same and Separate Outputs.
**Settings → Display & outputs → TV rendering** defaults to Automatic: up to
1080p for cameras/moving video and native resolution, up to 4K, for still images.
Native retains full resolution for all content and requires more GPU capacity.
The TV uses a separate GPU-backed viewer; its readback and painting never wait
on Facebook's frame acknowledgement. Facebook retains its existing 1280 × 720
format. The layer properties report source and active TV
resolutions; low-resolution or heavily cropped sources still limit detail.
Fit with bars preserves each complete picture unless you explicitly crop a scene
layer or zoom a camera.

**Settings → Church account** supports Pastor and Area Overseer activation.
Passwords are never saved; device tokens use Windows current-user DPAPI.
Download online songs verifies the complete catalog before applying an atomic
SQLite update. Replaced local lyric versions are archived. Account workspaces
are private and restored when that account reconnects. Existing data migrates
to the first connected account without losing song or setlist IDs.

**Settings → Database & sync** synchronizes versioned setlists with an offline
outbox, stable retry IDs, deletion tombstones and visible conflict choices.
A lost acknowledgement can be retried without creating duplicate writes.
The app also checks the saved account and reconciles setlists once at startup;
a network failure keeps offline work available. Song downloads remain explicit.
Back up the SQLite database here. Songs may be submitted for private review and
queried for review status; failed submissions remain queued for explicit retry.

**Settings → Remote controllers** pairs three local browser remotes with QR
codes and laptop approval. Presentation controls songs and lyrics. Facebook and
LED remotes control only their respective visuals, using preview and Take Live;
independent visual control requires Separate outputs. Remotes remember their
approved role, show lightweight previews, and can be revoked on the laptop.
Use the same trusted local HTTPS certificate as camera phones. No internet is
needed for local camera or remote transport.

General settings include a setup guide and **Presentation Only** mode, which
stops broadcasting and phone capture while retaining lyrics, media and LED output.
Performance profiles set render targets from 10–30 FPS; Custom supports 5–30 FPS.
CPU/RAM figures describe the desktop host process. Camera dropped-frame counts
come from WebRTC. GPU utilization and unsupported phone battery telemetry show
as unavailable, rather than fabricated values.

Private lyrics, tokens, runtime assets and media remain in ignored `.state` or
`Lyrics` folders. They are never bundled into this public source repository.
See [SONG_MODE_VALIDATION.md](SONG_MODE_VALIDATION.md) and
[ARCHITECTURE.md](ARCHITECTURE.md) for verification and implementation boundaries.

## Build and setup

Windows 10 22H2 x64 or Windows 11 x64, Microsoft Edge WebView2 Runtime and PowerShell are targeted. The native IOWO virtual webcam still requires Windows 11. Windows 10 setup is a beta compatibility path without the IOWO virtual webcam. From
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

## Camera frames and sermon media

In Settings → Scenes & backgrounds choose the default frame style for new
camera layers (Soft Glow unless explicitly changed). Existing saved scenes keep
their original style. In Scene Editor → Layer Properties each camera has a
separate style, effect intensity, border color, feather or glow control, and
Reset camera frame. Border opacity can be set to zero using Transparent without
changing camera opacity. Brush Stroke and Paint Splash use independent stable
random patterns on each side. Torn Paper cuts away selected edges, with four
individual side checkboxes, All sides / None, and adjustable tear depth.
The scene background shows through the cutout; zero border opacity removes
the colored rim but not the torn shape.

Media has its own folder/file index, independent of Backgrounds.
Import media before a service. MP4 and WebM can play directly when WebView2
supports their codecs. For AVI, MPEG, MKV, MOV, WMV, FLV and other containers,
select a trusted separately installed ffmpeg.exe using Decoder (shared
with Backgrounds), choose 4K or 1080p quality, then Apply to selected.
Converted playback copies use H.264/AAC MP4; originals are retained.
An unsupported or failed import reports its status instead of taking a broken
file live.

For live sermon-video sound, first connect the Live audio mixer to a real
input, enable its approved virtual audio output (for example VB-CABLE), and
unmute the master. In Facebook select that virtual recording endpoint as the
microphone. The live video follows its own volume, mute and playback controls
and the existing broadcast master processing; Preview is silent. Test
play/pause, seek, mute, scene changes and the recorded broadcast sound before
using this in a service.

Full Media Studio starts the installed virtual camera automatically; Presentation
Only stops it. A failed or timed-out camera operation exposes the appropriate
retry button.

## Verification

After building, run `build\ProtocolTests.exe` and `build\BrowserTests.exe`.
Run `build\SongLibraryTests.exe` for offline database/import checks.
The network tests require the local network and certificate setup; see
`scripts\Test-Loopback.ps1` for the local simulated-phone test.

Local runtime data in `.state` includes pairing credentials and private HTTPS
keys. It is excluded from version control. Do not publish those files.

See [THIRD_PARTY_NOTICES.txt](THIRD_PARTY_NOTICES.txt) for dependency licenses.

### Scripture reference artwork

The Scripture Settings dialog includes Original, Elegant Ribbon, Glass Capsule,
Artistic Brush Stroke, Corner Brackets and Premium Gold Plaque. The five
transparent PNGs are separate image assets in `web/assets/scripture/`, named
`ribbon.png`, `glass.png`, `brush.png`, `corners.png` and `plaque.png`.
The original artwork is included in the web assets and is copied recursively to
the desktop rendering folder on startup.
No shapes are substituted for the artwork. If an image is missing, the
reference stays visible as plain text and the settings report the missing file.
The artwork uses fixed-proportion end slices and an expandable center;
reference width is measured for the actual book, verse range and translation.
Existing presets without reference artwork continue to use the original display.
The Area selector lists only visible scene panels; when no panel is selected,
existing whole-output/automatic rendering remains in effect internally.

## Church distribution installer

**Settings → System & updates** checks published stable GitHub Releases, downloads
the official installer with progress/cancellation and verifies GitHub's SHA-256
digest. Startup checks default on and run at most once per day; they show an
update badge without downloading or installing. **Install and restart** asks for
approval, waits for Studio to exit, backs up program/settings/database files and
opens the installer. Install after the live service. Existing local media stays
in place. A cancelled or failed installer restores previous program files.
See [release publishing instructions](DISTRIBUTION_SETUP.md#publishing-in-app-updates).
Older copies need one initial installation of a build containing this updater.

See [release packaging and first-run setup](DISTRIBUTION_SETUP.md). The package includes the authorized offline Bible database, not private song or account data. The Windows 10 webcam backend remains unimplemented.

## Startup tips

The splash displays 155 categorized tips in a shuffled order. Tips rotate every five seconds and Next tip advances manually. The introduction lasts up to 30 seconds from opening the splash, unless actual startup takes longer. Continue now is enabled only when Studio is ready. Actual loading progress is not artificially slowed. Smoke and integration tests bypass the optional introduction. The first-run wizard and daily support dialog open after entering Studio.

## Activation and renewal

Normal startup requires an existing IOWO activation or a locally verified external license. External codes are redeemed once online, with a signed expiry and device binding; subsequent launches validate locally. The protected record pins the server key received during authenticated HTTPS activation. Renewal can be entered from Settings > Church account. Existing IOWO activations remain valid offline; a definitive authorization rejection during online status checks blocks the next normal launch. Support reminders are restricted to non-admin IOWO users. Offline revocation is not immediate; local clock and machine checks are deterrents, not tamper-proof protection. Contact Pijeme Franco Walawala on Facebook Messenger for codes.
