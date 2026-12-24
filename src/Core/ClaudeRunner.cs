// Starts Claude Code for the usage check and the sign-in, and stops only what it started
// (SPEC.md sections 6, 7 and 14). It never touches the profile folder: it only passes its path on.

using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Campfire
{
    public sealed class ClaudeRunner : IDisposable
    {
        private const string CheckArguments = "-p /usage --output-format stream-json --verbose --safe-mode "
            + "--strict-mcp-config --tools \"\" --no-session-persistence --max-budget-usd 0.01";
        private const string SignInArguments = "auth login --claudeai";
        private const int MostCharacters = 5000000;
        private static readonly Version OldestVersion = new Version(2, 1, 318);

        // These could load foreign code into Claude Code or switch off its certificate checks.
        private static readonly string[] UnsafeVariables =
            { "NODE_OPTIONS", "BUN_OPTIONS", "NODE_TLS_REJECT_UNAUTHORIZED" };

        private readonly string program, profileFolder, workFolder;
        private readonly TimeSpan limit;

        private readonly object gate = new object();   // guards everything below
        private bool disposed;
        private bool checking;
        private Child check;
        private Child signIn;
        private int signInNumber;                      // a sign-in with an older number was stopped
        private int signInThreads;

        public event Action SignInFinished;

        public ClaudeRunner()
            : this(InUserFolder(@".local\bin\claude.exe"), InUserFolder(".claude-campfire"),
                InUserFolder(@"ClaudeCampfire\empty"), TimeSpan.FromSeconds(30))
        {
        }

        internal ClaudeRunner(string program, string profileFolder, string workFolder, TimeSpan limit)
        {
            this.program = program;
            this.profileFolder = profileFolder;
            this.workFolder = workFolder;
            this.limit = limit;
        }

        private static string InUserFolder(string path)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), path);
        }

        public CheckResult Check()
        {
            lock (gate)
            {
                if (disposed) return Without(CheckOutcome.Failed);
                if (checking) throw new InvalidOperationException("A check is already running.");
                checking = true;
            }
            try
            {
                if (!File.Exists(program)) return Without(CheckOutcome.ClaudeMissing);
                if (IsTooOld()) return Without(CheckOutcome.ClaudeTooOld);
                return RunCheck();
            }
            finally
            {
                lock (gate)
                {
                    checking = false;
                    Monitor.PulseAll(gate);
                }
            }
        }

        private CheckResult RunCheck()
        {
            Stopwatch clock = Stopwatch.StartNew();
            Child child = TryStart(CheckArguments, MostCharacters, true);
            if (child == null) return Without(CheckOutcome.Failed);

            bool finished;
            int exitCode = -1;
            try
            {
                child.CloseInput();
                lock (gate)
                {
                    check = child;
                    if (disposed) child.Stop();
                }
                finished = child.WaitForExit(limit - clock.Elapsed) && child.WaitForOutput(limit - clock.Elapsed);
                if (finished) exitCode = child.ExitCode;
            }
            finally
            {
                lock (gate) check = null;
                child.Stop();
                child.Dispose();
            }

            lock (gate) if (disposed) return Without(CheckOutcome.Failed);
            if (!finished) return Without(CheckOutcome.TimedOut);
            if (child.Output == null || exitCode != 0) return Without(CheckOutcome.Failed);
            return ReportReader.Read(child.Output, DateTime.UtcNow);
        }

        public void StartSignIn()
        {
            lock (gate)
            {
                if (disposed) return;
                int number = ++signInNumber;
                if (signIn != null) signIn.Stop();
                signIn = null;

                // Starting a program can take a moment, and the caller is the widget's own window.
                var thread = new Thread(delegate() { RunSignIn(number); });
                thread.IsBackground = true;
                thread.Start();
                signInThreads++;
            }
        }

        private void RunSignIn(int number)
        {
            bool endedByItself = false;
            Child child = null;
            try
            {
                // Nothing of the output is kept: it may hold a sign-in address.
                // The sign-in may open the owner's browser, which must never be closed with it.
                child = TryStart(SignInArguments, 0, false);
                if (child == null) return;
                lock (gate)
                {
                    if (number == signInNumber) signIn = child;
                    else child.Stop();
                }
                child.WaitForExit(Timeout.InfiniteTimeSpan);
                lock (gate)
                {
                    endedByItself = number == signInNumber;
                    if (endedByItself) signIn = null;
                }
            }
            finally
            {
                if (child != null) child.Dispose();
                lock (gate)
                {
                    signInThreads--;
                    Monitor.PulseAll(gate);
                }
            }

            // Cleaning up takes a moment, in which a newer sign-in or Dispose may have come.
            // The event is raised outside the lock, so its handler can't block the runner.
            lock (gate) if (number != signInNumber) endedByItself = false;
            Action finished = SignInFinished;
            if (endedByItself && finished != null) finished();
        }

        public void Dispose()
        {
            Stopwatch clock = Stopwatch.StartNew();
            lock (gate)
            {
                disposed = true;
                signInNumber++;
                if (check != null) check.Stop();
                if (signIn != null) signIn.Stop();
                signIn = null;

                // Both threads clean up after themselves. Give them a moment, but never hold up quitting.
                while (checking || signInThreads > 0)
                {
                    int left = 1500 - (int)clock.ElapsedMilliseconds;
                    if (left <= 0) break;
                    Monitor.Wait(gate, left);
                }
            }
        }

        private bool IsTooOld()
        {
            try
            {
                FileVersionInfo file = FileVersionInfo.GetVersionInfo(program);
                Version readable;
                if (!Version.TryParse(file.FileVersion, out readable)) return false;
                var version = new Version(file.FileMajorPart, file.FileMinorPart, file.FileBuildPart);
                return version != new Version(0, 0, 0) && version < OldestVersion;
            }
            catch (Exception) { return false; }   // no readable version: the check itself will tell
        }

        // Null when the program can't be started, whatever the reason.
        private Child TryStart(string arguments, int mostCharacters, bool holdChildren)
        {
            try
            {
                Directory.CreateDirectory(workFolder);
                var start = new ProcessStartInfo(program, arguments);
                start.WorkingDirectory = workFolder;
                start.UseShellExecute = false;
                start.CreateNoWindow = true;
                start.RedirectStandardInput = true;
                start.RedirectStandardOutput = true;
                start.RedirectStandardError = true;
                start.StandardOutputEncoding = new UTF8Encoding(false);
                start.StandardErrorEncoding = new UTF8Encoding(false);
                SetEnvironment(start);
                return new Child(start, mostCharacters, holdChildren);
            }
            catch (Exception) { return null; }
        }

        // Changes only the copy that the new process gets.
        private void SetEnvironment(ProcessStartInfo start)
        {
            foreach (string name in new ArrayList(start.EnvironmentVariables.Keys))
            {
                if (name.StartsWith("CLAUDE", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("ANTHROPIC", StringComparison.OrdinalIgnoreCase)
                    || Array.Exists(UnsafeVariables, name.ToUpperInvariant().Equals))
                    start.EnvironmentVariables.Remove(name);
            }
            start.EnvironmentVariables["CLAUDE_CONFIG_DIR"] = profileFolder;
            start.EnvironmentVariables["DISABLE_TELEMETRY"] = "1";
            start.EnvironmentVariables["DISABLE_ERROR_REPORTING"] = "1";
            start.EnvironmentVariables["DISABLE_AUTOUPDATER"] = "1";
            start.EnvironmentVariables["DISABLE_FEEDBACK_COMMAND"] = "1";
        }

        private static CheckResult Without(CheckOutcome outcome)
        {
            return new CheckResult { Outcome = outcome };
        }

        // One started program, its Windows job, and the two threads that read what it writes.
        // Only Stop may be called from another thread.
        private sealed class Child : IDisposable
        {
            private readonly object stopGate = new object();
            private readonly Process process;
            private readonly Job job;               // null when Windows refused
            private readonly Pipe output, errors;
            private bool closed;

            public Child(ProcessStartInfo start, int mostCharacters, bool holdChildren)
            {
                process = Process.Start(start);
                job = Job.TryMake(process, holdChildren);
                output = new Pipe(process.StandardOutput, mostCharacters, Stop);
                errors = new Pipe(process.StandardError, 0, null);
            }

            public int ExitCode { get { return process.ExitCode; } }
            public string Output { get { return output.Text; } }

            public void CloseInput()
            {
                try { process.StandardInput.Close(); }
                catch (IOException) { }             // it has ended already
            }

            public bool WaitForExit(TimeSpan time)
            {
                return process.WaitForExit(Milliseconds(time));
            }

            public bool WaitForOutput(TimeSpan time)
            {
                return output.Wait(Milliseconds(time));
            }

            private static int Milliseconds(TimeSpan time)
            {
                if (time == Timeout.InfiniteTimeSpan) return Timeout.Infinite;
                return (int)Math.Max(0, Math.Min(int.MaxValue, time.TotalMilliseconds));
            }

            // Ends the program, and what it started if the job holds that too.
            public void Stop()
            {
                lock (stopGate)
                {
                    if (closed) return;
                    if (job != null) { job.End(); return; }
                    try { process.Kill(); }
                    catch (InvalidOperationException) { }                 // it has ended already
                    catch (System.ComponentModel.Win32Exception) { }      // it is ending now
                }
            }

            public void Dispose()
            {
                process.WaitForExit(1000);
                output.Dispose();
                errors.Dispose();
                try { process.StandardInput.Close(); }
                catch (IOException) { }
                lock (stopGate)
                {
                    closed = true;
                    if (job != null) job.Dispose();
                    process.Dispose();
                }
            }
        }

        // Reads one output to its end on its own thread, so the program can never block on it.
        private sealed class Pipe : IDisposable
        {
            private readonly StreamReader reader;
            private readonly SafeFileHandle handle;
            private readonly Thread thread;
            private readonly int most;              // 0: throw everything away
            private readonly Action tooMuch;
            private string text;

            public Pipe(StreamReader reader, int most, Action tooMuch)
            {
                this.reader = reader;
                this.most = most;
                this.tooMuch = tooMuch;
                handle = ((FileStream)reader.BaseStream).SafeFileHandle;
                thread = new Thread(ReadAll);
                thread.IsBackground = true;
                thread.Start();
            }

            // Null when nothing was kept, there was too much, or reading failed.
            public string Text { get { return text; } }

            public bool Wait(int milliseconds) { return thread.Join(milliseconds); }

            private void ReadAll()
            {
                var kept = new StringBuilder();
                var block = new char[4096];
                try
                {
                    int count;
                    while ((count = reader.Read(block, 0, block.Length)) > 0)
                    {
                        if (most == 0) continue;
                        if (kept.Length + count > most) { tooMuch(); return; }
                        kept.Append(block, 0, count);
                    }
                    if (most > 0) text = kept.ToString();
                }
                catch (Exception) { }               // reading was cut off, so there is no text
            }

            // A program that outlives the job could hold the other end open, so a waiting read is cut off.
            public void Dispose()
            {
                for (int i = 0; i < 20 && !thread.Join(25); i++) CancelIoEx(handle, IntPtr.Zero);
                reader.Dispose();
            }

            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool CancelIoEx(SafeFileHandle file, IntPtr overlapped);
        }

        // A Windows job. When its last handle closes, even by a crash, Windows ends what is in it.
        private sealed class Job : SafeHandleZeroOrMinusOneIsInvalid
        {
            private const int ExtendedLimits = 9;
            private const uint KillOnClose = 0x2000;
            private const uint ChildrenStayOut = 0x1000;   // JOB_OBJECT_LIMIT_SILENT_BREAKAWAY_OK

            private Job() : base(true) { }

            public static Job TryMake(Process process, bool holdChildren)
            {
                Job job = CreateJobObject(IntPtr.Zero, null);
                if (!job.IsInvalid && job.SetFlags(holdChildren ? KillOnClose : KillOnClose | ChildrenStayOut)
                    && AssignProcessToJobObject(job, process.Handle)) return job;
                job.Dispose();
                return null;
            }

            public void End() { TerminateJobObject(this, 1); }

            private bool SetFlags(uint flags)
            {
                var limits = new JobLimits { Flags = flags };
                return SetInformationJobObject(this, ExtendedLimits, ref limits, Marshal.SizeOf(typeof(JobLimits)));
            }

            protected override bool ReleaseHandle() { return CloseHandle(handle); }

            // JOBOBJECT_EXTENDED_LIMIT_INFORMATION for 64-bit Windows. Only the flags are used.
            [StructLayout(LayoutKind.Explicit, Size = 144)]
            private struct JobLimits
            {
                [FieldOffset(16)] public uint Flags;
            }

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            private static extern Job CreateJobObject(IntPtr security, string name);
            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool SetInformationJobObject(Job job, int kind, ref JobLimits limits, int size);
            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool AssignProcessToJobObject(Job job, IntPtr process);
            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool TerminateJobObject(Job job, uint exitCode);
            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool CloseHandle(IntPtr handle);
        }
    }
}
