$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
New-Item -ItemType Directory -Path "$projectRoot\.tools","$projectRoot\vendor" -Force | Out-Null
$clang=Join-Path $projectRoot '.tools\llvm-mingw-20241217-ucrt-x86_64\bin\clang++.exe'
if(!(Test-Path -LiteralPath $clang)){
    Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/mstorsjo/llvm-mingw/releases/download/20241217/llvm-mingw-20241217-ucrt-x86_64.zip' -OutFile "$projectRoot\.tools\llvm-mingw.zip"
    Expand-Archive -LiteralPath "$projectRoot\.tools\llvm-mingw.zip" -DestinationPath "$projectRoot\.tools" -Force
}
$sdk=Join-Path $projectRoot 'vendor\webview2'
if(!(Test-Path -LiteralPath "$sdk\lib\net462\Microsoft.Web.WebView2.Core.dll")){
    Invoke-WebRequest -UseBasicParsing -Uri 'https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.4370.26/microsoft.web.webview2.1.0.4370.26.nupkg' -OutFile "$projectRoot\.tools\webview2.zip"
    Expand-Archive -LiteralPath "$projectRoot\.tools\webview2.zip" -DestinationPath $sdk -Force
}
if(!(Test-Path -LiteralPath "$projectRoot\web\qrcode.js")){
    Invoke-WebRequest -UseBasicParsing -Uri 'https://raw.githubusercontent.com/kazuhikoarase/qrcode-generator/master/js/dist/qrcode.js' -OutFile "$projectRoot\web\qrcode.js"
}
& (Join-Path $PSScriptRoot 'Get-AudioDependencies.ps1')
Write-Output 'Project-local dependencies are ready. No Visual Studio or Qt installation was needed.'
