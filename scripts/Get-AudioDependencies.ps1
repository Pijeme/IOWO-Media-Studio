$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
Add-Type -AssemblyName System.IO.Compression.FileSystem
$packages=@(
 @{id='NAudio.Core';version='2.4.0';hash='63EC0488354353F035764E2CAE470B04AFB790B0E5A9706ED1987B9AF3CFE02F'},
 @{id='NAudio.Asio';version='2.4.0';hash='CE3B7A80758DDCBA01AB439AE7433F6050CE59A81754D0856B3C8ECBA378A012'},
 @{id='NAudio.Wasapi';version='2.4.0';hash='AEC112D586ADF06C467F444AEC745BDE4932D7B44D77B393634FE5EA09E20B12'},
 @{id='Microsoft.Win32.Registry';version='4.7.0';hash='FA3582C11A94FC9FE32DD40A0C59BDDD67C80EB0CC5CC27DF3851EBDA40CA22F'}
)
New-Item -ItemType Directory -Force -Path (Join-Path $project '.tools'),(Join-Path $project 'vendor\naudio')|Out-Null
foreach($package in $packages){
 $lower=$package.id.ToLowerInvariant();$archive=Join-Path $project ('.tools\'+$lower+'.'+$package.version+'.zip');$target=Join-Path $project ('vendor\naudio\'+$package.id)
 if(!(Test-Path -LiteralPath $archive)){Invoke-WebRequest -UseBasicParsing -Uri ('https://api.nuget.org/v3-flatcontainer/'+$lower+'/'+$package.version+'/'+$lower+'.'+$package.version+'.nupkg') -OutFile $archive}
 if((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $package.hash){throw ('Audio dependency hash mismatch: '+$package.id)}
 if(!(Test-Path -LiteralPath $target)){[IO.Compression.ZipFile]::ExtractToDirectory($archive,$target)}
}
Write-Output 'Pinned project-local audio dependencies are ready. No drivers or audio streams were installed or started.'
