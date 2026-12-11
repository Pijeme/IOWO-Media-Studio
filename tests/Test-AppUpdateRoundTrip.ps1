# Disposable applications exercise backup, installation and rollback. No real setup or devices.
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
$fixture=Join-Path ([IO.Path]::GetTempPath()) ('iowo-update-roundtrip-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $fixture | Out-Null
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
foreach($version in @('0.2.1','0.2.2')){
    $code='using System;using System.IO;[assembly:System.Reflection.AssemblyFileVersion("'+$version+'.0")]class FixtureApp{static void Main(){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","opened-version.txt"),"'+$version+'");}}'
    $source=Join-Path $fixture ($version+'.cs');[IO.File]::WriteAllText($source,$code)
    & $compiler /nologo /target:winexe /platform:x64 ('/out:'+(Join-Path $fixture ($version+'.exe'))) $source
    if($LASTEXITCODE -ne 0){throw 'Fixture app compilation failed.'}
}
$source=Join-Path $fixture 'installer.cs'
[IO.File]::WriteAllText($source,'using System;using System.IO;class FixtureInstaller{static int Main(){string root=Environment.CurrentDirectory;File.Copy(Path.Combine(root,"new-app.exe"),Path.Combine(root,"build","IOWOLiveStudio.exe"),true);File.WriteAllText(Path.Combine(root,"web","studio.html"),"Updated fixture");return File.Exists(Path.Combine(root,"fail-test"))?1:0;}}')
& $compiler /nologo /target:winexe /platform:x64 ('/out:'+(Join-Path $fixture 'fake-installer.exe')) $source
if($LASTEXITCODE -ne 0){throw 'Fixture installer compilation failed.'}
foreach($scenario in @('success','cancel-or-failure','wrong-version')){
    $root=Join-Path $fixture $scenario;$job=Join-Path $root ('.state\updates\'+[Guid]::NewGuid().ToString('N'))
    foreach($directory in @($job,(Join-Path $root 'build'),(Join-Path $root 'web'),(Join-Path $root '.state\accounts\fixture'))){New-Item -ItemType Directory -Path $directory -Force | Out-Null}
    Copy-Item -LiteralPath (Join-Path $fixture '0.2.1.exe') -Destination (Join-Path $root 'build\IOWOLiveStudio.exe');Copy-Item -LiteralPath (Join-Path $fixture '0.2.2.exe') -Destination (Join-Path $root 'new-app.exe')
    [IO.File]::WriteAllText((Join-Path $root 'web\studio.html'),'Original fixture');[IO.File]::WriteAllText((Join-Path $root '.state\accounts\fixture\songs.db'),'Private synthetic database');[IO.File]::WriteAllText((Join-Path $root '.state\devices.json'),'Synthetic pairings')
    if($scenario -eq 'cancel-or-failure'){[IO.File]::WriteAllText((Join-Path $root 'fail-test'),'1')}
    $installer=Join-Path $job 'IOWO-Media-Studio-Setup.exe';Copy-Item -LiteralPath (Join-Path $fixture 'fake-installer.exe') -Destination $installer
    $helper=Join-Path $job 'Start-AppUpdate.ps1';Copy-Item -LiteralPath (Join-Path $projectRoot 'scripts\Start-AppUpdate.ps1') -Destination $helper
    $version=if($scenario -eq 'wrong-version'){'0.2.3'}else{'0.2.2'};$request=Join-Path $job 'request.json'
    @{root=$root;installer=$installer;size=(Get-Item -LiteralPath $installer).Length;sha256=(Get-FileHash -LiteralPath $installer).Hash.ToLowerInvariant();version=$version;parent=0;parentStarted=0} | ConvertTo-Json | Set-Content -LiteralPath $request -Encoding UTF8
    $process=Start-Process -FilePath (Join-Path $PSHOME 'powershell.exe') -WindowStyle Hidden -PassThru -ArgumentList ('-NoProfile -STA -ExecutionPolicy Bypass -File "'+$helper+'" -RequestFile "'+$request+'" -SelfTest')
    if(!$process.WaitForExit(30000)){throw ('Fixture timed out: '+$scenario)}
    $expected=if($scenario -eq 'success'){'0.2.2'}else{'0.2.1'};$marker=Join-Path $root 'opened-version.txt'
    for($i=0;$i -lt 30 -and !(Test-Path -LiteralPath $marker);$i++){Start-Sleep -Milliseconds 100}
    if(!(Test-Path -LiteralPath $marker) -or [IO.File]::ReadAllText($marker) -ne $expected){$errorFile=Join-Path $job 'update-error.txt';$detail=if(Test-Path -LiteralPath $errorFile){[IO.File]::ReadAllText($errorFile)}else{''};throw ('Incorrect restarted version: '+$scenario+' '+$detail)}
    if([IO.File]::ReadAllText((Join-Path $root '.state\accounts\fixture\songs.db')) -ne 'Private synthetic database'){throw 'Private database changed.'}
    $backup=@(Get-ChildItem -LiteralPath (Join-Path $root '.state\update-backups') -Directory)
    if($backup.Count -ne 1 -or [IO.File]::ReadAllText((Join-Path $backup[0].FullName 'data\accounts\fixture\songs.db')) -ne 'Private synthetic database'){throw 'Private database backup missing.'}
    if($scenario -ne 'success' -and [IO.File]::ReadAllText((Join-Path $root 'web\studio.html')) -ne 'Original fixture'){throw 'Program rollback did not restore the original web files.'}
    Write-Output ($scenario+': correct app restarted, program/database backups retained, private data preserved: PASS')
}
Write-Output 'Disposable updater round trips passed. No real installer, Studio workspace, audio or network configuration was used.'
