// Sample mode's made-up situations and the right-click menu that steps through them.
// Every screen comes from ScreenRules.Build, so what is seen is what the real rules make of these numbers.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Point = System.Windows.Point;

namespace Campfire
{
    public sealed class Sample
    {
        private const string Warning = "Sample numbers, not yours";

        private static readonly TimeSpan FiveHourWindow = TimeSpan.FromHours(5);
        private static readonly TimeSpan WeekWindow = TimeSpan.FromDays(7);

        private readonly string name;
        private readonly CheckOutcome? outcome;        // null: the first check hasn't ended
        private readonly bool hasReading;

        // The made-up reading. Every time counts from now.
        private double fiveUsed, weekUsed;
        private TimeSpan? fiveResetIn;                 // null: no 5-hour window is running
        private TimeSpan weekResetIn;
        private TimeSpan age;
        private TimeSpan? signInEndsIn;

        // A screen without numbers.
        private Sample(string name, CheckOutcome? outcome)
        {
            this.name = name;
            this.outcome = outcome;
        }

        // A screen with numbers, taken a minute ago unless said otherwise.
        private Sample(string name, CheckOutcome outcome, double fiveUsed, TimeSpan? fiveResetIn,
            double weekUsed, TimeSpan weekResetIn)
            : this(name, outcome)
        {
            hasReading = true;
            this.fiveUsed = fiveUsed;
            this.fiveResetIn = fiveResetIn;
            this.weekUsed = weekUsed;
            this.weekResetIn = weekResetIn;
            age = TimeSpan.FromMinutes(1);
        }

        public string Name { get { return name; } }

        public ScreenModel Build(DateTime nowUtc, TimeZoneInfo zone, CultureInfo culture)
        {
            CheckResult last = null;
            Reading lastGood = null;
            ForecastMemory five = null, week = null;

            if (outcome != null) last = new CheckResult { Outcome = outcome.Value };
            if (hasReading)
            {
                lastGood = MadeUpReading(nowUtc);
                if (outcome == CheckOutcome.Ok) last.Reading = lastGood;
                five = Forecast.Update(null, lastGood.FiveHour, lastGood.TakenAtUtc, FiveHourWindow);
                week = Forecast.Update(null, lastGood.Weekly, lastGood.TakenAtUtc, WeekWindow);
            }

            ScreenModel model = ScreenRules.Build(last, lastGood, five, week, nowUtc, zone, culture);
            model.HoverText = Warning + "\n" + model.HoverText;
            return model;
        }

        private Reading MadeUpReading(DateTime nowUtc)
        {
            var reading = new Reading();
            reading.TakenAtUtc = nowUtc - age;
            if (fiveResetIn != null)
                reading.FiveHour = new Limit
                {
                    Name = "5-hour",
                    UsedPercent = fiveUsed,
                    ResetsAtUtc = nowUtc + fiveResetIn.Value
                };
            reading.Weekly = new Limit { Name = "Weekly", UsedPercent = weekUsed, ResetsAtUtc = nowUtc + weekResetIn };
            if (signInEndsIn != null) reading.SignInEndsUtc = nowUtc + signInEndsIn.Value;
            return reading;
        }

        // The samples, in the menu's order. The reset times are chosen so that the average pace
        // runs out early only in the two samples that are about that.
        internal static Sample[] All()
        {
            const CheckOutcome ok = CheckOutcome.Ok;
            return new[]
            {
                new Sample("Low use", ok, 16, Hours(3), 10, Days(5)),
                new Sample("Medium use", ok, 55, Hours(2), 33, Days(4)),
                new Sample("High use", ok, 85, Minutes(40), 60, Days(2)),
                new Sample("5-hour limit used up", ok, 100, Minutes(130), 75, Days(2)),
                new Sample("Week used up", ok, 30, Hours(3), 100, Days(2)),
                new Sample("Nearly nothing left", ok, 92, Minutes(20), 94, Hours(9)),
                new Sample("Everything left", ok, 0, Hours(5), 0, Days(7)),
                new Sample("No 5-hour window running", ok, 0, null, 45, Days(3)),
                new Sample("5-hour may run out early", ok, 60, Hours(3), 20, Days(4)),
                new Sample("Week may run out early", ok, 25, Hours(3), 50, Days(5)),
                new Sample("Sign-in ends soon", ok, 16, Hours(3), 10, Days(5)) { signInEndsIn = Days(2) },
                new Sample("Old numbers", ok, 55, Hours(2), 33, Days(4)) { age = Minutes(45) },
                new Sample("No internet, recent numbers", CheckOutcome.NoLimits, 55, Hours(2), 33, Days(4))
                    { age = Minutes(5) },
                new Sample("No internet, old numbers", CheckOutcome.NoLimits, 55, Hours(2), 33, Days(4))
                    { age = Minutes(45) },
                new Sample("Can't update, old numbers", CheckOutcome.Failed, 55, Hours(2), 33, Days(4))
                    { age = Minutes(45) },
                new Sample("Reset due", ok, 55, Minutes(-2), 33, Days(4)) { age = Minutes(10) },
                new Sample("First check", null),
                new Sample("No internet, no numbers yet", CheckOutcome.NoLimits),
                new Sample("Can't update, no numbers yet", CheckOutcome.TimedOut),
                new Sample("Sign-in ended", CheckOutcome.SignInEnded),
                new Sample("Claude Code not found", CheckOutcome.ClaudeMissing),
                new Sample("Claude Code too old", CheckOutcome.ClaudeTooOld),
                new Sample("Report changed", CheckOutcome.ReportChanged)
            };
        }

        private static TimeSpan Minutes(int count) { return TimeSpan.FromMinutes(count); }
        private static TimeSpan Hours(int count) { return TimeSpan.FromHours(count); }
        private static TimeSpan Days(int count) { return TimeSpan.FromDays(count); }
    }

    public sealed class SampleMenu : IDisposable
    {
        private static readonly IList<Sample> samples = new ReadOnlyCollection<Sample>(Sample.All());

        // Built when first needed: it costs memory the widget can do without until someone asks for it.
        private ContextMenuStrip menu;
        private ToolStripMenuItem[] sampleItems;
        private ToolStripMenuItem byClock, day, night, animationItem, onTopItem;
        private DispatcherTimer tidy;                  // collects the garbage a while after the menu closed
        private bool animation = true, onTop;
        private int index;
        private bool? isNight;                         // null: by the clock

        public event Action Changed;
        public event Action<bool> AnimationChanged;
        public event Action<bool> AlwaysOnTopChanged;
        public event Action ResetPositionRequested;
        public event Action QuitRequested;

        private void CreateMenu()
        {
            menu = new ContextMenuStrip();
            sampleItems = new ToolStripMenuItem[samples.Count];
            Add("Sample numbers, not yours", null).Enabled = false;
            for (int i = 0; i < samples.Count; i++)
            {
                int chosen = i;                        // each click needs its own copy
                sampleItems[i] = Add((i + 1) + "  " + samples[i].Name, delegate { Choose(chosen); });
            }
            menu.Items.Add(new ToolStripSeparator());
            byClock = Add("By the clock", delegate { ChooseNight(null); });
            day = Add("Day", delegate { ChooseNight(false); });
            night = Add("Night", delegate { ChooseNight(true); });
            menu.Items.Add(new ToolStripSeparator());
            animationItem = Add("Animation", delegate
            {
                animation = !animation;
                Tick();
                Raise(AnimationChanged, animation);
            });
            onTopItem = Add("Always on top", delegate
            {
                onTop = !onTop;
                Tick();
                Raise(AlwaysOnTopChanged, onTop);
            });
            Add("Reset position", delegate { Raise(ResetPositionRequested); });
            Add("Quit", delegate { Raise(QuitRequested); });
            Tick();

            tidy = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            tidy.Tick += delegate
            {
                tidy.Stop();
                GC.Collect();
            };
            menu.Closed += delegate
            {
                tidy.Stop();
                tidy.Start();
            };
        }

        public static IList<Sample> Samples { get { return samples; } }

        public int Index { get { return index; } }

        internal ContextMenuStrip Menu
        {
            get
            {
                if (menu == null) CreateMenu();
                return menu;
            }
        }

        public ScreenModel Model(DateTime nowUtc, TimeZoneInfo zone, CultureInfo culture)
        {
            ScreenModel model = samples[index].Build(nowUtc, zone, culture);
            if (isNight != null) model.IsNight = isNight.Value;
            return model;
        }

        public void Next()
        {
            Choose((index + 1) % samples.Count);
        }

        // Shows that sample. Raises Changed even if it is the one already shown.
        internal void Choose(int sample)
        {
            index = sample;
            Tick();
            Raise(Changed);
        }

        // The widget never takes focus, so Windows would not close the menu on a click elsewhere.
        // Bringing the menu to the front makes it close then, and on Esc. Windows allows
        // SetForegroundWindow here because our own window got the click.
        public void Open(Point place)
        {
            var pointer = new Drawing.Point((int)place.X, (int)place.Y);
            Drawing.Rectangle area = Screen.FromPoint(pointer).WorkingArea;
            Menu.Show(Corner(pointer, Menu.PreferredSize, area));
            SetForegroundWindow(menu.Handle);
        }

        // Where the menu's corner goes: right of and below the pointer, or the other way when there is
        // no room, and always starting inside the screen.
        internal static Drawing.Point Corner(Drawing.Point pointer, Drawing.Size size, Drawing.Rectangle area)
        {
            int x = pointer.X + size.Width <= area.Right ? pointer.X : pointer.X - size.Width;
            int y = pointer.Y + size.Height <= area.Bottom ? pointer.Y : pointer.Y - size.Height;
            return new Drawing.Point(
                Math.Max(area.Left, Math.Min(x, area.Right - size.Width)),
                Math.Max(area.Top, Math.Min(y, area.Bottom - size.Height)));
        }

        public void Dispose()
        {
            if (menu == null) return;
            tidy.Stop();
            menu.Dispose();
        }

        private void ChooseNight(bool? choice)
        {
            if (choice == isNight) return;
            isNight = choice;
            Tick();
            Raise(Changed);
        }

        private void Tick()
        {
            if (menu == null) return;                  // CreateMenu ticks it
            animationItem.Checked = animation;
            onTopItem.Checked = onTop;
            for (int i = 0; i < sampleItems.Length; i++) sampleItems[i].Checked = i == index;
            byClock.Checked = isNight == null;
            day.Checked = isNight == false;
            night.Checked = isNight == true;
        }

        private ToolStripMenuItem Add(string text, EventHandler click)
        {
            var item = new ToolStripMenuItem(text);
            if (click != null) item.Click += click;
            menu.Items.Add(item);
            return item;
        }

        private static void Raise(Action what)
        {
            if (what != null) what();
        }

        private static void Raise(Action<bool> what, bool value)
        {
            if (what != null) what(value);
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr window);
    }
}
