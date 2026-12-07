$ErrorActionPreference='Stop'
. "$PSScriptRoot\..\scripts\Setup-VBCable.ps1" -FunctionsOnly
function Check($condition,$message){if(!$condition){throw $message};Write-Output ($message+': PASS')}
$standard=@([pscustomobject]@{direction='Render';name='CABLE Input (VB-Audio Virtual Cable)';state=1},[pscustomobject]@{direction='Capture';name='CABLE Output (VB-Audio Virtual Cable)';state=1})
$s=Get-VBCableStatus -Devices $standard
Check ($s.installed -and $s.active) 'Recognize the existing standard cable without reinstalling it'
$wide=@([pscustomobject]@{direction='Render';name='CABLE In 16ch (VB-Audio Virtual Cable)';state=1},$standard[1])
Check ((Get-VBCableStatus -Devices $wide).installed) 'Recognize the 16-channel standard render endpoint'
$other=@([pscustomobject]@{direction='Render';name='CABLE-A Input (VB-Audio Cable A)';state=1},[pscustomobject]@{direction='Capture';name='CABLE-A Output (VB-Audio Cable A)';state=1})
Check (!(Get-VBCableStatus -Devices $other).installed) 'Additional A/B cables are not substituted for the standard package'
$disabled=@([pscustomobject]@{direction='Render';name='CABLE Input (VB-Audio Virtual Cable)';state=2},$standard[1])
$s=Get-VBCableStatus -Devices $disabled
Check ($s.installed -and !$s.active) 'Preserve an installed disabled endpoint instead of reinstalling its driver'
Check (!(Get-VBCableStatus -Devices @($standard[0])).installed) 'An incomplete endpoint pair is not reported ready'
$package=& "$PSScriptRoot\..\scripts\Get-VBCable.ps1"
Check ((Get-FileHash -LiteralPath $package).Hash -eq 'BC44E8974191A5A2427D6C979E2DAB08DBB09925F3F435DFA2F0BA3E45B6EB90') 'Bundled original package matches the reviewed official archive'
$installer=Get-VBCableInstaller
$signature=Get-AuthenticodeSignature -LiteralPath $installer
Check ($signature.Status -eq 'Valid' -and $signature.SignerCertificate.Subject -match 'BUREL VINCENT') 'Original vendor installer retains its valid publisher signature'
Check (Test-Path -LiteralPath (Join-Path (Split-Path -Parent $installer) 'readme.txt')) 'The complete original package retains its vendor licence and readme'
Write-Output 'Setup tests passed. No installer was launched and no audio devices were changed.'
