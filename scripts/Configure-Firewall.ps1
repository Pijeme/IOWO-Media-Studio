$ErrorActionPreference='Stop'
$identity=[Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if(!$identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
    $setup=Start-Process -FilePath 'powershell.exe' -WindowStyle Hidden -Verb RunAs -Wait -PassThru -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$PSCommandPath+'"'))
    if($setup.ExitCode -ne 0){throw 'Firewall setup did not complete.'};exit
}
$projectRoot=Split-Path -Parent $PSScriptRoot
$config=Get-Content -LiteralPath "$projectRoot\.state\network.json" -Raw | ConvertFrom-Json
$program=Join-Path $projectRoot 'build\IOWOLiveStudio.exe'
if(!(Test-Path -LiteralPath $program)){throw 'Studio executable was not found in this installation.'}
$address=$null
if(![Net.IPAddress]::TryParse($config.Address,[ref]$address) -or $address.AddressFamily -ne 'InterNetwork'){throw 'The saved phone network address is invalid.'}
# Separate installations must not erase each other's rules.
$sha=[Security.Cryptography.SHA256]::Create()
try{$key=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($program.ToLowerInvariant())))).Replace('-','').Substring(0,12)}finally{$sha.Dispose()}
$rulePrefix='IOWO Media Studio '+$key
$profiles=@('Private')
if($config.Mode -in @('wifi','hotspot') -and $config.AllowPublicWifi){$profiles+= 'Public'}
$adapter=@([Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() | Where-Object {@($_.GetIPProperties().UnicastAddresses | Where-Object {$_.Address.ToString() -eq $config.Address}).Count -gt 0})
if($adapter.Count -ne 1){throw 'The selected local network address is no longer active. Configure the phone network again.'}
$runtimeRoots=@((Join-Path ${env:ProgramFiles(x86)} 'Microsoft\EdgeWebView\Application'),(Join-Path $env:LOCALAPPDATA 'Microsoft\EdgeWebView\Application'))
$runtime=@(foreach($runtimeRoot in $runtimeRoots){if(Test-Path -LiteralPath $runtimeRoot){foreach($version in Get-ChildItem -LiteralPath $runtimeRoot -Directory){$candidate=Join-Path $version.FullName 'msedgewebview2.exe';if(Test-Path -LiteralPath $candidate){Get-Item -LiteralPath $candidate}}}}) | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if(!$runtime){throw 'Installed Microsoft WebView2 runtime was not found.'}
Get-NetFirewallRule -DisplayName "$rulePrefix*" -ErrorAction SilentlyContinue | Remove-NetFirewallRule
New-NetFirewallRule -DisplayName "$rulePrefix HTTPS" -Direction Inbound -Action Allow -Profile $profiles -InterfaceAlias $adapter[0].Name -Protocol TCP -LocalPort $config.Port,$config.CertificatePort -LocalAddress $config.Address -RemoteAddress LocalSubnet -Program $program -EdgeTraversalPolicy Block | Out-Null
New-NetFirewallRule -DisplayName "$rulePrefix WebRTC" -Direction Inbound -Action Allow -Profile $profiles -InterfaceAlias $adapter[0].Name -Protocol UDP -LocalAddress $config.Address -RemoteAddress LocalSubnet -Program $runtime.FullName -EdgeTraversalPolicy Block | Out-Null
Get-NetConnectionProfile | Select-Object InterfaceAlias,NetworkCategory
Write-Output ('Rules allow only this installation on its selected adapter, local address and subnet. Profiles: '+($profiles -join ', ')+'. Windows network categories were not changed.')
