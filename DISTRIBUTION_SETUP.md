# Preparing the first church distribution

Beta distribution workflow, not a signed MSI or a tested Windows installer. Build the full project on the maintainer's Windows laptop first. Confirm that every offline Bible translation is authorized for redistribution. The package script explicitly requires that confirmation, includes only the approved Bible database, and excludes private user workspaces. It preserves an existing installed Bible database on updates.

Run from the project folder:
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Build.ps1
powershell -ExecutionPolicy Bypass -File .\scripts\Package-Release.ps1 -AuthorizedBibleDistribution
```
The Bible source defaults to .state/bibles/bible.db. Supply -BibleDatabase if the approved database is elsewhere. Share the resulting ZIP privately with authorized users. Extract it first, then double-click Install.cmd. The graphical installer copies files into the current user's LocalAppData, checks package hashes, creates desktop and Start menu shortcuts, configures the LAN/camera components, and marks installation complete before optional VB-CABLE setup. If Windows restarts, launch Studio from the desktop. If WebView2 is missing, install the Evergreen Runtime from Microsoft's official page and retry. No Bible download is required. By default VB-CABLE is not redistributed: the optional setup downloads the official verified package when requested. Internet is needed for that download unless VB-CABLE is already installed. Only use -AuthorizedVBCableRedistribution when permission has been confirmed. The packager retries archive creation and publishes a ZIP only after checking its required entries.

On a fresh packaged installation the first-run wizard guides hardware recommendations, mandatory initial activation (IOWO account or single-use external code) and optional authorized lyric download, operating mode and equipment. It can be reopened from Settings > General. Voluntary mission-support message appears at most once per local calendar day for eligible IOWO users; the owner and external-code accounts are exempt.

Known limitations: no signed MSI/EXE distribution, WebView2 installer is not bundled, Windows 10 virtual camera remains unavailable, physical installation and restart tests are pending. A new build and package must be generated on the maintainer's laptop; the Bible database is intentionally not in GitHub.

The packager checks the SQLite signature and file hashes; the installed Bible still needs a real launch test to confirm its schema, editions and contents. The package is not digitally signed; distribute it only through a trusted channel.

## Optional single-file EXE

Install Inno Setup 6 from its official website. After generating the authorized ZIP, run:
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Package-SetupExe.ps1 -Package '.\build\distribution\<generated-release>.zip'
```
The wrapper verifies the release manifest and creates `build\distribution\IOWO-Media-Studio-Setup.exe`. It uses temporary extraction and runs the existing graphical installer as the current Windows user. Do not run the wrapper as administrator; individual driver/network tasks request elevation themselves. The graphical installer owns installation success, shortcuts and preserved workspaces; the wrapper is not an independent uninstaller. The EXE is unsigned and requires real Windows installation testing before distribution. WebView2 and optional VB-CABLE are not bundled by default.
