# Drag the pointer across the Dighouse window, or click in it, as a person with a mouse would. Places are in pixels
# from the window's top-left corner, as they are in a picture from screenshot.ps1.
#   .\drag.ps1 -From 900,400 -To 1100,400      # press at the first place, move to the second, let go
#   .\drag.ps1 -From 900,400                   # one click
#   .\drag.ps1 -From 900,400 -Wheel 3          # turn the wheel three notches away from you there
param([Parameter(Mandatory)][int[]]$From, [int[]]$To = @(), [int]$Wheel = 0, [int]$Steps = 10, [int]$Pause = 80)
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class DighousePointer {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out RECT rect);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int which);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, int data, UIntPtr extra);
}
"@
[DighousePointer]::SetProcessDpiAwarenessContext([IntPtr]-4) | Out-Null
$app = Get-Process Dighouse -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $app) { Write-Error "No Dighouse window is open."; exit 1 }
$rect = New-Object DighousePointer+RECT
[DighousePointer]::GetWindowRect($app.MainWindowHandle, [ref]$rect) | Out-Null
[DighousePointer]::SetForegroundWindow($app.MainWindowHandle) | Out-Null
Start-Sleep -Milliseconds 300
# The pointer is moved as a mouse moves it (to a place on the first screen), so the window hears of every step of a
# drag. Only placing the cursor would tell the window nothing until the button is let go.
$wide = [DighousePointer]::GetSystemMetrics(0); $high = [DighousePointer]::GetSystemMetrics(1)
function At([int[]]$p) {
    $x = [uint32](($rect.Left + $p[0]) * 65535 / ($wide - 1)); $y = [uint32](($rect.Top + $p[1]) * 65535 / ($high - 1))
    [DighousePointer]::mouse_event(0x8001, $x, $y, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds $Pause
}
At $From
if ($Wheel -ne 0) { [DighousePointer]::mouse_event(0x0800, 0, 0, 120 * $Wheel, [UIntPtr]::Zero); "turned the wheel $Wheel"; exit 0 }
[DighousePointer]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
if ($To.Count -eq 2) {
    foreach ($step in 1..$Steps) { At @([int]($From[0] + ($To[0] - $From[0]) * $step / $Steps), [int]($From[1] + ($To[1] - $From[1]) * $step / $Steps)) }
}
Start-Sleep -Milliseconds 80
[DighousePointer]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
if ($To.Count -eq 2) { "dragged from $($From -join ',') to $($To -join ',')" } else { "clicked at $($From -join ',')" }
