param([Parameter(Mandatory=$true)][string]$Source,[Parameter(Mandatory=$true)][string]$Destination,[Parameter(Mandatory=$true)][string]$ProgressFile,[switch]$NoShortcuts,[switch]$CheckRequirementsOnly)
$ErrorActionPreference='Stop'
$runtimeState='checking';$runtimeVersion=''
function Report([string]$phase,[int]$percent,[string]$message,[bool]$done=$false,[bool]$success=$false){
    $value=@{phase=$phase;percent=$percent;message=$message;done=$done;success=$success;runtimeState=$runtimeState;runtimeVersion=$runtimeVersion}
    $temp=$ProgressFile+'.tmp'
    [IO.File]::WriteAllText($temp,($value | ConvertTo-Json -Compress),(New-Object Text.UTF8Encoding($false)))
    # Atomic replacement keeps readers from seeing a missing or partial status.
    # Brief sharing locks from indexing/security software must not abort setup.
    for($attempt=0;$attempt -lt 20;$attempt++){
        try{
            if([IO.File]::Exists($ProgressFile)){[IO.File]::Replace($temp,$ProgressFile,[NullString]::Value)}else{[IO.File]::Move($temp,$ProgressFile)}
            break
        }catch{if($attempt -eq 19){throw};Start-Sleep -Milliseconds 50}
    }
    Write-Output ((Get-Date -Format o)+' '+$message)
}
function Resolve-PackagePath([string]$base,[string]$relative){
    if([string]::IsNullOrWhiteSpace($relative) -or [IO.Path]::IsPathRooted($relative) -or $relative -match '(^|[\\/])(\.\.|\.state)([\\/]|$)' -or $relative.Contains(':')){throw 'Invalid package path.'}
    $prefix=[IO.Path]::GetFullPath($base).TrimEnd('\')+'\';$resolved=[IO.Path]::GetFullPath((Join-Path $prefix $relative))
    if(!$resolved.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)){throw 'Package path is outside the installation.'}
    return $resolved
}
try{
    . (Join-Path $PSScriptRoot 'WebView2.ps1')
    Report 'checking' 1 'Checking the Windows version...'
    $build=[int](Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').CurrentBuildNumber
    if(![Environment]::Is64BitOperatingSystem -or $build -lt 19045){throw 'Windows 10 22H2 x64 or Windows 11 x64 is required.'}
    Report 'checking' 2 'Checking Microsoft Edge WebView2 Runtime...'
    $runtime=Get-StudioWebView2Status
    $runtimeState=$runtime.state;$runtimeVersion=$runtime.version
    if($runtimeState -ne 'installed'){throw (Get-StudioWebView2Display $runtimeState $runtimeVersion).detail}
    if($CheckRequirementsOnly){Report 'ready' 0 (Get-StudioWebView2Display $runtimeState $runtimeVersion).detail $true $true;exit 0}
    $destinationExe=[IO.Path]::GetFullPath((Join-Path $Destination 'build\IOWOLiveStudio.exe'))
    if(Get-Process IOWOLiveStudio -ErrorAction SilentlyContinue | Where-Object {!$_.Path -or [IO.Path]::GetFullPath($_.Path) -eq $destinationExe}){throw 'Close this IOWO Media Studio installation, then click Install again.'}
    Report 'checking' 4 'Reading the package manifest...'
    $manifest=Get-Content -LiteralPath (Join-Path $Source 'release-manifest.json') -Raw | ConvertFrom-Json
    if($manifest.schema -ne 1 -or !@($manifest.files).Count){throw 'The release manifest is missing or invalid.'}
    $listed=@{};$count=@($manifest.files).Count;$index=0
    foreach($item in $manifest.files){
        $relative=([string]$item.path).Replace('/','\');$file=Resolve-PackagePath $Source $relative
        if($listed.ContainsKey($relative)){throw ('Duplicate package path: '+$relative)};$listed[$relative]=$true
        Report 'verifying' (5+[int](35*$index/$count)) ('Verifying file '+($index+1)+' of '+$count+': '+$relative)
        if(!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $item.sha256){throw ('Package file missing or damaged: '+$relative)}
        $index++
    }
    $requiredFiles=@('build\IOWOLiveStudio.exe','scripts\Setup-Prototype.ps1','web\studio.html')
    if(!$manifest.updateOnly){$requiredFiles+='offline-bible\bible.db'}
    foreach($required in $requiredFiles){if(!$listed.ContainsKey($required)){throw ('Required package file not listed: '+$required)}}
    $fresh=!(Test-Path -LiteralPath (Join-Path $Destination 'build\IOWOLiveStudio.exe'))
    if($manifest.updateOnly -and $fresh){throw 'This application update requires an existing Studio installation. Install the full setup first.'}
    $state=Join-Path $Destination '.state';New-Item -ItemType Directory -Path $state -Force | Out-Null
    if($fresh){Set-Content -LiteralPath (Join-Path $state 'first-run.pending') -Value '1' -Encoding ASCII}
    $index=0
    foreach($item in $manifest.files){
        $relative=([string]$item.path).Replace('/','\');$target=Resolve-PackagePath $Destination $relative
        if($relative -eq 'offline-bible\bible.db'){$target=Join-Path $state 'bibles\bible.db';if(Test-Path -LiteralPath $target){Report 'copying' (40+[int](50*$index/$count)) 'Keeping the existing offline Bible library...';$index++;continue}}
        if((Test-Path -LiteralPath $target -PathType Leaf) -and (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -eq $item.sha256){Report 'copying' (40+[int](50*$index/$count)) ('Already current: '+$relative);$index++;continue}
        Report 'copying' (40+[int](50*$index/$count)) ('Installing file '+($index+1)+' of '+$count+': '+$relative)
        New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
        Copy-Item -LiteralPath (Resolve-PackagePath $Source $relative) -Destination $target -Force
        $index++
    }
    if(!$NoShortcuts){
        Report 'shortcuts' 93 'Creating desktop and Start menu shortcuts...'
        $programs=Join-Path ([Environment]::GetFolderPath('Programs')) 'Worship Media Studio';New-Item -ItemType Directory -Path $programs -Force | Out-Null
        $shell=New-Object -ComObject WScript.Shell
        try{foreach($file in @((Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Worship Media Studio.lnk'),(Join-Path $programs 'Worship Media Studio.lnk'))){$shortcut=$shell.CreateShortcut($file);$shortcut.TargetPath=Join-Path $Destination 'build\IOWOLiveStudio.exe';$shortcut.WorkingDirectory=$Destination;$shortcut.IconLocation=Join-Path $Destination 'web\wms-studio.ico';$shortcut.Save()}
            $oldDesktop=Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'IOWO Media Studio.lnk';if(Test-Path -LiteralPath $oldDesktop){Remove-Item -LiteralPath $oldDesktop -Force -ErrorAction SilentlyContinue}
            $oldPrograms=Join-Path ([Environment]::GetFolderPath('Programs')) 'IOWO Media Studio';if(Test-Path -LiteralPath $oldPrograms){Remove-Item -LiteralPath $oldPrograms -Recurse -Force -ErrorAction SilentlyContinue}
            $shortcut=$shell.CreateShortcut((Join-Path $programs 'Network Setup.lnk'));$shortcut.TargetPath=Join-Path $Destination 'Setup.cmd';$shortcut.WorkingDirectory=$Destination;$shortcut.Save()
            $shortcut=$shell.CreateShortcut((Join-Path $programs 'Virtual Audio Setup.lnk'));$shortcut.TargetPath=Join-Path $PSHOME 'powershell.exe';$shortcut.Arguments='-NoProfile -ExecutionPolicy Bypass -File "'+(Join-Path $Destination 'scripts\Setup-VBCable.ps1')+'" -SkipIfInstalled';$shortcut.WorkingDirectory=$Destination;$shortcut.Save()
        }finally{[void][Runtime.InteropServices.Marshal]::ReleaseComObject($shell)}
    }
    # If a previous virtual camera is already installed on Windows 11, update it cleanly
    # to remove the legacy 'IOWO Virtual Camera' name and register 'WMS Virtual Camera'.
    $legacyCam=Join-Path $env:ProgramFiles 'IOWO Live Studio\IOWOCamera.exe'
    $installCamScript=Join-Path $Destination 'scripts\Install-Camera.ps1'
    if(!$fresh -and (Test-Path -LiteralPath $legacyCam -PathType Leaf) -and (Test-Path -LiteralPath $installCamScript -PathType Leaf)){
        $winBuild=[int](Get-CimInstance Win32_OperatingSystem).BuildNumber
        if($winBuild -ge 22000){
            Report 'finalizing' 96 'Updating virtual camera to WMS Virtual Camera...'
            try{& $installCamScript}catch{Write-Warning ('Virtual camera rename skipped: '+$_.Exception.Message)}
        }
    }
    Report 'finalizing' 98 'Saving installation status...'
    Set-Content -LiteralPath (Join-Path $state 'installation-complete.txt') -Value (Get-Date -Format o) -Encoding ASCII
    Report 'complete' 100 'Studio is installed. Camera/network and optional audio setup can now be completed.' $true $true
    exit 0
}catch{
    $failure=$_
    try{Report 'error' 0 $failure.Exception.Message $true $false}catch{Write-Error ('Could not save progress: '+$_.Exception.Message) -ErrorAction Continue}
    Write-Error $failure -ErrorAction Continue
    Write-Output $failure.ScriptStackTrace
    exit 1
}
