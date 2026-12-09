; Single-file delivery wrapper. Install.ps1 owns installation and local state.
[Setup]
AppId=IOWO-Media-Studio-Package
AppName=IOWO Media Studio
AppVersion=Beta
AppPublisher=IOWO Media Studio
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.19045
CreateAppDir=no
Uninstallable=no
DisableProgramGroupPage=yes
DisableWelcomePage=yes
DisableReadyPage=yes
DisableFinishedPage=yes
CloseApplications=no
RestartApplications=no
RestartIfNeededByRun=no
OutputBaseFilename=IOWO-Media-Studio-Setup
Compression=lzma2
SolidCompression=yes
DiskSpanning=no
WizardStyle=modern

[Files]
Source: "Install.ps1"; DestDir: "{tmp}\IOWORelease"; Flags: ignoreversion deleteafterinstall
Source: "payload\*"; DestDir: "{tmp}\IOWORelease\payload"; Flags: ignoreversion recursesubdirs createallsubdirs deleteafterinstall

[Run]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -STA -ExecutionPolicy Bypass -File ""{tmp}\IOWORelease\Install.ps1"""; WorkingDir: "{tmp}\IOWORelease"; Flags: waituntilterminated runhidden; StatusMsg: "Opening IOWO Media Studio installation wizard..."
