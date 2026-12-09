# Facebook Live information

Live → Broadcast Dashboard now has a read-only **Connect statistics…** connection.
The working webcam / virtual camera broadcasting flow is unchanged. Use
**Open Live Producer** to start or stop a broadcast in your normal browser.

## Connect an authorized broadcast

1. Obtain a Meta access token through your own registered Meta app / Graph API
   Explorer, authorized to read your live video. Never enter a Facebook password.
2. Open **Connect statistics…** and enter the numeric Live Video ID shown by
   Live Producer and the authorized token. A share URL is not a Video ID.
3. Optional: **Remember securely for this Windows user** stores the connection
   with Windows DPAPI under ignored `.state/facebook-live.dat`. Otherwise the
   token lasts only for this application session. Disconnect deletes the file.

This advanced connection does not implement a public OAuth app registration or
obtain permissions on your behalf. A distributable one-click Facebook sign-in
still needs an organization-owned Meta app and its approved permissions. A token
does not guarantee access to a particular personal-profile broadcast. If Meta
rejects the account, video or field, the app reports the limitation; local audio,
video, virtual camera and manual service timer continue working independently.

## Displayed information

The client uses Graph API **v27.0**, read-only HTTPS requests with an Authorization
header, and no redirects. Tokens never enter URLs, WebView state, browser storage,
mobile controller state or diagnostic output. API error text is not echoed back.

When authorized, it displays the title, broadcast status, current live viewers,
reaction count, comment summary, five recent comments, and the successful update
time. Missing fields are **Not available**, including shares and Facebook-reported
duration. **Peak observed by this app** is explicitly a sampled maximum during
this connection, not Facebook's official peak. Recent comments are displayed as
plain text and are not saved to disk.

Updates normally run every 15 seconds. Transient failures and rate limits back off
to 30, 60 and 120 seconds; expired authorization stops automatic requests until
reconnected. Last successful data is visibly marked **stale** after a failure.
Disconnect clears the displayed broadcast information.

## Verification and limits

Tests cover real DPAPI save/restore, session-only credentials, request construction,
authorized response parsing, missing permissions, expired tokens and rate limits.
Desktop bridge checks cover zero viewers, safe comment rendering, stale state,
disconnect and preservation of audio / Program. They use original fixtures and
injected transports, not a user's Facebook token. No authenticated live broadcast
has been tested with this connector yet.

Meta references checked on 7 December 2026:

- [Live Video API](https://developers.facebook.com/docs/live-video-api/)
- [Live Video reactions](https://developers.facebook.com/docs/graph-api/reference/live-video/reactions/)
- [Live Video comments](https://developers.facebook.com/docs/graph-api/reference/live-video/comments/)
- [User Live Videos restrictions](https://developers.facebook.com/docs/graph-api/reference/user/live_videos/)
- [Graph API Explorer](https://developers.facebook.com/tools/explorer/)

## Monitor troubleshooting (December 9, 2026)

Opening Live Producer does not authorize Graph API access. Use Live Producer itself to see live statistics immediately without configuring a developer token. For the integrated monitor, supply a token authorized for the target Page/live video and the actual Live Video ID, not a stream key or share URL. If a combined metadata request is rejected, the monitor checks the video ID and attempts individual fields; missing optional fields do not erase permitted information. Reaction and comment edges explicitly request total_count. The Live Video comment summary is labelled commenters in accordance with Meta's Live Video edge documentation; recent comments are separate. Failed first requests leave manual refresh available for retryable errors. New connections clear the prior video's display and expired credentials require reconnection. Windows compilation and a real authorized broadcast remain necessary to verify end-to-end functionality.

## Built-in browser (experimental)

Live → Facebook Live & Monitoring offers an on-demand isolated Chromium WebView2 browser, explicit Google Chrome launch, and the default browser. The embedded browser lives in the former Broadcast Dashboard space. Its separate WebView2 profile has no Studio host mapping, messages, host objects or shared buffers. Only HTTPS Facebook top-level navigation is accepted; unsupported login popups or external navigation require Chrome. Camera and microphone permission prompts are handled by the browser. Closing/reloading/back navigation prompts the operator because it can interrupt a broadcast. Switching workspaces hides, rather than destroys, the browser; do not assume hidden playback is guaranteed without testing. No changes to the 1280×720 virtual camera or audio routing. The advanced API connection and local statistics remain available. Test login, permission prompts, virtual camera and mic, live mobile landscape and replay landscape before relying on embedded broadcasting. Chrome is the verified operator alternative; WebView2 is not identical to Chrome. Announcements opens from beside Standby; audio diagnostics opens in Settings → Audio rather than a separate Live tab.
