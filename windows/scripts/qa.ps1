# Every Windows check in one command (docs/QA.md). About 25 minutes: windows open and the mouse moves, so leave the PC
# alone while it runs. Start it from the checkout: windows\scripts\qa.ps1
. $PSScriptRoot\env.ps1 2>$null
$failed = @()
function Step([string]$name, [scriptblock]$run) {
    Write-Host "== $name" -ForegroundColor Cyan
    & $run
    if ($LASTEXITCODE) { $script:failed += $name; Write-Host "FAILED: $name" -ForegroundColor Red }
}
Step "the tools' packages" { uv sync --locked }
Step "offline tests" { uv run pytest -q }
Step "the same words on both" { uv run python scripts/words_parity.py --check }
Step "the same lists on both" { uv run python scripts/port_swift_data.py --check }
Step "the same version on both" { uv run python scripts/release.py check }
Step "the Windows app's logic" { dotnet test windows/Dighouse.Tests }
Step "the Windows app builds" { dotnet build windows/Dighouse.App }
Step "the Windows app's interface, and every button by mouse" { dotnet test windows/Dighouse.UITests }
""
if ($failed) { Write-Host ("Failed: " + ($failed -join "; ")) -ForegroundColor Red; exit 1 }
Write-Host "Every Windows check passed. Left for a release: READY_LOOP's first run, words and links, and PARITY's rows (docs/QA.md)." -ForegroundColor Green
