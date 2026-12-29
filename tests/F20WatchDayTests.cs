using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Campfire.Tests
{
    /// <summary>Runs tools\watch-day.ps1 on small stand-in programs. Nothing leaves this computer.</summary>
    public static class F20WatchDayTests
    {
        // Waits for the file "go" beside it, then does what its argument says for a second.
        private const string Source = @"
using System; using System.IO; using System.Net; using System.Net.Sockets; using System.Threading;
class Program
{
    static void Main(string[] a)
    {
        string go = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ""go"");
        for (int i = 0; i < 600 && !File.Exists(go); i++) Thread.Sleep(50);
        if (a[0] == ""tcp"")
            using (TcpClient c = new TcpClient()) { c.Connect(IPAddress.Loopback, int.Parse(a[1])); Thread.Sleep(1000); }
        if (a[0] == ""udp"")
            using (UdpClient u = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0))) Thread.Sleep(1000);
        Thread.Sleep(30000);
    }
}";

        public static void ATcpConnectionIsCaught()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                string output = Watch("tcp " + ((IPEndPoint)listener.LocalEndpoint).Port);
                Has(output, "CONNECTIONS FROM THE WIDGET: 1");
                Has(output, "TCP4 established, remote port " + ((IPEndPoint)listener.LocalEndpoint).Port + ", this-computer");
                Has(output, "No connections from the widget: FAIL");
            }
            finally { listener.Stop(); }
        }

        public static void AUdpSocketIsCaught()
        {
            string output = Watch("udp");
            Has(output, "UDP4 open, remote port -, this-computer");
            Has(output, "No connections from the widget: FAIL");
        }

        public static void AQuietProgramPassesAndARestartIsSeen()
        {
            string output = Watch("idle", true);
            Has(output, "CONNECTIONS FROM THE WIDGET: 0");
            Has(output, "Restarts of the widget: 1");
            Has(output, "No connections from the widget: NOT PROVEN YET (0 of 8 hours)");
            Has(output, "Private memory under 75 MB: NOT PROVEN YET (0 of 8 hours)");
            Has(output, "Checks (Claude Code runs) counted: 0");
        }

        public static void SummaryOfAMadeUpLog()
        {
            string folder = NewFolder();
            try
            {
                File.WriteAllText(Path.Combine(folder, "watch.log"), string.Join("\r\n", new[]
                {
                    "2030-01-01T00:00:00Z start",
                    "2030-01-01T00:00:00Z seen pid=1 born=10",
                    "2030-01-01T00:00:05Z conn who=claude id=1 proto=TCP4 state=established port=443 where=outside",
                    "2030-01-01T00:00:09Z check seconds=4",
                    "2030-01-01T00:01:00Z proc pid=1 seconds=14400 private=50 peak=61.5 handles=300 gdi=20 user=10 cpu=2",
                    "2030-01-01T00:01:00Z min seconds=14400 own=0.5",
                    "2030-01-01T01:00:00Z gap seconds=600",
                    "2030-01-01T01:10:00Z seen pid=2 born=20",
                    "2030-01-01T01:11:00Z proc pid=2 seconds=14400 private=40 peak=45 handles=301 gdi=21 user=11 cpu=0",
                    "2030-01-01T01:11:00Z min seconds=14400 own=0.3"
                }));
                string output = Finish(Script(folder, "-Summary -Folder \"" + folder + "\""));
                Has(output, "Hours the widget was watched: 8");
                Has(output, "(not watched): 0, 0 minutes");
                Has(output, "1, 10 minutes");
                Has(output, "Restarts of the widget: 1");
                Has(output, "CONNECTIONS FROM THE WIDGET: 0");
                Has(output, "Claude Code, expected: 1");
                Has(output, "counted: 1, 4 seconds");
                Has(output, "highest once-a-minute value: 50");
                Has(output, "since the widget started (for information): 61");
                Has(output, "No connections from the widget: PASS");
                Has(output, "Private memory under 75 MB: PASS");
                Check.Equal(1, Directory.GetFileSystemEntries(folder).Length, "files after -Summary");
                File.AppendAllText(Path.Combine(folder, "watch.log"),
                    "\r\n2030-01-01T01:12:00Z proc pid=2 seconds=60 private=76 peak=76.5 handles=301 gdi=21 user=11 cpu=0\r\n");
                Has(Finish(Script(folder, "-Summary -Folder \"" + folder + "\"")), "Private memory under 75 MB: FAIL");
            }
            finally { Delete(folder); }
        }

        public static void TimeWithoutTheWidgetDoesNotPass()
        {
            string folder = NewFolder();
            try
            {
                // A day of watching with the widget on for one hour, two copies side by side, then a second run.
                File.WriteAllText(Path.Combine(folder, "watch.log"), string.Join("\r\n", new[]
                {
                    "2030-01-01T00:00:00Z start",
                    "2030-01-01T00:00:00Z seen pid=1 born=10",
                    "2030-01-01T01:00:00Z proc pid=1 seconds=3600 private=50 peak=50 handles=1 gdi=1 user=1 cpu=0",
                    "2030-01-01T01:00:00Z proc pid=2 seconds=3600 private=50 peak=50 handles=1 gdi=1 user=1 cpu=0",
                    "2030-01-01T01:00:00Z min seconds=3600 own=0.5",
                    "2030-01-02T00:00:00Z min seconds=82800 own=0.5",
                    "2030-01-02T00:30:00Z start"
                }));
                string output = Finish(Script(folder, "-Summary -Folder \"" + folder + "\""));
                Has(output, "Hours the widget was watched: 1");
                Has(output, "for information: 24");
                Has(output, "(not watched): 1, 30 minutes");
                Has(output, "from 2030-01-02T00:00:00Z to 2030-01-02T00:30:00Z, 30 minutes");
                Has(output, "No connections from the widget: NOT PROVEN YET (1 of 8 hours)");
                Has(output, "Private memory under 75 MB: NOT PROVEN YET (1 of 8 hours)");
            }
            finally { Delete(folder); }
        }

        private static string Watch(string arguments, bool restart = false)
        {
            string home = NewFolder();
            var started = new List<Process>();
            try
            {
                // The program, the watcher's working folder and its -Folder, each on its own.
                string bin = Directory.CreateDirectory(Path.Combine(home, "bin")).FullName;
                string work = Directory.CreateDirectory(Path.Combine(home, "work")).FullName;
                string folder = Path.Combine(work, "out");
                string program = Compile(bin);
                var info = new ProcessStartInfo(program, arguments) { UseShellExecute = false };
                started.Add(Process.Start(info));
                Process watcher = Script(work, "-Program \"" + program + "\" -Folder \"" + folder + "\" -Hours "
                    + (restart ? "0.0014" : "0.0008"));
                started.Add(watcher);
                string log = Path.Combine(folder, "watch.log");
                WaitFor(log, "seen pid=", 1);
                if (restart)
                {
                    started[0].Kill();
                    WaitFor(log, "gone pid=", 1);
                    started.Add(Process.Start(info));
                    WaitFor(log, "seen pid=", 2);
                }
                else File.WriteAllText(Path.Combine(bin, "go"), "");
                string output = Finish(watcher);
                Check.Equal(1, Directory.GetFileSystemEntries(work).Length, "entries in the working folder");
                Check.Equal("watch.log", string.Join(",", Array.ConvertAll(Directory.GetFileSystemEntries(folder), Path.GetFileName)), "files in -Folder");
                Check.Equal(restart ? 1 : 2, Directory.GetFiles(bin).Length, "files beside the program");
                return output;
            }
            finally
            {
                foreach (Process p in started)
                {
                    try { p.Kill(); p.WaitForExit(5000); }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                }
                Delete(home);
            }
        }

        private static string Compile(string folder)
        {
            string source = Path.Combine(Path.GetDirectoryName(folder), "standin.cs");
            string program = Path.Combine(folder, "CampfireStandIn.exe");
            File.WriteAllText(source, Source);
            string csc = Path.Combine(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(), "csc.exe");
            var info = new ProcessStartInfo(csc, "/nologo /target:winexe /reference:System.dll /out:\"" + program + "\" \"" + source + "\"")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using (Process p = Process.Start(info))
            {
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                Check.Equal(0, p.ExitCode, "compiling the stand-in: " + output);
            }
            return program;
        }

        private static Process Script(string workingFolder, string arguments)
        {
            string script = Path.GetFullPath(Path.Combine(TestRunner.SamplesFolder, "..", "..", "tools", "watch-day.ps1"));
            return Process.Start(new ProcessStartInfo("powershell.exe",
                "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" " + arguments)
            {
                WorkingDirectory = workingFolder, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            });
        }

        private static string Finish(Process script)
        {
            var errors = new StringBuilder();
            script.ErrorDataReceived += (s, e) => errors.AppendLine(e.Data);
            script.BeginErrorReadLine();
            var output = script.StandardOutput.ReadToEndAsync();
            Check.True(script.WaitForExit(20000), "the watcher did not end");
            script.WaitForExit();
            Check.True(script.ExitCode == 0 && errors.ToString().Trim().Length == 0, "the watcher failed: " + errors);
            return output.Result;
        }

        private static void WaitFor(string log, string text, int times)
        {
            for (var time = Stopwatch.StartNew(); time.ElapsedMilliseconds < 10000; Thread.Sleep(50))
            {
                if (!File.Exists(log)) continue;
                using (var reader = new StreamReader(new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
                    if (reader.ReadToEnd().Split(new[] { text }, StringSplitOptions.None).Length > times) return;
            }
            throw new Exception("the log never showed " + text);
        }

        private static void Has(string output, string text)
        {
            Check.True(output.Contains(text), "missing \"" + text + "\" in:\n" + output);
        }

        private static string NewFolder()
        {
            return Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "F20-" + Guid.NewGuid().ToString("N"))).FullName;
        }

        private static void Delete(string folder)
        {
            try { Directory.Delete(folder, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
