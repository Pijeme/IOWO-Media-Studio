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

## Installer diagnostics and regression checks

**Open setup logs** opens the current session's logs. They persist under `%LOCALAPPDATA%\IOWO Media Studio Installer\Logs` after the EXE removes its temporary extraction folder. Each session contains the wizard transcript, worker operation log, worker errors and final progress JSON. If extraction or launching fails before the wizard appears, run the EXE with `/LOG` for Inno Setup's temporary-folder log. Errors and cancellation return a nonzero wrapper exit code. A five-minute worker timeout reports failure instead of waiting indefinitely; retry after checking logs.

Run the isolated package checks on Windows with WebView2 installed:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Test-Installer.ps1 -Package '<release.zip>'
.\build\distribution\IOWO-Media-Studio-Setup.exe /SILENT /SELFTEST /LOG
```

The first command verifies runtime detection, download-button visibility, the real wizard with a simulated missing runtime, startup checks that copy no files, fresh installation, every copied file hash, preservation of an existing workspace/Bible, damaged-file rejection and path-traversal rejection. The EXE self-test opens the actual wizard, automatically checks requirements and installs only to a unique temporary folder, records UI timer heartbeats and runtime/download-button state, and exits. It creates no shortcuts, changes no drivers/network settings and does not open Studio. Its report and logs are in `%TEMP%\IOWO-Installer-SelfTest` (`latest.json` identifies the session). Temporary self-test installations remain there for inspection. These checks do not replace testing equipment setup and restart on a recipient's computer.
