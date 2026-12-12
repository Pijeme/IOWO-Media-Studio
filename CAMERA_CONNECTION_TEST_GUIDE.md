# Camera connection guide

LAN + router Wi-Fi remains the recommended setup. Version 0.2.4 enables All Wi-Fi and Phone Hotspot for compatible trusted networks. See [HOTSPOT_TEST_GUIDE.md](HOTSPOT_TEST_GUIDE.md) before testing your phones.

## Choose a connection

Open Settings > Camera settings. The connection controls appear above the camera list:

- **LAN (Recommended):** connect the laptop by Ethernet cable; connect phones to the same router's Wi-Fi.
- **All Wi-Fi:** connect the laptop and camera phones to the same router's Wi-Fi, outside guest Wi-Fi.
- **Hotspot:** join the phone's hotspot in Windows first, then select Hotspot. Pair once for this connection type, then reconnect saved cameras using their current laptop links. Test the hotspot phone and other phones before broadcasting.
- **Share Wi-Fi:** show a joining QR for the selected wireless adapter. With LAN, choose the router's Wi-Fi once; Studio remembers the Windows profile identifier. Ethernet alone cannot identify a router's Wi-Fi password.
- **Help:** connection checks, laptop repair, Safari/Chrome instructions, router guidance, advanced setup, battery information and a diagnostic report.

Studio prepares a changed connection automatically. The refreshed 0.2.4 installer verifies and reuses existing local firewall permissions before requesting administrator approval; preparing another connection retains valid rules for previous connections. A new address, changed WebView runtime, or missing/changed permissions can still require approval. If cameras are live, Studio asks before preparing a connection that would interrupt them. A short instruction beside Save settings explains the selected connection.

## Pair or reconnect a phone

Use **Pair phone** for a new camera, scan the QR and approve its camera number on the laptop. The first pairing screen explains browser prompts:

- Safari: Show Details > Visit this website > confirm.
- Android Chrome: Advanced > Proceed to the laptop address.
- Continue only when the address matches Studio's displayed laptop address. Allow camera access and tap Start camera.

The instructions can be hidden with Don't show again and reopened with Phone instructions. If camera access remains blocked, use Help > Advanced connection setup for the local certificate trust fallback. HTTPS remains enabled internally.

Each connection type has its own camera memory. Existing legacy assignments remain in LAN; All Wi-Fi and Hotspot start with zero saved phones until paired for that type. Switching back restores that type's saved cameras, names and capture settings. Resetting a phone in one memory does not reset the other memories. The selected memory is retained on restart, including when its adapter is unavailable. Switching types closes the previous camera connections and protects unsaved settings with a confirmation.

For a camera already saved in the selected type, use **Reconnect phone** and scan its current QR. This restores its identity after that type's laptop address changes. Pair once separately for each connection type you use. The browser stores LAN, Wi-Fi and Hotspot identities separately even when their laptop address is identical. Do not reset working camera links just to change connection methods. Settings updates Remembered status immediately without discarding unsaved edits.

## Router restrictions

Some networks prevent communication between wireless devices. A phone-page timeout can indicate isolation, a firewall issue or another network problem; it does not prove the cause.

For the Huawei HG8145X6-10 / PLDT router verified during development, inspect WLAN > Multiple SSIDs > AP Isolation. Disable it for the trusted camera Wi-Fi when necessary. Check both bands in use. Menus differ by firmware. Studio can open the router's local management page but does not read passwords or alter router settings.

## Battery and diagnostics

Supported browsers send battery percentage and charging status. Safari/iOS does not expose the Battery Status API to this camera page; Studio displays Battery unavailable with an explanation. No estimated battery percentage is substituted.

Help can copy a diagnostic report containing connection/status fields. Passwords, certificates, phone IDs, full phone links and pairing tokens are excluded. Wi-Fi passwords are read only after Share Wi-Fi is explicitly opened, and are cleared from the dialog when it closes.

## Development verification

Build with `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Build.ps1 -SkipNative`.

- `build/ProtocolTests.exe`: local/subnet protections, adapter validation and identity-preserving reconnect URLs.
- `build/SongStudioIntegration.exe --phone-network`: isolated camera UI, automatic configuration requests, sharing, repair, diagnostic redaction and compact layout; no real network changes or clipboard writes.
- `build/PhoneConnectionChecks.exe`: local HTTP/HTTPS, signalling and a synthetic camera against a configured project Wi-Fi server.
- `build/NetworkTests.exe --two`: two synthetic phones, camera streaming, pairing/restart, battery reporting and reconnection across browser origins.
- `build/NetworkTests.exe --two --hotspot`: exercise hotspot server mode with two synthetic phones on the current adapter, without changing the saved network configuration. This does not simulate a physical hotspot's routing restrictions.

Same-laptop tests do not replace testing physical phones. All Wi-Fi was confirmed with the user's iPhone/Oppo after disabling router AP Isolation. A physical TECNO hotspot setup supported three camera feeds in a short live observation. The user confirmed both Wi-Fi and Hotspot working; this does not establish compatibility with every phone or service-length reliability.
