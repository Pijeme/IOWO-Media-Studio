$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
. (Join-Path $projectRoot 'scripts\Configure-Firewall.ps1') -FunctionsOnly
function Assert([bool]$Value,[string]$Message){if(!$Value){throw $Message};Write-Output ('PASS '+$Message)}
function Fixture($Expected){return [pscustomobject]@{Enabled='True';Direction='Inbound';Action='Allow';EdgeTraversal='Block';ProfileMask=$Expected.ProfileMask;Program=$Expected.Program;Service='Any';Protocol=$Expected.Protocol;LocalPorts=$Expected.LocalPorts;RemotePorts=@('Any');LocalAddresses=@($Expected.Address);RemoteAddresses=@('LocalSubnet');Interfaces=@($Expected.Interface)}}
$options=@{Program='C:\Studio\build\IOWOLiveStudio.exe';Runtime='C:\WebView\1\msedgewebview2.exe';Interface='Wi-Fi';Port=8443;CertificatePort=8080;PublicWifi=$true}
$wifi=Get-StudioFirewallPlan @options -Address '192.168.1.12'
$hotspot=Get-StudioFirewallPlan @options -Address '10.143.17.252'
$states=@($wifi.Rules | ForEach-Object {Fixture $_})+@($hotspot.Rules | ForEach-Object {Fixture $_})
Assert (@(Get-StudioFirewallMissing $wifi $states).Count -eq 0) 'Returning to a prepared Wi-Fi network reuses verified permissions'
Assert (@(Get-StudioFirewallMissing $hotspot $states).Count -eq 0) 'Returning to a prepared hotspot reuses its permissions without removing Wi-Fi access'
Assert ($wifi.Prefix -eq $hotspot.Prefix -and $wifi.Rules[0].Name -ne $hotspot.Rules[0].Name) 'Different routes have independent names within this installation'
$unknown=Get-StudioFirewallPlan @options -Address '10.0.0.55'
Assert (@(Get-StudioFirewallMissing $unknown $states).Count -eq 2) 'A new address needs its own scoped permissions'
$options.Runtime='C:\WebView\2\msedgewebview2.exe';$upgraded=Get-StudioFirewallPlan @options -Address '192.168.1.12'
$missing=@(Get-StudioFirewallMissing $upgraded $states)
Assert ($missing.Count -eq 1 -and $missing[0].Role -eq 'WebRTC') 'A WebView runtime upgrade repairs only the changed program access'
foreach($change in @(@{Key='Enabled';Value='False'},@{Key='Action';Value='Block'},@{Key='Program';Value='C:\other.exe'},@{Key='LocalAddresses';Value=@('Any')},@{Key='RemoteAddresses';Value=@('Any')},@{Key='Interfaces';Value=@('Ethernet')},@{Key='ProfileMask';Value=0},@{Key='LocalPorts';Value=@('Any')},@{Key='Service';Value='OtherService'},@{Key='EdgeTraversal';Value='Allow'})){
 $rule=Fixture $wifi.Rules[0];$rule.($change.Key)=$change.Value
 Assert (!(Test-StudioFirewallRule $rule $wifi.Rules[0])) ('Invalid or overly broad '+$change.Key+' cannot be treated as verified access')
}
$rule=Fixture $wifi.Rules[0];$rule.Protocol=6;$rule.LocalPorts=@('8080','8443')
Assert (Test-StudioFirewallRule $rule $wifi.Rules[0]) 'Legacy TCP rules and reordered ports are reused after full filter validation'
Write-Output 'Firewall reuse checks passed using fixtures only. No elevation or real firewall changes.'
