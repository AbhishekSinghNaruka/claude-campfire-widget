# Builds the widget into build\ClaudeCampfire.exe with the compiler that Windows includes.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$net = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$src = @(Get-ChildItem (Join-Path $root 'src') -Recurse -Filter *.cs | ForEach-Object { $_.FullName })
if ($src.Count -eq 0) { Write-Host 'Nothing to build yet: src has no code.'; exit 0 }

$out = Join-Path $root 'build'
New-Item -ItemType Directory -Force $out | Out-Null
$options = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/warn:4', '/warnaserror+',
    '/main:Campfire.Program', "/lib:$net,$net\WPF", "/out:$out\ClaudeCampfire.exe")
$options += 'WindowsBase', 'PresentationCore', 'PresentationFramework', 'System.Xaml',
    'System.Windows.Forms', 'System.Drawing', 'System.Web.Extensions' | ForEach-Object { "/reference:$_.dll" }
$manifest = Join-Path $root 'src\app.manifest'
if (Test-Path $manifest) { $options += "/win32manifest:$manifest" }

& "$net\csc.exe" $options $src
if ($LASTEXITCODE -ne 0) { Write-Host 'BUILD FAILED'; exit 1 }
Write-Host "Built $out\ClaudeCampfire.exe"
