# Optional, separate FFmpeg installation; never included in public release payloads.
param([string]$Destination)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(!$Destination){$Destination=Join-Path $root '.tools\ffmpeg'}
$destinationPath=[IO.Path]::GetFullPath($Destination)
$binary=Join-Path $destinationPath 'bin\ffmpeg.exe'
if(Test-Path -LiteralPath $binary -PathType Leaf){Write-Output $binary;exit 0}
$download=Join-Path $root ('.tools\ffmpeg-download-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $download -Force | Out-Null
try{
    $archive=Join-Path $download 'ffmpeg.zip'
    $checksum=Join-Path $download 'ffmpeg.sha256'
    $base='https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip'
    $ProgressPreference='SilentlyContinue'
    Invoke-WebRequest -UseBasicParsing -Uri ($base+'.sha256') -OutFile $checksum
    Invoke-WebRequest -UseBasicParsing -Uri $base -OutFile $archive
    $hashText=(Get-Content -LiteralPath $checksum -Raw).Trim()
    if($hashText -notmatch '^([a-fA-F0-9]{64})(?:\s|$)'){throw 'The decoder checksum is invalid.'}
    if((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $Matches[1]){throw 'FFmpeg download checksum verification failed.'}
    Expand-Archive -LiteralPath $archive -DestinationPath (Join-Path $download 'extracted')
    $package=Get-ChildItem -LiteralPath (Join-Path $download 'extracted') -Directory | Select-Object -First 1
    if(!$package -or !(Test-Path -LiteralPath (Join-Path $package.FullName 'bin\ffmpeg.exe'))){throw 'FFmpeg was missing from the verified archive.'}
    New-Item -ItemType Directory -Path $destinationPath -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $package.FullName 'bin') -Destination $destinationPath -Recurse
    foreach($file in Get-ChildItem -LiteralPath $package.FullName -File){Copy-Item -LiteralPath $file.FullName -Destination $destinationPath}
    @('Downloaded from '+$base,'Archive SHA256: '+(Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash,'Build information, license and source links: https://www.gyan.dev/ffmpeg/builds/') | Set-Content -LiteralPath (Join-Path $destinationPath 'IOWO-download-source.txt') -Encoding UTF8
    Write-Output $binary
}finally{
    $tools=[IO.Path]::GetFullPath((Join-Path $root '.tools')).TrimEnd('\')+'\'
    $resolved=[IO.Path]::GetFullPath($download)
    if(!$resolved.StartsWith($tools,[StringComparison]::OrdinalIgnoreCase) -or (Split-Path $resolved -Leaf) -notmatch '^ffmpeg-download-[a-f0-9]{32}$'){throw 'Unsafe decoder download cleanup path.'}
    if(Test-Path -LiteralPath $resolved){Remove-Item -LiteralPath $resolved -Recurse -Force}
}
