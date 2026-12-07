param([string]$Destination)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(!$Destination){$Destination=Join-Path $root 'build\dependencies\VBCABLE_Driver_Pack46.zip'}
$expected='BC44E8974191A5A2427D6C979E2DAB08DBB09925F3F435DFA2F0BA3E45B6EB90'
if(!(Test-Path -LiteralPath $Destination)){
    New-Item -ItemType Directory -Path (Split-Path -Parent $Destination) -Force | Out-Null
    $staged=$Destination+'.download'
    [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -UseBasicParsing -Uri 'https://download.vb-audio.com/Download_CABLE/VBCABLE_Driver_Pack46.zip' -OutFile $staged
    if((Get-FileHash -LiteralPath $staged -Algorithm SHA256).Hash -ne $expected){throw 'VB-CABLE package changed. Review the new official package before bundling it.'}
    Move-Item -LiteralPath $staged -Destination $Destination
}
if((Get-FileHash -LiteralPath $Destination -Algorithm SHA256).Hash -ne $expected){throw 'VB-CABLE package integrity check failed.'}
Write-Output $Destination
