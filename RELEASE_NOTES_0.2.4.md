# IOWO Media Studio 0.2.4

This update adds phone hotspot camera support and independent saved camera memories for each connection type.

Refreshed installer, 12 December 2026: valid local firewall permissions are now checked and reused before requesting administrator access. Switching connection types retains the other saved connections' rules instead of deleting them. New addresses, changed runtimes or missing/changed rules can still require Windows approval. The version remains 0.2.4; users already on 0.2.4 must run the refreshed installer manually to receive this fix.

- Choose LAN, All Wi-Fi or Phone Hotspot in Camera settings. LAN remains the recommended setup.
- Each connection type keeps its own paired phones, names, camera numbers and capture settings. Existing camera records are preserved in LAN. All Wi-Fi and Hotspot start empty until you pair phones for those types. Switching back restores the selected type's records.
- Phone browser pairing memories are separate for each connection type. Old bookmarks direct you to the currently selected type without replacing another type's saved identity. Use the current Reconnect phone QR for an existing assignment.
- Camera settings includes connection instructions, Share Wi-Fi and Help with browser guidance, connection checks, repair controls and credential-free diagnostic reports.
- Wi-Fi sharing follows the selected wireless adapter. Passwords are read only when Share Wi-Fi is opened.
- Hotspot Help distinguishes the hotspot phone from other connected camera phones when its gateway address can identify it.
- A stalled phone signalling connection retries automatically, including after returning to the browser or coming back online. Recovery preserves saved assignments.
- Network changes remain explicit; Studio does not switch Windows Wi-Fi or change router/hotspot settings.

Pair each phone once per connection type. After updating, existing LAN assignments remain available; pair separately when first using All Wi-Fi or Hotspot. Safari/iPhone battery percentage remains unavailable because the browser does not expose it.

The update preserves local libraries and settings. It contains application files only and requires an existing Studio installation. No private lyrics, Bible database, camera credentials or personal media are included.

Validated with automated camera-memory, connection, reconnection and updater checks. The user confirmed All Wi-Fi and a TECNO phone hotspot working; three camera feeds were observed on the hotspot in a short session. Test your actual devices before a live service. Recent connection-health and rendering-performance recommendations are future work and are not included here.
