$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$fixture=Join-Path ([IO.Path]::GetTempPath()) ('iowo-update-handoff-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
$job=Join-Path $fixture ('.state\updates\'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $job -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $fixture 'build') -Force | Out-Null
[IO.File]::WriteAllText((Join-Path $fixture 'build\IOWOLiveStudio.exe'),'Synthetic fixture - never executed')
$installer=Join-Path $job 'IOWO-Media-Studio-Setup.exe'
$bytes=New-Object byte[] 2048;$bytes[0]=77;$bytes[1]=90;[IO.File]::WriteAllBytes($installer,$bytes)
$helper=Join-Path $job 'Start-AppUpdate.ps1';Copy-Item -LiteralPath (Join-Path $root 'scripts\Start-AppUpdate.ps1') -Destination $helper
$requestFile=Join-Path $job 'request.json'
$request=@{root=$fixture;installer=$installer;sha256=(Get-FileHash -LiteralPath $installer).Hash.ToLowerInvariant();size=$bytes.Length;version='0.2.2';parent=0;parentStarted=0}
function Invoke-Validation {
    $request | ConvertTo-Json | Set-Content -LiteralPath $requestFile -Encoding UTF8
    $info=New-Object Diagnostics.ProcessStartInfo
    $info.FileName=Join-Path $PSHOME 'powershell.exe';$info.Arguments='-NoProfile -ExecutionPolicy Bypass -File "'+$helper+'" -RequestFile "'+$requestFile+'" -ValidateOnly';$info.UseShellExecute=$false;$info.CreateNoWindow=$true;$info.RedirectStandardError=$true;$info.RedirectStandardOutput=$true
    $process=[Diagnostics.Process]::Start($info);$output=$process.StandardOutput.ReadToEnd();$errorOutput=$process.StandardError.ReadToEnd();$process.WaitForExit();return $process.ExitCode
}
if((Invoke-Validation) -ne 0){throw 'Valid update handoff rejected.'}
$request.sha256='0'*64;if((Invoke-Validation) -eq 0){throw 'Changed installer was accepted.'}
$request.sha256=(Get-FileHash -LiteralPath $installer).Hash.ToLowerInvariant();$request.installer=Join-Path $fixture 'outside-job.exe';if((Invoke-Validation) -eq 0){throw 'Installer outside its update job was accepted.'}
Write-Output 'Update handoff: correct job paths and checksum accepted; changed files and outside-job paths rejected. No installer executed: PASS'
