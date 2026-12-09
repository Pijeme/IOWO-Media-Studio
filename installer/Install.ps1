# Graphical entry point for a prepared, private IOWO release package.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()
$source=Join-Path $PSScriptRoot 'payload'
$destination=Join-Path $env:LOCALAPPDATA 'IOWO Media Studio'
$form=New-Object Windows.Forms.Form
$form.Text='IOWO Media Studio - Installation'
$form.ClientSize=New-Object Drawing.Size(650,440)
$form.StartPosition='CenterScreen'
$form.FormBorderStyle='FixedDialog'
$form.MaximizeBox=$false
$title=New-Object Windows.Forms.Label
$title.SetBounds(22,15,610,34);$title.Font=New-Object Drawing.Font('Segoe UI',18,[Drawing.FontStyle]::Bold);$title.Text='Welcome to IOWO Media Studio'
$desc=New-Object Windows.Forms.Label
$desc.SetBounds(22,61,610,78);$desc.Text="Install worship lyrics, Scripture presentation, announcements, and live production tools. The authorized offline Bible database is included. No church account is needed until Studio opens."
$lan=New-Object Windows.Forms.Label
$lan.SetBounds(22,145,610,74);$lan.Text="IMPORTANT FOR MOBILE CAMERAS: Connect your laptop to the router with an Ethernet LAN cable. Join the same router's Wi-Fi on your phones. Avoid guest Wi-Fi and mobile data. You may configure networking later."
$lan.Font=New-Object Drawing.Font('Segoe UI',10,[Drawing.FontStyle]::Bold)
$network=New-Object Windows.Forms.CheckBox
$network.SetBounds(22,226,600,24);$network.Text='Configure the LAN camera network now';$network.Checked=$true
$audio=New-Object Windows.Forms.CheckBox
$audio.SetBounds(22,254,600,24);$audio.Text='Offer optional VB-CABLE installation after Studio is ready';$audio.Checked=$true
$location=New-Object Windows.Forms.Label
$location.SetBounds(22,286,610,30);$location.Text='Install location: '+$destination
$status=New-Object Windows.Forms.Label
$status.SetBounds(22,319,610,55);$status.Text='Click Install. Keep Studio closed while installing or updating.'
try{$cpu=Get-CimInstance Win32_Processor | Select-Object -First 1;$ram=[Math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory/1GB,1);$cores=[Environment]::ProcessorCount;$profile=if($ram -le 4.5 -or $cores -le 2){'Ultra Lite'}elseif($ram -le 8 -or $cores -le 4){'Economy'}else{'Balanced'};$status.Text=$cpu.Name+' / '+$ram+' GB RAM. Suggested: '+$profile+' (optional). Keep Studio closed.'}catch{}
$go=New-Object Windows.Forms.Button
$go.SetBounds(410,390,105,32);$go.Text='Install'
$close=New-Object Windows.Forms.Button
$close.SetBounds(525,390,105,32);$close.Text='Cancel';$close.Add_Click({$form.Close()})
function New-StudioShortcut($file,$target,$arguments=''){
    $shell=New-Object -ComObject WScript.Shell
    try{$shortcut=$shell.CreateShortcut($file);$shortcut.TargetPath=$target;$shortcut.Arguments=$arguments;$shortcut.WorkingDirectory=$destination;$shortcut.IconLocation=(Join-Path $destination 'web\studio.ico');$shortcut.Save()}finally{[void][Runtime.InteropServices.Marshal]::ReleaseComObject($shell)}
}
function Show-InstallStatus([string]$message){$status.Text=$message;$form.Refresh()}
$go.Add_Click({
    if($go.Text -eq 'Open Studio'){Start-Process (Join-Path $destination 'build\IOWOLiveStudio.exe');$form.Close();return}
    $go.Enabled=$false;$close.Enabled=$false
    try{
        if(Get-Process IOWOLiveStudio -ErrorAction SilentlyContinue){throw 'Close IOWO Media Studio and retry.'}
        $build=[int](Get-CimInstance Win32_OperatingSystem).BuildNumber
        if(![Environment]::Is64BitOperatingSystem -or $build -lt 19045){throw 'Windows 10 22H2 x64 or Windows 11 x64 is required.'}
        $manifest=Get-Content -LiteralPath (Join-Path $source 'release-manifest.json') -Raw | ConvertFrom-Json
        foreach($item in $manifest.files){
            $relative=[string]$item.path
            if($relative -match '(^|[\\/])\.\.([\\/]|$)' -or [IO.Path]::IsPathRooted($relative) -or $relative.StartsWith('.state\',[StringComparison]::OrdinalIgnoreCase)){throw 'Invalid package path.'}
            $file=Join-Path $source $relative
            if(!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $item.sha256){throw ('Package file missing or damaged: '+$relative)}
        }
        $runtimeRoots=@((Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft\EdgeWebView\Application'),(Join-Path $env:LOCALAPPDATA 'Microsoft\EdgeWebView\Application'))
        $runtime=@(foreach($dir in $runtimeRoots){if(Test-Path -LiteralPath $dir){Get-ChildItem -LiteralPath $dir -Filter msedgewebview2.exe -Recurse -ErrorAction SilentlyContinue}})
        if(!$runtime.Count){[void][Windows.Forms.MessageBox]::Show('Microsoft Edge WebView2 Runtime is required. The official download page will open. Install the Evergreen Runtime, then retry this installer.','WebView2 required');Start-Process 'https://developer.microsoft.com/microsoft-edge/webview2/';throw 'Install WebView2 Runtime, then retry.'}
        Show-InstallStatus 'Copying program files and offline Bible library...'
        $fresh=!(Test-Path -LiteralPath (Join-Path $destination 'build\IOWOLiveStudio.exe'))
        New-Item -ItemType Directory -Path $destination -Force | Out-Null
        $state=Join-Path $destination '.state'
        New-Item -ItemType Directory -Path $state -Force | Out-Null
        if($fresh){Set-Content -LiteralPath (Join-Path $state 'first-run.pending') -Value '1' -Encoding ASCII}
        foreach($item in $manifest.files){
            $relative=[string]$item.path;$target=Join-Path $destination $relative
            if($relative -eq 'offline-bible\bible.db'){$target=Join-Path $destination '.state\bibles\bible.db';if(Test-Path -LiteralPath $target){continue}}
            New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
            Copy-Item -LiteralPath (Join-Path $source $relative) -Destination $target -Force
        }
        $desktop=[Environment]::GetFolderPath('DesktopDirectory');$programs=Join-Path ([Environment]::GetFolderPath('Programs')) 'IOWO Media Studio'
        New-Item -ItemType Directory -Path $programs -Force | Out-Null
        $exe=Join-Path $destination 'build\IOWOLiveStudio.exe'
        New-StudioShortcut (Join-Path $desktop 'IOWO Media Studio.lnk') $exe
        New-StudioShortcut (Join-Path $programs 'IOWO Media Studio.lnk') $exe
        New-StudioShortcut (Join-Path $programs 'Network Setup.lnk') (Join-Path $destination 'Setup.cmd')
        New-StudioShortcut (Join-Path $programs 'Virtual Audio Setup.lnk') (Join-Path $PSHOME 'powershell.exe') ('-NoProfile -ExecutionPolicy Bypass -File "'+(Join-Path $destination 'scripts\Setup-VBCable.ps1')+'" -SkipIfInstalled')
        Show-InstallStatus 'Configuring Studio. Approve Windows administrator requests.'
        $argsList=@('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+(Join-Path $destination 'scripts\Setup-Prototype.ps1')+'"'),'-DeferVBCable')
        if(!$network.Checked){$argsList+='-SkipNetwork'}
        $process=Start-Process powershell.exe -ArgumentList $argsList -Wait -PassThru
        if($process.ExitCode -ne 0){[void][Windows.Forms.MessageBox]::Show('The program and desktop shortcut are installed, but optional setup did not finish. Run Network Setup later.','Setup warning')}
        Set-Content -LiteralPath (Join-Path $state 'installation-complete.txt') -Value (Get-Date -Format o) -Encoding ASCII
        Show-InstallStatus 'Studio is installed. Optional audio setup is the final step.'
        if($audio.Checked){
            [void][Windows.Forms.MessageBox]::Show('Studio and its Bible library are installed. VB-CABLE opens next. Choose No/Later if it asks to restart. If Windows restarts anyway, the desktop shortcut is already ready. You can retry audio setup from the Start menu.','Optional virtual audio')
            Start-Process powershell.exe -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+(Join-Path $destination 'scripts\Setup-VBCable.ps1')+'"'),'-SkipIfInstalled') -Wait
        }
        Show-InstallStatus 'Installation complete. Open Studio now, or restart first if VB-CABLE was newly installed.'
        $go.Text='Open Studio';$go.Enabled=$true;$close.Text='Finish';$close.Enabled=$true
    }catch{Show-InstallStatus ('Installation: '+$_.Exception.Message);$go.Enabled=$true;$close.Enabled=$true;[void][Windows.Forms.MessageBox]::Show($_.Exception.Message,'IOWO installation')}
})
$form.Controls.AddRange(@($title,$desc,$lan,$network,$audio,$location,$status,$go,$close))
try{[void]$form.ShowDialog()}finally{$form.Dispose()}
