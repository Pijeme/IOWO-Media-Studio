# Global scenes, backgrounds and interactive Preview

The main window opens maximized. The upper-left monitor is **Preview / Next**;
the upper-right monitor is **Live**. Cameras, Scenes and Backgrounds share the
same two-column resource panel. These resources are available in Song and Live;
Sermon retains its reserved extension point.

## Quick changes during a service

The toolbar uses one compact row: transitions, phone/tablet and output controls,
then Live source controls on the right. Background videos show **Fit**, **Fill screen** and **Always
looping**, without Play/Pause/Stop/Restart or a seek bar. A video used inside a
scene panel says **Fill frame** and keeps that panel's size and position.

**Fit** shows the whole source and may leave bars. **Fill screen** preserves the
video's proportions while cropping its edges to fill the output. These controls
also appear beneath Preview for videos, allowing framing before Take Live. Live
framing changes preserve the player/time and do not change a different prepared
Preview. Video backgrounds default to **Fill screen**. The background library
remembers an explicit framing choice for each file, including **Fit**.

Video backgrounds play and loop automatically. Media-mode videos and music keep
their normal playback, pause, seek, loop and audio controls.

In **Backgrounds → Download**, every video shows either a green **✓ Downloaded**
badge or **Not downloaded**. The footer counts both statuses. Completed downloads
refresh automatically; **Check downloads** rechecks local availability. Videos
already downloaded are excluded from selection.

Run the isolated 4:3 video/framing and responsive-toolbar checks with:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-Announcements.ps1 -VideoBackground
```

To check download indicators with a simulated catalogue and no actual downloads:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-Announcements.ps1 -DownloadIndicators
```

The top **Live** toolbar follows Program rather than the prepared Preview.
Phone & Tablet Control, Same/Separate output and the output target remain available.
The adjacent controls change for cameras, video/music, images, colors, scenes,
presentations, Scripture, lyrics, announcements or standby. In a mixed scene,
choose a live source from the selector. With Both targeted, each output's sources
are labeled separately. Capture changes affect the selected physical camera;
music routing and shared lyric/Scripture progression retain their existing behavior.

**Backgrounds → Images → Add image** opens a multi-file picker for PNG, JPG/JPEG
and WebP. Only selected files are indexed under Imported images. Refresh reuses
their cached copies; removing the Imported images registration leaves originals
and already-live scene media intact. Selecting a new image still prepares Preview;
Take Live publishes it.

1. Select a saved scene or background to prepare it in Preview. Cameras can
   continue switching immediately, or use the **Instant camera switching** checkbox
   to require Take Live for them too.
2. Single-click a Preview panel to open its visual source picker. Choose a camera,
   image, video, loop, color or static text. Source replacement keeps position, size, crop,
   opacity, rotation, border, corner radius and layout settings.
3. Prepare as many replacements as necessary. Right-click or use **Menu** for
   Fit, Fill, Crop / zoom, Hide, Lock, Reset framing and the full editor.
4. Press **Take Live** to publish to the selected Facebook, LED wall or Both
   target. In Same Output, the LED mirrors Facebook. The Live monitor's output
   selector can inspect either independent composition in Separate Outputs.

Double-click a layer to open its detailed editor. **Edit layout** enables dragging
and eight edge/corner resize handles in Preview; it is disabled initially. Locked
layers cannot be moved or replaced until unlocked. The Live monitor has no scene
selection, drag or replacement handlers; existing camera zoom remains available.

**Save…** offers explicit choices:

- **Update saved scene** changes the stored definition without changing Program.
- **Save as new scene** creates a separate definition.
- **Reset Preview** restores the saved baseline, including after full editor work.
- **Take Live** can publish a temporary composition without saving it.

Dynamic lyrics retain the same song, arrangement, page and visibility throughout
visual preparation and publication. Clear Lyrics affects lyrics alone. Physical
phone zoom is global for that camera; scene-layer crop and digital zoom are local
to the composition.

## Scene editor and management

New Scene / Edit opens layers on the left, a 16:9 canvas in the center and the
selected layer's properties on the right. Presets: single panel, two panels,
three panels, main plus two, four-panel grid, picture-in-picture, six-panel grid,
nine-panel grid and custom. Every layout remains editable. Empty panels show
Choose source rather than automatically assigning unavailable cameras. Click
the canvas panel to choose its source; + Layer opens the same picker for adding
a new layer. Source selection does not publish or save the scene automatically.
Selecting a layout updates the editor immediately; Undo restores the previous layout.
Choose foreground or scene-background role explicitly for background-only changes.

**Main + portrait camera · Torn Paper** adds two panels: a main picture on the
left and a full-height portrait camera on the right. Select each panel and choose
its source. The camera's torn left edge forms the divider; the other three sides
remain straight. Choose a new camera without losing the preset's portrait shape
or frame. Edit Tear depth, Border color or Torn sides to customize the divider.

Supported sources are cameras, PNG/JPEG/WebP images, compatible MP4/WebM videos,
solid colors and static text. Properties include normalized position/size, aspect
locking, opacity, crop, fit/fill, digital zoom, rotation, borders, rounded corners,
text formatting, visibility and locking. Layers can be duplicated, removed and
reordered. Undo/Redo, safe areas, center/edge/adjacent/equal-spacing snapping and
reset are available. Hold Alt while dragging to bypass snapping.

Selecting a visual layer reveals a floating toolbar beside it: Move / resize,
Crop, Reset framing and Reset layer. Camera layers offer **Camera mode**:
**Landscape** makes a 16:9 panel and **Portrait** makes a 9:16 panel. The border,
torn-paper cutout and other frame styles follow the panel automatically. Portrait
keeps the source upright and fills the tall panel with a centered crop. Adjust
Crop / zoom for framing. These modes also appear in the right-hand properties.
Other layer types retain rotate left/right and exact-angle controls.
Crop mode turns the eight handles yellow. Drag them to crop the source while
retaining the panel's position and dimensions, or enter the four crop percentages.
These controls and the right-hand properties stay synchronized. Locked layers
remain protected. Reset framing clears crop/rotation/digital zoom and restores Fit.
Reset layer restores all properties of that layer to when the editor opened or
was last saved; newly created layers retain their creation baseline. Both actions
remain undoable and do not publish to Program.
Move / resize remains the default. Use it to return to normal corner/edge resizing
after cropping; cropping never removes the resizing controls.

Video controls include play, pause, restart, seek, loop and mute. Editor/Preview
playback is isolated from Program. Background videos start muted. Explicitly
unmuting a live video plays local laptop audio; this does not add a virtual
microphone or alter the existing Facebook audio input.

The Scenes **More…** menu provides duplicate, rename, confirmed deletion, move
up/down, presets, shortcut assignment, import and export. The selected resource
tab automatically owns numpad 1–9. In **Scenes**, keys publish immediately using
the footer transition. Explicit scene key assignments take priority; other scenes
fill remaining keys in their saved order. Thumbnail clicks still prepare Preview.
Numpad 0 sends standby to the selected output. Camera keys follow the instant-switch checkbox.

In **Backgrounds**, keys publish the first nine starred favorites, respecting
Replace fullscreen visual / Replace scene background only. **Favorite order**
lets you move favorites up or down; N1–N9 badges show their current assignment.
The Favorites category sorts by this priority. Scene/background keys honor Same
Output and Separate Outputs with Facebook, LED or Both targeting. Editing fields
and open dialogs suspend these shortcuts.

Use the footer's **Transition** and duration controls for crossfade (default
250 ms), fade through black or cut. New video/image sources become live only
after decoding. While loading, the current picture continues; failure keeps it
on air. A newer camera, scene, background or standby choice cancels an older
pending switch. Repeated active choices retain playback. Rapid switches continue
from the current fade rather than jumping to its unfinished destination.

Scene files contain definitions and media/camera references, not bundled media,
passwords, tokens or private paths. Importing creates a new ID and removes shortcut
conflicts. Check unavailable camera/media placeholders and replace those sources
before publishing on another computer.

## Lyrics inside a panel or across the whole screen

Use **Place lyrics here** in the source picker, Preview menu or Scene Editor to
assign the selected panel as the lyric area. Its video/image remains a separate
source. All positioning and styling stay in **Lyrics / Live** and **⚙ Lyrics
settings**, also accessible through Settings → Lyrics & presentation.

Both locations share the same lyric output target, area selector, position preset
and horizontal/vertical percentages. **Whole screen** returns lyrics to the entire
output; selecting Upper two lines places them at the top across a PIP scene while
both videos keep playing. A missing or hidden destination panel falls back to
Whole screen. Same Output mirrors Facebook and disables conflicting lyric targets.
Separate Outputs retains independent areas and formatting with one lyric cursor.

Area assignments made while preparing a scene stay in the editor/Preview draft
until Take Live. A visible scope label identifies that draft. Saved scenes retain
their panel references; Save as New remaps those references to the new layer IDs.
Scene source changes never advance or clear the song. Position controls apply
immediately to the selected lyric output(s), matching the existing quick-control
behavior; the Apply style button commits font and appearance changes.

The settings preview displays the prepared composition when one is selected,
otherwise the selected output's live composition. It includes actual images,
playing video backgrounds, cameras and PIP, with the current lyric cursor. Sample
text appears only in this settings preview if lyrics are clear. Appearance changes
can be inspected here before Apply style; preview audio stays muted.

## Background folders

Use **Backgrounds → Add folder**. All compatible files in subfolders are indexed
with progress and cancellation. Multiple folders, configured roots, favorites,
recently published items and selected backgrounds are remembered. Search, media
categories, folder filters and sorting narrow the list. A video's badge switches
its library default between Video and Loop.

Choose an application option before selecting a thumbnail:

- **Replace fullscreen visual** replaces the prepared visual composition.
- **Replace scene background only** replaces the explicitly marked background
  layer, or inserts one behind the foreground layers if none is marked.

Refresh discovers new files and marks missing cached media. Locate can replace a
missing or undecodable resource. Offline copies keep imported media usable if
the original drive is unavailable. Removing a folder removes library membership
only; original files and already-live media remain intact. Folder scans are
limited to 2,000 unique assets per workspace and 512 MB per file; unavailable
files are skipped. Actual video codec compatibility depends on WebView2.

## HDMI / TV quality

Show LED renders from the original media for both Same and Separate Outputs.
Settings → Display & outputs → **TV rendering** defaults to **Automatic**: cameras
and moving video render at up to 1920 × 1080, while stills retain the display's
native 16:9 resolution, up to 3840 × 2160. **Native** uses full resolution for all
content, with greater GPU requirements. The HDMI mode itself stays unchanged. Facebook's
virtual camera remains 1280 × 720. Imported files are copied without recompression;
small thumbnails are never used as the live source. Native display drawing avoids
an intermediate 720p frame and the application opts into per-monitor DPI awareness.

Rendering targets approximately 30 FPS through 1080p and 15 FPS above 1080p;
performance profiles can lower that. The layer properties display decoded source
and active TV dimensions, and indicate when the source is being enlarged. A
low-resolution, heavily compressed, cropped or zoomed source still limits detail.
The selected Windows display resolution is the available output resolution; the
application does not change the operating system's HDMI mode.

Moving video and camera frames use lighter smoothing; static images keep
high-quality smoothing. Read-only views reuse compatible Program video decoders;
the editor keeps its own transport. LED pixel readback runs in a browser worker;
the TV has its own UI thread and GPU-backed canvas. No GDI enlargement or RGBA/BGRA
conversion remains in the production TV path. Independent acknowledgements and
one-frame handoffs prevent a slow TV from holding Facebook or accumulating delay.

The HDMI regression test uses the production DPI manifest: a scaled logical
720p display on this laptop is physically 4K. Before the fix, enabling it reduced
published camera/video frames from about 29 to 11 FPS. Afterward, the physical
test measured about 29 FPS on the laptop, 28.5 FPS for TV camera motion and
26.8 FPS for TV moving video. These are synthetic local sources; physical phone
and source-codec workloads can differ. Actual GPU-viewer pixel checks also verify
one-pixel 4K still detail, RGBA colors, separate targeting and stop/reopen/Escape.

## Custom standby

Open **Standby…** in the footer, or Settings → General → Customize standby screen.
Change the title, subtitle, colors, size and optional keyboard hint. For an image,
video loop or multi-layer design, prepare it in Preview then choose **Use Preview
design**. Videos are muted and loop automatically. **Solid color background**
removes the captured design. Inspect changes in the settings preview before Save;
closing the dialog leaves the saved screen unchanged. Save updates standby,
including any output already showing it. Numpad 0 displays it on the selected
target. **Restore default** returns to the original design. Standby does not clear
or advance lyrics; use Clear Lyrics separately when needed.

## Validation

The Windows build and the following automated checks passed for this upgrade:

- Media catalog: nested folders, content deduplication, locked files, small
  thumbnails, cancellation, repeat scans and original file preservation.
- Actual desktop/WebView bridge: Add Folder, second-folder preservation, source
  menu refresh, canceled picker, confirmed/canceled removal and immediate UI refresh.
- Preview: property-preserving multi-source changes, real pointer single/double
  clicks, right-click/touch menus and opt-in dragging without Program mutation.
- Output safety: LED-only publication, Both publication, independent monitoring,
  targeted standby, unchanged lyric progression, explicit saves, temporary Takes,
  Save as New and reset after editor changes.
- Scene compositor: nine presets, alpha blending, rotated resize, snapping,
  undo/redo, media playback isolation, safe export and SQLite/reload persistence.
- Existing browser layout/zoom/lyrics checks at 984×600, 1024×640, 1280×720 and
  1600×900; existing presentation/Facebook/LED remotes and production splash startup.
- Two local WebRTC sender browsers retained their exact peer connections while
  preparing and publishing multi-camera scenes and replacing sources.
- Source-neutral panel selection, add/replace popup, lyric-area synchronization,
  panel clipping, whole-screen fallback, two-way position synchronization, and
  actual background video inside the lyric-settings preview.
- Actual crop-handle dragging, synchronized crop/rotation properties, undoable
  layer reset, and original one-pixel 4K detail through Same/Separate composition,
  the shared buffer and the native HDMI bitmap; Facebook dimensions stay unchanged.
- Tab-driven native numpad messages, immediate scene/favorite publication, nine
  ordered favorite keys, target isolation and custom standby persistence.
- Actual decoded-video readiness, superseded loading, repeated active choices,
  read-only decoder reuse, editor isolation and rapid crossfade continuity.

Build with `scripts/Build.ps1 -SkipNative`. Run `build/MediaCatalogTests.exe`,
`build/SongStudioIntegration.exe`, `build/BrowserTests.exe`,
`scripts/Test-Loopback.ps1 -Two`, `scripts/Test-Loopback.ps1 -RemoteBrowser`, and
`tests/Test-SplashLaunch.ps1`. Run loopback tests sequentially because they share
a short-lived test certificate file. Tests use isolated local data and original
fixtures. Screenshots: `build/global-background-library.png` and
`build/global-scene-editor.png`.

Run `build/HdmiOutputTests.exe --physical` with an extended TV connected to compare
LED on/off performance and inspect the actual viewer's pixels. This briefly shows
original moving test sources and color patterns, then closes the test output.

Physical iPhone/Safari/Oppo behavior, an actual LED display and a Facebook
broadcast still require testing on those devices. The existing Windows virtual
camera configuration is preserved. This change does not implement Sermon Mode,
an audio mixer, alternate broadcast orientations or a virtual microphone.
