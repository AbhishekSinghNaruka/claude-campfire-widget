using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace Campfire.Tests
{
    /// <summary>
    /// F12: when the next check happens (docs/SPEC.md section 6, docs/PLAN.md flows E, F, K and L).
    /// All data and the clock are made up. T0 is 2 January 2030, 06:00 UTC.
    /// "Rule n" is the agreed order: 1 paused, 2 never checked, 3 no window no check,
    /// 4 earliest of normal wait, asked or woke, reset, and 5 a changed clock.
    /// </summary>
    public static class F12CheckTimingTests
    {
        private static readonly DateTime T0 = new DateTime(2030, 1, 2, 6, 0, 0, DateTimeKind.Utc);
        private static readonly TimeSpan Tick = TimeSpan.FromTicks(1);

        // ---- Helpers

        private static DateTime Sec(double seconds) { return T0.AddSeconds(seconds); }
        private static DateTime Min(double minutes) { return T0.AddMinutes(minutes); }

        private static Reading Read(DateTime taken, DateTime? fiveResets, DateTime? weekResets)
        {
            Reading r = new Reading();
            r.TakenAtUtc = taken;
            r.FiveHour = new Limit { Name = "5-hour", UsedPercent = 30, ResetsAtUtc = fiveResets };
            r.Weekly = new Limit { Name = "Weekly", UsedPercent = 40, ResetsAtUtc = weekResets };
            return r;
        }

        // A good check ended at T0. Both resets are far ahead.
        private static TimingState Ok()
        {
            TimingState s = new TimingState();
            s.LastCheckUtc = T0;
            s.LastOutcome = CheckOutcome.Ok;
            s.LastGood = Read(T0, T0.AddHours(5), T0.AddDays(5));
            return s;
        }

        private static TimingState Failed(int failures)
        {
            TimingState s = Ok();
            s.LastOutcome = CheckOutcome.Failed;
            s.Failures = failures;
            return s;
        }

        private static TimingState WithResets(DateTime? five, DateTime? week)
        {
            TimingState s = Ok();
            s.LastGood = Read(T0, five, week);
            return s;
        }

        // Test 3b failed, and the last good check saw no window.
        private static TimingState NoWindow()
        {
            TimingState s = WithResets(null, T0.AddDays(5));
            s.CheckStartsWindow = true;
            return s;
        }

        private static string Snapshot(object o)
        {
            if (o == null) return "null";
            Type t = o.GetType();
            if (o is DateTime) return ((DateTime)o).Ticks + "/" + ((DateTime)o).Kind;
            if (t.IsPrimitive || t.IsEnum || o is string) return o.ToString();
            StringBuilder b = new StringBuilder("{");
            System.Collections.IEnumerable list = o as System.Collections.IEnumerable;
            if (list != null)
                foreach (object item in list) b.Append(Snapshot(item)).Append(',');
            else
                foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                    b.Append(f.Name).Append('=').Append(Snapshot(f.GetValue(o))).Append(';');
            return b.Append('}').ToString();
        }

        // Next, checked every time for leaving the state alone and never answering with the past.
        private static DateTime? Ask(TimingState s, DateTime now)
        {
            string before = Snapshot(s);
            Reading good = s.LastGood;
            DateTime? next = CheckTiming.Next(s, now);
            Check.Equal(before, Snapshot(s), "Next changed the state");
            Check.True(object.ReferenceEquals(good, s.LastGood), "Next replaced LastGood");
            Check.True(next == null || next.Value >= now, "Next answered with a time in the past");
            return next;
        }

        private static void Is(DateTime? expected, TimingState s, DateTime now, string what)
        {
            Check.Equal(expected, Ask(s, now), what);
        }

        private static bool May(TimingState s, DateTime now)
        {
            string before = Snapshot(s);
            bool may = CheckTiming.MayAsk(s, now);
            Check.Equal(before, Snapshot(s), "MayAsk changed the state");
            return may;
        }

        private static CheckResult Result(CheckOutcome outcome, Reading reading)
        {
            CheckResult r = new CheckResult();
            r.Outcome = outcome;
            r.Reading = reading;
            return r;
        }

        // ---- Rules 1 and 2

        public static void PausedBeatsEveryOtherRule()
        {
            TimingState never = new TimingState { Paused = true, AskedUtc = T0 };
            Is(null, never, T0, "paused, never checked");

            TimingState window = NoWindow();
            window.Paused = true;
            window.AskedUtc = Min(2);
            Is(null, window, Min(2), "paused, no window but asked");

            TimingState due = WithResets(Min(2), Min(3));
            due.Paused = true;
            due.AskedUtc = Min(2);
            due.WokeUtc = Min(2);
            Is(null, due, Min(30), "paused, everything due");
            Is(null, due, T0.AddMinutes(-10), "paused, clock changed");
        }

        public static void NeverCheckedMeansNow()
        {
            TimingState s = new TimingState();
            Is(T0, s, T0, "fresh state");
            s.OnBattery = true;
            s.Failures = 7;
            s.CheckStartsWindow = true;
            s.WokeUtc = Min(5);
            Is(T0, s, T0, "fresh state, test 3b failed");
        }

        // ---- Rule 4a: the normal wait and the failure wait

        public static void NormalWaitPluggedAndBattery()
        {
            TimingState s = Ok();
            Is(Min(5), s, T0, "plugged");
            Is(Min(5), s, Min(5) - Tick, "one tick before");
            Is(Min(5), s, Min(5), "exactly");
            Is(Min(5) + Tick, s, Min(5) + Tick, "one tick after");
            s.OnBattery = true;
            Is(Min(15), s, T0, "battery");
            Is(Min(15), s, Min(15) - Tick, "battery, one tick before");
            Is(Min(15) + Tick, s, Min(15) + Tick, "battery, one tick after");
        }

        public static void PluggingInAndOutBetweenCalls()
        {
            TimingState s = Ok();
            Is(Min(5), s, Min(1), "plugged");
            s.OnBattery = true;
            Is(Min(15), s, Min(2), "unplugged");
            s.OnBattery = false;
            Is(Min(5), s, Min(3), "plugged again");
            s.OnBattery = true;
            Is(Min(15), s, Min(8), "unplugged after the plugged time");
            s.OnBattery = false;
            Is(Min(9), s, Min(9), "plugged in when already due");
        }

        public static void EveryOutcomeButOkUsesTheFailureWait()
        {
            foreach (CheckOutcome outcome in Enum.GetValues(typeof(CheckOutcome)))
            {
                TimingState s = Ok();
                s.LastOutcome = outcome;
                s.Failures = outcome == CheckOutcome.Ok ? 0 : 3;
                Is(Min(outcome == CheckOutcome.Ok ? 5 : 15), s, T0, outcome.ToString());
                s.OnBattery = true;
                Is(Min(15), s, T0, outcome + " on battery");
            }
        }

        public static void FailureWaitDoublesUpToFifteenMinutes()
        {
            int[] failures = { int.MinValue, -1, 0, 1, 2, 3, 4, 5, 6, 7, 31, 32, 33, 34, 63, 64, 65, 66, 999, 1000, int.MaxValue - 1, int.MaxValue };
            foreach (int n in failures)
            {
                int plugged = n <= 1 ? 5 : n == 2 ? 10 : 15;
                int battery = 15;
                TimingState s = Failed(n);
                Is(Min(plugged), s, T0, "failures " + n);
                Is(Min(plugged), s, Min(plugged) - Tick, "failures " + n + ", one tick before");
                Is(Min(plugged) + Tick, s, Min(plugged) + Tick, "failures " + n + ", one tick after");
                s.OnBattery = true;
                Is(Min(battery), s, T0, "battery, failures " + n);
            }
        }

        // ---- Rule 4b: asked and woke, with the one-minute floor

        public static void AskedOrWokeAfterTheLastCheck()
        {
            for (int which = 0; which < 2; which++)
            {
                string name = which == 0 ? "asked" : "woke";
                Func<DateTime, TimingState> at = delegate(DateTime when)
                {
                    TimingState s = Ok();
                    if (which == 0) s.AskedUtc = when; else s.WokeUtc = when;
                    return s;
                };
                Is(Min(5), at(T0 - Tick), Sec(1), name + " before the last check");
                Is(Min(5), at(T0), Sec(1), name + " at the last check");
                Is(Sec(60), at(T0 + Tick), Sec(1), name + " one tick after");
                Is(Sec(60), at(Sec(30)), Sec(30), name + " within a minute");
                Is(Sec(60), at(Sec(60) - Tick), Sec(60) - Tick, name + " one tick under a minute");
                Is(Sec(60), at(Sec(60)), Sec(60), name + " at a minute");
                Is(Sec(60) + Tick, at(Sec(60) + Tick), Sec(60) + Tick, name + " one tick over a minute");
                Is(Min(3), at(Min(2)), Min(3), name + " earlier, asked for now");
            }
        }

        public static void AskedAndWokeTogether()
        {
            TimingState s = Ok();
            s.AskedUtc = Min(2);
            s.WokeUtc = Min(3);
            Is(Min(2), s, Min(1.5), "asked first");
            s.AskedUtc = Min(3);
            s.WokeUtc = Min(2);
            Is(Min(2), s, Min(1.5), "woke first");
            s.WokeUtc = T0;
            Is(Min(3), s, Min(1.5), "old wake ignored");
        }

        public static void AskedOrWokeBeatsTheFailureWait()
        {
            TimingState s = Failed(int.MaxValue);
            s.WokeUtc = Min(10);
            Is(Min(10), s, Min(10), "woke during a long wait");
            s.WokeUtc = null;
            s.AskedUtc = Sec(5);
            Is(Sec(60), s, Sec(5), "asked straight after a failure");
        }

        public static void ALaterWakeDoesNotDelayTheNormalCheck()
        {
            TimingState s = Ok();
            s.AskedUtc = Min(7);
            s.WokeUtc = Min(8);
            Is(Min(5), s, Min(1), "normal wait is earliest");
        }

        // ---- Rule 4c: resets

        public static void ResetPlusFiveSeconds()
        {
            TimingState five = WithResets(Min(2), T0.AddDays(5));
            Is(Min(2).AddSeconds(5), five, Min(1), "5-hour reset");
            Is(Min(2).AddSeconds(5), five, Min(2).AddSeconds(5) - Tick, "one tick before");
            Is(Min(2).AddSeconds(5) + Tick, five, Min(2).AddSeconds(5) + Tick, "one tick after, still due");
            Is(Min(8), five, Min(8), "due long ago, never the past");
            Is(Min(2).AddSeconds(5), WithResets(T0.AddHours(3), Min(2)), Min(1), "weekly reset");
            Is(Min(2).AddSeconds(5), WithResets(null, Min(2)), Min(1), "no 5-hour window");
            Is(Min(5), WithResets(null, null), Min(1), "no resets");
            TimingState none = Ok();
            none.LastGood.FiveHour = null;
            none.LastGood.Weekly = null;
            Is(Min(5), none, Min(1), "no limits");
            none.LastGood = null;
            Is(Min(5), none, Min(1), "no reading");
        }

        public static void ResetFarAwayDoesNotDelayTheNormalCheck()
        {
            Is(Min(5), WithResets(Min(5), null), T0, "reset at the normal time");
            Is(Min(5), WithResets(Min(5).AddSeconds(-5) + Tick, null), T0, "just after the normal time");
            Is(Min(5) - Tick, WithResets(Min(5).AddSeconds(-5) - Tick, null), T0, "just before the normal time");
        }

        public static void ResetWithinTheFirstMinuteWaitsForIt()
        {
            Is(Sec(60), WithResets(Sec(10), null), Sec(1), "early reset");
            Is(Sec(60), WithResets(Sec(55) - Tick, null), Sec(1), "one tick under");
            Is(Sec(60), WithResets(Sec(55), null), Sec(1), "exactly a minute");
            Is(Sec(60) + Tick, WithResets(Sec(55) + Tick, null), Sec(1), "one tick over");
        }

        public static void ResetMustBeAfterTheReadingWasTaken()
        {
            // The check ended 2 seconds after the reading was taken, so a reset at TakenAtUtc plus
            // 5 seconds would still be ahead of the last check.
            TimingState s = Ok();
            s.LastGood = Read(T0.AddSeconds(-2), T0.AddSeconds(-2), null);
            Is(Min(5), s, Sec(1), "reset at the reading");
            s.LastGood.FiveHour.ResetsAtUtc = T0.AddSeconds(-2) - Tick;
            Is(Min(5), s, Sec(1), "reset before the reading");
            s.LastGood.FiveHour.ResetsAtUtc = T0.AddSeconds(-2) + Tick;
            Is(Sec(60), s, Sec(1), "reset one tick after the reading");
        }

        public static void ResetCountsOnlyUntilOneCheckAtOrAfterIt()
        {
            DateTime moment = Min(10).AddSeconds(5);
            TimingState s = Failed(2);
            s.LastGood = Read(T0, Min(10), T0.AddDays(5));
            s.LastCheckUtc = moment - Tick;
            Is(moment - Tick + TimeSpan.FromSeconds(60), s, moment, "checked one tick too soon");
            s.LastCheckUtc = moment;
            Is(moment.AddMinutes(10), s, moment, "checked exactly then");
            s.LastCheckUtc = moment + Tick;
            Is(moment.AddMinutes(10) + Tick, s, moment + Tick, "checked one tick later");
        }

        public static void TheOtherResetStillCounts()
        {
            TimingState s = Failed(3);
            s.LastGood = Read(T0, Min(10), Min(14));
            Is(Min(10).AddSeconds(5), s, Min(1), "first reset");
            s.LastCheckUtc = Min(10).AddSeconds(5);
            Is(Min(14).AddSeconds(5), s, Min(11), "then the weekly one");
            s.LastCheckUtc = Min(14).AddSeconds(5);
            Is(Min(29).AddSeconds(5), s, Min(15), "then the failure wait");

            s.LastGood = Read(T0, Min(14), Min(10));
            s.LastCheckUtc = Min(10).AddSeconds(5);
            Is(Min(14).AddSeconds(5), s, Min(11), "weekly first");
        }

        public static void ResetsCloseTogetherKeepOneMinuteApart()
        {
            TimingState s = Failed(3);
            s.LastGood = Read(T0, Min(10), Min(10).AddSeconds(10));
            s.LastCheckUtc = Min(10).AddSeconds(5);
            Is(Min(10).AddSeconds(65), s, Min(10).AddSeconds(6), "second reset held back");
            s.LastCheckUtc = Min(10).AddSeconds(65);
            Is(Min(25).AddSeconds(65), s, Min(10).AddSeconds(66), "then the failure wait");
        }

        public static void ResetAgainstAskedAndWoke()
        {
            TimingState s = WithResets(Min(3), null);
            s.AskedUtc = Min(2);
            Is(Min(2), s, Min(1.5), "asked before the reset");
            s.AskedUtc = Min(4);
            Is(Min(3).AddSeconds(5), s, Min(1.5), "reset before the click");
            s.AskedUtc = null;
            s.WokeUtc = Min(4);
            Is(Min(4), s, Min(4), "woke after the reset");
        }

        // ---- Rule 3: no window, no check

        public static void NoWindowMeansNoAutomaticCheck()
        {
            TimingState s = NoWindow();
            Is(null, s, T0, "no reset time");
            Is(null, s, T0.AddDays(1), "a day later");
            s.LastGood.FiveHour = null;
            Is(null, s, T0, "no 5-hour limit");
            s.LastGood = Read(T0, Min(10), Min(20));
            Is(null, s, Min(10) + Tick, "window just ended, weekly reset ahead");
            Is(null, s, Min(30), "both passed");
            s.WokeUtc = Min(30);
            Is(null, s, Min(30), "waking does not count");
            s.OnBattery = true;
            Is(null, s, Min(30), "battery");
        }

        public static void ARunningWindowIsCheckedNormally()
        {
            TimingState s = NoWindow();
            s.LastGood = Read(T0, Min(10), null);
            Is(Min(5), s, T0, "window running");
            s.LastGood.FiveHour.ResetsAtUtc = Min(2) + Tick;
            Is(Min(2).AddSeconds(5) + Tick, s, Min(2), "one tick left");
            s.LastGood.FiveHour.ResetsAtUtc = Min(2) - Tick;
            Is(null, s, Min(2), "one tick past");
        }

        public static void RuleThreeNeedsAFailedTest()
        {
            foreach (bool? starts in new bool?[] { null, false })
            {
                TimingState s = NoWindow();
                s.CheckStartsWindow = starts;
                Is(Min(5), s, T0, "test 3b " + starts);
            }
        }

        public static void NoWindowWhateverTheLastOutcome()
        {
            foreach (CheckOutcome outcome in Enum.GetValues(typeof(CheckOutcome)))
            {
                TimingState s = WithResets(Min(2), T0.AddDays(5));
                s.CheckStartsWindow = true;
                s.LastOutcome = outcome;
                s.Failures = outcome == CheckOutcome.Ok ? 0 : 1;
                Is(null, s, Min(2) + Tick, outcome + ", window ended");
                Is(null, s, T0.AddHours(7), outcome + ", hours later");
                s.WokeUtc = T0.AddHours(7);
                Is(null, s, T0.AddHours(7), outcome + ", woke");
                s.AskedUtc = T0.AddHours(8);
                Is(T0.AddHours(8), s, T0.AddHours(8), outcome + ", click");
            }
        }

        public static void WithoutAReadingTheOrdinaryRulesApply()
        {
            foreach (CheckOutcome outcome in Enum.GetValues(typeof(CheckOutcome)))
            {
                TimingState s = NoWindow();
                s.LastGood = null;
                s.LastOutcome = outcome;
                s.Failures = outcome == CheckOutcome.Ok ? 0 : 2;
                Is(Min(outcome == CheckOutcome.Ok ? 5 : 10), s, T0, outcome.ToString());
                s.WokeUtc = Min(2);
                Is(Min(2), s, Min(2), outcome + ", woke");
            }
        }

        public static void AWindowResettingExactlyNowDoesNotRun()
        {
            TimingState s = WithResets(Min(2), null);
            s.CheckStartsWindow = true;
            Is(Min(2).AddSeconds(5), s, Min(2) - Tick, "one tick before the reset");
            Is(null, s, Min(2), "exactly at the reset");
        }

        public static void AClickWorksWithoutAWindow()
        {
            TimingState s = NoWindow();
            s.AskedUtc = T0 - Tick;
            Is(null, s, T0, "click before the last check");
            s.AskedUtc = T0;
            Is(null, s, T0, "click at the last check");
            s.AskedUtc = T0 + Tick;
            Is(Sec(60), s, Sec(1), "click one tick after");
            s.AskedUtc = Sec(30);
            Is(Sec(60), s, Sec(30), "click within a minute");
            s.AskedUtc = Sec(60) + Tick;
            Is(Sec(60) + Tick, s, Sec(60) + Tick, "click after a minute");
            s.AskedUtc = Min(20);
            s.WokeUtc = Min(10);
            Is(Min(20), s, Min(15), "the click's time, not the wake's");
            Is(Min(25), s, Min(25), "never the past");
        }

        // ---- Rule 5: a changed clock

        public static void LastCheckInTheFuture()
        {
            TimingState s = Ok();
            Is(Min(5), s, T0.AddMinutes(-1), "exactly a minute ahead");
            Is(Min(5), s, T0.AddMinutes(-1) + Tick, "one tick under");
            Is(T0.AddMinutes(-1) - Tick, s, T0.AddMinutes(-1) - Tick, "one tick over");
            TimingState f = Failed(int.MaxValue);
            f.OnBattery = true;
            f.LastGood = Read(T0, Min(10), null);
            Is(T0.AddHours(-3), f, T0.AddHours(-3), "three hours ahead");
        }

        public static void ChangedClockBeatsNoWindow()
        {
            DateTime now = T0.AddHours(-1);
            TimingState s = NoWindow();
            Is(now, s, now, "no window and a changed clock");
            s.AskedUtc = T0 + Tick;
            Is(now, s, now, "asked as well");
            s.AskedUtc = null;
            Is(null, s, T0.AddMinutes(-1), "exactly a minute ahead is no changed clock");
            Is(T0.AddMinutes(-1) - Tick, s, T0.AddMinutes(-1) - Tick, "one tick over");
            s.Paused = true;
            Is(null, s, now, "paused still wins");
        }

        // ---- Record

        public static void RecordEveryOutcome()
        {
            foreach (CheckOutcome outcome in Enum.GetValues(typeof(CheckOutcome)))
            {
                TimingState s = Failed(4);
                s.Paused = true;
                s.OnBattery = true;
                s.AskedUtc = Min(1);
                s.WokeUtc = Min(2);
                s.CheckStartsWindow = true;
                Reading old = s.LastGood;
                Reading fresh = Read(Min(3), Min(100), Min(200));
                TimingState expected = Failed(outcome == CheckOutcome.Ok ? 0 : 5);
                expected.Paused = true;
                expected.OnBattery = true;
                expected.AskedUtc = Min(1);
                expected.WokeUtc = Min(2);
                expected.CheckStartsWindow = true;
                expected.LastCheckUtc = Min(3);
                expected.LastOutcome = outcome;
                expected.LastGood = outcome == CheckOutcome.Ok ? fresh : old;

                // A reading with a failed outcome must be ignored.
                CheckResult result = Result(outcome, fresh);
                string before = Snapshot(result);
                CheckTiming.Record(s, result, Min(3));
                Check.Equal(Snapshot(expected), Snapshot(s), outcome.ToString());
                Check.True(object.ReferenceEquals(expected.LastGood, s.LastGood), outcome + ": LastGood");
                Check.Equal(before, Snapshot(result), outcome + ": the result changed");
            }
        }

        public static void RecordCountsFailuresAndStopsAtOneThousand()
        {
            TimingState s = new TimingState();
            for (int i = 1; i <= 1005; i++)
            {
                CheckTiming.Record(s, Result(CheckOutcome.TimedOut, null), Min(i));
                Check.Equal(Math.Min(i, 1000), s.Failures, "failure " + i);
            }
            Check.True(s.LastGood == null, "no reading yet");
            s.Failures = int.MaxValue;
            CheckTiming.Record(s, Result(CheckOutcome.Failed, null), T0);
            Check.Equal(1000, s.Failures, "int.MaxValue");
            CheckTiming.Record(s, Result(CheckOutcome.Ok, Read(T0, null, null)), T0);
            Check.Equal(0, s.Failures, "after a good check");
        }

        public static void NextAndMayAskRejectNull()
        {
            Throws(delegate { CheckTiming.Next(null, T0); }, "Next, null state");
            Throws(delegate { CheckTiming.MayAsk(null, T0); }, "MayAsk, null state");
        }

        public static void RecordRejectsNull()
        {
            Throws(delegate { CheckTiming.Record(null, Result(CheckOutcome.Failed, null), T0); }, "null state");
            TimingState s = Ok();
            string before = Snapshot(s);
            Throws(delegate { CheckTiming.Record(s, null, Min(1)); }, "null result");
            Check.Equal(before, Snapshot(s), "a rejected call changed the state");
        }

        private static void Throws(Action action, string what)
        {
            try { action(); }
            catch (ArgumentNullException) { return; }
            catch (Exception e) { throw new Exception(what + ": threw " + e.GetType().Name); }
            throw new Exception(what + ": nothing thrown");
        }

        // ---- MayAsk

        public static void MayAskOnceAMinute()
        {
            TimingState s = Ok();
            Check.True(!May(s, T0), "straight after");
            Check.True(!May(s, Sec(60) - Tick), "one tick under a minute");
            Check.True(May(s, Sec(60)), "exactly a minute");
            Check.True(May(s, Sec(60) + Tick), "one tick over");
            Check.True(May(s, T0 - Tick), "last check one tick ahead");
            Check.True(May(s, T0.AddSeconds(-30)), "last check ahead");
            Check.True(May(s, T0.AddHours(-2)), "last check far ahead");
            Check.True(May(new TimingState(), T0), "never checked");
        }

        public static void MayAskIgnoresWaitsAndWindowsButNotPaused()
        {
            TimingState s = Failed(int.MaxValue);
            s.OnBattery = true;
            Check.True(May(s, Sec(60)), "during a failure wait");
            Check.True(May(NoWindow(), Sec(60)), "without a window");
            s.Paused = true;
            Check.True(!May(s, Min(30)), "paused");
            Check.True(!May(new TimingState { Paused = true }, T0), "paused, never checked");
        }

        // ---- Days, played with a made-up clock

        // Plays the app: waits until Next says, asks again, then checks. Checks take no time.
        private sealed class App
        {
            public readonly TimingState S = new TimingState();
            public readonly List<DateTime> Checks = new List<DateTime>();
            public DateTime Now = T0;
            public Func<DateTime, CheckResult> Claude;

            public void RunUntil(DateTime end)
            {
                for (int step = 0; step < 100000; step++)
                {
                    DateTime? next = Ask(S, Now);
                    if (next == null || next.Value >= end) { Now = end; return; }
                    if (next.Value > Now)
                    {
                        Now = next.Value;
                        continue;          // ask again when the timer fires
                    }
                    if (Checks.Count > 0)
                        Check.True(Now - Checks[Checks.Count - 1] >= TimeSpan.FromSeconds(60), "two checks within a minute at " + Now);
                    Checks.Add(Now);
                    CheckTiming.Record(S, Claude(Now), Now);
                }
                throw new Exception("the app never stopped checking");
            }

            public void Lock() { S.Paused = true; }
            public void Unlock() { S.Paused = false; S.WokeUtc = Now; }
            public void Click() { Check.True(May(S, Now), "click refused"); S.AskedUtc = Now; }

            // The checks from a time on, in seconds after T0.
            public string Since(DateTime from)
            {
                List<string> times = new List<string>();
                foreach (DateTime c in Checks)
                    if (c >= from) times.Add(((c - T0).Ticks / TimeSpan.TicksPerSecond).ToString());
                return string.Join(" ", times.ToArray());
            }
        }

        private static string Minutes(params int[] minutes)
        {
            return string.Join(" ", Array.ConvertAll(minutes, delegate(int m) { return (m * 60).ToString(); }));
        }

        private static CheckResult Good(DateTime now, DateTime? five, DateTime? week)
        {
            return Result(CheckOutcome.Ok, Read(now, five, week));
        }

        private static App NewApp(DateTime? five, DateTime? week)
        {
            App app = new App();
            app.Claude = delegate(DateTime now) { return Good(now, five, week); };
            return app;
        }

        public static void ANormalDay()
        {
            foreach (bool battery in new bool[] { false, true })
            {
                App app = NewApp(T0.AddDays(2), T0.AddDays(5));
                app.S.OnBattery = battery;
                app.RunUntil(T0.AddDays(1));
                Check.Equal(battery ? 96 : 288, app.Checks.Count, "checks in a day, battery " + battery);
            }
        }

        public static void ANightLockedThenUnlocked()
        {
            App app = NewApp(T0.AddHours(3), T0.AddDays(5));
            app.RunUntil(Min(1));
            app.Lock();
            app.RunUntil(T0.AddHours(9));
            Check.Equal(1, app.Checks.Count, "checks while locked");
            app.Unlock();
            app.RunUntil(T0.AddHours(9).AddMinutes(11));
            Check.Equal(Minutes(540, 545, 550), app.Since(Min(1)), "after unlocking");
        }

        public static void SixHoursWithoutInternet()
        {
            foreach (bool battery in new bool[] { false, true })
            {
                App app = new App();
                app.S.OnBattery = battery;
                app.Claude = delegate(DateTime now)
                {
                    bool down = now > T0 && now <= Min(361);
                    return down ? Result(CheckOutcome.NoLimits, null) : Good(now, T0.AddDays(2), T0.AddDays(5));
                };
                app.RunUntil(Min(436));
                string expected = battery
                    ? Minutes(0, 15, 30, 45, 60, 75, 90, 105, 120, 135, 150, 165, 180, 195, 210, 225, 240, 255, 270,
                        285, 300, 315, 330, 345, 360, 375, 390, 405, 420, 435)
                    : Minutes(0, 5, 10, 20, 35, 50, 65, 80, 95, 110, 125, 140, 155, 170, 185, 200, 215, 230, 245, 260,
                        275, 290, 305, 320, 335, 350, 365, 370, 375, 380, 385, 390, 395, 400, 405, 410, 415, 420, 425, 430, 435);
                Check.Equal(expected, app.Since(T0), "battery " + battery);
                Check.Equal(0, app.S.Failures, "recovered");
            }
        }

        // The 5-hour window resets 12 minutes in.
        private static App ResetApp(Func<DateTime, CheckResult> after)
        {
            App app = new App();
            app.Claude = delegate(DateTime now)
            {
                return now < Min(12) ? Good(now, Min(12), T0.AddDays(5)) : after(now);
            };
            return app;
        }

        public static void AResetWithAGoodAnswer()
        {
            App app = ResetApp(delegate(DateTime now) { return Good(now, Min(312), T0.AddDays(5)); });
            app.RunUntil(Min(28));
            Check.Equal("0 300 600 725 1025 1325 1625", app.Since(T0), "good answer");
        }

        public static void AResetWithAFailedAnswer()
        {
            App app = ResetApp(delegate(DateTime now) { return Result(CheckOutcome.Failed, null); });
            app.RunUntil(Min(150));
            Check.Equal("0 300 600 725 1025 1625 2525 3425 4325 5225 6125 7025 7925 8825", app.Since(T0), "failed answer");
        }

        public static void AResetWithAnUnchangedAnswer()
        {
            App app = ResetApp(delegate(DateTime now) { return Good(now, Min(12), T0.AddDays(5)); });
            app.RunUntil(Min(28));
            Check.Equal("0 300 600 725 1025 1325 1625", app.Since(T0), "unchanged answer");
        }

        public static void AResetJustAfterANormalCheck()
        {
            App app = NewApp(Sec(630), T0.AddDays(5));
            app.RunUntil(Min(22));
            Check.Equal("0 300 600 660 960 1260", app.Since(T0), "held back to a minute");
        }

        public static void BothResetsCloseTogether()
        {
            // 5-hour at 12:00, weekly 10 seconds later.
            foreach (bool works in new bool[] { true, false })
            {
                App app = new App();
                app.Claude = delegate(DateTime now)
                {
                    if (now < Min(12)) return Good(now, Min(12), Sec(730));
                    if (!works) return Result(CheckOutcome.TimedOut, null);
                    return Good(now, Min(312), now < Sec(730) ? Sec(730) : T0.AddDays(7));
                };
                app.RunUntil(Min(29));
                Check.Equal(works ? "0 300 600 725 785 1085 1385 1685" : "0 300 600 725 785 1385",
                    app.Since(T0), "works " + works);
            }
        }

        public static void AnEveningWithoutInternetWhileTheWindowEnds()
        {
            App app = new App();
            app.S.CheckStartsWindow = true;
            app.Claude = delegate(DateTime now)
            {
                return now > T0 ? Result(CheckOutcome.NoLimits, null) : Good(now, Min(150), T0.AddDays(5));
            };
            app.RunUntil(T0.AddHours(8));
            Check.Equal(Minutes(0, 5, 10, 20, 35, 50, 65, 80, 95, 110, 125, 140), app.Since(T0), "no check after the window ended");

            app.Lock();
            app.RunUntil(T0.AddHours(9));
            app.Unlock();
            app.RunUntil(T0.AddHours(10));
            Check.Equal(12, app.Checks.Count, "no check on unlocking");

            app.Click();
            app.RunUntil(T0.AddHours(12));
            Check.Equal("36000", app.Since(T0.AddHours(10)), "one check for a click that fails");
        }

        public static void NoWindowFromAResetUntilAClickFindsOne()
        {
            App app = new App();
            app.S.CheckStartsWindow = true;
            DateTime? window = Min(12);
            app.Claude = delegate(DateTime now)
            {
                return Good(now, now < Min(12) ? Min(12) : window > now ? window : null, T0.AddDays(5));
            };
            window = null;
            app.RunUntil(T0.AddHours(8));
            Check.Equal("0 300 600", app.Since(T0), "no check after the window ended");

            app.Lock();
            app.RunUntil(T0.AddHours(9));
            app.Unlock();
            app.RunUntil(T0.AddHours(10));
            Check.Equal(3, app.Checks.Count, "no check on unlocking");

            app.Click();
            app.RunUntil(T0.AddHours(11));
            Check.Equal("36000", app.Since(T0.AddHours(10)), "one check for a click that finds nothing");

            window = T0.AddHours(16);
            app.Click();
            app.RunUntil(T0.AddHours(11).AddMinutes(16));
            Check.Equal(Minutes(660, 665, 670, 675), app.Since(T0.AddHours(11)), "a new window, checked again");
        }
    }
}
