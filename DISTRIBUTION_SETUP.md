# Preparing the first church distribution

Beta Windows installation workflow. Build the full project on the maintainer's Windows laptop first. Confirm that every offline Bible translation is authorized for redistribution. The package script explicitly requires that confirmation, includes only the approved Bible database, and excludes private user workspaces. It preserves an existing installed Bible database on updates.

Run from the project folder:
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Build.ps1
powershell -ExecutionPolicy Bypass -File .\scripts\Package-Release.ps1 -AuthorizedBibleDistribution
```
The Bible source defaults to .state/bibles/bible.db. Supply -BibleDatabase if the approved database is elsewhere. Share the resulting ZIP privately with authorized users. Extract it first, then double-click Install.cmd. The graphical installer opens before any hardware discovery. A separate worker checks requirements and package hashes, copies files into the current user's LocalAppData, creates desktop and Start menu shortcuts, and records completion. The wizard stays responsive and shows the current operation, file count, percentage and elapsed time. Existing user workspaces are preserved.

The wizard automatically checks Windows and WebView2 before enabling **Install**, using a background process so the window remains responsive. Existing WebView2 installations show **WebView2: Already installed**; no download button is shown. The shared detector checks machine-wide 32-bit/64-bit installation folders and the current user's runtime folder, without recursively scanning the disk. If WebView2 is missing, **Download WebView2** appears. Install Microsoft's Evergreen Runtime from that page, then click **Check again**. The wizard checks again without restarting or copying any application files prematurely. A failed check shows an error and retry option rather than claiming the runtime is missing.

After copying finishes, use **Camera / LAN setup** for phone cameras and the virtual camera, and **Optional VB-CABLE setup** for Facebook audio. These buttons open separate visible setup windows; follow their messages and Windows approval prompts. The Studio wizard does not wait on these equipment operations. Finish them before using their features. If Windows restarts, launch Studio from the desktop. No Bible download is required. By default VB-CABLE is not redistributed: optional setup downloads the official verified package when requested. Internet is needed for that download unless VB-CABLE is already installed. Only use -AuthorizedVBCableRedistribution when permission has been confirmed. The packager retries archive creation and publishes a ZIP only after checking its required entries.

On a fresh packaged installation the first-run wizard guides hardware recommendations, mandatory initial activation (IOWO account or single-use external code) and optional authorized lyric download, operating mode and equipment. It can be reopened from Settings > General. Voluntary mission-support message appears at most once per local calendar day for eligible IOWO users; the owner and external-code accounts are exempt.

Known limitations: no signed MSI/EXE distribution, WebView2 installer is not bundled, Windows 10 virtual camera remains unavailable, fresh-computer equipment installation and restart tests are pending. A new build and package must be generated on the maintainer's laptop; the Bible database is intentionally not in GitHub.

The packager checks the SQLite signature and file hashes; the installed Bible still needs a real launch test to confirm its schema, editions and contents. The package is not digitally signed; distribute it only through a trusted channel.

## Optional single-file EXE

Install Inno Setup 6 from its official website. After generating the authorized ZIP, run:
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Package-SetupExe.ps1 -Package '.\build\distribution\<generated-release>.zip'
```
The wrapper verifies the release manifest and creates `build\distribution\IOWO-Media-Studio-Setup.exe`. Use `-OutputDirectory` to create a new build without overwriting an older installer. The wrapper always takes the current `Install.ps1`, `Install-Core.ps1`, shared `WebView2.ps1` helper and `Setup.iss` from the repository, even when reusing an existing verified release ZIP. It shows extraction progress, then opens the graphical installer as the current Windows user and checks its exit code. Do not run the wrapper as administrator; individual driver/network tasks request elevation themselves. The graphical installer owns installation success, shortcuts and preserved workspaces; the wrapper is not an independent uninstaller. The EXE is unsigned. WebView2 and optional VB-CABLE are not bundled by default.

## Virtual camera installation from Studio

On Windows 11, open Settings > Camera settings > Help > Install Virtual Camera. Finish any broadcast first and approve Windows administrator access. This runs the existing camera-only installation script without configuring LAN, Wi-Fi, firewall or audio. When it succeeds, close and reopen Studio in Full Media Studio mode to initialize its machine-wide frame mailbox, then reopen the broadcasting browser. A failure or cancelled elevation is shown in Help; camera setup details are in `.state/install.log`. Windows 10 remains unsupported for this virtual webcam. The button does not claim that the camera is enumerated by the browser until it has actually been started and checked.

## Publishing in-app updates

Use `Package-Release.ps1 -UpdateOnly` for public update releases. These packages
contain application files only, require an existing Studio installation and keep
the installed Bible/media libraries. They include no Bible corpus or private state.
The full installer for initial installation remains a separate private package.

The app reads the latest stable public release from
`https://api.github.com/repos/Pijeme/IOWO-Media-Studio/releases/latest`.
An ordinary Git push does not publish an update. An empty release feed is shown
as "No public Studio releases have been published yet."

1. Increment `AppVersion.Current` and both assembly versions in
   `src/desktop/AppUpdates.cs`. Keep all three consistent (for example `0.2.2`
   and `0.2.2.0`). Build and test before packaging.
2. Generate a fresh authorized release ZIP and setup EXE using the instructions
   above, in a new output directory. Include `scripts/Start-AppUpdate.ps1` and
   `web/app-updates.js`; the packager includes these. Never rewrap an old payload
   and label it as a newer app version.
3. Create a GitHub Release tagged exactly `v0.2.2` (use the actual new version).
   Upload the EXE as **IOWO-Media-Studio-Setup.exe** and write release notes.
   Publish as a normal stable release after testing; drafts and prereleases are
   ignored. GitHub must supply the asset's `sha256:` digest before it is offered.
4. Users choose Settings → System & updates → Check for updates. Downloads show
   progress and can be cancelled. They install after finishing their service.

The updater uses the existing per-user installer and does not configure equipment
or install drivers. Its handoff rechecks the hash, waits up to 90 seconds for the
old app to exit, backs up application files and settings/databases, and opens the
installer. Successful setup reopens Studio. On installer cancellation/failure it
restores the previous program files; backup data is retained for recovery.
Backups are in `.state/update-backups/`. Cached videos and WebView2 profiles are
not duplicated. Startup checks are enabled by default and check the official
release feed shortly after each launch. If a newer version is found, a popup
shows its version and release notes once per version per launch, waiting until
other dialogs close. View update opens Settings > System & updates with the
release notes expanded; Remind me later dismisses the popup until the next
launch. If offline, a previously validated newer release can still be shown;
ordinary errors and current versions do not open a popup. Automatic checks can
be disabled in Settings and never download/install without user action. Older installations need one
initial upgrade containing the updater. There is no updater in the older EXE
already distributed to friends.

Verification:

```powershell
.\build\AppUpdateTests.exe
.\build\SongStudioIntegration.exe --updates-only
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-AppUpdateHandoff.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-AppUpdateRoundTrip.ps1
```

The update UI checks use synthetic feed/installer data in a temporary workspace.
They cover startup version/notes, plain-text rendering, dialog deferral,
dismissal, fresh checks, validated offline fallback and the disabled preference,
alongside download/cancellation and declined-install safety. They do not fetch
or execute a public installer.

These checks validate release/installer verification and the update UI. The round
trip uses disposable test apps/installers to exercise success, failure rollback,
unexpected-version rollback, preserved databases and reopening the right app.
No real Studio installer or user workspace is used. Test the full published
installer round trip separately before distributing a release broadly.

## Installer diagnostics and regression checks

**Open setup logs** opens the current session's logs. They persist under `%LOCALAPPDATA%\IOWO Media Studio Installer\Logs` after the EXE removes its temporary extraction folder. Each session contains the wizard transcript, worker operation log, worker errors and final progress JSON. If extraction or launching fails before the wizard appears, run the EXE with `/LOG` for Inno Setup's temporary-folder log. Errors and cancellation return a nonzero wrapper exit code. A five-minute worker timeout reports failure instead of waiting indefinitely; retry after checking logs.

Run the isolated package checks on Windows with WebView2 installed:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Test-Installer.ps1 -Package '<release.zip>'
.\build\distribution\IOWO-Media-Studio-Setup.exe /SILENT /SELFTEST /LOG
```

The first command verifies runtime detection, download-button visibility, the real wizard with a simulated missing runtime, startup checks that copy no files, fresh installation, every copied file hash, preservation of an existing workspace/Bible, damaged-file rejection and path-traversal rejection. The EXE self-test opens the actual wizard, automatically checks requirements and installs only to a unique temporary folder, records UI timer heartbeats and runtime/download-button state, and exits. It creates no shortcuts, changes no drivers/network settings and does not open Studio. Its report and logs are in `%TEMP%\IOWO-Installer-SelfTest` (`latest.json` identifies the session). Temporary self-test installations remain there for inspection. These checks do not replace testing equipment setup and restart on a recipient's computer.
