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
