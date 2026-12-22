# Media workspace

Videos now continue playing with audio after taking a camera, scene or image live.
Return to Media, select the same video and Take live: its timeline must continue.
Pause/seek/mute still control that player while it is behind the camera. Stop resets
to zero; Restart explicitly starts again. Starting another Media video replaces
the earlier background video. Ordinary muted background loops keep their existing behavior.

In Media, numpad 1–9 follows the first nine visible thumbnails (N1–N9), including
their arrangement and search/type/folder filters. Video/image keys Take live;
music keys Play. Key 0 remains standby. Other workspaces retain their resource keys.

Twelve sound pads sit below volume. Pads 1 and 2 are Door knock and Telephone ring.
Click to trigger/retrigger; each pad stops the previous effect while music/video continue.
Test rapid switches, looping effects, and Stop all while a cue is still loading.
Right-click for Add/change file,
name, volume, loop, Stop, Delete and Restore sample. Stop all must stop effects without
stopping the music. Test each bundled cue offline. Load a custom WAV/MP3, restart Studio,
and verify its assignment/volume/loop and offline playback. Imported files are copied
into private storage; deleting a pad clears its assignment. Effects follow Media Audio
output and its master volume/mute. These are matching recordings from the owner's
cleared local Mixcraft sound library. Older saved default pads receive the recorded
bank automatically; custom files, names, volumes, loops and deleted pads are preserved.

Restart Studio, then open **Media**, between **Sermon** and **Live**.

The top **Live** toolbar controls the actual published source, while the Media
panel controls the selected file or prepared Preview. For live videos or music,
the toolbar offers transport, seek, Loop, Mute and audio routing. Use its source
selector for mixed scenes or separate outputs. Phone & Tablet Control and the
output selectors stay available in every source mode.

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
