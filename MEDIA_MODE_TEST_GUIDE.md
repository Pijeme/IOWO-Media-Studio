# Media workspace

Restart Studio, then open **Media**, between **Sermon** and **Live**.

1. Click **Add folder** and choose your media folder, or use
   **Add files**. Import includes subfolders and preserves your original files.
2. Completed files appear immediately while the remaining files continue importing.
   Music and images are processed first. MP3 songs and compatible H.264 MP4 videos
   are copied without re-encoding. HEVC videos in MOV or MP4 containers need the
   video decoder; an 8K input gets a Full HD playback copy and can take time.
   The bottom notification area shows the filename, current operation, file count,
   completed count, measured step progress and elapsed seconds. Format checks and
   steps without a known total use an indeterminate bar. **Cancel import** retains
   completed files and folder registrations so Refresh can continue later.
3. Click a thumbnail to prepare Preview, then **Take live** to publish it. Music
   keeps the prepared picture and mutes an existing video's soundtrack.
4. Use **Play / Pause / Stop / Restart**, the position slider, **Loop**, **Mute**,
   and volume. Preview is silent. **Audio output…** selects the destination.
   If Studio asks for an audio connection, open Mixer and choose
   **Media playback only · no microphone** when you are not using a microphone.
5. Search by name or filter **Videos / Music / Images** and folder. Use **Size**
   for **Large / Medium / Small / List** thumbnails; the choice is remembered.
6. Click **Arrange**, drag a thumbnail before another, then **Done arranging**.
   Alternatively select a thumbnail and use **Move earlier / Move later**.
   Arrangement is saved across restarts and does not change live playback.
7. **Refresh** reuses prepared copies and adds thumbnails to existing videos when
   the decoder is available. **Remove file / Remove folder** removes library
   entries while preserving originals and cached scene media.

Videos show still thumbnails; music shows a music icon. Files up to 4 GiB are
accepted in Media. Compatible MP3, WAV, M4A, AAC, FLAC, OGG and Opus files have direct
playback paths. The optional FFmpeg decoder also prepares unsupported audio and the
supported video formats into compatible AAC or H.264/AAC copies. Use **Decoder…**
to choose an existing `ffmpeg.exe` if preparation reports that it is missing.

Validation: MP3 originals are preserved, compatible H.264 files import without
conversion, and HEVC MOV/MP4 samples (including an 8K source) produce H.264 copies
at 1920×1080. Music decodes through the shared audio worklet. Tests cover measured
conversion progress, immediate file readiness, cancellation retention, Preview/Live safety,
transport, picture preservation during music, arrangement and size persistence,
workspace switching, and controls at 984×600, 1280×720 and 1536×864. Physical
speaker/broadcast routing still depends on the selected Windows audio device.
