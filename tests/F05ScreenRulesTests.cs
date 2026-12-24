using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace Campfire.Tests
{
    /// <summary>
    /// F05: messages, hover text and situations (docs/SPEC.md section 4, docs/PLAN.md section 5).
    /// All data is made up. The base case is Wednesday 2 January 2030, 12:00 PM in India (06:30 UTC):
    /// 5-hour 30 used, resets 3:00 PM, 2 hours old; week 45 used, resets Sat 1:30 PM, 94.5 hours old.
    /// A forecast is left x elapsed / used after the reading was taken.
    /// </summary>
    public static class F05ScreenRulesTests
    {
        private const string OnTrack = "On track until both resets";
        private const string ResetDue = "Reset due, checking";
        private const string FiveLine = "5-hour: 70% left, resets 3:00 PM";
        private const string WeekLine = "Weekly: 55% left, resets Sat 1:30 PM";
        private const string NoWindowLine = "5-hour: 100% left. Starts with your next message";
        private const string CheckLine = "Last good check 12:00 PM";
        private const string FiveReset = "5-hour reset 3:00 PM";
        private const string WeekReset = "Weekly reset Sat 1:30 PM";
        private const string Next = "5-hour starts with your next message";

        // ---- Whole model: every field

        public static void BaseCaseWholeModel() { IsBaseResult(new Case().Build(), "base"); }

        public static void NullLastShowsLastGoodReading()
        {
            Case c = new Case();
            c.Last = null;
            IsBaseResult(c.Build(), "last null");
        }

        public static void FirstOkWithoutLastGoodUsesItsReading()
        {
            Case c = new Case();
            c.Good = null;
            IsBaseResult(c.Build(), "lastGood null");
        }

        public static void LastGoodWinsOverTheReadingInLast()
        {
            Case c = new Case();
            Case other = new Case().FiveUsed(100).WeekUsed(100);
            c.Last = other.Last;
            IsBaseResult(c.Build(), "another reading in last");
        }

        public static void FiveHourUsedUpWholeModel()
        {
            const string message = "5-hour limit reached. Weekly still has 55% left";
            ModelIs(ScreenState.Live, null, message, Stage.Exhausted, 4, "0 Red", "0 Red [3h] bright", "55 White [4d]",
                Lines(FiveReset, WeekReset, CheckLine),
                new Case().FiveUsed(100).Build(), "5-hour used up");
        }

        public static void WeekUsedUpWholeModel()
        {
            const string message = "Weekly limit reached. 5-hour still has 70% left";
            ModelIs(ScreenState.Live, null, message, Stage.Exhausted, 0, "0 Red", "70 White [3h]", "0 Red [4d] bright",
                Lines(FiveReset, WeekReset, CheckLine),
                new Case().WeekUsed(100).Build(), "week used up");
        }

        public static void BothUsedUp()
        {
            ScreenModel m = new Case().FiveUsed(100).WeekUsed(100).Build();
            Check.Equal("Both limits reached", m.Message, "message");
            Check.Equal("0 Red [3h] bright", View(m.FiveHour), "5-hour");
            Check.Equal("0 Red [4d] bright", View(m.Weekly), "week");
        }

        public static void OldReadingWholeModel()
        {
            foreach (bool ok in new[] { true, false })
            {
                Case c = new Case();
                if (!ok) c.Last = null;
                c.Now = Jan(2, 6, 51);
                const string message = "These numbers are from 12:00 PM";
                ModelIs(ScreenState.Faded, "From 12:00 PM", message, Stage.Medium, 4, "55 White", "70 White [3h]", "55 White [4d]",
                    Lines(message, FiveLine, WeekLine, CheckLine), c.Build(), ok ? "last Ok" : "last null");
            }
        }

        public static void ResetTimePassingWholeModel()
        {
            Case c = new Case().TakenAt(Jan(2, 9, 20));
            c.Now = Jan(2, 9, 29, 59);
            ModelIs(ScreenState.Live, null, OnTrack, Stage.Medium, 4, "55 White", "70 White [1h]", "55 White [3d]",
                Lines(FiveReset, WeekReset, "Last good check 2:50 PM"), c.Build(), "1 second before the reset");

            c.Now = Jan(2, 9, 30);
            ModelIs(ScreenState.Faded, ResetDue, ResetDue, Stage.Medium, 4, "55 White", "70 White []", "55 White [3d]",
                Lines(ResetDue, "5-hour: Reset due, checking", WeekLine, "Last good check 2:50 PM"), c.Build(), "at the reset");
        }

        public static void NoFiveHourWindowWholeModel()
        {
            ModelIs(ScreenState.Live, null, OnTrack, Stage.Medium, 4, "55 White", "100 White []", "55 White [4d]",
                Lines(Next, WeekReset, CheckLine), new Case().NoWindow().Build(), "no window");
        }

        // ---- No numbers: rows 1 to 7

        public static void ProblemScreensNeverShowNumbers()
        {
            foreach (string kept in new[] { "fresh", "old", "none" })
            {
                foreach (Problem p in Problems())
                {
                    Case c = new Case().Outcome(p.Outcome);
                    if (kept == "old") c.Now = Jan(2, 8);
                    if (kept == "none") c.Good = null;
                    HasNoNumbers(p.State, p.Plate, p.Message, c.Build(), p.Outcome + ", last good " + kept);
                }
            }
        }

        public static void WithoutAnyReading()
        {
            Case c = new Case();
            c.Good = null;
            c.Last = null;
            HasNoNumbers(ScreenState.Error, "Checking", "Checking your usage", c.Build(), "nothing yet");
            HasNoNumbers(ScreenState.Error, "No internet", "No internet. The widget will try again",
                c.Outcome(CheckOutcome.NoLimits).Build(), "NoLimits");
            foreach (CheckOutcome outcome in new[] { CheckOutcome.Failed, CheckOutcome.TimedOut, CheckOutcome.Ok })
                HasNoNumbers(ScreenState.Error, "Can't update", "Can't update. The widget will try again",
                    c.Outcome(outcome).Build(), outcome + " without a reading");
        }

        public static void ReadingWithoutWeekCountsAsNoReading()
        {
            Case c = new Case();
            c.R.Weekly = null;
            c.Week = null;
            HasNoNumbers(ScreenState.Error, "Can't update", "Can't update. The widget will try again", c.Build(), "Ok");
            c.Good = null;
            HasNoNumbers(ScreenState.Error, "Can't update", "Can't update. The widget will try again", c.Build(), "Ok, only in last");
            c.Good = c.R;
            HasNoNumbers(ScreenState.Error, "No internet", "No internet. The widget will try again",
                c.Outcome(CheckOutcome.NoLimits).Build(), "NoLimits");
            c.Last = null;
            HasNoNumbers(ScreenState.Error, "Checking", "Checking your usage", c.Build(), "last null");
        }

        // ---- Live or not

        public static void LiveNeverShowsAnOldReadingOrAPassedReset()
        {
            var ages = new[] { TimeSpan.FromMinutes(19), TimeSpan.FromMinutes(20), new TimeSpan(0, 20, 1),
                TimeSpan.FromMinutes(21), TimeSpan.FromHours(3) };
            foreach (CheckOutcome? outcome in OutcomesAndNull())
                foreach (TimeSpan age in ages)
                    foreach (string passed in new[] { "none", "5-hour", "Weekly" })
                    {
                        Case c = new Case().Outcome(outcome);
                        c.Now = c.R.TakenAtUtc + age;
                        c.Five = c.Week = null;
                        c.R.FiveHour.ResetsAtUtc = passed == "5-hour" ? c.Now : Jan(2, 11);    // 11:00 is after the oldest age
                        if (passed == "Weekly") c.R.Weekly.ResetsAtUtc = c.Now;

                        string what = string.Format("{0}, age {1}, reset passed: {2}", Name(outcome), age, passed);
                        bool faded = age > TimeSpan.FromMinutes(20) || passed != "none";
                        ScreenModel m = c.Build();
                        Check.Equal(StateWithReading(outcome, faded), m.State, what);
                        IsConsistent(m, what);
                    }
        }

        public static void ExactlyTwentyMinutesIsNotOld()
        {
            foreach (CheckOutcome outcome in new[] { CheckOutcome.NoLimits, CheckOutcome.Failed, CheckOutcome.TimedOut })
            {
                string message = (outcome == CheckOutcome.NoLimits ? "No internet" : "Can't update")
                    + ". These numbers are from 12:00 PM";
                Case c = new Case().Outcome(outcome);
                ScreenIs(ScreenState.Live, null, message, c.Build(), outcome + ", 1 min");
                c.Now = Jan(2, 6, 50);
                ScreenIs(ScreenState.Live, null, message, c.Build(), outcome + ", 20 min");
                c.Now = Jan(2, 6, 50, 1);
                ScreenIs(ScreenState.Faded, "From 12:00 PM", message, c.Build(), outcome + ", 20 min 1 s");
            }
            Case ok = new Case();
            ok.Now = Jan(2, 6, 50);
            ScreenIs(ScreenState.Live, null, OnTrack, ok.Build(), "Ok, 20 min");
            ok.Now = Jan(2, 6, 50, 1);
            ScreenIs(ScreenState.Faded, "From 12:00 PM", "These numbers are from 12:00 PM", ok.Build(), "Ok, 20 min 1 s");
        }

        public static void ClockSetBackMoreThanTwentyMinutesIsOld()
        {
            Case c = new Case();
            c.Now = Jan(2, 6, 10);
            ScreenIs(ScreenState.Live, null, OnTrack, c.Build(), "20 min back");
            c.Now = Jan(2, 6, 9, 59);
            ScreenIs(ScreenState.Faded, "From 12:00 PM", "These numbers are from 12:00 PM", c.Build(), "20 min 1 s back");
        }

        // ---- Screen order

        public static void ProblemsWinOverResetDueAndOld()
        {
            foreach (Problem p in Problems())
            {
                Case due = new Case().Outcome(p.Outcome).TakenAt(Jan(2, 9, 20));
                due.Now = Jan(2, 9, 30);
                HasNoNumbers(p.State, p.Plate, p.Message, due.Build(), p.Outcome + " over reset due");
                due.Now = Jan(2, 12);
                HasNoNumbers(p.State, p.Plate, p.Message, due.Build(), p.Outcome + " over reset due and old");
            }
        }

        public static void ResetDueWinsOverFailedChecksOldAndUsedUp()
        {
            foreach (CheckOutcome? outcome in new CheckOutcome?[] { CheckOutcome.NoLimits, CheckOutcome.Failed, CheckOutcome.TimedOut, CheckOutcome.Ok, null })
                foreach (DateTime now in new[] { Jan(2, 9, 30), Jan(2, 9, 41) })                // 10 and 21 minutes old
                    foreach (double used in new double[] { 30, 100 })
                    {
                        Case c = new Case().TakenAt(Jan(2, 9, 20)).FiveUsed(used).Outcome(outcome);
                        c.Now = now;
                        ScreenIs(ScreenState.Faded, ResetDue, ResetDue, c.Build(),
                            string.Format("{0}, {1:t}, used {2}", Name(outcome), now, used));
                    }
        }

        public static void WeeklyResetPassedIsResetDue()
        {
            Case c = new Case().NoWindow().TakenAt(Jan(5, 7, 55));
            c.Now = Jan(5, 7, 59, 59);
            ScreenIs(ScreenState.Live, null, OnTrack, c.Build(), "1 second before");
            c.Now = Jan(5, 8);
            ScreenModel m = c.Build();
            ScreenIs(ScreenState.Faded, ResetDue, ResetDue, m, "at the reset");
            Check.Equal("55 White []", View(m.Weekly), "week");
            Check.Equal(Lines(ResetDue, NoWindowLine, "Weekly: Reset due, checking", "Last good check 1:25 PM"), m.HoverText, "hover");
        }

        public static void FailedChecksAndOldWinOverEveryLiveMessage()
        {
            foreach (string situation in new[] { "used up", "forecast", "low", "sign-in" })
                foreach (CheckOutcome? outcome in new CheckOutcome?[] { CheckOutcome.NoLimits, CheckOutcome.Failed, CheckOutcome.TimedOut, CheckOutcome.Ok, null })
                    foreach (bool old in new[] { false, true })
                    {
                        bool checkWorked = outcome == null || outcome == CheckOutcome.Ok;
                        if (checkWorked && !old) continue;                                      // those are the live messages
                        Case c = new Case().Outcome(outcome);
                        if (situation == "used up") c.FiveUsed(100);
                        if (situation == "forecast") c.FiveUsed(60);
                        if (situation == "low") { c.FiveUsed(82); c.Five = null; }
                        if (situation == "sign-in") c.R.SignInEndsUtc = Jan(4);
                        if (old) c.Now = Jan(2, 6, 51);
                        string message = checkWorked ? "These numbers are from 12:00 PM"
                            : (outcome == CheckOutcome.NoLimits ? "No internet" : "Can't update") + ". These numbers are from 12:00 PM";
                        ScreenIs(old ? ScreenState.Faded : ScreenState.Live, old ? "From 12:00 PM" : null, message, c.Build(),
                            string.Format("{0} over {1}, old: {2}", Name(outcome), situation, old));
                    }
        }

        // ---- Message order

        public static void UsedUpWinsOverForecastLowAndSignIn()
        {
            const string message = "5-hour limit reached. Weekly still has ";
            Says(message + "28% left", new Case().FiveUsed(100).WeekUsed(72), "over the weekly forecast of 1 AM");
            Case low = new Case().FiveUsed(100).WeekUsed(82);
            low.Week = null;
            Says(message + "18% left", low, "over low");
            Case signIn = new Case().FiveUsed(100);
            signIn.R.SignInEndsUtc = Jan(4);
            Says(message + "55% left", signIn, "over the sign-in reminder");
        }

        public static void ForecastWinsOverLowAndSignIn()
        {
            // 5-hour: 18 x 120 / 82 = 26.3 min, 12:26:20 PM
            Says("5-hour may run out about 12:25 PM", new Case().FiveUsed(82), "over its own low");
            Case otherLow = new Case().FiveUsed(82).WeekUsed(72);
            otherLow.Five = null;
            Says("Weekly may run out Fri, about 1 AM", otherLow, "over the other limit's low");
            Case signIn = new Case().FiveUsed(60);
            signIn.R.SignInEndsUtc = Jan(4);
            Says("5-hour may run out about 1:20 PM", signIn, "over the sign-in reminder");
        }

        public static void LowWinsOverSignIn()
        {
            Case c = new Case().FiveUsed(82);
            c.Five = null;
            c.R.SignInEndsUtc = Jan(4);
            Says("5-hour has 18% left", c, "over the sign-in reminder");
        }

        // ---- Low

        public static void LowStartsAtTwentyFivePercent()
        {
            LowIs(82, 45, "5-hour has 18% left");
            LowIs(75, 45, "5-hour has 25% left");
            LowIs(74, 45, OnTrack);
            LowIs(30, 75, "Weekly has 25% left");
            LowIs(30, 74, OnTrack);

            ScreenModel m = new Case().FiveUsed(75).Build();
            Check.Equal("25 Amber [3h]", View(m.FiveHour), "25 left");
            Check.Equal(Stage.High, m.Stage, "stage at 25");
            m = new Case().FiveUsed(74).Build();
            Check.Equal("26 White [3h]", View(m.FiveHour), "26 left");
            Check.Equal(Stage.Medium, m.Stage, "stage at 26");
        }

        public static void LowNamesTheSmallerAndATieIsFiveHour()
        {
            LowIs(80, 88, "Weekly has 12% left");
            LowIs(88, 80, "5-hour has 12% left");
            LowIs(82, 82, "5-hour has 18% left");
        }

        public static void NearlyUsedUpIsNotUsedUp()
        {
            LowIs(99.9, 45, "5-hour has 1% left");
            LowIs(100, 45, "5-hour limit reached. Weekly still has 55% left");
            LowIs(30, 99.9, "Weekly has 1% left");
            LowIs(30, 100, "Weekly limit reached. 5-hour still has 70% left");
            Check.Equal("1 Red [3h]", View(new Case().FiveUsed(99.9).Build().FiveHour), "99.9 used");
            Check.Equal("0 Red [3h] bright", View(new Case().FiveUsed(130).Build().FiveHour), "130 used");
        }

        public static void RingFollowsTheSmallerLimit()
        {
            RingIs(20, Tone.Amber, 80, 40);
            RingIs(20, Tone.Amber, 40, 80);
            RingIs(8, Tone.Red, 40, 92);
            RingIs(8, Tone.Red, 92, 40);
        }

        // ---- Forecast

        public static void FiveHourForecastRoundsToFiveMinutes()
        {
            Says("5-hour may run out about 1:20 PM", new Case().FiveUsed(60), "40 x 120 / 60 = 80 min");
            Says("5-hour may run out about 1:40 PM", new Case().FiveUsed(55), "45 x 120 / 55 = 98.2 min, 1:38:11 PM");
        }

        public static void ForecastDoesNotSlideBetweenChecks()
        {
            Case c = new Case().FiveUsed(60);
            c.Now = Jan(2, 6, 45);
            Says("5-hour may run out about 1:20 PM", c, "15 min after the reading; the real clock would give 1:45 PM");
        }

        public static void ForecastNeverShowsTheResetTimeItself()
        {
            Says("5-hour may run out about 2:55 PM", new Case().FiveUsed(40.2), "59.8 x 120 / 40.2 = 178.5 min, 2:58:30 PM");

            Case later = new Case().FiveUsed(50.3).TakenAt(Jan(2, 7));
            later.Now = Jan(2, 7);
            Says("5-hour may run out about 2:55 PM", later, "49.7 x 150 / 50.3 = 148.2 min, 2:58:12 PM");

            // 43.4 x 95 h / 56.6 = 72.85 h, Sat 12:50:41 PM; the reset is 1:00 PM
            Case week = new Case().WeekUsed(56.6);
            week.R.Weekly.ResetsAtUtc = week.Week.ResetsAtUtc = Jan(5, 7, 30);
            week.Week.StartUtc = Dec29(7, 30);
            Says("Weekly may run out Sat, about 12 PM", week, "week");
        }

        public static void WeeklyForecastRoundsToTheLocalHour()
        {
            Case c = new Case().WeekUsed(72);                                                   // 28 x 94.5 / 72 = 36.75 h, Fri 12:45 AM
            Says("Weekly may run out Fri, about 1 AM", c, "12-hour clock");
            c.Culture = Clock24();
            Says("Weekly may run out Fri, about 01:00", c, "24-hour clock");
        }

        public static void WeeklyForecastNamesTheRoundedDay()
        {
            Says("Weekly may run out Fri, about 12 AM", new Case().WeekUsed(72.55), "27.45 x 94.5 / 72.55 = 35.76 h, Thu 11:45 PM");
        }

        public static void WeeklyForecastAddsTheDayFromTwentyFourHours()
        {
            Case c = new Case().WeekUsed(80);                                                   // 20 x 94.5 / 80 = 23.625 h, Thu 11:37:30 AM
            Says("Weekly may run out about 12 PM", c, "23 h 59 min to the shown time");
            c.Now = Jan(2, 6, 30);
            Says("Weekly may run out Thu, about 12 PM", c, "24 h to the shown time");
        }

        public static void ForecastNamesTheLimitThatRunsOutFirst()
        {
            Says("5-hour may run out about 1:20 PM", new Case().FiveUsed(60).WeekUsed(72), "1:20 PM before Fri 12:45 AM");
            Says("Weekly may run out about 1 PM", new Case().FiveUsed(60).WeekUsed(99), "1 x 94.5 h / 99 = 57.3 min, before 80 min");
            // 5-hour: 36.8 x 120 / 63.2 = 69.9 min, 1:10 PM. Week: 1.4 x 94.5 h / 98.6 = 80.5 min, 1:20 PM, shown as 1 PM
            Says("5-hour may run out about 1:10 PM", new Case().FiveUsed(63.2).WeekUsed(98.6), "compared before rounding");
        }

        public static void ForecastTieGoesToFiveHour()
        {
            // 5-hour: 50 x 2 h / 50 = 2 h. Week: 2 x 98 h / 98 = 2 h
            Case c = new Case().FiveUsed(50).WeekUsed(98);
            c.R.Weekly.ResetsAtUtc = c.Week.ResetsAtUtc = Jan(5, 4, 30);
            c.Week.StartUtc = Dec29(4, 30);
            Says("5-hour may run out about 2:00 PM", c, "tie");
        }

        public static void ForecastAlreadyPastIsNotShown()
        {
            Says("5-hour has 1% left", new Case().FiveUsed(99), "1 x 120 / 99 = 1.2 min, shown as 12:00 PM");

            Case c = new Case().FiveUsed(99).TakenAt(Jan(2, 6, 31));
            Says("5-hour has 1% left", c, "1 x 121 / 99 = 1.2 min, 12:02:13 PM, shown as 12:00 PM");

            c = new Case().FiveUsed(90);                                                        // 10 x 120 / 90 = 13.3 min, shown as 12:15 PM
            c.Now = Jan(2, 6, 44, 59);
            Says("5-hour may run out about 12:15 PM", c, "1 second before the shown time");
            c.Now = Jan(2, 6, 45);
            Says("5-hour has 10% left", c, "at the shown time");
        }

        public static void PastForecastDoesNotFallBackToTheOtherLimit()
        {
            Says("Weekly has 1% left", new Case().FiveUsed(60).WeekUsed(99.8), "0.2 x 94.5 h / 99.8 = 11.4 min, shown as 12 PM");
        }

        public static void NoMemoryGivesNoForecast()
        {
            Case c = new Case().FiveUsed(60).WeekUsed(72);
            c.Five = c.Week = null;
            Says(OnTrack, c, "both null");
            c = new Case().FiveUsed(60).WeekUsed(72);
            c.Five = null;
            Says("Weekly may run out Fri, about 1 AM", c, "5-hour null");
            c = new Case().FiveUsed(60).WeekUsed(72);
            c.Week = null;
            Says("5-hour may run out about 1:20 PM", c, "week null");
        }

        public static void ForecastIsSilentAtFirst()
        {
            Case c = new Case().FiveUsed(60);
            c.Five.StartUtc = Jan(2, 5, 30, 1);
            Says(OnTrack, c, "5-hour, 59 min 59 s");
            c.Five.StartUtc = Jan(2, 5, 30);
            Says("5-hour may run out about 12:40 PM", c, "5-hour, 1 hour: 40 x 60 / 60 = 40 min");

            c = new Case().WeekUsed(72);
            c.Week.StartUtc = Jan(1, 6, 30, 1);
            Says(OnTrack, c, "week, 23:59:59");
            c.Week.StartUtc = Jan(1, 6, 30);
            Says("Weekly may run out about 9 PM", c, "week, 24 hours: 28 x 24 / 72 = 9.33 h, 9:20 PM");
        }

        public static void ForecastStaysRightWhenTheClocksChange()
        {
            Says("Weekly may run out Sun, about 3 AM", ClockChange(new DateTime(2030, 3, 9, 6, 45, 0, DateTimeKind.Utc)),
                "Sun 1:45 AM; 2 AM doesn't exist");
            Says("Weekly may run out Sun, about 1 AM", ClockChange(new DateTime(2030, 11, 2, 5, 45, 0, DateTimeKind.Utc)),
                "Sun 1:45 AM; then the clock goes back to 1 AM");
        }

        // ---- Sign-in reminder

        public static void SignInReminderCoversThreeDays()
        {
            SignInIs("Sign in again by Saturday", Jan(5, 6, 31));                               // exactly 72 hours
            SignInIs(OnTrack, Jan(5, 6, 31, 1));
            SignInIs("Sign in again by Friday", Jan(3, 20));                                    // Fri 1:30 AM in India
            SignInIs("Sign in again by Wednesday", Jan(2, 6, 31, 1));
            SignInIs(OnTrack, Jan(2, 6, 31));                                                   // now
            SignInIs(OnTrack, Jan(1, 6, 31));                                                   // yesterday
        }

        // ---- No window, or no reset time

        public static void LimitWithoutResetTimeKeepsItsPercentage()
        {
            Case c = new Case().FiveUsed(95);
            c.R.FiveHour.ResetsAtUtc = null;
            c.Five = null;
            const string message = "5-hour has 5% left";
            ModelIs(ScreenState.Live, null, message, Stage.High, 4, "5 Red", "5 Red []", "55 White [4d]",
                Lines(WeekReset, CheckLine), c.Build(), "95 used");

            c.R.FiveHour.UsedPercent = 0;
            ModelIs(ScreenState.Live, null, OnTrack, Stage.Medium, 4, "55 White", "100 White []", "55 White [4d]",
                Lines(Next, WeekReset, CheckLine), c.Build(), "0 used: no window is running");

            c.R.FiveHour.UsedPercent = 0.5;
            Check.Equal(Lines(WeekReset, CheckLine), c.Build().HoverText, "0.5 used");
        }

        public static void WeekWithoutResetTimeKeepsItsPercentage()
        {
            Case c = new Case().WeekUsed(95);
            c.R.Weekly.ResetsAtUtc = null;
            c.Week = null;
            const string message = "Weekly has 5% left";
            ModelIs(ScreenState.Live, null, message, Stage.High, 1, "5 Red", "70 White [3h]", "5 Red []",
                Lines(FiveReset, CheckLine), c.Build(), "95 used");

            // Only the 5-hour limit starts with a message.
            c.R.Weekly.UsedPercent = 0;
            c.R.ModelWeekly.Add(Limit("Model A", 0, null));
            ModelIs(ScreenState.Live, null, OnTrack, Stage.Low, 7, "70 White", "70 White [3h]", "100 White []",
                Lines(FiveReset, "Model A: 100% left", CheckLine), c.Build(), "0 used");
        }

        public static void UsedUpWithoutResetTimeIsStillBright()
        {
            Case c = new Case().FiveUsed(100).WeekUsed(100);
            c.R.FiveHour.ResetsAtUtc = c.R.Weekly.ResetsAtUtc = null;
            c.Five = c.Week = null;
            const string message = "Both limits reached";
            ModelIs(ScreenState.Live, null, message, Stage.Exhausted, 0, "0 Red", "0 Red [] bright", "0 Red [] bright",
                CheckLine, c.Build(), "both used up");
        }

        public static void HourglassNeverShowsMoreThanTheWindow()
        {
            Case c = new Case();
            c.Five = c.Week = null;
            c.Now = c.R.TakenAtUtc;
            c.R.FiveHour.ResetsAtUtc = c.Now + new TimeSpan(5, 0, 2);
            c.R.Weekly.ResetsAtUtc = c.Now + new TimeSpan(7, 0, 0, 2);
            ScreenModel m = c.Build();
            Check.Equal("70 White [5h]", View(m.FiveHour), "5-hour");
            Check.Equal("55 White [7d]", View(m.Weekly), "week");
        }

        // ---- Writing times

        public static void ReadingTimeAddsDayThenDate()
        {
            Case c = new Case().NoWindow();
            c.Now = Jan(3, 6, 29, 59);
            PlateIs("From 12:00 PM", c, "1 second under 24 hours");
            c.Now = Jan(3, 6, 30);
            PlateIs("From Wed 12:00 PM", c, "24 hours");

            c.R.Weekly.ResetsAtUtc = null;
            c.Week = null;
            c.Now = Jan(9, 6, 29, 59);
            PlateIs("From Wed 12:00 PM", c, "1 second under 7 days");
            c.Now = Jan(9, 6, 30);
            PlateIs("From 1/2/2030 12:00 PM", c, "7 days");
            Check.Equal(Lines("These numbers are from 1/2/2030 12:00 PM", NoWindowLine, "Weekly: 55% left",
                "Last good check 1/2/2030 12:00 PM"), c.Build().HoverText, "hover");

            c.Culture.DateTimeFormat.ShortDatePattern = "yyyy-MM-dd";
            PlateIs("From 2030-01-02 12:00 PM", c, "another date format");
        }

        public static void ReadingTimeInTheFutureAddsTheDay()
        {
            Case c = new Case();
            c.Now = Jan(1, 6, 30, 1);
            PlateIs("From 12:00 PM", c, "1 second under 24 hours ahead");
            c.Now = Jan(1, 6, 30);
            PlateIs("From Wed 12:00 PM", c, "24 hours ahead");
            c.Now = Dec29(6, 30).AddDays(-7);
            PlateIs("From Wed 12:00 PM", c, "over 7 days ahead still has no date");
        }

        public static void ReadingTimeDropsSeconds()
        {
            Case c = new Case().TakenAt(Jan(2, 6, 30, 59));
            Check.Equal(Lines(FiveReset, WeekReset, CheckLine), c.Build().HoverText, "12:00:59 PM");
        }

        public static void ResetTimesRoundToTheMinute()
        {
            ResetLineIs("Weekly reset Sat 1:30 PM", Jan(5, 7, 59, 59).AddMilliseconds(900));
            ResetLineIs("Weekly reset Sat 1:30 PM", Jan(5, 8, 0, 29));
            ResetLineIs("Weekly reset Sat 1:31 PM", Jan(5, 8, 0, 30));

            Case c = new Case();
            c.R.FiveHour.ResetsAtUtc = c.Five.ResetsAtUtc = Jan(2, 9, 29, 59).AddMilliseconds(900);
            Check.Equal(FiveReset, HoverLine(c, 0), "5-hour, 2:59:59.9 PM");
        }

        public static void ResetTimesAddTheDayByUnroundedDistance()
        {
            // now is 06:31
            ResetLineIs("Weekly reset 12:01 PM", Jan(3, 6, 30, 59).AddMilliseconds(900));
            ResetLineIs("Weekly reset Thu 12:01 PM", Jan(3, 6, 31));
            ResetLineIs("Weekly reset Wed 12:01 PM", Jan(9, 6, 31, 2));             // a date is for the past only
        }

        public static void ResetAtLocalMidnight()
        {
            ResetLineIs("Weekly reset Sun 12:00 AM", Jan(5, 18, 30));
            ResetLineIs("Weekly reset Sun 12:00 AM", Jan(5, 18, 29, 59).AddMilliseconds(900));
        }

        public static void TwentyFourHourClock()
        {
            Case c = new Case();
            c.Culture = Clock24();
            Check.Equal(Lines("5-hour reset 15:00", "Weekly reset Sat 13:30", "Last good check 12:00"), c.Build().HoverText, "hover");

            c.TakenAt(Jan(2, 9));
            c.Now = Jan(2, 9, 21);
            ScreenIs(ScreenState.Faded, "From 14:30", "These numbers are from 14:30", c.Build(), "old");

            c = new Case().FiveUsed(60);
            c.Culture = Clock24();
            Says("5-hour may run out about 13:20", c, "80 min");
        }

        public static void WeeklyForecastLeavesOutMinutesOnlyWithAmPm()
        {
            Case c = new Case().WeekUsed(72);
            c.Culture.DateTimeFormat.ShortTimePattern = "tt h:mm";
            Says("Weekly may run out Fri, about AM 1", c, "AM first");
            c.Culture.DateTimeFormat.ShortTimePattern = "h:mm";
            Says("Weekly may run out Fri, about 1:00", c, "no AM or PM");
        }

        public static void OneLetterPatternsAreCustomPatterns()
        {
            // .NET rejects "H" alone as a standard format, and reads "y" alone as month and year.
            Case c = new Case().WeekUsed(72);
            c.Culture.DateTimeFormat.ShortTimePattern = "H";
            Check.Equal(Lines("5-hour reset 15", "Weekly reset Sat 13", "Last good check 12"), c.Build().HoverText, "time H");
            Says("5-hour may run out about 13", new Case { Culture = Culture("H") }.FiveUsed(60), "5-hour forecast");

            c = new Case().NoWindow();
            c.R.Weekly.ResetsAtUtc = null;
            c.Week = null;
            c.Now = Jan(9, 6, 30);
            c.Culture.DateTimeFormat.ShortDatePattern = "y";
            PlateIs("From 30 12:00 PM", c, "date y");
        }

        public static void DayNamesComeFromTheCulture()
        {
            Case c = new Case().WeekUsed(72);
            c.Culture = MadeUpDays();
            Says("Weekly may run out Fip, about 1 AM", c, "forecast");
            Check.Equal("Weekly reset Sop 1:30 PM", HoverLine(c, 1), "reset time");

            c = new Case();
            c.Culture = MadeUpDays();
            c.R.SignInEndsUtc = Jan(3, 20);
            Says("Sign in again by Fipday", c, "sign-in");

            c = new Case().NoWindow();
            c.Culture = MadeUpDays();
            c.Now = Jan(3, 6, 30);
            PlateIs("From Wup 12:00 PM", c, "reading");
        }

        // ---- Machine settings

        public static void MachineCultureIsNotUsed()
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture, beforeUi = Thread.CurrentThread.CurrentUICulture;
            try
            {
                foreach (string name in new[] { "de-DE", "ar-SA" })
                {
                    Thread.CurrentThread.CurrentCulture = Thread.CurrentThread.CurrentUICulture = new CultureInfo(name, false);
                    IsBaseResult(new Case().Build(), name);
                    Says("Weekly may run out Fri, about 1 AM", new Case().WeekUsed(72), name);
                    Case signIn = new Case();
                    signIn.R.SignInEndsUtc = Jan(3, 20);
                    Says("Sign in again by Friday", signIn, name);
                    Case old = new Case().NoWindow();
                    old.R.Weekly.ResetsAtUtc = null;
                    old.Week = null;
                    old.Now = Jan(9, 6, 30);
                    PlateIs("From 1/2/2030 12:00 PM", old, name);
                }
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
                Thread.CurrentThread.CurrentUICulture = beforeUi;
            }
        }

        public static void MachineZoneIsNotUsed()
        {
            Case c = new Case();
            c.Zone = Zone("Eastern Standard Time");                                             // UTC-5 in January
            Check.Equal(Lines("5-hour reset 4:30 AM", "Weekly reset Sat 3:00 AM", "Last good check 1:30 AM"), c.Build().HoverText, "hover");
            c.WeekUsed(72);
            Says("Weekly may run out Thu, about 2 PM", c, "36.75 h, Thu 2:15 PM");
            c = new Case();
            c.Zone = Zone("Eastern Standard Time");
            c.R.SignInEndsUtc = Jan(4, 3);
            Says("Sign in again by Thursday", c, "Thu 10 PM");
        }

        public static void EveryTimeIsUtcWhateverItsKind()
        {
            foreach (DateTimeKind kind in new[] { DateTimeKind.Utc, DateTimeKind.Local, DateTimeKind.Unspecified })
            {
                IsBaseResult(new Case().OfKind(kind).Build(), "base, " + kind);
                Says("Weekly may run out Fri, about 1 AM", new Case().WeekUsed(72).OfKind(kind), "forecast, " + kind);
                Case c = new Case();
                c.R.SignInEndsUtc = Jan(3, 20);
                Says("Sign in again by Friday", c.OfKind(kind), "sign-in, " + kind);
            }
        }

        // ---- Hover text

        public static void NearlyUsedWeekWorriesTheMascotButNotTheFire()
        {
            ScreenModel m = new Case().FiveUsed(49).WeekUsed(84).Build();
            Check.Equal(Stage.High, m.Stage, "stage");
            Check.Equal(2, m.Logs, "logs");
            foreach (double week in new[] { 0.0, 45, 84 })                              // the fire follows this
                Check.Equal(51, new Case().FiveUsed(49).WeekUsed(week).Build().FiveHour.Left, "5-hour left");
        }

        public static void LiveHoverGivesOnlyTimesOnA12And24HourClock()
        {
            Case c = new Case();
            Check.Equal(Lines("5-hour reset 3:00 PM", "Weekly reset Sat 1:30 PM", "Last good check 12:00 PM"),
                c.Build().HoverText, "12-hour");
            c.Culture = Clock24();
            Check.Equal(Lines("5-hour reset 15:00", "Weekly reset Sat 13:30", "Last good check 12:00"),
                c.Build().HoverText, "24-hour");
        }

        public static void LowUsedUpAndForecastGiveJustTheThreeLines()
        {
            Case low = new Case().FiveUsed(95);
            low.Five = null;
            var cases = new Dictionary<string, Case>
            {
                { "5-hour has 5% left", low },
                { "Both limits reached", new Case().FiveUsed(100).WeekUsed(100) },
                { "5-hour may run out about 1:20 PM", new Case().FiveUsed(60) },
                { "Weekly may run out Fri, about 1 AM", new Case().WeekUsed(72) }
            };
            foreach (KeyValuePair<string, Case> row in cases)
            {
                ScreenModel m = row.Value.Build();
                Check.Equal(row.Key, m.Message, "message");
                Check.Equal(Lines(FiveReset, WeekReset, CheckLine), m.HoverText, row.Key);
                row.Value.Culture = Clock24();
                string hover = row.Value.Build().HoverText;
                Check.Equal(Lines("5-hour reset 15:00", "Weekly reset Sat 13:30", "Last good check 12:00"), hover, row.Key);
                Check.True(!hover.Contains("%") && !hover.Contains("may run out"), row.Key + ": " + hover);
            }
        }

        public static void SignInLineComesFirstWhateverTheLimits()
        {
            var cases = new[]
            {
                new Case(), new Case().FiveUsed(100).WeekUsed(100), new Case().FiveUsed(80), new Case().WeekUsed(72),
                new Case { Last = null }
            };
            foreach (Case c in cases)
            {
                c.R.SignInEndsUtc = Jan(3, 20);
                Check.Equal(Lines("Sign in again by Friday", FiveReset, WeekReset, CheckLine), c.Build().HoverText, "sign-in");
                c.Culture = Clock24();
                Check.Equal(Lines("Sign in again by Friday", "5-hour reset 15:00", "Weekly reset Sat 13:30",
                    "Last good check 12:00"), c.Build().HoverText, "sign-in, 24-hour");
            }
        }

        public static void ProblemLineComesFirstAndReplacesTheLastGoodCheck()
        {
            var problems = new Dictionary<CheckOutcome, string>
            {
                { CheckOutcome.NoLimits, "No internet. These numbers are from " },
                { CheckOutcome.Failed, "Can't update. These numbers are from " },
                { CheckOutcome.TimedOut, "Can't update. These numbers are from " }
            };
            foreach (KeyValuePair<CheckOutcome, string> p in problems)
            {
                Case c = new Case().Outcome(p.Key);
                c.R.SignInEndsUtc = Jan(3, 20);                                                  // no second message
                ScreenModel m = c.Build();
                ScreenIs(ScreenState.Live, null, p.Value + "12:00 PM", m, p.Key.ToString());
                Check.Equal(Lines(p.Value + "12:00 PM", FiveReset, WeekReset), m.HoverText, p.Key.ToString());
                c.Culture = Clock24();
                Check.Equal(Lines(p.Value + "12:00", "5-hour reset 15:00", "Weekly reset Sat 13:30"),
                    c.Build().HoverText, p.Key + ", 24-hour");
            }
        }

        public static void ResetLinesAreLeftOutWithoutAResetTime()
        {
            Case c = new Case().FiveUsed(95);
            c.R.FiveHour.ResetsAtUtc = c.R.Weekly.ResetsAtUtc = null;
            c.Five = c.Week = null;
            Check.Equal(CheckLine, c.Build().HoverText, "neither");
            c.R.FiveHour = null;
            c.Culture = Clock24();
            Check.Equal(Lines(Next, "Last good check 12:00"), c.Build().HoverText, "no window");
        }

        public static void ModelLimitsFollowTheWeekInOrder()
        {
            Case c = new Case();
            c.R.ModelWeekly.Add(Limit("Model A", 20, Jan(5, 8)));
            ScreenModel m = c.Build();
            Check.Equal(Lines(FiveReset, WeekReset, "Model A: 80% left, resets Sat 1:30 PM", CheckLine), m.HoverText, "one");

            c.R.ModelWeekly.Insert(0, Limit("Model Z", 99.5, null));
            Check.Equal(Lines(FiveReset, WeekReset, "Model Z: 1% left", "Model A: 80% left, resets Sat 1:30 PM", CheckLine),
                c.Build().HoverText, "two, in list order");
        }

        public static void ModelLimitsNeverChangeTheScreen()
        {
            Case c = new Case();
            c.R.ModelWeekly.Add(Limit("Model A", 100, Jan(2, 6, 31)));                          // used up, reset passed just now
            ModelIs(ScreenState.Live, null, OnTrack, Stage.Medium, 4, "55 White", "70 White [3h]", "55 White [4d]",
                Lines(FiveReset, WeekReset, "Model A: Reset due, checking", CheckLine), c.Build(), "passed reset");
        }

        public static void UnnamedModelLimitsAreSkipped()
        {
            Case c = new Case();
            c.R.ModelWeekly.Add(null);
            foreach (string name in new[] { null, "", "  " }) c.R.ModelWeekly.Add(Limit(name, 20, Jan(5, 8)));
            c.R.ModelWeekly.Add(Limit("Model A", 20, Jan(5, 8)));
            Check.Equal(Lines(FiveReset, WeekReset, "Model A: 80% left, resets Sat 1:30 PM", CheckLine),
                c.Build().HoverText, "null and blank");
            c.R.ModelWeekly = null;
            IsBaseResult(c.Build(), "null list");
        }

        public static void MainLimitsHaveFixedNames()
        {
            Case c = new Case();
            c.R.FiveHour.Name = "Other";
            c.R.Weekly.Name = null;
            IsBaseResult(c.Build(), "names");
            c.FiveUsed(100);
            Says("5-hour limit reached. Weekly still has 55% left", c, "message");
        }

        // ---- Inputs

        public static void InputsAreNeverChangedAndResultsAreNew()
        {
            foreach (KeyValuePair<string, Case> row in EveryRow())
            {
                Case c = row.Value;
                if (c.R != null) c.R.SignInEndsUtc = Jan(4);
                if (c.R != null) c.R.ModelWeekly.AddRange(new[] { Limit("Model Z", 10, null), null, Limit("", 5, Jan(5, 8)), Limit("Model A", 20, Jan(5, 8)) });
                string before = c.Snapshot();
                ScreenModel first = c.Build(), second = c.Build();
                Check.Equal(before, c.Snapshot(), row.Key + ": inputs");
                Check.True(!object.ReferenceEquals(first, second), row.Key + ": same model twice");
                Check.True(first.FiveHour == null || !object.ReferenceEquals(first.FiveHour, second.FiveHour), row.Key + ": same 5-hour view twice");
                Check.True(first.Weekly == null || !object.ReferenceEquals(first.Weekly, second.Weekly), row.Key + ": same weekly view twice");
            }
        }

        // ---- Nothing throws

        public static void NoCombinationThrowsOrContradictsItself()
        {
            string[] shapes = { "null", "no reset", "passed", "running" };
            foreach (CheckOutcome? outcome in OutcomesAndNull())
                foreach (bool haveGood in new[] { true, false })
                    foreach (string five in shapes)
                        foreach (string week in shapes)
                            foreach (bool memories in new[] { true, false })
                                foreach (double used in new[] { 0, 50, 99.9, 100, 130 })
                                    foreach (DateTimeKind kind in new[] { DateTimeKind.Utc, DateTimeKind.Local, DateTimeKind.Unspecified })
                                    {
                                        Case c = new Case().FiveUsed(used).WeekUsed(used);
                                        c.R.FiveHour = Shaped(c.R.FiveHour, five, c.Now);
                                        c.R.Weekly = Shaped(c.R.Weekly, week, c.Now);
                                        // A memory belongs to its limit: without a reset time there is none.
                                        c.Five = memories ? MemoryFor(c.R.FiveHour, TimeSpan.FromHours(5)) : null;
                                        c.Week = memories ? MemoryFor(c.R.Weekly, TimeSpan.FromDays(7)) : null;
                                        c.Outcome(outcome);
                                        if (!haveGood) c.Good = null;
                                        c.OfKind(kind);

                                        string what = string.Format("{0}, last good {1}, 5-hour {2}, week {3}, memories {4}, used {5}, {6}",
                                            Name(outcome), haveGood, five, week, memories, used, kind);
                                        ScreenModel m;
                                        try { m = c.Build(); }
                                        catch (Exception e) { throw new Exception(what + ": threw " + e.GetType().Name + ": " + e.Message); }

                                        bool reading = week != "null" && (haveGood || outcome == CheckOutcome.Ok);
                                        ScreenState expected = StateWithReading(outcome, five == "passed" || week == "passed");
                                        if (!reading && expected != ScreenState.SignIn) expected = ScreenState.Error;
                                        Check.Equal(expected, m.State, what);
                                        IsConsistent(m, what);
                                    }
        }

        // ---- Made-up data

        private static DateTime Jan(int day, int hour = 0, int minute = 0, int second = 0)
        {
            return new DateTime(2030, 1, day, hour, minute, second, DateTimeKind.Utc);
        }

        private static DateTime Dec29(int hour, int minute = 0)
        {
            return new DateTime(2029, 12, 29, hour, minute, 0, DateTimeKind.Utc);
        }

        private static Limit Limit(string name, double used, DateTime? resets)
        {
            return new Limit { Name = name, UsedPercent = used, ResetsAtUtc = resets };
        }

        private static ForecastMemory Memory(DateTime start, DateTime? resets, double used)
        {
            return new ForecastMemory { StartUtc = start, UsedAtStart = 0, ResetsAtUtc = resets, LastUsed = used };
        }

        private static ForecastMemory MemoryFor(Limit limit, TimeSpan window)
        {
            if (limit == null || limit.ResetsAtUtc == null) return null;
            return Memory(limit.ResetsAtUtc.Value - window, limit.ResetsAtUtc, limit.UsedPercent);
        }

        private static TimeZoneInfo Zone(string id) { return TimeZoneInfo.FindSystemTimeZoneById(id); }

        /// <summary>US English with every used setting fixed, so the laptop's own settings can't matter.</summary>
        internal static CultureInfo Culture(string shortTime = "h:mm tt")
        {
            var culture = new CultureInfo("en-US", false);
            culture.DateTimeFormat.ShortTimePattern = shortTime;
            culture.DateTimeFormat.ShortDatePattern = "M/d/yyyy";
            culture.DateTimeFormat.TimeSeparator = ":";
            culture.DateTimeFormat.DateSeparator = "/";
            culture.DateTimeFormat.AMDesignator = "AM";
            culture.DateTimeFormat.PMDesignator = "PM";
            return culture;
        }

        private static CultureInfo Clock24() { return Culture("HH:mm"); }

        private static CultureInfo MadeUpDays()
        {
            CultureInfo culture = Culture();
            culture.DateTimeFormat.AbbreviatedDayNames = new[] { "Sup", "Mop", "Tup", "Wup", "Thup", "Fip", "Sop" };
            culture.DateTimeFormat.DayNames = new[] { "Supday", "Mopday", "Tupday", "Wupday", "Thupday", "Fipday", "Sopday" };
            return culture;
        }

        /// <summary>The base case, built from new objects each time. Tests change only what they name.</summary>
        internal sealed class Case
        {
            public Reading R;                  // the reading in Last and Good, unless a test replaces them
            public CheckResult Last;
            public Reading Good;
            public ForecastMemory Five = Memory(Jan(2, 4, 30), Jan(2, 9, 30), 30);
            public ForecastMemory Week = Memory(Dec29(8), Jan(5, 8), 45);
            public DateTime Now = Jan(2, 6, 31);
            public TimeZoneInfo Zone = F05ScreenRulesTests.Zone("India Standard Time");
            public CultureInfo Culture = F05ScreenRulesTests.Culture();

            public Case()
            {
                R = new Reading
                {
                    TakenAtUtc = Jan(2, 6, 30),
                    FiveHour = Limit("5-hour", 30, Jan(2, 9, 30)),
                    Weekly = Limit("Weekly", 45, Jan(5, 8))
                };
                Good = R;
                Outcome(CheckOutcome.Ok);
            }

            public ScreenModel Build()
            {
                ScreenModel m = ScreenRules.Build(Last, Good, Five, Week, Now, Zone, Culture);
                Check.True(m != null, "Build returned null");
                // Every test here checks this too: night is 6 PM to 6 AM on the zone's clock, whatever the situation.
                int hour = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(Now, DateTimeKind.Utc), Zone).Hour;
                Check.Equal(hour >= 18 || hour < 6, m.IsNight, "IsNight at " + hour + " o'clock");
                return m;
            }

            /// <summary>Only Ok carries a reading: Good, which may be null.</summary>
            public Case Outcome(CheckOutcome? outcome)
            {
                Last = outcome == null ? null
                    : new CheckResult { Outcome = outcome.Value, Reading = outcome == CheckOutcome.Ok ? Good : null };
                return this;
            }

            public Case FiveUsed(double used) { R.FiveHour.UsedPercent = Five.LastUsed = used; return this; }

            public Case WeekUsed(double used) { R.Weekly.UsedPercent = Week.LastUsed = used; return this; }

            public Case TakenAt(DateTime time) { R.TakenAtUtc = time; return this; }

            public Case NoWindow() { R.FiveHour = null; Five = null; return this; }

            public Case OfKind(DateTimeKind kind)
            {
                Now = DateTime.SpecifyKind(Now, kind);
                R.TakenAtUtc = DateTime.SpecifyKind(R.TakenAtUtc, kind);
                R.SignInEndsUtc = OfKind(R.SignInEndsUtc, kind);
                foreach (Limit limit in new[] { R.FiveHour, R.Weekly }.Where(l => l != null))
                    limit.ResetsAtUtc = OfKind(limit.ResetsAtUtc, kind);
                foreach (ForecastMemory memory in new[] { Five, Week }.Where(f => f != null))
                {
                    memory.StartUtc = DateTime.SpecifyKind(memory.StartUtc, kind);
                    memory.ResetsAtUtc = OfKind(memory.ResetsAtUtc, kind);
                }
                return this;
            }

            private static DateTime? OfKind(DateTime? time, DateTimeKind kind)
            {
                return time == null ? time : DateTime.SpecifyKind(time.Value, kind);
            }

            /// <summary>Every field of every input as text.</summary>
            public string Snapshot()
            {
                return string.Join("\n", Last == null ? "null" : Last.Outcome + " " + Text(Last.Reading),
                    Text(Good), Text(Five), Text(Week), Text(Now), Zone.Id, Text(Culture));
            }

            private static string Text(CultureInfo c)
            {
                DateTimeFormatInfo f = c.DateTimeFormat;
                return string.Join("|", c.Name, f.ShortTimePattern, f.ShortDatePattern, f.AMDesignator, f.PMDesignator,
                    f.TimeSeparator, f.DateSeparator, string.Join(",", f.DayNames), string.Join(",", f.AbbreviatedDayNames));
            }

            private static string Text(Reading r)
            {
                if (r == null) return "null";
                string models = r.ModelWeekly == null ? "null" : string.Join(",", r.ModelWeekly.Select(l => Text(l)));
                return string.Join("|", Text(r.TakenAtUtc), Text(r.FiveHour), Text(r.Weekly), Text(r.SignInEndsUtc), models);
            }

            private static string Text(Limit l)
            {
                return l == null ? "null" : string.Join(" ", "'" + l.Name + "'", l.UsedPercent.ToString("R", CultureInfo.InvariantCulture), Text(l.ResetsAtUtc));
            }

            private static string Text(ForecastMemory f)
            {
                return f == null ? "null" : string.Join(" ", Text(f.StartUtc), f.UsedAtStart.ToString("R", CultureInfo.InvariantCulture),
                    Text(f.ResetsAtUtc), f.LastUsed.ToString("R", CultureInfo.InvariantCulture));
            }

            private static string Text(DateTime? time)
            {
                return time == null ? "null" : time.Value.Ticks + time.Value.Kind.ToString();
            }
        }

        /// <summary>No window; week 80 used after 4 of 7 days, so it runs out 20 x 96 / 80 = 24 h after the reading.</summary>
        private static Case ClockChange(DateTime taken)
        {
            Case c = new Case().NoWindow().TakenAt(taken).WeekUsed(80);
            c.Zone = Zone("Eastern Standard Time");
            c.R.Weekly.ResetsAtUtc = c.Week.ResetsAtUtc = taken.AddDays(3);
            c.Week.StartUtc = taken.AddDays(-4);
            c.Now = taken.AddMinutes(1);
            return c;
        }

        private static Limit Shaped(Limit limit, string shape, DateTime now)
        {
            if (shape == "null") return null;
            if (shape == "no reset") limit.ResetsAtUtc = null;
            if (shape == "passed") limit.ResetsAtUtc = now;
            return limit;
        }

        private sealed class Problem
        {
            public CheckOutcome Outcome;
            public ScreenState State;
            public string Plate, Message;
        }

        private static Problem[] Problems()
        {
            return new[]
            {
                new Problem { Outcome = CheckOutcome.ClaudeMissing, State = ScreenState.Error, Plate = "Claude Code not found",
                    Message = "Claude Code wasn't found: install it, then click the widget to check again." },
                new Problem { Outcome = CheckOutcome.ClaudeTooOld, State = ScreenState.Error, Plate = "Claude Code too old",
                    Message = "Claude Code is too old: update it, then click the widget to check again." },
                new Problem { Outcome = CheckOutcome.ReportChanged, State = ScreenState.Error, Plate = "Report changed",
                    Message = "Claude Code's report changed. The widget needs an update." },
                new Problem { Outcome = CheckOutcome.SignInEnded, State = ScreenState.SignIn, Plate = "Sign in",
                    Message = "Sign in to see your usage" }
            };
        }

        private static IEnumerable<CheckOutcome?> OutcomesAndNull()
        {
            return Enum.GetValues(typeof(CheckOutcome)).Cast<CheckOutcome?>().Concat(new CheckOutcome?[] { null });
        }

        private static string Name(CheckOutcome? outcome) { return outcome == null ? "last null" : outcome.ToString(); }

        /// <summary>One case for each row of the screen table.</summary>
        internal static Dictionary<string, Case> EveryRow()
        {
            var rows = new Dictionary<string, Case>();
            foreach (Problem p in Problems()) rows.Add("rows 1 to 4, " + p.Outcome, new Case().Outcome(p.Outcome));
            foreach (CheckOutcome? outcome in new CheckOutcome?[] { null, CheckOutcome.NoLimits, CheckOutcome.Failed })
            {
                var none = new Case { Good = null };
                rows.Add("rows 5 to 7, " + Name(outcome), none.Outcome(outcome));
            }
            var due = new Case();
            due.Now = Jan(2, 9, 30);
            rows.Add("row 8", due);
            rows.Add("row 9", new Case().Outcome(CheckOutcome.NoLimits));
            rows.Add("row 10", new Case().Outcome(CheckOutcome.TimedOut));
            var old = new Case();
            old.Now = Jan(2, 6, 51);
            rows.Add("row 11", old);
            rows.Add("row 12", new Case());
            rows.Add("row 12, forecast", new Case().FiveUsed(60).WeekUsed(72));
            rows.Add("row 12, lastGood null", new Case { Good = null });
            return rows;
        }

        // ---- Checks

        private static string Lines(params string[] lines) { return string.Join("\n", lines); }

        /// <summary>A view as text, such as "70 White [3h]" or "0 Red [3h] bright".</summary>
        internal static string View(LimitView v)
        {
            if (v == null) return "null";
            return string.Format("{0} {1} [{2}]{3}", v.Left, v.Tone, v.ResetText ?? "null", v.ResetBright ? " bright" : "");
        }

        private static void ModelIs(ScreenState state, string plate, string message, Stage stage, int logs, string ring,
            string five, string week, string hover, ScreenModel m, string what)
        {
            ScreenIs(state, plate, message, m, what);
            Check.Equal(stage, m.Stage, what + ": Stage");
            Check.Equal(logs, m.Logs, what + ": Logs");
            Check.Equal(ring, m.RingLeft + " " + m.RingTone, what + ": ring");
            Check.Equal(five, View(m.FiveHour), what + ": FiveHour");
            Check.Equal(week, View(m.Weekly), what + ": Weekly");
            Check.Equal(hover, m.HoverText, what + ": HoverText");
        }

        private static void ScreenIs(ScreenState state, string plate, string message, ScreenModel m, string what)
        {
            Check.Equal(message, m.Message, what + ": Message");
            Check.Equal(state, m.State, what + ": State");
            Check.Equal(plate, m.PlateText, what + ": PlateText");
        }

        private static void IsBaseResult(ScreenModel m, string what)
        {
            ModelIs(ScreenState.Live, null, OnTrack, Stage.Medium, 4, "55 White", "70 White [3h]", "55 White [4d]",
                Lines(FiveReset, WeekReset, CheckLine), m, what);
        }

        private static void HasNoNumbers(ScreenState state, string plate, string message, ScreenModel m, string what)
        {
            ModelIs(state, plate, message, Stage.Exhausted, 0, "0 White", "null", "null", message, m, what);
        }

        /// <summary>The state when there is a reading. Faded: it is old or a reset time has passed.</summary>
        private static ScreenState StateWithReading(CheckOutcome? outcome, bool faded)
        {
            switch (outcome)
            {
                case CheckOutcome.ClaudeMissing:
                case CheckOutcome.ClaudeTooOld:
                case CheckOutcome.ReportChanged: return ScreenState.Error;
                case CheckOutcome.SignInEnded: return ScreenState.SignIn;
                default: return faded ? ScreenState.Faded : ScreenState.Live;
            }
        }

        /// <summary>Live and Faded have both views, SignIn and Error neither, and only Live has no plate.</summary>
        private static void IsConsistent(ScreenModel m, string what)
        {
            bool numbers = m.State == ScreenState.Live || m.State == ScreenState.Faded;
            Check.Equal(numbers, m.FiveHour != null, what + ": has a 5-hour view");
            Check.Equal(numbers, m.Weekly != null, what + ": has a weekly view");
            Check.Equal(m.State == ScreenState.Live, m.PlateText == null, what + ": PlateText is null");
            Check.True(!string.IsNullOrEmpty(m.Message), what + ": no message");
            Check.True(!string.IsNullOrEmpty(m.HoverText), what + ": no hover text");
            Check.True(m.State == ScreenState.Live || m.HoverText.StartsWith(m.Message, StringComparison.Ordinal), what + ": hover starts with the message");
            Check.True(!m.HoverText.EndsWith("\n", StringComparison.Ordinal), what + ": hover ends with a line break");
        }

        /// <summary>The message on a live screen.</summary>
        private static void Says(string message, Case c, string what)
        {
            ScreenModel m = c.Build();
            ScreenIs(ScreenState.Live, null, message, m, what);
        }

        private static void LowIs(double fiveUsed, double weekUsed, string message)
        {
            Case c = new Case().FiveUsed(fiveUsed).WeekUsed(weekUsed);
            c.Five = c.Week = null;
            Says(message, c, fiveUsed + " and " + weekUsed + " used");
        }

        private static void RingIs(int left, Tone tone, double fiveUsed, double weekUsed)
        {
            ScreenModel m = new Case().FiveUsed(fiveUsed).WeekUsed(weekUsed).Build();
            Check.Equal(left + " " + tone, m.RingLeft + " " + m.RingTone, fiveUsed + " and " + weekUsed + " used");
        }

        private static void SignInIs(string message, DateTime ends)
        {
            Case c = new Case();
            c.R.SignInEndsUtc = ends;
            Says(message, c, string.Format("sign-in ends {0:u}", ends));
        }

        private static void PlateIs(string plate, Case c, string what)
        {
            ScreenModel m = c.Build();
            ScreenIs(ScreenState.Faded, plate, "These numbers are from " + plate.Substring("From ".Length), m, what);
        }

        private static string HoverLine(Case c, int line) { return c.Build().HoverText.Split('\n')[line]; }

        private static void ResetLineIs(string line, DateTime weekResets)
        {
            Case c = new Case();
            c.R.Weekly.ResetsAtUtc = weekResets;
            c.Week = null;
            Check.Equal(line, HoverLine(c, 1), string.Format("reset {0:u}", weekResets));
        }
    }
}
