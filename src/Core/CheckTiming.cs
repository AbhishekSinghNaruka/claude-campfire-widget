// Decides when the next check happens (SPEC.md section 6, "How often").
// Pure functions: the caller passes the time in, and nothing is remembered between calls.

using System;

namespace Campfire
{
    public sealed class TimingState                // plain data, filled in by the app
    {
        public DateTime? LastCheckUtc;             // when the last check ended, whatever came out
        public CheckOutcome LastOutcome;           // of that check
        public int Failures;                       // checks in a row that were not Ok
        public Reading LastGood;                   // null: none yet
        public bool Paused;                        // locked or asleep
        public bool OnBattery;
        public DateTime? AskedUtc;                 // the owner's click, "Check now" or a finished sign-in
        public DateTime? WokeUtc;                  // unlocking or waking
        public bool? CheckStartsWindow;            // test 3b; null: not settled
    }

    public static class CheckTiming
    {
        private const int PluggedInMinutes = 5;
        private const int BatteryMinutes = 15;
        private const int LongestMinutes = 60;
        private const int MostFailures = 1000;
        // Claude Code repeats its answer this long, so an earlier check gains nothing.
        private static readonly TimeSpan Shortest = TimeSpan.FromSeconds(60);
        // Gives Claude time to have the new numbers.
        private static readonly TimeSpan AfterReset = TimeSpan.FromSeconds(5);
        // A last check further ahead than this means the laptop's clock was set back.
        private static readonly TimeSpan ClockSlack = TimeSpan.FromMinutes(1);

        /// <summary>When to check next, never before nowUtc; null means don't check for now.</summary>
        public static DateTime? Next(TimingState state, DateTime nowUtc)
        {
            if (state == null) throw new ArgumentNullException("state");
            if (state.Paused) return null;
            if (state.LastCheckUtc == null) return nowUtc;
            DateTime last = state.LastCheckUtc.Value;

            // Comes first: with the clock set back, even a new click would look older than the last check.
            if (last - nowUtc > ClockSlack) return nowUtc;

            DateTime floor = Plus(last, Shortest);

            // Test 3b failed: an automatic check would start a window. A click must still work,
            // or the widget could never notice that Claude is in use again.
            if (state.CheckStartsWindow == true && state.LastGood != null && !WindowRuns(state.LastGood, nowUtc))
            {
                if (!(state.AskedUtc > last)) return null;
                return Later(Later(state.AskedUtc.Value, floor), nowUtc);
            }

            DateTime next = Plus(last, Wait(state));
            if (state.AskedUtc > last) next = Earlier(next, state.AskedUtc.Value);
            if (state.WokeUtc > last) next = Earlier(next, state.WokeUtc.Value);
            if (state.LastGood != null)
            {
                next = AtReset(next, state.LastGood.FiveHour, state.LastGood.TakenAtUtc, last);
                next = AtReset(next, state.LastGood.Weekly, state.LastGood.TakenAtUtc, last);
            }
            return Later(Later(next, floor), nowUtc);
        }

        /// <summary>Notes how a check ended.</summary>
        public static void Record(TimingState state, CheckResult result, DateTime nowUtc)
        {
            if (state == null) throw new ArgumentNullException("state");
            if (result == null) throw new ArgumentNullException("result");

            state.LastCheckUtc = nowUtc;
            state.LastOutcome = result.Outcome;
            if (result.Outcome == CheckOutcome.Ok)
            {
                state.Failures = 0;
                state.LastGood = result.Reading;
            }
            else
            {
                state.Failures = state.Failures < MostFailures ? state.Failures + 1 : MostFailures;
            }
        }

        /// <summary>Whether a click may start a check now.</summary>
        public static bool MayAsk(TimingState state, DateTime nowUtc)
        {
            if (state == null) throw new ArgumentNullException("state");
            if (state.Paused) return false;
            if (state.LastCheckUtc == null) return true;
            DateTime last = state.LastCheckUtc.Value;
            // A time in the future must not block, or a changed clock would lock the click out.
            return last > nowUtc || nowUtc - last >= Shortest;
        }

        // The normal wait, doubled for each failure after the first.
        private static TimeSpan Wait(TimingState state)
        {
            int minutes = state.OnBattery ? BatteryMinutes : PluggedInMinutes;
            if (state.LastOutcome != CheckOutcome.Ok)
            {
                // Stops at the longest wait, so a huge count can't overflow.
                for (int i = 1; i < state.Failures && minutes < LongestMinutes; i++) minutes *= 2;
            }
            return TimeSpan.FromMinutes(Math.Min(minutes, LongestMinutes));
        }

        // Brings the check forward to a limit's reset. A reset counts only until one check has ended
        // at or after it, so a failure or a late reset doesn't cause a check every minute.
        private static DateTime AtReset(DateTime next, Limit limit, DateTime takenUtc, DateTime last)
        {
            if (limit == null || !(limit.ResetsAtUtc > takenUtc)) return next;
            DateTime due = Plus(limit.ResetsAtUtc.Value, AfterReset);
            return due > last ? Earlier(next, due) : next;
        }

        private static bool WindowRuns(Reading reading, DateTime nowUtc)
        {
            return reading.FiveHour != null && reading.FiveHour.ResetsAtUtc > nowUtc;
        }

        // Stops at the last possible time instead of throwing.
        private static DateTime Plus(DateTime time, TimeSpan add)
        {
            return DateTime.MaxValue - time > add ? time + add : DateTime.MaxValue;
        }

        private static DateTime Earlier(DateTime a, DateTime b) { return a < b ? a : b; }
        private static DateTime Later(DateTime a, DateTime b) { return a > b ? a : b; }
    }
}
