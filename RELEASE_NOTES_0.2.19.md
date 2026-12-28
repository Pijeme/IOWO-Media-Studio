# IOWO Media Studio 0.2.19

## Live Audio Mixer & Studio DSP Upgrade
- **Modulated Figure-8 Hall Reverb:** Replaced the basic Schroeder reverb with a lush, zero-allocation Dattorro/Lexicon-style modulated Figure-8 stereo hall (input HPF/LPF, 18 ms pre-delay, 4-stage input diffusion, quadrature LFO modulation, 7-tap decorrelated stereo readout, and 0.3–8.0 s decay).
- **Pro-Grade EQ, Compressor & Lookahead Limiter:** Upgraded EQ High-Pass Filter to 24 dB/oct, upgraded Channel/Group/Master compressors to a smooth 6 dB soft-knee log-domain engine with dual-stage release, and upgraded the Master Limiter to a transparent 2 ms lookahead brickwall limiter.
- **Interactive Pro-Style Visualizers:** Added color-coded translucent per-band EQ curves with mouse-wheel Q adjustment and a live Compressor transfer curve + scrolling Gain Reduction ribbon.
- **Power Buttons & Broadcast Master Controls:** Replaced confusing bypass toggles with clear ON/OFF power buttons across EQ, Compressor, Gate, and FX. Moved Master EQ, COMP, and FX buttons onto the Broadcast Master strip with active color indicators, moved Channel Settings into the `INPUT` tab, and defaulted Master FX returns to unity (`0 dB`) so channel FX sends work immediately.
- **Church Preset Suite:** Added dedicated Broadcast Master EQ/Comp/FX presets plus expanded church Drum Kit (3 Kicks, 3 Snares, 3 each for Tom 1/2/3, Hi-Hat, Cymbals, Overheads), Electronic Drums (Stereo L/R & Mono), and Backing Track presets.
- **Live Broadcast Auto Mix Wizard:** Added **`✨ Auto Mix`** to the mixer toolbar with channel role assignment, room acoustics & music genre questions, 12-second Live Soundcheck measurement, Instant Setup, auto-created Vocals/Drums/Band groups, 6-second Live Balance Re-Check, and Undo/Revert safety.

## Remote Controllers (Mobile & Tablet)
- **Independent Navigation:** Switching between Song, Sermon, Media, or Live on the laptop or mobile remote no longer forces the other device to switch tabs.
- **3-Mode `Song, Sermon & Media` Remote:** Renamed the Presentation remote and added a full top-level **`Media`** tab with library search/filter, Take Live, Play/Pause/Stop/Restart, seek, Loop/Mute, Media Volume dB, and all 12 Sound Effect Pads.
- **Polished `Second Screen` Remote:** Upgraded the Second Screen remote to the full 3-column landscape visual console (Preview/Program monitors, Take Live, Transition, Camera Zoom, and thumbnail source browser).
- **Auto-Fill 16:9 Loops & Smooth QR Pairing:** Remote background loops automatically use Fill mode with no black bars, and the QR scan dialog closes automatically once a remote device connects or is approved.

## Online Background Downloads
- **Live Google Drive Sync:** Opening **Backgrounds > Download** now automatically refreshes the live public Google Drive folder in the background so newly uploaded loop videos appear immediately without waiting for an app update.
