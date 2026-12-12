# Phone Hotspot guide

Phone Hotspot is available in version 0.2.4 alongside LAN and All Wi-Fi. LAN remains recommended for live services. Test the actual phones and their hotspot before relying on this setup during a service.

## Prepare when convenient

1. Turn on Personal Hotspot on the iPhone 13. Join that hotspot on the laptop and Oppo using their normal Wi-Fi settings. Leave Ethernet disconnected during this test so it does not mask a wireless problem.
2. Open Studio. In Settings > Camera settings, select **Hotspot** and confirm only after Windows has joined it. Studio uses the selected active Wi-Fi adapter; no fixed hotspot IP is assumed. Windows may request administrator approval for local firewall access.
3. Hotspot has its own camera memory. Pair each phone once for Hotspot using **Pair phone** and approve it on the laptop; LAN and All Wi-Fi assignments are kept separately. On later visits, use **Reconnect phone**, scan its current QR, open Safari/Chrome, and start the camera. Do not reset other memories to change networks.
4. Test the hotspot iPhone camera first, then the Oppo. Switch between them and check reconnection after reopening a camera page. Open **Help** to compare the hotspot phone camera and other connected phone camera checks.
5. Only after both are stable, test Facebook with mobile internet available. Camera video/signalling stays local; Facebook broadcasting, updates and other online features need internet. Mobile hotspot availability without mobile data depends on the phone; it has not been verified here.

Studio does not switch Windows Wi-Fi, enable phone tethering, or change phone hotspot settings. Do not disconnect the working internet connection merely to test while development assistance still needs it.

## Understand the checks

**Laptop ready** confirms the selected local listener, not end-to-end camera compatibility. The hotspot phone is recognized by its source matching the selected Wi-Fi adapter's gateway when possible. The checks are informational and do not grant approval or bypass authentication.

If the hotspot phone works but the Oppo does not, the phone hotspot may restrict client-to-client access. Check both phones joined the intended hotspot, camera permissions and local firewall access before drawing that conclusion. If that hotspot prevents the required communication, use LAN/router Wi-Fi or try a different hotspot host.

Saved reconnect links retain the selected type's camera identity and credentials while its laptop address changes. An old browser bookmark may still point to another network or camera memory; scan the current Reconnect QR. Legacy camera records are retained in LAN; a new Hotspot or Wi-Fi memory starts empty. iPhone Safari battery percentage remains unavailable because the browser does not expose it.

The camera page retries a stalled signalling socket after 35 seconds without a response, and checks again when returning to the foreground or the browser reports coming online. This can recover a temporary local interruption; it cannot keep a phone's hotspot enabled or restore Wi-Fi after the operating system disconnects it. The observed physical camera success was followed by a disconnect; its cause is unconfirmed. Apple describes Personal Hotspot as sharing cellular data and notes that unused hotspot connections can disconnect to conserve battery: https://support.apple.com/en-gb/guide/iphone/iph45447ca6/27/ios

## Verification scope

Automated checks cover mode selection and cancellation, dynamic adapter addresses, host/client diagnostics, independent camera memories, saved camera identities, local subnet restrictions, browser signalling and two synthetic video feeds. The user confirmed All Wi-Fi and Hotspot working. A physical TECNO hotspot supported three camera feeds in a short observation. Earlier iPhone-host testing connected successfully but later disconnected for an unconfirmed reason. No real network setup is run by the isolated UI tests.
