param([string]$Address)
$ErrorActionPreference='Stop'
Write-Host 'Connect the laptop to the router using LAN. Keep phones on that router Wi-Fi.' -ForegroundColor Cyan
& (Join-Path $PSScriptRoot 'Setup-Network.ps1') -Address $Address
& (Join-Path $PSScriptRoot 'Configure-Firewall.ps1')
Write-Host 'Phone network is ready. Return to Studio and click Check again.' -ForegroundColor Green
