# Builds the widget, runs it with sample numbers, steps through every sample three times and then measures it.
# It shows the widget on the wallpaper meanwhile. The clicks are messages to its own window, not the real pointer.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tests\checks\f09-run.ps1 [-Seconds 60] [-NoArguments]
# Exit code 1: 60 MB of private memory or more, during the clicks or after them, 20 ms of processor a second or more (the average after the start),
# or a process that didn't end as it should. It touches only the processes it started.
param(
    [ValidateRange(10, 600)][int]$Seconds = 60,
    [switch]$NoArguments          # also start it without --sample, which shows a message box for 3 seconds
)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot)
$exe = Join-Path $root 'build\ClaudeCampfire.exe'

& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'build.ps1')
if ($LASTEXITCODE -ne 0) { exit 1 }

Add-Type -Namespace CampfireCheck -Name Windows -MemberDefinition @'
private delegate bool Callback(IntPtr h, IntPtr p);
[DllImport("user32.dll")] private static extern bool EnumWindows(Callback call, IntPtr p);
[DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint process);
[DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, System.Text.StringBuilder text, int size);
[DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, int message, IntPtr w, IntPtr l);

public static IntPtr Find(int process)
{
    IntPtr found = IntPtr.Zero;
    EnumWindows(delegate(IntPtr h, IntPtr p)
    {
        uint owner;
        GetWindowThreadProcessId(h, out owner);
        if (owner != process || !IsWindowVisible(h)) return true;
        var title = new System.Text.StringBuilder(64);
        GetWindowText(h, title, title.Capacity);
        if (title.ToString() == "Claude Campfire") found = h;
        return true;
    }, IntPtr.Zero);
    return found;
}

[StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
[DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h, out RECT r);
[DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

// A left click in the middle of the window, which is the middle of the picture, in real pixels at any scaling.
public static bool Click(IntPtr h)
{
    IntPtr old = SetThreadDpiAwarenessContext(new IntPtr(-4));
    RECT r;
    bool found = GetClientRect(h, out r);
    if (old != IntPtr.Zero) SetThreadDpiAwarenessContext(old);
    if (!found) return false;
    IntPtr middle = new IntPtr(((r.Bottom / 2) << 16) | (r.Right / 2));
    return PostMessage(h, 0x0201, new IntPtr(1), middle) && PostMessage(h, 0x0202, IntPtr.Zero, middle);
}

public static bool Close(IntPtr h) { return PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero); }   // WM_CLOSE
'@

$script:bad = $false
$started = @()
function Write-Problem($text) { Write-Host "PROBLEM: $text"; $script:bad = $true }

function Start-Widget([string[]]$arguments) {
    if ($arguments) { $p = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru }
    else { $p = Start-Process -FilePath $exe -PassThru }
    $null = $p.Handle             # without this, Windows PowerShell loses the exit code
    return $p
}

function Wait-Window($p) {
    for ($i = 0; $i -lt 100 -and -not $p.HasExited; $i++) {
        $h = [CampfireCheck.Windows]::Find($p.Id)
        if ($h -ne [IntPtr]::Zero) { return $h }
        Start-Sleep -Milliseconds 100
    }
    return [IntPtr]::Zero
}

# Task Manager's figure: the counter "Working Set - Private" of the instance with this process id.
function Get-TaskManagerMemory($p) {
    $counter = Get-CimInstance Win32_PerfRawData_PerfProc_Process -Filter "IDProcess = $($p.Id)" -ErrorAction SilentlyContinue
    if ($counter) { return '{0:0.0} MB' -f ($counter.WorkingSetPrivate / 1MB) }
    return 'unknown'
}

function Write-Memory($label, $p, $end) {
    Write-Host ('{0}   private {1:0.0} MB   working set {2:0.0} MB   Task Manager {3}{4}' -f `
        $label, ($p.PrivateMemorySize64 / 1MB), ($p.WorkingSet64 / 1MB), (Get-TaskManagerMemory $p), $end)
}

try {
    $first = Start-Widget '--sample'
    $started += $first
    $window = Wait-Window $first
    if ($window -eq [IntPtr]::Zero) {
        if ($first.HasExited) { Write-Problem "it ended by itself with exit code $($first.ExitCode). Is another copy running?" }
        else { Write-Problem 'no window after 10 seconds' }
        exit 1
    }
    Write-Host "Started, process id $($first.Id)."
    Start-Sleep -Seconds 1
    $first.Refresh()
    Write-Memory 'Before the clicks' $first

    # 23 samples, three times round, so it ends on sample 1 again.
    $mostInClicks = 0.0
    for ($i = 0; $i -lt 69 -and -not $first.HasExited; $i++) {
        if (-not [CampfireCheck.Windows]::Click($window)) { Write-Problem "click $($i + 1) could not be sent"; break }
        Start-Sleep -Milliseconds 300
        $first.Refresh()
        if (-not $first.HasExited) { $mostInClicks = [Math]::Max($mostInClicks, $first.PrivateMemorySize64 / 1MB) }
    }
    if ($first.HasExited) { Write-Problem "it ended during the clicks with exit code $($first.ExitCode)"; exit 1 }
    Write-Memory 'After the clicks ' $first
    Write-Host ('Highest private memory during the {0} clicks: {1:0.0} MB. Measuring starts in 3 seconds.' -f $i, $mostInClicks)
    if ($mostInClicks -ge 60) { Write-Problem 'private memory reached 60 MB during the clicks' }
    Start-Sleep -Seconds 3

    $first.Refresh()
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $cpuStart = $cpuBefore = $first.TotalProcessorTime.TotalMilliseconds
    $timeBefore = 0.0
    $most = 0.0
    while ($clock.Elapsed.TotalSeconds -lt $Seconds - 0.05) {
        $next = [Math]::Min($Seconds, $timeBefore + 10)
        Start-Sleep -Milliseconds ([int][Math]::Max(1, ($next - $clock.Elapsed.TotalSeconds) * 1000))
        $first.Refresh()
        if ($first.HasExited) { Write-Problem "it ended by itself with exit code $($first.ExitCode)"; break }
        $time = $clock.Elapsed.TotalSeconds
        $cpu = $first.TotalProcessorTime.TotalMilliseconds
        $most = [Math]::Max($most, $first.PrivateMemorySize64 / 1MB)
        Write-Memory ('{0,4:0} s' -f $time) $first ('   processor {0:0.0} ms a second' -f (($cpu - $cpuBefore) / ($time - $timeBefore)))
        $cpuBefore = $cpu
        $timeBefore = $time
    }
    if ($timeBefore -gt 0) {
        $average = ($cpuBefore - $cpuStart) / $timeBefore
        Write-Host ('Highest private memory after the clicks {0:0.0} MB, processor {1:0.0} ms a second on average.' -f $most, $average)
        if ($most -ge 60) { Write-Problem 'private memory reached 60 MB after the clicks' }
        if ($average -ge 20) { Write-Problem 'it used 20 ms of processor a second or more' }
    }

    if (-not $first.HasExited) {
        $clock.Restart()
        $second = Start-Widget '--sample'
        $started += $second
        if (-not $second.WaitForExit(10000)) { Write-Problem 'the second copy did not end' }
        else {
            Write-Host ('The second copy ended by itself after {0:0.0} s, exit code {1}.' -f $clock.Elapsed.TotalSeconds, $second.ExitCode)
            if ($second.ExitCode -ne 0) { Write-Problem 'the exit code of the second copy is not 0' }
        }
        if ($first.HasExited) { Write-Problem 'the first copy ended when the second one started' }
    }

    if ($NoArguments) {
        $plain = Start-Widget
        $started += $plain
        $box = Wait-Window $plain
        if ($box -eq [IntPtr]::Zero) { Write-Problem 'no message box without --sample' }
        else {
            Write-Host 'Without --sample it shows a message box, which closes in 3 seconds.'
            Start-Sleep -Seconds 3
            $null = [CampfireCheck.Windows]::Close($box)
        }
        if (-not $plain.WaitForExit(10000)) { Write-Problem 'the copy without --sample did not end' }
        else { Write-Host "The copy without --sample ended with exit code $($plain.ExitCode)." }
    }

    if (-not $first.HasExited) {
        $null = [CampfireCheck.Windows]::Close($window)
        if (-not $first.WaitForExit(10000)) { Write-Problem 'the first copy did not end after WM_CLOSE' }
        else {
            Write-Host "The first copy ended after WM_CLOSE, exit code $($first.ExitCode)."
            if ($first.ExitCode -ne 0) { Write-Problem 'the exit code of the first copy is not 0' }
        }
    }
}
finally {
    # Only after a problem or Ctrl + C, and only processes started above.
    foreach ($p in $started) {
        if (-not $p.HasExited) { Write-Host "Stopping process $($p.Id), which this script started."; $p.Kill() }
    }
}
if ($script:bad) { exit 1 }
Write-Host 'All good.'
exit 0
