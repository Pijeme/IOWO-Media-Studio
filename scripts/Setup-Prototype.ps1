param([string]$Address,[switch]$PresentationOnly,[switch]$DeferVBCable,[switch]$SkipNetwork)
$ErrorActionPreference='Stop'
$os=Get-CimInstance Win32_OperatingSystem
$build=[int]$os.BuildNumber
if(![Environment]::Is64BitOperatingSystem -or $build -lt 19045){throw 'IOWO Media Studio targets Windows 10 22H2 x64 or Windows 11 x64.'}
$cpu=Get-CimInstance Win32_Processor | Select-Object -First 1
$ram=[Math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory/1GB,1)
$gpu=@(Get-CimInstance Win32_VideoController | ForEach-Object {$_.Name}) -join ', '
$cores=[Environment]::ProcessorCount
$disk=[IO.DriveInfo]::new([IO.Path]::GetPathRoot($PSScriptRoot))
$profile=if($ram -le 4.5 -or $cores -le 2){'Ultra Lite: 360p / 15 FPS phones, 720p Second Screen'}elseif($ram -le 8 -or $cores -le 4){'Economy: 540p / 15-20 FPS phones, 720p Second Screen'}else{'Balanced: test full production before increasing load'}
Write-Host ('Windows build: '+$build+' | '+$cpu.Name+' | '+$ram+' GB RAM | '+$cores+' logical CPUs')
Write-Host ('Graphics: '+$gpu+' | Free storage: '+[Math]::Round($disk.AvailableFreeSpace/1GB,1)+' GB')
Write-Host ('Recommended settings (optional): '+$profile)
if($build -lt 22000){Write-Warning 'Windows 10: IOWO virtual webcam is not available yet. Presentation, audio and local camera workflows can still be used.'}
Write-Host 'PHONE CAMERAS: Connect this laptop to the router using an Ethernet LAN cable. Connect phones to the SAME router Wi-Fi (not guest Wi-Fi or mobile data). Without LAN, you can still use local presentations.' -ForegroundColor Cyan
$networkSkipped=$PresentationOnly.IsPresent -or $SkipNetwork.IsPresent
if(!$networkSkipped){try{& "$PSScriptRoot\Setup-Network.ps1" -Address $Address}catch{Write-Warning ('Phone network setup was skipped: '+$_.Exception.Message);$networkSkipped=$true}}
$script=Join-Path $PSScriptRoot 'Complete-Install.ps1'
$operatorSid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$installArgs=@('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$script+'"'),'-OperatorSid',$operatorSid)
if($networkSkipped){$installArgs+='-SkipNetwork'}
if($PresentationOnly){$installArgs+='-SkipCamera'}
if($DeferVBCable){$installArgs+='-DeferVBCable'}
$install=Start-Process -FilePath powershell.exe -Verb RunAs -Wait -PassThru -ArgumentList $installArgs
if($install.ExitCode -ne 0){throw 'Windows installation did not complete. See .state\install.log.'}
Write-Output 'Setup complete. Double-click Launch.cmd, then connect your phones.'
