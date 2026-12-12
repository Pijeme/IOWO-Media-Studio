param([switch]$FunctionsOnly,[switch]$StatusOnly)
$ErrorActionPreference='Stop'

function Get-StudioFirewallHash([string]$Value){
    $sha=[Security.Cryptography.SHA256]::Create()
    try{return ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($Value)))).Replace('-','').Substring(0,12)}finally{$sha.Dispose()}
}
function Get-StudioFirewallPlan {
    param([string]$Program,[string]$Runtime,[string]$Address,[string]$Interface,[int]$Port,[int]$CertificatePort,[bool]$PublicWifi)
    $program=[IO.Path]::GetFullPath($Program);$runtime=[IO.Path]::GetFullPath($Runtime)
    $profileMask=if($PublicWifi){6}else{2}
    $prefix='IOWO Media Studio '+(Get-StudioFirewallHash $program.ToLowerInvariant())
    $route=Get-StudioFirewallHash ($Address+'|'+$Interface+'|'+$Port+'|'+$CertificatePort+'|'+$profileMask)
    $rules=@(
        [pscustomobject]@{Role='HTTPS';Program=$program;Protocol='TCP';LocalPorts=@([string]$Port,[string]$CertificatePort)},
        [pscustomobject]@{Role='WebRTC';Program=$runtime;Protocol='UDP';LocalPorts=@('Any')}
    )
    foreach($rule in $rules){
        $rule | Add-Member -NotePropertyName Address -NotePropertyValue $Address
        $rule | Add-Member -NotePropertyName Interface -NotePropertyValue $Interface
        $rule | Add-Member -NotePropertyName ProfileMask -NotePropertyValue $profileMask
        $rule | Add-Member -NotePropertyName Name -NotePropertyValue ($prefix+' '+$route+' '+$rule.Role)
    }
    return [pscustomobject]@{Prefix=$prefix;Rules=$rules;Profiles=if($PublicWifi){@('Private','Public')}else{@('Private')}}
}
function Test-StudioFirewallSet($Actual,$Expected){
    $left=@($Actual | ForEach-Object {[string]$_} | Sort-Object -Unique)
    $right=@($Expected | ForEach-Object {[string]$_} | Sort-Object -Unique)
    return (($left -join '|') -ieq ($right -join '|'))
}
function Test-StudioFirewallRule($Rule,$Expected){
    if(!$Rule -or [string]$Rule.Enabled -notin @('True','1') -or [string]$Rule.Direction -notin @('Inbound','1') -or [string]$Rule.Action -notin @('Allow','2')){return $false}
    if([string]$Rule.EdgeTraversal -notin @('Block','0') -or [int]$Rule.ProfileMask -ne $Expected.ProfileMask -or [string]$Rule.Service -ne 'Any'){return $false}
    if(![String]::Equals([string]$Rule.Program,$Expected.Program,[StringComparison]::OrdinalIgnoreCase)){return $false}
    $protocol=if([string]$Rule.Protocol -eq '6'){'TCP'}elseif([string]$Rule.Protocol -eq '17'){'UDP'}else{[string]$Rule.Protocol}
    if($protocol -ine $Expected.Protocol){return $false}
    return (Test-StudioFirewallSet $Rule.LocalAddresses @($Expected.Address)) -and
        (Test-StudioFirewallSet $Rule.RemoteAddresses @('LocalSubnet')) -and
        (Test-StudioFirewallSet $Rule.Interfaces @($Expected.Interface)) -and
        (Test-StudioFirewallSet $Rule.LocalPorts $Expected.LocalPorts) -and
        (Test-StudioFirewallSet $Rule.RemotePorts @('Any'))
}
function Get-StudioFirewallStates([string]$Prefix){
    $rules=@(Get-NetFirewallRule -PolicyStore ActiveStore -DisplayName ($Prefix+'*') -ErrorAction SilentlyContinue)
    foreach($rule in $rules){try{
        $application=$rule | Get-NetFirewallApplicationFilter -ErrorAction Stop
        $address=$rule | Get-NetFirewallAddressFilter -ErrorAction Stop
        $port=$rule | Get-NetFirewallPortFilter -ErrorAction Stop
        $interface=$rule | Get-NetFirewallInterfaceFilter -ErrorAction Stop
        $service=$rule | Get-NetFirewallServiceFilter -ErrorAction Stop
        [pscustomobject]@{Enabled=$rule.Enabled;Direction=$rule.Direction;Action=$rule.Action;EdgeTraversal=$rule.EdgeTraversalPolicy;ProfileMask=[int]$rule.Profile;Program=$application.Program;Service=$service.Service;Protocol=$port.Protocol;LocalPorts=@($port.LocalPort);RemotePorts=@($port.RemotePort);LocalAddresses=@($address.LocalAddress);RemoteAddresses=@($address.RemoteAddress);Interfaces=@($interface.InterfaceAlias)}
    }catch{# Unreadable rules cannot count as verified coverage.
    }}
}
function Get-StudioFirewallMissing($Plan,$States){
    foreach($expected in $Plan.Rules){if(!@($States | Where-Object {Test-StudioFirewallRule $_ $expected}).Count){$expected}}
}
if($FunctionsOnly){return}
$projectRoot=Split-Path -Parent $PSScriptRoot
$config=Get-Content -LiteralPath "$projectRoot\.state\network.json" -Raw | ConvertFrom-Json
$program=Join-Path $projectRoot 'build\IOWOLiveStudio.exe'
if(!(Test-Path -LiteralPath $program)){throw 'Studio executable was not found in this installation.'}
$address=$null
if(![Net.IPAddress]::TryParse($config.Address,[ref]$address) -or $address.AddressFamily -ne 'InterNetwork'){throw 'The saved phone network address is invalid.'}
$adapter=@([Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() | Where-Object {@($_.GetIPProperties().UnicastAddresses | Where-Object {$_.Address.ToString() -eq $config.Address}).Count -gt 0})
if($adapter.Count -ne 1){throw 'The selected local network address is no longer active. Configure the phone network again.'}
$runtimeRoots=@((Join-Path ${env:ProgramFiles(x86)} 'Microsoft\EdgeWebView\Application'),(Join-Path $env:LOCALAPPDATA 'Microsoft\EdgeWebView\Application'))
$runtime=@(foreach($runtimeRoot in $runtimeRoots){if(Test-Path -LiteralPath $runtimeRoot){foreach($version in Get-ChildItem -LiteralPath $runtimeRoot -Directory){$candidate=Join-Path $version.FullName 'msedgewebview2.exe';if(Test-Path -LiteralPath $candidate){Get-Item -LiteralPath $candidate}}}}) | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if(!$runtime){throw 'Installed Microsoft WebView2 runtime was not found.'}
$plan=Get-StudioFirewallPlan -Program $program -Runtime $runtime.FullName -Address $config.Address -Interface $adapter[0].Name -Port $config.Port -CertificatePort $config.CertificatePort -PublicWifi ($config.Mode -in @('wifi','hotspot') -and [bool]$config.AllowPublicWifi)
$missing=@(Get-StudioFirewallMissing $plan @(Get-StudioFirewallStates $plan.Prefix))
if($StatusOnly){[pscustomobject]@{ready=($missing.Count -eq 0);missing=@($missing | ForEach-Object {$_.Role});address=$config.Address};return}
if(!$missing.Count){Write-Output 'Existing local firewall access verified and reused. No administrator approval needed.';return}
$identity=[Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if(!$identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
    $setup=Start-Process -FilePath 'powershell.exe' -WindowStyle Hidden -Verb RunAs -Wait -PassThru -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$PSCommandPath+'"'))
    if($setup.ExitCode -ne 0){throw 'Firewall setup did not complete.'};return
}
foreach($rule in $missing){
    # Keep the other saved routes and separate installations intact.
    Get-NetFirewallRule -Name $rule.Name -ErrorAction SilentlyContinue | Remove-NetFirewallRule
    New-NetFirewallRule -Name $rule.Name -DisplayName $rule.Name -Direction Inbound -Action Allow -Profile $plan.Profiles -InterfaceAlias $rule.Interface -Protocol $rule.Protocol -LocalPort $rule.LocalPorts -LocalAddress $rule.Address -RemoteAddress LocalSubnet -Program $rule.Program -EdgeTraversalPolicy Block | Out-Null
}
if(@(Get-StudioFirewallMissing $plan @(Get-StudioFirewallStates $plan.Prefix)).Count){throw 'Windows did not apply the required local firewall access.'}
Write-Output 'Local firewall access prepared. Valid rules for other saved connections were retained.'
