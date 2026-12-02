# Build the Windows installer with Velopack, and SHA256SUMS beside it. Never publish what it makes (WINDOWS_LOOP.md, W6).
#   windows\scripts\package.ps1                      into D:\DighouseDev\release on Chris's PC
#   windows\scripts\package.ps1 -Out dist            anywhere else, as the CI job does
# The pack's id is DighouseApp, so the app installs to %LOCALAPPDATA%\DighouseApp and uninstalling it never touches
# %LOCALAPPDATA%\Dighouse, where the engine, the tools, settings and keys are kept.
param([string]$Out = "")
$ErrorActionPreference = "Stop"
$repo = Resolve-Path "$PSScriptRoot\..\.."
if (-not $Out) { $Out = if (Test-Path D:\DighouseDev) { "D:\DighouseDev\release" } else { Join-Path $repo "dist" } }
$version = ([xml](Get-Content "$repo\windows\Dighouse.App\Dighouse.App.csproj")).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$publish = Join-Path $Out "publish"
if (Test-Path $publish) { Move-Item $publish (Join-Path $Out "publish-before-$(Get-Date -Format yyyyMMdd-HHmmss)") }
New-Item -ItemType Directory -Force $Out | Out-Null

dotnet publish "$repo\windows\Dighouse.App" -c Release -r win-x64 --self-contained -p:Platform=x64 -o $publish
if ($LASTEXITCODE) { throw "dotnet publish failed" }
# A copy of the archaeology tools beside the app, as app/scripts/bundle.sh puts one in the Mac's. The welcome guide
# installs them from here into %LOCALAPPDATA%\Dighouse.
$tools = Join-Path $publish "tools"
New-Item -ItemType Directory -Force $tools | Out-Null
robocopy "$repo\src" "$tools\src" /E /XD __pycache__ /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "copying the tools failed" }
Copy-Item "$repo\pyproject.toml", "$repo\uv.lock", "$repo\README.md", "$repo\skills\dighouse\SKILL.md" $tools
vpk pack --packId DighouseApp --packVersion $version --packTitle Dighouse --packAuthors "Chris Sotraidis" --mainExe Dighouse.exe --packDir $publish --runtime win-x64 --icon "$repo\windows\Dighouse.App\Assets\AppIcon.ico" --outputDir $Out --yes
if ($LASTEXITCODE) { throw "vpk pack failed" }

# One line for each file a person could download, as sha256sum writes them.
$files = Get-ChildItem $Out -File | Where-Object { $_.Name -ne "SHA256SUMS" } | Sort-Object Name
$sums = $files | ForEach-Object { "{0}  {1}" -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower(), $_.Name }
[IO.File]::WriteAllText((Join-Path $Out "SHA256SUMS"), ($sums -join [char]10) + [char]10)
"Dighouse $version for Windows, in $Out"
$files | ForEach-Object { "  {0}  {1:N1} MB" -f $_.Name, ($_.Length / 1MB) }
