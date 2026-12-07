param([string]$OperatorSid)
$ErrorActionPreference='Stop'
& "$PSScriptRoot\Install-Camera.ps1" -OperatorSid $OperatorSid
& "$PSScriptRoot\Configure-Firewall.ps1"
& "$PSScriptRoot\Setup-VBCable.ps1" -SkipIfInstalled
