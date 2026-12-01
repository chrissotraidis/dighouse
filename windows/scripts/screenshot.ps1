<#
Save a picture of the running Dighouse window, for docs/windows/pictures.

    windows\scripts\screenshot.ps1 -Out docs\windows\pictures\home-earth-1440.png

The window is asked to draw itself into the picture, so nothing in front of it shows, and a window larger than the
screen (-windowSize 1440x900 on a small display) is still caught whole. The picture is in the screen's own pixels.
#>
param(
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$Title = "Dighouse"
)

Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class DighouseShot {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out RECT rect);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out RECT value, int size);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
}
"@
[void][DighouseShot]::SetProcessDpiAwarenessContext([IntPtr](-4))   # this script counts in the screen's own pixels

$process = Get-Process Dighouse -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -eq $Title } | Select-Object -First 1
if (-not $process) { Write-Error "No Dighouse window is open."; exit 1 }
$window = $process.MainWindowHandle
$rect = New-Object DighouseShot+RECT
[void][DighouseShot]::GetWindowRect($window, [ref]$rect)
$width = $rect.Right - $rect.Left
$height = $rect.Bottom - $rect.Top
$bitmap = New-Object System.Drawing.Bitmap $width, $height
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$dc = $graphics.GetHdc()
[void][DighouseShot]::PrintWindow($window, $dc, 2)   # 2: the whole window as the system composes it
$graphics.ReleaseHdc($dc)
$graphics.Dispose()

# The window's rectangle includes an unseen border for resizing. The picture is cut to the part a person sees.
$seen = New-Object DighouseShot+RECT
if ([DighouseShot]::DwmGetWindowAttribute($window, 9, [ref]$seen, 16) -eq 0) {
    $crop = New-Object System.Drawing.Rectangle ($seen.Left - $rect.Left), ($seen.Top - $rect.Top), ($seen.Right - $seen.Left), ($seen.Bottom - $seen.Top)
    if ($crop.Width -gt 0 -and $crop.Height -gt 0 -and $crop.Right -le $width -and $crop.Bottom -le $height) {
        $cut = $bitmap.Clone($crop, $bitmap.PixelFormat)
        $bitmap.Dispose()
        $bitmap = $cut
    }
}
$folder = Split-Path -Parent $Out
if ($folder -and -not (Test-Path $folder)) { New-Item -ItemType Directory -Force $folder | Out-Null }
$bitmap.Save((Join-Path (Get-Location) $Out | ForEach-Object { if ([IO.Path]::IsPathRooted($Out)) { $Out } else { $_ } }), [System.Drawing.Imaging.ImageFormat]::Png)
"$Out  $($bitmap.Width) x $($bitmap.Height)"
$bitmap.Dispose()
