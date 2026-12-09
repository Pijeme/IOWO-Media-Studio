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

Tap **Listen to live mix** on the phone. **My listening volume** changes only
that phone's playback and never Facebook volume.

On the laptop, choose your **Headphone device** under **Routing / delay**, then
use **Headphones: On/Off** and **Headphone Volume** in the master strip. This is
the only laptop monitoring switch. It uses the selected endpoint directly; it
does not require the Windows default device or local network server. PFL changes
this laptop monitor to the selected channel(s), without changing Facebook or the
phone's final-mix monitor. Turning headphones off never mutes Facebook.

There is no separate Headphone mute checkbox or second laptop volume. Mixer and
virtual-cable return endpoints are blocked as headphone destinations. Listening
starts off; reconnecting a source does not start headphone playback.

Phone monitoring carries the processed, delayed stereo broadcast mix over local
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

## Simpler controls and church presets — 7 December 2026

- Channel **Mute** is the only operator on/off switch. Input-mode eligibility is
  automatic; L-20 Master L/R stay excluded in the independent mix to avoid doubling
  audio. Legacy disabled ordinary channels migrate to visibly muted channels.
- **Apply routing** replaces separate Save and Enable buttons. It applies the
  broadcast route while headphone playback stays under its own On/Off switch.
- Shared effect returns are under master **FX**; channel FX windows contain sends.
- Click **EQ**, **Comp** or **Gate** and choose a **Church starting preset**:
  pastor/sermon, lectern, headset/lapel, worship vocals, choir/congregation,
  instruments, worship playback, or gentle broadcast master. The same presets
  are in the existing Streaming / Live remote. Presets are editable starting
  points and do not change faders, physical mixer settings or other processors.
- A headphone-device failure closes that monitor without muting the broadcast.

Custom driver work is stopped. Use standard VB-CABLE; see
[VBCABLE_SETUP.md](VBCABLE_SETUP.md) for the optional installer and licensing notice.

## Phone microphone and listening reference

1. Pair the phone normally. Choose its **Phone microphone** entry in Live > Audio
   Mixer. The input connects immediately; no physical mixer driver is opened.
2. On that phone, tap **Enable microphone for Studio** and allow access. Confirm
   its channel and master meters. Switching camera pictures keeps this mic fixed.
   Stopping audio or choosing another input releases the mic. After a phone
   reconnects, tap Enable again. Video stays on its existing connection.
3. Use headphones for monitoring, especially when capturing a phone microphone,
   to prevent sound from the laptop speaker returning into the microphone.
4. If laptop headphones are too quiet, check the saved headphone dB attenuation.
   The **0 dB** button restores full software monitoring level, only when clicked.
   It neither starts headphones nor changes Facebook audio. Start listening at a
   comfortable level. Phone **100% reference** is also local to that listener.
5. Choose EQ/Comp/Gate/FX presets. Reopen each dialog: its name stays selected;
   manual parameter edits retain the name followed by **(modified)**. Save/load a
   profile and check again. Channel FX presets change sends only; master FX
   presets change returns/delay only. Set both for audible effects.
6. Select **CABLE Output** in Facebook. Check sound in a private live test and
   adjust broadcast delay using a visible clap. Phone/network buffering adds
   latency; fixed automatic lip synchronization is not provided.
7. The lower-left **Standby** button opens customization. Save does not switch
   sources; **Save & show standby** does. **Numpad 0** still switches directly.

Automated checks cover actual local TLS transport with synthetic phones and audio,
source/session rejection, microphone consent and cancellation using browser mocks,
plus the native mixer. They do not substitute for real iPhone/Android testing.
## Compact mixer and stronger effects

Select a channel by clicking its name. The side panel provides Input (trim and
pan), EQ, compressor, gate and FX controls. Click Broadcast Master to edit
master processing. Full controls opens the detailed processor; drag the rotary
knob up/down, use arrow keys or a focused mouse wheel, or double-click to enter
an exact value. Shift while dragging gives finer adjustment.

Existing profiles keep their saved settings. Re-select the updated worship
vocal send and master worship ambience presets for a stronger effect, or use
Deep hall. The new stereo reverb has adjustable decay and damping. Choose
Voice — clarity / strong for more pronounced EQ and compression, and adjust
threshold to actual input level. Keep the limiter enabled. Gain reduction
meters show compression before makeup gain.

Sermon Media has its own stereo meter, fader and mute next to Broadcast Master.
It controls routed live video audio before the master processors; microphone
levels are independent. The master fader/mute still controls the complete mix.

## All channels and sermon media routing

All channels are shown by default; individual banks and Custom remain available. Click any part of a channel to select it for processing. Use ORG for channel names, assignment, color, grouping, polarity, stereo linking and reset. The previous organization dialog is now inline. Hardware-style faders use rectangular caps and scale marks.

Sermon Media includes Stop (pause and rewind) and Delete media (remove library entry only, retaining original files and cached scene copies). Refresh excludes deleted content; explicitly Add files again to restore it. Audio output is accessible from Sermon Media and the Live mixer. Broadcast sends to the virtual microphone; Local sends only video audio to a selected Windows physical playback device; Both sends the selected live program to both destinations; Off silences the media bus. Local playback is independent of microphone capture and broadcast master gain; media volume and media mute affect both routes. Apply Local/Both explicitly after restarting or disconnecting the output. In Separate mode, Local prioritizes the Second Screen, Both prioritizes Broadcast. Avoid capturing the same local playback back into your broadcast mix. Preview stays silent.

## Named mixer subgroups

The fixed input banks are replaced by All (detected input count), named group tabs and Create group. Input strips scroll horizontally without moving the selected-channel processor, Sermon Media or Broadcast Master. The All view includes input strips and group faders at the right end; a named group view puts its fader first and shows only its member channels. Channel organization is under INPUT → Channel settings, not an extra EQ/COMP tab. All detected channels remain visible (including disabled hardware-master inputs); hardware-master protection is retained.

Groups are saved with the mixer/device profile. Each channel can belong to one stereo subgroup. A subgroup sums its member channels after individual faders and pan, applies group EQ and stereo-linked compression, then the independent group gain/mute. Group FX sends and member FX sends use the existing shared master reverb/echo returns. Member sends follow subgroup gain; they remain tapped before group EQ/compression. Delete a group to return its members to the direct master mix; their faders and processing remain unchanged. Group mute affects new FX sends, but existing shared effect tails can decay naturally. PFL remains an individual headphone-only operation. Maximum 32 subgroups. Verify audio levels before going live after changing memberships or deleting a group.

## Save Mix and reconnect

Save Mix is next to the profile dropdown. The first save creates a named mix; subsequent saves update that active mix after confirmation. Save as new remains in Mixer settings. Selecting a saved profile in the dropdown loads it with broadcast and headphones muted as a safety measure. The active saved mix is restored when restarting Studio and when reconnecting its compatible input device/mode, ahead of the cached working mix. Unsaved changes are not part of the saved snapshot. Device-specific profiles/defaults are used when changing devices; unrelated hardware is not automatically remapped. Input count is still detected from the driver, and existing matching channel settings are retained if the count changes. On reconnect a saved broadcast mute is respected; headphones remain muted until enabled. Hardware gains, physical mixer processing and hardware master signals are not controlled by the software profile. Use independent multitrack capture for the software's own mix.

## Shared Sermon Media volume and dialog reliability

Hide strip and Show hidden have been removed. Existing profiles with hidden flags show those channels again; their audio state is unchanged. Hardware-master inputs that are disabled stay disabled. Named groups and channel filters remain available.

Sermon Mode's Media volume and the Live mixer Sermon Media fader now share the same saved master.mediaDb setting, from -90 to +10 dB, with a 0 dB Unity button in both places. Changing either updates the other immediately and persists through the normal audio profile mechanism. Sermon library videos feed the native media bus at unity, so this volume is applied once in the native output path. Existing non-sermon scene videos retain their per-layer gain. Selecting a new sermon video no longer resets the volume. The shared media mute and chosen audio destination still govern output.

Audio, suite and sermon dialog factories use delegated Close handlers on their dialog element; dynamic markup cannot detach those handlers. Audio Routing appends its content instead of replacing the heading. Close notifications for the static Studio and Song Editor dialogs check all open dialogs to keep shortcut suppression consistent. Scene Editor discard confirmation is unchanged.
