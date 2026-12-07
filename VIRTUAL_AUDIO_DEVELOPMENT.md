# IOWO Virtual Audio — current development status

The IOWO cable has source code, a reproducible source preparation script, and
passing user-mode tests of its actual stereo ring buffer. **It has not been
compiled as a Windows kernel driver, signed, installed, or tested in Facebook.**
Keep using the working VB-CABLE route until those checks are complete.

The target signal path is:

`USB mixer → IOWO DSP → IOWO Virtual Cable → IOWO Virtual Microphone → Facebook`

The existing laptop headphone monitor and approved Streaming / Live phone monitor
remain separate from the broadcast cable. They do not depend on a custom driver.

## Source and licensing

- Original bridge and buffer: `src/virtual-audio/IowoCableBridge.cpp`,
  `IowoCableBridge.h`, `IowoCableRing.h` (MIT; `LICENSE.IOWO`).
- Device package definition: `src/virtual-audio/IOWOVirtualAudio.inf`.
- Windows WaveRT/PortCls foundation: Microsoft's SysVAD sample, pinned to commit
  `bc620750290b6bd463a8168ade5e54255ab9cac7`, under Microsoft's Public License.
- Source preparation: `scripts/Prepare-VirtualAudio.py` verifies the exact upstream
  revision and a clean sample tree before copying and applying checked patches.
  The generated source includes Microsoft's full license and a SHA-256 manifest.
- Build entry point: `scripts/Build-VirtualAudio.ps1`.

This code is independent of VB-Audio's proprietary driver. No vendor binary is
modified, renamed, redistributed, or presented as IOWO's driver.

## Implemented source behavior

One software playback endpoint feeds one software microphone endpoint. Both are
fixed at 48 kHz stereo PCM16 at the kernel boundary; Windows shared-mode format
conversion connects the application's floating-point DSP. No physical sound
device, USB return, speaker, preamp or hardware monitor is accessed by this driver.
The initial INF targets x64 Windows 11 22H2 (build 22621) or later; other versions
and architectures have not been implemented or validated for this driver.

The bridge replaces SysVAD's generated microphone test tone with render DMA data.
Sample audio-file recording is permanently disabled. Extra sample endpoints,
Bluetooth/USB sideband integration, and offload streams are excluded. Only one
render stream can own the producer; Windows shared-mode audio mixing occurs
upstream. Multiple microphone clients have independent cursors.

The nonpaged history is bounded at 250 ms, with 20 ms queue priming. Overruns
discard stale samples. Stop/restart changes the history epoch. Missing/stalled
producers yield silence instead of replaying old service audio. These are buffer
design limits, not a measured end-to-end latency specification.

## Reproduce source preparation and buffer tests

```powershell
powershell -ExecutionPolicy Bypass -File scripts/Build-VirtualAudio.ps1 -PrepareOnly
& .tools/llvm-mingw-20241217-ucrt-x86_64/bin/clang++.exe -std=c++17 -O2 -static -Wall -Wextra tests/VirtualAudioRingTests.cpp -o build/VirtualAudioRingTests.exe
& build/VirtualAudioRingTests.exe
```

Generated sources stay under ignored `build/virtual-audio/source`. Preparation
downloads public source only. It never changes Windows audio devices, security,
default devices, certificates, or mixer settings.

## Work still required before use

1. Install compatible Visual Studio C++ Build Tools, Windows SDK and Windows Driver
   Kit. The 7 December inspection found none installed on this laptop. Tool
   installation has been requested separately; it is not driver-install approval.
2. Run `scripts/Build-VirtualAudio.ps1` on that build environment; resolve any WDK
   diagnostics. The source is not claimed to be kernel-compiled or build-clean.
3. Validate the INF/package, code analysis, Driver Verifier and HVCI compatibility.
4. Exercise the driver on a dedicated test machine/VM: simultaneous render/capture,
   rate negotiation, multiple clients, mute, device removal, sleep/resume,
   repeated connection and long-duration drift. Buffer tests do not cover kernel
   lifecycle or audio endpoint enumeration.
5. Complete Microsoft driver signing for a normal Windows installation. Production
   signing requires the appropriate organization account/certificate and Microsoft
   submission. Do not disable Secure Boot or Windows driver-signing enforcement.
6. Obtain explicit approval before installing the virtual audio device and before
   live capture/playback tests, per §41 of the user's Audio/Live plan.
7. Verify actual Facebook Live reception and headphone/phone monitoring together
   with cameras and HDMI. Retain VB-CABLE as a working fallback until verified.

No installer is distributed while the package is uncompiled/unvalidated. The app
recognizes an installed `IOWO Virtual Cable` render endpoint and tells the operator
to select `IOWO Virtual Microphone` in Facebook. Existing saved cable routes are
preserved; installing a new driver does not silently replace a live route.

References: [Microsoft SysVAD sample](https://github.com/microsoft/Windows-driver-samples/tree/bc620750290b6bd463a8168ade5e54255ab9cac7/audio/sysvad),
[WDK installation](https://learn.microsoft.com/en-us/windows-hardware/drivers/download-the-wdk),
[driver signing requirements](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/code-signing-reqs).
