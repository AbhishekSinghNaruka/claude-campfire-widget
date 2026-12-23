# Shows the F08 desktop window with a stand-in picture, to check it by eye. It closes itself.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tests\checks\f08-look.ps1 [-SignIn] [-OnTop] [-Seconds 180]
param(
    [switch]$SignIn,
    [switch]$OnTop,
    [ValidateRange(1, 600)][int]$Seconds = 180
)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot)
$net = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$src = @(Get-ChildItem (Join-Path $root 'src') -Recurse -Filter *.cs | ForEach-Object { $_.FullName })
$src += Join-Path $PSScriptRoot 'F08Look.cs'

$out = Join-Path $root 'build'
New-Item -ItemType Directory -Force $out | Out-Null
$options = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/warn:4', '/warnaserror+',
    '/main:Campfire.Tests.F08Look', "/lib:$net,$net\WPF", "/out:$out\F08Look.exe",
    "/win32manifest:$(Join-Path $root 'src\app.manifest')")
$options += 'WindowsBase', 'PresentationCore', 'PresentationFramework', 'System.Xaml',
    'System.Windows.Forms', 'System.Drawing', 'System.Web.Extensions' | ForEach-Object { "/reference:$_.dll" }

& "$net\csc.exe" $options $src
if ($LASTEXITCODE -ne 0) { Write-Host 'BUILD FAILED'; exit 1 }

$arguments = @('-Seconds', $Seconds)
if ($SignIn) { $arguments += '-SignIn' }
if ($OnTop) { $arguments += '-OnTop' }
$process = Start-Process -FilePath "$out\F08Look.exe" -ArgumentList $arguments -PassThru
Write-Host "Started F08Look, process id $($process.Id). It closes itself after $Seconds seconds."
