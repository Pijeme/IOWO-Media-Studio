param([string]$Address,[int]$Port=8443,[int]$CertificatePort=8080,[ValidateSet('lan','wifi','hotspot')][string]$Mode='lan',[switch]$AllowPublicWifi)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
$adapters=@([Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() | Where-Object {$_.OperationalStatus -eq 'Up' -and $_.NetworkInterfaceType -ne 'Loopback'})
$choices=@(foreach($adapter in $adapters){foreach($unicast in $adapter.GetIPProperties().UnicastAddresses){if($unicast.Address.AddressFamily -eq 'InterNetwork' -and !$unicast.Address.ToString().StartsWith('169.254.')){[PSCustomObject]@{Name=$adapter.Name;Type=$adapter.NetworkInterfaceType;Address=$unicast.Address.ToString();Mask=$unicast.IPv4Mask.ToString()}}}})
$requiredType=if($Mode -ne 'lan'){'Wireless80211'}else{'Ethernet'}
$eligible=@($choices | Where-Object {$_.Type -eq $requiredType})
if(!$Address){if($eligible.Count -eq 1){$Address=$eligible[0].Address}else{$eligible | Format-Table;throw 'Select the IPv4 address of the adapter for this connection method.'}}
if(!($eligible | Where-Object {$_.Address -eq $Address})){throw 'That address is not assigned to an active adapter for the selected connection method.'}
if($Port -lt 1024 -or $Port -gt 65535 -or $CertificatePort -lt 1024 -or $CertificatePort -gt 65535 -or $Port -eq $CertificatePort){throw 'Choose two distinct ports between 1024 and 65535.'}
$state=Join-Path $projectRoot '.state';New-Item -ItemType Directory -Path $state -Force | Out-Null
$acl=[IO.Directory]::GetAccessControl($state,[Security.AccessControl.AccessControlSections]::Access)
$acl.SetAccessRuleProtection($true,$false)
foreach($sid in @([Security.Principal.WindowsIdentity]::GetCurrent().User.Value,'S-1-5-18','S-1-5-32-544')){
    $rule=New-Object Security.AccessControl.FileSystemAccessRule((New-Object Security.Principal.SecurityIdentifier($sid)),[Security.AccessControl.FileSystemRights]::FullControl,[Security.AccessControl.InheritanceFlags]'ContainerInherit,ObjectInherit',[Security.AccessControl.PropagationFlags]::None,[Security.AccessControl.AccessControlType]::Allow)
    $acl.AddAccessRule($rule)
}
[IO.Directory]::SetAccessControl($state,$acl)
$oldConfig=$null;if(Test-Path -LiteralPath "$state\network.json"){$oldConfig=Get-Content -LiteralPath "$state\network.json" -Raw | ConvertFrom-Json}
if($oldConfig){$backup=Join-Path $state ('network-backups\'+[Guid]::NewGuid().ToString('N'));New-Item -ItemType Directory -Path $backup -Force | Out-Null;foreach($name in @('network.json','server.pfx','root.cer')){if(Test-Path -LiteralPath (Join-Path $state $name)){Copy-Item -LiteralPath (Join-Path $state $name) -Destination (Join-Path $backup $name)}}}
$ca=$null;if($oldConfig -and $oldConfig.RootThumbprint){$ca=Get-Item -LiteralPath ('Cert:\CurrentUser\My\'+$oldConfig.RootThumbprint) -ErrorAction SilentlyContinue}
if(!$ca -or $ca.NotAfter -lt (Get-Date).AddDays(100)){
    $ca=New-SelfSignedCertificate -Type Custom -Subject ('CN=IOWO Local Camera CA '+$env:COMPUTERNAME) -FriendlyName 'IOWO Live Studio Local CA' -CertStoreLocation 'Cert:\CurrentUser\My' -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256 -KeyExportPolicy NonExportable -KeyUsage CertSign,CRLSign,DigitalSignature -TextExtension @('2.5.29.19={critical}{text}ca=TRUE&pathlength=0') -NotAfter (Get-Date).AddYears(2)
}
$leaf=New-SelfSignedCertificate -Type Custom -Subject 'CN=IOWO Live Studio Local Server' -FriendlyName 'IOWO Live Studio HTTPS' -Signer $ca -CertStoreLocation 'Cert:\CurrentUser\My' -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256 -KeyExportPolicy Exportable -KeyUsage DigitalSignature,KeyEncipherment -TextExtension @('2.5.29.19={critical}{text}ca=FALSE','2.5.29.37={text}1.3.6.1.5.5.7.3.1',('2.5.29.17={text}IPAddress='+$Address)) -NotAfter (Get-Date).AddDays(90)
$random=New-Object byte[] 32;$rng=[Security.Cryptography.RandomNumberGenerator]::Create();try{$rng.GetBytes($random)}finally{$rng.Dispose()};$password=[Convert]::ToBase64String($random)
Export-PfxCertificate -Cert $leaf -FilePath "$state\server.pfx" -Password (ConvertTo-SecureString -String $password -AsPlainText -Force) | Out-Null
Export-Certificate -Cert $ca -FilePath "$state\root.cer" -Type CERT | Out-Null
$config=[ordered]@{Address=$Address;Mode=$Mode;AllowPublicWifi=($Mode -in @('wifi','hotspot') -and [bool]$AllowPublicWifi);Port=$Port;CertificatePort=$CertificatePort;Pfx="$state\server.pfx";Password=$password;RootThumbprint=$ca.Thumbprint;ServerThumbprint=$leaf.Thumbprint;Expires=$leaf.NotAfter.ToString('o')}
$config | ConvertTo-Json | Set-Content -LiteralPath "$state\network.json" -Encoding UTF8
Remove-Item -LiteralPath ('Cert:\CurrentUser\My\'+$leaf.Thumbprint)
& certutil.exe -f -user -addstore Root "$state\root.cer"
if($LASTEXITCODE -ne 0){throw 'Windows could not trust the IOWO local certificate.'}
Write-Output "Phone connection ($Mode): $Address"
Write-Output "Phone certificate setup: http://${Address}:${CertificatePort}/"
Write-Output ('Certificate SHA-256: '+((Get-FileHash -LiteralPath "$state\root.cer" -Algorithm SHA256).Hash))
Write-Output 'Run Configure-Firewall.ps1 once, then launch Studio. Follow docs\PHONE_SETUP.txt on each phone.'
