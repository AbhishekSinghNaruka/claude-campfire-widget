using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Campfire.FakeClaude;

namespace Campfire.Tests
{
    /// <summary>
    /// F11: Claude Code is started exactly as agreed, and nothing the widget started is left behind.
    /// Every test uses a stand-in program (tests/FakeClaude) in its own temporary folder, never the real one.
    /// </summary>
    public static class F11ClaudeRunnerTests
    {
        private const string CheckArguments = "-p|/usage|--output-format|stream-json|--verbose|--safe-mode|" +
            "--strict-mcp-config|--tools||--no-session-persistence|--max-budget-usd|0.01";
        private const string SignInArguments = "auth|login|--claudeai";
        private const string Current = "2.1.355.0";
        private const int Soon = 5000;           // the longest wait for something that should happen
        private const int Settle = 200;          // how long to watch for something that should not happen

        private static readonly TimeSpan Limit = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan ShortLimit = TimeSpan.FromSeconds(1);

        // For Dispose: long enough that the limit can't be what ended the check.
        private static readonly TimeSpan LongLimit = TimeSpan.FromSeconds(30);

        // ---- The check: how it is started ----

        public static void CheckUsesExactlyTheAgreedArguments()
        {
            using (var box = new Box())
            {
                box.Plan("check", "out=" + Sample("f02-normal.jsonl"));
                Check.Equal(CheckOutcome.Ok, box.Runner.Check().Outcome, "outcome");
                Check.Equal(CheckArguments, box.OnlyRun("check").Arguments, "arguments");
            }
        }

        public static void CheckGetsACleanEnvironment()
        {
            using (var box = new Box()) CheckEnvironment(box, "check", delegate { box.Runner.Check(); });
        }

        public static void CheckRunsHiddenInTheWorkFolderWithItsInputClosed()
        {
            using (var box = new Box())
            {
                Check.True(!Directory.Exists(box.WorkFolder), "the work folder must be missing before this test");
                box.Runner.Check();
                Run run = box.OnlyRun("check");
                Check.Equal(box.WorkFolder.ToLowerInvariant(), run.Folder.ToLowerInvariant(), "work folder");
                Check.Equal("none", run.Window, "window");
                Check.Equal("closed", run.Input, "input");
                Check.Equal(0, Directory.GetFileSystemEntries(box.WorkFolder).Length, "files in the work folder");
                Check.True(!Directory.Exists(box.ProfileFolder), "the widget must not create the profile folder");
                box.Runner.Check();   // and again, now that the work folder exists
                Check.Equal(2, box.Runs("check").Count, "checks started");
            }
        }

        // ---- The check: reading the output ----

        public static void CheckReturnsTheReadingWithTheTimeAfterTheProgramEnded()
        {
            using (var box = new Box())
            {
                box.Plan("check", "out=" + Sample("f02-normal.jsonl"), "hold=300");
                CheckResult result = box.Runner.Check();
                DateTime after = DateTime.UtcNow;
                Check.Equal(CheckOutcome.Ok, result.Outcome, "outcome");
                Check.Equal(30.0, result.Reading.FiveHour.UsedPercent, "5-hour");
                Check.Equal(60.0, result.Reading.Weekly.UsedPercent, "weekly");
                Check.Equal(DateTimeKind.Utc, result.Reading.TakenAtUtc.Kind, "kind of time");
                Check.True(result.Reading.TakenAtUtc >= box.FinishedAt("check") && result.Reading.TakenAtUtc <= after,
                    "the time must be taken after the program ended");
            }
        }

        public static void OutputIsReadAsUtf8()
        {
            using (var box = new Box())
            {
                box.Plan("check", "out=" + Sample("f11-utf8.jsonl"));
                CheckResult result;
                Encoding old = Console.OutputEncoding;
                try
                {
                    SetConsoleEncoding(Encoding.GetEncoding(437));   // a UTF-8 console would hide a mistake
                    result = box.Runner.Check();
                }
                finally { SetConsoleEncoding(old); }
                Check.Equal(CheckOutcome.Ok, result.Outcome, "outcome");
                Check.Equal("Mod\u00E8le \u6A21\u578B \uD83D\uDD25", result.Reading.ModelWeekly.Single().Name, "name");
            }
        }

        public static void MuchErrorOutputDoesNotBlockTheCheck()
        {
            using (var box = new Box())
            {
                box.Plan("check", "err=1048576", "out=" + Sample("f02-normal.jsonl"));
                Check.Equal(CheckOutcome.Ok, box.Runner.Check().Outcome, "1 MB of errors");
                box.Plan("check", "err=1048576", "fill=1000000", "out=" + Sample("f02-normal.jsonl"));
                Check.Equal(CheckOutcome.Ok, box.Runner.Check().Outcome, "1 MB of errors and 2 MB of output");
            }
        }

        // ---- The check: results ----

        public static void MissingProgram()
        {
            using (var box = new Box())
            {
                File.Delete(box.Program);
                Check.Equal(CheckOutcome.ClaudeMissing, box.Runner.Check().Outcome, "no file");
                using (var runner = new ClaudeRunner(Path.Combine(box.Folder, "none", "claude.exe"),
                    box.ProfileFolder, box.WorkFolder, Limit))
                    Check.Equal(CheckOutcome.ClaudeMissing, runner.Check().Outcome, "no folder");
            }
        }

        public static void OldVersionsAreNeverStarted()
        {
            foreach (string version in new[] { "2.1.317.9999", "2.1.99.0", "2.0.999.0" })
                using (var box = new Box(version))
                {
                    Check.Equal(CheckOutcome.ClaudeTooOld, box.Runner.Check().Outcome, version);
                    Check.Equal(0, box.Runs("check").Count, version + " started");
                }
        }

        public static void NewEnoughVersionsAreStarted()
        {
            foreach (string version in new[] { "2.1.318.0", "2.1.1000.0", "3.0.0.0" })
                using (var box = new Box(version))
                {
                    box.Plan("check", "out=" + Sample("f02-normal.jsonl"));
                    Check.Equal(CheckOutcome.Ok, box.Runner.Check().Outcome, version);
                }
        }

        public static void AProgramWithoutAVersionIsStarted()
        {
            using (var box = new Box(""))
            {
                Check.True(string.IsNullOrEmpty(FileVersionInfo.GetVersionInfo(box.Program).FileVersion),
                    "the stand-in must have no version");
                box.Plan("check", "out=" + Sample("f02-normal.jsonl"));
                Check.Equal(CheckOutcome.Ok, box.Runner.Check().Outcome, "outcome");
            }
        }

        public static void AVersionThatIsTextOrZeroCountsAsNone()
        {
            foreach (string version in new[] { "made-up", "0.0.0.0" })
                using (var box = new Box(version))
                {
                    Check.Equal(version, FileVersionInfo.GetVersionInfo(box.Program).FileVersion, "the stand-in's version");
                    box.Plan("check", "out=" + Sample("f02-normal.jsonl"));
                    Check.Equal(CheckOutcome.Ok, box.Runner.Check().Outcome, version);
                }
        }

        public static void AProgramThatCannotStartIsFailed()
        {
            using (var box = new Box())
            {
                File.WriteAllText(box.Program, "This is not a program.");
                Check.Equal(CheckOutcome.Failed, box.Runner.Check().Outcome, "outcome");
                Check.Equal(CheckOutcome.Failed, box.Runner.Check().Outcome, "outcome of a second check");
            }
        }

        public static void AnyExitCodeOtherThanZeroIsFailed()
        {
            using (var box = new Box())
                foreach (string code in new[] { "1", "-1", "3" })
                {
                    box.Plan("check", "out=" + Sample("f02-normal.jsonl"), "exit=" + code);
                    CheckResult result = box.Runner.Check();
                    Check.Equal(CheckOutcome.Failed, result.Outcome, "exit code " + code);
                    Check.True(result.Reading == null, "no reading with exit code " + code);
                }
        }

        public static void OutputOverFiveMillionCharactersIsFailed()
        {
            using (var box = new Box())
            {
                box.Plan("check", "fill=5000001", "out=" + Sample("f02-normal.jsonl"));
                Check.Equal(CheckOutcome.Failed, box.Runner.Check().Outcome, "over 5 million");
                // Nearly 10 million bytes, but under 5 million characters.
                box.Plan("check", "fill=4900000", "out=" + Sample("f02-normal.jsonl"));
                Check.Equal(CheckOutcome.Ok, box.Runner.Check().Outcome, "under 5 million");
            }
        }

        public static void TooMuchOutputStopsTheProgram()
        {
            using (var box = new Box(Current, LongLimit))
            {
                box.Plan("check", "fill=5100000", "hold=-1");
                Check.Equal(CheckOutcome.Failed, new Background(box.Runner).Result().Outcome, "outcome");
                box.WaitUntilGone("check");
            }
        }

        public static void TheReportDecidesTheOtherResults()
        {
            using (var box = new Box())
            {
                Check.Equal(CheckOutcome.Failed, box.Runner.Check().Outcome, "no output");
                box.Plan("check", "out=" + Sample("f02-limits-null.jsonl"));
                Check.Equal(CheckOutcome.NoLimits, box.Runner.Check().Outcome, "no limits");
                box.Plan("check", "out=" + Sample("f02-changed-format.jsonl"));
                Check.Equal(CheckOutcome.ReportChanged, box.Runner.Check().Outcome, "changed format");
                box.Plan("check", "out=" + Sample("f11-no-sign-in.jsonl"));
                Check.Equal(CheckOutcome.SignInEnded, box.Runner.Check().Outcome, "no sign-in");
            }
        }

        // ---- Stopping only its own ----

        public static void ATimeoutStopsTheProgramAndItsChildAndNothingElse()
        {
            using (var box = new Box(Current, ShortLimit))
            using (Process other = box.StartOther())
            {
                // The whole report arrives in time, but the program doesn't end.
                box.Plan("check", "child=holds", "out=" + Sample("f02-normal.jsonl"), "hold=-1");
                var time = Stopwatch.StartNew();
                CheckResult result = box.Runner.Check();
                Check.Equal(CheckOutcome.TimedOut, result.Outcome, "outcome");
                Check.True(result.Reading == null, "no reading after a timeout");
                Check.True(time.ElapsedMilliseconds >= 900 && time.ElapsedMilliseconds < 3500,
                    "took " + time.ElapsedMilliseconds + " ms with a limit of 1000");
                Check.Equal(1, box.Runs("check").Count, "the program must have started its child");
                box.WaitUntilGone("check");
                box.WaitUntilGone("child");
                Check.True(!other.HasExited && box.Alive("other") == 1, "the test's own copy must still run");
            }
        }

        public static void AChildThatKeepsTheOutputOpenCountsForTheLimit()
        {
            using (var box = new Box())
            {
                // Most of the 2 seconds are gone when the program ends. Reading gets the rest, not 2 more.
                box.Plan("check", "child=holds", "out=" + Sample("f02-normal.jsonl"), "hold=1200");
                var time = Stopwatch.StartNew();
                Check.Equal(CheckOutcome.TimedOut, box.Runner.Check().Outcome, "outcome");
                Check.True(time.ElapsedMilliseconds < 3000, "took " + time.ElapsedMilliseconds + " ms");
                box.FinishedAt("check");   // the program itself did end
                box.WaitUntilGone("child");
            }
        }

        public static void ACrashOfTheWidgetEndsTheCheckButNotWhatASignInStarted()
        {
            using (var box = new Box())
            {
                box.Plan("check", "child=holds", "hold=-1");
                box.Plan("signin", "child=quiet", "hold=-1");
                using (Process widget = box.StartWidget())
                {
                    try
                    {
                        box.WaitForRuns("check", 1);
                        box.WaitForRuns("signin", 1);
                        Check.Equal(2, box.Alive("child"), "children before the crash");
                    }
                    finally { widget.Kill(); }
                    Check.True(widget.WaitForExit(Soon), "the stand-in widget must end");
                }
                box.WaitUntilGone("check");
                box.WaitUntilGone("signin");
                string browser = box.OnlyRun("signin").Child;
                WaitFor(delegate { return !box.ChildAlive(box.OnlyRun("check").Child); }, "the end of the check's child");
                Check.True(box.ChildAlive(browser), "what the sign-in started must live on");
                box.CheckChildSurvivesThenEndIt("a crash");
            }
        }

        public static void AGoodCheckLeavesNoChildBehind()
        {
            using (var box = new Box())
            {
                box.Plan("check", "child=quiet", "out=" + Sample("f02-normal.jsonl"));
                Check.Equal(CheckOutcome.Ok, box.Runner.Check().Outcome, "outcome");
                box.WaitUntilGone("check");
                box.WaitUntilGone("child");
            }
        }

        public static void ManyChecksLeaveNoHandlesOrThreads()
        {
            using (var box = new Box(Current, LongLimit))
            {
                box.Plan("check", "out=" + Sample("f02-normal.jsonl"));
                for (int i = 0; i < 5; i++) box.Runner.Check();
                int handles, threads, handlesAfter, threadsAfter;
                CountOwn(out handles, out threads);
                for (int i = 0; i < 30; i++) Check.Equal(CheckOutcome.Ok, box.Runner.Check().Outcome, "check " + i);
                CountOwn(out handlesAfter, out threadsAfter);
                Check.True(handlesAfter - handles < 20, "handles grew from " + handles + " to " + handlesAfter);
                Check.True(threadsAfter - threads < 10, "threads grew from " + threads + " to " + threadsAfter);
                Check.Equal(0, box.Alive("check"), "programs left");
            }
        }

        // ---- One at a time ----

        public static void ASecondCheckAtTheSameTimeIsRefused()
        {
            using (var box = new Box())
            {
                box.Plan("check", "out=" + Sample("f02-normal.jsonl"), "hold=600");
                var first = new Background(box.Runner);
                box.WaitForRuns("check", 1);
                bool refused = false;
                try { box.Runner.Check(); }
                catch (InvalidOperationException) { refused = true; }
                Check.True(refused, "the second check must throw InvalidOperationException");
                Check.Equal(CheckOutcome.Ok, first.Result().Outcome, "the first check");
                Check.Equal(1, box.Runs("check").Count, "programs started");
                Check.Equal(CheckOutcome.Ok, box.Runner.Check().Outcome, "a check afterwards");
            }
        }

        // ---- Sign-in ----

        public static void SignInIsStartedExactlyAsAgreed()
        {
            using (var box = new Box())
            {
                box.Plan("signin", "hold=-1");
                var time = Stopwatch.StartNew();
                box.Runner.StartSignIn();
                Check.True(time.ElapsedMilliseconds < 1500, "StartSignIn took " + time.ElapsedMilliseconds + " ms");
                box.WaitForRuns("signin", 1);
                Run run = box.OnlyRun("signin");
                Check.Equal(SignInArguments, run.Arguments, "arguments");
                Check.Equal(box.WorkFolder.ToLowerInvariant(), run.Folder.ToLowerInvariant(), "work folder");
                Check.Equal("none", run.Window, "window");
                Check.Equal("open", run.Input, "input");
                Check.True(!Directory.Exists(box.ProfileFolder), "the widget must not create the profile folder");
            }
        }

        public static void SignInGetsACleanEnvironment()
        {
            using (var box = new Box())
                CheckEnvironment(box, "signin", delegate
                {
                    box.Runner.StartSignIn();
                    box.WaitForRuns("signin", 1);
                });
        }

        public static void SignInFinishedIsRaisedOnceOnABackgroundThread()
        {
            foreach (string code in new[] { "0", "1" })
                using (var box = new Box())
                {
                    int handlerThread = 0;
                    box.Runner.SignInFinished += delegate { handlerThread = Thread.CurrentThread.ManagedThreadId; };
                    // More output than a pipe holds, so a sign-in whose output isn't read never ends.
                    box.Plan("signin", "err=1048576", "fill=500000", "exit=" + code);
                    box.Runner.StartSignIn();
                    WaitFor(delegate { return box.Finished > 0; }, "SignInFinished with exit code " + code);
                    Thread.Sleep(Settle);
                    Check.Equal(1, box.Finished, "events with exit code " + code);
                    Check.True(handlerThread != Thread.CurrentThread.ManagedThreadId, "must be a background thread");
                    Check.Equal(0, box.Alive("signin"), "sign-ins left");
                }
        }

        public static void SignInHasNoTimeLimitAndACheckCanRunBesideIt()
        {
            using (var box = new Box(Current, ShortLimit))
            {
                box.Plan("signin", "hold=-1");
                box.Runner.StartSignIn();
                box.WaitForRuns("signin", 1);
                box.Plan("check", "out=" + Sample("f02-normal.jsonl"));
                Check.Equal(CheckOutcome.Ok, box.Runner.Check().Outcome, "a check during the sign-in");
                box.Plan("check", "hold=-1");
                Check.Equal(CheckOutcome.TimedOut, box.Runner.Check().Outcome, "a check that takes too long");
                Thread.Sleep(Settle);   // the sign-in is now older than the limit
                Check.Equal(1, box.Alive("signin"), "the sign-in must still run");
                Check.Equal(0, box.Finished, "events while it runs");
                box.EndSignIn();
                WaitFor(delegate { return box.Finished > 0; }, "SignInFinished");
            }
        }

        public static void ASecondSignInReplacesTheFirst()
        {
            using (var box = new Box())
            {
                box.Plan("signin", "hold=-1");
                box.Runner.StartSignIn();
                box.WaitForRuns("signin", 1);
                box.Plan("signin", "hold=-1");
                box.Runner.StartSignIn();
                box.WaitForRuns("signin", 2);
                WaitFor(delegate { return box.Alive("signin") == 1; }, "only the second sign-in still running");
                Thread.Sleep(Settle);
                Check.Equal(0, box.Finished, "events for a sign-in that was replaced");
                Check.Equal(1, box.Alive("signin"), "sign-ins running");
                box.EndSignIn();
                WaitFor(delegate { return box.Finished > 0; }, "SignInFinished for the second");
                Thread.Sleep(Settle);
                Check.Equal(1, box.Finished, "events in all");
            }
        }

        // The program a sign-in starts can be the owner's browser, so it must outlive the sign-in in every case.

        public static void WhatASignInStartedOutlivesItsEnd()
        {
            foreach (string child in new[] { "quiet", "holds" })
                using (var box = new Box())
                {
                    box.Plan("signin", "child=" + child, "hold=-1");
                    box.Runner.StartSignIn();
                    box.WaitForRuns("signin", 1);
                    box.EndSignIn();
                    WaitFor(delegate { return box.Finished > 0; }, "SignInFinished while its child runs: " + child);
                    box.WaitUntilGone("signin");
                    box.CheckChildSurvivesThenEndIt("the sign-in ending by itself, " + child);
                    Check.Equal(1, box.Finished, "events");
                }
        }

        public static void WhatASignInStartedOutlivesASecondSignIn()
        {
            using (var box = new Box())
            {
                box.Plan("signin", "child=holds", "hold=-1");
                box.Runner.StartSignIn();
                box.WaitForRuns("signin", 1);
                box.Plan("signin", "hold=-1");
                box.Runner.StartSignIn();
                box.WaitForRuns("signin", 2);
                WaitFor(delegate { return box.Alive("signin") == 1; }, "the end of the first sign-in");
                box.CheckChildSurvivesThenEndIt("a second sign-in");
            }
        }

        // While the child holds the output open, a runner can still be tidying up when the next call comes.
        public static void NoLateEventAfterANewSignInOrDispose()
        {
            foreach (bool dispose in new[] { false, true })
                using (var box = new Box())
                {
                    box.Plan("signin", "child=holds", "hold=200");
                    box.Runner.StartSignIn();
                    box.WaitForRuns("signin", 1);
                    box.Plan("signin", "hold=-1");
                    box.WaitForExitOfTheOnly("signin");
                    int before = box.Finished;
                    if (dispose) box.Runner.Dispose(); else box.Runner.StartSignIn();
                    if (!dispose) box.WaitForRuns("signin", 2);
                    box.CheckChildSurvivesThenEndIt("the sign-in");
                    Thread.Sleep(Settle);
                    Check.Equal(before, box.Finished, "events after " + (dispose ? "Dispose" : "a second StartSignIn"));
                }
        }

        public static void ANewSignInWorksAfterOneEnded()
        {
            using (var box = new Box())
            {
                for (int i = 1; i <= 2; i++)
                {
                    box.Runner.StartSignIn();
                    int wanted = i;
                    WaitFor(delegate { return box.Finished == wanted; }, "event " + i);
                }
                Check.Equal(2, box.Runs("signin").Count, "sign-ins started");
            }
        }

        public static void SignInThatCannotStartDoesNothing()
        {
            using (var box = new Box())
            {
                File.WriteAllText(box.Program, "This is not a program.");
                box.Runner.StartSignIn();
                File.Delete(box.Program);
                box.Runner.StartSignIn();
                Thread.Sleep(Settle);
                Check.Equal(0, box.Finished, "events");
            }
        }

        // ---- Dispose ----

        public static void DisposeStopsARunningCheck()
        {
            using (var box = new Box(Current, LongLimit))
            using (Process other = box.StartOther())
            {
                box.Plan("check", "child=holds", "out=" + Sample("f02-normal.jsonl"), "hold=-1");
                var check = new Background(box.Runner);
                box.WaitForRuns("check", 1);
                DisposeQuickly(box.Runner);
                Check.Equal(CheckOutcome.Failed, check.Result().Outcome, "the interrupted check");
                box.WaitUntilGone("check");
                box.WaitUntilGone("child");
                Check.True(!other.HasExited, "the test's own copy must still run");
            }
        }

        public static void DisposeStopsASignInWithoutAnEvent()
        {
            using (var box = new Box())
            {
                box.Plan("signin", "child=holds", "hold=-1");
                box.Runner.StartSignIn();
                box.WaitForRuns("signin", 1);
                DisposeQuickly(box.Runner);
                box.WaitUntilGone("signin");
                box.CheckChildSurvivesThenEndIt("Dispose");
                Check.Equal(0, box.Finished, "events");
            }
        }

        public static void NothingStartsAfterDispose()
        {
            using (var box = new Box())
            {
                box.Plan("check", "out=" + Sample("f02-normal.jsonl"));
                DisposeQuickly(box.Runner);
                DisposeQuickly(box.Runner);
                Check.Equal(CheckOutcome.Failed, box.Runner.Check().Outcome, "a check after Dispose");
                box.Runner.StartSignIn();
                Thread.Sleep(Settle);
                Check.Equal(0, box.Runs("check").Count + box.Runs("signin").Count, "programs started");
                Check.Equal(0, box.Alive("check") + box.Alive("signin"), "programs running");
                Check.Equal(0, box.Finished, "events");
            }
        }

        public static void DisposeIsSafeFromSeveralThreadsAndFromTheEvent()
        {
            using (var box = new Box(Current, LongLimit))
            {
                box.Plan("check", "hold=-1");
                box.Plan("signin", "hold=-1");
                box.Runner.StartSignIn();
                var check = new Background(box.Runner);
                box.WaitForRuns("check", 1);
                box.WaitForRuns("signin", 1);
                Exception problem = null;
                var threads = new List<Thread>();
                for (int i = 0; i < 4; i++)
                    threads.Add(new Thread(delegate()
                    {
                        try { DisposeQuickly(box.Runner); }
                        catch (Exception e) { problem = e; }
                    }));
                foreach (Thread thread in threads) thread.Start();
                foreach (Thread thread in threads) Check.True(thread.Join(Soon), "Dispose must return");
                Check.True(problem == null, "Dispose from four threads: " + (problem == null ? "" : problem.Message));
                Check.Equal(CheckOutcome.Failed, check.Result().Outcome, "the interrupted check");
                box.WaitUntilGone("signin");
            }
            using (var box = new Box())
            {
                bool returned = false;
                box.Runner.SignInFinished += delegate { box.Runner.Dispose(); returned = true; };
                box.Runner.StartSignIn();
                WaitFor(delegate { return returned; }, "Dispose returning inside SignInFinished");
            }
        }

        // ---- Privacy ----

        public static void NoOutputTextIsShownOrPutInAnException()
        {
            TextWriter oldOut = Console.Out, oldError = Console.Error;
            var shown = new StringWriter();
            var problems = new List<string>();
            Console.SetOut(shown);
            Console.SetError(shown);
            try
            {
                using (var box = new Box())
                {
                    string secret = Path.Combine(box.Folder, "secret.txt");
                    File.WriteAllText(secret, "{" + FakeClaudeProgram.Secret + "\n" + FakeClaudeProgram.Secret);
                    foreach (string code in new[] { "0", "1" })
                    {
                        box.Plan("check", "err=5000", "out=" + secret, "exit=" + code);
                        try { box.Runner.Check(); }
                        catch (Exception e) { problems.Add(e.ToString()); }
                    }
                    box.Plan("check", "err=5000", "out=" + secret, "hold=600");
                    box.Plan("signin", "err=5000", "out=" + secret, "exit=1");
                    box.Runner.StartSignIn();
                    var first = new Background(box.Runner);
                    box.WaitForRuns("check", 3);
                    try { box.Runner.Check(); }
                    catch (Exception e) { problems.Add(e.ToString()); }
                    first.Result();
                    WaitFor(delegate { return box.Finished > 0; }, "SignInFinished");
                }
            }
            finally
            {
                Console.SetOut(oldOut);
                Console.SetError(oldError);
            }
            Check.True(!shown.ToString().Contains(FakeClaudeProgram.Secret), "output text was shown");
            Check.Equal(1, problems.Count, "exceptions (only the check that ran beside another)");
            Check.True(!problems[0].Contains(FakeClaudeProgram.Secret), "output text in an exception");
        }

        // ---- ReportReader: nobody is signed in ----

        private const string UsageRun = "{'type':'assistant','local_command_run':{'command':'usage','args':''}}\n";
        private const string PlainResult = "{'type':'result','is_error':false}\n";

        public static void ReportWithoutASignIn()
        {
            Reads(CheckOutcome.SignInEnded, File.ReadAllText(Sample("f11-no-sign-in.jsonl")), "the sample");
            Reads(CheckOutcome.SignInEnded, UsageRun + PlainResult, "both signs");
            Reads(CheckOutcome.SignInEnded, PlainResult + UsageRun, "both signs in the other order");
        }

        public static void ReportWithASignInEndDateIsChanged()
        {
            foreach (string value in new[] { "'2030-01-20T00:00:00Z'", "'2001-01-01T00:00:00Z'", "null", "''" })
                Reads(CheckOutcome.ReportChanged,
                    UsageRun + "{'type':'result','is_error':false,'credential_expires_at':" + value + "}", value);
        }

        public static void ReportWithoutTheUsageLineIsChanged()
        {
            Reads(CheckOutcome.ReportChanged, PlainResult, "no assistant line");
            foreach (string line in new[]
            {
                "{'type':'assistant'}", "{'type':'assistant','local_command_run':null}",
                "{'type':'assistant','local_command_run':'usage'}", "{'type':'assistant','local_command_run':{}}",
                "{'type':'assistant','local_command_run':{'command':'cost','args':''}}",
                "{'type':'user','local_command_run':{'command':'usage','args':''}}"
            })
                Reads(CheckOutcome.ReportChanged, line + "\n" + PlainResult, line);
        }

        public static void ReportWithoutAResultLineIsChanged()
        {
            Reads(CheckOutcome.ReportChanged, UsageRun, "no result line");
            Reads(CheckOutcome.ReportChanged, UsageRun + "{'type':'result','is_err", "half a result line");
        }

        public static void TheOldReportRulesComeFirst()
        {
            Reads(CheckOutcome.Failed, UsageRun + "{'type':'result','is_error':true}", "is_error");
            string run = "'local_command_run':{'command':'usage','args':''}";
            Reads(CheckOutcome.ReportChanged, "{'type':'assistant'," + run + ",'usage_report':{}}\n" + PlainResult,
                "a usage_report without limits");
            Reads(CheckOutcome.NoLimits,
                "{'type':'assistant'," + run + ",'usage_report':{'rate_limits':null}}\n" + PlainResult, "no limits");
        }

        // ---- Helpers ----

        private static void Reads(CheckOutcome expected, string report, string what)
        {
            CheckResult result = ReportReader.Read(report.Replace('\'', '"'),
                new DateTime(2030, 1, 1, 12, 0, 0, DateTimeKind.Utc));
            Check.Equal(expected, result.Outcome, what);
            Check.True(result.Reading == null, what + ": no reading");
        }

        private static string Sample(string name)
        {
            return Path.GetFullPath(Path.Combine(TestRunner.SamplesFolder, name));
        }

        private static void WaitFor(Func<bool> condition, string what)
        {
            var time = Stopwatch.StartNew();
            while (!condition())
            {
                Check.True(time.ElapsedMilliseconds < Soon, "waited too long for: " + what);
                Thread.Sleep(10);
            }
        }

        private static void SetConsoleEncoding(Encoding encoding)
        {
            try { Console.OutputEncoding = encoding; }
            catch (IOException) { }   // no console, so there is no UTF-8 console either
        }

        private static void DisposeQuickly(ClaudeRunner runner)
        {
            var time = Stopwatch.StartNew();
            runner.Dispose();
            Check.True(time.ElapsedMilliseconds < 2000, "Dispose took " + time.ElapsedMilliseconds + " ms");
        }

        private static void CountOwn(out int handles, out int threads)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            using (Process own = Process.GetCurrentProcess())
            {
                handles = own.HandleCount;
                threads = own.Threads.Count;
            }
        }

        private static void CheckEnvironment(Box box, string kind, Action start)
        {
            var changes = new Dictionary<string, string>
            {
                { "CLAUDE_F11TEST", "1" }, { "claude_f11test_lower", "1" }, { "Claudef11test", "1" },
                { "ANTHROPIC_F11TEST", "1" }, { "anthropic_f11test_lower", "1" }, { "AnthropicF11test", "1" },
                { "CLAUDE_CONFIG_DIR", "C:\\made-up" }, { "CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC", "1" },
                { "DISABLE_TELEMETRY", "0" }, { "DISABLE_AUTOUPDATER", null },
                { "NODE_OPTIONS", "made-up" }, { "bun_options", "made-up" }, { "Node_Tls_Reject_Unauthorized", "made-up" },
                { "HTTPS_PROXY", "made-up" }, { "NODE_EXTRA_CA_CERTS", "made-up" },
                { "F11TEST_KEEP", "kept" }, { "MY_CLAUDE_F11TEST", "kept" }
            };
            var old = new Dictionary<string, string>();
            foreach (string name in changes.Keys) old[name] = Environment.GetEnvironmentVariable(name);
            Run run;
            try
            {
                foreach (var change in changes) Environment.SetEnvironmentVariable(change.Key, change.Value);
                string before = OwnEnvironment();
                start();
                Check.True(before == OwnEnvironment(), "the widget's own environment was changed");
                run = box.OnlyRun(kind);
            }
            finally
            {
                foreach (var variable in old) Environment.SetEnvironmentVariable(variable.Key, variable.Value);
            }

            var expected = new Dictionary<string, string>
            {
                { "CLAUDE_CONFIG_DIR", box.ProfileFolder }, { "DISABLE_TELEMETRY", "1" },
                { "DISABLE_ERROR_REPORTING", "1" }, { "DISABLE_AUTOUPDATER", "1" }, { "DISABLE_FEEDBACK_COMMAND", "1" },
                { "HTTPS_PROXY", "made-up" }, { "NODE_EXTRA_CA_CERTS", "made-up" },   // the owner's network
                { "F11TEST_KEEP", "kept" }, { "MY_CLAUDE_F11TEST", "kept" }
            };
            foreach (var setting in expected)
            {
                Check.True(run.Environment.ContainsKey(setting.Key), setting.Key + " is missing");
                Check.Equal(setting.Value, run.Environment[setting.Key], setting.Key);
            }
            foreach (string name in run.Environment.Keys)
                Check.True(expected.ContainsKey(name) || name.StartsWith("DISABLE_"), name + " must not be passed on");
        }

        // Compared only, never shown: it can hold private values.
        private static string OwnEnvironment()
        {
            var lines = new List<string>();
            foreach (DictionaryEntry variable in Environment.GetEnvironmentVariables())
                lines.Add(variable.Key + "=" + variable.Value);
            lines.Sort(StringComparer.Ordinal);
            return string.Join("\n", lines);
        }

        /// <summary>What the stand-in program wrote down about one start.</summary>
        private sealed class Run
        {
            public string Arguments, Folder, Window, Input, Child;
            public readonly Dictionary<string, string> Environment = new Dictionary<string, string>();

            public Run(string file)
            {
                var arguments = new List<string>();
                foreach (string line in File.ReadAllLines(file))
                {
                    int split = line.IndexOf('=');
                    string value = line.Substring(split + 1);
                    switch (line.Substring(0, split))
                    {
                        case "arg": arguments.Add(Encoding.UTF8.GetString(Convert.FromBase64String(value))); break;
                        case "folder": Folder = value; break;
                        case "window": Window = value; break;
                        case "input": Input = value; break;
                        case "child": Child = value; break;
                        case "env":
                            int end = value.IndexOf('=');
                            Environment[value.Substring(0, end)] = value.Substring(end + 1);
                            break;
                    }
                }
                Arguments = string.Join("|", arguments);
            }
        }

        /// <summary>A check on its own thread.</summary>
        private sealed class Background
        {
            private readonly Thread thread;
            private CheckResult result;
            private Exception problem;

            public Background(ClaudeRunner runner)
            {
                thread = new Thread(delegate()
                {
                    try { result = runner.Check(); }
                    catch (Exception e) { problem = e; }
                });
                thread.IsBackground = true;
                thread.Start();
            }

            public CheckResult Result()
            {
                Check.True(thread.Join(Soon), "the check must return");
                Check.True(problem == null, "the check threw " + (problem == null ? "" : problem.GetType().Name));
                return result;
            }
        }

        /// <summary>One test's folder: a stand-in program, its plan, and a runner that uses it.</summary>
        private sealed class Box : IDisposable
        {
            public readonly string Folder, Program, ProfileFolder, WorkFolder;
            public readonly ClaudeRunner Runner;
            private int finished;

            public Box() : this(Current, Limit) { }
            public Box(string version) : this(version, Limit) { }

            public Box(string version, TimeSpan limit)
            {
                string built = StandIn.Get(version);
                Folder = Path.Combine(StandIn.Root, Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Folder);
                Program = Path.Combine(Folder, "claude.exe");
                File.Copy(built, Program);
                ProfileFolder = Path.Combine(Folder, "made-up profile");
                WorkFolder = Path.Combine(Folder, "work folder", "empty");
                Runner = new ClaudeRunner(Program, ProfileFolder, WorkFolder, limit);
                Runner.SignInFinished += delegate { Interlocked.Increment(ref finished); };
            }

            public int Finished { get { return Thread.VolatileRead(ref finished); } }

            public void Plan(string kind, params string[] lines)
            {
                File.WriteAllLines(Path.Combine(Folder, kind + ".txt"), lines);
            }

            public List<Run> Runs(string kind)
            {
                return Directory.GetFiles(Folder, "run-" + kind + "-*.txt").Select(f => new Run(f)).ToList();
            }

            public Run OnlyRun(string kind)
            {
                List<Run> runs = Runs(kind);
                Check.Equal(1, runs.Count, "programs started for " + kind);
                return runs[0];
            }

            public void WaitForRuns(string kind, int count)
            {
                WaitFor(delegate { return Directory.GetFiles(Folder, "run-" + kind + "-*.txt").Length >= count; },
                    kind + " number " + count + " starting");
            }

            public int Alive(string kind)
            {
                return Directory.GetFiles(Folder, "alive-" + kind + "-*").Length;
            }

            public void WaitUntilGone(string kind)
            {
                WaitFor(delegate { return Alive(kind) == 0; }, "the end of every " + kind);
            }

            public bool ChildAlive(string id)
            {
                return File.Exists(Path.Combine(Folder, "alive-child-" + id));
            }

            public void WaitForExitOfTheOnly(string kind)
            {
                string id = Path.GetFileName(Directory.GetFiles(Folder, "alive-" + kind + "-*").Single()).Split('-')[2];
                using (Process process = Process.GetProcessById(int.Parse(id, CultureInfo.InvariantCulture)))
                    Check.True(process.WaitForExit(Soon), kind + " must end by itself");
            }

            /// <summary>A second process that runs a check and a sign-in with the same ClaudeRunner code.</summary>
            public Process StartWidget()
            {
                string arguments = "widget";
                foreach (string part in new[] { typeof(ClaudeRunner).Assembly.Location, Program, ProfileFolder, WorkFolder })
                    arguments += " \"" + part + "\"";
                return Process.Start(new ProcessStartInfo(Program, arguments) { UseShellExecute = false, CreateNoWindow = true });
            }

            /// <summary>Ends the child by the id in its own file name, which exists only while it runs.</summary>
            public void CheckChildSurvivesThenEndIt(string what)
            {
                Thread.Sleep(Settle);
                string[] files = Directory.GetFiles(Folder, "alive-child-*");
                Check.Equal(1, files.Length, "programs started by the sign-in that survive " + what);
                string id = Path.GetFileName(files[0]).Substring("alive-child-".Length);
                using (Process child = Process.GetProcessById(int.Parse(id, CultureInfo.InvariantCulture)))
                {
                    child.Kill();
                    Check.True(child.WaitForExit(Soon), "the child must end when the test ends it");
                }
                WaitUntilGone("child");
            }

            public DateTime FinishedAt(string kind)
            {
                string file = Directory.GetFiles(Folder, "finished-" + kind + "-*.txt").Single();
                return new DateTime(long.Parse(File.ReadAllText(file), CultureInfo.InvariantCulture), DateTimeKind.Utc);
            }

            public void EndSignIn()
            {
                File.WriteAllText(Path.Combine(Folder, "end-signin"), "");
            }

            /// <summary>A copy of the same program that the runner didn't start and must leave alone.</summary>
            public Process StartOther()
            {
                Process other = Process.Start(new ProcessStartInfo(Program, "other")
                    { UseShellExecute = false, CreateNoWindow = true });
                WaitFor(delegate { return Alive("other") == 1; }, "the test's own copy starting");
                return other;
            }

            // The stop file ends whatever a failed test left running, without looking for processes.
            public void Dispose()
            {
                File.WriteAllText(Path.Combine(Folder, "stop"), "");
                try { Runner.Dispose(); }
                finally
                {
                    // Deleting the stop file too early would leave a copy running.
                    for (int i = 0; i < 100 && Directory.GetFiles(Folder, "alive-*").Length > 0; i++) Thread.Sleep(20);
                    StandIn.Delete(Folder);
                }
            }
        }

        /// <summary>Builds the stand-in program once for each version, with the compiler that builds the widget.</summary>
        private static class StandIn
        {
            public static readonly string Root = Path.Combine(Path.GetTempPath(), "campfire f11 " + Guid.NewGuid().ToString("N"));
            private static readonly Dictionary<string, string> Built = new Dictionary<string, string>();

            public static string Get(string version)
            {
                string program;
                if (Built.TryGetValue(version, out program)) return program;
                if (Built.Count == 0) AppDomain.CurrentDomain.ProcessExit += delegate { Delete(Root); };

                string folder = Path.Combine(Root, "built " + Built.Count);
                Directory.CreateDirectory(folder);
                program = Path.Combine(folder, "claude.exe");
                string source = Path.GetFullPath(Path.Combine(TestRunner.SamplesFolder, "..", "FakeClaude", "FakeClaude.cs"));
                string options = "/nologo /target:exe /platform:x64 \"/out:" + program + "\" \"" + source + "\"";
                if (version.Length > 0)
                {
                    string file = Path.Combine(folder, "Version.cs");
                    File.WriteAllText(file, "[assembly: System.Reflection.AssemblyFileVersion(\"" + version + "\")]\n");
                    options += " \"" + file + "\"";
                }
                else
                {
                    // An empty resource file keeps the compiler from adding version 0.0.0.0 by itself.
                    string file = Path.Combine(folder, "empty.res");
                    var header = new byte[32];
                    header[4] = 32;
                    header[8] = header[9] = header[12] = header[13] = 0xFF;
                    File.WriteAllBytes(file, header);
                    options += " \"/win32res:" + file + "\"";
                }

                Launch(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "csc.exe"), options);
                Launch(program, "warm");   // the first start of a new program is slow
                Built[version] = program;
                return program;
            }

            private static void Launch(string program, string arguments)
            {
                var start = new ProcessStartInfo(program, arguments)
                    { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
                using (Process process = Process.Start(start))
                {
                    string output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    Check.True(process.ExitCode == 0, "building the stand-in program failed: " + output);
                }
            }

            // A program that just ended can keep its file for a moment.
            public static void Delete(string folder)
            {
                for (int i = 0; i < 100 && Directory.Exists(folder); i++)
                {
                    try { Directory.Delete(folder, true); }
                    catch (IOException) { Thread.Sleep(50); }
                    catch (UnauthorizedAccessException) { Thread.Sleep(50); }
                }
            }
        }
    }
}
