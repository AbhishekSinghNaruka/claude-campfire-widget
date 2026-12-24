# Checks the source against the privacy rules, then builds and runs the tests.
# The tests open windows, so they run on an invisible desktop. With -OnScreen they run on the real one, which
# flickers for a few minutes but also covers the test that needs the real wallpaper.
param([switch]$OnScreen)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$net = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$src = @(Get-ChildItem (Join-Path $root 'src') -Recurse -Filter *.cs | ForEach-Object { $_.FullName })
$tests = @(Get-ChildItem (Join-Path $root 'tests') -Recurse -Filter *.cs | ForEach-Object { $_.FullName })

# A first net for mistakes. It does not replace reading the code.
$banned = 'System\.Net\b', 'HttpClient', 'WebClient', 'WebRequest', 'WebBrowser', 'Sockets?\b',
    'winhttp', 'wininet', 'ws2_32', 'urlmon', '\.credentials', 'CredRead', 'accessToken', 'refreshToken'
$found = @()
if ($src.Count -gt 0) { $found = @(Select-String -Path $src -Pattern $banned) }
if ($found.Count -gt 0) {
    Write-Host 'PRIVACY CHECK FAILED'
    $found | ForEach-Object { Write-Host ("  {0}:{1}: {2}" -f $_.Path, $_.LineNumber, $_.Line.Trim()) }
    exit 1
}
Write-Host "Privacy check passed ($($src.Count) source files)."

$out = Join-Path $root 'build'
New-Item -ItemType Directory -Force $out | Out-Null
$options = @('/nologo', '/target:exe', '/platform:x64', '/warn:4', '/warnaserror+',
    '/main:Campfire.Tests.TestRunner', "/lib:$net,$net\WPF", "/out:$out\CampfireTests.exe")
$options += 'WindowsBase', 'PresentationCore', 'PresentationFramework', 'System.Xaml',
    'System.Windows.Forms', 'System.Drawing', 'System.Web.Extensions' | ForEach-Object { "/reference:$_.dll" }
& "$net\csc.exe" $options $src $tests
if ($LASTEXITCODE -ne 0) { Write-Host 'TEST BUILD FAILED'; exit 1 }

$program = "$out\CampfireTests.exe"
$samples = Join-Path $root 'tests\samples'
if ($OnScreen) { & $program $samples; exit $LASTEXITCODE }
. (Join-Path $root 'tests\hidden-desktop.ps1')
exit [CampfireTools.HiddenDesktop]::Run("`"$program`" `"$samples`"")
