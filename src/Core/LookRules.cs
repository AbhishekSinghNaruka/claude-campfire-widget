// How the numbers look: stage, logs, colours, rounding and hourglass times.
// Pure functions: no state, no clock reads, no I/O.

using System;

namespace Campfire
{
    public static class LookRules
    {
        // Percentage left: rounds down, but never shows 0 before the limit is used up.
        public static int Left(double usedPercent)
        {
            if (double.IsNaN(usedPercent))
                throw new ArgumentException("Used percentage is not a number.", "usedPercent");

            const double noise = 1e-9;             // floating point noise only
            double left = 100 - usedPercent;
            if (left <= noise) return 0;
            if (left < 1) return 1;
            return (int)Math.Min(100, Math.Floor(left + noise));
        }

        // The mascot's face follows whichever limit has less left.
        public static Stage StageFor(int fiveHourLeft, int weekLeft)
        {
            int left = Math.Min(fiveHourLeft, weekLeft);
            if (left <= 0) return Stage.Exhausted;
            if (left <= 25) return Stage.High;
            if (left <= 60) return Stage.Medium;
            return Stage.Low;
        }

        // Seven logs; a part-used log still shows.
        public static int Logs(int weekLeft)
        {
            return (Percent(weekLeft) * 7 + 99) / 100;
        }

        public static Tone ToneFor(int left)
        {
            if (left <= 10) return Tone.Red;
            if (left <= 25) return Tone.Amber;
            return Tone.White;
        }

        // The ring shows whichever limit has less left.
        public static int RingLeft(int fiveHourLeft, int weekLeft)
        {
            return Percent(Math.Min(fiveHourLeft, weekLeft));
        }

        public static string HoursText(DateTime? resetsAtUtc, DateTime nowUtc)
        {
            return TimeLeft(resetsAtUtc, nowUtc, TimeSpan.TicksPerHour, "h");
        }

        public static string DaysText(DateTime? resetsAtUtc, DateTime nowUtc)
        {
            return TimeLeft(resetsAtUtc, nowUtc, TimeSpan.TicksPerDay, "d");
        }

        private static int Percent(int value)
        {
            return Math.Max(0, Math.Min(100, value));
        }

        // Time until the reset in whole units, rounded up. "" if unknown or passed.
        private static string TimeLeft(DateTime? resetsAtUtc, DateTime nowUtc, long unitTicks, string suffix)
        {
            if (resetsAtUtc == null || resetsAtUtc.Value <= nowUtc) return "";
            long ticks = (resetsAtUtc.Value - nowUtc).Ticks;
            return ((ticks - 1) / unitTicks + 1) + suffix;
        }
    }
}
