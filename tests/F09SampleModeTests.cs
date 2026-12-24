using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Campfire.Tests
{
    /// <summary>
    /// F09: sample mode (docs/SPEC.md sections 4, 11 and 12, docs/PLAN.md F09).
    /// The menu is never opened: its items are clicked with PerformClick. The mouse is played with messages
    /// to the widget's own window, which is moved far off the screen as soon as it exists.
    /// Not covered here, because they need the screen or the owner: how the menu looks, opens and closes,
    /// the start without --sample (the live widget, F13), and memory and processor use (tests/checks/f09-run.ps1).
    /// Failed and TimedOut give the same screen, so which of the two a sample uses can't be seen from outside.
    /// </summary>
    public static class F09SampleModeTests
    {
        private const string NotYours = "Sample numbers, not yours";
        private const string NextMessage = "5-hour: 100% left. Starts with your next message";
        private const string MutexName = @"Local\ClaudeCampfire";
        private static readonly Point Away = new Point(-30000, -30000);

        private static readonly TimeZoneInfo India = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
        private static readonly TimeZoneInfo[] Zones =
        {
            India,
            TimeZoneInfo.FindSystemTimeZoneById("Hawaiian Standard Time"),     // west of UTC
            TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time"),      // west, with daylight saving
            TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time")     // east, with daylight saving
        };
        // Without the user's own changes, so that the result is the same on every laptop.
        private static readonly CultureInfo American = new CultureInfo("en-US", false);
        private static readonly CultureInfo[] Cultures = { new CultureInfo("en-IN", false), American, new CultureInfo("de-DE", false) };

        // ---- The table of the brief

        private sealed class Row
        {
            public string Name, Plate, Message;      // "..." at the end of Plate or Message: a time follows. Message null: any live message
            public ScreenState State;
            public Stage Stage;
            public int Five = -1, Week = -1, Logs;   // -1: no numbers
        }

        private static Row Numbers(string name, ScreenState state, string plate, Stage stage, int five, int week, int logs, string message)
        {
            return new Row { Name = name, State = state, Plate = plate, Stage = stage, Five = five, Week = week, Logs = logs, Message = message };
        }

        private static Row Without(string name, ScreenState state, string plate, string message)
        {
            return new Row { Name = name, State = state, Plate = plate, Message = message, Stage = Stage.Exhausted };
        }

        private static readonly Row[] Table =
        {
            Numbers("Low use", ScreenState.Live, null, Stage.Low, 84, 90, 7, "On track until both resets"),
            Numbers("Medium use", ScreenState.Live, null, Stage.Medium, 45, 67, 5, "On track until both resets"),
            Numbers("High use", ScreenState.Live, null, Stage.High, 15, 40, 3, "5-hour has 15% left"),
            Numbers("5-hour limit used up", ScreenState.Live, null, Stage.Exhausted, 0, 25, 2, "5-hour limit reached. Weekly still has 25% left"),
            Numbers("Week used up", ScreenState.Live, null, Stage.Exhausted, 70, 0, 0, "Weekly limit reached. 5-hour still has 70% left"),
            Numbers("Nearly nothing left", ScreenState.Live, null, Stage.High, 8, 6, 1, null),
            Numbers("Everything left", ScreenState.Live, null, Stage.Low, 100, 100, 7, "On track until both resets"),
            Numbers("No 5-hour window running", ScreenState.Live, null, Stage.Medium, 100, 55, 4, null),
            Numbers("5-hour may run out early", ScreenState.Live, null, Stage.Medium, 40, 80, 6, "5-hour may run out ..."),
            Numbers("Week may run out early", ScreenState.Live, null, Stage.Medium, 75, 50, 4, "Weekly may run out ..."),
            Numbers("Sign-in ends soon", ScreenState.Live, null, Stage.Low, 84, 90, 7, "Sign in again by ..."),
            Numbers("Old numbers", ScreenState.Faded, "From ...", Stage.Medium, 45, 67, 5, "These numbers are from ..."),
            Numbers("No internet, recent numbers", ScreenState.Live, null, Stage.Medium, 45, 67, 5, "No internet. These numbers are from ..."),
            Numbers("No internet, old numbers", ScreenState.Faded, "From ...", Stage.Medium, 45, 67, 5, "No internet. These numbers are from ..."),
            Numbers("Can't update, old numbers", ScreenState.Faded, "From ...", Stage.Medium, 45, 67, 5, "Can't update. These numbers are from ..."),
            Numbers("Reset due", ScreenState.Faded, "Reset due, checking", Stage.Medium, 45, 67, 5, "Reset due, checking"),
            Without("First check", ScreenState.Error, "Checking", "Checking your usage"),
            Without("No internet, no numbers yet", ScreenState.Error, "No internet", "No internet. The widget will try again"),
            Without("Can't update, no numbers yet", ScreenState.Error, "Can't update", "Can't update. The widget will try again"),
            Without("Sign-in ended", ScreenState.SignIn, "Sign in", "Sign in to see your usage"),
            Without("Claude Code not found", ScreenState.Error, "Claude Code not found",
                "Claude Code wasn't found: install it, then click the widget to check again."),
            Without("Claude Code too old", ScreenState.Error, "Claude Code too old",
                "Claude Code is too old: update it, then click the widget to check again."),
            Without("Report changed", ScreenState.Error, "Report changed", "Claude Code's report changed. The widget needs an update.")
        };

        private const int NearlyNothing = 5, NoWindow = 7, SignInSoon = 10, ResetDue = 15, SignInEnded = 19;   // places in the table

        // Local times in every zone. None falls in the hour that daylight saving skips.
        private static readonly string[] LocalTimes =
        {
            "2026-12-24 23:59:30", "2026-12-25 00:00:00", "2026-12-25 00:00:30", "2026-12-31 23:50:00",
            "2027-02-28 12:00:00", "2027-02-28 23:59:59", "2028-02-28 23:40:00", "2027-01-15 05:59:59",
            "2027-01-15 06:00:00", "2027-01-15 17:59:59", "2027-01-15 18:00:00",
            "2027-03-14 01:59:00", "2027-11-07 03:10:00",      // the clocks change in the United States
            "2027-03-28 01:59:00", "2027-10-31 03:10:00"       // and in Europe
        };

        private static DateTime Utc(string local, TimeZoneInfo zone)
        {
            DateTime time = DateTime.ParseExact(local, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            return TimeZoneInfo.ConvertTimeToUtc(time, zone);
        }

        // ---- The samples

        public static void SampleNamesInOrder()
        {
            Check.Equal(string.Join("\n", Table.Select(r => r.Name)), string.Join("\n", SampleMenu.Samples.Select(s => s.Name)), "names of the samples");
        }

        public static void SamplesAreReadOnly()
        {
            Sample second = SampleMenu.Samples[1];
            foreach (Action change in new Action[]
            {
                delegate { SampleMenu.Samples[0] = second; },
                delegate { SampleMenu.Samples.Add(second); },
                delegate { SampleMenu.Samples.RemoveAt(0); }
            })
            {
                bool refused = false;
                try { change(); }
                catch (NotSupportedException) { refused = true; }
                Check.True(refused, "the list of samples can be changed");
            }
        }

        public static void EveryRowAtChosenTimes()
        {
            foreach (TimeZoneInfo zone in Zones)
                foreach (CultureInfo culture in Cultures)
                    foreach (string local in LocalTimes)
                        CheckAll(Utc(local, zone), zone, culture);
        }

        // Eight days in uneven steps, so that every hour and weekday comes by.
        public static void EveryRowAroundTheClock()
        {
            foreach (TimeZoneInfo zone in Zones)
                for (DateTime now = new DateTime(2027, 2, 24, 0, 0, 7, DateTimeKind.Utc); now.Day != 4; now = now.AddMinutes(53.3))
                    CheckAll(now, zone, American);
        }

        private static void CheckAll(DateTime now, TimeZoneInfo zone, CultureInfo culture)
        {
            Check.Equal(Table.Length, SampleMenu.Samples.Count, "number of samples");
            for (int i = 0; i < Table.Length; i++)
            {
                ScreenModel m = SampleMenu.Samples[i].Build(now, zone, culture);
                string at = string.Format(" ({0} {1}, {2}, {3} UTC)", i + 1, Table[i].Name, zone.Id + " " + culture.Name, now.ToString("s"));
                CheckRow(i, m, now, zone, culture, at);
                CheckHover(i, m, now, zone, culture, at);
            }
        }

        private static void CheckRow(int index, ScreenModel m, DateTime now, TimeZoneInfo zone, CultureInfo culture, string at)
        {
            Row row = Table[index];
            Check.Equal(row.State, m.State, "State" + at);
            Check.Equal(row.Stage, m.Stage, "Stage" + at);
            Check.Equal(row.Logs, m.Logs, "Logs" + at);
            TimeSpan clock = TimeZoneInfo.ConvertTimeFromUtc(now, zone).TimeOfDay;
            Check.Equal(clock.Hours >= 18 || clock.Hours < 6, m.IsNight, "IsNight" + at);

            if (row.Plate != null && row.Plate.EndsWith("..."))
                Check.True(IsTime(After(row.Plate, m.PlateText, "PlateText" + at), culture), "no time in PlateText <" + m.PlateText + ">" + at);
            else Check.Equal(row.Plate, m.PlateText, "PlateText" + at);

            if (row.Five < 0)
            {
                Check.True(m.FiveHour == null && m.Weekly == null, "numbers on a screen that must have none" + at);
            }
            else
            {
                CheckLimit(row.Five, m.FiveHour, "5-hour" + at);
                CheckLimit(row.Week, m.Weekly, "Weekly" + at);
                Check.Equal(Math.Min(row.Five, row.Week), m.RingLeft, "RingLeft" + at);
                if (index == NoWindow) Check.Equal("", m.FiveHour.ResetText, "5-hour reset time" + at);
                else if (index != ResetDue) Check.True(Regex.IsMatch(m.FiveHour.ResetText, "^[1-5]h$"), "5-hour reset time <" + m.FiveHour.ResetText + ">" + at);
                if (index != ResetDue) Check.True(Regex.IsMatch(m.Weekly.ResetText, "^[1-7]d$"), "weekly reset time <" + m.Weekly.ResetText + ">" + at);
            }

            if (row.Message == null) Check.True(LiveMessage(m, now, zone, culture), "Message <" + m.Message + ">" + at);
            else if (!row.Message.EndsWith("...")) Check.Equal(row.Message, m.Message, "Message" + at);
            else
            {
                string rest = After(row.Message, m.Message, "Message" + at);
                bool good;
                if (index == SignInSoon) good = IsDayFrom(rest, 0, 3, now, zone, culture);
                else if (row.Message.Contains("may run out")) good = IsForecast(m.Message, now, zone, culture);
                else good = IsTime(rest, culture);
                Check.True(good, "the end of Message <" + m.Message + ">" + at);
                if (m.PlateText != null) Check.Equal(m.PlateText, "From " + rest, "the times in Message and PlateText" + at);
            }
        }

        private static void CheckLimit(int left, LimitView view, string what)
        {
            Check.True(view != null, "no numbers for " + what);
            Check.Equal(left, view.Left, "Left, " + what);
            Check.Equal(left <= 10 ? Tone.Red : left <= 25 ? Tone.Amber : Tone.White, view.Tone, "Tone, " + what);
            Check.Equal(left == 0, view.ResetBright, "ResetBright, " + what);
        }

        private static string After(string start, string text, string what)
        {
            start = start.Substring(0, start.Length - 3);
            Check.True(text != null && text.StartsWith(start) && text.Length > start.Length, what + ": expected <" + start + "...>, got <" + text + ">");
            return text.Substring(start.Length);
        }

        // One of the messages that the rules can give for live numbers with something left.
        private static bool LiveMessage(ScreenModel m, DateTime now, TimeZoneInfo zone, CultureInfo culture)
        {
            int five = m.FiveHour.Left, week = m.Weekly.Left;
            if (IsForecast(m.Message, now, zone, culture)) return true;
            if (Math.Min(five, week) > 25) return m.Message == "On track until both resets";
            return m.Message == (five <= week ? "5-hour has " + five + "% left" : "Weekly has " + week + "% left");
        }

        // "5-hour may run out about 4:35 PM" or "Weekly may run out Fri, about 1 AM", with a time still to come.
        private static bool IsForecast(string message, DateTime now, TimeZoneInfo zone, CultureInfo culture)
        {
            Match match = Regex.Match(message, "^(5-hour|Weekly) may run out (?:([^,]+), )?about (.+)$");
            if (!match.Success) return false;
            bool week = match.Groups[1].Value == "Weekly";
            string day = match.Groups[2].Value;
            string pattern = culture.DateTimeFormat.ShortTimePattern;
            if (week && pattern.Contains("t")) pattern = pattern.Replace(":mm", "");
            DateTime time;
            if (!DateTime.TryParseExact(match.Groups[3].Value, pattern, culture, DateTimeStyles.None, out time)) return false;
            if (time.Minute % (week ? 60 : 5) != 0) return false;
            if (day != "") return week && AbbreviatedDay(day, culture);
            if (week) return true;
            // 5 hours, and one more for a night when the clocks change.
            double hours = (time.TimeOfDay - TimeZoneInfo.ConvertTimeFromUtc(now, zone).TimeOfDay).TotalHours;
            if (hours < 0) hours += 24;
            return hours <= 6;
        }

        private static bool AbbreviatedDay(string text, CultureInfo culture)
        {
            return culture.DateTimeFormat.AbbreviatedDayNames.Contains(text);
        }

        private static bool IsDayFrom(string text, int first, int last, DateTime now, TimeZoneInfo zone, CultureInfo culture)
        {
            DateTime today = TimeZoneInfo.ConvertTimeFromUtc(now, zone).Date;
            for (int i = first; i <= last; i++)
                if (text == today.AddDays(i).ToString("dddd", culture)) return true;
            return false;
        }

        // "4:51 PM", "Fri 4:51 PM" or "12/18/2026 4:51 PM".
        private static bool IsTime(string text, CultureInfo culture)
        {
            string pattern = culture.DateTimeFormat.ShortTimePattern;
            DateTime time;
            if (DateTime.TryParseExact(text, pattern, culture, DateTimeStyles.None, out time)) return true;
            if (DateTime.TryParseExact(text, culture.DateTimeFormat.ShortDatePattern + " " + pattern, culture, DateTimeStyles.None, out time)) return true;
            int space = text.IndexOf(' ');
            return space > 0 && AbbreviatedDay(text.Substring(0, space), culture)
                && DateTime.TryParseExact(text.Substring(space + 1), pattern, culture, DateTimeStyles.None, out time);
        }

        // ScreenRules gives the message, both limits, any model limits and the last check. Only the first line is new.
        private static void CheckHover(int index, ScreenModel m, DateTime now, TimeZoneInfo zone, CultureInfo culture, string at)
        {
            string[] lines = m.HoverText.Split('\n');
            string all = " in <" + m.HoverText.Replace("\n", "|") + ">" + at;
            Check.Equal(NotYours, lines[0], "first hover line" + at);
            Check.True(lines.Length >= 2, "nothing after the first hover line" + at);
            if (m.State == ScreenState.Live)
            {
                CheckLiveHover(index, m, lines, culture, all);
                return;
            }
            Check.Equal(m.Message, lines[1], "second hover line" + at);
            if (Table[index].Five < 0)
            {
                Check.Equal(2, lines.Length, "hover lines" + all);
                return;
            }

            Check.True(lines.Length >= 5, "hover lines are missing" + all);
            if (index == NoWindow) Check.Equal(NextMessage, lines[2], "5-hour hover line" + at);
            else CheckLimitLine("5-hour", Table[index].Five, index == ResetDue, lines[2], culture, all);
            CheckLimitLine("Weekly", Table[index].Week, index == ResetDue, lines[3], culture, all);
            if (index == ResetDue)
                Check.True(lines[2].EndsWith(": Reset due, checking") || lines[3].EndsWith(": Reset due, checking"), "no limit is due" + all);
            for (int i = 4; i < lines.Length - 1; i++)
                Check.True(Regex.IsMatch(lines[i], @"^\S.*: (\d+% left(, resets .+)?|Reset due, checking)$"), "hover line " + (i + 1) + all);

            string last = lines[lines.Length - 1], start = "Last good check ";
            Check.True(last.StartsWith(start) && IsTime(last.Substring(start.Length), culture), "last hover line" + all);
            if (m.PlateText != null && m.PlateText.StartsWith("From "))
                Check.Equal(m.PlateText.Substring(5), last.Substring(start.Length), "time of the last good check" + at);
        }

        // Live: the problem or sign-in line if there is one, then the reset times.
        private static void CheckLiveHover(int index, ScreenModel m, string[] lines, CultureInfo culture, string all)
        {
            bool problem = m.Message.Contains("These numbers are from ");
            int i = 1;
            if (problem || m.Message.StartsWith("Sign in again by ")) Check.Equal(m.Message, lines[i++], "message line" + all);
            if (index == NoWindow) Check.Equal("5-hour starts with your next message", lines[i++], "5-hour hover line" + all);
            else CheckResetLine("5-hour", lines[i++], culture, all);
            CheckResetLine("Weekly", lines[i++], culture, all);
            string start = "Last good check ";
            int end = problem ? lines.Length : lines.Length - 1;
            for (; i < end; i++)
                Check.True(Regex.IsMatch(lines[i], @"^\S.*: (\d+% left(, resets .+)?|Reset due, checking)$"), "model hover line" + all);
            if (!problem) Check.True(lines[i].StartsWith(start) && IsTime(lines[i].Substring(start.Length), culture), "last hover line" + all);
        }

        private static void CheckResetLine(string name, string line, CultureInfo culture, string all)
        {
            string start = name + " reset ";
            Check.True(line.StartsWith(start) && IsTime(line.Substring(start.Length), culture), name + " hover line" + all);
        }

        private static void CheckLimitLine(string name, int left, bool mayBeDue, string line, CultureInfo culture, string all)
        {
            if (mayBeDue && line == name + ": Reset due, checking") return;
            string start = name + ": " + left + "% left, resets ";
            Check.True(line.StartsWith(start) && IsTime(line.Substring(start.Length), culture), name + " hover line" + all);
        }

        public static void TheSameTimeGivesTheSameScreen()
        {
            DateTime now = Utc("2027-02-28 12:00:00", India);
            foreach (Sample s in SampleMenu.Samples)
            {
                ScreenModel first = s.Build(now, India, American);
                string before = Describe(first);
                first.IsNight = !first.IsNight;
                first.HoverText = "changed by the test";
                ScreenModel second = s.Build(now, India, American);
                Check.True(!ReferenceEquals(first, second), s.Name + ": Build must give a new model each time");
                Check.Equal(before, Describe(second), s.Name + ": the same time again");
            }
        }

        // SPEC sections 4 and 11: every situation has been shown on screen. This is what the owner relies on.
        public static void TheOwnerMissesNothing()
        {
            DateTime now = Utc("2027-02-28 12:00:00", India);
            List<ScreenModel> all = SampleMenu.Samples.Select(s => s.Build(now, India, American)).ToList();
            List<ScreenModel> numbers = all.Where(m => m.FiveHour != null).ToList();

            foreach (ScreenState state in Enum.GetValues(typeof(ScreenState)))
                Some(all, m => m.State == state, "state " + state);
            foreach (Stage stage in Enum.GetValues(typeof(Stage)))
                Some(numbers, m => m.State == ScreenState.Live && m.Stage == stage, "live stage " + stage);
            foreach (Tone tone in Enum.GetValues(typeof(Tone)))
            {
                Some(numbers, m => m.FiveHour.Tone == tone, "5-hour number in " + tone);
                Some(numbers, m => m.Weekly.Tone == tone, "weekly number in " + tone);
                Some(numbers, m => m.RingTone == tone, "ring in " + tone);
            }

            // Every outcome of a check, by what only that outcome can show. Failed and TimedOut look the same.
            Some(all, m => m.State == ScreenState.Live && m.Message.StartsWith("On track"), "outcome Ok");
            Some(all, m => m.PlateText == "No internet", "outcome NoLimits");
            Some(all, m => m.PlateText == "Can't update", "outcome Failed or TimedOut");
            Some(all, m => m.PlateText == "Sign in" && m.State == ScreenState.SignIn, "outcome SignInEnded");
            Some(all, m => m.PlateText == "Claude Code not found", "outcome ClaudeMissing");
            Some(all, m => m.PlateText == "Claude Code too old", "outcome ClaudeTooOld");
            Some(all, m => m.PlateText == "Report changed", "outcome ReportChanged");

            // "The bottom line", in its order. "Both limits reached" is not in the brief's table.
            foreach (string start in new[]
            {
                "No internet. These numbers are from ", "Can't update. These numbers are from ",
                "5-hour limit reached. Weekly still has ", "Weekly limit reached. 5-hour still has ",
                "5-hour may run out ", "Weekly may run out ", "5-hour has ", "Sign in again by ", "On track until both resets"
            })
                Some(all, m => m.Message.StartsWith(start), "message \"" + start + "\"");

            // "Situations"
            Some(numbers, m => m.FiveHour.Left == 100 && m.FiveHour.ResetText == "" && m.HoverText.Contains("tarts with your next message"), "no 5-hour window");
            Some(numbers, m => m.FiveHour.Left == 0 && m.FiveHour.ResetBright && m.Stage == Stage.Exhausted, "5-hour limit reached");
            Some(numbers, m => m.Weekly.Left == 0 && m.Weekly.ResetBright && m.Logs == 0, "weekly limit reached");
            Some(numbers, m => m.State == ScreenState.Faded && m.PlateText.StartsWith("From ") && m.Message.StartsWith("These numbers"), "old numbers");
            Some(numbers, m => m.State == ScreenState.Faded && m.PlateText == "Reset due, checking", "reset due");
            Some(all, m => m.Message.StartsWith("Claude Code wasn't found"), "Claude Code missing");
            Some(all, m => m.Message.StartsWith("Claude Code is too old"), "Claude Code too old");
            Some(all, m => m.Message == "Claude Code's report changed. The widget needs an update.", "report changed");
        }

        private static void Some(IEnumerable<ScreenModel> models, Func<ScreenModel, bool> test, string what)
        {
            Check.True(models.Any(test), "no sample shows: " + what);
        }

        private static string Describe(ScreenModel m)
        {
            return string.Join("; ", m.State, m.Stage, m.Logs, Describe(m.FiveHour), Describe(m.Weekly), m.PlateText ?? "no plate text",
                m.IsNight ? "night" : "day", m.Message, m.HoverText, m.RingLeft, m.RingTone);
        }

        private static string Describe(LimitView v)
        {
            return v == null ? "none" : string.Join(" ", v.Left, v.Tone, v.ResetText, v.ResetBright);
        }

        // ---- The menu

        // "x" ticked, "-" not ticked, "#" greyed out, "----" a line.
        private static string Picture(SampleMenu menu)
        {
            var lines = new List<string>();
            foreach (Forms.ToolStripItem item in menu.Menu.Items)
            {
                if (item is Forms.ToolStripSeparator) { lines.Add("----"); continue; }
                Forms.ToolStripMenuItem entry = item as Forms.ToolStripMenuItem;
                lines.Add((!item.Enabled ? "#" : entry != null && entry.Checked ? "x" : "-") + " " + item.Text);
            }
            return string.Join("\n", lines);
        }

        private static string Expected(int sample, string time, bool animation, bool onTop)
        {
            var lines = new List<string> { "# " + NotYours };
            for (int i = 0; i < Table.Length; i++) lines.Add((i == sample ? "x " : "- ") + (i + 1) + "  " + Table[i].Name);
            lines.Add("----");
            foreach (string t in new[] { "By the clock", "Day", "Night" }) lines.Add((t == time ? "x " : "- ") + t);
            lines.Add("----");
            lines.Add((animation ? "x " : "- ") + "Animation");
            lines.Add((onTop ? "x " : "- ") + "Always on top");
            lines.Add("- Reset position");
            lines.Add("- Quit");
            return string.Join("\n", lines);
        }

        private static void Click(SampleMenu menu, string text)
        {
            Forms.ToolStripItem[] found = menu.Menu.Items.Cast<Forms.ToolStripItem>().Where(i => i.Text == text).ToArray();
            Check.Equal(1, found.Length, "menu items called \"" + text + "\"");
            found[0].PerformClick();
            Check.True(!menu.Menu.Visible, "the menu opened on the screen after a click on \"" + text + "\"");
        }

        private static string Item(int index) { return (index + 1) + "  " + Table[index].Name; }

        // Notes every event of a menu, with what the menu says at that moment.
        private static List<string> Listen(SampleMenu menu)
        {
            var heard = new List<string>();
            menu.Changed += delegate { heard.Add("Changed " + menu.Index); };
            menu.AnimationChanged += delegate(bool on) { heard.Add("Animation " + on); };
            menu.AlwaysOnTopChanged += delegate(bool on) { heard.Add("OnTop " + on); };
            menu.ResetPositionRequested += delegate { heard.Add("Reset"); };
            menu.QuitRequested += delegate { heard.Add("Quit"); };
            return heard;
        }

        private static void Heard(List<string> heard, string expected, string what)
        {
            Check.Equal(expected, string.Join(", ", heard), "events after " + what);
            heard.Clear();
        }

        public static void MenuAtTheStart()
        {
            using (SampleMenu menu = new SampleMenu())
            {
                Check.Equal(0, menu.Index, "Index at the start");
                Check.Equal(Expected(0, "By the clock", true, false), Picture(menu), "the menu at the start");
                Check.True(!menu.Menu.Visible, "the menu is open before anybody asked");
            }
        }

        // At 125% the menu grows by a quarter. The laptop screen is 1080 pixels high.
        public static void MenuFitsOnTheLaptopScreen()
        {
            using (SampleMenu menu = new SampleMenu())
            using (System.Drawing.Graphics g = menu.Menu.CreateGraphics())
            {
                double height = menu.Menu.GetPreferredSize(System.Drawing.Size.Empty).Height * 120 / g.DpiY;
                Check.True(height > 300, "the menu's height can't be right: " + height);
                Check.True(height <= 1080, "the menu needs " + height + " pixels at 125%");
            }
        }

        public static void EverySampleItem()
        {
            using (SampleMenu menu = new SampleMenu())
            {
                List<string> heard = Listen(menu);
                DateTime now = Utc("2027-02-28 12:00:00", India);
                for (int i = Table.Length - 1; i >= 0; i--)
                {
                    Click(menu, Item(i));
                    Heard(heard, "Changed " + i, "a click on " + Item(i));
                    Check.Equal(Expected(i, "By the clock", true, false), Picture(menu), "the menu after a click on " + Item(i));
                    Check.Equal(Describe(SampleMenu.Samples[i].Build(now, India, American)), Describe(menu.Model(now, India, American)), "Model of " + Item(i));
                }
                Click(menu, Item(0));
                Heard(heard, "Changed 0", "a click on the sample already shown");
                Check.Equal(Expected(0, "By the clock", true, false), Picture(menu), "the menu after a click on the sample already shown");
                Click(menu, NotYours);
                Heard(heard, "", "a click on the greyed line");
            }
        }

        public static void NextGoesRound()
        {
            using (SampleMenu menu = new SampleMenu())
            {
                List<string> heard = Listen(menu);
                for (int i = 1; i <= Table.Length + 1; i++)
                {
                    int now = i % Table.Length;
                    menu.Next();
                    Check.Equal(now, menu.Index, "Index after Next number " + i);
                    Heard(heard, "Changed " + now, "Next number " + i);
                    Check.Equal(Expected(now, "By the clock", true, false), Picture(menu), "the menu after Next number " + i);
                }
            }
        }

        public static void DayAndNightChangeOnlyIsNight()
        {
            DateTime noon = Utc("2027-02-28 12:00:00", India), late = Utc("2027-02-28 23:00:00", India);
            using (SampleMenu menu = new SampleMenu())
            {
                List<string> heard = Listen(menu);
                bool nightInEvent = false;
                menu.Changed += delegate { nightInEvent = menu.Model(noon, India, American).IsNight; };
                foreach (string choice in new[] { "Night", "Day", "By the clock", "Night", "By the clock" })
                {
                    Click(menu, choice);
                    int start = menu.Index;
                    Heard(heard, "Changed " + start, "a click on " + choice);
                    Check.Equal(choice == "Night", nightInEvent, "night at noon inside Changed, after " + choice);
                    Check.Equal(Expected(start, choice, true, false), Picture(menu), "the menu after " + choice);
                    for (int i = 0; i < Table.Length; i++)
                    {
                        foreach (DateTime now in new[] { noon, late })
                        {
                            ScreenModel expected = SampleMenu.Samples[menu.Index].Build(now, India, American);
                            Check.Equal(now == late, expected.IsNight, "the sample's own night");
                            if (choice != "By the clock") expected.IsNight = choice == "Night";
                            Check.Equal(Describe(expected), Describe(menu.Model(now, India, American)), choice + " with " + Item(menu.Index));
                        }
                        menu.Next();
                    }
                    Check.Equal(Expected(start, choice, true, false), Picture(menu), "the menu after " + choice + " and all samples");
                    heard.Clear();
                }
            }
        }

        public static void TheOtherItems()
        {
            using (SampleMenu menu = new SampleMenu())
            {
                List<string> heard = Listen(menu);
                string tick = null;
                menu.AnimationChanged += delegate { tick = Picture(menu); };
                menu.AlwaysOnTopChanged += delegate { tick = Picture(menu); };
                Click(menu, Item(3));
                heard.Clear();

                Click(menu, "Animation");
                Heard(heard, "Animation False", "Animation");
                Check.Equal(Expected(3, "By the clock", false, false), tick, "the menu inside AnimationChanged");
                Click(menu, "Always on top");
                Heard(heard, "OnTop True", "Always on top");
                Check.Equal(Expected(3, "By the clock", false, true), tick, "the menu inside AlwaysOnTopChanged");
                Click(menu, "Animation");
                Heard(heard, "Animation True", "Animation again");
                Click(menu, "Always on top");
                Heard(heard, "OnTop False", "Always on top again");
                Click(menu, "Reset position");
                Heard(heard, "Reset", "Reset position");
                Click(menu, "Quit");
                Heard(heard, "Quit", "Quit");
                Check.Equal(Expected(3, "By the clock", true, false), Picture(menu), "the menu afterwards");
            }
        }

        public static void MenuWithoutListeners()
        {
            SampleMenu menu = new SampleMenu();
            foreach (string text in new[] { Item(2), "Night", "Animation", "Always on top", "Reset position", "Quit" }) Click(menu, text);
            menu.Next();
            Check.Equal(3, menu.Index, "Index");
            Forms.ContextMenuStrip strip = menu.Menu;
            menu.Dispose();
            Check.True(strip.IsDisposed, "the menu strip is left after Dispose");
            menu.Dispose();
        }

        // The strip may be made only when it is first needed, so it must catch up with what happened before.
        public static void MenuFirstLookedAtLater()
        {
            for (int steps = 1; steps <= Table.Length + 1; steps += 6)
                using (SampleMenu menu = new SampleMenu())
                {
                    List<string> heard = Listen(menu);
                    for (int i = 0; i < steps; i++) menu.Next();
                    int now = steps % Table.Length;
                    heard.Clear();
                    Check.Equal(Expected(now, "By the clock", true, false), Picture(menu), "the menu first made after Next " + steps + " times");
                    Heard(heard, "", "making the menu");
                    menu.Next();
                    Click(menu, "Night");
                    Check.Equal(Expected((now + 1) % Table.Length, "Night", true, false), Picture(menu), "that menu after Next and Night");
                }
            SampleMenu never = new SampleMenu();      // disposed without ever being looked at
            never.Next();
            never.Dispose();
            never.Dispose();
        }

        // ---- The app

        public static void AppStartsWithTheFirstSample()
        {
            using (Rig r = new Rig())
            {
                WidgetWindowIsAtItsStart(r);
                Check.True(IsWindowVisible(r.Handle), "the window is not visible");
                Check.True(!r.App.Window.AlwaysOnTop, "always on top at the start");
                Check.True(!r.App.Menu.Menu.Visible, "the menu is open at the start");
                Check.True(GetForegroundWindow() != r.Handle, "the widget took the focus");
                r.Shows(0, "at the start");
                Check.True(r.App.Animation, "Animation at the start");
                Check.True(r.Moves(), "nothing moves at the start");
                Check.Equal(0, r.Ended, "Ended at the start");
            }
        }

        private static void WidgetWindowIsAtItsStart(Rig r)
        {
            r.App.Window.MoveToStart();
            Point start = r.App.Window.Position;
            r.App.Window.Position = Away;
            Check.Equal(start, r.FirstPlace, "place at the start");
        }

        public static void AppShowsEverySample()
        {
            using (Rig r = new Rig())
            {
                for (int i = Table.Length - 1; i >= 0; i--)
                {
                    Click(r.App.Menu, Item(i));
                    r.Shows(i, "after a click on " + Item(i));
                }
                Check.True(r.App.Animation, "Animation after all samples");
                Check.True(r.Moves(), "nothing moves after all samples");
            }
        }

        public static void AppClicks()
        {
            using (Rig r = new Rig())
            {
                Rect button = r.App.View.SignInArea;
                Point onButton = new Point(button.X + button.Width / 2, button.Y + button.Height / 2);
                for (int i = 1; i < SignInEnded; i++)
                {
                    r.ClickAt(onButton);          // no button there in these samples
                    r.Shows(i, "after click " + i);
                }
                r.ClickAt(new Point(80, 30));
                r.Shows(SignInEnded, "after a click with the sign-in button next");
                r.ClickAt(onButton);
                r.Shows(0, "after Sign in");

                Click(r.App.Menu, Item(SignInEnded));
                r.ClickAt(new Point(80, 30));
                r.Shows(SignInEnded + 1, "after a click beside the sign-in button");
                Click(r.App.Menu, Item(Table.Length - 1));
                r.ClickAt(new Point(80, 30));
                r.Shows(0, "after a click on the last sample");
                Check.Equal(Away, r.App.Window.Position, "place after the clicks");
                Check.Equal(0, r.Ended, "Ended after the clicks");
            }
        }

        // The menu is asked to open and refuses, so nothing appears on the screen.
        public static void AppRightClickAsksForTheMenuOnce()
        {
            using (Rig r = new Rig())
            {
                int asked = 0;
                r.App.Menu.Menu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e) { e.Cancel = true; asked++; };
                r.ClickAt(new Point(80, 30));
                Check.Equal(0, asked, "times the menu was asked to open after a left click");
                r.RightClickAt(new Point(80, 30));
                Pump(100);
                Check.Equal(1, asked, "times the menu was asked to open after a right click");
                Check.True(!r.App.Menu.Menu.Visible, "the menu opened although it was cancelled");
                r.Shows(1, "after a left and a right click");
            }
        }

        public static void AppAnimation()
        {
            using (Rig r = new Rig())
            {
                Check.True(r.Moves(), "nothing moves at the start");
                Click(r.App.Menu, "Animation");
                Check.True(!r.App.Animation, "Animation after it was turned off");
                r.IsStill("animation off");
                Click(r.App.Menu, Item(2));
                r.IsStill("animation off and another sample");
                r.App.Menu.Next();
                r.ClickAt(new Point(80, 30));
                Click(r.App.Menu, "Night");
                Click(r.App.Menu, Item(0));
                Click(r.App.Menu, "Always on top");
                r.IsStill("animation off and many changes");
                Check.True(!r.App.Animation, "a change turned Animation on");
                Check.True(!r.Moves(), "a change turned the motion on");

                Click(r.App.Menu, "Animation");
                Check.True(r.App.Animation, "Animation after it was turned on again");
                Check.True(r.Moves(), "nothing moves after Animation was turned on again");
                r.Shows(0, "after Animation off and on");
            }
        }

        public static void AppAlwaysOnTopAndResetPosition()
        {
            using (Rig r = new Rig())
            {
                Click(r.App.Menu, "Always on top");
                Check.True(r.App.Window.AlwaysOnTop, "AlwaysOnTop after the first click");
                Check.Equal(Away, r.App.Window.Position, "place after Always on top");
                Click(r.App.Menu, "Always on top");
                Check.True(!r.App.Window.AlwaysOnTop, "AlwaysOnTop after the second click");

                Click(r.App.Menu, "Reset position");
                Point reset = r.App.Window.Position;
                r.App.Window.Position = Away;
                Check.Equal(r.FirstPlace, reset, "place after Reset position");
                r.Shows(0, "after Always on top and Reset position");
                Check.True(r.App.Animation, "Animation after Always on top and Reset position");
            }
        }

        // The picture itself, not only its state: the app must pass on the menu's day or night.
        public static void AppDrawsDayAndNight()
        {
            using (Rig r = new Rig())
            {
                Click(r.App.Menu, "Animation");
                foreach (string choice in new[] { "Night", "Day", "Night" })
                {
                    Click(r.App.Menu, choice);
                    ScreenModel model = r.Model();
                    Check.True(SamePixels(Draw(r.App.View), Fresh(model)), "the picture after " + choice + " is not what the menu's model gives");
                    model.IsNight = !model.IsNight;
                    Check.True(!SamePixels(Draw(r.App.View), Fresh(model)), "the test can't see the difference between day and night");
                }
                Click(r.App.Menu, "By the clock");
                Check.True(SamePixels(Draw(r.App.View), Fresh(r.Model())), "the picture after By the clock");
            }
        }

        private static byte[] Fresh(ScreenModel model)
        {
            CampfireView view = new CampfireView();
            view.Show(model);
            view.Measure(new Size(160, 120));
            view.Arrange(new Rect(0, 0, 160, 120));
            return Draw(view);
        }

        private static byte[] Draw(CampfireView view)
        {
            RenderTargetBitmap bitmap = new RenderTargetBitmap(160, 120, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(view);
            byte[] pixels = new byte[160 * 120 * 4];
            bitmap.CopyPixels(pixels, 160 * 4, 0);
            return pixels;
        }

        // Drawing in another place may round a colour differently.
        private static bool SamePixels(byte[] a, byte[] b)
        {
            for (int i = 0; i < a.Length; i++)
                if (Math.Abs(a[i] - b[i]) > 3) return false;
            return true;
        }

        // Nobody waits a minute here: the app's own slow timer is found and made to fire now.
        public static void AppBuildsTheSampleAgainEveryMinute()
        {
            if (DateTime.Now.Second >= 55) WaitFor(() => DateTime.Now.Second < 55, 6000);   // it may wait for the full minute
            List<DispatcherTimer> before = Timers();
            using (Rig r = new Rig())
            {
                Click(r.App.Menu, Item(1));
                Click(r.App.Menu, "Animation");
                List<DispatcherTimer> slow = Timers().Except(before)
                    .Where(t => t.Interval > TimeSpan.FromSeconds(2) && t.Interval <= TimeSpan.FromMinutes(1)).ToList();
                Check.True(slow.Count > 0, "no DispatcherTimer that fires within a minute");

                ScreenModel wrong = SampleMenu.Samples[SignInEnded].Build(DateTime.UtcNow, TimeZoneInfo.Local, CultureInfo.CurrentCulture);
                r.App.View.Show(wrong);
                r.App.Window.Show(wrong);
                foreach (DispatcherTimer t in slow) t.Interval = TimeSpan.FromMilliseconds(20);
                Check.True(WaitFor(() => r.App.View.ShownState == ScreenState.Live, 2000), "the sample was not built again");
                r.Shows(1, "after a minute");
                Check.True(!r.App.Animation, "a minute turned Animation on");
                r.IsStill("animation off and a minute");
            }
        }

        // Every timer that runs on this thread, from the dispatcher's own list.
        private static List<DispatcherTimer> Timers()
        {
            FieldInfo list = typeof(Dispatcher).GetField("_timers", BindingFlags.Instance | BindingFlags.NonPublic);
            Check.True(list != null, "this .NET has no Dispatcher._timers, so the test can't find the timers");
            return ((IEnumerable)list.GetValue(Dispatcher.CurrentDispatcher)).Cast<DispatcherTimer>().ToList();
        }

        public static void AppQuits()
        {
            using (Rig r = new Rig())
            {
                Click(r.App.Menu, "Quit");
                Check.Equal(1, r.Ended, "Ended after Quit");
                if (!r.App.Menu.Menu.IsDisposed) Click(r.App.Menu, "Quit");
                Check.Equal(1, r.Ended, "Ended after a second Quit");
                r.App.Dispose();
                Pump(50);
                Check.Equal(1, r.Ended, "Ended after Quit and Dispose");
            }
        }

        public static void AppDisposeLeavesNothing()
        {
            List<DispatcherTimer> before = Timers();
            using (Rig r = new Rig())
            {
                IntPtr window = r.Handle;
                Forms.ContextMenuStrip strip = r.App.Menu.Menu;
                Check.True(r.Moves(), "nothing moves before Dispose");
                r.App.Dispose();
                Check.True(!IsWindow(window), "the window is left after Dispose");
                Check.True(strip.IsDisposed, "the menu is left after Dispose");
                r.IsStill("Dispose");
                Check.Equal(0, Timers().Except(before).Count(), "timers left after Dispose");
                r.App.Dispose();
                Pump(50);
                Check.Equal(0, r.Ended, "Ended after Dispose, which nobody asked for");
            }
        }

        public static void AppEndsWhenItsWindowIsClosed()
        {
            using (Rig r = new Rig())
            {
                IntPtr window = r.Handle;
                PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero);       // WM_CLOSE
                Check.True(WaitFor(() => r.Ended > 0, 2500), "no Ended after WM_CLOSE");
                Check.True(!IsWindow(window), "the window is left after WM_CLOSE");
                r.App.Dispose();
                r.App.Dispose();
                Pump(50);
                Check.Equal(1, r.Ended, "Ended after WM_CLOSE and Dispose twice");
            }
        }

        // ---- The program itself, on a thread of its own

        public static void MainSignature()
        {
            MethodInfo main = MainMethod();
            Check.Equal(typeof(int), main.ReturnType, "what Main returns");
            Check.True(main.GetCustomAttributes(typeof(STAThreadAttribute), false).Length == 1, "Main has no [STAThread]");
        }

        public static void ASecondCopyEndsAtOnce()
        {
            using (Mutex mutex = new Mutex(false, MutexName))
            {
                // This thread's copy, or one that already runs: either way the name is taken.
                bool mine = Take(mutex);
                try
                {
                    foreach (string argument in new[] { "--sample", "--SAMPLE", "--Sample" })
                        using (Copy copy = new Copy(argument))
                        {
                            Check.True(copy.Wait(5000), "a second copy with " + argument + " did not end");
                            Check.Equal(0, copy.Result, "exit code of a second copy with " + argument);
                            Check.True(!copy.WindowSeen, "a second copy with " + argument + " showed a window");
                        }
                }
                finally { if (mine) mutex.ReleaseMutex(); }
            }
        }

        // From start to end, with the name left behind by a copy that crashed.
        public static void MainAfterACrash()
        {
            using (Mutex mutex = new Mutex(false, MutexName))
            {
                if (!Take(mutex))
                {
                    Console.WriteLine("SKIPPED MainAfterACrash: another copy is running");
                    return;
                }
                mutex.ReleaseMutex();
                Thread crash = new Thread(delegate() { mutex.WaitOne(0); });
                crash.Start();
                crash.Join();

                RenderMode old = RenderOptions.ProcessRenderMode;
                RenderOptions.ProcessRenderMode = RenderMode.Default;
                try
                {
                    using (Copy copy = new Copy("--sample"))
                    {
                        IntPtr window = IntPtr.Zero;
                        WaitFor(() => copy.Ended || (window = copy.Window()) != IntPtr.Zero, 5000);
                        Check.True(window != IntPtr.Zero, "no window after an abandoned mutex");
                        SetWindowPos(window, IntPtr.Zero, -30000, -30000, 0, 0, 0x0015);       // no size, order or focus
                        Check.Equal(RenderMode.SoftwareOnly, RenderOptions.ProcessRenderMode, "ProcessRenderMode");
                        Check.True(!Take(mutex), "the name is free while the widget runs");
                        PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero);
                        Check.True(copy.Wait(5000), "Main did not end after its window was closed");
                        Check.Equal(0, copy.Result, "exit code after the window was closed");
                    }
                }
                finally { RenderOptions.ProcessRenderMode = old; }

                bool free = false;
                try { free = mutex.WaitOne(0); }
                catch (AbandonedMutexException) { mutex.ReleaseMutex(); throw new Exception("Main ended without releasing the mutex"); }
                Check.True(free, "the name is still taken after Main ended");
                mutex.ReleaseMutex();
            }
        }

        private static bool Take(Mutex mutex)
        {
            try { return mutex.WaitOne(0); }
            catch (AbandonedMutexException) { return true; }
        }

        private static MethodInfo MainMethod()
        {
            MethodInfo main = typeof(Program).GetMethod("Main", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                null, new[] { typeof(string[]) }, null);
            Check.True(main != null, "Campfire.Program has no static Main(string[])");
            return main;
        }

        private sealed class Copy : IDisposable
        {
            private readonly Thread thread;
            private volatile uint id;
            private volatile int result = -1;
            private volatile bool seen;
            private Exception error;

            public Copy(string argument)
            {
                MethodInfo main = MainMethod();
                thread = new Thread(delegate()
                {
                    id = GetCurrentThreadId();
                    IntPtr old = SetThreadDpiAwarenessContext(new IntPtr(-4));
                    try { result = (int)main.Invoke(null, new object[] { new[] { argument } }); }
                    catch (TargetInvocationException e) { error = e.InnerException; }
                    finally { if (old != IntPtr.Zero) SetThreadDpiAwarenessContext(old); }
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.IsBackground = true;
                thread.Start();
            }

            public int Result { get { return result; } }
            public bool WindowSeen { get { return seen; } }
            public bool Ended { get { return !thread.IsAlive; } }

            public bool Wait(int ms)
            {
                Stopwatch clock = Stopwatch.StartNew();
                while (!thread.Join(5))
                {
                    if (Window() != IntPtr.Zero) seen = true;
                    if (clock.ElapsedMilliseconds > ms) return false;
                }
                if (error != null) throw new Exception("Main failed: " + error.Message);
                return true;
            }

            // The widget or a message box, if one is visible.
            public IntPtr Window()
            {
                IntPtr found = IntPtr.Zero;
                if (id != 0 && thread.IsAlive)
                    EnumThreadWindows(id, delegate(IntPtr h, IntPtr p)
                    {
                        StringBuilder title = new StringBuilder(64);
                        GetWindowText(h, title, title.Capacity);
                        if (IsWindowVisible(h) && title.ToString() == "Claude Campfire") found = h;
                        return true;
                    }, IntPtr.Zero);
                return found;
            }

            // Only when a check failed: nothing may stay on the screen.
            public void Dispose()
            {
                if (thread.Join(0)) return;
                IntPtr window = Window();
                if (window != IntPtr.Zero) PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero);
                if (thread.Join(2000)) return;
                Dispatcher dispatcher = Dispatcher.FromThread(thread);
                if (dispatcher != null) dispatcher.InvokeShutdown();
                thread.Join(2000);
            }
        }

        // ---- One app, far off the screen

        private sealed class Rig : IDisposable
        {
            public readonly SampleApp App;
            public readonly Point FirstPlace;
            public int Ended;
            private readonly IntPtr oldContext;

            public Rig()
            {
                oldContext = SetThreadDpiAwarenessContext(new IntPtr(-4));   // per-monitor aware, version 2
                try
                {
                    App = new SampleApp();
                    FirstPlace = App.Window.Position;
                    App.Window.Position = Away;
                    App.Ended += delegate { Ended++; };
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            public IntPtr Handle { get { return App.Window.Handle; } }

            public void Dispose()
            {
                try { if (App != null) App.Dispose(); }
                finally { if (oldContext != IntPtr.Zero) SetThreadDpiAwarenessContext(oldContext); }
            }

            public ScreenModel Model() { return App.Menu.Model(DateTime.UtcNow, TimeZoneInfo.Local, CultureInfo.CurrentCulture); }

            // The menu, the picture and the window agree. The window has no public property for this, so its fields are read.
            public void Shows(int index, string when)
            {
                Check.Equal(index, App.Menu.Index, "Index " + when);
                ScreenModel model = Model();
                Check.Equal(Table[index].State, App.View.ShownState, "the picture's state " + when);
                Check.Equal(Table[index].Stage, App.View.ShownStage, "the picture's stage " + when);
                Check.Equal(Table[index].State, (ScreenState)Field("state"), "the window's state " + when);
                string hover = (string)Field("hoverText");
                // The minute can change between the app's model and this one, so compare without the times.
                Check.Equal(WithoutTimes(model.HoverText), WithoutTimes(hover), "the window's hover text " + when);
            }

            private static string WithoutTimes(string text)
            {
                return Regex.Replace(text, @"(resets?|check|from|about|by|out) [^\n]*", "$1 ...");
            }

            private object Field(string name)
            {
                FieldInfo field = typeof(WidgetWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                Check.True(field != null, "WidgetWindow has no field " + name + " any more: change this test");
                return field.GetValue(App.Window);
            }

            public void ClickAt(Point units) { Mouse(units, 0x0201, 1, 0x0202); }

            public void RightClickAt(Point units) { Mouse(units, 0x0204, 2, 0x0205); }

            private void Mouse(Point units, int down, int button, int up)
            {
                double s = App.Window.Scale;
                IntPtr at = Pack((int)Math.Round((4 + units.X) * s), (int)Math.Round((4 + units.Y) * s));
                SendMessage(Handle, down, new IntPtr(button), at);
                SendMessage(Handle, up, IntPtr.Zero, at);
            }

            private string Pose() { return Pose(App.View); }

            private static string Pose(CampfireView view)
            {
                return string.Join("|", view.Parts.Select(p => p.Matrix.ToString(CultureInfo.InvariantCulture)
                    + "/" + p.Opacity.ToString(CultureInfo.InvariantCulture)));
            }

            // Long enough for the slowest look of the motion, which is once a second.
            public bool Moves()
            {
                string before = Pose();
                return WaitFor(() => Pose() != before, 1300);
            }

            public void IsStill(string when)
            {
                CampfireView fresh = new CampfireView();
                Check.Equal(Pose(fresh), Pose(), "the parts are not in their still places: " + when);
            }
        }

        // ---- Helpers

        private static void Pump(int ms) { WaitFor(() => false, ms); }

        private static bool WaitFor(Func<bool> condition, int ms)
        {
            if (condition()) return true;
            bool met = false;
            Stopwatch clock = Stopwatch.StartNew();
            DispatcherFrame frame = new DispatcherFrame();
            DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Normal);
            timer.Interval = TimeSpan.FromMilliseconds(15);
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

        private static IntPtr Pack(int low, int high) { return new IntPtr(unchecked((high << 16) | (low & 0xFFFF))); }

        private delegate bool WindowCallback(IntPtr h, IntPtr p);

        [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr h, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool PostMessage(IntPtr h, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder text, int size);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint thread, WindowCallback call, IntPtr p);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    }
}
