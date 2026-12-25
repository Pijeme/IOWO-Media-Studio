param([switch]$SkipNative,[switch]$Staged)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
Push-Location -LiteralPath $projectRoot
try {
    New-Item -ItemType Directory -Path 'build' -Force | Out-Null
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if(!(Test-Path -LiteralPath $compiler)){throw 'The Windows .NET Framework C# compiler is missing.'}
    $sdk=Join-Path $projectRoot 'vendor\webview2'
    if(!(Test-Path -LiteralPath "$sdk\lib\net462\Microsoft.Web.WebView2.Core.dll")){throw 'Run scripts\Get-Dependencies.ps1 first.'}
    $desktopOutput=if($Staged){'/out:build\IOWOLiveStudio.next.exe'}else{'/out:build\IOWOLiveStudio.exe'}
    $audioRoot=Join-Path $projectRoot 'vendor\naudio'
    if(!(Test-Path -LiteralPath (Join-Path $audioRoot 'NAudio.Core\lib\netstandard2.0\NAudio.Core.dll'))){& (Join-Path $PSScriptRoot 'Get-AudioDependencies.ps1')}
    $audioReferences=@('/r:C:\Windows\Microsoft.NET\Framework64\v4.0.30319\netstandard.dll')
    foreach($name in @('Core','Asio','Wasapi')){$file=Join-Path $audioRoot ('NAudio.'+$name+'\lib\netstandard2.0\NAudio.'+$name+'.dll');$target=Join-Path $projectRoot ('build\NAudio.'+$name+'.dll');if(!(Test-Path -LiteralPath $target) -or (Get-FileHash $file).Hash -ne (Get-FileHash $target).Hash){Copy-Item -LiteralPath $file -Destination $target -Force};$audioReferences+=('/r:'+$file)}
    $registry=Join-Path $audioRoot 'Microsoft.Win32.Registry\runtimes\win\lib\net461\Microsoft.Win32.Registry.dll';$target=Join-Path $projectRoot 'build\Microsoft.Win32.Registry.dll';if(!(Test-Path -LiteralPath $target) -or (Get-FileHash $registry).Hash -ne (Get-FileHash $target).Hash){Copy-Item -LiteralPath $registry -Destination $target -Force}
    $audioSources=@('src\desktop\AudioDevices.cs','src\desktop\AudioInput.cs','src\desktop\AudioOutput.cs','src\desktop\AudioDsp.cs','src\desktop\AudioStore.cs','src\desktop\AudioEngine.cs','src\desktop\AudioPhoneInput.cs','src\desktop\AudioListen.cs','src\desktop\StudioAudio.cs','src\desktop\VoiceWhisperHost.cs','src\desktop\VoiceMicCapture.cs','src\desktop\StudioVoice.cs')
    $refs=@('/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll','/r:System.Security.dll','/r:System.IO.Compression.FileSystem.dll',('/r:'+(Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.Core.dll')),('/r:'+(Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.WinForms.dll')))
    & $compiler /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /win32icon:web\studio.ico /win32manifest:src\desktop\app.manifest $desktopOutput @refs @audioReferences @audioSources src\desktop\StudioForm.cs src\desktop\StudioUpdates.cs src\desktop\AppUpdates.cs src\desktop\WifiShare.cs src\desktop\StudioFacebook.cs src\desktop\StudioBrowserRemote.cs src\desktop\FacebookLive.cs src\desktop\StudioSuite.cs src\desktop\StudioBible.cs src\desktop\StudioSermon.cs src\desktop\SermonLibrary.cs src\desktop\BibleLibrary.cs src\desktop\MediaCatalog.cs src\desktop\BackgroundDownloads.cs src\desktop\SplashForm.cs src\desktop\FrameMailbox.cs src\desktop\LocalServer.cs src\desktop\DeviceStore.cs src\desktop\SongLibrary.cs src\desktop\SuiteStorage.cs src\desktop\CloudCatalog.cs src\desktop\ChurchAccount.cs
    if($LASTEXITCODE -ne 0){throw 'Desktop compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\WifiShareTests.exe tests\WifiShareTests.cs src\desktop\WifiShare.cs
    if($LASTEXITCODE -ne 0){throw 'Wi-Fi sharing tests compilation failed.'}

    foreach($dependency in @("$sdk\lib\net462\Microsoft.Web.WebView2.Core.dll","$sdk\lib\net462\Microsoft.Web.WebView2.WinForms.dll","$sdk\runtimes\win-x64\native\WebView2Loader.dll")){$target=Join-Path 'build' (Split-Path -Leaf $dependency);if(!(Test-Path -LiteralPath $target) -or (Get-FileHash -LiteralPath $dependency).Hash -ne (Get-FileHash -LiteralPath $target).Hash){Copy-Item -LiteralPath $dependency -Destination $target -Force}}
    if(!$SkipNative){
        $clang=Join-Path $projectRoot '.tools\llvm-mingw-20241217-ucrt-x86_64\bin\clang++.exe'
        if(!(Test-Path -LiteralPath $clang)){throw 'Portable C++ compiler missing. Run Get-Dependencies.ps1.'}
        $flags=@('-std=c++17','-O2','-static','-DUNICODE','-D_UNICODE','-D_WIN32_WINNT=0x0A00','-Wno-dll-attribute-on-redeclaration')
        $libs=@('-lmfplat','-lmf','-lmfuuid','-lole32','-luuid','-lksuser','-Wl,--no-insert-timestamp')
        & $clang @flags -shared src/native/MediaSource.cpp -o build/IOWOMediaSource.dll @libs
        if($LASTEXITCODE -ne 0){throw 'Native media source compilation failed.'}
        & $clang @flags -municode src/native/CameraControl.cpp -o build/IOWOCamera.exe @libs
        if($LASTEXITCODE -ne 0){throw 'Camera controller compilation failed.'}
        & $clang @flags -municode src/native/BrowserAudio.cpp -o build/IOWOBrowserAudio.exe -lmmdevapi -lole32 -luuid
        if($LASTEXITCODE -ne 0){throw 'Facebook browser audio helper compilation failed.'}
        & $clang @flags -municode src/native/SlideCapture.cpp -o build/IOWOSlideCapture.exe -ld3d11 -ldxgi -lruntimeobject -lole32 -luuid
        if($LASTEXITCODE -ne 0){throw 'PowerPoint GPU capture compilation failed.'}
        & $clang @flags -municode -DIOWO_NATIVE_TEST src/native/MediaSource.cpp -o build/NativeTests.exe @libs
        if($LASTEXITCODE -ne 0){throw 'Native verification compilation failed.'}
    }
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\ProtocolTests.exe /r:System.Web.Extensions.dll tests\ProtocolTests.cs src\desktop\LocalServer.cs src\desktop\FrameMailbox.cs src\desktop\DeviceStore.cs
    if($LASTEXITCODE -ne 0){throw 'Protocol verification compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\PhoneConnectionChecks.exe @refs tests\PhoneConnectionChecks.cs src\desktop\LocalServer.cs src\desktop\DeviceStore.cs
    if($LASTEXITCODE -ne 0){throw 'Phone connection diagnostic tests compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\SongLibraryTests.exe /r:System.Web.Extensions.dll tests\SongLibraryTests.cs src\desktop\SongLibrary.cs src\desktop\SuiteStorage.cs src\desktop\CloudCatalog.cs
    if($LASTEXITCODE -ne 0){throw 'Song library verification compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\CloudCatalogTests.exe /r:System.Web.Extensions.dll tests\CloudCatalogTests.cs src\desktop\CloudCatalog.cs
    if($LASTEXITCODE -ne 0){throw 'Cloud catalog verification compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\CloudSyncTests.exe /r:System.Web.Extensions.dll tests\CloudSyncTests.cs src\desktop\SongLibrary.cs src\desktop\SuiteStorage.cs src\desktop\CloudCatalog.cs
    if($LASTEXITCODE -ne 0){throw 'Cloud sync verification compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\ChurchAccountTests.exe /r:System.Web.Extensions.dll /r:System.Security.dll tests\ChurchAccountTests.cs src\desktop\ChurchAccount.cs src\desktop\CloudCatalog.cs
    if($LASTEXITCODE -ne 0){throw 'Church account verification compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\SplashTests.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll tests\SplashTests.cs src\desktop\SplashForm.cs
    if($LASTEXITCODE -ne 0){throw 'Splash verification compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /main:SongStudioIntegration /out:build\SongStudioIntegration.exe @refs @audioReferences @audioSources tests\SongStudioIntegration.cs src\desktop\StudioForm.cs src\desktop\StudioUpdates.cs src\desktop\AppUpdates.cs src\desktop\WifiShare.cs src\desktop\StudioFacebook.cs src\desktop\StudioBrowserRemote.cs src\desktop\FacebookLive.cs src\desktop\StudioSuite.cs src\desktop\StudioBible.cs src\desktop\StudioSermon.cs src\desktop\SermonLibrary.cs src\desktop\BibleLibrary.cs src\desktop\MediaCatalog.cs src\desktop\BackgroundDownloads.cs src\desktop\SplashForm.cs src\desktop\FrameMailbox.cs src\desktop\LocalServer.cs src\desktop\DeviceStore.cs src\desktop\SongLibrary.cs src\desktop\SuiteStorage.cs src\desktop\ChurchAccount.cs src\desktop\CloudCatalog.cs
    if($LASTEXITCODE -ne 0){throw 'Song application integration compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /main:SplashStartupTests /out:build\SplashStartupTests.exe @refs @audioReferences @audioSources tests\SplashStartupTests.cs src\desktop\StudioForm.cs src\desktop\StudioUpdates.cs src\desktop\AppUpdates.cs src\desktop\WifiShare.cs src\desktop\StudioFacebook.cs src\desktop\StudioBrowserRemote.cs src\desktop\FacebookLive.cs src\desktop\StudioSuite.cs src\desktop\StudioBible.cs src\desktop\StudioSermon.cs src\desktop\SermonLibrary.cs src\desktop\BibleLibrary.cs src\desktop\MediaCatalog.cs src\desktop\BackgroundDownloads.cs src\desktop\SplashForm.cs src\desktop\FrameMailbox.cs src\desktop\LocalServer.cs src\desktop\DeviceStore.cs src\desktop\SongLibrary.cs src\desktop\SuiteStorage.cs src\desktop\ChurchAccount.cs src\desktop\CloudCatalog.cs
    if($LASTEXITCODE -ne 0){throw 'Splash startup verification compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\BrowserTests.exe @refs tests\BrowserTests.cs
    if($LASTEXITCODE -ne 0){throw 'Browser verification compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\NetworkTests.exe @refs tests\NetworkTests.cs src\desktop\LocalServer.cs src\desktop\DeviceStore.cs
    if($LASTEXITCODE -ne 0){throw 'Network verification compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\CameraBrowserTests.exe @refs tests\CameraBrowserTests.cs src\desktop\LocalServer.cs src\desktop\FrameMailbox.cs src\desktop\DeviceStore.cs
    if($LASTEXITCODE -ne 0){throw 'Registered camera verification compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\SuiteStorageTests.exe /r:System.Web.Extensions.dll tests\SuiteStorageTests.cs src\desktop\SongLibrary.cs src\desktop\SuiteStorage.cs src\desktop\CloudCatalog.cs
    if($LASTEXITCODE -ne 0){throw 'Suite storage tests failed to compile.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\RemoteTests.exe /r:System.Web.Extensions.dll tests\RemoteTests.cs src\desktop\LocalServer.cs src\desktop\DeviceStore.cs
    if($LASTEXITCODE -ne 0){throw 'Remote verification compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\RemoteBrowserTests.exe @refs tests\RemoteBrowserTests.cs src\desktop\LocalServer.cs src\desktop\DeviceStore.cs
    if($LASTEXITCODE -ne 0){throw 'Remote browser verification compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\MediaCatalogTests.exe /r:System.Web.Extensions.dll /r:System.Drawing.dll tests\MediaCatalogTests.cs src\desktop\MediaCatalog.cs src\desktop\BackgroundDownloads.cs
    if($LASTEXITCODE -ne 0){throw 'Media catalog tests failed to compile.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\MediaImportTests.exe /r:System.Web.Extensions.dll /r:System.Drawing.dll tests\MediaImportTests.cs src\desktop\MediaCatalog.cs
    if($LASTEXITCODE -ne 0){throw 'Media import tests failed to compile.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\RenderPerformanceTests.exe @refs tests\RenderPerformanceTests.cs
    if($LASTEXITCODE -ne 0){throw 'Rendering performance probe failed to compile.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /win32manifest:src\desktop\app.manifest /main:HdmiOutputTests /out:build\HdmiOutputTests.exe @refs @audioReferences @audioSources tests\HdmiOutputTests.cs src\desktop\StudioForm.cs src\desktop\StudioUpdates.cs src\desktop\AppUpdates.cs src\desktop\WifiShare.cs src\desktop\StudioFacebook.cs src\desktop\StudioBrowserRemote.cs src\desktop\FacebookLive.cs src\desktop\StudioSuite.cs src\desktop\StudioBible.cs src\desktop\StudioSermon.cs src\desktop\SermonLibrary.cs src\desktop\BibleLibrary.cs src\desktop\MediaCatalog.cs src\desktop\BackgroundDownloads.cs src\desktop\SplashForm.cs src\desktop\FrameMailbox.cs src\desktop\LocalServer.cs src\desktop\DeviceStore.cs src\desktop\SongLibrary.cs src\desktop\SuiteStorage.cs src\desktop\ChurchAccount.cs src\desktop\CloudCatalog.cs
    if($LASTEXITCODE -ne 0){throw 'HDMI output verification failed to compile.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\BibleImport.exe /r:System.Web.Extensions.dll scripts\BibleImportTool.cs src\desktop\BibleLibrary.cs src\desktop\SongLibrary.cs src\desktop\SuiteStorage.cs src\desktop\CloudCatalog.cs
    if($LASTEXITCODE -ne 0){throw 'Bible importer compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\BibleLibraryTests.exe /r:System.Web.Extensions.dll tests\BibleLibraryTests.cs src\desktop\BibleLibrary.cs src\desktop\SongLibrary.cs src\desktop\SuiteStorage.cs src\desktop\CloudCatalog.cs
    if($LASTEXITCODE -ne 0){throw 'Bible library tests failed to compile.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\SermonLibraryTests.exe /r:System.Web.Extensions.dll tests\SermonLibraryTests.cs src\desktop\SermonLibrary.cs src\desktop\SongLibrary.cs src\desktop\SuiteStorage.cs src\desktop\CloudCatalog.cs
    if($LASTEXITCODE -ne 0){throw 'Sermon persistence tests failed to compile.'}
    & $compiler /nologo /target:exe /platform:x64 /optimize+ /out:build\AudioProbe.exe /r:System.Web.Extensions.dll @audioReferences scripts\AudioProbe.cs src\desktop\AudioDevices.cs
    if($LASTEXITCODE -ne 0){throw 'Audio diagnostic compilation failed.'}
    & $compiler /nologo /target:exe /platform:x64 /optimize+ /out:build\AudioDspTests.exe tests\AudioDspTests.cs src\desktop\AudioDsp.cs
    if($LASTEXITCODE -ne 0){throw 'Audio DSP verification compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\AudioEngineTests.exe /r:System.Web.Extensions.dll @audioReferences tests\AudioEngineTests.cs src\desktop\AudioListen.cs src\desktop\AudioEngine.cs src\desktop\AudioPhoneInput.cs src\desktop\AudioDsp.cs src\desktop\AudioDevices.cs src\desktop\AudioInput.cs src\desktop\AudioOutput.cs src\desktop\AudioStore.cs
    if($LASTEXITCODE -ne 0){throw 'Audio engine verification compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\AudioCableSmoke.exe /r:System.Web.Extensions.dll @audioReferences scripts\AudioCableSmoke.cs src\desktop\AudioListen.cs src\desktop\AudioEngine.cs src\desktop\AudioPhoneInput.cs src\desktop\AudioDsp.cs src\desktop\AudioDevices.cs src\desktop\AudioInput.cs src\desktop\AudioOutput.cs src\desktop\AudioStore.cs
    if($LASTEXITCODE -ne 0){throw 'Virtual cable diagnostic compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\AudioSetup.exe /r:System.Web.Extensions.dll @audioReferences scripts\AudioSetup.cs src\desktop\AudioListen.cs src\desktop\AudioEngine.cs src\desktop\AudioPhoneInput.cs src\desktop\AudioDsp.cs src\desktop\AudioDevices.cs src\desktop\AudioInput.cs src\desktop\AudioOutput.cs src\desktop\AudioStore.cs
    if($LASTEXITCODE -ne 0){throw 'Audio cache setup tool compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /main:AudioRemoteIntegration /out:build\AudioRemoteIntegration.exe @refs @audioReferences @audioSources tests\AudioRemoteIntegration.cs src\desktop\StudioForm.cs src\desktop\StudioUpdates.cs src\desktop\AppUpdates.cs src\desktop\WifiShare.cs src\desktop\StudioFacebook.cs src\desktop\StudioBrowserRemote.cs src\desktop\FacebookLive.cs src\desktop\StudioSuite.cs src\desktop\StudioBible.cs src\desktop\StudioSermon.cs src\desktop\SermonLibrary.cs src\desktop\BibleLibrary.cs src\desktop\MediaCatalog.cs src\desktop\BackgroundDownloads.cs src\desktop\SplashForm.cs src\desktop\FrameMailbox.cs src\desktop\LocalServer.cs src\desktop\DeviceStore.cs src\desktop\SongLibrary.cs src\desktop\SuiteStorage.cs src\desktop\ChurchAccount.cs src\desktop\CloudCatalog.cs
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /main:BrowserRemoteIntegration /out:build\BrowserRemoteIntegration.exe @refs @audioReferences @audioSources tests\BrowserRemoteIntegration.cs src\desktop\StudioForm.cs src\desktop\StudioUpdates.cs src\desktop\AppUpdates.cs src\desktop\WifiShare.cs src\desktop\StudioFacebook.cs src\desktop\StudioBrowserRemote.cs src\desktop\FacebookLive.cs src\desktop\StudioSuite.cs src\desktop\StudioBible.cs src\desktop\StudioSermon.cs src\desktop\SermonLibrary.cs src\desktop\BibleLibrary.cs src\desktop\MediaCatalog.cs src\desktop\BackgroundDownloads.cs src\desktop\SplashForm.cs src\desktop\FrameMailbox.cs src\desktop\LocalServer.cs src\desktop\DeviceStore.cs src\desktop\SongLibrary.cs src\desktop\SuiteStorage.cs src\desktop\ChurchAccount.cs src\desktop\CloudCatalog.cs
    if($LASTEXITCODE -ne 0){throw 'Browser remote integration compilation failed.'}
    if($LASTEXITCODE -ne 0){throw 'Audio remote integration test compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\AudioMonitorSmoke.exe /r:System.Web.Extensions.dll @audioReferences scripts\AudioMonitorSmoke.cs src\desktop\AudioListen.cs src\desktop\AudioEngine.cs src\desktop\AudioPhoneInput.cs src\desktop\AudioDsp.cs src\desktop\AudioDevices.cs src\desktop\AudioInput.cs src\desktop\AudioOutput.cs src\desktop\AudioStore.cs
    if($LASTEXITCODE -ne 0){throw 'Input monitoring diagnostic compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\FacebookLiveTests.exe /r:System.Web.Extensions.dll /r:System.Security.dll tests\FacebookLiveTests.cs src\desktop\FacebookLive.cs
    if($LASTEXITCODE -ne 0){throw 'Facebook statistics test compilation failed.'}
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:build\AppUpdateTests.exe /r:System.Web.Extensions.dll tests\AppUpdateTests.cs src\desktop\AppUpdates.cs
    if($LASTEXITCODE -ne 0){throw 'App update tests failed to compile.'}
    if($Staged){
        # Keep the closed project copy aligned with the compiled version while
        # preserving a running copy and retaining the separate release artifact.
        $projectExe=Join-Path $projectRoot 'build\IOWOLiveStudio.exe'
        $running=@(Get-Process IOWOLiveStudio -ErrorAction SilentlyContinue | Where-Object {!$_.Path -or [String]::Equals($_.Path,$projectExe,[StringComparison]::OrdinalIgnoreCase)})
        if(!$running.Count){
            try{
                if(Test-Path -LiteralPath $projectExe){Copy-Item -LiteralPath $projectExe -Destination ($projectExe+'.previous') -Force}
                Copy-Item -LiteralPath (Join-Path $projectRoot 'build\IOWOLiveStudio.next.exe') -Destination $projectExe -Force
                Write-Output ('Project copy synchronized to '+[Diagnostics.FileVersionInfo]::GetVersionInfo($projectExe).FileVersion.Trim()+'.')
            }catch [IO.IOException]{Write-Warning 'The project copy became busy. The staged build is ready; the running application was preserved.'}
        }else{Write-Output 'The project copy is running. Its executable was preserved; the new version is staged.'}
    }
    Write-Output ('Build complete: '+$(if($Staged){'build\IOWOLiveStudio.next.exe'}else{'build\IOWOLiveStudio.exe'}))
}finally{Pop-Location}
