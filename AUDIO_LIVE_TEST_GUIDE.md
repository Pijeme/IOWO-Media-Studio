# Using Live audio

1. Open the usual IOWO Media Studio desktop shortcut and choose **Live**.
2. Keep **ZOOM L-20 ASIO Driver** selected. Choose **Independent multitrack mix**
   for your broadcast mix, or **Hardware stereo master** for Master L/R.
   The cached channel list can appear while input is stopped.
3. Press **Start input**. Watch the real input meters while speaking into each
   microphone. The broadcast master and headphone output start muted.
4. Open **Routing / delay** (or Monitoring & Diagnostics → Configure routing).
   Set the broadcast output to **CABLE Input (VB-Audio Virtual Cable)**.
   Leave headphones unselected until the correct headphone device is connected.
   Save routing, then press **Enable selected outputs…** and confirm.
5. In Facebook Live Producer, retain **IOWO Virtual Camera** for video and choose
   **CABLE Output (VB-Audio Virtual Cable)** for the microphone. Check Facebook's
   preview audio meter before starting a live broadcast. Close duplicate browser
   microphone inputs to avoid mixing the same sound twice.
6. Unmute the IOWO broadcast master deliberately. Raise appropriate software
   channel/master faders from the conservative defaults while checking levels.
   **Master mute** is always available beside the compact stereo meter.
7. Save a named mixer profile. Switching Song, Sermon and Live leaves the active
   audio engine and settings running. Closing the app stops it; reopening restores
   settings but never automatically starts capture or playback.

Channel names are driver labels, not imported physical mixer custom names. Click
a strip name to rename it or assign a color/icon/group, map an input, hide it or
link a stereo pair. Drag strip headers to reorder. Hiding a channel does not mute
it. PFL affects headphones only. Double-click a fader for unity; numeric boxes
allow exact dB entry. Use **Expand mixer** for a larger console.

EQ, compressor, gate and FX buttons open editable controls. Processing starts
bypassed/off. Selecting a starting preset is an operator action that enables its
processing; adjust it for the actual microphone and room. The software cannot
undo preamp clipping or hardware processing already present in the USB signal.

For synchronization, use a private test broadcast with a visible clap. Adjust the
broadcast audio delay in small steps and check each phone angle. Queue latency,
browser buffering and phone latency differ. This is manual alignment, not
automatic lip synchronization.

# Announcements

Use **Announcements** beside the compact audio meter from any mode, or Live →
**Overlays & Announcements**. Choose text/ticker/lower third/countdown/image/video,
set its target and style, and check Preview. **Show / start** publishes it;
**Pause / resume** and **Hide / stop** do not move lyrics or Scripture.
Save presets for reuse. Layout editing is optional; drag the overlay or its
lower-right handle in Preview, then press Escape to leave editing. Draft edits
do not change a visible overlay until Show is pressed again.

# Recovery and checks

- Reconnect preserves channel settings and starts muted. It does not select a
  different microphone. Refresh Devices is read-only.
- Stop audio before opening an ASIO control panel or changing its settings.
  The app reads the current clock/buffer rather than forcing a hardware change.
- Routing changes close active outputs until you explicitly enable them again.
- The installed cable exposes its actual vendor endpoint names. If Windows asks
  for a restart after installation, finish other work and restart manually.
- The Facebook dashboard's timer is manual. Viewer and engagement data are not
  authorized; local FPS/bitrate are not Facebook transmission measurements.
- Record a diagnostic JSON through Monitoring & Diagnostics when needed. Reports
  contain settings/device metadata but no microphone recording or login tokens.

Automated offline checks: build with `scripts/Build.ps1 -SkipNative -Staged`, then
run `build/AudioDspTests.exe`, `build/AudioEngineTests.exe`, and
`build/SongStudioIntegration.exe --audio-only`. These use in-memory/simulated audio.
The hardware utilities have explicit approval flags and must not be added to an
unattended test run. See AUDIO_LIVE_NOTES.md for exact hardware-tested limits.
