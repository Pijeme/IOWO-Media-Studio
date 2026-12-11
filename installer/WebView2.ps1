# Shared by the requirements check and file installer. Never scans recursively.
function Get-StudioWebView2Status {
    param([string[]]$RuntimeRoots)
    if(!$PSBoundParameters.ContainsKey('RuntimeRoots')){
        $RuntimeRoots=@(
            (Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft\EdgeWebView\Application'),
            (Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'Microsoft\EdgeWebView\Application'),
            (Join-Path $env:LOCALAPPDATA 'Microsoft\EdgeWebView\Application')
        )
    }
    $found=@(foreach($directory in $RuntimeRoots | Select-Object -Unique){
        if(!(Test-Path -LiteralPath $directory -PathType Container)){continue}
        foreach($candidate in Get-ChildItem -LiteralPath $directory -Directory -ErrorAction Stop){
            $version=$null
            if(![Version]::TryParse($candidate.Name,[ref]$version)){continue}
            $executable=Join-Path $candidate.FullName 'msedgewebview2.exe'
            if(Test-Path -LiteralPath $executable -PathType Leaf){[pscustomobject]@{version=$version;path=$executable}}
        }
    })
    $latest=$found | Sort-Object version -Descending | Select-Object -First 1
    if($latest){return [pscustomobject]@{state='installed';version=$latest.version.ToString();path=$latest.path}}
    return [pscustomobject]@{state='missing';version='';path=''}
}
function Get-StudioWebView2Display([string]$State,[string]$Version){
    switch($State){
        'installed' {return [pscustomobject]@{text='WebView2: Already installed';downloadVisible=$false;detail=('Microsoft Edge WebView2 '+$Version+' is already installed. No download is needed.')}}
        'missing' {return [pscustomobject]@{text='WebView2: Not installed';downloadVisible=$true;detail='WebView2 is required on this computer. Download and install the Microsoft Evergreen Runtime, then click Check again.'}}
        'checking' {return [pscustomobject]@{text='Checking WebView2...';downloadVisible=$false;detail='Checking required components...'}}
        default {return [pscustomobject]@{text='WebView2: Check failed';downloadVisible=$false;detail='Could not check WebView2. Open setup logs, then retry the check.'}}
    }
}
