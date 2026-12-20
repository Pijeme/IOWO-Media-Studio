# Media workspace

Restart Studio, then open **Media**, between **Sermon** and **Live**.

1. Choose **Quality** before adding video: **Original · up to 8K** preserves the
   original resolution, frame rate and bytes without conversion. **4K playback
   copy** and **1080p playback copy** prepare H.264/AAC copies for compatibility.
   Neither option enlarges smaller videos. Converted copies may lose quality;
   original playback does not re-encode the source.
2. Click **Add folder** or **Add files**. Subfolders are included. Finished files
   appear immediately. The footer shows filename, current operation, file count,
   ready count, measured progress and elapsed seconds. Unknown totals use an
   indeterminate bar. **Cancel** retains completed files and folder registrations.
3. Select a video or image thumbnail, then **Take live** to publish it. For music,
   select a track and click **Play** directly. Music preserves the live picture
   and unpublished visual edits, and continues through background, scene, camera
   and workspace changes. It takes priority over the current video soundtrack.
4. Use **Play / Pause / Stop / Restart**, seek, **Loop**, **Mute** and volume.
   Pause keeps music paused; Stop resets it and releases its audio priority.
   Playing another track replaces the current music. **Audio output…** chooses
   the destination shared by music and video. If no audio connection exists,
   choose **Media playback only · no microphone** in Mixer when appropriate.
5. For an existing video, choose a Quality and click **Apply to selected**.
   Preparation retains the original, library entry and folders. The result loads
   in Preview; Take live publishes it. Reconnect the original folder if Studio
   says the source is unavailable. Unsupported original codecs offer a message
   recommending a 4K or 1080p copy. Use **Decoder…** to select `ffmpeg.exe`.
6. Search or filter by type and folder. **Size** offers **Large / Medium / Small /
   List**. **Arrange** enables drag ordering or **Move earlier / Move later**;
   choose **Done arranging** afterward. Size and order are remembered.
7. **Refresh** reuses prepared copies. **Remove file / Remove folder** removes
   library entries while retaining originals and cached scene media.

Videos show still thumbnails; music shows a music icon. Media accepts videos up
to 64 GiB, and audio/images up to 4 GiB. Original video playback supports inputs
up to 8K when the installed codecs and hardware can decode them. This does not
change broadcast resolution or the second-screen output limits. MP3 and compatible
WAV, M4A, AAC, FLAC, OGG and Opus music play directly; unsupported music uses an
AAC playback copy. FFmpeg is optional for original playback and required for
conversion and video thumbnail generation.

PowerPoint-generated images are excluded from Backgrounds and generic image
selectors, including existing renders. The rendered slides remain available in
Sermon for presentation playback.

Validation covers original 7680×4320 HEVC playback through the Media workspace,
4K/1080p preparation, MP3 playback through the shared audio worklet, continuous
music across picture changes, PowerPoint filtering, import progress and cancel,
thumbnail size/order persistence, Preview/Live safety and compact layouts.
Physical speaker/broadcast routing depends on the selected Windows audio device.