param([switch]$PrepareOnly,[string]$MSBuildPath,[string]$KitVersion='10.0.26100.0')
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
$upstream=Join-Path $projectRoot '.tools\sysvad-upstream'
$revision='bc620750290b6bd463a8168ade5e54255ab9cac7'
Push-Location -LiteralPath $projectRoot
try {
    if(!(Test-Path -LiteralPath (Join-Path $upstream '.git'))){
        & git clone --filter=blob:none --no-checkout https://github.com/microsoft/Windows-driver-samples.git $upstream
        if($LASTEXITCODE -ne 0){throw 'Could not fetch Microsoft sample source.'}
        & git -C $upstream sparse-checkout set audio/sysvad
        if($LASTEXITCODE -ne 0){throw 'Sparse checkout failed.'}
        & git -C $upstream checkout --detach $revision
        if($LASTEXITCODE -ne 0){throw 'Pinned sample checkout failed.'}
    }
    $python=Join-Path $projectRoot '.tools\llvm-mingw-20241217-ucrt-x86_64\python\bin\python.exe'
    if(!(Test-Path -LiteralPath $python)){$python=(Get-Command python -ErrorAction Stop).Source}
    & $python (Join-Path $PSScriptRoot 'Prepare-VirtualAudio.py')
    if($LASTEXITCODE -ne 0){throw 'Driver source preparation failed.'}
    if($PrepareOnly){return}
    if(!$MSBuildPath){$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe';if(Test-Path -LiteralPath $vswhere){$MSBuildPath=(& $vswhere -latest -products '*' -version '[17.0,18.0)' -requires Microsoft.Component.MSBuild Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -find 'MSBuild\Current\Bin\amd64\MSBuild.exe' | Select-Object -First 1)}}
    if(!$MSBuildPath -or !(Test-Path -LiteralPath $MSBuildPath)){throw 'Driver source is ready. Kernel compilation requires Visual Studio C++ Build Tools and a matching Windows SDK/WDK. None were installed automatically. No .sys has been built.'}
    $source=Join-Path $projectRoot 'build\virtual-audio\source'
    $buildFlags=@('/nologo','/v:minimal','/m','/t:Build','/p:Configuration=Release','/p:Platform=x64','/p:SignMode=Off','/p:KMDF_VERSION_MAJOR=1','/p:KMDF_VERSION_MINOR=15',('/p:WindowsTargetPlatformVersion='+$KitVersion))
    & $MSBuildPath (Join-Path $source 'EndpointsCommon\EndpointsCommon.vcxproj') @buildFlags
    if($LASTEXITCODE -ne 0){throw 'WDK endpoint library compilation failed.'}
    & $MSBuildPath (Join-Path $source 'TabletAudioSample\TabletAudioSample.vcxproj') @buildFlags
    if($LASTEXITCODE -ne 0){throw 'WDK driver compilation failed.'}
    $kitRoot=Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10'
    $validator=Join-Path $kitRoot ('Tools\'+$KitVersion+'\x64\InfVerif.exe')
    $catalogTool=Join-Path $kitRoot ('bin\'+$KitVersion+'\x86\Inf2Cat.exe')
    $package=Join-Path $projectRoot 'build\virtual-audio\package'
    New-Item -ItemType Directory -Path $package -Force | Out-Null
    foreach($name in @('IOWOVirtualAudio.inf','IOWOVirtualAudio.sys')){Copy-Item -LiteralPath (Join-Path $source ('TabletAudioSample\x64\Release\'+$name)) -Destination $package -Force}
    & $validator /w (Join-Path $package 'IOWOVirtualAudio.inf')
    if($LASTEXITCODE -ne 0){throw 'Windows driver INF validation failed.'}
    & $validator /h (Join-Path $package 'IOWOVirtualAudio.inf')
    if($LASTEXITCODE -ne 0){throw 'WHQL INF validation failed.'}
    & $catalogTool ('/driver:'+$package) /os:10_NI_X64 /uselocaltime
    if($LASTEXITCODE -ne 0){throw 'Catalog creation or driver-package signability validation failed.'}
    foreach($name in @('LICENSE.Microsoft','LICENSE.IOWO')){Copy-Item -LiteralPath (Join-Path $source $name) -Destination $package -Force}
    $manifest=[ordered]@{version='0.1.0.0';status='unsigned-development-package';kit=$KitVersion;architecture='x64';endpointFormat='48000 Hz stereo PCM16';infValidation='Windows + WHQL passed';catalogCreated=$true;driverInstalled=$false;kernelRuntimeTested=$false;files=@(Get-ChildItem -LiteralPath $package -File | Where-Object {$_.Name -match '\.(sys|inf|cat)$'} | ForEach-Object {[ordered]@{name=$_.Name;sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash;bytes=$_.Length}})}
    $manifest | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $package 'build-report.json') -Encoding UTF8
    Write-Output ('Validated unsigned package: '+$package)
    Write-Output 'Microsoft signing and runtime device validation remain required. No driver has been installed or loaded.'
}finally{Pop-Location}
