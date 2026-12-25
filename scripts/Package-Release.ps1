# Run on the maintainer's Windows computer after a successful full build.
param([string]$BibleDatabase,[switch]$AuthorizedBibleDistribution,[string]$OutputDirectory,[switch]$AuthorizedVBCableRedistribution,[switch]$UpdateOnly,[string]$DesktopExecutable)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if($DesktopExecutable){$DesktopExecutable=(Resolve-Path -LiteralPath $DesktopExecutable).Path}
if(!$UpdateOnly){
if(!$AuthorizedBibleDistribution){throw 'Confirm redistribution rights for every included Bible translation with -AuthorizedBibleDistribution.'}
if(!$BibleDatabase){$BibleDatabase=Join-Path $root '.state\bibles\bible.db'}
if(!(Test-Path -LiteralPath $BibleDatabase -PathType Leaf)){throw 'The authorized offline Bible database was not found. Provide -BibleDatabase.'}
$stream=[IO.File]::OpenRead($BibleDatabase)
try{$header=New-Object byte[] 16;if($stream.Read($header,0,16) -ne 16 -or [Text.Encoding]::ASCII.GetString($header,0,15) -ne 'SQLite format 3' -or $header[15] -ne 0){throw 'The supplied Bible file is not a SQLite database.'}}finally{$stream.Dispose()}
}
if(!$OutputDirectory){$OutputDirectory=Join-Path $root 'build\distribution'}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$OutputDirectory=(Resolve-Path -LiteralPath $OutputDirectory).Path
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
    foreach($name in @('IOWOLiveStudio.exe','IOWOMediaSource.dll','IOWOCamera.exe','IOWOSlideCapture.exe','IOWOBrowserAudio.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll','NAudio.Core.dll','NAudio.Asio.dll','NAudio.Wasapi.dll','Microsoft.Win32.Registry.dll')){if($name -eq 'IOWOLiveStudio.exe' -and $DesktopExecutable){Include-File ('build\'+$name) $DesktopExecutable}else{Include-File ('build\'+$name)}}
    Include-File 'web\sound-effects\README.txt'
    Include-File 'web\sound-effects\manifest.json'
    foreach($name in @('Setup.cmd','Launch.cmd','README.md','MEDIA_MODE_TEST_GUIDE.md','SERMON_MODE_TEST_GUIDE.md','THIRD_PARTY_NOTICES.txt','AUDIO_THIRD_PARTY_NOTICES.txt','VBCABLE_SETUP.md','HARDWARE_COMPATIBILITY.md')){Include-File $name}
    foreach($name in @('Setup-Prototype.ps1','Complete-Install.ps1','Install-Camera.ps1','Setup-Network.ps1','Setup-PhoneNetwork.ps1','Start-AppUpdate.ps1','Configure-Firewall.ps1','Setup-VBCable.ps1','Get-VBCable.ps1','Get-VideoDecoder.ps1','Import-Sermon.ps1','Play-PowerPoint.ps1')){Include-File ('scripts\'+$name)}
    foreach($file in Get-ChildItem -LiteralPath (Join-Path $root 'web') -Recurse -File){
        if($file.Extension -in @('.js','.html','.css','.png','.jpg','.jpeg','.webp','.ico','.svg','.woff','.woff2','.wav') -or $file.FullName -eq (Join-Path $root 'web\background-catalog.json')){Include-File ($file.FullName.Substring($root.Length+1))}
    }
    if(!$UpdateOnly){Include-File 'offline-bible\bible.db' $BibleDatabase}
    foreach($name in @('LICENSE.txt','LICENSE','ThirdPartyNotices.txt','ThirdPartyNotices','NOTICE.txt')){foreach($dir in @('vendor\webview2','vendor\naudio\NAudio.Core','vendor\naudio\NAudio.Asio','vendor\naudio\NAudio.Wasapi','vendor\naudio\Microsoft.Win32.Registry')){$file=Join-Path $root (Join-Path $dir $name);if(Test-Path -LiteralPath $file -PathType Leaf){Include-File (Join-Path 'licenses' (Join-Path (Split-Path -Leaf $dir) $name)) $file}}}
    # Do not redistribute third-party driver packages without explicit permission.
    if($AuthorizedVBCableRedistribution){
        $cable=& (Join-Path $PSScriptRoot 'Get-VBCable.ps1')
        Include-File 'build\dependencies\VBCABLE_Driver_Pack46.zip' $cable
    }else{Write-Host 'Optional VB-CABLE will be downloaded from VB-Audio during setup.'}
    $files=@(Get-ChildItem -LiteralPath $payload -Recurse -File | ForEach-Object {@{path=$_.FullName.Substring($payload.Length+1);sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}})
    $appInfo=[Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $payload 'build\IOWOLiveStudio.exe'))
    $appVersion='{0}.{1}.{2}' -f $appInfo.FileMajorPart,$appInfo.FileMinorPart,$appInfo.FileBuildPart
    @{schema=1;version=$appVersion;updateOnly=$UpdateOnly.IsPresent;files=$files} | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $payload 'release-manifest.json') -Encoding UTF8
    Copy-Item -LiteralPath (Join-Path $root 'installer\Install.cmd') -Destination $stage
    Copy-Item -LiteralPath (Join-Path $root 'installer\Install.ps1') -Destination $stage
    Copy-Item -LiteralPath (Join-Path $root 'installer\Install-Core.ps1') -Destination $stage
    Copy-Item -LiteralPath (Join-Path $root 'installer\WebView2.ps1') -Destination $stage
    $zip=Join-Path $OutputDirectory ('IOWO-Media-Studio-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,8)+'.zip')
    $partial=$zip+'.partial'
    Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
    # Build from the staged directory, using .NET's ZIP implementation instead of Compress-Archive.
    # Retry sharing violations without publishing incomplete output.
    for($attempt=1;$attempt -le 5;$attempt++){
        try{
            if(Test-Path -LiteralPath $partial){Remove-Item -LiteralPath $partial -Force}
            [IO.Compression.ZipFile]::CreateFromDirectory($stage,$partial,[IO.Compression.CompressionLevel]::Optimal,$false)
            break
        }catch{
            if($attempt -eq 5){throw}
            Write-Warning ('Archive attempt '+$attempt+' failed; retrying in '+(2*$attempt)+' seconds.')
            Start-Sleep -Seconds (2*$attempt)
        }
    }
    $archive=[IO.Compression.ZipFile]::OpenRead($partial)
    try{
        $requiredEntries=@('Install.cmd','Install.ps1','Install-Core.ps1','WebView2.ps1','payload/release-manifest.json','payload/build/IOWOLiveStudio.exe')
        if(!$UpdateOnly){$requiredEntries+='payload/offline-bible/bible.db'}
        foreach($required in $requiredEntries){
            $entry=@($archive.Entries | Where-Object {$_.FullName.Replace('\','/') -eq $required})
            if($entry.Count -ne 1 -or $entry[0].Length -le 0){throw ('Incomplete archive: '+$required)}
        }
    }finally{$archive.Dispose()}
    Move-Item -LiteralPath $partial -Destination $zip
    Write-Output ('Distribution package: '+$zip)
}finally{
    if($partial -and (Test-Path -LiteralPath $partial)){Remove-Item -LiteralPath $partial -Force -ErrorAction SilentlyContinue}
    $outputRoot=[IO.Path]::GetFullPath($OutputDirectory).TrimEnd('\')+'\'
    $resolvedStage=[IO.Path]::GetFullPath($stage)
    if(!$resolvedStage.StartsWith($outputRoot,[StringComparison]::OrdinalIgnoreCase) -or (Split-Path $resolvedStage -Leaf) -notmatch '^IOWO-Media-Studio-[a-f0-9]{32}$'){throw 'Unsafe release staging cleanup path.'}
    if(Test-Path -LiteralPath $resolvedStage){Remove-Item -LiteralPath $resolvedStage -Recurse -Force -ErrorAction SilentlyContinue}
}
