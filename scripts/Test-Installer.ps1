# Installs a verified release into temporary folders only. No shortcuts, drivers,
# network changes, device capture, or application startup are performed.
param([Parameter(Mandatory=$true)][string]$Package)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$stage=Join-Path ([IO.Path]::GetTempPath()) ('IOWO-Installer-Test-'+[Guid]::NewGuid().ToString('N'))
$checks=New-Object 'Collections.Generic.List[string]'
function Assert([bool]$condition,[string]$message){if(!$condition){throw $message};$checks.Add($message);Write-Output ('PASS: '+$message)}
function Run-Core([string]$destination,[string]$label,[switch]$RequirementsOnly){
    $progress=Join-Path $stage ($label+'.json')
    $arguments='-NoProfile -STA -ExecutionPolicy Bypass -File "'+(Join-Path $root 'installer\Install-Core.ps1')+'" -Source "'+$payload+'" -Destination "'+$destination+'" -ProgressFile "'+$progress+'" -NoShortcuts'
    if($RequirementsOnly){$arguments+=' -CheckRequirementsOnly'}
    $process=Start-Process -FilePath (Join-Path $PSHOME 'powershell.exe') -ArgumentList $arguments -WindowStyle Hidden -RedirectStandardOutput (Join-Path $stage ($label+'.log')) -RedirectStandardError (Join-Path $stage ($label+'-errors.log')) -PassThru
    [void]$process.Handle
    if(!$process.WaitForExit(60000)){$process.Kill();throw ('Installer test timed out: '+$label)}
    $process.WaitForExit();$code=$process.ExitCode;$process.Dispose()
    $result=@{code=$code;progress=(Get-Content -LiteralPath $progress -Raw | ConvertFrom-Json)}
    if($label -eq 'fresh' -and $code -ne 0){Write-Host ($result | ConvertTo-Json -Depth 5)}
    return $result
}
try{
    New-Item -ItemType Directory -Path $stage | Out-Null
    . (Join-Path $root 'installer\WebView2.ps1')
    $machine=Join-Path $stage 'runtime-machine';$perUser=Join-Path $stage 'runtime-user'
    $runtime=Get-StudioWebView2Status -RuntimeRoots @($machine,$perUser)
    Assert ($runtime.state -eq 'missing' -and (Get-StudioWebView2Display $runtime.state '').downloadVisible) 'Missing WebView2 offers the download action'
    New-Item -ItemType Directory -Path (Join-Path $machine 'SetupMetrics'),(Join-Path $machine '150.0.0.1') -Force | Out-Null
    $runtime=Get-StudioWebView2Status -RuntimeRoots @($machine,$perUser)
    Assert ($runtime.state -eq 'missing') 'Empty version folders and setup metadata do not count as installed WebView2'
    New-Item -ItemType File -Path (Join-Path $machine '150.0.0.1\msedgewebview2.exe') | Out-Null
    $runtime=Get-StudioWebView2Status -RuntimeRoots @($machine,$perUser)
    $display=Get-StudioWebView2Display $runtime.state $runtime.version
    Assert ($runtime.state -eq 'installed' -and !$display.downloadVisible -and $display.text -eq 'WebView2: Already installed') 'Installed WebView2 is recognized and hides the download action'
    New-Item -ItemType Directory -Path (Join-Path $perUser '151.0.0.1') -Force | Out-Null
    New-Item -ItemType File -Path (Join-Path $perUser '151.0.0.1\msedgewebview2.exe') | Out-Null
    $runtime=Get-StudioWebView2Status -RuntimeRoots @($machine,$perUser)
    Assert ($runtime.state -eq 'installed' -and $runtime.version -eq '151.0.0.1') 'Per-user WebView2 is recognized alongside machine installations'
    Assert (!(Get-StudioWebView2Display 'checking' '').downloadVisible -and !(Get-StudioWebView2Display 'unknown' '').downloadVisible) 'Checking and failed checks do not falsely offer a WebView2 download'
    # Exercise the actual missing-runtime wizard in a temporary copy. Only its
    # detector is replaced; the UI, worker and result handling are production code.
    $ui=Join-Path $stage 'missing-runtime-wizard'
    New-Item -ItemType Directory -Path $ui | Out-Null
    foreach($name in @('Install.ps1','Install-Core.ps1','WebView2.ps1')){Copy-Item -LiteralPath (Join-Path $root ('installer\'+$name)) -Destination (Join-Path $ui $name)}
    Add-Content -LiteralPath (Join-Path $ui 'WebView2.ps1') -Value "`r`nfunction Get-StudioWebView2Status { return [pscustomobject]@{state='missing';version='';path=''} }" -Encoding UTF8
    $process=Start-Process -FilePath (Join-Path $PSHOME 'powershell.exe') -ArgumentList ('-NoProfile -STA -ExecutionPolicy Bypass -File "'+(Join-Path $ui 'Install.ps1')+'" -SelfTest') -WindowStyle Hidden -RedirectStandardOutput (Join-Path $stage 'missing-wizard.log') -RedirectStandardError (Join-Path $stage 'missing-wizard-errors.log') -PassThru
    [void]$process.Handle
    if(!$process.WaitForExit(30000)){$process.Kill();throw 'Missing-runtime wizard test timed out.'}
    $process.WaitForExit();$code=$process.ExitCode;$process.Dispose()
    $uiResult=Get-Content -LiteralPath (Join-Path ([IO.Path]::GetTempPath()) 'IOWO-Installer-SelfTest\latest.json') -Raw | ConvertFrom-Json
    Assert ($code -eq 1 -and !$uiResult.success -and $uiResult.runtimeState -eq 'missing' -and $uiResult.downloadVisible -and $uiResult.heartbeats -gt 0) 'Missing-runtime wizard stays responsive and shows the download action'
    Assert (!(Test-Path -LiteralPath $uiResult.destination)) 'Missing-runtime wizard does not write an incomplete installation'
    Expand-Archive -LiteralPath $Package -DestinationPath (Join-Path $stage 'release')
    $payload=Join-Path $stage 'release\payload'
    $destination=Join-Path $stage 'installed'
    $manifestPath=Join-Path $payload 'release-manifest.json'
    $manifestText=Get-Content -LiteralPath $manifestPath -Raw
    $manifest=$manifestText | ConvertFrom-Json
    $result=Run-Core $destination 'requirements' -RequirementsOnly
    Assert ($result.code -eq 0 -and $result.progress.runtimeState -eq 'installed' -and $result.progress.phase -eq 'ready' -and !(Test-Path -LiteralPath $destination)) 'Startup requirements check recognizes real WebView2 without installing files'
    if($manifest.updateOnly){
        $result=Run-Core $destination 'requires-existing'
        Assert ($result.code -ne 0 -and $result.progress.message -match 'requires an existing' -and !(Test-Path -LiteralPath $destination)) 'Application-only updates reject fresh installation before writing files'
        New-Item -ItemType Directory -Path (Join-Path $destination 'build'),(Join-Path $destination '.state\bibles') -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $payload 'build\IOWOLiveStudio.exe') -Destination (Join-Path $destination 'build\IOWOLiveStudio.exe')
    }
    $result=Run-Core $destination 'fresh'
    Assert ($result.code -eq 0 -and $result.progress.success -and $result.progress.percent -eq 100) 'Fresh installation completes with 100 percent progress'
    foreach($item in $manifest.files){
        $relative=([string]$item.path).Replace('/','\')
        if($relative -eq 'offline-bible\bible.db'){$relative='.state\bibles\bible.db'}
        if((Get-FileHash -LiteralPath (Join-Path $destination $relative) -Algorithm SHA256).Hash -ne $item.sha256){throw ('Installed hash mismatch: '+$relative)}
    }
    Assert $true ('All '+@($manifest.files).Count+' installed file hashes match the release')
    if($manifest.updateOnly){
        Assert (!(Test-Path -LiteralPath (Join-Path $destination '.state\first-run.pending'))) 'Application-only updates keep existing first-run state'
    }else{
        Assert (Test-Path -LiteralPath (Join-Path $destination '.state\first-run.pending')) 'Fresh installation enables first-run setup'
    }
    $sentinel=Join-Path $destination '.state\private-settings.txt'
    Set-Content -LiteralPath $sentinel -Value 'keep existing workspace' -Encoding ASCII
    # Different Bible content proves an update does not replace the installed library.
    $bible=Join-Path $destination '.state\bibles\bible.db'
    Set-Content -LiteralPath $bible -Value 'existing library sentinel' -Encoding ASCII
    $bibleHash=(Get-FileHash -LiteralPath $bible -Algorithm SHA256).Hash
    $result=Run-Core $destination 'update'
    Assert ($result.code -eq 0 -and $result.progress.success) 'Updating an existing installation succeeds'
    Assert ((Get-Content -LiteralPath $sentinel -Raw).Trim() -eq 'keep existing workspace') 'Update preserves existing user settings'
    Assert ((Get-FileHash -LiteralPath $bible -Algorithm SHA256).Hash -eq $bibleHash) 'Update preserves an existing Bible library'
    $damaged=Join-Path $payload 'web\studio.html'
    [IO.File]::AppendAllText($damaged,'corrupt')
    $failureDestination=Join-Path $stage 'must-not-install'
    $result=Run-Core $failureDestination 'damaged'
    Assert ($result.code -ne 0 -and !$result.progress.success -and $result.progress.done -and $result.progress.message -match 'missing or damaged') 'Damaged package reports a specific failure'
    Assert (!(Test-Path -LiteralPath $failureDestination)) 'Damaged package is rejected before installation files are written'
    # Reject path traversal before touching anything outside the destination.
    $manifest.files[0].path='..\outside.txt'
    $manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifestPath -Encoding UTF8
    $result=Run-Core $failureDestination 'invalid-path'
    Assert ($result.code -ne 0 -and $result.progress.message -match 'Invalid package path') 'Unsafe manifest path is rejected'
    $report=Join-Path $root 'build\installer-test-results.json'
    @{success=$true;time=(Get-Date -Format o);checks=@($checks.ToArray());package=(Split-Path $Package -Leaf)} | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $report -Encoding UTF8
    Write-Output ('Results: '+$report)
}finally{
    $tempRoot=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')+'\'
    $resolved=[IO.Path]::GetFullPath($stage)
    if(!$resolved.StartsWith($tempRoot,[StringComparison]::OrdinalIgnoreCase) -or (Split-Path $resolved -Leaf) -notmatch '^IOWO-Installer-Test-[a-f0-9]{32}$'){throw 'Unsafe test cleanup path.'}
    if(Test-Path -LiteralPath $resolved){Remove-Item -LiteralPath $resolved -Recurse -Force}
}
