# Using Live audio

1. Open IOWO Media Studio and choose **Live**.
2. Choose **ZOOM L-20 ASIO Driver** (or another supported recording device).
   Choosing a source connects it and prepares the supported virtual-cable route.
   To reconnect the remembered source, press **Connect audio**. Opening the app
   alone does not start input or playback.
3. Watch the channel and broadcast-master meters. Mixer settings holds input
   mode, recovery, detailed routing, profile management and channel filters.
4. In Facebook Live Producer, choose **IOWO Virtual Camera** for video and
   **CABLE Output (VB-Audio Virtual Cable)** for the microphone. Check its audio
   preview meter before broadcasting. The Windows microphone still uses its
   real vendor name; a custom IOWO driver is not installed.
5. Use banks **1?8**, **9?16**, etc. for larger faders. The master stays visible.
   Changing faders does not rearrange channels. To reorder, enable **Arrange**
   and drag a channel's dedicated handle. Include important channels in Custom
   through their channel settings.
6. Save a named mix under **Mixer settings**. Settings and processing persist
   while switching Song, Sermon and Live. The physical church speaker mix and
   L-20 hardware faders/EQ/monitor A?F are not controlled by these faders.

Status information and notifications are in the footer. Click its status summary
for FPS, shortcut state, camera status and detailed input information.

# Streaming / Live remote

Use the existing Facebook remote pairing, now named **Streaming / Live** in
Settings ? Remote controllers. Existing approved Facebook remote tokens work;
there is no separate audio remote or second pairing step. New requests explicitly
state that this role includes Facebook visuals, broadcast audio and listening.
Presentation and LED remotes cannot control or listen to broadcast audio.

The remote has **Visuals** and **Audio mixer** tabs. Its audio controls change the
laptop's authoritative software mix: channel volume, mute, pan, EQ/compressor/gate,
master volume/mute, and broadcast delay (0?3000 ms). Laptop changes return to the
phone. No physical mixer gain, fader or monitor output is modified.

Tap **Listen to live mix** and use headphones. **My listening volume** changes
only that phone's playback. It does not change Facebook volume. The laptop has
its own **Listen** button and listening-volume slider in the master strip.
Listening is off until requested. Use Stop listening to end that monitor stream.
Laptop listening uses the Windows default playback device; a recognized mixer or
virtual-cable return is blocked. Select laptop headphones/speakers in Windows first.

Monitoring carries only the processed, delayed stereo broadcast mix over local
TLS WebSockets, with a bounded PCM queue and browser AudioWorklet resampling.
There is no internet relay and no raw multitrack phone stream. Stereo PCM uses
about 1.54 Mbps per listener at 48 kHz, plus network overhead. A maximum of six
listeners is supported. Slow clients drop queued stale audio or disconnect.
This is broadcast monitoring, not a musicians' low-latency in-ear system.

Delay affects the broadcast bus and the monitored copy. Check synchronization in
Facebook's preview; phone listening latency and the visual remote's periodically
refreshed thumbnail are not a synchronized A/V reference. Automatic lip-sync is
not claimed.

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
Run `scripts/Test-Loopback.ps1 -AudioRemote` for actual browser/native remote
control and stereo network-transport checks using simulation only. The phone
decoder/resampler is also tested in memory without opening speakers.
The hardware utilities have explicit approval flags and must not be added to an
unattended test run. See AUDIO_LIVE_NOTES.md for exact hardware-tested limits.
