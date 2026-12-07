# IOWO Virtual Audio — current development status

The IOWO cable now has a **compiled x64 kernel driver and unsigned catalog**.
Windows and WHQL INF validation pass; catalog generation reports no signability
errors or warnings. **It has not been signed, installed, or tested in Facebook.**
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

## Actual build and checks — 7 December 2026

The authorized development tools are installed: Visual Studio 2022 Build Tools
17.14.45, MSVC 14.44, the Windows SDK 26100 series, WDK 10.1.26100.6584,
and the Visual Studio Windows Driver Kit Build Tools integration. End users will
not need these development kits to install a future signed release.

`scripts/Build-VirtualAudio.ps1` successfully builds with the **64-bit MSBuild**,
KMDF 1.15, and signing disabled. It explicitly runs both `InfVerif /w` and `/h`
and `Inf2Cat /os:10_NI_X64`. Its ignored `build/virtual-audio/package` contains
the SYS, INF, unsigned CAT, licenses and a SHA-256 `build-report.json`.
The driver reports its own IOWO product name and version **0.1.0.0**.

Seven production ring-buffer tests and seven tests of the actual spin-lock bridge
wrapper pass, including multiple readers, producer ownership, pause/restart and
silence after a stalled producer. The wrapper runs against user-mode kernel API
stubs in these tests; this is not kernel execution. MSVC compiles both test suites
with `/W4 /WX`. Thirteen prepared-source configuration checks also pass.

WDK code analysis completes with **77 warnings in the inherited Microsoft sample**
and none in the original `IowoCable` files. These warnings remain a release review
item; the driver is not claimed to be analysis-clean. The full analysis log stays
under ignored `build/virtual-audio/analysis.log`.

## Work still required before use

1. Review and resolve the inherited code-analysis diagnostics, then validate
   Driver Verifier and HVCI compatibility on a dedicated driver test environment.
2. Exercise the driver on a dedicated test machine/VM: simultaneous render/capture,
   rate negotiation, multiple clients, mute, device removal, sleep/resume,
   repeated connection and long-duration drift. Buffer tests do not cover kernel
   lifecycle or audio endpoint enumeration.
3. Complete Microsoft driver signing for a normal Windows installation. Production
   signing requires the appropriate organization account/certificate and Microsoft
   submission. Do not disable Secure Boot or Windows driver-signing enforcement.
   No suitable signing certificate or authenticated Microsoft Hardware Developer
   account is available in this workspace. User installation permission cannot
   replace Microsoft's signing requirements.
4. The user authorized the necessary installation and testing in this session.
   Install only a properly signed package, without reducing Windows security.
5. Verify actual Facebook Live reception and headphone/phone monitoring together
   with cameras and HDMI. Retain VB-CABLE as a working fallback until verified.

No unsigned driver is distributed as a working release. The app
recognizes an installed `IOWO Virtual Cable` render endpoint and tells the operator
to select `IOWO Virtual Microphone` in Facebook. Existing saved cable routes are
preserved; installing a new driver does not silently replace a live route.

References: [Microsoft SysVAD sample](https://github.com/microsoft/Windows-driver-samples/tree/bc620750290b6bd463a8168ade5e54255ab9cac7/audio/sysvad),
[WDK installation](https://learn.microsoft.com/en-us/windows-hardware/drivers/download-the-wdk),
[driver signing requirements](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/code-signing-reqs).
