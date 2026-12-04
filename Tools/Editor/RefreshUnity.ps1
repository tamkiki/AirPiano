$ErrorActionPreference = 'Stop'
$flowerProject = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$editorInfo = Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object { $_.CommandLine -match [Regex]::Escape($flowerProject) -and $_.CommandLine -notmatch '-batchmode' } | Select-Object -First 1
if (-not $editorInfo) { throw 'AirPiano is not open.' }
Add-Type -AssemblyName System.Windows.Forms
Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class FlowerEditorRefresh { [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int n); [DllImport("user32.dll")] public static extern void keybd_event(byte k,byte s,uint f,UIntPtr e); }'
$editor = Get-Process -Id $editorInfo.ProcessId
[FlowerEditorRefresh]::ShowWindow($editor.MainWindowHandle, 9) | Out-Null
[FlowerEditorRefresh]::keybd_event(18, 0, 0, [UIntPtr]::Zero)
[FlowerEditorRefresh]::keybd_event(18, 0, 2, [UIntPtr]::Zero)
[FlowerEditorRefresh]::SetForegroundWindow($editor.MainWindowHandle) | Out-Null
if ([FlowerEditorRefresh]::GetForegroundWindow() -ne $editor.MainWindowHandle) { throw 'The target editor did not receive focus.' }
[System.Windows.Forms.SendKeys]::SendWait('^r')

