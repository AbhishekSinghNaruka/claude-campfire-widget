using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Campfire.FakeClaude
{
    /// <summary>
    /// A stand-in for claude.exe. The F11 tests build it at run time and put it alone in a folder. It never uses
    /// the internet. What it does stands in check.txt or signin.txt next to it, one key=value on each line:
    ///   child=holds|quiet   start a second copy that keeps the output open, or one that doesn't
    ///   err=N               write N bytes of error output
    ///   fill=N              write one line of N two-byte characters
    ///   out=file            write this file's bytes
    ///   hold=N              then wait N milliseconds, or until told to end with -1
    ///   exit=N              the exit code
    /// It leaves files there too: alive-KIND-ID exists exactly as long as the process does, run-KIND-ID.txt says
    /// how it was started, and finished-KIND-ID.txt when it was done. A file named "stop" ends every copy,
    /// "end-signin" ends a sign-in, and no copy lives longer than 20 seconds.
    /// Started with "widget", it plays the widget instead: it uses the real ClaudeRunner from the test program.
    /// </summary>
    internal static class FakeClaudeProgram
    {
        public const string Secret = "F11-MADE-UP-SECRET";
        private const int LongestLife = 20000;

        // Settings that must go or stay. The owner's own values are never written down.
        private static readonly string[] Watched =
            { "NODE_OPTIONS", "BUN_OPTIONS", "NODE_TLS_REJECT_UNAUTHORIZED", "HTTPS_PROXY", "NODE_EXTRA_CA_CERTS" };

        private static readonly Stopwatch Life = Stopwatch.StartNew();
        private static string folder;
        private static string kind;

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetConsoleWindow();

        [DllImport("kernel32.dll")]
        private static extern uint GetConsoleProcessList(uint[] ids, uint size);

        private static int Main(string[] args)
        {
            string first = args.Length == 0 ? "" : args[0];
            if (first == "warm") return 0;
            folder = AppDomain.CurrentDomain.BaseDirectory;
            kind = first == "auth" ? "signin" : first == "child" || first == "other" || first == "widget" ? first : "check";
            string id = kind + "-" + Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture);

            // Windows can give a later copy the same number, so its files need a name of their own.
            string unique = "-" + Guid.NewGuid().ToString("N") + ".txt";

            // Windows deletes this file when the process ends, however it ends.
            using (new FileStream(Path.Combine(folder, "alive-" + id), FileMode.Create, FileAccess.Write,
                FileShare.ReadWrite | FileShare.Delete, 16, FileOptions.DeleteOnClose))
            {
                if (kind == "child" || kind == "other") { Hold(-1); return 0; }

                if (kind == "widget") { PlayWidget(args); return 0; }

                Dictionary<string, string> plan = ReadPlan();
                string child = plan.ContainsKey("child") ? StartChild(plan["child"] == "quiet") : "";
                WriteWhole("run-" + id + unique, Describe(args) + "child=" + child + "\n");

                Stream error = Console.OpenStandardError();
                byte[] noise = Encoding.ASCII.GetBytes(Secret + "\n");
                for (int sent = 0; sent < Number(plan, "err"); sent += noise.Length) error.Write(noise, 0, noise.Length);
                error.Flush();

                Stream output = Console.OpenStandardOutput();
                int fill = Number(plan, "fill");
                if (fill > 0) Send(output, Encoding.UTF8.GetBytes(new string('\u00E9', fill) + "\n"));
                if (plan.ContainsKey("out")) Send(output, File.ReadAllBytes(plan["out"]));

                Hold(Number(plan, "hold"));
                WriteWhole("finished-" + id + unique, DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture));
                return Number(plan, "exit");
            }
        }

        private static Dictionary<string, string> ReadPlan()
        {
            var plan = new Dictionary<string, string>();
            string file = Path.Combine(folder, kind + ".txt");
            if (!File.Exists(file)) return plan;
            foreach (string line in File.ReadAllLines(file))
            {
                int split = line.IndexOf('=');
                if (split > 0) plan[line.Substring(0, split)] = line.Substring(split + 1);
            }
            return plan;
        }

        private static int Number(Dictionary<string, string> plan, string key)
        {
            return plan.ContainsKey(key) ? int.Parse(plan[key], CultureInfo.InvariantCulture) : 0;
        }

        private static void Send(Stream output, byte[] bytes)
        {
            output.Write(bytes, 0, bytes.Length);
            output.Flush();
        }

        private static void Hold(int milliseconds)
        {
            var held = Stopwatch.StartNew();
            while (Life.ElapsedMilliseconds < LongestLife && (milliseconds < 0 || held.ElapsedMilliseconds < milliseconds))
            {
                if (File.Exists(Path.Combine(folder, "stop"))) return;
                if (kind == "signin" && File.Exists(Path.Combine(folder, "end-signin"))) return;
                Thread.Sleep(20);
            }
        }

        // Without the shell, the copy inherits this program's output and keeps it open. With it, it doesn't.
        private static string StartChild(bool quiet)
        {
            var start = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "child");
            start.UseShellExecute = quiet;
            start.CreateNoWindow = true;
            start.WindowStyle = ProcessWindowStyle.Hidden;
            using (Process child = Process.Start(start))
            {
                string id = child.Id.ToString(CultureInfo.InvariantCulture);
                while (!File.Exists(Path.Combine(folder, "alive-child-" + id)) && Life.ElapsedMilliseconds < LongestLife)
                    Thread.Sleep(10);
                return id;
            }
        }

        // widget, the test program, then the program, profile folder and work folder for ClaudeRunner.
        private static void PlayWidget(string[] args)
        {
            Type type = Assembly.LoadFrom(args[1]).GetType("Campfire.ClaudeRunner", true);
            object runner = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { args[2], args[3], args[4], TimeSpan.FromSeconds(30) }, CultureInfo.InvariantCulture);
            type.GetMethod("StartSignIn").Invoke(runner, null);
            var check = new Thread(delegate() { type.GetMethod("Check").Invoke(runner, null); });
            check.IsBackground = true;
            check.Start();
            Hold(-1);
            GC.KeepAlive(runner);
        }

        private static string Describe(string[] args)
        {
            var text = new StringBuilder();
            foreach (string arg in args)
                text.Append("arg=").Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(arg))).Append('\n');
            text.Append("folder=").Append(Environment.CurrentDirectory).Append('\n');
            text.Append("window=").Append(HasItsOwnHiddenConsole() ? "none" : "console").Append('\n');
            text.Append("input=").Append(InputIsClosed() ? "closed" : "open").Append('\n');

            // Only the names that matter. An unexpected value could be a real one, so it is never written down.
            foreach (DictionaryEntry variable in Environment.GetEnvironmentVariables())
            {
                string name = ((string)variable.Key).ToUpperInvariant();
                bool expected = name == "CLAUDE_CONFIG_DIR" || name.StartsWith("DISABLE_") || name.Contains("F11TEST");
                if (Array.IndexOf(Watched, name) >= 0)
                    expected = ((string)variable.Value).StartsWith("made-up");
                if (expected || Array.IndexOf(Watched, name) >= 0 || name.StartsWith("CLAUDE") || name.StartsWith("ANTHROPIC"))
                    text.Append("env=").Append(name).Append('=').Append(expected ? variable.Value : "(hidden)").Append('\n');
            }
            return text.ToString();
        }

        // Started with "no window", a program is alone in a console that has no window. Without it, it gets a window
        // or shares the console of the program that started it, which may be hidden while the tests run.
        private static bool HasItsOwnHiddenConsole()
        {
            return GetConsoleWindow() == IntPtr.Zero && GetConsoleProcessList(new uint[4], 4) <= 1;
        }

        private static bool InputIsClosed()
        {
            bool closed = false;
            var reader = new Thread(delegate()
            {
                try { closed = OnlyAMarkBeforeTheEnd(Console.OpenStandardInput()); }
                catch (IOException) { closed = true; }
            });
            reader.IsBackground = true;
            reader.Start();
            reader.Join(kind == "signin" ? 400 : 1000);
            return closed;
        }

        // .NET may send the UTF-8 mark (EF BB BF) when it closes the input. Anything else is real input.
        private static bool OnlyAMarkBeforeTheEnd(Stream input)
        {
            int next;
            while ((next = input.ReadByte()) >= 0)
                if (next != 0xEF && next != 0xBB && next != 0xBF) return false;
            return true;
        }

        // Written under another name first, so that a test never reads half a file.
        private static void WriteWhole(string name, string text)
        {
            string file = Path.Combine(folder, name);
            File.WriteAllText(file + ".part", text);
            File.Move(file + ".part", file);
        }
    }
}
