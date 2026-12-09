# Run on the maintainer's Windows computer after a successful full build.
param([string]$BibleDatabase,[switch]$AuthorizedBibleDistribution,[string]$OutputDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(!$AuthorizedBibleDistribution){throw 'Confirm redistribution rights for every included Bible translation with -AuthorizedBibleDistribution.'}
if(!$BibleDatabase){$BibleDatabase=Join-Path $root '.state\bibles\bible.db'}
if(!(Test-Path -LiteralPath $BibleDatabase -PathType Leaf)){throw 'The authorized offline Bible database was not found. Provide -BibleDatabase.'}
if(!$OutputDirectory){$OutputDirectory=Join-Path $root 'build\distribution'}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$stage=Join-Path $OutputDirectory ('IOWO-Media-Studio-'+[Guid]::NewGuid().ToString('N'))
$payload=Join-Path $stage 'payload'
New-Item -ItemType Directory -Path $payload -Force | Out-Null
function Include-File([string]$relative,[string]$source){
    if(!$source){$source=Join-Path $root $relative}
    if(!(Test-Path -LiteralPath $source -PathType Leaf)){throw ('Required release file missing: '+$relative)}
    $target=Join-Path $payload $relative
    New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
    Copy-Item -LiteralPath $source -Destination $target
}
try{
    foreach($name in @('IOWOLiveStudio.exe','IOWOMediaSource.dll','IOWOCamera.exe','IOWOSlideCapture.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll','NAudio.Core.dll','NAudio.Asio.dll','NAudio.Wasapi.dll','Microsoft.Win32.Registry.dll')){Include-File ('build\'+$name)}
    foreach($name in @('Setup.cmd','Launch.cmd','README.md','THIRD_PARTY_NOTICES.txt','AUDIO_THIRD_PARTY_NOTICES.txt','VBCABLE_SETUP.md','HARDWARE_COMPATIBILITY.md')){Include-File $name}
    foreach($name in @('Setup-Prototype.ps1','Complete-Install.ps1','Install-Camera.ps1','Setup-Network.ps1','Configure-Firewall.ps1','Setup-VBCable.ps1','Get-VBCable.ps1','Import-Sermon.ps1','Play-PowerPoint.ps1')){Include-File ('scripts\'+$name)}
    foreach($file in Get-ChildItem -LiteralPath (Join-Path $root 'web') -Recurse -File){
        if($file.Extension -in @('.js','.html','.css','.png','.jpg','.jpeg','.webp','.ico','.svg','.woff','.woff2')){Include-File ($file.FullName.Substring($root.Length+1))}
    }
    Include-File 'offline-bible\bible.db' $BibleDatabase
    $cable=& (Join-Path $PSScriptRoot 'Get-VBCable.ps1')
    Include-File 'build\dependencies\VBCABLE_Driver_Pack46.zip' $cable
    $files=@(Get-ChildItem -LiteralPath $payload -Recurse -File | ForEach-Object {@{path=$_.FullName.Substring($payload.Length+1);sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}})
    @{schema=1;files=$files} | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $payload 'release-manifest.json') -Encoding UTF8
    Copy-Item -LiteralPath (Join-Path $root 'installer\Install.cmd') -Destination $stage
    Copy-Item -LiteralPath (Join-Path $root 'installer\Install.ps1') -Destination $stage
    $zip=Join-Path $OutputDirectory ('IOWO-Media-Studio-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'.zip')
    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal
    Write-Output ('Distribution package: '+$zip)
}finally{if(Test-Path -LiteralPath $stage){Remove-Item -LiteralPath $stage -Recurse -Force}}
