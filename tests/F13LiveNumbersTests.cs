using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace Campfire.Tests
{
    /// <summary>
    /// F13: live numbers, from a made-up check to the screen (docs/PLAN.md F13, flows A, B, E, F, G, K and L).
    /// No Claude Code, no real folder, and the laptop is never locked. The clock is made up and stands still
    /// unless a test lets it run. The timer is real, so after moving the clock a test calls Poke, which switches
    /// the battery on and off: after each change the widget must ask again when to check.
    /// Not covered here: starting the program without arguments, because a mistake there would start the real one.
    /// </summary>
    public static class F13LiveNumbersTests
    {
        private const string NextMessage = "5-hour: 100% left. Starts with your next message";
        private const string ResetDue = "Reset due, checking";
        private const string Secret = "secret 73.519 C:\\Users\\someone";
        private const int Quiet = 350;                 // longer than the 200 ms the timer may add

        private static readonly TimeZoneInfo India = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
        private static readonly CultureInfo American = new CultureInfo("en-US", false);
        private static readonly TimeSpan FiveHours = TimeSpan.FromHours(5);
        private static readonly TimeSpan Week = TimeSpan.FromDays(7);
        private static readonly DateTime WeekEnds = new DateTime(2027, 3, 14, 6, 0, 0, DateTimeKind.Utc);

        // ---- Start

        public static void FirstStartWithNothingSaved()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.Pump(100);
                Check.Equal(1, r.Changes, "Changed before the first check ended");
                r.Shows("while the first check runs");
                Check.Equal("Checking", r.Model().PlateText, "plate while the first check runs");
                Check.True(!r.Checks.OnThread(Thread.CurrentThread.ManagedThreadId), "the check ran on the screen's thread");
                Check.True(r.Checks.AllBackground, "the check's thread would keep the program alive");
                r.End(r.Normal());
                r.Shows("after the first check");
                Check.Equal(ScreenState.Live, r.Model().State, "state after the first check");
                Check.Equal("On track until both resets", r.Model().Message, "message after the first check");
                r.IsSaved("after the first check");
                Check.Equal("", r.Log(), "log after a good check");
            }
        }

        public static void StartWithASavedReading()
        {
            foreach (int minutes in new[] { 10, 180, -30 })
                using (var r = new Rig())
                {
                    string what = " with a reading saved " + minutes + " minutes ago";
                    DateTime taken = r.Clock.Now.AddMinutes(-minutes);
                    // Memories that Update could not make up from the reading alone.
                    var saved = new LastData
                    {
                        Reading = Ok(taken, 30, r.Clock.Now.AddHours(1), 40, WeekEnds).Reading,
                        Five = new ForecastMemory { StartUtc = taken.AddMinutes(-90), UsedAtStart = 12.5, ResetsAtUtc = r.Clock.Now.AddHours(1), LastUsed = 30 },
                        Week = new ForecastMemory { StartUtc = taken.AddHours(-30), UsedAtStart = 7.25, ResetsAtUtc = WeekEnds, LastUsed = 40 }
                    };
                    Check.True(r.Store.SaveLast(saved), "the test could not save");
                    if (minutes >= 0) r.Expect(saved);
                    r.Start();
                    r.Shows("at the start" + what);
                    if (minutes < 0) Check.Equal("Checking", r.Model().PlateText, "plate" + what);
                    else Check.Equal(minutes > 20 ? ScreenState.Faded : ScreenState.Live, r.Model().State, "state" + what);
                    r.End(Ok(r.Clock.Now, 32, r.Clock.Now.AddHours(1), 41, WeekEnds));
                    r.Shows("after the first check" + what);
                    r.IsSaved("after the first check" + what);
                }
        }

        // ---- Whole flows

        public static void NormalLowUsedUpAndAReset()
        {
            using (var r = new Rig())
            {
                DateTime reset = r.At("10:16:00");
                r.Start();
                r.End(Ok(r.Clock.Now, 60, reset, 30, WeekEnds));
                r.Shows("normal");
                r.CheckAt("10:05:10", Ok(r.At("10:05:10"), 82, reset, 30, WeekEnds));
                r.Shows("low");
                Check.Equal(18, r.Model().FiveHour.Left, "left when low");
                Check.Equal(Tone.Amber, r.Model().FiveHour.Tone, "tone when low");
                r.IsSaved("low");
                r.CheckAt("10:10:10", Ok(r.At("10:10:10"), 100, reset, 30, WeekEnds));
                r.Shows("used up");
                Check.Equal("5-hour limit reached. Weekly still has 70% left", r.Model().Message, "message when used up");
                r.CheckAt("10:15:10", Ok(r.At("10:15:10"), 100, reset, 30, WeekEnds));
                r.NoCheckAt("10:16:01", "a second after the reset, before Claude has new numbers");
                r.Shows("just after the reset");
                Check.Equal(ResetDue, r.Model().PlateText, "plate just after the reset");
                r.CheckAt("10:16:10", Ok(r.At("10:16:10"), 1, reset.AddHours(5), 30, WeekEnds));
                r.Shows("after the reset");
                Check.Equal(ScreenState.Live, r.Model().State, "state after the reset");
                r.IsSaved("after the reset");
            }
        }

        // A fall before the reset starts the forecast again, and only the memory knows.
        public static void AFreeResetIsRemembered()
        {
            using (var r = new Rig())
            {
                DateTime reset = r.At("12:00:00");
                r.Start();
                r.End(Ok(r.Clock.Now, 60, reset, 50, WeekEnds));
                r.CheckAt("10:05:10", Ok(r.At("10:05:10"), 20, reset, 30, WeekEnds));
                r.CheckAt("10:10:10", Ok(r.At("10:10:10"), 25, reset, 31, WeekEnds));
                r.Shows("after a free reset");
                r.IsSaved("after a free reset");
                Check.Equal(20.0, r.Store.LoadLast(r.Clock.Now).Five.UsedAtStart, "where the 5-hour pace starts");
                r.CheckAt("10:15:10", Ok(r.At("10:15:10"), null, null, 31, WeekEnds));
                r.Shows("without a window");
                r.IsSaved("without a window");
                Check.True(r.Store.LoadLast(r.Clock.Now).Five == null, "a 5-hour memory without a window");
            }
        }

        public static void NoInternetAndBack()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.Normal());
                File.Delete(r.PathOf("last.json"));          // a save after a failure would bring it back
                r.CheckAt("10:05:10", Bad(CheckOutcome.NoLimits));
                r.Shows("no internet");
                Check.Equal(ScreenState.Live, r.Model().State, "state after 5 minutes");
                Check.True(r.Model().Message.StartsWith("Can't update yet. These numbers are from "), "message: " + r.Model().Message);
                r.CheckAt("10:10:10", Bad(CheckOutcome.NoLimits));
                r.NoCheckAt("10:16:00", "after two failures, sooner than 10 minutes");
                r.CheckAt("10:20:30", Bad(CheckOutcome.NoLimits));
                r.Shows("no internet for 20 minutes");
                Check.Equal(ScreenState.Faded, r.Model().State, "state after 20 minutes");
                Check.True(!File.Exists(r.PathOf("last.json")), "saved after a failed check");
                Check.Equal(3, Regex.Matches(r.Log(), "NoLimits").Count, "failures in the log");
                r.CheckAt("10:41:00", r.Normal("10:41:00"));
                r.Shows("internet is back");
                Check.Equal(ScreenState.Live, r.Model().State, "state with the internet back");
                r.IsSaved("internet is back");
            }
        }

        public static void TheHoverSaysWhenTheNextTryIs()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.Normal());
                r.CheckAt("10:05:10", Bad(CheckOutcome.NoLimits));
                Check.True(r.Model().HoverText.EndsWith("\nNext try at 3:40 PM"), "hover: " + r.Model().HoverText);
                r.Live.SetPaused(true);
                Check.True(!r.Model().HoverText.Contains("Next try"), "while paused: " + r.Model().HoverText);
                r.Clock.Now = r.At("10:06:30");
                r.Live.SetPaused(false);
                r.Begun("unlocking");
                Check.True(!r.Model().HoverText.Contains("Next try"), "during a check: " + r.Model().HoverText);
                r.End(Bad(CheckOutcome.NoLimits));
                r.Clock.Now = r.At("14:30:00");
                Check.Equal("Reset due, checking", r.Model().PlateText, "no check since the reset");
                r.Poke();
                r.Begun("after the reset");
                r.End(Bad(CheckOutcome.NoLimits));
                Check.Equal("Can't update yet", r.Model().PlateText, "a failed check since the reset");
            }
        }

        public static void EveryFailure()
        {
            foreach (CheckOutcome outcome in Enum.GetValues(typeof(CheckOutcome)))
            {
                if (outcome == CheckOutcome.Ok) continue;
                using (var r = new Rig())
                {
                    r.Start();
                    r.End(Bad(outcome));
                    r.Shows(outcome + " at the first check");
                    r.CheckAt("10:05:10", r.Normal("10:05:10"));
                    r.Shows("numbers after " + outcome);
                    r.CheckAt("10:10:10", Bad(outcome));
                    r.Shows(outcome + " after numbers");
                    Check.Equal(2, Regex.Matches(r.Log(), "Z " + outcome + "\r\n").Count, outcome + " in the log");
                    r.IsSaved("last good reading after " + outcome);
                }
            }
        }

        public static void AnExceptionInTheCheckIsAFailure()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(null);
                r.Shows("after an exception");
                Check.Equal("Can't update yet", r.Model().PlateText, "plate after an exception");
                Check.True(r.Log().Contains("Z Failed\r\n"), "no Failed in the log: " + r.Log());
                Check.True(!r.Model().HoverText.Contains("secret"), "the exception's text is on the screen");
                r.CheckAt("10:05:10", r.Normal("10:05:10"));
                r.Shows("a good check after an exception");
            }
        }

        public static void AnOkWithoutNumbersIsAFailure()
        {
            foreach (bool empty in new[] { true, false })
                using (var r = new Rig())
                {
                    r.Start();
                    r.End(r.Normal());
                    CheckResult odd = r.Normal("10:05:10");
                    if (empty) odd.Reading = null;
                    else odd.Reading.Weekly = null;
                    r.CheckAt("10:05:10", odd);
                    r.Shows("after an Ok without " + (empty ? "a reading" : "the week"));
                    r.IsSaved("after an Ok without " + (empty ? "a reading" : "the week"));
                    Check.True(r.Log().EndsWith("Z Failed\r\n"), "no Failed in the log: " + r.Log());
                }
        }

        public static void SavingThatFailsChangesNothing()
        {
            using (var r = new Rig(true))
            {
                r.Start();
                r.End(r.Normal());
                r.Shows("a good check that can't be saved");
                r.CheckAt("10:05:10", Bad(CheckOutcome.Failed));
                r.Shows("a failure that can't be logged");
                r.CheckAt("10:10:10", Ok(r.At("10:10:10"), 11, r.At("14:00:00"), 41, WeekEnds));
                r.Shows("the next good check");
            }
        }

        // ---- When it checks

        public static void OnlyOneCheckAtATime()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.Clock.Now = r.At("10:30:00");
                r.Live.CheckNow();
                r.Live.SetPaused(true);
                r.Live.SetPaused(false);
                r.Poke();
                r.Pump(Quiet);
                Check.Equal(1, r.Checks.Started, "checks started while one runs");
                // The click during the check is ignored. The clock goes back a little, or it would look old anyway.
                r.Clock.Now = r.At("10:29:50");
                r.End(r.Normal("10:29:50"));
                r.Clock.Now = r.At("10:29:50");
                r.Shows("after one check");
            }
            using (var r = new Rig())
            {
                r.Start();
                r.Live.CheckNow();
                r.Clock.Now = r.At("10:00:00");
                r.End(r.Normal("10:00:00"));
                r.NoCheckAt("10:01:05", "for a click during a check");
            }
        }

        public static void AClickChecksAtMostOnceAMinute()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.Normal());
                r.Clock.Now = r.At("10:00:40");
                r.Live.CheckNow();
                r.NoCheckAt("10:01:20", "for a click within the minute");
                r.Clock.Now = r.At("10:01:30");
                r.Live.CheckNow();
                r.Begun("a click after the minute");
                r.End(r.Normal("10:01:30"));
                r.NoCheckAt("10:02:40", "without a new click");
            }
        }

        public static void AClickCountsAfterTheClockWentBack()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.Normal());
                r.Clock.Now = r.At("09:59:50");
                r.Live.CheckNow();
                r.Clock.Now = r.At("10:01:10");
                r.Poke();
                r.Begun("a click with the clock 20 seconds back");
            }
        }

        public static void SignInEndedAndBack()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(Bad(CheckOutcome.SignInEnded));
                Check.Equal(ScreenState.SignIn, r.Model().State, "state without a sign-in");
                r.Clock.Now = r.At("10:00:20");
                r.FromElsewhere(r.Live.SignInFinished);
                r.Begun("a finished sign-in, seconds after the last check");
                r.End(r.Normal("10:00:20"));
                r.Shows("after the sign-in");
                Check.Equal(ScreenState.Live, r.Model().State, "state after the sign-in");
                r.NoCheckAt("10:01:30", "again after the sign-in's own check");
            }
        }

        public static void ASignInDuringACheckGetsItsOwn()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.FromElsewhere(r.Live.SignInFinished);
                r.Pump(Quiet);
                Check.Equal(1, r.Checks.Started, "checks while one runs");
                r.End(Bad(CheckOutcome.SignInEnded));
                r.Begun("a sign-in finished during a check");
                r.End(r.Normal());
                r.Shows("after the second check");
                r.Pump(Quiet);
                Check.Equal(2, r.Checks.Started, "checks after one sign-in");
            }
        }

        public static void LockedAndUnlocked()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.Normal());
                r.Clock.Now = r.At("10:00:40");
                r.Live.SetPaused(false);
                r.NoCheckAt("10:01:20", "for SetPaused(false) when it wasn't paused");
                r.Live.SetPaused(true);
                r.NoCheckAt("10:30:00", "while locked");
                r.Live.CheckNow();
                r.Live.SetPaused(true);
                r.NoCheckAt("11:30:00", "while locked, after a click");
                r.Live.SetPaused(false);
                r.Begun("unlocking");
                r.End(r.Normal("11:30:00"));
                r.Clock.Now = r.At("11:31:00");
                r.Live.SetPaused(true);
                r.Clock.Now = r.At("11:32:00");
                r.Live.SetPaused(false);
                r.Begun("unlocking before the next check was due");
                r.Live.SetPaused(true);
                r.End(r.Normal("11:32:00"));
                r.Shows("a check that ended while locked");
                r.NoCheckAt("11:50:00", "locked during a check");
            }
        }

        // The laptop slept during a check, which then failed: the next one comes after a minute, not after five.
        public static void ASleepDuringACheck()
        {
            foreach (bool failed in new[] { true, false })
                using (var r = new Rig())
                {
                    r.Start();
                    r.Live.SetPaused(true);
                    r.Clock.Now = r.At("11:00:00");
                    r.Live.SetPaused(false);
                    r.Clock.Now = r.At("11:00:10");
                    r.End(failed ? Bad(CheckOutcome.TimedOut) : r.Normal("11:00:10"));
                    r.NoCheckAt("11:01:05", "within a minute of the check that slept");
                    if (!failed)
                    {
                        r.NoCheckAt("11:02:00", "after a sleep during a good check");
                        continue;
                    }
                    r.CheckAt("11:01:11", Bad(CheckOutcome.NoLimits));
                    r.NoCheckAt("11:03:00", "again for the same waking");
                }
        }

        public static void UnlockingAfterTheClockWentBack()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.Normal());
                r.Live.SetPaused(true);
                r.Clock.Now = r.At("09:59:50");
                r.Live.SetPaused(false);
                r.Clock.Now = r.At("10:01:15");
                r.Poke();
                r.Begun("unlocking with the clock 20 seconds back");
            }
        }

        // The picture from before the sleep must not stay until the check ends.
        public static void WakingDuringACheckShowsItsAge()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.Normal());
                r.Clock.Now = r.At("10:05:10");
                r.Poke();
                r.Begun("5 minutes");
                r.Live.SetPaused(true);
                r.Clock.Now = r.At("10:40:00");
                int before = r.Changes;
                r.Live.SetPaused(false);
                Check.True(r.Changes > before, "no Changed on waking");
                r.Shows("on waking during a check");
                Check.Equal(ScreenState.Faded, r.Model().State, "state on waking");
            }
        }

        public static void FifteenMinutesOnBattery()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.Normal());
                r.Clock.RunFrom(r.At("10:15:09").AddMilliseconds(200));
                r.Live.SetOnBattery(true);
                Check.Equal(1, r.Checks.Started, "checks on battery, just before 15 minutes");
                r.Begun("15 minutes on battery");
                Check.True(r.Clock.Now >= r.At("10:15:10"), "the check came before 15 minutes");
            }
        }

        // ---- The timer by itself

        public static void TheTimerChecksWhenDue()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.Normal());
                r.Clock.RunFrom(r.At("10:05:09").AddMilliseconds(300));
                r.Poke();
                r.Begun("5 minutes, by the timer alone");
                Check.True(r.Clock.Now >= r.At("10:05:10"), "the check came before 5 minutes");
            }
        }

        public static void EveryFullMinuteRaisesChanged()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.Normal());
                r.Clock.RunFrom(r.At("10:01:59"));
                r.Poke();
                int before = r.Changes;
                DateTime last = r.Clock.Now;
                Check.True(r.WaitFor(() => { if (r.Changes == before) last = r.Clock.Now; return r.Changes > before; }, 2000),
                    "no Changed at the full minute");
                Check.True(r.Clock.Now >= r.At("10:01:59").AddMilliseconds(900), "Changed long before the full minute");
                before = r.Changes;
                r.Pump(700);
                Check.True(r.Changes - before <= 1, "Changed " + (r.Changes - before) + " times just after the full minute");
                Check.Equal(1, r.Checks.Started, "checks at the full minute");
            }
        }

        // A sleep or a changed clock: nobody tells the widget, and the timer notices within a minute.
        public static void AClockThatJumps()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.Normal());
                r.Clock.RunFrom(r.At("10:01:59"));
                r.Poke();
                r.Clock.RunFrom(r.At("13:00:20"));
                r.Begun("a clock that jumped three hours");
            }
        }

        // The clock stands just before the full minute, as if the timer always fired a little early.
        public static void NoBusyLoop()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.Normal());
                foreach (string at in new[] { "10:01:59.990", "10:05:09.990" })
                {
                    r.Clock.Now = r.At(at);
                    r.Poke();
                    r.Pump(20);
                    r.Clock.StartCounting();
                    r.Pump(1100);
                    List<long> reads = r.Clock.Reads();
                    int ticks = 0;
                    long start = -1000;
                    foreach (long read in reads)
                    {
                        if (read - start < 40) continue;               // the same tick may read the clock more than once
                        Check.True(ticks == 0 || read - start >= 170, "two ticks " + (read - start) + " ms apart at " + at);
                        start = read;
                        ticks++;
                    }
                    Check.True(ticks > 0, "the timer stopped at " + at);
                    Check.True(reads.Count <= 60, "the clock was read " + reads.Count + " times in a second at " + at);
                }
            }
        }

        // ---- Dispose

        public static void DisposeDuringACheck()
        {
            List<DispatcherTimer> before = Timers();
            using (var r = new Rig())
            {
                r.Start();
                Stopwatch time = Stopwatch.StartNew();
                r.Live.Dispose();
                Check.True(time.ElapsedMilliseconds < 500, "Dispose waited for the check");
                int changes = r.Changes;
                r.Checks.Give(r.Normal());
                Check.True(r.WaitFor(() => r.Checks.Running == 0, 2000), "the test's check did not end");
                r.Pump(Quiet);
                Check.Equal(changes, r.Changes, "Changed after Dispose");
                Check.True(!File.Exists(r.PathOf("last.json")), "saved after Dispose");
                Check.Equal(0, Timers().Except(before).Count(), "timers left after Dispose");
                r.FromElsewhere(r.Live.SignInFinished);
                r.Live.Dispose();
                r.Pump(Quiet);
                Check.Equal(1, r.Checks.Started, "checks after Dispose");
            }
        }

        // ---- Test 3b

        public static void WindowTestDidNot()
        {
            for (int kind = 0; kind < 3; kind++)
                using (var r = new Rig())
                {
                    r.Start();
                    r.End(r.NoWindow("10:00:10", kind));
                    r.Unsettled("one check without a window");
                    r.CheckAt("10:05:10", r.NoWindow("10:05:10", kind));
                    r.Settled(false, "two checks without a window, kind " + kind);
                    // Settled once: what follows can't change it.
                    r.CheckAt("10:10:10", r.Unused("10:10:10", "15:10:00"));
                    r.CheckAt("10:15:10", r.Unused("10:15:10", "15:10:00"));
                    r.CheckAt("15:10:10", r.Unused("15:10:10", "20:10:00"));
                    r.CheckAt("15:15:10", r.Unused("15:15:10", "20:10:00"));
                    r.Settled(false, "after it was settled");
                }
        }

        public static void WindowTestTooSoon()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.NoWindow("10:00:10", 0));
                r.Clock.Now = r.At("10:01:50");
                r.Live.CheckNow();
                r.Begun("a click");
                r.End(r.NoWindow("10:01:50", 0));
                r.Unsettled("two checks 100 seconds apart");
                r.CheckAt("10:06:50", r.NoWindow("10:06:50", 0));
                r.Settled(false, "a third check, 5 minutes later");
            }
        }

        public static void WindowTestDidTwice()
        {
            using (var r = new Rig())
            {
                var before = new Settings { Animation = false };
                before.Places["one screen"] = new Point(12, 34);
                Check.True(r.Store.SaveSettings(before), "the test could not save");
                r.Start();
                r.End(r.NoWindow("10:00:10", 0));
                r.CheckAt("10:05:10", r.Unused("10:05:10", "15:05:00"));
                // The reported reset may shift by a few seconds: still the same window.
                r.CheckAt("10:10:10", r.Unused("10:10:10", "15:05:04"));
                r.CheckAt("10:15:10", r.Unused("10:15:10", "15:04:58"));
                r.CheckAt("10:20:10", r.Unused("10:20:10", "15:05:00"));
                r.Unsettled("one new window, however often it is seen");
                before.AlwaysOnTop = true;                   // changed by someone else after the start
                before.Places["two screens"] = new Point(-56, 78);
                Check.True(r.Store.SaveSettings(before), "the test could not save");
                r.CheckAt("15:05:10", r.Unused("15:05:10", "20:05:00"));
                r.Unsettled("a second new window, not confirmed yet");
                r.CheckAt("15:10:10", r.Unused("15:10:10", "20:04:57"));
                r.Settled(true, "a new window twice");
                Settings after = r.Store.LoadSettings();
                Check.True(!after.Animation, "Animation was lost");
                Check.True(after.AlwaysOnTop, "AlwaysOnTop was lost");
                Check.Equal(2, after.Places.Count, "places");
                Check.Equal(new Point(-56, 78), after.Places["two screens"], "the second place");
                // It counts at once: no window, no check.
                r.NoCheckAt("20:05:10", "without a window, once settled");
                Check.Equal(NextMessage, r.Model().HoverText.Split('\n')[1], "hover without a window");
            }
        }

        public static void WindowTestDidOnceThenDidNot()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.NoWindow("10:00:10", 0));
                r.CheckAt("10:05:10", r.Unused("10:05:10", "15:05:00"));
                r.CheckAt("10:10:10", r.Unused("10:10:10", "15:05:00"));
                r.CheckAt("15:05:10", r.NoWindow("15:05:10", 0));
                r.Unsettled("once, then one check without a window");
                r.CheckAt("15:10:10", r.NoWindow("15:10:10", 0));
                r.Settled(false, "once, then two checks without a window");
            }
        }

        public static void WindowTestTooFarApart()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.NoWindow("10:00:10", 0));
                r.CheckAt("14:10:10", r.NoWindow("14:10:10", 0));
                r.Unsettled("two checks more than 4 hours apart");
                r.CheckAt("14:15:10", r.NoWindow("14:15:10", 0));
                r.Settled(false, "a third check, 5 minutes later");
            }
        }

        public static void WindowTestDidNotNeedsBothInOneRun()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.NoWindow("10:00:10", 0));
                r.Restart("10:05:10");
                r.End(r.NoWindow("10:05:10", 0));
                r.Unsettled("one check on each side of a restart");
                r.CheckAt("10:10:10", r.NoWindow("10:10:10", 0));
                r.Settled(false, "two checks after the restart");
            }
        }

        // A saved reading may be the one before, but the count of two starts again.
        public static void WindowTestDidAcrossARestart()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.NoWindow("10:00:10", 0));
                r.CheckAt("10:05:10", r.Unused("10:05:10", "15:05:00"));
                r.CheckAt("10:10:10", r.Unused("10:10:10", "15:05:00"));
                r.Restart("15:05:10");
                r.End(r.Unused("15:05:10", "20:05:00"));
                r.CheckAt("15:10:10", r.Unused("15:10:10", "20:05:00"));
                r.Unsettled("once before and once after a restart");
                r.CheckAt("20:05:10", r.Unused("20:05:10", "1.01:05:00"));
                r.CheckAt("20:10:10", r.Unused("20:10:10", "1.01:05:00"));
                r.Settled(true, "twice after the restart, the first against the saved reading");
            }
        }

        public static void WindowTestUsedALittle()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.NoWindow("10:00:10", 0));
                foreach (int hour in new[] { 10, 15, 20 })
                    foreach (string minute in new[] { ":05:10", ":10:10" })
                        r.CheckAt(hour + minute, Ok(r.At(hour + minute), 0.1, r.At(hour + ":05:00").AddHours(5), 40, WeekEnds));
                r.Unsettled("new windows with 0.1 used");
            }
        }

        // The owner starts right after each reset, so the first check already sees a window with 0 used.
        public static void WindowTestTheOwnerAtEveryReset()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.NoWindow("10:00:10", 0));
                foreach (int hour in new[] { 10, 15, 20 })
                {
                    r.CheckAt(hour + ":05:10", Ok(r.At(hour + ":05:10"), 0, r.At(hour + ":05:00").AddHours(5), 40, WeekEnds));
                    r.CheckAt(hour + ":10:10", Ok(r.At(hour + ":10:10"), 3, r.At(hour + ":05:00").AddHours(5), 40, WeekEnds));
                }
                r.Unsettled("the owner using Claude after three resets");
            }
        }

        public static void WindowTestConfirmedAfterAFailure()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.NoWindow("10:00:10", 0));
                r.CheckAt("10:05:10", r.Unused("10:05:10", "15:05:00"));
                r.CheckAt("10:10:10", Bad(CheckOutcome.NoLimits));
                r.CheckAt("10:15:10", r.Unused("10:15:10", "15:05:00"));
                r.CheckAt("15:05:10", r.Unused("15:05:10", "20:05:00"));
                r.CheckAt("15:10:10", Bad(CheckOutcome.Failed));
                r.Unsettled("a failure after the second new window");
                r.CheckAt("15:15:10", r.Unused("15:15:10", "20:05:00"));
                r.Settled(true, "two new windows, each confirmed after a failure");
            }
        }

        // A check 70 seconds later neither confirms a new window nor drops it.
        public static void WindowTestAClickInBetween()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.NoWindow("10:00:10", 0));
                r.CheckAt("10:05:10", r.Unused("10:05:10", "15:05:00"));
                r.ClickAt("10:06:20", r.Unused("10:06:20", "15:05:00"));
                r.CheckAt("10:11:20", r.Unused("10:11:20", "15:05:00"));
                r.CheckAt("15:05:10", r.Unused("15:05:10", "20:05:00"));
                r.ClickAt("15:06:20", r.Unused("15:06:20", "20:05:00"));
                r.Unsettled("a click 70 seconds after the second new window");
                r.CheckAt("15:11:20", r.Unused("15:11:20", "20:05:00"));
                r.Settled(true, "both new windows confirmed after a click");
            }
        }

        public static void WindowTestAWindowHalfOver()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.NoWindow("10:00:10", 0));
                foreach (int hour in new[] { 10, 12, 14 })
                    foreach (string minute in new[] { ":05:10", ":10:10" })
                        r.CheckAt(hour + minute, Ok(r.At(hour + minute), 0, r.At(hour + ":05:00").AddHours(2), 40, WeekEnds));
                r.Unsettled("windows that end 2 hours ahead");
            }
        }

        public static void WindowTestTheSameWindowCountsOnce()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.NoWindow("10:00:10", 0));
                r.CheckAt("10:05:10", r.Unused("10:05:10", "15:05:00"));
                r.ClickAt("10:07:20", r.Unused("10:07:20", "15:05:00"));
                r.CheckAt("10:12:20", r.NoWindow("10:12:20", 0));
                r.CheckAt("10:17:20", r.Unused("10:17:20", "15:05:00"));
                r.CheckAt("10:22:20", r.Unused("10:22:20", "15:05:00"));
                r.Unsettled("one window that was missing from one report");
            }
        }

        public static void WindowTestAFailureBetweenTwoWithout()
        {
            using (var r = new Rig())
            {
                r.Start();
                r.End(r.NoWindow("10:00:10", 0));
                r.CheckAt("10:05:10", Bad(CheckOutcome.Failed));
                r.CheckAt("10:10:10", r.NoWindow("10:10:10", 0));
                r.Unsettled("two checks without a window and a failure between");
                r.CheckAt("10:15:10", r.NoWindow("10:15:10", 0));
                r.Settled(false, "two directly after each other");
            }
        }

        public static void WindowTestTrueCanBeOverturned()
        {
            using (var r = new Rig())
            {
                r.Settle(true);
                r.Start();
                r.End(r.NoWindow("10:00:10", 0));
                r.ClickAt("10:05:10", Bad(CheckOutcome.NoLimits));
                r.ClickAt("10:10:10", r.NoWindow("10:10:10", 0));
                r.Pump(50);
                Check.Equal((bool?)true, r.Store.LoadSettings().CheckStartsWindow, "the answer with a failure between");
                Check.True(!r.Log().Contains("Window test"), "logged with a failure between");
                r.ClickAt("10:15:10", r.NoWindow("10:15:10", 0));
                r.Overturned("two checks without a window");
                // From now on it checks by itself again.
                r.CheckAt("10:20:10", r.NoWindow("10:20:10", 0));
                r.Overturned("another check");
            }
        }

        public static void WindowTestTrueIsNotSettledAgain()
        {
            using (var r = new Rig())
            {
                r.Settle(true);
                r.Start();
                r.End(r.NoWindow("10:00:10", 0));
                r.ClickAt("10:05:10", r.Unused("10:05:10", "15:05:00"));
                r.CheckAt("10:10:10", r.Unused("10:10:10", "15:05:00"));
                r.ClickAt("15:05:10", r.Unused("15:05:10", "20:05:00"));
                r.CheckAt("15:10:10", r.Unused("15:10:10", "20:05:00"));
                r.Pump(50);
                Check.Equal((bool?)true, r.Store.LoadSettings().CheckStartsWindow, "the settled answer");
                Check.Equal("", r.Log(), "log after a restart");
            }
        }

        // ---- A check starts a window, and none runs (point 7)

        public static void AfterTheWindowWhenACheckStartsOne()
        {
            foreach (bool starts in new[] { true, false })
                using (var r = new Rig())
                {
                    r.Settle(starts);
                    r.Start();
                    r.End(Ok(r.Clock.Now, 45, r.At("10:04:00"), 40, WeekEnds));
                    r.Shows("while the window runs");
                    if (!starts)
                    {
                        r.Clock.Now = r.At("10:04:02");
                        r.Shows("after the window, checks don't start one");
                        Check.Equal(ResetDue, r.Model().PlateText, "plate when checks don't start a window");
                        continue;
                    }
                    r.NoCheckAt("10:04:30", "after the window ended");
                    r.Shows("after the window");
                    ScreenModel m = r.Model();
                    Check.Equal(ScreenState.Live, m.State, "state after the window");
                    Check.Equal(100, m.FiveHour.Left, "5-hour left after the window");
                    Check.True(m.HoverText.Contains("5-hour starts with your next message"), "hover after the window: " + m.HoverText);
                    r.NoCheckAt("10:20:30", "20 minutes after the last check");
                    r.Shows("20 minutes after the last check");
                    Check.Equal(ScreenState.Faded, r.Model().State, "state after 20 minutes");
                    Check.True(r.Model().PlateText.StartsWith("From "), "plate after 20 minutes: " + r.Model().PlateText);
                    r.IsSaved("the reading after the window ended");
                    r.Live.CheckNow();
                    r.Begun("a click while no window runs");
                    r.End(Bad(CheckOutcome.NoLimits));
                    r.Shows("no internet while no window runs");
                    r.IsSaved("the reading after a failure");
                }
        }

        // The timer was set for the 5 minutes, but the window ends first.
        public static void TheTimerAsksAgainBeforeItChecks()
        {
            using (var r = new Rig())
            {
                r.Settle(true);
                r.Start();
                r.End(Ok(r.Clock.Now, 45, r.At("10:05:09.800"), 40, WeekEnds));
                r.Clock.RunFrom(r.At("10:05:09.200"));
                r.Poke();
                r.Pump(1400);
                Check.Equal(1, r.Checks.Started, "checks, though the window ended before the timer fired");
            }
        }

        // ---- The app: the campfire and its window, far off the screen

        public static void AppFromTheCheckToTheScreen()
        {
            using (var r = new AppRig(null))
            {
                r.Shows(null, null, "at the start");
                CheckResult good = Ok(r.Clock.Now, 20, r.Clock.Now.AddHours(3), 40, WeekEnds);
                r.End(good);
                r.Shows(good, good.Reading, "after a check");
                Check.True(r.Moves(), "nothing moves");
                Check.True(!r.App.Window.AlwaysOnTop, "always on top without the setting");
                r.Clock.Now = r.Clock.Now.AddSeconds(70);
                r.Click(new Point(80, 60));
                r.Begun("a click on the campfire");
                CheckResult ended = Bad(CheckOutcome.SignInEnded);
                r.End(ended);
                r.Shows(ended, good.Reading, "with the sign-in ended");
                Check.Equal(0, r.SignIns, "sign-ins nobody asked for");
                Rect area = r.App.View.SignInArea;
                r.Click(new Point(area.X + area.Width / 2, area.Y + area.Height / 2));
                Check.Equal(1, r.SignIns, "sign-ins after the button");
                r.Pump(Quiet);
                Check.Equal(2, r.Checks.Started, "checks before the sign-in finished");
                r.SignInFinished();
                r.Begun("the finished sign-in");
                good = Ok(r.Clock.Now, 21, r.Clock.Now.AddHours(3), 40, WeekEnds);
                r.End(good);
                r.Shows(good, good.Reading, "after the sign-in");
            }
        }

        public static void AppUsesTheSettings()
        {
            using (var r = new AppRig(new Settings { Animation = false, AlwaysOnTop = true }))
            {
                r.End(Ok(r.Clock.Now, 20, r.Clock.Now.AddHours(3), 40, WeekEnds));
                Check.True(!r.Moves(), "something moves with Animation off");
                Check.True(r.App.Window.AlwaysOnTop, "AlwaysOnTop was not used");
            }
        }

        public static void AppMenu()
        {
            using (var r = new AppRig(null))
            {
                Forms.ContextMenuStrip menu = r.Menu;
                Check.Equal("Check now|Scene|Animation|Always on top|Start with Windows|Reset position|Sign in|Quit",
                    string.Join("|", menu.Items.OfType<Forms.ToolStripMenuItem>()
                    .Select(i => i.Text.Replace("&", ""))), "the menu");
                r.End(Ok(r.Clock.Now, 20, r.Clock.Now.AddHours(3), 40, WeekEnds));
                r.Clock.Now = r.Clock.Now.AddSeconds(70);
                r.Choose("Check now");
                r.Begun("Check now");
                r.Choose("Sign in");
                Check.Equal(1, r.SignIns, "sign-ins from the menu");
                Check.Equal(0, r.Ended, "Ended before Quit");
                Stopwatch time = Stopwatch.StartNew();       // a check is running now
                r.Choose("Quit");
                Check.True(r.WaitFor(() => r.Ended > 0, 1500), "no Ended after Quit");
                r.App.Dispose();
                Check.True(time.ElapsedMilliseconds < 2000, "Quit took " + time.ElapsedMilliseconds + " ms during a check");
                r.Pump(50);
                Check.Equal(1, r.Ended, "Ended after Quit");
            }
        }

        public static void AppLeavesNothing()
        {
            List<DispatcherTimer> before = Timers();
            int handlers = SystemHandlers().Count;
            using (var r = new AppRig(null))
            {
                IntPtr window = r.App.Window.Handle;
                Check.True(SystemHandlers().Count >= handlers + 2, "the app doesn't listen to locking and to sleep");
                PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero);       // WM_CLOSE
                Check.True(r.WaitFor(() => r.Ended > 0, 2500), "no Ended after WM_CLOSE");
                r.App.Dispose();
                r.App.Dispose();
                r.Checks.Give(Ok(r.Clock.Now, 20, r.Clock.Now.AddHours(3), 40, WeekEnds));
                r.Pump(Quiet);
                Check.Equal(1, r.Ended, "Ended after WM_CLOSE and Dispose twice");
                Check.True(!IsWindow(window), "the window is left");
                Check.Equal(0, Timers().Except(before).Count(), "timers left after Dispose");
                Check.Equal(handlers, SystemHandlers().Count, "handlers of Windows events left after Dispose");
            }
        }

        // Windows' events come on other threads. Nothing is locked: the test calls what they would call.
        public static void AppLockSleepAndBattery()
        {
            using (var r = new AppRig(null))
            {
                r.End(Ok(r.Clock.Now, 20, r.Clock.Now.AddHours(3), 40, WeekEnds));
                r.PlugIn();                                  // whatever the laptop itself does
                r.Laptop("lock");
                r.Clock.Now = r.Clock.Now.AddMinutes(2);
                r.Laptop("sleep");
                r.Laptop("wake");
                r.Pump(Quiet);
                Check.Equal(1, r.Checks.Started, "checks after waking, still locked");
                r.Laptop("unlock");
                r.Begun("unlocking after a sleep");
                r.End(Ok(r.Clock.Now, 20, r.Clock.Now.AddHours(3), 40, WeekEnds));

                r.Laptop("sleep");
                r.Laptop("lock");
                r.Clock.Now = r.Clock.Now.AddMinutes(2);
                r.Laptop("unlock");
                r.Pump(Quiet);
                Check.Equal(2, r.Checks.Started, "checks after unlocking, still asleep");
                r.Laptop("wake");
                r.Begun("waking");
                r.End(Ok(r.Clock.Now, 20, r.Clock.Now.AddHours(3), 40, WeekEnds));

                // Windows may say it twice, and one unlock still ends it.
                r.Laptop("lock");
                r.Laptop("lock");
                r.Clock.Now = r.Clock.Now.AddMinutes(2);
                r.Laptop("unlock");
                r.Begun("unlocking after two locks");
                r.End(Ok(r.Clock.Now, 20, r.Clock.Now.AddHours(3), 40, WeekEnds));

                r.Clock.Now = r.Clock.Now.AddMinutes(6);
                r.Laptop("battery");
                r.Pump(Quiet);
                Check.Equal(4, r.Checks.Started, "checks after 6 minutes on battery");
                r.Laptop("plugged in");
                r.Begun("plugging in after 6 minutes");
            }
        }

        // Hands the widget's own handlers what Windows would give them. Nobody else gets it.
        public static void AppHearsWindowsEvents()
        {
            using (var r = new AppRig(null))
            {
                r.End(Ok(r.Clock.Now, 20, r.Clock.Now.AddHours(3), 40, WeekEnds));
                var pairs = new EventArgs[,]
                {
                    { new PowerModeChangedEventArgs(PowerModes.Suspend), new PowerModeChangedEventArgs(PowerModes.Resume) },
                    { new SessionSwitchEventArgs(SessionSwitchReason.SessionLock), new SessionSwitchEventArgs(SessionSwitchReason.SessionUnlock) }
                };
                for (int i = 0; i < 2; i++)
                {
                    string what = i == 0 ? "sleep" : "lock";
                    r.Raise(pairs[i, 0]);
                    r.Clock.Now = r.Clock.Now.AddMinutes(2);
                    r.App.Numbers.CheckNow();
                    r.Pump(Quiet);
                    Check.Equal(i + 1, r.Checks.Started, "checks after Windows' " + what + " event");
                    r.Raise(pairs[i, 1]);
                    r.Begun("the end of the " + what);
                    r.End(Ok(r.Clock.Now, 20, r.Clock.Now.AddHours(3), 40, WeekEnds));
                }
            }
        }

        // ---- Made-up results

        private static CheckResult Ok(DateTime taken, double? five, DateTime? fiveReset, double week, DateTime? weekReset)
        {
            var reading = new Reading { TakenAtUtc = taken, Weekly = new Limit { Name = "Weekly", UsedPercent = week, ResetsAtUtc = weekReset } };
            if (five != null) reading.FiveHour = new Limit { Name = "5-hour", UsedPercent = five.Value, ResetsAtUtc = fiveReset };
            reading.ModelWeekly.Add(new Limit { Name = "Model", UsedPercent = 12, ResetsAtUtc = weekReset });
            return new CheckResult { Outcome = CheckOutcome.Ok, Reading = reading };
        }

        private static CheckResult Bad(CheckOutcome outcome) { return new CheckResult { Outcome = outcome }; }

        // ---- A check that ends when the test says so

        private sealed class MadeUpCheck : IDisposable
        {
            private readonly BlockingCollection<CheckResult> results = new BlockingCollection<CheckResult>();
            private readonly ConcurrentBag<int> threads = new ConcurrentBag<int>();
            private int started, running;
            private volatile bool foreground, twoAtOnce;

            public int Started { get { return Volatile.Read(ref started); } }
            public int Running { get { return Volatile.Read(ref running); } }
            public bool AllBackground { get { return !foreground; } }
            public bool TwoAtOnce { get { return twoAtOnce; } }
            public bool OnThread(int id) { return threads.Contains(id); }

            public CheckResult Run()
            {
                threads.Add(Thread.CurrentThread.ManagedThreadId);
                if (!Thread.CurrentThread.IsBackground) foreground = true;
                if (Interlocked.Increment(ref running) > 1) twoAtOnce = true;
                Interlocked.Increment(ref started);
                try
                {
                    // On the screen's own thread nobody could let it go.
                    if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA
                        && Dispatcher.FromThread(Thread.CurrentThread) != null) return Bad(CheckOutcome.TimedOut);
                    CheckResult result;
                    if (!results.TryTake(out result, 20000) || result == null) throw new InvalidOperationException(Secret);
                    return result;
                }
                finally { Interlocked.Decrement(ref running); }
            }

            // null: the check throws.
            public void Give(CheckResult result) { results.Add(result); }

            public void Dispose() { results.CompleteAdding(); }
        }

        // ---- A made-up clock, which stands still until RunFrom

        private sealed class MadeUpClock
        {
            private readonly object gate = new object();
            private readonly Stopwatch real = Stopwatch.StartNew();
            private readonly List<long> reads = new List<long>();
            private DateTime time;
            private TimeSpan since;
            private bool runs, counts;

            public MadeUpClock(DateTime start) { time = start; }

            public DateTime Now
            {
                get { lock (gate) return runs ? time + (real.Elapsed - since) : time; }
                set { lock (gate) { time = value; runs = false; } }
            }

            public void RunFrom(DateTime start) { lock (gate) { time = start; since = real.Elapsed; runs = true; } }

            public DateTime Read()
            {
                lock (gate) if (counts) reads.Add(real.ElapsedMilliseconds);
                return Now;
            }

            public void StartCounting() { lock (gate) { reads.Clear(); counts = true; } }
            public List<long> Reads() { lock (gate) { counts = false; return reads.ToList(); } }
        }

        // ---- What both rigs share

        private abstract class Base : IDisposable
        {
            public readonly MadeUpClock Clock = new MadeUpClock(new DateTime(2027, 3, 9, 10, 0, 10, DateTimeKind.Utc));
            public readonly MadeUpCheck Checks = new MadeUpCheck();
            public readonly Store Store;
            private readonly string folder;
            private int begun;

            protected Base(bool cannotSave)
            {
                folder = Path.Combine(Path.GetTempPath(), "campfire-f13-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                string inside = folder;
                if (cannotSave)
                {
                    inside = Path.Combine(folder, "a file");
                    File.WriteAllText(inside, "");           // where the store wants a folder
                }
                Store = new Store(inside);
            }

            public string PathOf(string name) { return Path.Combine(folder, name); }

            public DateTime At(string time)
            {
                return DateTime.SpecifyKind(new DateTime(2027, 3, 9) + TimeSpan.Parse(time, CultureInfo.InvariantCulture), DateTimeKind.Utc);
            }

            public void Pump(int ms) { WaitFor(() => false, ms); }

            public bool WaitFor(Func<bool> condition, int ms)
            {
                if (condition()) return true;
                bool met = false;
                Stopwatch clock = Stopwatch.StartNew();
                var frame = new DispatcherFrame();
                var timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(10) };
                timer.Tick += delegate
                {
                    met = condition();
                    if (met || clock.ElapsedMilliseconds >= ms) frame.Continue = false;
                };
                timer.Start();
                try { Dispatcher.PushFrame(frame); }
                finally { timer.Stop(); }
                return met;
            }

            // Waits for the next check to start, after everything the test has seen so far.
            public void Begun(string why)
            {
                begun++;
                Check.True(WaitFor(() => Checks.Started >= begun, 2000), "no check after " + why);
                Check.Equal(begun, Checks.Started, "checks started after " + why);
                Check.True(!Checks.TwoAtOnce, "two checks ran at the same time");
            }

            public void FromElsewhere(Action action)
            {
                Exception error = null;
                var thread = new Thread(delegate() { try { action(); } catch (Exception e) { error = e; } });
                thread.IsBackground = true;
                thread.Start();
                Check.True(WaitFor(() => !thread.IsAlive, 2000), "a call from another thread hangs");
                if (error != null) throw new Exception("a call from another thread failed: " + error.Message);
            }

            // Only times and fixed words may be in the log.
            public string Log()
            {
                string path = PathOf("errors.log");
                if (!File.Exists(path)) return "";
                string text = File.ReadAllText(path);
                foreach (string line in text.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries))
                    Check.True(Regex.IsMatch(line, @"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ (" + string.Join("|", Enum.GetNames(typeof(CheckOutcome)))
                        + "|Window test: started a window|Window test: did not start a window)$"), "not allowed in the log: " + line);
                return text;
            }

            protected abstract void Close();

            public void Dispose()
            {
                try { Close(); }
                finally
                {
                    Checks.Dispose();
                    WaitFor(() => Checks.Running == 0, 2000);
                    try { Directory.Delete(folder, true); }
                    catch (IOException) { }
                }
            }
        }

        // ---- LiveNumbers alone, with what the screen should show worked out beside it

        private sealed class Rig : Base
        {
            public LiveNumbers Live;
            public int Changes;
            private readonly int thread = Thread.CurrentThread.ManagedThreadId;
            private bool wrongThread;
            private CheckResult last;
            private Reading good;
            private ForecastMemory five, week;
            private bool startsWindow;

            public Rig() : this(false) { }

            public Rig(bool cannotSave) : base(cannotSave)
            {
                Make();
            }

            private void Make()
            {
                Live = new LiveNumbers(Checks.Run, Store, Clock.Read);
                Live.Changed += delegate
                {
                    if (Thread.CurrentThread.ManagedThreadId != thread) wrongThread = true;
                    Interlocked.Increment(ref Changes);
                };
            }

            // The widget ends and starts again at this time, with the same folder.
            public void Restart(string time)
            {
                Live.Dispose();
                last = null;
                Clock.Now = At(time);
                Make();
                Start();
            }

            protected override void Close() { Live.Dispose(); }

            public CheckResult Normal() { return Ok(Clock.Now, 10, Clock.Now.AddHours(4), 20, WeekEnds); }
            public CheckResult Normal(string at) { return Ok(At(at), 10, At(at).AddHours(4), 20, WeekEnds); }
            public CheckResult Unused(string at, string reset) { return Ok(At(at), 0, At(reset), 40, WeekEnds); }

            // The three ways a report can say that no window runs.
            public CheckResult NoWindow(string at, int kind)
            {
                if (kind == 0) return Ok(At(at), null, null, 40, WeekEnds);
                return Ok(At(at), 0, kind == 1 ? (DateTime?)null : At(at), 40, WeekEnds);
            }

            public void Settle(bool answer)
            {
                Check.True(Store.SaveSettings(new Settings { CheckStartsWindow = answer }), "the test could not save");
                startsWindow = answer;
            }

            public void Expect(LastData saved) { good = saved.Reading; five = saved.Five; week = saved.Week; }

            public void Start()
            {
                Live.Start();
                Begun("Start");
            }

            public void Poke()
            {
                Live.SetOnBattery(true);
                Live.SetOnBattery(false);
            }

            public void End(CheckResult result)
            {
                int before = Changes;
                Checks.Give(result);
                Check.True(WaitFor(() => Changes > before, 2000), "no Changed after a check ended");
                Check.True(!wrongThread, "Changed came on another thread");
                bool usable = result != null && (result.Outcome != CheckOutcome.Ok || (result.Reading != null && result.Reading.Weekly != null));
                last = usable ? result : Bad(CheckOutcome.Failed);
                if (last.Outcome != CheckOutcome.Ok) return;
                good = last.Reading;
                five = Forecast.Update(five, good.FiveHour, Clock.Now, FiveHours);
                week = Forecast.Update(week, good.Weekly, Clock.Now, Week);
            }

            public void CheckAt(string time, CheckResult result)
            {
                Clock.Now = At(time);
                Poke();
                Begun("the clock reached " + time);
                End(result);
            }

            public void ClickAt(string time, CheckResult result)
            {
                Clock.Now = At(time);
                Live.CheckNow();
                Begun("a click at " + time);
                End(result);
            }

            public void NoCheckAt(string time, string why)
            {
                int before = Checks.Started;
                Clock.Now = At(time);
                Poke();
                Pump(Quiet);
                Check.Equal(before, Checks.Started, "checks at " + time + ", " + why);
            }

            public ScreenModel Model() { return Live.Model(India, American); }

            public void Shows(string when)
            {
                Reading shown = good;
                if (startsWindow && good != null && good.FiveHour != null && good.FiveHour.ResetsAtUtc <= Clock.Now)
                    shown = new Reading { TakenAtUtc = good.TakenAtUtc, Weekly = good.Weekly, ModelWeekly = good.ModelWeekly, SignInEndsUtc = good.SignInEndsUtc };
                // The "Next try" line depends on the timing, so it has its own test.
                ScreenModel seen = Model();
                seen.HoverText = Regex.Replace(seen.HoverText, "\nNext try at .*$", "");
                Check.Equal(Text(ScreenRules.Build(last, shown, five, week, Clock.Now, India, American)), Text(seen), "the screen, " + when);
            }

            public void IsSaved(string when)
            {
                LastData saved = Store.LoadLast(Clock.Now);
                Check.True(saved != null, "nothing saved: " + when);
                Check.Equal(Text(good), Text(saved.Reading), "saved reading, " + when);
                Check.Equal(Text(five), Text(saved.Five), "saved 5-hour memory, " + when);
                Check.Equal(Text(week), Text(saved.Week), "saved weekly memory, " + when);
            }

            public void Unsettled(string when)
            {
                Pump(50);
                Check.Equal((bool?)null, Store.LoadSettings().CheckStartsWindow, "the window test after " + when);
                Check.True(!Log().Contains("Window test"), "the window test was logged after " + when);
            }

            public void Overturned(string when)
            {
                WaitFor(() => Store.LoadSettings().CheckStartsWindow == false, 1000);
                Settled(false, when);
            }

            public void Settled(bool answer, string when)
            {
                WaitFor(() => Store.LoadSettings().CheckStartsWindow != null, 1000);
                Pump(50);
                Check.Equal((bool?)answer, Store.LoadSettings().CheckStartsWindow, "the window test after " + when);
                Check.Equal(1, Regex.Matches(Log(), "Window test: ").Count, "answers in the log after " + when);
                Check.True(Log().Contains(answer ? "Window test: started a window" : "Window test: did not start a window"),
                    "the wrong answer in the log after " + when);
                startsWindow = answer;
            }
        }

        // ---- The whole app. Everything the tests assume about its names is in this class.

        private sealed class AppRig : Base
        {
            public readonly LiveApp App;
            public int Ended, SignIns;
            private readonly IntPtr oldContext;

            public AppRig(Settings settings) : base(false)
            {
                if (settings != null) Check.True(Store.SaveSettings(settings), "the test could not save");
                oldContext = SetThreadDpiAwarenessContext(new IntPtr(-4));   // per-monitor aware, version 2
                try
                {
                    App = new LiveApp(Checks.Run, delegate { SignIns++; }, Store, Clock.Read);
                    App.Window.Position = new Point(-30000, -30000);
                    App.Ended += delegate { Ended++; };
                    Begun("the app's start");
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            protected override void Close()
            {
                try { if (App != null) App.Dispose(); }
                finally { if (oldContext != IntPtr.Zero) SetThreadDpiAwarenessContext(oldContext); }
            }

            public Forms.ContextMenuStrip Menu { get { return App.Menu.Menu; } }

            public void SignInFinished() { FromElsewhere(App.Numbers.SignInFinished); }

            public void PlugIn() { Laptop("battery"); Laptop("plugged in"); }

            public void Laptop(string what)
            {
                LaptopState laptop = App.Laptop;
                FromElsewhere(delegate
                {
                    if (what == "lock") laptop.Lock();
                    else if (what == "unlock") laptop.Unlock();
                    else if (what == "sleep") laptop.Suspend();
                    else if (what == "wake") laptop.Resume();
                    else laptop.PowerChanged(what == "battery");
                });
                Pump(30);                                    // passed on to this thread
            }

            public void Raise(EventArgs e)
            {
                List<Delegate> own = SystemHandlers().Where(h => h.Method.DeclaringType == typeof(LaptopState)
                    && h.Method.GetParameters()[1].ParameterType == e.GetType()).ToList();
                Check.Equal(1, own.Count, "LaptopState's handlers for " + e.GetType().Name);
                FromElsewhere(delegate { own[0].DynamicInvoke(null, e); });
                Pump(30);
            }

            public void Choose(string text)
            {
                Menu.Items.OfType<Forms.ToolStripMenuItem>().Single(i => i.Text.Replace("&", "") == text).PerformClick();
            }

            public void End(CheckResult result)
            {
                ScreenState state = result.Outcome == CheckOutcome.Ok ? ScreenState.Live : ScreenState.SignIn;
                int running = Checks.Running;
                Check.Equal(1, running, "checks running");
                Checks.Give(result);
                Check.True(WaitFor(() => Checks.Running == 0 && App.View.ShownState == state, 2000), "the screen did not become " + state);
                Pump(50);
            }

            public void Shows(CheckResult last, Reading good, string when)
            {
                ForecastMemory five = good == null ? null : Forecast.Update(null, good.FiveHour, good.TakenAtUtc, FiveHours);
                ForecastMemory week = good == null ? null : Forecast.Update(null, good.Weekly, good.TakenAtUtc, Week);
                ScreenModel model = ScreenRules.Build(last, good, five, week, Clock.Now, TimeZoneInfo.Local, CultureInfo.CurrentCulture);
                Check.Equal(model.State, App.View.ShownState, "the picture's state " + when);
                Check.Equal(model.Stage, App.View.ShownStage, "the picture's stage " + when);
                Check.Equal(model.State, (ScreenState)Field("state"), "the window's state " + when);
                Check.Equal(model.HoverText, (string)Field("hoverText"), "the window's hover text " + when);
            }

            private object Field(string name)
            {
                FieldInfo field = typeof(WidgetWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                Check.True(field != null, "WidgetWindow has no field " + name + " any more: change this test");
                return field.GetValue(App.Window);
            }

            public void Click(Point units)
            {
                double s = App.Window.Scale;
                int x = (int)Math.Round((4 + units.X) * s), y = (int)Math.Round((4 + units.Y) * s);
                var at = new IntPtr(unchecked((y << 16) | (x & 0xFFFF)));
                SendMessage(App.Window.Handle, 0x0201, new IntPtr(1), at);
                SendMessage(App.Window.Handle, 0x0202, IntPtr.Zero, at);
            }

            private string Pose()
            {
                return string.Join("|", App.View.Parts.Select(p => p.Matrix.ToString(CultureInfo.InvariantCulture)
                    + "/" + p.Opacity.ToString(CultureInfo.InvariantCulture)));
            }

            public bool Moves()
            {
                string before = Pose();
                return WaitFor(() => Pose() != before, 1300);
            }
        }

        // ---- Everything in one line, to compare

        private static string Text(object value)
        {
            if (value == null) return "null";
            if (value is DateTime) return ((DateTime)value).ToString("o", CultureInfo.InvariantCulture);
            if (value is double) return ((double)value).ToString("G17", CultureInfo.InvariantCulture);
            if (value is string || value.GetType().IsPrimitive || value.GetType().IsEnum) return value.ToString();
            var list = value as IEnumerable;
            if (list != null) return "[" + string.Join(", ", list.Cast<object>().Select(Text)) + "]";
            return "{" + string.Join("; ", value.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public)
                .Select(f => f.Name + "=" + Text(f.GetValue(value)))) + "}";
        }

        // Every timer that runs on this thread, from the dispatcher's own list.
        private static List<DispatcherTimer> Timers()
        {
            FieldInfo list = typeof(Dispatcher).GetField("_timers", BindingFlags.Instance | BindingFlags.NonPublic);
            Check.True(list != null, "this .NET has no Dispatcher._timers, so the test can't find the timers");
            return ((IEnumerable)list.GetValue(Dispatcher.CurrentDispatcher)).Cast<DispatcherTimer>().ToList();
        }

        // The widget's own handlers that Windows' static events hold.
        private static List<Delegate> SystemHandlers()
        {
            FieldInfo field = typeof(SystemEvents).GetField("_handlers", BindingFlags.Static | BindingFlags.NonPublic);
            Check.True(field != null, "this .NET has no SystemEvents._handlers, so the test can't find the handlers");
            var all = (IDictionary)field.GetValue(null);
            var own = new List<Delegate>();
            if (all == null) return own;
            foreach (IEnumerable list in all.Values)
                foreach (object item in list)
                {
                    FieldInfo call = item.GetType().GetField("_delegate", BindingFlags.Instance | BindingFlags.NonPublic);
                    Check.True(call != null, "this .NET has no SystemEventInvokeInfo._delegate");
                    var handler = (Delegate)call.GetValue(item);
                    if (handler.Method.DeclaringType.Assembly == typeof(LiveApp).Assembly) own.Add(handler);
                }
            return own;
        }

        [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr h, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool PostMessage(IntPtr h, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
    }
}
