// Tests for F18, Start with Windows. Every test works in its own new folder under the temp folder, through the
// internal constructor. The real Startup folder is never written to. All names are made up.
//
// Shortcuts are written and read here through Windows' own shell, late bound, independently of the code.
// It is Shell.Application and not WScript.Shell: WScript.Shell turns letters outside the ANSI code page into "?".

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace Campfire.Tests
{
    public static class F18StartWithWindowsTests
    {
        private const string Name = "Claude Campfire.lnk";

        // ---- on and off

        public static void OffAtFirstAndAskingWritesNothing()
        {
            InNewFolder(f =>
            {
                string before = Snapshot(f.Root);
                var start = f.New();
                Check.True(!start.IsOn, "IsOn without a shortcut");
                Check.Equal(before, Snapshot(f.Root), "files after constructing and asking");
            });
        }

        public static void OnTwiceMakesOneShortcutAsAgreed()
        {
            InNewFolder(f =>
            {
                string others = Snapshot(f.Root);
                string current = Snapshot(Environment.CurrentDirectory, false);
                var start = f.New();
                for (int i = 1; i <= 2; i++)
                {
                    Check.True(start.TurnOn(), "TurnOn " + i);
                    Check.True(start.IsOn, "IsOn after TurnOn " + i);
                    CheckOurs(f.Link, f.Program);
                    Check.Equal(others, Snapshot(f.Root, true, f.Link), "everything but the shortcut");
                    Check.Equal(1, Directory.GetFiles(f.Startup).Length, "files in the Startup folder");
                }
                Check.True(f.New().IsOn, "IsOn in a new object");
                Check.Equal(current, Snapshot(Environment.CurrentDirectory, false), "the current folder");
            });
        }

        public static void OffTwiceLeavesNoShortcut()
        {
            InNewFolder(f =>
            {
                string others = Snapshot(f.Root);
                var start = f.New();
                Check.True(start.TurnOff(), "TurnOff when never on");
                Check.True(start.TurnOn(), "TurnOn");
                for (int i = 1; i <= 2; i++)
                {
                    Check.True(start.TurnOff(), "TurnOff " + i);
                    Check.True(!File.Exists(f.Link), "shortcut gone");
                    Check.True(!start.IsOn, "IsOn after TurnOff " + i);
                    Check.Equal(others, Snapshot(f.Root), "files after TurnOff");
                }
            });
        }

        public static void IsOnReadsTheShortcutEveryTime()
        {
            InNewFolder(f =>
            {
                var start = f.New();
                Check.True(!start.IsOn, "before");
                Write(f.Link, f.Program);
                Check.True(start.IsOn, "made by someone else, pointing here");
                File.Delete(f.Link);
                Write(f.Link, f.Other);
                Check.True(!start.IsOn, "now another program");
                File.Delete(f.Link);
                Check.True(!start.IsOn, "deleted");
            });
        }

        public static void TargetIsComparedWithoutCase()
        {
            InNewFolder(f =>
            {
                // The shell puts the file system's own case into a shortcut, so the capitals go to the program.
                Write(f.Link, f.Program);
                Check.True(new StartWithWindows(f.Startup, f.Program.ToUpperInvariant()).IsOn, "same path in capitals");
            });
        }

        // ---- shortcuts that are not ours, or cannot be used

        public static void AnotherProgramsShortcutIsNotOnAndTurnOnReplacesIt()
        {
            InNewFolder(f =>
            {
                Write(f.Link, f.Other);
                var start = f.New();
                Check.True(!start.IsOn, "another program");
                Check.True(start.TurnOn(), "TurnOn");
                Check.True(start.IsOn, "IsOn after TurnOn");
                CheckOurs(f.Link, f.Program);
            });
        }

        public static void TurnOffDeletesAnotherProgramsShortcutOfThatName()
        {
            InNewFolder(f =>
            {
                Write(f.Link, f.Other);
                Check.True(f.New().TurnOff(), "TurnOff");
                Check.True(!File.Exists(f.Link), "gone");
                Check.True(File.Exists(f.Other), "the other program itself stays");
            });
        }

        public static void BrokenFileIsNotOnAndCanBeReplacedOrDeleted()
        {
            foreach (byte[] junk in new byte[][] { new byte[0], Encoding.ASCII.GetBytes("not a shortcut") })
            {
                byte[] bytes = junk;
                InNewFolder(f =>
                {
                    File.WriteAllBytes(f.Link, bytes);
                    var start = f.New();
                    Check.True(!start.IsOn, "IsOn, broken");
                    start.Repair();
                    Check.Equal(Convert.ToBase64String(bytes), Text(f.Link), "Repair on a broken file");
                    Check.True(start.TurnOn(), "TurnOn over a broken file");
                    CheckOurs(f.Link, f.Program);
                    File.WriteAllBytes(f.Link, bytes);
                    Check.True(start.TurnOff(), "TurnOff a broken file");
                    Check.True(!File.Exists(f.Link), "gone");
                });
            }
        }

        public static void ReadOnlyShortcutGivesTrueAnswersAndNoException()
        {
            InNewFolder(f =>
            {
                var start = f.New();
                Write(f.Link, f.Other);
                File.SetAttributes(f.Link, FileAttributes.ReadOnly);
                bool on = start.TurnOn();
                Check.Equal(on, start.IsOn, "TurnOn's answer and IsOn, read-only");
                File.SetAttributes(f.Link, FileAttributes.Normal);      // the shell cannot read a read-only shortcut
                if (!on) Check.True(Same(f.Other, Read(f.Link, "Path")), "failed TurnOn left the target");

                File.SetAttributes(f.Link, FileAttributes.ReadOnly);
                bool off = start.TurnOff();
                Check.Equal(off, !File.Exists(f.Link), "TurnOff's answer and the file, read-only");

                string old = Path.Combine(f.Root, "gone", "ClaudeCampfire.exe");
                if (File.Exists(f.Link)) File.SetAttributes(f.Link, FileAttributes.Normal);
                File.Delete(f.Link);
                Write(f.Link, old);
                File.SetAttributes(f.Link, FileAttributes.ReadOnly);
                start.Repair();
                File.SetAttributes(f.Link, FileAttributes.Normal);
                string target = Read(f.Link, "Path");
                Check.True(Same(old, target) || Same(f.Program, target), "Repair, read-only: " + target);
            });
        }

        public static void LockedShortcutGivesFalseAndStaysAsItWas()
        {
            InNewFolder(f =>
            {
                var start = f.New();
                Write(f.Link, Path.Combine(f.Root, "gone", "ClaudeCampfire.exe"));
                string before = Text(f.Link);
                using (new FileStream(f.Link, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Check.True(!start.IsOn, "IsOn, cannot be read");
                    Check.True(!start.TurnOn(), "TurnOn, locked");
                    Check.True(!start.TurnOff(), "TurnOff, locked");
                    start.Repair();
                }
                Check.Equal(before, Text(f.Link), "locked shortcut");
                using (new FileStream(f.Link, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    Check.True(!start.TurnOn(), "TurnOn, cannot be written");
                    start.Repair();
                }
                Check.Equal(before, Text(f.Link), "shortcut that could not be written");
            });
        }

        public static void FolderWithTheShortcutsNameGivesFalse()
        {
            InNewFolder(f =>
            {
                Directory.CreateDirectory(f.Link);
                var start = f.New();
                Check.True(!start.IsOn, "IsOn");
                Check.True(!start.TurnOn(), "TurnOn");
                start.Repair();
                start.TurnOff();
                Check.True(Directory.Exists(f.Link), "the folder stays");
                Check.Equal(0, Directory.GetFileSystemEntries(f.Link).Length, "nothing put in it");
            });
        }

        public static void MissingStartupFolderIsNeverMade()
        {
            InNewFolder(f =>
            {
                Directory.Delete(f.Startup);
                string before = Snapshot(f.Root);
                foreach (string folder in new string[] { f.Startup, Path.Combine(f.Startup, "deeper") })
                {
                    var start = new StartWithWindows(folder, f.Program);
                    Check.True(!start.IsOn, "IsOn");
                    Check.True(!start.TurnOn(), "TurnOn");
                    start.Repair();
                    Check.True(start.TurnOff(), "TurnOff");
                    Check.True(!Directory.Exists(f.Startup), "Startup folder not made");
                    Check.Equal(before, Snapshot(f.Root), "files");
                }
            });
        }

        public static void OtherFilesInTheStartupFolderAreNeverTouched()
        {
            InNewFolder(f =>
            {
                string missing = Path.Combine(f.Root, "gone", "ClaudeCampfire.exe");
                Write(Path.Combine(f.Startup, "Other.lnk"), missing);
                Write(Path.Combine(f.Startup, "Claude Campfire (2).lnk"), missing);
                File.WriteAllText(Path.Combine(f.Startup, "Claude Campfire.lnk.bak"), "made up");
                File.WriteAllText(Path.Combine(f.Startup, "notes.txt"), "made up");
                Directory.CreateDirectory(Path.Combine(f.Startup, "sub"));
                Write(Path.Combine(f.Startup, "sub", Name), missing);
                string before = Snapshot(f.Root);
                var start = f.New();
                start.Repair();
                Check.Equal(before, Snapshot(f.Root), "Repair without our shortcut");
                Check.True(!start.IsOn, "IsOn");
                Check.True(start.TurnOn(), "TurnOn");
                Check.Equal(before, Snapshot(f.Root, true, f.Link), "after TurnOn");
                start.Repair();
                Check.True(start.TurnOff(), "TurnOff");
                Check.Equal(before, Snapshot(f.Root), "after TurnOff");
            });
        }

        // ---- Repair

        public static void RepairFollowsAMovedProgram()
        {
            InNewFolder(f =>
            {
                string old = Path.Combine(f.Root, "old é न place", "ClaudeCampfire.exe");
                Write(f.Link, old);
                string others = Snapshot(f.Root, true, f.Link);
                var start = f.New();
                Check.True(!start.IsOn, "IsOn before Repair");
                start.Repair();
                CheckOurs(f.Link, f.Program);
                Check.True(start.IsOn, "IsOn after Repair");
                Check.Equal(others, Snapshot(f.Root, true, f.Link), "nothing else written");
                Check.True(!Directory.Exists(Path.GetDirectoryName(old)), "old folder not made");
            });
        }

        public static void RepairKnowsTheNameWithoutCase()
        {
            InNewFolder(f =>
            {
                Write(f.Link, Path.Combine(f.Root, "gone", "CLAUDECAMPFIRE.EXE"));
                f.New().Repair();
                Check.True(Same(f.Program, Read(f.Link, "Path")), "repaired");
            });
        }

        public static void RepairLeavesAProgramThatDidNotMove()
        {
            InNewFolder(f => RepairChangesNothing(f, f.Program, f.Program));
        }

        public static void RepairLeavesTheShortcutWhenBothCopiesExist()
        {
            InNewFolder(f =>
            {
                string first = f.MakeProgram(Path.Combine(f.Root, "first copy"), "ClaudeCampfire.exe");
                RepairChangesNothing(f, first, f.Program);
            });
        }

        public static void RepairLeavesOtherPrograms()
        {
            foreach (string name in new string[] { "Other.exe", "MyClaudeCampfire.exe", "ClaudeCampfire.exe.old", "ClaudeCampfire.bat" })
            {
                string file = name;
                InNewFolder(f => RepairChangesNothing(f, Path.Combine(f.Root, "gone", file), f.Program));
            }
            InNewFolder(f => RepairChangesNothing(f, f.Other, f.Program));
        }

        public static void RepairNeedsThisProgramToExist()
        {
            InNewFolder(f => RepairChangesNothing(f, Path.Combine(f.Root, "gone", "ClaudeCampfire.exe"),
                Path.Combine(f.Root, "nowhere", "ClaudeCampfire.exe")));
        }

        public static void RepairNeverTurnsTheOptionOn()
        {
            InNewFolder(f =>
            {
                string before = Snapshot(f.Root);
                var start = f.New();
                start.Repair();
                start.Repair();
                Check.True(!start.IsOn, "IsOn");
                Check.Equal(before, Snapshot(f.Root), "files");
            });
        }

        // ---- the real constructor (only asked, never changed) and the source

        public static void TheTestProgramIsNotOnForTheRealUser()
        {
            Check.True(!new StartWithWindows().IsOn, "IsOn of the public constructor in the test program");
        }

        public static void TheSourceUsesNoRegistryAndNoScheduledTask()
        {
            string source = Path.GetFullPath(Path.Combine(TestRunner.SamplesFolder, "..", "..", "src", "Core",
                "StartWithWindows.cs"));
            Check.True(File.Exists(source), "source not found: " + source);
            string text = File.ReadAllText(source);
            foreach (string word in new string[] { "Registry", "schtasks" })
                Check.True(text.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0, "the source mentions " + word);
        }

        // ---- helpers

        private sealed class Folders
        {
            public string Root, Startup, Program, Other;

            public string Link { get { return Path.Combine(Startup, Name); } }

            public StartWithWindows New() { return new StartWithWindows(Startup, Program); }

            public string MakeProgram(string folder, string name)
            {
                Directory.CreateDirectory(folder);
                string program = Path.Combine(folder, name);
                File.WriteAllText(program, "not a real program");
                return program;
            }
        }

        private static void InNewFolder(Action<Folders> test)
        {
            var f = new Folders();
            f.Root = Path.Combine(Path.GetTempPath(), "campfire-f18-" + Guid.NewGuid().ToString("N"));
            try
            {
                f.Startup = Path.Combine(f.Root, "Start up é न");
                Directory.CreateDirectory(f.Startup);
                f.Program = f.MakeProgram(Path.Combine(f.Root, "My programs é न", "camp fire"), "ClaudeCampfire.exe");
                f.Other = f.MakeProgram(Path.Combine(f.Root, "another one"), "Other.exe");
                test(f);
            }
            finally
            {
                if (Directory.Exists(f.Root))
                {
                    foreach (string file in Directory.GetFiles(f.Root, "*", SearchOption.AllDirectories))
                        File.SetAttributes(file, FileAttributes.Normal);
                    Directory.Delete(f.Root, true);
                }
            }
        }

        private static void RepairChangesNothing(Folders f, string target, string program)
        {
            Write(f.Link, target);
            string before = Snapshot(f.Root);
            new StartWithWindows(f.Startup, program).Repair();
            Check.Equal(before, Snapshot(f.Root), "files after Repair, shortcut to " + target);
        }

        private static void CheckOurs(string link, string program)
        {
            Check.True(File.Exists(link), "shortcut exists");
            string target = Read(link, "Path");
            Check.True(Same(program, target), "target: " + target);
            Check.Equal("", Read(link, "Arguments"), "arguments");
            string folder = Read(link, "WorkingDirectory");
            Check.True(Same(Path.GetDirectoryName(program), folder), "working folder: " + folder);
            Check.Equal("Claude Campfire", Read(link, "Description"), "description");
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>A shortcut with arguments and a description that are not ours, so overwriting it shows.</summary>
        private static void Write(string link, string target)
        {
            File.WriteAllBytes(link, new byte[0]);
            object shortcut = Shortcut(link);
            Set(shortcut, "Path", target);
            Set(shortcut, "Arguments", "--made-up");
            Set(shortcut, "WorkingDirectory", Path.GetPathRoot(target));
            Set(shortcut, "Description", "made up");
            shortcut.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, new object[0]);
        }

        private static string Read(string link, string property)
        {
            object shortcut = Shortcut(link);
            return (string)shortcut.GetType().InvokeMember(property, BindingFlags.GetProperty, null, shortcut, null);
        }

        private static void Set(object shortcut, string property, string value)
        {
            shortcut.GetType().InvokeMember(property, BindingFlags.SetProperty, null, shortcut, new object[] { value });
        }

        private static object Shortcut(string link)
        {
            object shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            object folder = Call(shell, "NameSpace", Path.GetDirectoryName(link));
            object item = Call(folder, "ParseName", Path.GetFileName(link));
            return item.GetType().InvokeMember("GetLink", BindingFlags.GetProperty, null, item, null);
        }

        private static object Call(object target, string method, string argument)
        {
            return target.GetType().InvokeMember(method, BindingFlags.InvokeMethod, null, target, new object[] { argument });
        }

        private static string Text(string file) { return Convert.ToBase64String(File.ReadAllBytes(file)); }

        /// <summary>Every folder and file with its bytes, except one file.</summary>
        private static string Snapshot(string root, bool deep = true, string except = null)
        {
            var option = deep ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            var lines = new List<string>();
            foreach (string folder in Directory.GetDirectories(root, "*", option)) lines.Add(folder + "\\");
            foreach (string file in Directory.GetFiles(root, "*", option))
                if (file != except) lines.Add(deep ? file + "=" + Text(file) : file);
            lines.Sort(StringComparer.Ordinal);
            return string.Join("|", lines.ToArray());
        }
    }
}
