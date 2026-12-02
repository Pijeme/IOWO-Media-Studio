# Media Studio: Area Overseer account support

The desktop client sends the same activation request for every username; it
does not filter account roles. The website's Media Studio API currently
rejects any `sheet_accounts_cache.position` other than `Pastor` in
`media_studio_api.py`, function `account()` (reviewed source blob
`5c41291c4d9aad1fbf972db44fa3a80140ce4d54`). It also requires a nonempty
`sex` field as `church_id`. Some overseer records may not have a church ID,
so expanding the role check alone may still reject a valid overseer.

The website change is prepared in
[District 4 Tool PR #7](https://github.com/Pijeme/district4-tool/pull/7).
The PR allows `Area Overseer` and `AO` accounts with a nonempty area, keeps
existing Pastor account IDs, and scopes overseer accounts to their own username
and area. It has not yet been merged or deployed to the live website.

The implementation and review should address:

1. Extend the existing account lookup to recognize the website's supported
   Area Overseer role values, including `Area Overseer` and `AO`, after the
   same whitespace and case normalization used elsewhere. Confirm the actual
   production account fields and whether sub-area overseers are intended to
   have access before granting additional roles.
2. Give accounts without a church ID a stable, server-owned account scope
   based on their existing identity and area, without changing existing
   Pastor account IDs. Keep separate account scopes and do not create shared
   setlists between unrelated overseer and Pastor accounts accidentally.
3. Preserve password verification, revocation, rate limits, device limits,
   role checks on every authenticated call, and private lyric distribution.
   Do not add a client-side bypass or store passwords on the desktop.
4. Add website tests for Pastor and AO activation, a valid AO without a church
   ID, incorrect passwords, unauthorized roles, account separation, role or
   credential changes, and device revocation. Verify that account scope stays
   stable between activation and later status and lyric requests.
5. Deploy the website change and verify with an authorized AO account. Do not
   put real account passwords or device tokens in source files or test logs.

The existing website checkout with unrelated edits was not modified. The live
service was not modified. Cloud song synchronization remains a separate
unfinished desktop feature.
