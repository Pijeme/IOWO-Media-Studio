# Media workspace

Restart Studio, then open **Media**, between **Sermon** and **Live**.

1. Click **Add folder** and choose your media folder, or use
   **Add files**. Import includes subfolders and preserves your original files.
2. Wait for preparation to finish. MP3 songs appear as music; HEVC videos in MOV
   or MP4 containers need the video decoder. An 8K MP4 is prepared as a Full HD playback
   copy, so the complete file can take several minutes to import. Progress shows
   the filename and elapsed preparation time; **Cancel import** keeps the old library.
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
accepted in Media. MP3, WAV, M4A, AAC, FLAC, OGG and Opus have direct browser
playback paths. The optional FFmpeg decoder also prepares WMA, AIF/AIFF and the
supported video formats into compatible AAC or H.264/AAC copies. Use **Decoder…**
to choose an existing `ffmpeg.exe` if preparation reports that it is missing.

Validation: short MP3 and HEVC MOV/MP4 samples imported successfully, including
an 8K source. Video copies are H.264 at 1920×1080, and the songs decode
through the shared audio worklet. Integration checks cover Preview/Live safety,
transport, picture preservation during music, arrangement and size persistence,
workspace switching, and controls at 984×600, 1280×720 and 1536×864. Physical
speaker/broadcast routing still depends on the selected Windows audio device.
