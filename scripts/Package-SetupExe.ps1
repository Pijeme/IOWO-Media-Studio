# Wrap a trusted, locally generated release ZIP in a single Inno Setup executable.
param([Parameter(Mandatory=$true)][string]$Package,[string]$Compiler,[string]$OutputDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$Package=(Resolve-Path -LiteralPath $Package).Path
if(!$OutputDirectory){$OutputDirectory=Join-Path $root 'build\distribution'}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$OutputDirectory=(Resolve-Path -LiteralPath $OutputDirectory).Path
$final=Join-Path $OutputDirectory 'IOWO-Media-Studio-Setup.exe'
if(Test-Path -LiteralPath $final){throw 'A setup EXE already exists. Move or rename it, or choose a different -OutputDirectory.'}
if(!$Compiler){
    $locations=@(
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
        (Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Inno Setup 6\ISCC.exe')
    )
    $Compiler=$locations | Where-Object {Test-Path -LiteralPath $_ -PathType Leaf} | Select-Object -First 1
}
if(!$Compiler -or !(Test-Path -LiteralPath $Compiler -PathType Leaf)){throw 'Inno Setup 6 compiler was not found. Provide -Compiler.'}
$stage=Join-Path ([IO.Path]::GetTempPath()) ('IOWO-EXE-'+[Guid]::NewGuid().ToString('N'))
try{
    New-Item -ItemType Directory -Path $stage | Out-Null
    Expand-Archive -LiteralPath $Package -DestinationPath $stage
    foreach($required in @('Install.ps1','payload\release-manifest.json','payload\build\IOWOLiveStudio.exe')){
        if(!(Test-Path -LiteralPath (Join-Path $stage $required) -PathType Leaf)){throw ('Missing release file: '+$required)}
    }
    $payload=Join-Path $stage 'payload'
    $manifest=Get-Content -LiteralPath (Join-Path $payload 'release-manifest.json') -Raw | ConvertFrom-Json
    if(!$manifest.updateOnly -and !(Test-Path -LiteralPath (Join-Path $payload 'offline-bible\bible.db'))){throw 'The full-install package is missing its Bible library.'}
    if($manifest.updateOnly -and (Test-Path -LiteralPath (Join-Path $payload 'offline-bible'))){throw 'An application-only public update must not contain the private Bible library.'}
    $listed=@{}
    foreach($item in $manifest.files){
        $relative=[string]$item.path
        if([IO.Path]::IsPathRooted($relative) -or $relative -match '(^|[\\/])(\.\.|\.state)([\\/]|$)' -or $listed.ContainsKey($relative)){throw ('Invalid or duplicate release path: '+$relative)}
        $file=Join-Path $payload $relative
        if(!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $item.sha256){throw ('Release file missing or damaged: '+$relative)}
        $listed[$relative]=$true
    }
    foreach($file in Get-ChildItem -LiteralPath $payload -Recurse -File -Force){
        $relative=$file.FullName.Substring($payload.Length+1)
        if($relative -ne 'release-manifest.json' -and !$listed.ContainsKey($relative)){throw ('Unlisted release file: '+$relative)}
    }
    $script=Join-Path $stage 'Setup.iss'
    $appInfo=[Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $payload 'build\IOWOLiveStudio.exe'))
    $appVersion='{0}.{1}.{2}' -f $appInfo.FileMajorPart,$appInfo.FileMinorPart,$appInfo.FileBuildPart
    if($appVersion -eq '0.0.0'){throw 'Build a versioned Studio executable before packaging an installer.'}
    # Always ship the current installer, even when rewrapping an older verified payload.
    foreach($name in @('Install.ps1','Install-Core.ps1','WebView2.ps1','Install.cmd')){
        Copy-Item -LiteralPath (Join-Path $root ('installer\'+$name)) -Destination (Join-Path $stage $name) -Force
    }
    Copy-Item -LiteralPath (Join-Path $root 'installer\Setup.iss') -Destination $script
    $compiled=Join-Path $stage 'compiled'
    New-Item -ItemType Directory -Path $compiled | Out-Null
    & $Compiler ("/DStudioVersion="+$appVersion) ("/O"+$compiled) $script
    if($LASTEXITCODE -ne 0){throw ('Inno Setup compilation failed: '+$LASTEXITCODE)}
    $exe=Join-Path $compiled 'IOWO-Media-Studio-Setup.exe'
    if(!(Test-Path -LiteralPath $exe -PathType Leaf)){throw 'Setup executable was not generated.'}
    Move-Item -LiteralPath $exe -Destination $final
    Write-Output ('Installer: '+$final)
    Write-Output ('SHA256: '+(Get-FileHash -LiteralPath $final -Algorithm SHA256).Hash)
}finally{
    $tempRoot=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')+'\'
    $resolvedStage=[IO.Path]::GetFullPath($stage)
    if(!$resolvedStage.StartsWith($tempRoot,[StringComparison]::OrdinalIgnoreCase) -or (Split-Path $resolvedStage -Leaf) -notmatch '^IOWO-EXE-[a-f0-9]{32}$'){throw 'Unsafe installer staging cleanup path.'}
    if(Test-Path -LiteralPath $resolvedStage){Remove-Item -LiteralPath $resolvedStage -Recurse -Force -ErrorAction SilentlyContinue}
}
