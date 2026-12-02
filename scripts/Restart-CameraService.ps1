$ErrorActionPreference='Stop'
$identity=[Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if(!$identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
    $restart=Start-Process -FilePath powershell.exe -WindowStyle Hidden -Verb RunAs -Wait -PassThru -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$PSCommandPath+'"'))
    if($restart.ExitCode -ne 0){throw 'Windows camera-service restart failed.'};exit
}
Restart-Service -Name FrameServer -Force
Write-Output 'Windows Camera Frame Server restarted. Other open camera previews may need to reconnect.'
