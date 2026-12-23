// Works out whether a limit runs out before its reset (SPEC.md section 4, Forecast rules).
// Pure functions: the caller passes the time in, and nothing passed in is changed.

using System;

namespace Campfire
{
    public static class Forecast
    {
        // A fall this large before the reset time means a free reset was used.
        private const double FreeResetFall = 5;
        // Lets 32.3 - 27.3, which is 4.999999999999996 in floating point, count as 5.
        private const double Tolerance = 1e-9;
        // The same window's reset time may differ this much between two reports.
        private static readonly TimeSpan ResetWobble = TimeSpan.FromMinutes(5);

        /// <summary>Returns where the average pace starts, or null when no window is running.</summary>
        public static ForecastMemory Update(ForecastMemory old, Limit now, DateTime nowUtc, TimeSpan window)
        {
            if (now == null || now.ResetsAtUtc == null) return null;
            DateTime reset = now.ResetsAtUtc.Value;

            if (old != null && old.ResetsAtUtc != null)
            {
                DateTime oldReset = old.ResetsAtUtc.Value;
                bool freeReset = nowUtc < oldReset
                    && old.LastUsed - now.UsedPercent >= FreeResetFall - Tolerance;
                if (freeReset) return Remember(nowUtc, now.UsedPercent, now);

                bool sameWindow = (reset - oldReset).Duration() <= ResetWobble;
                if (sameWindow) return Remember(old.StartUtc, old.UsedAtStart, now);
            }
            return Remember(reset - window, 0, now);
        }

        /// <summary>
        /// Returns when the limit runs out at the average pace, not rounded.
        /// Null: too early to say, nothing being used, already used up, or it lasts until the reset.
        /// nowUtc must be the moment the reading was taken (Reading.TakenAtUtc), not the clock,
        /// or the forecast slides between checks. memory must already be updated with the same reading.
        /// </summary>
        public static DateTime? RunsOutUtc(ForecastMemory memory, Limit now, DateTime nowUtc, TimeSpan window)
        {
            if (memory == null || now == null || now.ResetsAtUtc == null) return null;

            TimeSpan untilReset = now.ResetsAtUtc.Value - nowUtc;
            TimeSpan elapsed = nowUtc - memory.StartUtc;
            TimeSpan silence = TimeSpan.FromHours(window < TimeSpan.FromDays(1) ? 1 : 24);
            double gained = now.UsedPercent - memory.UsedAtStart;
            if (untilReset <= TimeSpan.Zero || elapsed < silence) return null;
            if (now.UsedPercent >= 100 || gained <= 0) return null;

            // Compared before it is added: a tiny gain gives a time too far away for a DateTime.
            double ticksLeft = (100 - now.UsedPercent) * elapsed.Ticks / gained;
            if (ticksLeft >= untilReset.Ticks) return null;
            return nowUtc.AddTicks((long)ticksLeft);
        }

        /// <summary>Rounds to the nearest step on the clock. A tie goes up.</summary>
        public static DateTime Round(DateTime localTime, TimeSpan step)
        {
            long past = localTime.Ticks % step.Ticks;
            bool up = past >= step.Ticks - past;
            return localTime.AddTicks(up ? step.Ticks - past : -past);
        }

        private static ForecastMemory Remember(DateTime startUtc, double usedAtStart, Limit now)
        {
            return new ForecastMemory
            {
                StartUtc = startUtc,
                UsedAtStart = usedAtStart,
                ResetsAtUtc = now.ResetsAtUtc,
                LastUsed = now.UsedPercent
            };
        }
    }
}
