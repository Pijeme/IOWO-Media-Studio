# IOWO Media Studio 0.2.8

- Faster imports: compatible H.264 MP4 videos and MP3 songs are copied directly into the library without re-encoding. Compatible video resolution and frame rate are preserved.
- Check video/audio codecs before deciding whether conversion is needed. Unsupported formats continue to use prepared playback copies.
- Conversion uses CPU-aware worker counts instead of the fixed two-thread decoding limit. Videos at 30 FPS or below are no longer raised to 30 FPS during conversion.
- Completed files appear in Media immediately, before the rest of the folder finishes. Music and images are processed before videos.
- Completed imports and folder registrations survive cancellation, later-file errors and restarts. Refresh reuses completed playback files.
- Added import progress to the bottom notification area: filename, current step, file count, ready count, elapsed seconds and a measured progress bar. Conversion progress uses FFmpeg's processed media time; reading/copying use byte counts. Unknown totals are shown as indeterminate.
- Cancel a running import from the footer. Dismiss the result to restore the normal footer status.

This application-only update preserves existing settings, libraries and camera pairings. Private databases, media and credentials are excluded. Large HEVC/8K inputs still need conversion; compatible media uses the fast copy path.
