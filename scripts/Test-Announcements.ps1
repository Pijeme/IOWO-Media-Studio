param([string]$FfmpegPath,[switch]$VideoBackground,[switch]$DownloadIndicators)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
Push-Location -LiteralPath $projectRoot
try {
    New-Item -ItemType Directory -Path build -Force | Out-Null
    if(!$FfmpegPath){$FfmpegPath=Join-Path $projectRoot '.tools\ffmpeg\bin\ffmpeg.exe'}
    if(!(Test-Path -LiteralPath $FfmpegPath)){throw 'Specify -FfmpegPath pointing to the local FFmpeg executable to create the silent video fixture.'}
    if($VideoBackground){& $FfmpegPath -hide_banner -loglevel error -y -f lavfi -i 'color=c=teal:s=320x240:r=15:d=30' -an -c:v libx264 -pix_fmt yuv420p build/video-framing-test.mp4}
    else{& $FfmpegPath -hide_banner -loglevel error -y -f lavfi -i 'color=c=teal:s=320x180:r=15:d=3' -an -c:v libx264 -pix_fmt yuv420p build/announcement-test.mp4}
    if($LASTEXITCODE -ne 0){throw 'Silent video fixture generation failed.'}
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /out:build\AnnouncementBrowserTests.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:vendor\webview2\lib\net462\Microsoft.Web.WebView2.Core.dll /r:vendor\webview2\lib\net462\Microsoft.Web.WebView2.WinForms.dll tests\AnnouncementBrowserTests.cs
    if($LASTEXITCODE -ne 0){throw 'Announcement browser test compilation failed.'}
    foreach($file in @('Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll')){if(!(Test-Path -LiteralPath (Join-Path build $file))){Copy-Item -LiteralPath (Join-Path 'vendor\webview2\lib\net462' $file) -Destination build}}
    if(!(Test-Path -LiteralPath 'build\WebView2Loader.dll')){Copy-Item -LiteralPath 'vendor\webview2\runtimes\win-x64\native\WebView2Loader.dll' -Destination build}
    if($DownloadIndicators){& '.\build\AnnouncementBrowserTests.exe' --download-tests}elseif($VideoBackground){& '.\build\AnnouncementBrowserTests.exe' --video-tests}else{& '.\build\AnnouncementBrowserTests.exe'}
    if($LASTEXITCODE -ne 0){throw 'Announcement browser checks failed.'}
}finally{Pop-Location}
