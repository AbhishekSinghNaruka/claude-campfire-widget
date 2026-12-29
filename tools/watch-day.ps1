# Watches the running widget for a day: its connections, memory and processor use.
# It only reads. It never starts, stops or changes a program, and writes only into -Folder.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\watch-day.ps1           watch for 24 hours (Ctrl+C ends early)
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\watch-day.ps1 -Summary  only sum up the log so far
param([string]$Program, [string]$Folder, [double]$Hours = 24, [switch]$Summary)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Program) { $Program = Join-Path $root 'build\ClaudeCampfire.exe' }
if (-not $Folder) { $Folder = Join-Path $root 'build\watch-day' }
$Program = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Program)
$Folder = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Folder)
$log = Join-Path $Folder 'watch.log'

function Show-Summary {
    if (-not (Test-Path -LiteralPath $log)) { Write-Host 'There is no log yet.'; return }
    $watched = 0.0; $own = 0.0; $gaps = 0; $gapTime = 0.0; $errors = 0; $run = 0
    $up = 0.0; $block = 0.0; $previous = $null; $between = @(); $betweenTime = 0.0
    $procs = @(); $checks = @(); $born = @{}; $widget = @{}; $claude = @{}; $dlls = @{}
    foreach ($line in Get-Content -LiteralPath $log) {
        $part = $line.Split(' ')
        if ($part.Count -lt 2) { continue }
        $v = @{}
        foreach ($p in $part) { $i = $p.IndexOf('='); if ($i -gt 0) { $v[$p.Substring(0, $i)] = $p.Substring($i + 1) } }
        switch ($part[1]) {
            'start' {
                $run++; $up += $block; $block = 0.0
                if ($previous) {
                    $away = ([datetime]$part[0] - [datetime]$previous).TotalSeconds
                    if ($away -gt 0) { $betweenTime += $away; $between += '  from {0} to {1}, {2:N0} minutes' -f $previous, $part[0], ($away / 60) }
                }
            }
            'seen'  { if (-not $born.ContainsKey($v.born)) { $born[$v.born] = $part[0] } }
            'min'   { $up += $block; $block = 0.0; $watched += [double]$v.seconds; $own += [double]$v.own * [double]$v.seconds }
            'proc'  { $procs += New-Object PSObject -Property $v; $block = [Math]::Max($block, [double]$v.seconds) }   # widgets side by side count once
            'gap'   { $gaps++; $gapTime += [double]$v.seconds }
            'check' { $checks += [double]$v.seconds }
            'dll'   { $dlls[$v.loaded] = $true }
            'error' { $errors++ }
            'conn'  {
                $text = "$($part[0]) $($v.proto) $($v.state), remote port $($v.port), $($v.where)"
                $seen = if ($v.who -eq 'widget') { $widget } else { $claude }
                if (-not $seen.ContainsKey("$run/$($v.id)")) { $seen["$run/$($v.id)"] = $text }   # as first seen
            }
        }
        $previous = $part[0]
    }
    $hours = ($up + $block) / 3600
    Write-Host 'Campfire full-day watch'
    Write-Host ('Hours the widget was watched: {0:N2}' -f $hours)
    Write-Host ('Hours the watcher itself was watching, for information: {0:N2}' -f ($watched / 3600))
    Write-Host ('Sleeps or stops (not counted as watched): {0}, {1:N0} minutes' -f $gaps, ($gapTime / 60))
    Write-Host ('Between two runs of the watcher (not watched): {0}, {1:N0} minutes' -f $between.Count, ($betweenTime / 60))
    $between | ForEach-Object { Write-Host $_ }
    Write-Host ('Restarts of the widget: {0}' -f [Math]::Max(0, $born.Count - 1))
    $born.Values | Sort-Object | Select-Object -Skip 1 | ForEach-Object { Write-Host "  started again, seen at $_" }
    Write-Host "CONNECTIONS FROM THE WIDGET: $($widget.Count)"
    $widget.Values | Sort-Object | Select-Object -First 20 | ForEach-Object { Write-Host "  $_" }
    Write-Host "Connections from Claude Code, expected: $($claude.Count)"
    $total = 0.0; $longest = 0.0
    foreach ($c in $checks) { $total += $c; $longest = [Math]::Max($longest, $c) }
    Write-Host ('Checks (Claude Code runs) counted: {0}, {1:N0} seconds together, longest {2:N1}' -f $checks.Count, $total, $longest)
    $highest = 0.0; $peak = 0.0; $sum = 0.0; $seconds = 0.0; $cpu = 0.0
    foreach ($p in $procs) {
        $highest = [Math]::Max($highest, [double]$p.private); $peak = [Math]::Max($peak, [double]$p.peak)
        $sum += [double]$p.private; $seconds += [double]$p.seconds; $cpu += [double]$p.cpu * [double]$p.seconds
    }
    if ($procs.Count -gt 0) {
        Write-Host ('Private memory, highest once-a-minute value: {0:N1} MB (average {1:N1} MB)' -f $highest, ($sum / $procs.Count))
        Write-Host ('Private memory, Windows'' own peak since the widget started (for information): {0:N1} MB' -f $peak)
        $last = $procs[-1]
        Write-Host "Last count: $($last.handles) handles, $($last.gdi) GDI objects, $($last.user) USER objects"
        $full = @($procs | Where-Object { [double]$_.seconds -ge 30 })
        if ($full.Count -eq 0) { $full = $procs }
        $low = @($full | ForEach-Object { [double]$_.cpu } | Sort-Object | Select-Object -First ([Math]::Max(1, [int]($full.Count / 10))))
        Write-Host ('Processor, percent of one core: average {0:N2}; lowest minutes (paused) {1:N2}, from {2} of {3}' -f
            ($cpu / [Math]::Max($seconds, 0.001)), ($low | Measure-Object -Average).Average, $low.Count, $full.Count)
    }
    if ($dlls.Count -gt 0) { Write-Host "For information, network libraries Windows had loaded: $(($dlls.Keys | Sort-Object) -join '; ')" }
    Write-Host ('This watcher itself: {0:N2} percent of one core on average' -f ($own / [Math]::Max($watched, 0.001)))
    if ($errors -gt 0) { Write-Host "Readings that failed: $errors" }
    $connections = 'PASS'; $memory = 'PASS'
    if ($hours -lt 8) {     # a full day of normal use, with sleep
        $connections = $memory = 'NOT PROVEN YET ({0} of 8 hours)' -f ([Math]::Floor($hours * 10) / 10)
    }
    if ($born.Count -eq 0) { $connections = 'NOT PROVEN (the widget was never seen)' }
    elseif ($errors -gt 0) { $connections = 'NOT PROVEN (some readings failed)' }
    if ($widget.Count -gt 0) { $connections = 'FAIL' }
    if ($procs.Count -eq 0) { $memory = 'NOT PROVEN (never measured)' } elseif ($highest -ge 75) { $memory = 'FAIL' }
    Write-Host "No connections from the widget: $connections"
    Write-Host "Private memory under 75 MB: $memory"
    Write-Host 'Note: it looks four times a second, so a connection shorter than a quarter of a second can be missed.'
}

if ($Summary) { Show-Summary; exit 0 }

New-Item -ItemType Directory -Force $Folder | Out-Null
# Add-Type compiles through temporary files; keep those inside -Folder too.
$env:TEMP = $Folder; $env:TMP = $Folder
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;

public class CampfireWatch
{
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(byte[] table, ref int size, bool order, int family, int kind, int reserved);
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedUdpTable(byte[] table, ref int size, bool order, int family, int kind, int reserved);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    [DllImport("kernel32.dll")] static extern bool QueryProcessCycleTime(IntPtr process, out ulong cycles);
    [DllImport("kernel32.dll")] static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr process, out long born, out long ended, out long kernel, out long user);
    [DllImport("kernel32.dll")] static extern bool GetProcessHandleCount(IntPtr process, out int count);
    [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr process, int kind);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetLongPathName(string path, StringBuilder longPath, int size);
    [DllImport("kernel32.dll")] static extern bool K32EnumProcesses(int[] pids, int size, out int used);
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr process, int kind, IntPtr[] info, int size, out int used);

    class Watched
    {
        public int Pid;
        public IntPtr Handle;
        public bool Widget;
        public long Born;
        public ulong Cycles;
        public double Seconds;          // watched since the last measurement
        public DateTime NextDlls;
    }

    readonly string program, log;
    readonly Dictionary<int, Watched> watched = new Dictionary<int, Watched>();
    readonly Dictionary<string, int> ids = new Dictionary<string, int>();
    readonly HashSet<string> states = new HashSet<string>();
    readonly StringBuilder pending = new StringBuilder();
    byte[] buffer = new byte[65536];
    double cyclesPerSecond, seconds;
    ulong ownCycles;
    DateTime last;
    readonly int[] pids = new int[16384];
    HashSet<int> known = new HashSet<int>();

    public CampfireWatch(string programPath, string logPath)
    {
        program = Long(Path.GetFullPath(programPath));
        log = logPath;
        for (int i = 0; i < 3; i++)     // the best of three, in case another program got in between
        {
            ulong before, after;
            Stopwatch time = Stopwatch.StartNew();
            QueryThreadCycleTime(GetCurrentThread(), out before);
            while (time.ElapsedMilliseconds < 50) { }
            QueryThreadCycleTime(GetCurrentThread(), out after);
            cyclesPerSecond = Math.Max(cyclesPerSecond, (after - before) / time.Elapsed.TotalSeconds);
        }
        Write("start");
        QueryProcessCycleTime(GetCurrentProcess(), out ownCycles);
        last = DateTime.UtcNow;
    }

    static string Long(string path)
    {
        StringBuilder result = new StringBuilder(1024);
        return GetLongPathName(path, result, result.Capacity) > 0 ? result.ToString() : path;
    }

    static string N(double value) { return value.ToString("0.###", CultureInfo.InvariantCulture); }

    void Write(string text)
    {
        pending.Append(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)).Append(' ').Append(text).Append("\r\n");
        try { File.AppendAllText(log, pending.ToString()); pending.Length = 0; }
        catch (IOException) { }         // kept, and written with the next line
        catch (UnauthorizedAccessException) { }
    }

    public void Round()
    {
        DateTime now = DateTime.UtcNow;
        double step = (now - last).TotalSeconds;
        last = now;
        if (step > 10) Write("gap seconds=" + N(step));
        else if (step > 0)
        {
            seconds += step;
            foreach (Watched w in watched.Values) w.Seconds += step;
        }
        foreach (Watched w in new List<Watched>(watched.Values))
            if (WaitForSingleObject(w.Handle, 0) == 0) End(w);
        Find();
        Connections();
        foreach (Watched w in watched.Values)
            if (w.Widget && now >= w.NextDlls) Libraries(w, now);
        if (seconds >= 60) Measure();
    }

    // EnumProcesses costs next to nothing, so only the processes that are new since the last round are looked at.
    void Find()
    {
        int used;
        if (!K32EnumProcesses(pids, pids.Length * 4, out used) || used >= pids.Length * 4) { Write("error what=processes"); return; }
        List<int> fresh = new List<int>();
        HashSet<int> now = new HashSet<int>();
        for (int i = 0; i < used / 4; i++)
        {
            now.Add(pids[i]);
            if (!known.Contains(pids[i])) fresh.Add(pids[i]);
        }
        known = now;
        foreach (int pid in fresh) Add(pid, true);       // widgets first, so that their children are found in the same round
        foreach (int pid in fresh) Add(pid, false);
    }

    void Add(int pid, bool widget)
    {
        if (watched.ContainsKey(pid)) return;
        // Query and wait rights only; the fuller query right is what the GDI and USER counts ask for.
        IntPtr handle = OpenProcess(0x101000, false, pid);
        if (handle == IntPtr.Zero) return;
        long born, ended, kernel, user;
        StringBuilder path = new StringBuilder(1024);
        int size = path.Capacity, used;
        bool mine = GetProcessTimes(handle, out born, out ended, out kernel, out user)
            && QueryFullProcessImageName(handle, 0, path, ref size);
        if (mine && widget) mine = string.Equals(Long(path.ToString()), program, StringComparison.OrdinalIgnoreCase);
        else if (mine)
        {
            IntPtr[] info = new IntPtr[6];              // the last of them is the parent's process id
            Watched parent;
            mine = string.Equals(Path.GetFileName(path.ToString()), "claude.exe", StringComparison.OrdinalIgnoreCase)
                && NtQueryInformationProcess(handle, 0, info, 6 * IntPtr.Size, out used) == 0
                && watched.TryGetValue(info[5].ToInt32(), out parent) && parent.Widget && born >= parent.Born;
        }
        if (!mine) { CloseHandle(handle); return; }
        if (widget)
        {
            IntPtr fuller = OpenProcess(0x100400, false, pid);
            if (fuller != IntPtr.Zero) { CloseHandle(handle); handle = fuller; }
        }
        Watched w = new Watched();
        w.Pid = pid; w.Handle = handle; w.Widget = widget; w.Born = born;
        QueryProcessCycleTime(handle, out w.Cycles);
        watched[pid] = w;
        if (widget) Write("seen pid=" + pid + " born=" + born);
    }

    void End(Watched w)
    {
        long born, ended, kernel, user;
        GetProcessTimes(w.Handle, out born, out ended, out kernel, out user);
        if (w.Widget) Write("gone pid=" + w.Pid);
        else Write("check seconds=" + N(TimeSpan.FromTicks(ended - born).TotalSeconds));
        CloseHandle(w.Handle);
        watched.Remove(w.Pid);
    }

    static string Where(IPAddress address)
    {
        byte[] b = address.GetAddressBytes();
        bool mapped = b.Length == 16 && b[10] == 255 && b[11] == 255 && b[12] == 127;
        return IPAddress.IsLoopback(address) || mapped ? "this-computer" : "outside";
    }

    IPAddress Address(int at, int length)
    {
        byte[] b = new byte[length];
        Array.Copy(buffer, at, b, 0, length);
        return new IPAddress(b);
    }

    int Port(int at) { return buffer[at] * 256 + buffer[at + 1]; }

    void Connections()
    {
        Table(true, 2, 24);
        Table(true, 23, 56);
        Table(false, 2, 12);
        Table(false, 23, 28);
    }

    void Table(bool tcp, int family, int width)
    {
        uint result = 122;
        for (int tries = 0; result == 122 && tries < 4; tries++)     // 122: the table is bigger than the buffer
        {
            int size = buffer.Length;
            result = tcp ? GetExtendedTcpTable(buffer, ref size, false, family, 5, 0)
                         : GetExtendedUdpTable(buffer, ref size, false, family, 1, 0);
            if (result == 122) buffer = new byte[size + 16384];
        }
        if (result != 0) { Write("error what=table code=" + result); return; }
        bool six = family == 23;
        int rows = BitConverter.ToInt32(buffer, 0);
        for (int i = 0; i < rows; i++)
        {
            int row = 4 + i * width;
            Watched w;
            if (!watched.TryGetValue(BitConverter.ToInt32(buffer, row + width - 4), out w)) continue;
            IPAddress local = Address(six ? row : row + (tcp ? 4 : 0), six ? 16 : 4), remote = null;
            int localPort = Port(row + (six ? 20 : tcp ? 8 : 4)), remotePort = 0, state = 0;
            if (tcp)
            {
                state = BitConverter.ToInt32(buffer, six ? row + 48 : row);
                if (state != 2)         // a listening row has no other end
                {
                    remote = Address(row + (six ? 24 : 12), six ? 16 : 4);
                    remotePort = Port(row + (six ? 44 : 16));
                }
            }
            string proto = (tcp ? "TCP" : "UDP") + (six ? "6" : "4");
            string key = w.Pid + " " + proto + " " + local + " " + localPort + " " + remote + " " + remotePort;
            if (!states.Add(key + " " + state)) continue;
            if (!ids.ContainsKey(key)) ids[key] = ids.Count + 1;
            string[] names = { "open", "closed", "listening", "syn-sent", "syn-received", "established", "fin-wait-1", "fin-wait-2",
                "close-wait", "closing", "last-ack", "time-wait", "delete" };
            Write("conn who=" + (w.Widget ? "widget" : "claude") + " id=" + ids[key] + " proto=" + proto
                + " state=" + (state >= 0 && state < names.Length ? names[state] : state.ToString())
                + " port=" + (remote == null ? "-" : remotePort.ToString())
                + " where=" + (remote == null ? Where(local) : remote.Equals(local) ? "this-computer" : Where(remote)));
        }
    }

    void Libraries(Watched w, DateTime now)
    {
        w.NextDlls = now.AddHours(1);
        try
        {
            List<string> found = new List<string>();
            using (Process process = Process.GetProcessById(w.Pid))
                foreach (ProcessModule module in process.Modules)
                {
                    string name = module.ModuleName.ToLowerInvariant();
                    if (name == "ws2_32.dll" || name == "winhttp.dll" || name == "wininet.dll" || name == "webio.dll") found.Add(name);
                }
            found.Sort();
            Write("dll loaded=" + (found.Count == 0 ? "none" : string.Join(",", found.ToArray())));
        }
        catch (Exception) { w.NextDlls = now.AddMinutes(1); }        // information only; a starting program can refuse
    }

    void Measure()
    {
        foreach (Watched w in watched.Values)
        {
            if (!w.Widget || w.Seconds <= 0 || WaitForSingleObject(w.Handle, 0) == 0) continue;
            try
            {
                ulong cycles;
                int handles;
                if (!QueryProcessCycleTime(w.Handle, out cycles) || !GetProcessHandleCount(w.Handle, out handles))
                    throw new InvalidOperationException();
                using (Process process = Process.GetProcessById(w.Pid))
                    Write("proc pid=" + w.Pid + " seconds=" + N(w.Seconds)
                        + " private=" + N(process.PrivateMemorySize64 / 1048576.0) + " peak=" + N(process.PeakPagedMemorySize64 / 1048576.0)
                        + " handles=" + handles + " gdi=" + GetGuiResources(w.Handle, 0) + " user=" + GetGuiResources(w.Handle, 1)
                        + " cpu=" + N(100 * (cycles - w.Cycles) / (cyclesPerSecond * w.Seconds)));
                w.Cycles = cycles;
                w.Seconds = 0;
            }
            catch (Exception) { Write("error what=measure"); }
        }
        if (seconds <= 0) return;
        ulong own;
        QueryProcessCycleTime(GetCurrentProcess(), out own);
        Write("min seconds=" + N(seconds) + " own=" + N(100 * (own - ownCycles) / (cyclesPerSecond * seconds)));
        ownCycles = own;
        seconds = 0;
    }

    public void Finish()
    {
        Measure();
        foreach (Watched w in watched.Values)
        {
            long born, ended, kernel, user;
            if (!w.Widget && GetProcessTimes(w.Handle, out born, out ended, out kernel, out user))
                Write("check seconds=" + N((DateTime.UtcNow - DateTime.FromFileTimeUtc(born)).TotalSeconds));
            CloseHandle(w.Handle);
        }
        watched.Clear();
    }
}
'@

$watch = New-Object CampfireWatch($Program, $log)
$end = [DateTime]::UtcNow.AddHours($Hours)
Write-Host "Watching for $Hours hours. Press Ctrl+C to stop and see the summary."
try {
    while ([DateTime]::UtcNow -lt $end) {
        $watch.Round()
        Start-Sleep -Milliseconds 240
    }
}
finally {
    $watch.Finish()
    Show-Summary
}
