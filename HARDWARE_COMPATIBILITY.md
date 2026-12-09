# Hardware and compatibility beta

Setup reports the CPU, logical processors, installed RAM, graphics adapters and free storage. Recommendations are optional. It does not overwrite saved performance settings. Windows 10 22H2 x64 setup skips the Windows 11 camera installation. Other optional component failures are recorded in .state/compatibility-warnings.txt. On Windows 11 the existing camera helper is unchanged. A missing Ethernet network no longer prevents setup; phone capture requires working network configuration.

Settings → Performance offers an 8 FPS Ultra Lite profile, hardware assessment, an optional isolated canvas benchmark, recommendation application and a user-chosen JSON report export. Recommendations are heuristic, not certified hardware requirements. Host CPU excludes separate browser/GPU processes; system RAM load includes the whole machine. Optional optimization only reduces local preview/thumbnail refresh under sustained load. It never changes audio or live outputs. 720p and 1080p Second Screen caps apply to still and moving content, preserving display mode. Phone capture FPS choices are 15, 20, 24 and 30; legacy settings retain 30. Low bitrate options are 0.5 and 1 Mbps.

Announcements is global beside Standby. Play publishes to Program/Second Screen according to settings; live text edits update active text without resetting pause/clock. Stop removes the selected overlay; Saved Announcements can stop all. Closing the dialog does not stop active overlays.

## Outstanding validation
- Build on Windows using existing scripts. Test startup, saved settings, mix, all workspace modes and virtual camera on Windows 11.
- Windows 10 22H2: verify install without LAN, WebView2, audio, PowerPoint and Second Screen. No DirectShow backend is implemented; do not claim Windows 10 webcam broadcasting support.
- Test phone FPS changes on physical Android/iOS devices, LED output, and actual low-end laptops.
- Test Facebook built-in login, camera/mic permissions, live landscape and mobile replay. Chrome remains the fallback.
- Run a two-hour service rehearsal and export hardware diagnostics. Benchmarks alone do not guarantee performance.
