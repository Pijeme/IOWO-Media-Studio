param([Parameter(Mandatory=$true)][string]$RequestFile,[switch]$ValidateOnly,[switch]$SelfTest)
$ErrorActionPreference='Stop'
trap {
    $failure=$_.Exception.Message
    if(!$ValidateOnly -and !$SelfTest){try{Add-Type -AssemblyName System.Windows.Forms;[void][Windows.Forms.MessageBox]::Show('The update could not start. Your installed application was not changed.'+"`r`n"+$failure,'Studio update',0,48)}catch{}}
    Write-Error $failure -ErrorAction Continue
    exit 1
}
function Resolve-Within([string]$Base,[string]$Relative){
    $prefix=[IO.Path]::GetFullPath($Base).TrimEnd('\')+'\'
    $result=[IO.Path]::GetFullPath((Join-Path $prefix $Relative))
    if(!$result.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)){throw 'Update path is outside Studio.'}
    return $result
}
$requestPath=[IO.Path]::GetFullPath($RequestFile)
if($requestPath -ne (Join-Path $PSScriptRoot 'request.json')){throw 'The update request must be next to this update helper.'}
$request=Get-Content -LiteralPath $requestPath -Raw | ConvertFrom-Json
$root=[IO.Path]::GetFullPath([string]$request.root).TrimEnd('\')
$jobName=Split-Path $PSScriptRoot -Leaf
if($jobName -notmatch '^[a-f0-9]{32}$' -or $PSScriptRoot -ne (Resolve-Within $root ('.state\updates\'+$jobName))){throw 'The update job is outside this Studio installation.'}
$installer=Join-Path $PSScriptRoot 'IOWO-Media-Studio-Setup.exe'
if($request.installer -ne $installer -or $request.sha256 -notmatch '^[a-f0-9]{64}$' -or $request.version -notmatch '^\d+\.\d+\.\d+$' -or [long]$request.size -lt 1024 -or [long]$request.size -gt 1GB){throw 'Invalid update request.'}
if(!(Test-Path -LiteralPath (Join-Path $root 'build\IOWOLiveStudio.exe'))){throw 'The existing Studio executable was not found.'}
if((Get-Item -LiteralPath $installer).Length -ne [long]$request.size -or (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash -ne $request.sha256){throw 'The downloaded installer failed SHA-256 verification.'}
if($ValidateOnly){Write-Output 'Update handoff paths and installer checksum verified.';exit 0}
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$form=New-Object Windows.Forms.Form
$form.Text='Updating Worship Media Studio';$form.ClientSize=New-Object Drawing.Size(580,145);$form.StartPosition='CenterScreen';$form.FormBorderStyle='FixedDialog';$form.MaximizeBox=$false
if($SelfTest){$form.Opacity=0;$form.ShowInTaskbar=$false}
$label=New-Object Windows.Forms.Label;$label.SetBounds(18,18,540,60);$label.Text='Waiting for Studio to close...'
$bar=New-Object Windows.Forms.ProgressBar;$bar.SetBounds(18,92,540,22);$bar.Style='Marquee'
$form.Controls.AddRange(@($label,$bar));$script:working=$true;$form.Add_FormClosing({param($s,$e)if($script:working){$e.Cancel=$true}});$form.Show()
function Status([string]$message){$label.Text=$message;$form.Refresh();[Windows.Forms.Application]::DoEvents()}
function Open-Studio {
    $exe=Join-Path $root 'build\IOWOLiveStudio.exe'
    $running=@(Get-Process IOWOLiveStudio -ErrorAction SilentlyContinue | Where-Object {$_.Path -eq $exe})
    if(!$running.Count){Start-Process -FilePath $exe -WorkingDirectory $root}
}
$backup=$null;$program=@();$startedInstaller=$false
try{
    $parent=$null;if([int]$request.parent -gt 0){$parent=Get-Process -Id ([int]$request.parent) -ErrorAction SilentlyContinue}
    if($parent -and $parent.StartTime.ToUniversalTime().Ticks -eq [long]$request.parentStarted){
        $deadline=(Get-Date).AddSeconds(90)
        while(!$parent.HasExited){if((Get-Date) -gt $deadline){throw 'Studio is still closing. The update was not installed. Close Studio and try again.'};[Windows.Forms.Application]::DoEvents();Start-Sleep -Milliseconds 100;$parent.Refresh()}
    }
    if(Get-Process IOWOLiveStudio -ErrorAction SilentlyContinue){throw 'Another Studio instance is open. Close it before updating.'}
    $backup=Resolve-Within $root ('.state\update-backups\'+(Get-Date -Format yyyyMMdd-HHmmss)+'-'+$jobName.Substring(0,8));New-Item -ItemType Directory -Path $backup -Force | Out-Null
    $build=Join-Path $root 'build'
    foreach($name in @('IOWOLiveStudio.exe','IOWOMediaSource.dll','IOWOCamera.exe','IOWOSlideCapture.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll','NAudio.Core.dll','NAudio.Asio.dll','NAudio.Wasapi.dll','Microsoft.Win32.Registry.dll')){$file=Join-Path $build $name;if(Test-Path -LiteralPath $file){$program+=Get-Item -LiteralPath $file}}
    foreach($directory in @('web','scripts')){$path=Join-Path $root $directory;if(Test-Path -LiteralPath $path){$program+=Get-ChildItem -LiteralPath $path -File -Recurse | Where-Object {!($_.Attributes -band [IO.FileAttributes]::ReparsePoint)}}}
    foreach($file in $program){$relative=$file.FullName.Substring($root.Length+1);Status ('Backing up application: '+$relative);$to=Resolve-Within (Join-Path $backup 'program') $relative;New-Item -ItemType Directory -Path (Split-Path -Parent $to) -Force | Out-Null;Copy-Item -LiteralPath $file.FullName -Destination $to}
    $state=Join-Path $root '.state';$data=@(Get-ChildItem -LiteralPath $state -File | Where-Object {$_.Extension -in @('.json','.db','.pfx','.cer','.txt') -or $_.Name -match '\.db-(wal|shm)$'})
    foreach($directory in @('accounts','audio','offline','bibles')){$path=Join-Path $state $directory;if(Test-Path -LiteralPath $path){$data+=Get-ChildItem -LiteralPath $path -File -Recurse | Where-Object {!($_.Attributes -band [IO.FileAttributes]::ReparsePoint)}}}
    foreach($file in $data){$relative=$file.FullName.Substring($state.Length+1);Status ('Backing up settings and library: '+$file.Name);$to=Resolve-Within (Join-Path $backup 'data') $relative;New-Item -ItemType Directory -Path (Split-Path -Parent $to) -Force | Out-Null;Copy-Item -LiteralPath $file.FullName -Destination $to}
    @{version=$request.version;createdUtc=(Get-Date).ToUniversalTime().ToString('o');root=$root;program=@($program | ForEach-Object {$_.FullName.Substring($root.Length+1)})} | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $backup 'backup.json') -Encoding UTF8
    Status 'Backup complete. Opening the Studio update installer...'
    # Verify again after waiting/backing up, immediately before executing the file.
    if((Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash -ne $request.sha256){throw 'The installer changed after verification.'}
    $process=Start-Process -FilePath $installer -ArgumentList '/NORESTART' -WorkingDirectory $root -PassThru
    $startedInstaller=$true;$form.Hide();$process.WaitForExit()
    if($process.ExitCode -ne 0){throw ('The update installer was cancelled or failed (code '+$process.ExitCode+').')}
    $version=[Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $root 'build\IOWOLiveStudio.exe'))
    if(('{0}.{1}.{2}' -f $version.FileMajorPart,$version.FileMinorPart,$version.FileBuildPart) -ne $request.version){throw 'The installer did not install the expected Studio version.'}
    Open-Studio
}catch{
    $failure=$_.Exception.Message;$restoreErrors=@()
    if($startedInstaller -and $backup -and (Test-Path -LiteralPath (Join-Path $backup 'program'))){
        $form.Show();Status 'Update did not finish. Restoring the previous application...'
        foreach($file in $program){try{$relative=$file.FullName.Substring($root.Length+1);$from=Resolve-Within (Join-Path $backup 'program') $relative;$to=Resolve-Within $root $relative;Copy-Item -LiteralPath $from -Destination $to -Force}catch{$restoreErrors+=$_.Exception.Message}}
    }
    $message=$failure+$(if($restoreErrors.Count){"`r`nClose Studio before restoring files from the backup."}elseif($startedInstaller){"`r`nThe previous application files were restored."}else{"`r`nYour application files were not changed."})+$(if($backup){"`r`nBackup: "+$backup}else{''})
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'update-error.txt'),$message+"`r`n"+$_.ScriptStackTrace)
    if(!$SelfTest){[void][Windows.Forms.MessageBox]::Show($message,'Studio update',0,48)}else{Write-Output $message}
    if(!$restoreErrors.Count){try{Open-Studio}catch{}}
}finally{$script:working=$false;$form.Close();$form.Dispose()}
