// F03 look rules. The stage, log and tone rules must agree with docs/campfire.html.

using System;

namespace Campfire.Tests
{
    public static class F03LookRulesTests
    {
        private static readonly DateTime Now = new DateTime(2030, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        private static readonly TimeSpan Tick = TimeSpan.FromTicks(1);
        private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

        // ---- Left ----

        public static void LeftExamples()
        {
            Left(0, 100);
            Left(0.1, 99);
            Left(16, 84);
            Left(29.9999, 70);
            Left(30, 70);
            Left(30.0001, 69);               // a real amount just above 30
            Left(30.1, 69);
            Left(33.000000000000004, 67);
            Left(57.00000000000001, 43);       // noise above 57: a plain floor gives 42
            Left(98.9, 1);
            Left(99, 1);
            Left(99.1, 1);
            Left(99.9, 1);
            Left(99.999999, 1);
            Left(99.99999999999999, 0);        // noise below 100
            Left(100, 0);
            Left(100.5, 0);
            Left(250, 0);
            Left(double.PositiveInfinity, 0);
            Left(-0.5, 100);
            Left(-5, 100);
            Left(double.NegativeInfinity, 100);
        }

        public static void LeftForEveryTenth()
        {
            for (int i = 0; i <= 1000; i++)
                Left(i / 10.0, i == 1000 ? 0 : Math.Max(1, (1000 - i) / 10));
        }

        public static void LeftRefusesNaN()
        {
            try { LookRules.Left(double.NaN); }
            catch (ArgumentException) { return; }
            Check.True(false, "Left(NaN) must throw ArgumentException");
        }

        // ---- StageFor ----

        public static void StageBoundaries()
        {
            BothWays(0, Campfire.Stage.Exhausted);
            BothWays(1, Campfire.Stage.High);
            BothWays(25, Campfire.Stage.High);
            BothWays(26, Campfire.Stage.Medium);
            BothWays(60, Campfire.Stage.Medium);
            BothWays(61, Campfire.Stage.Low);
            BothWays(100, Campfire.Stage.Low);
        }

        public static void StageWithWeekUsedUp()
        {
            foreach (int five in new[] { 0, 1, 10, 11, 25, 26, 60, 61, 100 })
                Stage(five, 0, Campfire.Stage.Exhausted);
        }

        public static void StageOutsideRange()
        {
            Stage(-1, 50, Campfire.Stage.Exhausted);
            Stage(50, -1, Campfire.Stage.Exhausted);
            Stage(150, 50, Campfire.Stage.Medium);
            Stage(100, 150, Campfire.Stage.Low);
        }

        public static void StageAgreesWithDesign()
        {
            for (int a = 0; a <= 100; a++)
                for (int b = 0; b <= 100; b++)
                {
                    int low = Math.Min(a, b);
                    int design = low <= 0 ? 3 : low <= 25 ? 2 : low <= 60 ? 1 : 0;
                    Stage(a, b, (Stage)design);    // the enum is in the design's order
                }
        }

        // ---- Logs ----

        public static void LogBoundaries()
        {
            Logs(0, 0);
            Logs(1, 1);
            Logs(14, 1);
            Logs(15, 2);
            Logs(28, 2);
            Logs(29, 3);
            Logs(42, 3);
            Logs(43, 4);
            Logs(57, 4);
            Logs(58, 5);
            Logs(71, 5);
            Logs(72, 6);
            Logs(85, 6);
            Logs(86, 7);
            Logs(100, 7);
        }

        public static void LogsOutsideRange()
        {
            Logs(-1, 0);
            Logs(int.MinValue, 0);
            Logs(101, 7);
            Logs(int.MaxValue, 7);
        }

        public static void LogsAgreeWithDesign()
        {
            for (int week = 0; week <= 100; week++)
                Logs(week, (week * 7 + 99) / 100);
        }

        // ---- ToneFor ----

        public static void ToneBoundaries()
        {
            Tone(-1, Campfire.Tone.Red);
            Tone(0, Campfire.Tone.Red);
            Tone(1, Campfire.Tone.Red);
            Tone(10, Campfire.Tone.Red);
            Tone(11, Campfire.Tone.Amber);
            Tone(25, Campfire.Tone.Amber);
            Tone(26, Campfire.Tone.White);
            Tone(60, Campfire.Tone.White);
            Tone(61, Campfire.Tone.White);
            Tone(100, Campfire.Tone.White);
        }

        public static void ToneAgreesWithDesign()
        {
            for (int v = 0; v <= 100; v++)
                Tone(v, v <= 10 ? Campfire.Tone.Red : v <= 25 ? Campfire.Tone.Amber : Campfire.Tone.White);
        }

        // ---- RingLeft ----

        public static void RingTakesTheSmallerAndClamps()
        {
            Ring(30, 70, 30);
            Ring(70, 30, 30);
            Ring(55, 55, 55);
            Ring(0, 80, 0);
            Ring(80, 0, 0);
            Ring(-5, 50, 0);
            Ring(150, 120, 100);
        }

        // ---- HoursText and DaysText ----

        public static void HoursRoundUp()
        {
            Hours(Tick, "1h");
            Hours(Second, "1h");
            Hours(TimeSpan.FromMinutes(59), "1h");
            Hours(TimeSpan.FromHours(1) - Second, "1h");
            Hours(TimeSpan.FromHours(1), "1h");
            Hours(TimeSpan.FromHours(1) + Tick, "2h");
            Hours(TimeSpan.FromHours(1) + Second, "2h");
            Hours(TimeSpan.FromMinutes(61), "2h");
            Hours(TimeSpan.FromHours(4) - Second, "4h");
            Hours(TimeSpan.FromHours(4), "4h");
            Hours(TimeSpan.FromHours(4) + Second, "5h");
            Hours(TimeSpan.FromHours(5), "5h");
            Hours(TimeSpan.FromHours(5) + Second, "6h");
            Hours(TimeSpan.FromDays(1000), "24000h");
        }

        public static void DaysRoundUp()
        {
            Days(Tick, "1d");
            Days(Second, "1d");
            Days(TimeSpan.FromHours(2), "1d");       // 23:00 reaches 1:00, the next date
            Days(TimeSpan.FromHours(23), "1d");
            Days(TimeSpan.FromDays(1) - Second, "1d");
            Days(TimeSpan.FromDays(1), "1d");
            Days(TimeSpan.FromDays(1) + Tick, "2d");
            Days(TimeSpan.FromDays(1) + Second, "2d");
            Days(TimeSpan.FromHours(25), "2d");
            Days(TimeSpan.FromDays(6) - Second, "6d");
            Days(TimeSpan.FromDays(6), "6d");
            Days(TimeSpan.FromDays(6) + Second, "7d");
            Days(TimeSpan.FromDays(7), "7d");
            Days(TimeSpan.FromDays(7) + Second, "8d");
            Days(TimeSpan.FromDays(1000), "1000d");

            string lateEvening = LookRules.DaysText(Now.AddHours(13), Now.AddHours(11));
            Check.Equal("1d", lateEvening, "DaysText from 23:00 to 01:00 the next date");
        }

        public static void NoTextWhenPassedOrUnknown()
        {
            foreach (TimeSpan left in new[] { TimeSpan.Zero, -Tick, -Second, TimeSpan.FromDays(-3) })
            {
                Hours(left, "");
                Days(left, "");
            }
            Check.Equal("", LookRules.HoursText(null, Now), "HoursText(null)");
            Check.Equal("", LookRules.DaysText(null, Now), "DaysText(null)");
        }

        // ---- helpers ----

        private static void Left(double used, int expected)
        {
            Check.Equal(expected, LookRules.Left(used), "Left(" + used.ToString("R") + ")");
        }

        private static void Stage(int five, int week, Stage expected)
        {
            Check.Equal(expected, LookRules.StageFor(five, week), "StageFor(" + five + ", " + week + ")");
        }

        // The edge as the 5-hour limit and as the week, with the other one full.
        private static void BothWays(int left, Stage expected)
        {
            Stage(left, 100, expected);
            Stage(100, left, expected);
        }

        private static void Logs(int week, int expected)
        {
            Check.Equal(expected, LookRules.Logs(week), "Logs(" + week + ")");
        }

        private static void Tone(int left, Tone expected)
        {
            Check.Equal(expected, LookRules.ToneFor(left), "ToneFor(" + left + ")");
        }

        private static void Ring(int five, int week, int expected)
        {
            Check.Equal(expected, LookRules.RingLeft(five, week), "RingLeft(" + five + ", " + week + ")");
        }

        private static void Hours(TimeSpan left, string expected)
        {
            Check.Equal(expected, LookRules.HoursText(Now.AddTicks(left.Ticks), Now), "HoursText, remaining " + left);
        }

        private static void Days(TimeSpan left, string expected)
        {
            Check.Equal(expected, LookRules.DaysText(Now.AddTicks(left.Ticks), Now), "DaysText, remaining " + left);
        }
    }
}
