param([string]$OperatorSid,[switch]$SkipNetwork,[switch]$SkipCamera,[switch]$DeferVBCable)
$ErrorActionPreference='Stop'
$build=[int](Get-CimInstance Win32_OperatingSystem).BuildNumber
$state=Join-Path (Split-Path -Parent $PSScriptRoot) '.state'
New-Item -ItemType Directory -Path $state -Force | Out-Null
$warnings=@()
if($build -ge 22000 -and !$SkipCamera){
    try{& "$PSScriptRoot\Install-Camera.ps1" -OperatorSid $OperatorSid}
    catch{$warnings+=('Virtual camera setup: '+$_.Exception.Message)}
}else{$warnings+='Virtual camera setup skipped: Windows 10 or presentation-only setup. Other Studio features remain available.'}
if(!$SkipNetwork){try{& "$PSScriptRoot\Configure-Firewall.ps1"}catch{$warnings+=('Phone network firewall: '+$_.Exception.Message)}}
else{$warnings+='Phone network setup skipped. Configure Ethernet and run Setup.cmd again when needed.'}
if(!$DeferVBCable){try{& "$PSScriptRoot\Setup-VBCable.ps1" -SkipIfInstalled}catch{$warnings+=('Virtual audio cable: '+$_.Exception.Message)}}
if($warnings.Count){$warnings | Set-Content -LiteralPath (Join-Path $state 'compatibility-warnings.txt') -Encoding UTF8;foreach($warning in $warnings){Write-Warning $warning}}
else{Remove-Item -LiteralPath (Join-Path $state 'compatibility-warnings.txt') -ErrorAction SilentlyContinue}
