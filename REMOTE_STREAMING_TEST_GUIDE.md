# Streaming / Live phone and tablet controls

These changes are in the project copy only. Restart the project app and refresh the phone page to load them. Existing approved device access remains valid.

1. Open **Phone & Tablet Control → Streaming / Live** and pair the phone or tablet. Approve the request on the laptop.
2. In **Visuals**, choose Cameras, Scenes or Backgrounds. Source changes prepare **Preview / Next**; **Take Live** publishes the remote's selected source or the laptop's prepared Preview. In Same Output it updates the shared program; in Separate Outputs it changes only that remote's assigned output. Shared lyrics and Scripture progression remain under Song & Sermon control.
3. In **Audio Mixer**, use the channel banks, volume faders, Mute and the broadcast master. The faders use the same design as the laptop, with narrow fixed-width strips and banks sized for the phone or tablet. EQ, compressor, gate, reverb, delay effects and other processing are available on the laptop only. Volume and mute changes synchronize with the desktop mixer.
4. Monitoring starts automatically when an active audio source is available and the browser permits playback. If autoplay is blocked, the first tap on a control resumes sound; **Enable sound** remains available as a fallback. The button disappears while monitoring; there is no Stop listening toggle or extra software listening-volume control. Use the Broadcast Master and Sermon Media faders for the mix and the phone's physical volume buttons for its speaker/headphones. Monitoring continues across Visuals and Audio Mixer. Use headphones near microphones to reduce feedback.
5. If silent, check that the laptop audio input is receiving signal and that the intended channels and broadcast master are unmuted. A lost monitoring connection offers **Enable sound** so it can be restarted with a tap.
6. Open **Audio delay / Sync** to adjust the broadcast delay in milliseconds. Check actual alignment in a Facebook test. The periodically refreshed visual preview and phone monitoring have different delays and are not a synchronized lip-sync reference.
7. All remotes have no Full screen button. The console remains landscape even when the device is upright. Try both physical orientations. Fader drags should change volume without moving channel strips. On iPad/tablet the mixer also includes a Program preview.

For Sermon videos without a physical mixer, choose **Media playback only · no microphone** as the laptop's audio source. This runs the software mix without opening a microphone. The phone's **Sermon Media** fader and Mute control the video bus; the Broadcast Master controls the combined output. Phone monitoring does not require VB-CABLE. Sending that mix to Facebook still requires the virtual microphone connection. Preview remains silent—publish the video to Program / Live first.

Automated checks use simulated audio and isolated local connections. They validate native mixer control, stereo transport, the monitoring player graph, local volume isolation, connection-loss handling and phone/tablet layouts without playing sound through physical hardware. Final Safari/Chrome speaker and headphone listening still needs a physical-device check.

Source cards now show still thumbnails for cameras, scenes and backgrounds. Backgrounds load in pages, so the full library remains available. Preview / Next holds a still until another source is chosen; only Program / Live refreshes. Thumbnails reuse decoded camera feeds and cached media frames rather than starting extra video players. Missing video thumbnail files are regenerated.

In Streaming / Live → Visuals → Backgrounds, choose **Videos**, **Images** or **Colors**. Videos is selected initially. Scrolling near the bottom automatically loads the next page, including videos beyond the desktop snapshot's first 200 entries. Colors includes saved colors and a quick color palette. A retry button remains available if a request fails.

On the laptop, a Sermon Media video already on air appears as a still thumbnail in the main Preview. Its duplicate Preview player is released while Program / Live continues. Another clip that is not on air can still be played silently in Preview before Take Live.

Playing or publishing an audible media clip without an active audio source shows **Media audio is not connected**. **Open Mixer** navigates to the mixer without starting a device automatically. Use **Media playback only · no microphone** if no physical mixer is connected. An intentionally disabled media route does not trigger this warning.

Monitoring audio stays on the local network. The sender queues ordered 20 ms packets, and the phone starts with a 120 ms jitter buffer that can grow to 240 ms after interruptions. Test a few minutes of Sermon video and camera microphone audio on the phone after refreshing its page. Check both speaker and headphones; local Wi-Fi congestion can still affect playback even without internet use.
