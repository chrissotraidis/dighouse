# Send keys to the Dighouse window, as a person at the keyboard would: .\keys.ps1 "^k" is Ctrl+K, "{ESC}" is Escape.
# The names are those of System.Windows.Forms.SendKeys.
param([Parameter(Mandatory)][string]$Keys)
Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class DighouseFront {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr window, int how);
}
"@
$app = Get-Process Dighouse -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $app) { Write-Error "No Dighouse window is open."; exit 1 }
[DighouseFront]::ShowWindow($app.MainWindowHandle, 5) | Out-Null
[DighouseFront]::SetForegroundWindow($app.MainWindowHandle) | Out-Null
Start-Sleep -Milliseconds 300
[System.Windows.Forms.SendKeys]::SendWait($Keys)
"sent $Keys"
