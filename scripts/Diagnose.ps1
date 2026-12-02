$projectRoot=Split-Path -Parent $PSScriptRoot
Write-Output ('Windows version: '+[Environment]::OSVersion.Version)
foreach($name in @('IOWOLiveStudio.exe','IOWOMediaSource.dll','IOWOCamera.exe')){[PSCustomObject]@{BuildFile=$name;Exists=(Test-Path -LiteralPath "$projectRoot\build\$name")}}
foreach($adapter in [Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces()){
    if($adapter.OperationalStatus -ne 'Up'){continue}
    foreach($ip in $adapter.GetIPProperties().UnicastAddresses){if($ip.Address.AddressFamily -eq 'InterNetwork'){[PSCustomObject]@{Adapter=$adapter.Name;Type=$adapter.NetworkInterfaceType;Address=$ip.Address.ToString();Mask=$ip.IPv4Mask.ToString()}}}
}
$configPath=Join-Path $projectRoot '.state\network.json'
if(Test-Path -LiteralPath $configPath){
    $config=Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
    [PSCustomObject]@{ConfiguredAddress=$config.Address;HttpsPort=$config.Port;CertificatePort=$config.CertificatePort;Expires=$config.Expires}
    foreach($port in @($config.Port,$config.CertificatePort)){
        $socket=New-Object Net.Sockets.TcpClient
        try{$pending=$socket.BeginConnect($config.Address,$port,$null,$null);$open=$pending.AsyncWaitHandle.WaitOne(1500);if($open){$socket.EndConnect($pending)};Write-Output ("Port ${port}: "+$(if($open){'listening'}else{'not listening'}))}catch{Write-Output ("Port ${port}: "+$_.Exception.Message)}finally{$socket.Close()}
    }
    Write-Output ('CA certificate SHA-256: '+(Get-FileHash -LiteralPath "$projectRoot\.state\root.cer" -Algorithm SHA256).Hash)
}else{Write-Output 'Network setup has not completed.'}
$helper=Join-Path $env:ProgramFiles 'IOWO Live Studio\IOWOCamera.exe'
if(Test-Path -LiteralPath $helper){& $helper probe}else{Write-Output 'Native camera component is not installed yet.'}
Write-Output 'Check router client isolation and the Private Ethernet network profile if a phone cannot connect.'
