using System;
using System.Collections.Generic;
using System.Globalization;

namespace Campfire.Tests
{
    /// <summary>
    /// F34: what the screen says after failed checks, and how long the widget waits. The clock is made up:
    /// it starts Wednesday 2 January 2030, 12:00 PM in India, with a reading just taken whose 5-hour
    /// window resets at 12:10 PM.
    /// </summary>
    public static class F34RetryTests
    {
        private const string Stuck = "Can't update yet";
        private const string StuckOld = "Can't update yet. These numbers are from 12:00 PM";
        private const string Due = "Reset due, checking";

        private static readonly DateTime Start = new DateTime(2030, 1, 2, 6, 30, 0, DateTimeKind.Utc);

        public static void AResetWithASuccessfulCheck()
        {
            var w = new Widget();
            w.At(10);
            w.Shows(Due, Due, "at the reset, last check fine");
            w.Check(10.1, CheckOutcome.Ok);
            Campfire.Tests.Check.Equal(ScreenState.Live, w.Screen().State, "state");
            Campfire.Tests.Check.True(!w.Screen().HoverText.Contains("Next try"), "a next try after a good check");
        }

        public static void AResetWithOneFailedCheck()
        {
            var w = new Widget();
            w.Check(5, CheckOutcome.NoLimits);
            w.At(10);
            w.Shows(Due, Due, "no check has ended since the reset");
            Campfire.Tests.Check.True(!w.Screen().HoverText.Contains("Next try"), "a check is due now: " + w.Screen().HoverText);
            w.Check(10.1, CheckOutcome.NoLimits);
            w.Shows(Stuck, StuckOld, "a check after the reset failed");
            ScreenModel m = w.Screen();
            Campfire.Tests.Check.Equal(string.Join("\n", new[] { StuckOld, "5-hour: " + Stuck,
                "Weekly: 55% left, resets Sat 12:00 PM", "Last good check 12:00 PM", "Next try at 12:20 PM" }),
                m.HoverText, "hover");
            Campfire.Tests.Check.Equal(70, m.FiveHour.Left, "never assumes the reset happened");
            Campfire.Tests.Check.Equal(Stuck + "\n5-hour 70% left\nWeekly 55% left", TrayRing.Tip(m), "ring");
        }

        public static void AResetWithSixFailedChecksThenRecovery()
        {
            var w = new Widget();
            var waits = new List<double>();
            double minute = 0;
            for (int i = 0; i < 6; i++)
            {
                double next = w.NextMinute();
                if (i > 0) waits.Add(Math.Round(next - minute, 3));
                minute = next;
                w.Check(minute, i % 2 == 0 ? CheckOutcome.Failed : CheckOutcome.TimedOut);
            }
            // Checks at 12:05, 12:10, 12:11 (a minute later, for the reset itself), 12:26, 12:41 and 12:56.
            Campfire.Tests.Check.Equal("5,1,15,15,15", Join(waits), "waits");
            w.Shows(Stuck, StuckOld, "after six failures");
            Campfire.Tests.Check.True(w.Screen().HoverText.EndsWith("\nNext try at 1:11 PM"), w.Screen().HoverText);
            w.Check(w.NextMinute(), CheckOutcome.Ok);
            Campfire.Tests.Check.Equal(ScreenState.Live, w.Screen().State, "recovered");
            Campfire.Tests.Check.Equal(null, w.Screen().PlateText, "plate after recovery");
            Campfire.Tests.Check.Equal(5.0, Math.Round(w.NextMinute() - w.Minute, 3), "normal wait again");
        }

        public static void WaitsNeverPassFifteenMinutes()
        {
            foreach (bool battery in new[] { false, true })
            {
                var state = new TimingState { OnBattery = battery, LastOutcome = CheckOutcome.NoLimits };
                var waits = new List<double>();
                for (int failures = 1; failures <= (battery ? 2 : 4); failures++)
                {
                    state.LastCheckUtc = Start;
                    state.Failures = failures;
                    waits.Add((CheckTiming.Next(state, Start).Value - Start).TotalMinutes);
                }
                Campfire.Tests.Check.Equal(battery ? "15,15" : "5,10,15,15", Join(waits), "waits, battery " + battery);
            }
        }

        public static void OfflineWithAnOldReading()
        {
            var w = new Widget(TimeSpan.FromHours(3));
            w.Check(1, CheckOutcome.NoLimits);
            w.Shows(null, StuckOld, "recent");
            Campfire.Tests.Check.True(w.Screen().HoverText.StartsWith(StuckOld + "\n"), w.Screen().HoverText);
            Campfire.Tests.Check.True(w.Screen().HoverText.EndsWith("\nNext try at 12:06 PM"), w.Screen().HoverText);
            w.Check(36, CheckOutcome.NoLimits);
            w.Shows("From 12:00 PM", StuckOld, "old");
        }

        public static void NoReadingAtAll()
        {
            foreach (CheckOutcome outcome in new[] { CheckOutcome.NoLimits, CheckOutcome.Failed, CheckOutcome.TimedOut })
            {
                var w = new Widget();
                w.State.LastGood = null;
                w.Check(1, outcome);
                w.Shows(Stuck, Stuck, outcome.ToString());
                ScreenModel m = w.Screen();
                Campfire.Tests.Check.Equal(Stuck + "\nNext try at 12:06 PM", m.HoverText, "hover");
                Campfire.Tests.Check.Equal("Claude Campfire\n" + Stuck, TrayRing.Tip(m), "ring");
            }
        }

        public static void NoNextTryWhilePausedOrWhenPast()
        {
            var w = new Widget();
            w.State.LastGood = null;
            w.Check(1, CheckOutcome.NoLimits);
            w.State.Paused = true;
            Campfire.Tests.Check.Equal(Stuck, w.Screen().HoverText, "paused");
            w.State.Paused = false;
            w.At(6);
            Campfire.Tests.Check.Equal(Stuck, w.Screen().HoverText, "the time has come");
            w.At(30);
            Campfire.Tests.Check.Equal(Stuck, w.Screen().HoverText, "long past");
            ScreenModel past = ScreenRules.Build(w.Last, null, null, null, w.Now, Zone(), Culture(), w.Now, w.Now.AddMinutes(-1));
            Campfire.Tests.Check.Equal(Stuck, past.HoverText, "a past time handed in");
        }

        public static void TheNextTryUsesTheLocalClockAndItsFormat()
        {
            var w = new Widget();
            w.State.LastGood = null;
            w.Check(1, CheckOutcome.Failed);
            CultureInfo culture = Culture();
            culture.DateTimeFormat.ShortTimePattern = "HH:mm";
            ScreenModel m = ScreenRules.Build(w.Last, null, null, null, w.Now, Zone(), culture, w.Now, w.Now.AddMinutes(302));
            Campfire.Tests.Check.Equal(Stuck + "\nNext try at 17:03", m.HoverText, "24-hour clock");
        }

        private static string Join(List<double> numbers)
        {
            var texts = new List<string>();
            foreach (double number in numbers) texts.Add(number.ToString(CultureInfo.InvariantCulture));
            return string.Join(",", texts);
        }

        private static TimeZoneInfo Zone()
        {
            return TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
        }

        private static CultureInfo Culture()
        {
            var culture = (CultureInfo)CultureInfo.GetCultureInfo("en-US").Clone();
            culture.DateTimeFormat.ShortTimePattern = "h:mm tt";
            return culture;
        }

        // CheckTiming and ScreenRules together, joined the way LiveNumbers joins them.
        private sealed class Widget
        {
            public readonly TimingState State = new TimingState();
            public CheckResult Last;
            public DateTime Now = Start;
            private readonly TimeSpan window;

            public Widget() : this(TimeSpan.FromMinutes(10)) { }

            public Widget(TimeSpan fiveResetsIn)
            {
                window = fiveResetsIn;
                Check(0, CheckOutcome.Ok);
            }

            public double Minute { get { return (Now - Start).TotalMinutes; } }

            public void At(double minute) { Now = Start.AddMinutes(minute); }

            public double NextMinute() { return (CheckTiming.Next(State, Now).Value - Start).TotalMinutes; }

            public void Check(double minute, CheckOutcome outcome)
            {
                At(minute);
                Last = new CheckResult { Outcome = outcome };
                if (outcome == CheckOutcome.Ok)
                {
                    // Before the first reset the window ends when the test says; after it a new one runs.
                    DateTime reset = Start + window;
                    if (reset <= Now) reset = Now.AddHours(5);
                    Last.Reading = new Reading
                    {
                        TakenAtUtc = Now,
                        FiveHour = new Limit { Name = "5-hour", UsedPercent = 30, ResetsAtUtc = reset },
                        Weekly = new Limit { Name = "Weekly", UsedPercent = 45, ResetsAtUtc = Start.AddDays(3) }
                    };
                }
                CheckTiming.Record(State, Last, Now);
            }

            public ScreenModel Screen()
            {
                return ScreenRules.Build(Last, State.LastGood, null, null, Now, Zone(), Culture(),
                    State.LastCheckUtc, CheckTiming.Next(State, Now));
            }

            public void Shows(string plate, string message, string when)
            {
                ScreenModel m = Screen();
                Campfire.Tests.Check.Equal(plate, m.PlateText, "plate, " + when);
                Campfire.Tests.Check.Equal(message, m.Message, "message, " + when);
            }
        }
    }
}
