param([switch]$Two,[switch]$Remotes,[switch]$RemoteBrowser,[switch]$AudioRemote,[switch]$Presentation,[switch]$BrowserRemote)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
$state=Join-Path $projectRoot '.state'
$savedNetwork=Get-Content -LiteralPath (Join-Path $state 'network.json') -Raw | ConvertFrom-Json
$signer=Get-Item -LiteralPath ('Cert:\CurrentUser\My\'+$savedNetwork.RootThumbprint)
$testPfx=Join-Path $state 'test-loopback.pfx'
$leaf=$null
try {
    # Test-only leaf under the existing trusted CA. Production setup is untouched.
    $leaf=New-SelfSignedCertificate -Type Custom -Subject 'CN=IOWO Loopback Test' -Signer $signer -CertStoreLocation 'Cert:\CurrentUser\My' -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256 -KeyExportPolicy Exportable -KeyUsage DigitalSignature,KeyEncipherment -TextExtension @('2.5.29.19={critical}{text}ca=FALSE','2.5.29.37={text}1.3.6.1.5.5.7.3.1','2.5.29.17={text}IPAddress=127.0.0.1') -NotAfter (Get-Date).AddDays(1)
    Export-PfxCertificate -Cert $leaf -FilePath $testPfx -Password (ConvertTo-SecureString -String $savedNetwork.Password -AsPlainText -Force) | Out-Null
    $testArgs=@('--loopback');if($Two){$testArgs+='--two'}
    if($BrowserRemote){& (Join-Path $projectRoot 'build\BrowserRemoteIntegration.exe')}elseif($Presentation){& (Join-Path $projectRoot 'build\SongStudioIntegration.exe') --presentation-remote}elseif($AudioRemote){& (Join-Path $projectRoot 'build\AudioRemoteIntegration.exe')}elseif($RemoteBrowser){& (Join-Path $projectRoot 'build\RemoteBrowserTests.exe')}elseif($Remotes){& (Join-Path $projectRoot 'build\RemoteTests.exe')}else{& (Join-Path $projectRoot 'build\NetworkTests.exe') @testArgs}
    $testExit=$LASTEXITCODE
}finally {
    if($leaf){Remove-Item -LiteralPath ('Cert:\CurrentUser\My\'+$leaf.Thumbprint)}
    if(Test-Path -LiteralPath $testPfx){Remove-Item -LiteralPath $testPfx}
}
exit $testExit
