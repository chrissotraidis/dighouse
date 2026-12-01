# Set up a shell for work on Dighouse for Windows. Dot-source it first in every shell:
#   . windows\scripts\env.ps1
# It goes to the checkout and drops the variables an agent's own shell carries, which break the engine's sandbox
# (Log, W0). Where a work folder exists (DIGHOUSE_DEV, or D:\DighouseDev on Chris's PC), the .NET SDK in it is used,
# and caches and temporary files go there, because C: is nearly full on that PC.
$repo = (Resolve-Path "$PSScriptRoot\..\..").Path
$dev = if ($env:DIGHOUSE_DEV) { $env:DIGHOUSE_DEV } elseif (Test-Path 'D:\DighouseDev') { 'D:\DighouseDev' } else { '' }
$env:Path = [System.Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [System.Environment]::GetEnvironmentVariable('Path', 'User')
if ($dev) {
    if (Test-Path "$dev\dotnet\dotnet.exe") { $env:DOTNET_ROOT = "$dev\dotnet"; $env:Path = "$dev\dotnet;$dev\dotnet-tools;" + $env:Path }
    $env:NUGET_PACKAGES = "$dev\nuget"
    $env:UV_CACHE_DIR = "$dev\uv-cache"
    New-Item -ItemType Directory -Force "$dev\tmp" | Out-Null
    $env:TEMP = "$dev\tmp"; $env:TMP = "$dev\tmp"
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:GIT_PAGER = 'cat'
# Dighouse and its engine start without an agent's own settings.
Get-ChildItem Env: | Where-Object { $_.Name -match '^(CODEX_|BROWSER_USE_|NODE_REPL_|GIT_CONFIG_|ZSH_)' -or $_.Name -in 'RUST_LOG', 'LOG_FORMAT', 'SHELL', 'NO_COLOR', 'DISABLE_AUTO_UPDATE', 'PAGER', 'LANG', 'LC_ALL', 'LC_CTYPE' } | ForEach-Object { Remove-Item "Env:$($_.Name)" }
# A drive that does not record who owns a folder (D: on Chris's PC) makes git refuse the projects the tests make there.
# This lets them through for this shell only. To see what a person would see on such a drive, do not use this file.
$env:GIT_CONFIG_COUNT = '1'; $env:GIT_CONFIG_KEY_0 = 'safe.directory'; $env:GIT_CONFIG_VALUE_0 = '*'
Set-Location $repo
