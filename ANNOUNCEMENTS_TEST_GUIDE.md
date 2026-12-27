# Announcements

Open **Announcements** beside Standby in any workspace. The six type buttons sit
below **Announcement / Saved Announcements**. Each type keeps its own
draft, including placement, styling and output target.

Each type's settings are directly below its content fields on the left. Only the
controls relevant to that type are shown. Play, Pause/Resume, Stop, Save and the
countdown Reset timer are directly below the live monitor on the right. The
monitor and transport remain visible while scrolling through the editing fields.

- Green means content is configured or the type is on screen. All six types use
  the same green. The label distinguishes **Configured**, **Playing** and **Paused**.
- A light outline identifies the type selected for editing.
- Multiple types and saved presets may be on screen together. Open
  **Saved Announcements → On-screen announcements** to control individual presets.
- **Stop** removes the selected announcement. Configured content remains green.
  **Stop all announcements** is available in Saved Announcements.
- Closing the window keeps live announcements running. Restarting the app restores
  local drafts without automatically putting them on air. Explicit **Save** stores
  a reusable preset in the existing native preset library.

## Controls

**Scrolling:** Enter announcement text. Speed and direction are in its inline settings.

**Lower Third:** Enter a speaker name and subtitle/role. Both update while playing.

**Static Text:** Enter a message and optional subtitle. Explicit line breaks are
supported. Text and subtitle edits update the running announcement.

**Interactive placement — Lower Third, Static Text and Image / Logo:** Drag the
outlined object directly in the announcement monitor to move it. Drag a corner
or edge handle to resize. Image proportions are preserved; resizing a text box
vertically scales its text too. Clicking another visible announcement selects
that object. Arrow keys move the selected object; hold Shift for larger steps.
Escape during a drag cancels that drag without closing Announcements.

A stopped item appears with an amber **PREVIEW · not live** badge and dashed
outline. Editing it does not publish it; press Play to show it on output. A playing
item uses green handles and changes position/size live while keeping its running
or paused state. Save keeps the edited preset. Selection handles are local to this
editor and never appear in the broadcast output. These three types no longer show
numeric position/size fields, placement shortcuts or the separate layout editor.

**Countdown:** Enter an optional label, then minutes and seconds, or use 3m, 5m,
10m or 15m. Choose **Number style** or a visual thumbnail:

- **Classic Flip:** Ivory split-flap number images with a mechanical flip.
- **Royal Gold:** Ornamental gold number images with a soft pulse transition.
- **Neon Sapphire:** Blue glass number images with a sliding transition.
- **Rose Marble:** Ivory marble and rose-gold numbers with a soft bloom transition.
- **Living Emerald:** Emerald and gold number images with a gentle rise transition.

Each artistic style uses a transparent image atlas containing digits 0–9 and a
matching background. All countdowns fill the whole output, including older saved
presets. Numbers scale for the full-screen composition. Other announcement types
keep their existing position and size controls. Turn **Show matching background** off to show the numbers
over your live picture without a rectangle. Clear the optional label for digits
only. **Number animation → Still numbers** disables the decorative transitions;
the timer continues counting. Changing these choices while playing preserves the
running time. Pause settles the current number and freezes the clock.

**Plain text** retains the original font/color controls and the optional
**Countdown artwork → Service · navy, teal & gold** background. The earlier
plain-text and Service presets remain compatible.

Timer digits and the label are drawn by the app over the selected artwork.
The display stops at 0:00. Pause freezes the timer while keeping it visible.
Reset timer uses the selected duration and retains the current playing/paused
state. Changing the duration does not restart a running timer until Reset or Play.

**Image / Logo and Silent Video:** Choose from Backgrounds or use **Choose local
file…**. Importing selects the file for that type; press Play to put it on screen.
Images use the interactive monitor for placement. Silent videos retain the five
placement shortcuts and exact percentages in their inline settings. Silent videos
loop and remain muted, including when resumed. Pause freezes their playback.

The inline settings retain typography, colors, opacity, output routing, duration,
and animation. Scrolling and Silent Video retain exact position/size and the
**Edit layout in Preview** controls. Their expandable **Placement preview**, and
the full-screen **Countdown preview**, remain available below the settings.
The right monitor shows the actual program, with a local editing preview for a
stopped interactive item. Apply typography/appearance changes with Play;
interactive position/size changes apply immediately to a running announcement.

## Automated checks

Run from the project directory:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-Announcements.ps1
```

Requires the existing WebView2 SDK/runtime, .NET Framework compiler, and local
FFmpeg (or specify `-FfmpegPath`). The test uses an isolated browser profile under
`build`, generated silent video, and a mock native bridge. It exercises the real
Studio controls and canvas renderer, including independent drafts, type states,
timer reset/pause/zero, silent video pause/resume, routing, automatic hiding, and a
full page restart. The mock bridge covers import-response selection and saved
preset responses; it does not open the Windows file picker or use personal data.
The test writes `build/announcement-countdown-preview.png`,
`build/countdown-style-gallery.png` and JSON check results under `build`.
Artistic-style checks compare animated and still frames, verify transparent
backgrounds, and verify style/background/animation persistence through restart.
Interactive monitor checks use real browser mouse input, covering off-air edits,
live drag/resize, image proportions, text scaling, pause preservation, Escape
cancellation, pointer capture beyond the canvas, bounds and selection of another
visible overlay. They also check local draft persistence and broadcast isolation.

## Desktop smoke check

1. Start the rebuilt application through Launch.cmd. If already running, close
   and reopen it to load the new frontend assets and native import command.
2. Configure each type and switch between them. Reopen Announcements and confirm
   all configured types stay green, with the selected type outlined.
3. Play scrolling text and a lower third together. Edit the speaker and role while
   live, pause the scrolling text, and stop each independently.
4. Play an artwork countdown, pause it, reset it, resume it, and reset while
   running. Check that the label and timer stay legible in the intended layout.
5. Import one local PNG/JPG/WebP and one supported video using Choose local file.
   Confirm that each is added to Backgrounds, selected for its announcement, and
   displayed only after Play. Cancel the picker and confirm the old selection stays.
6. Try the media placement shortcuts. Verify video has no sound, pauses, resumes,
   and loops. A missing file should prompt for a replacement before Play.
7. In separate output mode, test Facebook, Second Screen and Both. Confirm with
   the physical Second Screen and virtual camera, including the countdown artwork.
8. Save a named preset, restart the app, reopen it from Saved Announcements, and
   check its artwork/media/settings. Confirm that no announcements start on air
   simply because the app was restarted.
