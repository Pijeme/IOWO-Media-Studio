$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$sandbox=Join-Path $root ('build\splash-launch-test-'+[Guid]::NewGuid().ToString('N'))
$testBuild=Join-Path $sandbox 'build'
$testWeb=Join-Path $sandbox 'web'
New-Item -ItemType Directory -Force -Path $testBuild,$testWeb,(Join-Path $sandbox '.state') | Out-Null
foreach($name in @('IOWOLiveStudio.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll','NAudio.Core.dll','NAudio.Asio.dll','NAudio.Wasapi.dll','Microsoft.Win32.Registry.dll')){Copy-Item -LiteralPath (Join-Path $root ('build\'+$name)) -Destination $testBuild}
Get-ChildItem -LiteralPath (Join-Path $root 'web') -File | Copy-Item -Destination $testWeb
$process=Start-Process -FilePath (Join-Path $testBuild 'IOWOLiveStudio.exe') -ArgumentList '--splash-smoke' -WindowStyle Hidden -PassThru
if(!$process.WaitForExit(40000)){Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue;throw 'The production launch path did not finish within 40 seconds.'}
$errorFile=Join-Path $sandbox '.state\splash-smoke-error.txt'
if(Test-Path -LiteralPath $errorFile){throw ('Production launch failed: '+[IO.File]::ReadAllText($errorFile))}
$report=Join-Path $sandbox '.state\app-smoke.json'
if(!(Test-Path -LiteralPath $report)){throw 'The production launch did not report program frames.'}
$result=[IO.File]::ReadAllText($report) | ConvertFrom-Json
if(!$result.ok -or $result.frames -lt 60){throw 'The production launch did not publish enough frames.'}
Write-Output 'Production launch with splash, WebView and 60 program frames: PASS'
