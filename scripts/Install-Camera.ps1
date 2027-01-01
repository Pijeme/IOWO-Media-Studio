param([string]$OperatorSid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value)
$ErrorActionPreference='Stop'
$identity=[Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if(!$identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
    $installer=Start-Process -FilePath 'powershell.exe' -WindowStyle Hidden -Verb RunAs -Wait -PassThru -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$PSCommandPath+'"'),'-OperatorSid',$OperatorSid)
    if($installer.ExitCode -ne 0){throw 'Camera installation did not complete. See .state\install.log.'};exit
}
$projectRoot=Split-Path -Parent $PSScriptRoot
New-Item -ItemType Directory -Path "$projectRoot\.state" -Force | Out-Null
Start-Transcript -Path "$projectRoot\.state\install.log" -Force | Out-Null
try{
    $installRoot=Join-Path $env:ProgramFiles 'IOWO Live Studio'
    $frameRoot=Join-Path $env:ProgramData 'IOWO Live Studio'
    foreach($binary in @('IOWOMediaSource.dll','IOWOCamera.exe')){if(!(Test-Path -LiteralPath "$projectRoot\build\$binary")){throw "Missing build\$binary. Run Build.ps1 first."}}
    New-Item -ItemType Directory -Path $installRoot,$frameRoot -Force | Out-Null
    # A failed camera activation can leave the old DLL loaded in Frame Server.
    # Register a content-versioned filename so an update does not overwrite it.
    $sourceHash=(Get-FileHash -LiteralPath "$projectRoot\build\IOWOMediaSource.dll" -Algorithm SHA256).Hash.Substring(0,12)
    $sourcePath=Join-Path $installRoot ("IOWOMediaSource.$sourceHash.dll")
    if(!(Test-Path -LiteralPath $sourcePath)){Copy-Item -LiteralPath "$projectRoot\build\IOWOMediaSource.dll" -Destination $sourcePath}
    Copy-Item -LiteralPath "$projectRoot\build\IOWOCamera.exe" -Destination $installRoot -Force
    # Operator writes frame data only. Executable code stays in Program Files.
    $dataAcl=[IO.Directory]::GetAccessControl($frameRoot,[Security.AccessControl.AccessControlSections]::Access)
    $dataAcl.SetAccessRuleProtection($true,$false)
    foreach($oldRule in @($dataAcl.Access)){$dataAcl.RemoveAccessRuleSpecific($oldRule)}
    foreach($fullSid in @('S-1-5-18','S-1-5-32-544')){
        $fullRule=New-Object Security.AccessControl.FileSystemAccessRule((New-Object Security.Principal.SecurityIdentifier($fullSid)),[Security.AccessControl.FileSystemRights]::FullControl,[Security.AccessControl.InheritanceFlags]'ContainerInherit,ObjectInherit',[Security.AccessControl.PropagationFlags]::None,[Security.AccessControl.AccessControlType]::Allow)
        $dataAcl.AddAccessRule($fullRule)
    }
    $operatorRule=New-Object Security.AccessControl.FileSystemAccessRule((New-Object Security.Principal.SecurityIdentifier($OperatorSid)),[Security.AccessControl.FileSystemRights]::Modify,[Security.AccessControl.InheritanceFlags]'ContainerInherit,ObjectInherit',[Security.AccessControl.PropagationFlags]::None,[Security.AccessControl.AccessControlType]::Allow)
    $dataAcl.SetAccessRule($operatorRule)
    foreach($sid in @('S-1-5-19','S-1-5-20')){
        $readRule=New-Object Security.AccessControl.FileSystemAccessRule((New-Object Security.Principal.SecurityIdentifier($sid)),[Security.AccessControl.FileSystemRights]::ReadAndExecute,[Security.AccessControl.InheritanceFlags]'ContainerInherit,ObjectInherit',[Security.AccessControl.PropagationFlags]::None,[Security.AccessControl.AccessControlType]::Allow)
        $dataAcl.SetAccessRule($readRule)
    }
    [IO.Directory]::SetAccessControl($frameRoot,$dataAcl)
    $trace=Join-Path $frameRoot 'camera-trace.log'
    if(!(Test-Path -LiteralPath $trace)){[IO.File]::WriteAllText($trace,'')}
    $traceAcl=[IO.File]::GetAccessControl($trace,[Security.AccessControl.AccessControlSections]::Access)
    foreach($sid in @('S-1-5-19','S-1-5-20')){
        $traceRule=New-Object Security.AccessControl.FileSystemAccessRule((New-Object Security.Principal.SecurityIdentifier($sid)),[Security.AccessControl.FileSystemRights]::AppendData,[Security.AccessControl.AccessControlType]::Allow)
        $traceAcl.SetAccessRule($traceRule)
    }
    [IO.File]::SetAccessControl($trace,$traceAcl)
    $binaryAcl=[IO.Directory]::GetAccessControl($installRoot,[Security.AccessControl.AccessControlSections]::Access)
    foreach($sid in @('S-1-5-19','S-1-5-20','S-1-15-2-1')){
        $readRule=New-Object Security.AccessControl.FileSystemAccessRule((New-Object Security.Principal.SecurityIdentifier($sid)),[Security.AccessControl.FileSystemRights]::ReadAndExecute,[Security.AccessControl.InheritanceFlags]'ContainerInherit,ObjectInherit',[Security.AccessControl.PropagationFlags]::None,[Security.AccessControl.AccessControlType]::Allow)
        $binaryAcl.SetAccessRule($readRule)
    }
    [IO.Directory]::SetAccessControl($installRoot,$binaryAcl)
    $clsid='HKLM:\SOFTWARE\Classes\CLSID\{B3F62FE1-8641-4C64-A913-80B48E145A72}'
    New-Item -Path "$clsid\InprocServer32" -Force | Out-Null
    Set-Item -LiteralPath $clsid -Value 'WMS Virtual Camera Media Source'
    Set-Item -LiteralPath "$clsid\InprocServer32" -Value $sourcePath
    New-ItemProperty -LiteralPath "$clsid\InprocServer32" -Name ThreadingModel -Value Both -PropertyType String -Force | Out-Null
    # Cleanly remove the legacy 'IOWO Virtual Camera' entry so users do not see duplicates.
    try{& "$installRoot\IOWOCamera.exe" remove-legacy | Out-Null}catch{}
    & "$installRoot\IOWOCamera.exe" probe
    if($LASTEXITCODE -ne 0){throw 'Installed camera COM source could not be activated.'}
    Write-Output 'WMS Virtual Camera installed. Restart your laptop once so browsers and streaming apps refresh the new camera name.'
}finally{Stop-Transcript | Out-Null}
