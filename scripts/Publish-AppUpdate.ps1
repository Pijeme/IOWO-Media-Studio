# Publishes only a tested application-only update. Credentials stay in memory.
param([Parameter(Mandatory=$true)][string]$Package,[Parameter(Mandatory=$true)][string]$Setup,[Parameter(Mandatory=$true)][string]$NotesFile,[Parameter(Mandatory=$true)][string]$Commit)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if($Commit -notmatch '^[a-f0-9]{40}$'){throw 'Provide the pushed commit SHA.'}
$Package=(Resolve-Path -LiteralPath $Package).Path;$Setup=(Resolve-Path -LiteralPath $Setup).Path;$NotesFile=(Resolve-Path -LiteralPath $NotesFile).Path
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::OpenRead($Package)
try{
    $entries=@($archive.Entries);$manifestEntry=$entries | Where-Object {$_.FullName.Replace('\','/') -eq 'payload/release-manifest.json'}
    if(!$manifestEntry){throw 'Update manifest missing.'}
    $reader=New-Object IO.StreamReader($manifestEntry.Open());try{$manifest=$reader.ReadToEnd() | ConvertFrom-Json}finally{$reader.Dispose()}
    if($manifest.updateOnly -ne $true -or $manifest.version -notmatch '^\d+\.\d+\.\d+$'){throw 'Only versioned application-only updates can be published.'}
    $private=@($entries | Where-Object {$_.FullName.Replace('\','/') -match '(^|/)(\.state|offline-bible|Lyrics|tests)/|\.(db|pfx|key|mp4|mov|wmv)$'})
    if($private.Count){throw 'A private data file was found in the update. Publication stopped.'}
}finally{$archive.Dispose()}
$version=$manifest.version;$tag='v'+$version
$info=[Diagnostics.FileVersionInfo]::GetVersionInfo($Setup)
if(('{0}.{1}.{2}' -f $info.FileMajorPart,$info.FileMinorPart,$info.FileBuildPart) -ne $version){throw 'Setup version does not match the update package.'}
$sha=(Get-FileHash -LiteralPath $Setup -Algorithm SHA256).Hash.ToLowerInvariant();$size=(Get-Item -LiteralPath $Setup).Length
$repo='Pijeme/IOWO-Media-Studio';$api='https://api.github.com/repos/'+$repo
$credentialInfo=New-Object Diagnostics.ProcessStartInfo
$credentialInfo.FileName='git.exe';$credentialInfo.Arguments='credential fill';$credentialInfo.WorkingDirectory=$root;$credentialInfo.UseShellExecute=$false;$credentialInfo.CreateNoWindow=$true;$credentialInfo.RedirectStandardInput=$true;$credentialInfo.RedirectStandardOutput=$true;$credentialInfo.RedirectStandardError=$true;$credentialInfo.EnvironmentVariables['GIT_TERMINAL_PROMPT']='0';$credentialInfo.EnvironmentVariables['GCM_INTERACTIVE']='never'
$process=[Diagnostics.Process]::Start($credentialInfo);$process.StandardInput.Write("protocol=https`nhost=github.com`n`n");$process.StandardInput.Close();$credential=$process.StandardOutput.ReadToEnd();$credentialError=$process.StandardError.ReadToEnd();$process.WaitForExit()
if($process.ExitCode -ne 0){throw 'GitHub authentication is unavailable. Sign in through Git Credential Manager first.'}
$passwordLine=$credential -split "`n" | Where-Object {$_.StartsWith('password=')} | Select-Object -First 1
if(!$passwordLine){throw 'GitHub authentication returned no token.'}
$secret=$passwordLine.Substring(9).Trim();$headers=@{Authorization=('Bearer '+$secret);'User-Agent'='IOWO-Update-Publisher';'X-GitHub-Api-Version'='2022-11-28'}
try{
    $repository=Invoke-RestMethod -Uri $api -Headers $headers
    if($repository.private){throw 'The installed public updater requires a public repository.'}
    $release=$null
    try{$release=Invoke-RestMethod -Uri ($api+'/releases/tags/'+$tag) -Headers $headers}catch{if([int]$_.Exception.Response.StatusCode -ne 404){throw 'Could not check the existing release.'}}
    if($release -and !$release.draft){throw 'That version is already published. Increase the version for a new update.'}
    if(!$release){$body=@{tag_name=$tag;target_commitish=$Commit;name=('IOWO Media Studio '+$version);body=[IO.File]::ReadAllText($NotesFile);draft=$true;prerelease=$false} | ConvertTo-Json;$release=Invoke-RestMethod -Uri ($api+'/releases') -Headers $headers -Method Post -ContentType 'application/json' -Body $body}
    $upload=$release.upload_url -replace '\{.*$',''
    if(!$upload.StartsWith('https://uploads.github.com/repos/'+$repo+'/releases/')){throw 'Unexpected GitHub upload location.'}
    foreach($asset in @($release.assets)){if($asset.name -in @('IOWO-Media-Studio-Setup.exe','IOWO-Media-Studio-Setup.exe.sha256')){Invoke-RestMethod -Uri ($api+'/releases/assets/'+$asset.id) -Headers $headers -Method Delete | Out-Null}}
    $asset=Invoke-RestMethod -Uri ($upload+'?name=IOWO-Media-Studio-Setup.exe') -Headers $headers -Method Post -ContentType 'application/octet-stream' -InFile $Setup
    $checksum=$Setup+'.sha256';[IO.File]::WriteAllText($checksum,$sha+'  IOWO-Media-Studio-Setup.exe'+[Environment]::NewLine,[Text.Encoding]::ASCII)
    Invoke-RestMethod -Uri ($upload+'?name=IOWO-Media-Studio-Setup.exe.sha256') -Headers $headers -Method Post -ContentType 'text/plain' -InFile $checksum | Out-Null
    for($attempt=0;$attempt -lt 10;$attempt++){$verified=Invoke-RestMethod -Uri ($api+'/releases/assets/'+$asset.id) -Headers $headers;if($verified.digest -eq ('sha256:'+$sha)){break};Start-Sleep -Seconds 2}
    if($verified.digest -ne ('sha256:'+$sha) -or [long]$verified.size -ne $size){throw 'Uploaded installer checksum or size differs. Release remains a draft.'}
    $release=Invoke-RestMethod -Uri ($api+'/releases/'+$release.id) -Headers $headers -Method Patch -ContentType 'application/json' -Body (@{draft=$false;prerelease=$false;make_latest='true'} | ConvertTo-Json)
    [pscustomobject]@{version=$version;release=$release.html_url;asset=('https://github.com/'+$repo+'/releases/download/'+$tag+'/IOWO-Media-Studio-Setup.exe');sha256=$sha;bytes=$size;commit=$Commit} | ConvertTo-Json -Compress
}finally{$secret=$null;$credential=$null;$passwordLine=$null;$headers=$null}
