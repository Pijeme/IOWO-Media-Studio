param([string]$Address,[ValidateSet('lan','wifi','hotspot')][string]$Mode='lan',[switch]$AllowPublicWifi)
$ErrorActionPreference='Stop'
if($Mode -eq 'hotspot'){Write-Host 'Phone hotspot test: connect the laptop and other camera phones to the same phone hotspot. The hotspot phone can also open its camera link.' -ForegroundColor Cyan}elseif($Mode -eq 'wifi'){Write-Host 'All Wi-Fi test: laptop and phones must join the same trusted router, outside guest Wi-Fi.' -ForegroundColor Cyan}else{Write-Host 'Recommended: laptop on LAN, phones on the same router Wi-Fi.' -ForegroundColor Cyan}
& (Join-Path $PSScriptRoot 'Setup-Network.ps1') -Address $Address -Mode $Mode -AllowPublicWifi:$AllowPublicWifi
& (Join-Path $PSScriptRoot 'Configure-Firewall.ps1')
Write-Host 'Laptop connection is ready. Pair or reconnect phones in Studio, then verify their video.' -ForegroundColor Green
