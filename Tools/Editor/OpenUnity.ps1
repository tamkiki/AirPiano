$ErrorActionPreference='Stop'
$project=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$editor=Join-Path ('D:'+ [char]92 + [char]19979 + [char]36733 + 'APP') 'unity/2022.3.39f1/Editor/Unity.exe'
if(!(Test-Path -LiteralPath $editor)){$editor='C:\Program Files\Unity\Hub\Editor\2022.3.39f1\Editor\Unity.exe'}
if(!(Test-Path -LiteralPath $editor)){throw 'Install Unity 2022.3.39f1 or open this folder using Unity Hub.'}
$active=Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object {$_.CommandLine -match [regex]::Escape($project) -and $_.CommandLine -notmatch '-batchmode'} | Select-Object -First 1
if($active){$process=Get-Process -Id $active.ProcessId}else{$process=Start-Process $editor -ArgumentList @('-projectPath',('"'+$project+'"'),'-scene','Assets/Scenes/HandDrawnGarden.unity') -WindowStyle Hidden -PassThru;Start-Sleep -Seconds 8}
Add-Type 'using System;using System.Runtime.InteropServices;public class PreWindow{[DllImport("user32.dll")]public static extern bool ShowWindow(IntPtr h,int n);[DllImport("user32.dll")]public static extern bool SetForegroundWindow(IntPtr h);}'
$process.Refresh()
if($process.MainWindowHandle -ne 0){[PreWindow]::ShowWindow($process.MainWindowHandle,9)|Out-Null;[PreWindow]::SetForegroundWindow($process.MainWindowHandle)|Out-Null}
