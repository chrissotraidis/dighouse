<#
Press a button in the running Dighouse window by its name, the way Narrator would, or list what is on screen.

    windows\scripts\press.ps1 "Get started"
    windows\scripts\press.ps1 -List            # every named thing in the window
    windows\scripts\press.ps1 -Type "sk-..." -Into "OpenAI API key"

For checking a screen by hand from a script, between the interface tests. It uses Windows UI Automation, so a control
it cannot find is a control Narrator cannot name either.
#>
param(
    [Parameter(Position = 0)][string]$Name = "",
    [switch]$List,
    [string]$Type = "",
    [string]$Into = "",
    [string]$Title = "Dighouse"
)

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$auto = [System.Windows.Automation.AutomationElement]
$tree = [System.Windows.Automation.TreeScope]
$process = Get-Process Dighouse -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -eq $Title } | Select-Object -First 1
if (-not $process) { Write-Error "No Dighouse window is open."; exit 1 }
$window = $auto::FromHandle($process.MainWindowHandle)

if ($List) {
    $all = $window.FindAll($tree::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($e in $all) {
        $n = $e.Current.Name
        if ($n) { "{0,-12} {1}{2}" -f ($e.Current.ControlType.ProgrammaticName -replace 'ControlType\.', ''), $(if ($e.Current.IsEnabled) { '' } else { '(off) ' }), $(if ($n.Length -gt 150) { $n.Substring(0, 150) + '…' } else { $n }) }
    }
    exit 0
}

$wanted = if ($Into) { $Into } else { $Name }
$found = $window.FindFirst($tree::Descendants, (New-Object System.Windows.Automation.PropertyCondition $auto::NameProperty, $wanted))
if (-not $found) { Write-Error "Nothing in the window is named '$wanted'."; exit 1 }
if ($Into) {
    $value = $found.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $value.SetValue($Type)
    "typed into $wanted"
} else {
    if (-not $found.Current.IsEnabled) { Write-Error "'$wanted' is greyed out."; exit 1 }
    $press = $found.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $press.Invoke()
    "pressed $wanted"
}
