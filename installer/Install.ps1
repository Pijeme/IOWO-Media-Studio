# Graphical entry point. Slow work belongs to Install-Core.ps1, never the UI thread.
param([switch]$SelfTest)
$ErrorActionPreference='Stop'
$script:exitCode=2
$script:worker=$null
$script:installed=$false
$script:heartbeat=0
$script:workerMode='requirements'
$script:runtimeState='checking'
$script:runtimeVersion=''
$script:started=Get-Date
$logRoot=Join-Path $env:LOCALAPPDATA 'IOWO Media Studio Installer\Logs'
if($SelfTest){$logRoot=Join-Path ([IO.Path]::GetTempPath()) 'IOWO-Installer-SelfTest'}
$session=Join-Path $logRoot ((Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
$transcribing=$false
try{
    New-Item -ItemType Directory -Path $session -Force | Out-Null
    Start-Transcript -LiteralPath (Join-Path $session 'wizard.log') -Force | Out-Null
    $transcribing=$true
    . (Join-Path $PSScriptRoot 'WebView2.ps1')
    Add-Type -AssemblyName System.Windows.Forms,System.Drawing
    [Windows.Forms.Application]::EnableVisualStyles()
    $source=Join-Path $PSScriptRoot 'payload'
    $destination=Join-Path $env:LOCALAPPDATA 'IOWO Media Studio'
    if($SelfTest){
        $destination=Join-Path $session 'installation'
        $testManifest=Join-Path $source 'release-manifest.json'
        if((Test-Path -LiteralPath $testManifest) -and (Get-Content -LiteralPath $testManifest -Raw | ConvertFrom-Json).updateOnly){
            New-Item -ItemType Directory -Path (Join-Path $destination 'build') -Force | Out-Null
            Copy-Item -LiteralPath (Join-Path $source 'build\IOWOLiveStudio.exe') -Destination (Join-Path $destination 'build\IOWOLiveStudio.exe')
        }
    }
    $progressFile=Join-Path $session 'progress.json'
    $form=New-Object Windows.Forms.Form
    $form.Text='Worship Media Studio - Installation'
    $form.ClientSize=New-Object Drawing.Size(720,590)
    $form.StartPosition='CenterScreen';$form.FormBorderStyle='FixedDialog';$form.MaximizeBox=$false
    $form.Font=New-Object Drawing.Font('Segoe UI',10)
    $title=New-Object Windows.Forms.Label
    $title.SetBounds(22,16,675,36);$title.Font=New-Object Drawing.Font('Segoe UI',18,[Drawing.FontStyle]::Bold);$title.Text='Install Worship Media Studio'
    $description=New-Object Windows.Forms.Label
    $description.SetBounds(22,61,675,52);$description.Text='Install or update Studio. Your existing settings, songs, Bible libraries and presentations are preserved when updating.'
    $steps=New-Object Windows.Forms.ListBox
    $steps.SetBounds(22,121,675,145);$steps.IntegralHeight=$false
    [void]$steps.Items.AddRange([object[]]@('1. Check Windows and WebView2','2. Verify package files','3. Install program files and Bible library','4. Create desktop and Start menu shortcuts','5. Ready - optional equipment setup'))
    $status=New-Object Windows.Forms.Label
    $status.SetBounds(22,279,675,50);$status.Text='Checking required components. Please wait...'
    $bar=New-Object Windows.Forms.ProgressBar
    $bar.SetBounds(22,335,675,24);$bar.Minimum=0;$bar.Maximum=100
    $timing=New-Object Windows.Forms.Label
    $timing.SetBounds(22,366,675,24);$timing.Text='Not started'
    $location=New-Object Windows.Forms.Label
    $location.SetBounds(22,396,675,40);$location.Text='Install location: '+$destination
    $camera=New-Object Windows.Forms.Button
    $camera.SetBounds(22,444,210,34);$camera.Text='Camera / LAN setup';$camera.Enabled=$false
    $audio=New-Object Windows.Forms.Button
    $audio.SetBounds(242,444,210,34);$audio.Text='Optional VB-CABLE setup';$audio.Enabled=$false
    $webview=New-Object Windows.Forms.Button
    $webview.SetBounds(462,444,235,34);$webview.Text='Download WebView2';$webview.Visible=$false
    $runtimeLabel=New-Object Windows.Forms.Label
    $runtimeLabel.SetBounds(462,444,235,34);$runtimeLabel.Text='Checking WebView2...';$runtimeLabel.TextAlign='MiddleLeft'
    $equipment=New-Object Windows.Forms.Label
    $equipment.SetBounds(22,484,675,40);$equipment.Text='After installation: configure cameras/LAN for phone video; VB-CABLE connects your software audio mix to Facebook. These steps show status in separate windows.'
    $logs=New-Object Windows.Forms.Button
    $logs.SetBounds(22,541,125,32);$logs.Text='Open setup logs'
    $go=New-Object Windows.Forms.Button
    $go.SetBounds(467,541,110,32);$go.Text='Checking...';$go.Enabled=$false
    $close=New-Object Windows.Forms.Button
    $close.SetBounds(587,541,110,32);$close.Text='Cancel'
    $form.Controls.AddRange(@($title,$description,$steps,$status,$bar,$timing,$location,$camera,$audio,$webview,$runtimeLabel,$equipment,$logs,$go,$close))
    $timer=New-Object Windows.Forms.Timer
    $timer.Interval=200
    function Read-InstallerProgress {
        $stream=$null;$reader=$null
        try{
            $stream=[IO.File]::Open($progressFile,[IO.FileMode]::Open,[IO.FileAccess]::Read,([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
            $reader=[IO.StreamReader]::new($stream)
            return ($reader.ReadToEnd() | ConvertFrom-Json)
        }catch{return $null}finally{
            if($reader){$reader.Dispose()}elseif($stream){$stream.Dispose()}
        }
    }
    function Finish-SelfTest([bool]$success,[string]$message){
        if(!$SelfTest){return}
        @{success=$success;message=$message;heartbeats=$script:heartbeat;destination=$destination;session=$session;elapsedSeconds=((Get-Date)-$script:started).TotalSeconds;runtimeState=$script:runtimeState;runtimeVersion=$script:runtimeVersion;downloadVisible=$webview.Visible} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $logRoot 'latest.json') -Encoding UTF8
        $form.Close()
    }
    function Show-Failure([string]$message){
        $script:exitCode=1;$status.Text=$message;$status.ForeColor=[Drawing.Color]::DarkRed
        if($script:runtimeState -eq 'checking'){Show-RuntimeStatus 'unknown' ''}
        $go.Text=if($script:runtimeState -eq 'missing'){'Check again'}else{'Retry'}
        $go.Enabled=$true;$close.Text='Close';$close.Enabled=$true
        Write-Output ('Installation failed: '+$message)
        Finish-SelfTest $false $message
    }
    function Show-RuntimeStatus([string]$state,[string]$version){
        if(!$state){return}
        $script:runtimeState=$state;$script:runtimeVersion=$version
        $display=Get-StudioWebView2Display $state $version
        $webview.Visible=$display.downloadVisible;$runtimeLabel.Visible=!$display.downloadVisible
        $runtimeLabel.Text=$display.text
        $runtimeLabel.ForeColor=if($state -eq 'installed'){[Drawing.Color]::DarkGreen}else{[Drawing.Color]::Black}
    }
    function Start-InstallerWorker([bool]$requirementsOnly){
        $go.Enabled=$false;$close.Enabled=$false;$status.ForeColor=[Drawing.Color]::Black
        $script:started=Get-Date;$bar.Value=0;$steps.SelectedIndex=0
        $script:workerMode=if($requirementsOnly){'requirements'}else{'install'}
        $status.Text=if($requirementsOnly){'Checking Windows and WebView2. No download is needed if WebView2 is already installed.'}else{'Starting background installer...'}
        $webview.Enabled=$false
        try{
            if(Test-Path -LiteralPath $progressFile){Remove-Item -LiteralPath $progressFile -Force}
            $arguments='-NoProfile -STA -ExecutionPolicy Bypass -File "'+(Join-Path $PSScriptRoot 'Install-Core.ps1')+'" -Source "'+$source+'" -Destination "'+$destination+'" -ProgressFile "'+$progressFile+'"'
            if($SelfTest){$arguments+=' -NoShortcuts'}
            if($requirementsOnly){$arguments+=' -CheckRequirementsOnly'}
            $logName=if($requirementsOnly){'requirements'}else{'worker'}
            $script:worker=Start-Process -FilePath (Join-Path $PSHOME 'powershell.exe') -ArgumentList $arguments -WindowStyle Hidden -RedirectStandardOutput (Join-Path $session ($logName+'.log')) -RedirectStandardError (Join-Path $session ($logName+'-errors.log')) -PassThru
            # Retain the process handle so Windows PowerShell exposes its exit code.
            [void]$script:worker.Handle
            Write-Output ('Installer worker PID: '+$script:worker.Id)
            $timer.Start()
        }catch{$webview.Enabled=$true;Show-Failure $_.Exception.Message}
    }
    $go.Add_Click({
        if($script:installed){Start-Process -FilePath (Join-Path $destination 'build\IOWOLiveStudio.exe') -WorkingDirectory $destination;$form.Close();return}
        Start-InstallerWorker ($script:runtimeState -ne 'installed')
    })
    $timer.Add_Tick({
        $script:heartbeat++
        if(!$script:worker){return}
        $elapsed=(Get-Date)-$script:started
        $timing.Text=('{0}% complete | Elapsed {1:mm\:ss}' -f $bar.Value,$elapsed)
        $progress=Read-InstallerProgress
        if($progress){
            Show-RuntimeStatus ([string]$progress.runtimeState) ([string]$progress.runtimeVersion)
            $bar.Value=[Math]::Max(0,[Math]::Min(100,[int]$progress.percent));$status.Text=[string]$progress.message
            $steps.SelectedIndex=switch($progress.phase){'checking'{0};'verifying'{1};'copying'{2};'shortcuts'{3};'complete'{4};default{$steps.SelectedIndex}}
        }
        if($elapsed.TotalMinutes -ge 5 -and !$script:worker.HasExited){
            $script:worker.Kill();$script:worker.WaitForExit();$script:worker.Dispose();$script:worker=$null
            $timer.Stop();Show-Failure 'Installation exceeded five minutes. Review the setup logs, then retry.';return
        }
        if(!$script:worker.HasExited){return}
        $timer.Stop();$script:worker.WaitForExit();$code=$script:worker.ExitCode;$script:worker.Dispose();$script:worker=$null
        # The worker can finish between the earlier progress read and HasExited.
        $progress=Read-InstallerProgress
        if($progress){Show-RuntimeStatus ([string]$progress.runtimeState) ([string]$progress.runtimeVersion)}
        $webview.Enabled=$true
        Write-Output ('Installer worker exit code: '+$code)
        if($code -ne 0 -or !$progress -or !$progress.success){
            $message=if($progress -and $progress.message){[string]$progress.message}else{'The installer worker could not finish. Open setup logs for the error details.'}
            Show-Failure $message;return
        }
        if($script:workerMode -eq 'requirements'){
            $status.Text=(Get-StudioWebView2Display $script:runtimeState $script:runtimeVersion).detail+' Click Install to continue.'
            $timing.Text='Required components checked';$go.Text='Install';$go.Enabled=$true;$close.Enabled=$true
            if($SelfTest){$go.PerformClick()}
            return
        }
        $script:exitCode=0;$script:installed=$true;$bar.Value=100;$steps.SelectedIndex=4
        $status.Text='Installation complete. Use Camera / LAN setup for phone video and optional VB-CABLE setup for Facebook audio, then open Studio.'
        $timing.Text=('100% complete | Elapsed {0:mm\:ss}' -f $elapsed)
        $camera.Enabled=$true;$audio.Enabled=$true;$go.Text='Open Studio';$go.Enabled=$true;$close.Text='Finish';$close.Enabled=$true
        Finish-SelfTest $true 'Core installation completed without equipment changes.'
    })
    $camera.Add_Click({
        try{Start-Process -FilePath (Join-Path $PSHOME 'powershell.exe') -WorkingDirectory $destination -ArgumentList ('-NoProfile -STA -NoExit -ExecutionPolicy Bypass -File "'+(Join-Path $destination 'scripts\Setup-Prototype.ps1')+'" -DeferVBCable');$status.Text='Camera / LAN setup opened. Follow its status and any Windows approval prompts in that window.'}catch{[void][Windows.Forms.MessageBox]::Show($_.Exception.Message,'Equipment setup')}
    })
    $audio.Add_Click({
        try{Start-Process -FilePath (Join-Path $PSHOME 'powershell.exe') -WorkingDirectory $destination -ArgumentList ('-NoProfile -STA -NoExit -ExecutionPolicy Bypass -File "'+(Join-Path $destination 'scripts\Setup-VBCable.ps1')+'" -SkipIfInstalled');$status.Text='Optional VB-CABLE setup opened. Follow its progress in that window. Restart Windows only if its installer requests it.'}catch{[void][Windows.Forms.MessageBox]::Show($_.Exception.Message,'Audio setup')}
    })
    $webview.Add_Click({Start-Process 'https://developer.microsoft.com/microsoft-edge/webview2/'})
    $logs.Add_Click({Start-Process explorer.exe -ArgumentList ('"'+$session+'"')})
    $close.Add_Click({$form.Close()})
    $form.Add_FormClosing({param($sender,$eventArgs)
        if($script:worker -and !$script:worker.HasExited){$eventArgs.Cancel=$true;$status.Text='Installation is running. Please wait for it to finish before closing.'}
    })
    $form.Add_Shown({Write-Output ('Wizard visible: '+(Get-Date -Format o));Start-InstallerWorker $true})
    [void]$form.ShowDialog()
}catch{
    $script:exitCode=1
    $message='Setup could not start: '+$_.Exception.Message+"`r`nLogs: "+$session
    Write-Error $message -ErrorAction Continue
    try{[void][Windows.Forms.MessageBox]::Show($message,'Worship Media Studio installation')}catch{}
}finally{
    if($timer){$timer.Stop();$timer.Dispose()}
    if($form){$form.Dispose()}
    if($transcribing){Stop-Transcript | Out-Null}
}
exit $script:exitCode
