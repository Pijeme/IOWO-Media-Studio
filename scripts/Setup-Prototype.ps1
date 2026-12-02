param([string]$Address)
$ErrorActionPreference='Stop'
& "$PSScriptRoot\Setup-Network.ps1" -Address $Address
$script=Join-Path $PSScriptRoot 'Complete-Install.ps1'
$operatorSid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$install=Start-Process -FilePath powershell.exe -WindowStyle Hidden -Verb RunAs -Wait -PassThru -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$script+'"'),'-OperatorSid',$operatorSid)
if($install.ExitCode -ne 0){throw 'Windows installation did not complete. See .state\install.log.'}
Write-Output 'Setup complete. Double-click Launch.cmd, then connect the two phones.'
