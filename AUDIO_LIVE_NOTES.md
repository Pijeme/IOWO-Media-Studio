# Audio and Live workspace implementation

The current local feature branch is the source of truth. The recovery tag is
`checkpoint/audio-live-start-20261206-184040` at `1aeeb31`. No remote source was
pulled and no changes are being uploaded.

## Verified hardware, 6 December 2026

- Connected ZOOM L-20, USB VID 1686 / PID 0485; signed ZOOM driver 2.2.0.124,
  with both x64 and x86 ASIO registrations.
- The approved ASIO capability probe reported 22 input channels, four output
  channels, a current 48 kHz clock and fixed 512-frame preferred/min/max buffer.
  Only 48 kHz was accepted in the current physical configuration. No rate switch
  was attempted.
- Driver labels are In 1–20, Master L and Master R; outputs are Out 1–4. Custom
  mixer labels, hardware faders, EQ and monitor A–F assignments were not exposed
  by these standard ASIO metadata calls. Manual Studio names are separate.
- ASIO reports 32 input-latency samples and 616 output-latency samples. These are
  driver reports, not measured microphone-to-Facebook latency.
- Windows shared-mode L-20 capture/render endpoints currently expose stereo,
  48 kHz, 32-bit float. This is distinct from the actual ASIO multitrack mapping.
- The separately approved 15-second input test received 1,410 blocks / 721,920
  frames from 22 inputs. Channel 1 and the master pair carried signal. It requested
  zero hardware output buffers and saved only aggregate levels, not microphone audio.
- Initial enumeration found no virtual cable. The operator subsequently approved
  opening the official VB-CABLE Pack 46 installer and installed it. Its x64 setup
  and driver had valid VB-Audio signatures; its Windows 10 catalog had a valid
  Microsoft Windows Hardware Compatibility Publisher signature. Both stereo cable
  endpoints now report active, 48 kHz / 32-bit float. No restart was initiated.
- A separately approved 15-second L-20 ? native software mixer ? CABLE Input ?
  CABLE Output test received 719,520 frames. Peak was about ?77 dBFS (quiet input,
  not a spoken-microphone level check). The final muted tail was exactly zero.
  There were zero ASIO hardware output buffers, no headphone/speaker playback,
  no changes to physical mixer settings and no retained microphone recording.
  Startup produced three underrun events and no overruns; the output now primes
  a bounded queue before playback consumption. This priming adjustment has been
  tested offline, not by repeating the real hardware test.
- The native DSP snapshot during that test was 0.3672 ms per 512-frame block,
  about 3.44% of its 10.67 ms processing budget. This is a point measurement with
  default bypassed processing, not a system-wide CPU or long-service benchmark.

According to the [manufacturer's manual](https://zoomcorp.com/media/documents/E_L-20_OperationManual.pdf),
the individual USB signals include the hardware compressor; the master pair is
the stereo master-fader output. Software cannot undo upstream hardware processing.
USB returns are separate from the six physical monitor mixes. No undocumented USB
or Bluetooth control commands are used.

## Dependency and real-time boundaries

NAudio 2.4.0 is pinned to its .NET Standard 2.0 assemblies for compatibility with
the existing .NET Framework application; NAudio 3.x would require a framework
migration. Dependencies are downloaded locally with pinned SHA-256 checksums.

The input adapter uses NAudio's low-level ASIO interop but requests input buffers
only. The generic AsioDriverExt helper allocates all hardware output buffers even
in record-only mode, so it is deliberately not used. There are no sample-rate,
clock-source, hardware-routing or outputReady writes in this input adapter.

Processing runs outside WebView JavaScript. Tests for mixing, pan, dB faders,
monitor-only solo, high-pass filtering, compressor, gate, limiter, immediate mute
after audio delay and exact sample delay run entirely in memory.

Private discovery reports and aggregate capture-test results are in ignored build
output. Capture and playback must remain stopped at application startup; real
hardware testing beyond the completed approved checks needs further operator approval.

## Implemented local application changes

Live retains the shared upper Preview/Program, camera, scene, background and output
controls. Its lower workspace now contains Audio Mixer, Broadcast Dashboard,
Overlays & Announcements, and Monitoring & Diagnostics. Expand mixer hides only
upper UI panels; it does not recreate an input or output. Settings ? Audio opens
these same controls rather than creating another audio engine.

The global native service has explicit ASIO, Windows shared-mode recording and
clearly labeled simulated inputs. Read-only discovery refreshes every 30 seconds;
ASIO initialization, capture, outputs and driver-panel access remain explicit.
The L-20's approved metadata is cached privately so its 22 inputs can be shown
without initializing its driver again. Independent mode enables its 20 individual
inputs and excludes Master L/R. Hardware master mode enables the named pair;
other interfaces can map an unnamed pair explicitly in Routing.

Channel controls include dB trim/faders, pan, mute, headphone-only PFL/AFL, input
mapping, reciprocal stereo links, polarity, enable/hide, name/color/icon, groups,
ordering, raw/pre/post meters, RMS, peak hold, clip latch and processing reduction.
There are four EQ bands plus HPF, channel compressor/gate, master EQ/stereo-linked
compressor, limiter, bounded shared echo/room-ambience buses and adjustable 0?3000
ms broadcast delay. Room ambience is a simple feedback effect, not a convolution
reverb. Defaults leave EQ/dynamics/effects bypassed or off; gain changes ramp.
Presets are editable starting points, not automatic normalization.

Capture callback processing uses preallocated buffers outside WebView. Output
queues are bounded and apply small resampling corrections for independent clocks.
Disconnection/reset/format-change faults stop the selected input and close outputs;
no internal microphone fallback is opened. Reconnect and application startup are
muted and never automatically enable playback. Emergency mute also clears queued
output and silences the delayed bus. Known mixer return names and virtual-cable
self-routing are blocked; operator headphone confirmation remains necessary.

Profiles support new/save-as-new, update, load, rename, delete, default, reset and
per-device working configurations. Versioned atomic JSON is isolated in
`.state/audio/workspace.json`, with a `.previous` backup. Invalid/unsupported
configuration is preserved and saving is blocked rather than replacing it with
fresh defaults. No Song, Bible, setlist, scene, camera or account database migration
was performed. Diagnostics export includes device/mixer metadata, never microphone
samples or account tokens. NAudio 2.4.0 and Microsoft.Win32.Registry 4.7.0 are local
MIT dependencies; see AUDIO_THIRD_PARTY_NOTICES.txt. Standard VB-CABLE setup is now offered separately; see VBCABLE_SETUP.md.

Global announcements use the existing scene renderer with an opt-in transparent
pass above dynamic presentation content. Supported overlays are scrolling text,
static/welcome text, lower thirds, countdowns, library images/logos and muted video.
Drafts show in Preview; Show publishes independently of presentation progression.
Targets are Facebook, LED or Both (Same Output mirrors). Controls include styling,
position, speed/direction, pause/resume, hide/stop, duration, fade/slide, and saved
presets. Drag/resize uses the existing scene geometry helpers on Preview or a
current-background settings preview. Escape leaves overlay layout editing.
Standby/welcome/closing backgrounds reuse the existing Standby/Scenes controls.

The dashboard shows measured local FPS, host-process CPU/RAM, audio processing
load, buffer counters and device health. Its service timer is labeled manual.
Facebook viewer/reaction/comment/share counts remain explicitly unavailable: no
Meta application, token or supported personal-profile metric authorization has
been configured. No scraping or invented metrics are used; the existing browser
webcam workflow remains available.

## Validation and practical limits

- Portable DSP: stereo pan, independent dB faders, hiding, PFL isolation, mute after
  delay, limiter, gate, HPF, compressor and exact-sample delay passed.
- Offline native service: startup safety, cached metadata/master exclusion, stereo
  linking, profiles/defaults, per-device restoration, simulation isolation, source
  change protection, bounded queues, clock correction and output mute passed.
- Actual desktop/WebView bridge: simulated native meters, repeated dialog/EQ edits,
  continuous mixing across all modes, authoritative native persistence of repeated
  UI edits, profiles, targeted transparent overlays and
  global announcement access passed. Actual L-20 metadata was rendered while
  hardware capture remained stopped. `build/live-audio-workspace.png` is an actual
  app screenshot, not a generated concept image.
- Existing full Song/Sermon/scene/media/account integration passed, including real
  nested folder import, Preview safety, dynamic lyrics/Scripture and 4K HDMI frame
  preservation. Browser layouts passed 984?600, 1024?640, 1280?720 and 1600?900.
- Only the L-20 has been physically capture-tested. Other ASIO/WASAPI hardware is
  capability-driven and remains untested. Unsupported ASIO sample formats fail
  explicitly; the adapter currently handles Int16/24/32LSB and Float32LSB.
- Actual Facebook Live audio, headphone playback, physical USB unplug/replug,
  hour-long drift/lip-sync, and simultaneous real phone + HDMI + audio load still
  need operator testing. No automatic lip-sync claim is made. Output buffering
  adds latency; calibrate delay using a visible clap in a private test broadcast.
- Streaming / Live now includes audio mixing and listening under its existing
  approved Facebook role; Presentation and LED roles cannot use these audio
  capabilities. Hardware monitor A?F control remains outside this feature.


The supported virtual microphone is currently the real Windows endpoint
**CABLE Output (VB-Audio Virtual Cable)**, not a custom driver named IOWO Virtual
Microphone. This follows the plan's trusted user-installed cable alternative.
See the [vendor installation page](https://vb-audio.com/Cable/) and
[licensing terms](https://vb-audio.com/Services/licensing.htm). Organizational use
and redistribution have separate licensing considerations; this project does not
redistribute the driver or rename vendor endpoints.

## Mixer and Streaming / Live redesign ? 7 December 2026

The Live mixer now displays eight larger strips per bank, a fixed broadcast master,
and a Custom bank. Reordering is disabled in ordinary operation; only explicit
Arrange handles move channels. Shared mouse/touch pointer tracking controls fader
values directly while retaining keyboard input. A settings dialog holds detailed
input/recovery, filters and profile management. Status rows and notifications move
to the footer, with expandable details; no main-page scrolling is needed at the
validated desktop sizes. Existing global Announcements access is retained.

Explicitly choosing a source connects it and prepares a recognized virtual output;
the remembered source has a Connect audio action. Application startup and read-only
source discovery do not start capture. Automatic routing prefers an existing saved
route or the installed stereo CABLE Input endpoint, retains mix levels and does
not enable headphone monitoring. The real Windows recording-device name selected
in Facebook is still CABLE Output; no custom IOWO driver has been installed.

The existing approved Facebook remote is now labeled Streaming / Live. Its Visuals
and Audio mixer tabs share one pairing/token. Authoritative native controls cover
channel faders, mute, pan, EQ/compressor/gate, master volume/mute and broadcast
0?3000 ms delay. Changes travel both ways between laptop and remote. Channel and
master routing/source/device identifiers are not exposed as remote write controls.
Only the Streaming / Live role is permitted to use audio commands or listening;
commands are validated and rate limited, and revocation closes monitoring access.

Phone and optional laptop listening use one bounded copy of the processed stereo
broadcast bus, including its master mute and delay. PCM16 stereo packets travel
through authenticated local TLS WebSockets without internet relays. A browser
AudioWorklet decodes/resamples into a bounded queue and the listener's local volume
control. Capture never waits on network clients: packet generation and network
writers run separately, and slow clients have only one pending audio packet.
Monitoring is user-initiated, requires a modern AudioWorklet-capable browser, and
is not a synchronized Facebook playback or low-latency in-ear reference. The
visual remote's thumbnail remains periodically refreshed; it is not promoted as
an A/V synchronization measurement. Six monitoring clients are supported.

Validation includes actual desktop + remote browser pairing, native fader/EQ/delay
persistence, two-way updates, stereo packets received by the approved remote,
master-mute silence, in-memory browser decoder/resampler and buffer-limit checks,
and denial of Presentation/LED listening. The hardware input test approved on
7 December captured all 22 USB inputs and measured signal above ?60 dBFS on
18 individual inputs plus Master L/R. Individual inputs 17 and 18 were quiet. It
produced 741 processed stereo monitoring packets in approximately 15.48 seconds,
and measured an exactly silent muted tail. It opened zero hardware output buffers,
no speakers/headphones/virtual-cable playback, and retained no microphone audio.
Actual iPhone/Android speaker/headphone playback and Facebook Live audio still need
operator verification. Test screenshots in build are actual application captures
with explicitly simulated audio, not generated concept artwork.


## Mixer simplification and church presets — 7 December 2026

The laptop now has one native headphone playback path. The master strip's
Headphones On/Off command exclusively owns it; its one volume slider changes
monitorDb. Routing chooses the endpoint, with one Apply routing action for
broadcast configuration. No independent Headphone mute checkbox remains.
Headphones are optional and off at startup. PFL affects this native monitor;
Streaming / Live phones continue to receive the final delayed broadcast bus.
A monitor-device failure no longer mutes or closes the broadcast route.

Input-mode eligibility is automatic. Ordinary legacy disabled channels are
migrated to visible mute (routingPolicyVersion 1) to preserve silence. Channel
Mute becomes the single operator control. The hardware master pair remains
automatically excluded from the independent mix. Profile/data storage remains
local JSON with its existing atomic backup; no lyrics/Bible/account database
schema changed. No faders, processing, endpoint defaults or hardware settings
were adjusted as part of installation.

Fourteen shared church starting presets now configure EQ, compression or gate on
the laptop and approved Streaming / Live remote. Channel sends and global FX
returns have separate pages. Presets do not change faders or other processors.

Actual checks: native DSP; profile migration and persistence; output-failure
isolation; desktop WebView preset-to-native parameters; remote preset-to-native
parameters; real pointer fader drag without channel rearrangement; authenticated
stereo network packets and in-memory phone decoder. All use simulated inputs;
no new hardware capture/playback test was run without approval.

IOWO Virtual Audio now compiles as an x64 Windows kernel driver, with Windows
and WHQL INF validation and unsigned catalog generation passing. The authorized
Visual Studio C++, SDK and WDK tools are installed; users of a future signed
release will not need these kits. Seven ring-buffer tests, seven production bridge
wrapper tests, and thirteen prepared-source checks pass. WDK analysis reports
77 inherited Microsoft sample warnings, with none in original IowoCable code.
Microsoft signing, kernel/device validation and real Facebook reception remain
outstanding. No custom driver was loaded; VB-CABLE remains the working route.
Full status: VIRTUAL_AUDIO_DEVELOPMENT.md.


## Fixed phone microphone and finishing changes - 8 December 2026

Custom driver work was canceled; no custom kernel driver is installed or offered
by setup. Standard VB-CABLE remains the broadcast route. The original vendor ZIP
is verified by hash and signer and offered through an optional setup dialog.
Existing devices, Windows defaults and saved mixer levels are preserved.

Phone microphones are an alternative input, not an extra automatic camera mic.
One paired phone is chosen explicitly; switching pictures never switches audio.
The phone requests microphone access only after its operator taps Enable. Capture
uses a separate audio-only stream so camera video stays in its existing WebRTC
connection. Mono PCM16/48 kHz/20 ms packets travel over the existing local TLS
connection directly into native DSP. Only the selected authenticated phone and
current session may send frames. Packet size/rate and the jitter queue are bounded;
stalls become silence, with no microphone file recording. Stop or another input
releases the phone. Reconnection shows its microphone prompt again. Existing EQ,
dynamics, FX, broadcast delay, headphones and authorized remote monitoring apply.

All processors retain preset identity; edits show the original name as modified.
Channel FX sends and master Reverb/Delay returns have separate named presets.
They reuse the existing ambience/echo DSP, not additional reverb algorithms.
Headphone 0 dB removes monitoring attenuation only; remote 100% is listener-local.
Neither control changes broadcast level or starts listening. No saved levels were
changed automatically. The lower-left Standby button now opens its settings;
Save & show standby publishes, and Numpad 0 still switches standby immediately.

Verification uses generated PCM and isolated profiles: native DSP/engine tests,
authenticated TLS phone input and Streaming remote tests, 44.1/48/96 kHz microphone
resampling, permission/stop/retry races, preset persistence and full Song/Sermon
UI regression checks. No physical mixer capture or speaker playback was opened.
Actual iPhone Safari/Android microphone permissions, simultaneous video capture,
headphone loudness and Facebook reception require a real-device check.
