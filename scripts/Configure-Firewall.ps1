$ErrorActionPreference='Stop'
$identity=[Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if(!$identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
    $setup=Start-Process -FilePath 'powershell.exe' -WindowStyle Hidden -Verb RunAs -Wait -PassThru -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$PSCommandPath+'"'))
    if($setup.ExitCode -ne 0){throw 'Firewall setup did not complete.'};exit
}
$projectRoot=Split-Path -Parent $PSScriptRoot
$config=Get-Content -LiteralPath "$projectRoot\.state\network.json" -Raw | ConvertFrom-Json
$program=Join-Path $projectRoot 'build\IOWOLiveStudio.exe'
$rulePrefix='IOWO Live Studio Prototype'
Get-NetFirewallRule -DisplayName "$rulePrefix*" -ErrorAction SilentlyContinue | Remove-NetFirewallRule
New-NetFirewallRule -DisplayName "$rulePrefix HTTPS" -Direction Inbound -Action Allow -Profile Private -Protocol TCP -LocalPort $config.Port,$config.CertificatePort -LocalAddress $config.Address -RemoteAddress LocalSubnet -Program $program -EdgeTraversalPolicy Block | Out-Null
$runtimeRoot=Join-Path ${env:ProgramFiles(x86)} 'Microsoft\EdgeWebView\Application'
$runtime=Get-ChildItem -LiteralPath $runtimeRoot -Filter msedgewebview2.exe -Recurse | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if(!$runtime){throw 'Installed Microsoft WebView2 runtime was not found.'}
New-NetFirewallRule -DisplayName "$rulePrefix WebRTC" -Direction Inbound -Action Allow -Profile Private -Protocol UDP -LocalAddress $config.Address -RemoteAddress LocalSubnet -Program $runtime.FullName -EdgeTraversalPolicy Block | Out-Null
Get-NetConnectionProfile | Select-Object InterfaceAlias,NetworkCategory
Write-Output 'Rules allow the selected local network on the Private profile only. Set your trusted Ethernet network to Private in Windows Settings if needed.'
