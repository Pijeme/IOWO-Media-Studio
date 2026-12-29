; Single-file delivery wrapper. Install.ps1 owns installation and local state.
#ifndef StudioVersion
  #define StudioVersion "0.2.14"
#endif
[Setup]
AppId=IOWO-Media-Studio-Package
AppName=Worship Media Studio
AppVersion={#StudioVersion}
VersionInfoVersion={#StudioVersion}.0
AppPublisher=Worship Media Studio
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.19045
CreateAppDir=no
Uninstallable=no
DisableProgramGroupPage=yes
DisableWelcomePage=no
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
Source: "Install-Core.ps1"; DestDir: "{tmp}\IOWORelease"; Flags: ignoreversion deleteafterinstall
Source: "WebView2.ps1"; DestDir: "{tmp}\IOWORelease"; Flags: ignoreversion deleteafterinstall
Source: "payload\*"; DestDir: "{tmp}\IOWORelease\payload"; Flags: ignoreversion recursesubdirs createallsubdirs deleteafterinstall

[Code]
var
  InstallFailed: Boolean;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode, I: Integer;
  Arguments: String;
begin
  if CurStep <> ssPostInstall then Exit;
  WizardForm.StatusLabel.Caption := 'Opening the Studio installation wizard...';
  WizardForm.FilenameLabel.Caption := 'Follow progress in the separate Studio installation window.';
  Arguments := '-NoProfile -STA -ExecutionPolicy Bypass -File "' + ExpandConstant('{tmp}\IOWORelease\Install.ps1') + '"';
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/SELFTEST') = 0 then Arguments := Arguments + ' -SelfTest';
  if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'), Arguments,
    ExpandConstant('{tmp}\IOWORelease'), SW_SHOWNORMAL, ewWaitUntilTerminated, ResultCode) then begin
    InstallFailed := True;
    SuppressibleMsgBox('Windows could not open the Studio installation wizard. Error: ' + IntToStr(ResultCode) + '. Run Setup again with /LOG to record diagnostics.', mbError, MB_OK, IDOK);
  end else if ResultCode = 2 then begin
    InstallFailed := True;
    Log('Studio installation was cancelled by the user.');
  end else if ResultCode <> 0 then begin
    InstallFailed := True;
    SuppressibleMsgBox('Studio installation did not complete. Open setup logs in the Studio wizard, or find them in LocalAppData\IOWO Media Studio Installer\Logs. Error code: ' + IntToStr(ResultCode), mbError, MB_OK, IDOK);
  end;
end;

function GetCustomSetupExitCode: Integer;
begin
  Result := 0;
  if InstallFailed then Result := 1;
end;
