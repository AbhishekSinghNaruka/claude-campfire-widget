using System;

namespace Campfire.Tests
{
    /// <summary>
    /// F04: average pace, free resets and rounding (docs/SPEC.md section 4, docs/PLAN.md section 5).
    /// All data is made up. Times are UTC on 1 January 2030 unless a day is given.
    /// </summary>
    public static class F04ForecastTests
    {
        private static readonly TimeSpan FiveHours = TimeSpan.FromHours(5);
        private static readonly TimeSpan Week = TimeSpan.FromDays(7);
        private static readonly TimeSpan FiveMinutes = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan OneHour = TimeSpan.FromHours(1);

        // ---- Update: a new window starts at reset minus window, with 0 used

        public static void FirstCheckMidWindowStartsAtWindowStart()
        {
            MemoryIs(At(10), 0, At(15), 60, Update(null, 60, At(12), At(15)));                  // 15:00 - 5 h
            MemoryIs(Day(1), 0, Day(8), 20, Forecast.Update(null, Used(20, Day(8)), Day(3), Week)); // 8 Jan - 7 days
        }

        public static void MemoryWithoutResetTimeStartsAtWindowStart()
        {
            MemoryIs(At(10), 0, At(15), 61, Update(Memory(At(10), 0, null, 60), 61, At(12), At(15)));
        }

        public static void NewWindowAfterOldOneEnded()
        {
            MemoryIs(At(15, 30), 0, At(20, 30), 2, Update(M(), 2, At(16), At(20, 30)));         // 20:30 - 5 h
        }

        public static void SmallFallWithMovedResetIsNewWindow()
        {
            MemoryIs(At(12), 0, At(17), 1, Update(M(3), 1, At(12, 30), At(17)));                // fall 2; 17:00 - 5 h
        }

        public static void NoWindowRunningGivesNoMemory()
        {
            Check.True(Forecast.Update(M(), null, At(12), FiveHours) == null, "no limit");
            Check.True(Update(M(), 60, At(12), null) == null, "no reset time");
            Check.True(Forecast.Update(null, null, At(12), FiveHours) == null, "no memory and no limit");
        }

        // ---- Update: the same window keeps its start

        public static void ResetTimeWobbleIsSameWindow()
        {
            MemoryIs(At(10), 0, At(15, 0, 30), 61, Update(M(), 61, At(12, 5), At(15, 0, 30)));
            MemoryIs(At(10), 0, At(14, 59, 40), 61, Update(M(), 61, At(12, 5), At(14, 59, 40)));
        }

        public static void ResetMovedFiveMinutesIsSameWindowButOneSecondMoreIsNew()
        {
            MemoryIs(At(10), 0, At(15, 5), 61, Update(M(), 61, At(12, 5), At(15, 5)));
            MemoryIs(At(10, 5, 1), 0, At(15, 5, 1), 61, Update(M(), 61, At(12, 5), At(15, 5, 1)));
            MemoryIs(At(10), 0, At(14, 55), 61, Update(M(), 61, At(12, 5), At(14, 55)));
            MemoryIs(At(9, 54, 59), 0, At(14, 54, 59), 61, Update(M(), 61, At(12, 5), At(14, 54, 59)));
        }

        public static void NormalCheckAfterFreeResetKeepsItsStart()
        {
            MemoryIs(At(12, 30), 5, At(15), 20, Update(AfterFreeReset(), 20, At(12, 35), At(15)));
            MemoryIs(Day(3), 10, Day(8), 20, Forecast.Update(Memory(Day(3), 10, Day(8), 10), Used(20, Day(8)), Day(4), Week));
        }

        public static void ClockMovedBackIsSameWindow()
        {
            MemoryIs(At(10), 0, At(15), 60, Update(M(), 60, At(9), At(15)));
        }

        public static void UsedOver100IsStoredAsGiven()
        {
            MemoryIs(At(10), 0, At(15), 104, Update(M(), 104, At(12, 30), At(15)));
        }

        // ---- Update: a fall of 5 points before the reset time is a free reset

        public static void BigFallIsFreeReset()
        {
            MemoryIs(At(12, 30), 5, At(15), 5, Update(M(), 5, At(12, 30), At(15)));             // fall 55
        }

        public static void FallOfFiveOrSixIsFreeResetButFourPointNineIsNot()
        {
            MemoryIs(At(10), 0, At(15), 35.1, Update(M(40), 35.1, At(12, 30), At(15)));         // fall 4.9
            MemoryIs(At(12, 30), 35, At(15), 35, Update(M(40), 35, At(12, 30), At(15)));        // fall 5
            MemoryIs(At(12, 30), 34, At(15), 34, Update(M(40), 34, At(12, 30), At(15)));        // fall 6
        }

        public static void FallOfFiveSurvivesFloatingPoint()
        {
            // 32.3 - 27.3 is 4.999999999999996 in floating point
            MemoryIs(At(12, 30), 27.3, At(15), 27.3, Update(M(32.3), 27.3, At(12, 30), At(15)));
        }

        public static void FallsAreMeasuredFromTheLatestValue()
        {
            // 40, 36, 32: two falls of 4 never add up
            ForecastMemory second = Update(M(40), 36, At(12, 30), At(15));
            MemoryIs(At(10), 0, At(15), 36, second);
            MemoryIs(At(10), 0, At(15), 32, Update(second, 32, At(12, 35), At(15)));

            // 40, 37, 32: a fall of 3, then of 5
            second = Update(M(40), 37, At(12, 30), At(15));
            MemoryIs(At(10), 0, At(15), 37, second);
            MemoryIs(At(12, 35), 32, At(15), 32, Update(second, 32, At(12, 35), At(15)));
        }

        public static void FreeResetWinsWhenResetTimeAlsoMoved()
        {
            // starts now (12:30), not at 17:00 - 5 h = 12:00
            MemoryIs(At(12, 30), 0, At(17), 0, Update(M(), 0, At(12, 30), At(17)));
        }

        public static void FallAtTheResetTimeIsNotEarly()
        {
            MemoryIs(At(10), 0, At(15), 10, Update(M(), 10, At(15), At(15)));                   // fall 50
        }

        // ---- RunsOutUtc: nowUtc + left x elapsed / gained

        public static void SteadyPaceGivesSameTime()
        {
            RunsOutAt(At(13, 20), RunsOut(M(), 60, At(12)));                                    // 40 x 120 / 60 = 80 min
            RunsOutAt(At(13, 20), RunsOut(M(), 30, At(11)));                                    // 70 x 60 / 30 = 140 min
        }

        public static void FiveHourIsSilentForTheFirstHour()
        {
            Silent(RunsOut(M(), 30, At(10, 59, 59)), "1 second under 1 hour");
            RunsOutAt(At(13, 20), RunsOut(M(), 30, At(11)));                                    // exactly 1 hour speaks
        }

        public static void WeekIsSilentForTheFirstDay()
        {
            ForecastMemory week = Memory(Day(1), 0, Day(8), 20);
            Silent(WeekRunsOut(week, 20, Day(1, 23, 59, 59)), "1 second under 24 hours");
            RunsOutAt(Day(6), WeekRunsOut(week, 20, Day(2)));                                   // 80 x 24 / 20 = 96 h
        }

        public static void SilentWhenItLastsUntilTheReset()
        {
            Silent(RunsOut(M(), 30, At(12)), "16:40 is past the reset");                        // 70 x 120 / 30 = 280 min
            Silent(RunsOut(M(), 50, At(12, 30)), "exactly at the reset");                       // 50 x 150 / 50 = 150 min
            Silent(WeekRunsOut(Memory(Day(1), 0, Day(8), 20), 20, Day(3)), "11 Jan is past the reset"); // 80 x 48 / 20 = 192 h
        }

        public static void ResultIsNotRounded()
        {
            RunsOutAt(At(14, 54, 7), RunsOut(M(), 51, At(12, 30)));                             // 49 x 9000 / 51 = 8647.06 s
            RunsOutAt(At(12, 0, 36), RunsOut(M(), 99.5, At(12)));                               // 0.5 x 7200 / 99.5 = 36.18 s
        }

        public static void SilentWhenUsedUpOrNothingUsed()
        {
            Silent(RunsOut(M(), 100, At(12)), "used up");
            Silent(RunsOut(M(), 104, At(12)), "over 100");
            Silent(RunsOut(M(), 0, At(12)), "nothing used");
            Silent(RunsOut(M(), 1e-12, At(12)), "almost nothing used, far past the reset");
        }

        public static void FiveHourPaceRestartsAfterFreeReset()
        {
            ForecastMemory f = AfterFreeReset();
            Silent(RunsOut(f, 40, At(13, 29, 59)), "under 1 hour since the free reset");
            RunsOutAt(At(14, 52, 30), RunsOut(f, 45, At(13, 30)));                              // 55 x 60 / (45 - 5) = 82.5 min
            Silent(RunsOut(f, 5, At(13, 30)), "nothing used since the free reset");
            Silent(RunsOut(f, 4, At(13, 30)), "less used than at the free reset");
        }

        public static void WeekPaceRestartsAfterFreeReset()
        {
            ForecastMemory f = Forecast.Update(Memory(Day(1), 0, Day(8), 50), Used(10, Day(8)), Day(3), Week);
            MemoryIs(Day(3), 10, Day(8), 10, f);
            Silent(WeekRunsOut(f, 60, Day(3, 23, 59, 59)), "under 24 hours since the free reset");
            RunsOutAt(Day(4, 12), WeekRunsOut(f, 70, Day(4)));                                  // 30 x 24 / (70 - 10) = 12 h
        }

        public static void SilentWhenClockIsOutsideTheWindow()
        {
            Silent(RunsOut(M(), 60, At(15)), "at the reset time");
            Silent(RunsOut(M(), 60, At(16)), "clock past the reset time");
            Silent(RunsOut(M(), 60, At(9)), "clock before the window start");
            Silent(RunsOut(AfterFreeReset(), 45, At(12)), "clock before the free reset");
        }

        public static void SilentWithoutMemoryLimitOrResetTime()
        {
            Silent(RunsOut(null, 60, At(12)), "no memory");
            Silent(Forecast.RunsOutUtc(M(), null, At(12), FiveHours), "no limit");
            Silent(Forecast.RunsOutUtc(M(), Used(60, null), At(12), FiveHours), "no reset time");
        }

        public static void OnlyStartAndUsedAtStartMatterInMemory()
        {
            RunsOutAt(At(13, 20), RunsOut(Memory(At(10), 0, null, 60), 60, At(12)));            // as in the steady pace test
            RunsOutAt(At(13, 20), RunsOut(Memory(At(10), 0, At(11), 60), 60, At(12)));
            RunsOutAt(At(13, 20), RunsOut(Memory(At(10), 0, At(15), 99), 60, At(12)));
        }

        // ---- Inputs are never changed

        public static void UpdateChangesNothingAndReturnsNewObject()
        {
            UpdateLeavesInputsAlone("window start", 61, At(20, 30));
            UpdateLeavesInputsAlone("free reset", 5, At(15));
            UpdateLeavesInputsAlone("same window", 61, At(15, 0, 30));
            UpdateLeavesInputsAlone("same window, equal values", 60, At(15));
        }

        public static void RunsOutUtcChangesNothing()
        {
            ForecastMemory memory = M();
            Limit now = Used(60, At(15));
            Forecast.RunsOutUtc(memory, now, At(12), FiveHours);
            MemoryIs(At(10), 0, At(15), 60, memory);
            LimitIs(60, At(15), now, "limit");
        }

        // ---- Round: nearest step on the clock, a tie goes up

        public static void RoundsToFiveMinutes()
        {
            RoundsTo(At(13, 20), At(13, 20), FiveMinutes);
            RoundsTo(At(13, 20), At(13, 22, 29).AddMilliseconds(999), FiveMinutes);
            RoundsTo(At(13, 25), At(13, 22, 30), FiveMinutes);
        }

        public static void RoundsToOneHour()
        {
            RoundsTo(At(1), At(1, 29, 59), OneHour);
            RoundsTo(At(2), At(1, 30), OneHour);
        }

        public static void RoundsAcrossMidnightAndYear()
        {
            RoundsTo(Day(2), At(23, 30), OneHour);
            RoundsTo(new DateTime(2031, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2030, 12, 31, 23, 57, 30, DateTimeKind.Utc), FiveMinutes);
        }

        public static void RoundKeepsKind()
        {
            foreach (DateTimeKind kind in new[] { DateTimeKind.Utc, DateTimeKind.Local, DateTimeKind.Unspecified })
            {
                RoundsTo(DateTime.SpecifyKind(At(13, 20), kind), DateTime.SpecifyKind(At(13, 20), kind), FiveMinutes);
                RoundsTo(DateTime.SpecifyKind(At(13, 25), kind), DateTime.SpecifyKind(At(13, 22, 30), kind), FiveMinutes);
                RoundsTo(DateTime.SpecifyKind(At(1), kind), DateTime.SpecifyKind(At(1, 29, 59), kind), OneHour);
            }
        }

        // ---- Made-up data

        private static DateTime Day(int day, int hour = 0, int minute = 0, int second = 0)
        {
            return new DateTime(2030, 1, day, hour, minute, second, DateTimeKind.Utc);
        }

        private static DateTime At(int hour, int minute = 0, int second = 0) { return Day(1, hour, minute, second); }

        private static ForecastMemory Memory(DateTime start, double usedAtStart, DateTime? resets, double lastUsed)
        {
            return new ForecastMemory { StartUtc = start, UsedAtStart = usedAtStart, ResetsAtUtc = resets, LastUsed = lastUsed };
        }

        /// <summary>A window from 10:00 to 15:00.</summary>
        private static ForecastMemory M(double lastUsed = 60) { return Memory(At(10), 0, At(15), lastUsed); }

        /// <summary>The same window after a free reset at 12:30, with 5% used.</summary>
        private static ForecastMemory AfterFreeReset() { return Memory(At(12, 30), 5, At(15), 5); }

        private static Limit Used(double percent, DateTime? resets)
        {
            return new Limit { Name = "Made-up", UsedPercent = percent, ResetsAtUtc = resets };
        }

        // ---- Short calls

        private static ForecastMemory Update(ForecastMemory old, double used, DateTime now, DateTime? resets)
        {
            return Forecast.Update(old, Used(used, resets), now, FiveHours);
        }

        private static DateTime? RunsOut(ForecastMemory memory, double used, DateTime now)
        {
            return Forecast.RunsOutUtc(memory, Used(used, At(15)), now, FiveHours);
        }

        private static DateTime? WeekRunsOut(ForecastMemory memory, double used, DateTime now)
        {
            return Forecast.RunsOutUtc(memory, Used(used, Day(8)), now, Week);
        }

        // ---- Checks

        private static void MemoryIs(DateTime start, double usedAtStart, DateTime? resets, double lastUsed, ForecastMemory actual)
        {
            Check.True(actual != null, "memory is null");
            Check.Equal(start, actual.StartUtc, "StartUtc");
            Check.Equal(DateTimeKind.Utc, actual.StartUtc.Kind, "StartUtc kind");
            Check.Equal(usedAtStart, actual.UsedAtStart, "UsedAtStart");
            Check.Equal(resets, actual.ResetsAtUtc, "ResetsAtUtc");
            Check.Equal(lastUsed, actual.LastUsed, "LastUsed");
        }

        private static void LimitIs(double used, DateTime? resets, Limit actual, string what)
        {
            Check.Equal("Made-up", actual.Name, what + ": Name");
            Check.Equal(used, actual.UsedPercent, what + ": UsedPercent");
            Check.Equal(resets, actual.ResetsAtUtc, what + ": ResetsAtUtc");
        }

        private static void UpdateLeavesInputsAlone(string what, double used, DateTime resets)
        {
            ForecastMemory old = M();
            Limit now = Used(used, resets);
            ForecastMemory result = Forecast.Update(old, now, At(12, 30), FiveHours);
            Check.True(!object.ReferenceEquals(old, result), what + ": returned old itself");
            MemoryIs(At(10), 0, At(15), 60, old);
            LimitIs(used, resets, now, what);
        }

        /// <summary>Within 1 second, and UTC.</summary>
        private static void RunsOutAt(DateTime expected, DateTime? actual)
        {
            Check.True(actual.HasValue, string.Format("expected about {0:u}, got null", expected));
            Check.True((actual.Value - expected).Duration() <= TimeSpan.FromSeconds(1),
                string.Format("expected about {0:u}, got {1:u}", expected, actual.Value));
            Check.Equal(DateTimeKind.Utc, actual.Value.Kind, "kind");
        }

        private static void Silent(DateTime? actual, string why)
        {
            Check.True(!actual.HasValue, string.Format("{0}: expected null, got {1:u}", why, actual));
        }

        private static void RoundsTo(DateTime expected, DateTime input, TimeSpan step)
        {
            DateTime actual = Forecast.Round(input, step);
            Check.Equal(expected, actual, string.Format("{0:u} to {1}", input, step));
            Check.Equal(expected.Kind, actual.Kind, "kind");
        }
    }
}
