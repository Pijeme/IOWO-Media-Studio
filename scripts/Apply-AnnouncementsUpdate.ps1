param([string]$InstallRoot=(Join-Path $env:LOCALAPPDATA 'IOWO Media Studio'),[switch]$Apply,[switch]$CountdownStyles,[switch]$CountdownFullScreen,[switch]$AnnouncementLayout,[switch]$MonitorEditing,[switch]$VideoBackground,[switch]$ToolbarPlacement,[switch]$CompactToolbar,[switch]$DefaultVideoFill,[switch]$DownloadIndicators)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
$InstallRoot=(Resolve-Path -LiteralPath $InstallRoot).Path
$changes=@('web\live-overlays.js','web\live-studio.css','web\announcement-art\service-countdown.png','build\IOWOLiveStudio.exe')
if($CountdownStyles){$changes=@('web\live-overlays.js','web\live-studio.css');foreach($style in @('flip','gold','sapphire','rose','emerald')){foreach($part in @('digits','background')){$suffix=if($part -eq 'digits' -and $style -in @('flip','sapphire')){'-digits-clean.png'}else{'-'+$part+'.png'};$changes+=('web\announcement-art\'+$style+$suffix)}}}
if($CountdownFullScreen){$changes=@('web\live-overlays.js')}
if($AnnouncementLayout){$changes=@('web\live-overlays.js','web\live-studio.css')}
if($MonitorEditing){$changes=@('web\live-overlays.js','web\live-studio.css')}
if($VideoBackground){$changes=@('web\live-context.js','web\live-context.css','web\visual-studio.js','web\live-controls.js','web\framing.js')}
if($ToolbarPlacement){$changes=@('web\live-context.js','web\live-context.css')}
if($CompactToolbar){$changes=@('web\live-context.css')}
if($DefaultVideoFill){$changes=@('web\visual-studio.js','web\live-controls.js')}
if($DownloadIndicators){$changes=@('web\resource-browser.js','web\resource-browser.css')}
$installedExe=Join-Path $InstallRoot 'build\IOWOLiveStudio.exe'
if(!(Test-Path -LiteralPath $installedExe)){throw 'The installed Studio executable was not found.'}
foreach($relative in $changes){if(!(Test-Path -LiteralPath (Join-Path $projectRoot $relative))){throw ('Missing update file: '+$relative)}}

# These are the only frontend files changed by this update. Confirm that the
# installed originals match the pre-announcement source before replacing them.
$reviewNames=if($DownloadIndicators){@('resource-browser.js','resource-browser.css')}elseif($DefaultVideoFill){@('visual-studio.js','live-controls.js')}elseif($CompactToolbar){@('live-context.css')}elseif($ToolbarPlacement){@('live-context.js','live-context.css')}elseif($VideoBackground){@('live-context.js','live-context.css','visual-studio.js','live-controls.js','framing.js')}else{@('live-overlays.js','live-studio.css')}
foreach($name in $reviewNames){
    $baselinePath=if($DownloadIndicators){Join-Path $projectRoot ('build\download-indicators-review\installed-'+$name)}elseif($DefaultVideoFill){Join-Path $projectRoot ('build\default-video-fill-review\installed-'+$name)}elseif($CompactToolbar){Join-Path $projectRoot ('build\compact-toolbar-review\installed-'+$name)}elseif($ToolbarPlacement){Join-Path $projectRoot ('build\toolbar-placement-review\installed-'+$name)}elseif($VideoBackground){Join-Path $projectRoot ('build\video-framing-review\installed-'+$name)}elseif($MonitorEditing){Join-Path $projectRoot ('build\announcement-interaction-review\installed-'+$name)}elseif($AnnouncementLayout){Join-Path $projectRoot ('build\announcement-layout-review\installed-'+$name)}elseif($CountdownFullScreen){Join-Path $projectRoot ('build\countdown-fullscreen-review\installed-'+$name)}elseif($CountdownStyles){Join-Path $projectRoot ('build\countdown-style-review\installed-'+$name)}else{Join-Path $projectRoot ('build\announcement-installed-review\base-'+$name)}
    if(!(Test-Path -LiteralPath $baselinePath)){throw ('Missing reviewed baseline: '+$name)}
    $baseline=[IO.File]::ReadAllText($baselinePath).Replace("`r`n","`n").TrimEnd("`r","`n")
    $installed=[IO.File]::ReadAllText((Join-Path $InstallRoot ('web\'+$name))).Replace("`r`n","`n").TrimEnd("`r","`n")
    $updated=[IO.File]::ReadAllText((Join-Path $projectRoot ('web\'+$name))).Replace("`r`n","`n").TrimEnd("`r","`n")
    if($installed -cne $baseline -and $installed -cne $updated){throw ('Installed file has unreviewed differences: '+$name)}
}
$rows=@(foreach($relative in $changes){
    $target=Join-Path $InstallRoot $relative
    [pscustomobject]@{relative=$relative;existed=(Test-Path -LiteralPath $target);before=$(if(Test-Path -LiteralPath $target){(Get-FileHash -LiteralPath $target).Hash}else{$null});after=(Get-FileHash -LiteralPath (Join-Path $projectRoot $relative)).Hash}
})
if(!$Apply){$rows | ConvertTo-Json -Depth 4;return}
if(@(Get-Process IOWOLiveStudio -ErrorAction SilentlyContinue | Where-Object {!$_.Path -or [String]::Equals($_.Path,$installedExe,[StringComparison]::OrdinalIgnoreCase)}).Count){throw 'Close the installed Studio before applying this update.'}

$backup=Join-Path $projectRoot ('backups\announcements-installed-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $backup | Out-Null
$unchanged=@(foreach($folder in @('web','build')){foreach($file in Get-ChildItem -LiteralPath (Join-Path $InstallRoot $folder) -File -Recurse){
    $relative=$file.FullName.Substring($InstallRoot.Length+1)
    if($relative -notin $changes){[pscustomobject]@{relative=$relative;sha256=(Get-FileHash -LiteralPath $file.FullName).Hash}}
}})
foreach($row in $rows){if($row.existed){
    $saved=Join-Path $backup ('installed\'+$row.relative)
    New-Item -ItemType Directory -Path (Split-Path -Parent $saved) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $InstallRoot $row.relative) -Destination $saved
    if((Get-FileHash -LiteralPath $saved).Hash -ne $row.before){throw ('Backup verification failed: '+$row.relative)}
}}
[pscustomobject]@{installRoot=$InstallRoot;changes=$rows;unchanged=$unchanged} | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $backup 'manifest.json') -Encoding UTF8
$written=@()
try{
    foreach($row in $rows){
        $target=Join-Path $InstallRoot $row.relative
        $current=if(Test-Path -LiteralPath $target){(Get-FileHash -LiteralPath $target).Hash}else{$null}
        if($current -ne $row.before){throw ('Installed file changed during backup: '+$row.relative)}
        New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
        $written+=$row
        Copy-Item -LiteralPath (Join-Path $projectRoot $row.relative) -Destination $target -Force
        if((Get-FileHash -LiteralPath $target).Hash -ne $row.after){throw ('Updated file verification failed: '+$row.relative)}
    }
    foreach($row in $unchanged){if((Get-FileHash -LiteralPath (Join-Path $InstallRoot $row.relative)).Hash -ne $row.sha256){throw ('An unrelated installed file changed: '+$row.relative)}}
}catch{
    foreach($row in $written){
        $target=Join-Path $InstallRoot $row.relative
        if($row.existed){Copy-Item -LiteralPath (Join-Path $backup ('installed\'+$row.relative)) -Destination $target -Force}
        elseif(Test-Path -LiteralPath $target){Remove-Item -LiteralPath $target}
    }
    throw
}
Write-Output ('Installed '+$(if($DownloadIndicators){'download indicators'}elseif($DefaultVideoFill){'default video fill'}elseif($CompactToolbar){'compact toolbar'}elseif($ToolbarPlacement){'toolbar placement'}elseif($VideoBackground){'video background'}else{'Announcements'})+' update. Backup: '+$backup)
Write-Output ('Verified '+$unchanged.Count+' other installed program files unchanged. Saved state was not opened or modified.')
