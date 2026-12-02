$ErrorActionPreference='Stop'
$identity=[Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if(!$identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
    $repair=Start-Process -FilePath powershell.exe -WindowStyle Hidden -Verb RunAs -Wait -PassThru -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$PSCommandPath+'"'))
    if($repair.ExitCode -ne 0){throw 'Camera repair did not complete. See .state\install.log.'};exit
}
& "$PSScriptRoot\Install-Camera.ps1"
& "$PSScriptRoot\Restart-CameraService.ps1"
$helper=Join-Path $env:ProgramFiles 'IOWO Live Studio\IOWOCamera.exe'
& $helper remove
if($LASTEXITCODE -ne 0){throw 'Failed to clear the previous IOWO camera registration.'}
& $helper start
if($LASTEXITCODE -ne 0){throw 'The updated IOWO camera could not start.'}
