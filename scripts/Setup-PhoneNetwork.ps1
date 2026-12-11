param([string]$Address,[ValidateSet('lan','wifi')][string]$Mode='lan',[switch]$AllowPublicWifi)
$ErrorActionPreference='Stop'
if($Mode -eq 'wifi'){Write-Host 'All Wi-Fi test: laptop and phones must join the same trusted router, outside guest Wi-Fi.' -ForegroundColor Cyan}else{Write-Host 'Recommended: laptop on LAN, phones on the same router Wi-Fi.' -ForegroundColor Cyan}
& (Join-Path $PSScriptRoot 'Setup-Network.ps1') -Address $Address -Mode $Mode -AllowPublicWifi:$AllowPublicWifi
& (Join-Path $PSScriptRoot 'Configure-Firewall.ps1')
Write-Host 'Phone network is ready. Return to Studio and click Check again.' -ForegroundColor Green
