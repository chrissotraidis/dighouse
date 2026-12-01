# Start the Debug build of Dighouse for Windows, to look at it by hand. Build it first: dotnet build windows/Dighouse.App
#   windows\scripts\start.ps1 -Fake                                  the stand-in engine, in a home folder of its own
#   windows\scripts\start.ps1 -Fake -AppArgs '-openPage','settings'  with settings for this one launch
#   windows\scripts\start.ps1 -AppArgs '-model','primary/gpt-6.1-terra'   the real engine and the person's real folders
# -Pause slows the stand-in engine (seconds between its messages). Then use press.ps1, keys.ps1, drag.ps1 and screenshot.ps1.
param([switch]$Fake, [string]$DighouseHome = "", [string[]]$AppArgs = @(), [string]$Pause = "0.05")
. $PSScriptRoot\env.ps1
Get-Process Dighouse -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500
$exe = Get-ChildItem "$repo\windows\Dighouse.App\bin\Debug" -Recurse -Filter Dighouse.exe -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $exe) { "Not built yet. Run: dotnet build windows/Dighouse.App"; exit 1 }
if ($AppArgs -notcontains '-windowSize') { $AppArgs += '-windowSize', '1440x900' }
$env:DIGHOUSE_TOOLS_DIR = $repo
if ($Fake) {
    if (-not $DighouseHome) { $DighouseHome = Join-Path $env:TEMP 'dighouse-home-fake' }
    if ($AppArgs -notcontains '-onboarded') { $AppArgs += '-onboarded', 'YES' }
    $env:DIGHOUSE_TOOLS = "$repo\.venv\Scripts\dighouse-tools.exe"
    $env:DIGHOUSE_FAKE_PAUSE = $Pause
    $env:DIGHOUSE_ENGINE = '"' + "$repo\.venv\Scripts\python.exe" + '" "' + "$repo\scripts\fake_engine.py" + '"'
} else {
    Remove-Item Env:DIGHOUSE_ENGINE, Env:DIGHOUSE_TOOLS -ErrorAction SilentlyContinue
}
if ($DighouseHome) { $env:DIGHOUSE_HOME = $DighouseHome } else { Remove-Item Env:DIGHOUSE_HOME -ErrorAction SilentlyContinue }
$p = Start-Process -FilePath $exe.FullName -ArgumentList $AppArgs -PassThru
Start-Sleep 5
$q = Get-Process -Id $p.Id -ErrorAction SilentlyContinue
if ($q) { "running: pid $($p.Id), title '$($q.MainWindowTitle)'" } else { "exited with $($p.ExitCode)" }
