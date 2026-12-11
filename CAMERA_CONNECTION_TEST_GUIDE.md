# Camera connection guide

LAN + router Wi-Fi remains the recommended setup. All Wi-Fi is available for compatible trusted networks. Phone Hotspot is marked Planned and is not enabled in version 0.2.3.

## Choose a connection

Open Settings > Camera settings. The connection controls appear above the camera list:

- **LAN (Recommended):** connect the laptop by Ethernet cable; connect phones to the same router's Wi-Fi.
- **All Wi-Fi:** connect the laptop and camera phones to the same router's Wi-Fi, outside guest Wi-Fi.
- **Share Wi-Fi:** show a joining QR for the selected wireless adapter. With LAN, choose the router's Wi-Fi once; Studio remembers the Windows profile identifier. Ethernet alone cannot identify a router's Wi-Fi password.
- **Help:** connection checks, laptop repair, Safari/Chrome instructions, router guidance, advanced setup, battery information and a diagnostic report.

Studio prepares a changed connection automatically and reuses a valid setup. Windows may request administrator approval for local firewall setup. If cameras are live, Studio asks before preparing a connection that would interrupt them. A short instruction beside Save settings explains the selected connection.

## Pair or reconnect a phone

Use **Pair phone** for a new camera, scan the QR and approve its camera number on the laptop. The first pairing screen explains browser prompts:

- Safari: Show Details > Visit this website > confirm.
- Android Chrome: Advanced > Proceed to the laptop address.
- Continue only when the address matches Studio's displayed laptop address. Allow camera access and tap Start camera.

The instructions can be hidden with Don't show again and reopened with Phone instructions. If camera access remains blocked, use Help > Advanced connection setup for the local certificate trust fallback. HTTPS remains enabled internally.

For an existing camera, use **Reconnect phone** and scan its current QR. This restores the saved device identity and camera number after a LAN/Wi-Fi address change. Do not reset working camera links just to change connection methods. Settings updates Remembered status immediately without discarding unsaved edits.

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

Same-laptop tests do not replace testing physical phones through a router. All Wi-Fi was also confirmed with the user's iPhone/Oppo after disabling router AP Isolation. Hotspot compatibility remains to be tested separately.
