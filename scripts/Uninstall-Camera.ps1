$ErrorActionPreference='Stop'
$identity=[Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if(!$identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
    $removal=Start-Process -FilePath 'powershell.exe' -WindowStyle Hidden -Verb RunAs -Wait -PassThru -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$PSCommandPath+'"'))
    if($removal.ExitCode -ne 0){throw 'Camera removal did not complete. Close camera apps and try again.'};exit
}
$installRoot=[IO.Path]::GetFullPath((Join-Path $env:ProgramFiles 'IOWO Live Studio'))
$expected=[IO.Path]::GetFullPath($env:ProgramFiles).TrimEnd('\')+'\IOWO Live Studio'
if($installRoot -ne $expected){throw 'Unexpected camera installation directory.'}
$helper=Join-Path $installRoot 'IOWOCamera.exe'
if(Test-Path -LiteralPath $helper){& $helper remove;if($LASTEXITCODE -ne 0){throw 'Windows could not unregister the virtual camera.'}}
$clsid='HKLM:\SOFTWARE\Classes\CLSID\{B3F62FE1-8641-4C64-A913-80B48E145A72}'
if(Test-Path -LiteralPath $clsid){Remove-Item -LiteralPath "$clsid\InprocServer32" -Force;Remove-Item -LiteralPath $clsid -Force}
if(Test-Path -LiteralPath $installRoot){
    foreach($file in Get-ChildItem -LiteralPath $installRoot -File){
        if($file.Name -eq 'IOWOMediaSource.dll' -or $file.Name -eq 'IOWOCamera.exe' -or $file.Name -match '^IOWOMediaSource\.[A-Fa-f0-9]{12}\.dll$'){Remove-Item -LiteralPath $file.FullName -Force}
    }
}
Write-Output 'Camera unregistered and component files removed. Network certificates and frame data are retained.'
