# Can a new version be installed over the old one while the old one is open, as a person updating would? (docs/QA.md)
# Run windows\scripts\package.ps1 first. This packs that build twice under a test name, DighouseAppTest, so the
# installed Dighouse and its data are left alone: it installs the first, opens it on an empty home of its own, runs the
# second's installer while it is open and setting itself up, then uninstalls the test copy. About five minutes.
param([string]$Built = "")
$ErrorActionPreference = "Stop"
$repo = Resolve-Path "$PSScriptRoot\..\.."
if (-not $Built) { $Built = if (Test-Path D:\DighouseDev\release\publish) { "D:\DighouseDev\release\publish" } else { Join-Path $repo "dist\publish" } }
if (-not (Test-Path "$Built\Dighouse.exe")) { throw "No build in $Built. Run windows\scripts\package.ps1 first." }
$work = Join-Path ([IO.Path]::GetTempPath()) "dighouse-update-check-$(Get-Date -Format yyyyMMdd-HHmmss)"
$installed = "$env:LOCALAPPDATA\DighouseAppTest"
function Listed { $k = Get-ChildItem HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall | Where-Object PSChildName -eq 'DighouseAppTest'; if ($k) { (Get-ItemProperty $k.PSPath).DisplayVersion } else { "none" } }
foreach ($v in "0.0.1", "0.0.2") {
    vpk pack --packId DighouseAppTest --packVersion $v --packTitle "Dighouse update check" --packAuthors "Chris Sotraidis" --mainExe Dighouse.exe --packDir $Built --runtime win-x64 --outputDir "$work\$v" --yes | Out-Null
    if ($LASTEXITCODE) { throw "vpk pack $v failed" }
}
$p = Start-Process "$work\0.0.1\DighouseAppTest-win-Setup.exe" -ArgumentList "--silent" -PassThru -Wait
if ($p.ExitCode -or (Listed) -ne "0.0.1") { throw "The first version did not install (exit $($p.ExitCode))." }
# Open, as from its Start menu shortcut, on an empty home so it sets itself up: the engine and uv start while the update runs.
$saved = @{ HOME = $env:DIGHOUSE_HOME }
$env:DIGHOUSE_HOME = Join-Path $work "home"
$app = Start-Process "$installed\current\Dighouse.exe" -WorkingDirectory "$installed\current" -PassThru
Start-Sleep 25
$env:DIGHOUSE_HOME = $saved.HOME
$p = Start-Process "$work\0.0.2\DighouseAppTest-win-Setup.exe" -ArgumentList "--silent" -PassThru -Wait
Start-Sleep 3
$after = Listed
Get-Process -Id $app.Id -ErrorAction SilentlyContinue | Stop-Process -Force
Get-Process Dighouse -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$installed*" } | Stop-Process -Force
Start-Sleep 2
if (Test-Path "$installed\Update.exe") { Start-Process "$installed\Update.exe" -ArgumentList "--uninstall", "--silent" -Wait }
if ($p.ExitCode -or $after -ne "0.0.2") {
    Write-Host "FAILED: the new version did not install over the open one (exit $($p.ExitCode), listed $after). %LOCALAPPDATA%\velopack\velopack.log says why." -ForegroundColor Red
    exit 1
}
Write-Host "The new version installed over the open one, and the test copy is uninstalled again." -ForegroundColor Green
