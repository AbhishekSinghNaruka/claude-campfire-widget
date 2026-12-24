# Measures what the motion costs, in the real window but outside every screen. Takes about 10 minutes in full.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tests\checks\f07-cost.ps1 [-Seconds 60] [-Stage Low] [-OnScreen] [-Software]
# -OnScreen shows the widget where it starts, for one stage by night and at most 60 seconds. It closes itself.
# Ends with exit code 1 if a stage uses 20 ms of processor time a second or more.
param(
    [ValidateRange(5, 60)][int]$Seconds = 60,
    [ValidateSet('Low', 'Medium', 'High', 'Exhausted')][string]$Stage,
    [switch]$OnScreen,
    [switch]$Software
)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot)
$net = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$src = @(Get-ChildItem (Join-Path $root 'src') -Recurse -Filter *.cs | ForEach-Object { $_.FullName })
$src += Join-Path $PSScriptRoot 'F07Cost.cs'

$out = Join-Path $root 'build'
New-Item -ItemType Directory -Force $out | Out-Null
$options = @('/nologo', '/target:exe', '/platform:x64', '/optimize+', '/warn:4', '/warnaserror+',
    '/main:Campfire.Tests.F07Cost', "/lib:$net,$net\WPF", "/out:$out\F07Cost.exe",
    "/win32manifest:$(Join-Path $root 'src\app.manifest')")
$options += 'WindowsBase', 'PresentationCore', 'PresentationFramework', 'System.Xaml',
    'System.Windows.Forms', 'System.Drawing', 'System.Web.Extensions' | ForEach-Object { "/reference:$_.dll" }

& "$net\csc.exe" $options $src
if ($LASTEXITCODE -ne 0) { Write-Host 'BUILD FAILED'; exit 1 }

$arguments = @('-Seconds', $Seconds)
if ($Stage) { $arguments += '-Stage', $Stage }
if ($OnScreen) { $arguments += '-OnScreen' }
if ($Software) { $arguments += '-Software' }
& "$out\F07Cost.exe" $arguments
exit $LASTEXITCODE
