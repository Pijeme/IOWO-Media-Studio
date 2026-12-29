param([switch]$StatusOnly,[switch]$PrepareOnly,[switch]$FunctionsOnly,[switch]$Preview,[switch]$SkipIfInstalled)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot

function Get-VBCableStatus([object[]]$Devices){
    if(!$PSBoundParameters.ContainsKey('Devices')){
        $Devices=@(foreach($direction in @('Render','Capture')){
            $base='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\'+$direction
            if(Test-Path -LiteralPath $base){foreach($key in Get-ChildItem -LiteralPath $base){
                $properties=Get-ItemProperty -LiteralPath ($key.PSPath+'\Properties')
                $state=(Get-ItemProperty -LiteralPath $key.PSPath).DeviceState
                [pscustomobject]@{direction=$direction;name=($properties.'{a45c254e-df1c-4efd-8020-67d146a850e0},2'+' ('+$properties.'{b3f8fa53-0004-438e-9003-51a46e139bfc},6'+')');state=$state}
            }}
        })
    }
    $render=@($Devices | Where-Object {$_.direction -eq 'Render' -and $_.name -match '^CABLE (Input|In \d+ch) \(VB-Audio'})
    $capture=@($Devices | Where-Object {$_.direction -eq 'Capture' -and $_.name -match '^CABLE (Output|Out \d+ch) \(VB-Audio'})
    [pscustomobject]@{installed=($render.Count -gt 0 -and $capture.Count -gt 0);active=(@($render | Where-Object state -eq 1).Count -gt 0 -and @($capture | Where-Object state -eq 1).Count -gt 0);render=@($render | ForEach-Object name);capture=@($capture | ForEach-Object name)}
}

function Get-VBCableInstaller {
    $package=& "$PSScriptRoot\Get-VBCable.ps1"
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $folder=Join-Path $root ('.state\setup\vbcable-'+[Guid]::NewGuid().ToString('N'))
    $absolute=[IO.Path]::GetFullPath($folder).TrimEnd('\')+'\'
    $archive=[IO.Compression.ZipFile]::OpenRead($package)
    try{foreach($entry in $archive.Entries){$target=[IO.Path]::GetFullPath((Join-Path $folder $entry.FullName));if(!$target.StartsWith($absolute,[StringComparison]::OrdinalIgnoreCase)){throw 'Invalid VB-CABLE package path.'}}}finally{$archive.Dispose()}
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
    [IO.Compression.ZipFile]::ExtractToDirectory($package,$folder)
    $installer=Join-Path $folder 'VBCABLE_Setup_x64.exe'
    $signature=Get-AuthenticodeSignature -LiteralPath $installer
    if($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'BUREL VINCENT'){throw 'VB-CABLE publisher verification failed.'}
    return $installer
}

if($FunctionsOnly){return}
if($PrepareOnly){& "$PSScriptRoot\Get-VBCable.ps1";return}
$status=Get-VBCableStatus
if($StatusOnly){$status | ConvertTo-Json -Depth 4;return}
if($status.installed -and $SkipIfInstalled -and !$Preview){Write-Output 'VB-CABLE is already installed. Its devices and settings were preserved.';return}
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$form=New-Object Windows.Forms.Form
$form.Text='Worship Media Studio — Facebook audio setup';$form.ClientSize=New-Object Drawing.Size(590,360)
$form.StartPosition='CenterScreen';$form.FormBorderStyle='FixedDialog';$form.MaximizeBox=$false;$form.MinimizeBox=$false
$title=New-Object Windows.Forms.Label;$title.SetBounds(20,16,550,32);$title.Text='VB-CABLE — FREE to download and try';$title.Font=New-Object Drawing.Font('Segoe UI',15,[Drawing.FontStyle]::Bold)
$description=New-Object Windows.Forms.Label;$description.SetBounds(20,57,550,91);$description.Text="Send your custom Studio audio mix to Facebook Live.`r`n`r`nVB-CABLE is donationware developed by VB-Audio. Donations are welcome; professional and organizational licensing conditions apply."
$website=New-Object Windows.Forms.LinkLabel;$website.SetBounds(20,152,280,24);$website.Text='VB-Audio website / support the developer';$website.Add_LinkClicked({Start-Process 'https://vb-audio.com/Cable/'})
$terms=New-Object Windows.Forms.LinkLabel;$terms.SetBounds(320,152,240,24);$terms.Text='View VB-CABLE licensing terms';$terms.Add_LinkClicked({Start-Process 'https://vb-audio.com/Services/licensing.htm'})
$notice=New-Object Windows.Forms.Label;$notice.SetBounds(20,186,550,69);$notice.Text=if($status.installed){'VB-CABLE is already installed. Its settings will be preserved.'}else{"Studio sends audio to CABLE Input. In Facebook, select CABLE Output as your microphone.`r`nThe original VB-Audio installer will open. Choose Later / No if asked to restart during setup. Restart Windows after saving your work; Studio never restarts automatically."}
$install=New-Object Windows.Forms.Button;$install.SetBounds(20,277,180,36);$install.Text='Install VB-CABLE';$install.Enabled=!$status.installed
$close=New-Object Windows.Forms.Button;$close.SetBounds(389,277,180,36);$close.Text=if($status.installed){'Done'}else{'Skip for now'};$close.Add_Click({$form.Close()})
$install.Add_Click({
    try{
        $install.Enabled=$false;$notice.Text='Preparing the original VB-Audio package…';$form.Refresh()
        $file=Get-VBCableInstaller
        $process=Start-Process -FilePath $file -WorkingDirectory (Split-Path -Parent $file) -Verb RunAs -WindowStyle Normal -PassThru -Wait
        $notice.Text='VB-Audio setup has closed. If you installed VB-CABLE, restart Windows when convenient, then select CABLE Output in Facebook. No restart was requested by IOWO.'
        $close.Text='Done'
    }catch{$notice.Text='VB-CABLE setup: '+$_.Exception.Message+'. You can also download it from the official website.';$install.Enabled=$true}
})
$form.Controls.AddRange(@($title,$description,$website,$terms,$notice,$install,$close));$form.CancelButton=$close
try{[void]$form.ShowDialog()}finally{$form.Dispose()}
