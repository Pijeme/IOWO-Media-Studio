# Sound pads 0.2.13 validation

- Replaced all twelve synthesized cues with the matching local Mixcraft recordings identified in `web/sound-effects/manifest.json`. The owner confirmed the required rights and authorized their use.
- Verified each exported WAV against its source: complete sample count, original channels and sample rate, waveform correlation above 0.99999 after the fixed gain adjustment, no clipped samples, and matching manifest hashes.
- `Build.ps1 -SkipNative -Staged`: passed, version 0.2.13.0. Native camera components are unchanged.
- `SongStudioIntegration.exe --live-context`: passed in real WebView2. A new pad immediately pauses the previous effect; same-pad retrigger uses one player; delayed old requests cannot start after a newer pad; Stop all cancels pending starts; new pads cut off loops. Music continues through each case.
- All twelve recorded WAVs decode offline. Old saved default URLs refresh to the recorded bank, while volume, loop and custom-file settings remain intact. Native file import, restore/delete and saved settings after reload pass.
- Existing video continuity, arranged/filtered/native Media numpad dispatch, shared output playback, Live toolbar, background import, and 984×600 / 1280×720 / 1536×864 layout checks pass.
- Release packaging includes all twelve WAVs, the source manifest and credits. Installer checks verify payload hashes, update-only behavior, preserved settings/Bibles, damaged-package rejection and isolated EXE installation.

The older BrowserTests aggregate limitations remain documented in the 0.2.12
validation report. No unrelated legacy tests or physical broadcast controls were changed.
