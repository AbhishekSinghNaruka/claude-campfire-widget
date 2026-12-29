// Turns a check result and the time now into everything the screen needs (SPEC.md section 4).
// Pure functions: no state, no clock reads, no I/O, and nothing passed in is changed.
// The caller passes the time zone and culture in, so the machine's own are never used.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace Campfire
{
    public static class ScreenRules
    {
        private const string FiveHourName = "5-hour";
        private const string WeekName = "Weekly";
        private const string ResetDueText = "Reset due, checking";
        private const string CantUpdateText = "Can't update yet";
        private const int LowLeft = 25;

        private static readonly TimeSpan FiveHourWindow = TimeSpan.FromHours(5);
        private static readonly TimeSpan WeekWindow = TimeSpan.FromDays(7);
        private static readonly TimeSpan OldAfter = TimeSpan.FromMinutes(20);
        private static readonly TimeSpan SignInNotice = TimeSpan.FromDays(3);
        private static readonly TimeSpan OneDay = TimeSpan.FromDays(1);

        // Night, on the local clock: from the first time up to, but not including, the second.
        private static readonly TimeSpan NightStarts = TimeSpan.FromHours(18);
        private static readonly TimeSpan NightEnds = TimeSpan.FromHours(6);

        public static ScreenModel Build(CheckResult last, Reading lastGood, ForecastMemory five, ForecastMemory week,
            DateTime nowUtc, TimeZoneInfo zone, CultureInfo culture,
            DateTime? checkEndedUtc = null, DateTime? nextCheckUtc = null)
        {
            ScreenModel model = Situation(last, lastGood, five, week, checkEndedUtc, nowUtc, zone, culture);
            // Only after a failed check, and only for a time still to come.
            if (IsFailed(last) && nextCheckUtc > nowUtc)
                model.HoverText += "\nNext try at "
                    + DayAndTime(nextCheckUtc.Value, nextCheckUtc.Value, nowUtc, zone, culture);
            model.IsNight = IsNight(nowUtc, zone);
            return model;
        }

        // The check gave no numbers. Why can't be told: offline and "too many requests" look the same.
        private static bool IsFailed(CheckResult last)
        {
            return last != null && (last.Outcome == CheckOutcome.NoLimits || last.Outcome == CheckOutcome.Failed
                || last.Outcome == CheckOutcome.TimedOut);
        }

        private static bool IsNight(DateTime nowUtc, TimeZoneInfo zone)
        {
            TimeSpan time = Local(nowUtc, zone).TimeOfDay;
            return time >= NightStarts || time < NightEnds;
        }

        private static ScreenModel Situation(CheckResult last, Reading lastGood, ForecastMemory five,
            ForecastMemory week, DateTime? checkEndedUtc, DateTime nowUtc, TimeZoneInfo zone, CultureInfo culture)
        {
            Reading reading = lastGood;
            if (reading == null && last != null && last.Outcome == CheckOutcome.Ok) reading = last.Reading;
            if (reading != null && reading.Weekly == null) reading = null;

            // These four come first: they mean there is no live number, whatever was read before.
            if (last != null)
            {
                switch (last.Outcome)
                {
                    case CheckOutcome.ClaudeMissing:
                        return NoNumbers(ScreenState.Error, "Claude Code not found",
                            "Claude Code wasn't found: install it, then click the widget to check again.");
                    case CheckOutcome.ClaudeTooOld:
                        return NoNumbers(ScreenState.Error, "Claude Code too old",
                            "Claude Code is too old: update it, then click the widget to check again.");
                    case CheckOutcome.ReportChanged:
                        return NoNumbers(ScreenState.Error, "Report changed",
                            "Claude Code's report changed. The widget needs an update.");
                    case CheckOutcome.SignInEnded:
                        return NoNumbers(ScreenState.SignIn, "Sign in", "Sign in to see your usage");
                }
            }

            if (reading == null)
            {
                if (last == null) return NoNumbers(ScreenState.Error, "Checking", "Checking your usage");
                return NoNumbers(ScreenState.Error, CantUpdateText, CantUpdateText);
            }

            ScreenModel model = Numbers(reading, nowUtc);
            string taken = DayAndTime(reading.TakenAtUtc, reading.TakenAtUtc, nowUtc, zone, culture);
            bool old = (nowUtc - reading.TakenAtUtc).Duration() > OldAfter;
            model.State = old ? ScreenState.Faded : ScreenState.Live;
            model.PlateText = old ? "From " + taken : null;

            string dueText = ResetDueText;
            if (IsDue(reading.FiveHour, nowUtc) || IsDue(reading.Weekly, nowUtc))
            {
                // "Checking" stops being true once a check has ended after the reset and failed.
                bool stuck = IsFailed(last) && checkEndedUtc != null
                    && (IsDue(reading.FiveHour, checkEndedUtc.Value) || IsDue(reading.Weekly, checkEndedUtc.Value));
                if (stuck) dueText = CantUpdateText;
                model.State = ScreenState.Faded;
                model.PlateText = dueText;
                model.Message = stuck ? CantUpdateText + ". These numbers are from " + taken : ResetDueText;
            }
            else if (IsFailed(last))
                model.Message = CantUpdateText + ". These numbers are from " + taken;
            else if (old)
                model.Message = "These numbers are from " + taken;
            else
                model.Message = LiveMessage(model, reading, five, week, nowUtc, zone, culture);

            if (model.State == ScreenState.Live)
                model.HoverText = LiveHover(model.Message, taken, last, reading, nowUtc, zone, culture);
            else
                model.HoverText = Hover(model.Message, taken, dueText, reading, nowUtc, zone, culture);
            return model;
        }

        // A screen without numbers. The mascot is still and the logs and ring are empty.
        private static ScreenModel NoNumbers(ScreenState state, string plate, string message)
        {
            return new ScreenModel
            {
                State = state,
                Stage = Stage.Exhausted,
                Logs = 0,
                PlateText = plate,
                Message = message,
                HoverText = message,
                RingLeft = 0,
                RingTone = Tone.White
            };
        }

        private static ScreenModel Numbers(Reading reading, DateTime nowUtc)
        {
            // Only a missing 5-hour window means 100% left.
            int fiveLeft = reading.FiveHour == null ? 100 : LookRules.Left(reading.FiveHour.UsedPercent);
            int weekLeft = LookRules.Left(reading.Weekly.UsedPercent);
            DateTime? fiveReset = reading.FiveHour == null ? null : reading.FiveHour.ResetsAtUtc;
            DateTime? weekReset = reading.Weekly.ResetsAtUtc;
            int ring = LookRules.RingLeft(fiveLeft, weekLeft);

            return new ScreenModel
            {
                Stage = LookRules.StageFor(fiveLeft, weekLeft),
                Logs = LookRules.Logs(weekLeft),
                FiveHour = View(fiveLeft, LookRules.HoursText(Capped(fiveReset, nowUtc, FiveHourWindow), nowUtc)),
                Weekly = View(weekLeft, LookRules.DaysText(Capped(weekReset, nowUtc, WeekWindow), nowUtc)),
                RingLeft = ring,
                RingTone = LookRules.ToneFor(ring)
            };
        }

        private static LimitView View(int left, string resetText)
        {
            return new LimitView
            {
                Left = left,
                Tone = LookRules.ToneFor(left),
                ResetText = resetText,
                ResetBright = left == 0
            };
        }

        // The hourglass never shows more than the window.
        private static DateTime? Capped(DateTime? resetsAtUtc, DateTime nowUtc, TimeSpan window)
        {
            if (resetsAtUtc == null || resetsAtUtc.Value <= nowUtc + window) return resetsAtUtc;
            return nowUtc + window;
        }

        private static bool IsDue(Limit limit, DateTime nowUtc)
        {
            return limit != null && limit.ResetsAtUtc != null && limit.ResetsAtUtc.Value <= nowUtc;
        }

        // The message when the numbers are live. The first that applies wins.
        private static string LiveMessage(ScreenModel model, Reading reading, ForecastMemory five, ForecastMemory week,
            DateTime nowUtc, TimeZoneInfo zone, CultureInfo culture)
        {
            int fiveLeft = model.FiveHour.Left;
            int weekLeft = model.Weekly.Left;

            if (fiveLeft == 0 && weekLeft == 0) return "Both limits reached";
            if (fiveLeft == 0) return "5-hour limit reached. Weekly still has " + weekLeft + "% left";
            if (weekLeft == 0) return "Weekly limit reached. 5-hour still has " + fiveLeft + "% left";

            string forecast = ForecastMessage(reading, five, week, nowUtc, zone, culture);
            if (forecast != null) return forecast;

            if (Math.Min(fiveLeft, weekLeft) <= LowLeft)
            {
                if (fiveLeft <= weekLeft) return FiveHourName + " has " + fiveLeft + "% left";
                return WeekName + " has " + weekLeft + "% left";
            }

            return SignInMessage(reading, nowUtc, zone, culture) ?? "On track until both resets";
        }

        // Null unless the sign-in ends within the notice time.
        private static string SignInMessage(Reading reading, DateTime nowUtc, TimeZoneInfo zone, CultureInfo culture)
        {
            if (reading.SignInEndsUtc == null) return null;
            DateTime ends = reading.SignInEndsUtc.Value;
            if (ends <= nowUtc || ends - nowUtc > SignInNotice) return null;
            return "Sign in again by " + Format(Local(ends, zone), "dddd", culture);
        }

        // Null when neither limit is forecast to run out, or the time to show has already passed.
        private static string ForecastMessage(Reading reading, ForecastMemory five, ForecastMemory week,
            DateTime nowUtc, TimeZoneInfo zone, CultureInfo culture)
        {
            // Worked out from when the reading was taken, so it doesn't slide between checks.
            DateTime? fiveOut = Forecast.RunsOutUtc(five, reading.FiveHour, reading.TakenAtUtc, FiveHourWindow);
            DateTime? weekOut = Forecast.RunsOutUtc(week, reading.Weekly, reading.TakenAtUtc, WeekWindow);
            if (fiveOut == null && weekOut == null) return null;

            bool isWeek = fiveOut == null || (weekOut != null && weekOut.Value < fiveOut.Value);
            DateTime runsOut = isWeek ? weekOut.Value : fiveOut.Value;
            Limit limit = isWeek ? reading.Weekly : reading.FiveHour;
            TimeSpan step = isWeek ? TimeSpan.FromHours(1) : TimeSpan.FromMinutes(5);

            // Rounded on the local clock, then applied to UTC, which stays right when the clocks change.
            DateTime local = Local(runsOut, zone);
            DateTime shown = runsOut + (Forecast.Round(local, step) - local);
            if (shown >= limit.ResetsAtUtc.Value) shown -= step;
            if (shown <= nowUtc) return null;

            DateTime shownLocal = Local(shown, zone);
            string pattern = culture.DateTimeFormat.ShortTimePattern;
            if (isWeek && pattern.Contains("h") && pattern.Contains("t") && pattern.Contains(":mm"))
                pattern = pattern.Replace(":mm", "");

            string day = shown - nowUtc < OneDay ? "" : Format(shownLocal, "ddd", culture) + ", ";
            return (isWeek ? WeekName : FiveHourName) + " may run out " + day + "about "
                + Format(shownLocal, pattern, culture);
        }

        // Live numbers are already in the picture, so the hover text mostly gives times.
        private static string LiveHover(string message, string taken, CheckResult last, Reading reading,
            DateTime nowUtc, TimeZoneInfo zone, CultureInfo culture)
        {
            // Live and not Ok can only be a failed check, and then the message says so and gives the time.
            bool problem = last != null && last.Outcome != CheckOutcome.Ok;
            var lines = new List<string>();
            string first = problem ? message : SignInMessage(reading, nowUtc, zone, culture);
            if (first != null) lines.Add(first);
            if (NoWindow(reading.FiveHour))
                lines.Add(FiveHourName + " starts with your next message");
            else if (reading.FiveHour.ResetsAtUtc != null)
                lines.Add(FiveHourName + " reset " + ResetTime(reading.FiveHour, nowUtc, zone, culture));
            if (reading.Weekly.ResetsAtUtc != null)
                lines.Add(WeekName + " reset " + ResetTime(reading.Weekly, nowUtc, zone, culture));
            AddModelLines(lines, ResetDueText, reading, nowUtc, zone, culture);
            if (!problem) lines.Add("Last good check " + taken);
            return string.Join("\n", lines);
        }

        private static string Hover(string message, string taken, string dueText, Reading reading, DateTime nowUtc,
            TimeZoneInfo zone, CultureInfo culture)
        {
            var lines = new List<string>();
            lines.Add(message);
            lines.Add(NoWindow(reading.FiveHour)
                ? FiveHourName + ": 100% left. Starts with your next message"
                : LimitLine(FiveHourName, reading.FiveHour, dueText, nowUtc, zone, culture));
            lines.Add(LimitLine(WeekName, reading.Weekly, dueText, nowUtc, zone, culture));
            AddModelLines(lines, dueText, reading, nowUtc, zone, culture);
            lines.Add("Last good check " + taken);
            return string.Join("\n", lines);
        }

        private static void AddModelLines(List<string> lines, string dueText, Reading reading, DateTime nowUtc, TimeZoneInfo zone,
            CultureInfo culture)
        {
            if (reading.ModelWeekly == null) return;
            foreach (Limit model in reading.ModelWeekly)
            {
                if (model == null || string.IsNullOrWhiteSpace(model.Name)) continue;
                lines.Add(LimitLine(model.Name, model, dueText, nowUtc, zone, culture));
            }
        }

        // No 5-hour window is running: none reported, or nothing used and no reset time.
        private static bool NoWindow(Limit limit)
        {
            return limit == null || (limit.ResetsAtUtc == null && limit.UsedPercent == 0);
        }

        private static string LimitLine(string name, Limit limit, string dueText, DateTime nowUtc, TimeZoneInfo zone,
            CultureInfo culture)
        {
            if (IsDue(limit, nowUtc)) return name + ": " + dueText;

            string line = name + ": " + LookRules.Left(limit.UsedPercent) + "% left";
            if (limit.ResetsAtUtc == null) return line;
            return line + ", resets " + ResetTime(limit, nowUtc, zone, culture);
        }

        // Only for a limit that has a reset time.
        private static string ResetTime(Limit limit, DateTime nowUtc, TimeZoneInfo zone, CultureInfo culture)
        {
            // Reports may say 14:59:59.9, so the time shown is the nearest minute.
            DateTime reset = limit.ResetsAtUtc.Value;
            DateTime local = Local(reset, zone);
            DateTime toMinute = reset + (Forecast.Round(local, TimeSpan.FromMinutes(1)) - local);
            return DayAndTime(toMinute, reset, nowUtc, zone, culture);
        }

        // The time, with the day or date when it is far from now. exactUtc decides how far.
        private static string DayAndTime(DateTime shownUtc, DateTime exactUtc, DateTime nowUtc, TimeZoneInfo zone,
            CultureInfo culture)
        {
            DateTime local = Local(shownUtc, zone);
            string time = Format(local, culture.DateTimeFormat.ShortTimePattern, culture);
            if ((exactUtc - nowUtc).Duration() < OneDay) return time;

            string dayPattern = nowUtc - exactUtc >= WeekWindow ? culture.DateTimeFormat.ShortDatePattern : "ddd";
            return Format(local, dayPattern, culture) + " " + time;
        }

        private static DateTime Local(DateTime utc, TimeZoneInfo zone)
        {
            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);
        }

        private static string Format(DateTime local, string pattern, CultureInfo culture)
        {
            // A single letter would be read as a standard format; % makes it a custom one.
            return local.ToString(pattern.Length == 1 ? "%" + pattern : pattern, culture);
        }
    }
}
