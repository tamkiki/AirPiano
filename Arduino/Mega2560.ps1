[CmdletBinding()]
param(
    [ValidateSet('Compile','Upload','Monitor','Status')][string]$Action='Compile',
    [string]$Port='COM3',
    [string]$ArduinoCli=''
)
$ErrorActionPreference='Stop'
$board='arduino:avr:mega:cpu=atmega2560'
$sketch=Join-Path $PSScriptRoot 'AirPiano7Notes'
$build=Join-Path $PSScriptRoot 'Build/Mega2560'
$output=Join-Path $PSScriptRoot 'Output/Mega2560'
$cliCandidates=@($ArduinoCli)
$registryRoots=@('HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall','HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall','HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall')
foreach($entry in (Get-ChildItem $registryRoots -ErrorAction SilentlyContinue | Get-ItemProperty -ErrorAction SilentlyContinue | Where-Object DisplayName -Like 'Arduino IDE*')){
    if($entry.UninstallString -match '^"([^"]+)"'){$cliCandidates+=Join-Path (Split-Path $Matches[1]) 'resources/app/lib/backend/resources/arduino-cli.exe'}
}
$localArduinoInstall=Join-Path ('D:'+ [char]92 + [char]19979 + [char]36733 + 'APP') 'ardino/Arduino IDE/resources/app/lib/backend/resources/arduino-cli.exe'
$cliCandidates+=@($localArduinoInstall,"$env:LOCALAPPDATA/Programs/Arduino IDE/resources/app/lib/backend/resources/arduino-cli.exe",'C:/Program Files/Arduino IDE/resources/app/lib/backend/resources/arduino-cli.exe')
$cli=$cliCandidates | Where-Object {$_ -and (Test-Path -LiteralPath $_)} | Select-Object -First 1
if(!$cli){$command=Get-Command arduino-cli -CommandType Application -ErrorAction SilentlyContinue;if($command){$cli=$command.Source}}
if(!$cli){throw 'Arduino CLI not found. Install Arduino IDE, or pass -ArduinoCli with its full path.'}
$config=Join-Path $env:USERPROFILE '.arduinoIDE/arduino-cli.yaml'
$configArgs=@()
if(Test-Path -LiteralPath $config){$configArgs=@('--config-file',$config)}
if($Action -eq 'Status'){
    & $cli board list @configArgs
    if($LASTEXITCODE -ne 0){throw 'Could not list Arduino boards.'}
    return
}
if($Action -eq 'Upload' -or $Action -eq 'Monitor'){
    if([System.IO.Ports.SerialPort]::GetPortNames() -notcontains $Port){throw "$Port is not available. Connect the Mega 2560 USB data cable and check Device Manager first."}
}
if($Action -eq 'Monitor'){
    & $cli monitor --port $Port --protocol serial --config baudrate=9600 @configArgs
    if($LASTEXITCODE -ne 0){throw 'Serial monitor failed. Disconnect Unity and close other serial monitors first.'}
    return
}
& $cli compile --fqbn $board --warnings all --build-path $build --output-dir $output @configArgs $sketch
if($LASTEXITCODE -ne 0){throw 'Mega 2560 compilation failed.'}
if($Action -eq 'Upload'){
    & $cli upload --fqbn $board --port $Port --input-dir $output @configArgs $sketch
    if($LASTEXITCODE -ne 0){throw 'Upload failed. Close Serial Monitor and disconnect Unity before retrying.'}
}
