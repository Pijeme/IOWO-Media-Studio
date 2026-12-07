param([switch]$PrepareOnly,[string]$MSBuildPath)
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
    if(!$MSBuildPath){$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe';if(Test-Path -LiteralPath $vswhere){$MSBuildPath=(& $vswhere -latest -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1)}}
    if(!$MSBuildPath -or !(Test-Path -LiteralPath $MSBuildPath)){throw 'Driver source is ready. Kernel compilation requires Visual Studio C++ Build Tools and a matching Windows SDK/WDK. None were installed automatically. No .sys has been built.'}
    $source=Join-Path $projectRoot 'build\virtual-audio\source'
    & $MSBuildPath (Join-Path $source 'EndpointsCommon\EndpointsCommon.vcxproj') /t:Build /p:Configuration=Release /p:Platform=x64 /p:SignMode=Off /p:KMDF_VERSION_MAJOR=1 /p:KMDF_VERSION_MINOR=15
    if($LASTEXITCODE -ne 0){throw 'WDK endpoint library compilation failed.'}
    & $MSBuildPath (Join-Path $source 'TabletAudioSample\TabletAudioSample.vcxproj') /t:Build /p:Configuration=Release /p:Platform=x64 /p:SignMode=Off /p:KMDF_VERSION_MAJOR=1 /p:KMDF_VERSION_MINOR=15
    if($LASTEXITCODE -ne 0){throw 'WDK driver compilation failed.'}
    Write-Output 'Unsigned development build only. Kernel/VM verification, INF validation, signing and explicit installation approval are still required.'
}finally{Pop-Location}
