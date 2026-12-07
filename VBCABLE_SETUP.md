# VB-CABLE setup and distribution

The standard **VB-CABLE by VB-Audio** is a separate third-party dependency for
sending IOWO's custom software mix to Facebook's microphone input. IOWO does not
rename, modify or replace the vendor's driver. Custom IOWO audio-driver development
has been stopped at the user's request; it is not part of application setup.

Setup displays **VB-CABLE — FREE to download and try**, identifies it as
donationware, and links directly to the developer, donations and licensing terms.
Professional and organizational licensing conditions still apply. The wording is
not an exemption from those terms. Only the standard package is included, never
the separately licensed A+B or C+D products.

The original `VBCABLE_Driver_Pack46.zip` is stored unchanged under ignored
`build/dependencies/`. Obtain it using `scripts/Get-VBCable.ps1` when preparing
a distribution. Include that ZIP, these setup scripts, and this notice in the
distributed package. If the ZIP is absent, the installation option downloads the
same pinned package from the official VB-Audio HTTPS server.

Setup verifies the original ZIP's SHA-256 and the extracted installer's trusted
VB-Audio signature. It keeps the complete package, including the vendor's readme
and licence. **Install VB-CABLE** opens the vendor's own interactive installer with
Windows administrator approval. **Skip for now** leaves it uninstalled. Existing
standard VB-CABLE devices are detected and preserved, including 16-channel names;
IOWO never automatically uninstalls, reinstalls or changes Windows default devices.

VB-Audio instructs users to restart after installation. IOWO never initiates a
restart. After restarting, the software sends its broadcast mix to **CABLE Input**;
the operator selects **CABLE Output** as Facebook's microphone.

Run `scripts/Setup-VBCable.ps1` to reopen this setup later, or use the VB-CABLE
setup button in the app's audio settings. `-StatusOnly` only checks installed
endpoints; `-PrepareOnly` obtains/verifies the original ZIP without installing it.

Official source and terms checked 8 December 2026:

- https://vb-audio.com/Cable/
- https://vb-audio.com/Services/licensing.htm
- https://shop.vb-audio.com/en/content/3-Terms-of-use
