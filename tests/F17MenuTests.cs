using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace Campfire.Tests
{
    /// <summary>
    /// F17: the full menu, and the app that joins step 5 together. The check, clock, screens, save folder and
    /// Startup folder are all made up. The menu is cancelled while it opens, so it is never shown, and window
    /// events are raised by hand. The ring is only made on the invisible desktop of test.ps1.
    /// Not covered: real screen changes, the right-click itself, memory and processor use.
    /// </summary>
    public static class F17MenuTests
    {
        private static readonly string[] Names =
            { "Check now", "Scene", "Animation", "Always on top", "Start with Windows", "Reset position", "Sign in", "Quit" };

        // Two made-up sets of screens, far from the real ones.
        private static readonly IList<ScreenArea> Desk = Screens(-30000, -30000, 2000, 1200);
        private static readonly IList<ScreenArea> Lap = Screens(-20000, -20000, 1600, 900);
        private static readonly IList<ScreenArea> None = new List<ScreenArea>();
        private static readonly Size Widget = new Size(160, 120);

        // ---- The menu by itself

        public static void MenuItemsTicksAndEvents()
        {
            var state = new MenuState();
            int asked = 0;
            using (var menu = new WidgetMenu(delegate { asked++; return state; }))
            {
                var raised = new List<string>();
                menu.CheckRequested += delegate { raised.Add("check"); };
                menu.ResetPositionRequested += delegate { raised.Add("reset"); };
                menu.SignInRequested += delegate { raised.Add("signin"); };
                menu.QuitRequested += delegate { raised.Add("quit"); };
                menu.AnimationChanged += delegate(bool on) { raised.Add("animation " + on); };
                menu.AlwaysOnTopChanged += delegate(bool on) { raised.Add("top " + on); };
                menu.StartWithWindowsChanged += delegate(bool on) { raised.Add("startup " + on); };

                Forms.ContextMenuStrip strip = menu.Menu;
                Check.True(strip.Items.Cast<Forms.ToolStripItem>().All(i => i is Forms.ToolStripMenuItem || i is Forms.ToolStripSeparator),
                    "something in the menu is neither an item nor a separator");
                Check.Equal(string.Join(",", Names), string.Join(",", Items(strip).Select(Name)), "the items");
                int openings = Cancel(strip)[0];

                // Each choice on its own, so that no tick can stand in for another.
                for (int on = -1; on < 3; on++)
                {
                    state = new MenuState { Animation = on == 0, AlwaysOnTop = on == 1, StartWithWindows = on == 2 };
                    int before = asked;
                    menu.Open(new Point(-30000, -30000));
                    Check.True(asked > before, "the state was not asked when the menu opened");
                    Check.True(!strip.Visible, "the cancelled menu is showing");
                    Check.Equal(on < 0 ? "" : Names[on + 2], Ticked(strip), "ticks");
                }

                foreach (bool shown in new[] { false, true })
                {
                    state = new MenuState { Animation = shown, AlwaysOnTop = shown, StartWithWindows = shown };
                    raised.Clear();
                    foreach (string name in Names)
                    {
                        menu.Open(new Point(-30000, -30000));
                        Click(strip, name);
                    }
                    Check.Equal(string.Join(",", "check", "animation " + !shown, "top " + !shown, "startup " + !shown,
                        "reset", "signin", "quit"), string.Join(",", raised), "events with the ticks " + shown);
                }
            }
        }

        // ---- The app

        public static void StartWithoutRingOrShortcut()
        {
            using (var r = new Rig())
            {
                LiveApp app = r.Plain();
                Check.True(app.Ring == null, "the short constructor made a ring");
                Check.True(app.Window != null && app.View != null && app.Motion != null && app.Menu != null
                    && app.Numbers != null && app.Laptop != null && app.Pauses != null, "a part is missing");
                r.Open();
                Check.Equal("Animation", Ticked(r.Strip), "ticks on a first start");
                Check.True(!app.Window.AlwaysOnTop, "on top on a first start");
                r.Choose("Start with Windows");
                r.Open();
                Check.Equal("Animation", Ticked(r.Strip), "the short constructor must have no Startup shortcut");
                r.SameMotion("on a first start");
            }
        }

        public static void StartPlacesAndUsesTheSettings()
        {
            using (var r = new Rig())
            {
                r.Full(Desk, false);
                Check.True(r.App.Ring == null, "a ring although none was asked for");
                Check.Equal(Start(Desk), r.App.Window.Position, "first place, without a saved one");
                Check.Equal(0, r.Saved().Places.Count, "places saved by starting");
            }
            using (var r = new Rig())
            {
                var place = new Point(-29500, -29600);
                var settings = new Settings { Animation = false, AlwaysOnTop = true };
                PositionMemory.Remember(settings, Desk, place);
                Check.True(r.Store.SaveSettings(settings), "the test could not save");
                r.Full(Desk, false);
                Check.Equal(place, r.App.Window.Position, "the saved place");
                Check.True(r.App.Window.AlwaysOnTop, "always on top was not used at start");
                Check.True(!r.App.Pauses.AnimationOn, "the pauses don't know that animation is off");
                Check.True(!r.Moving, "moving although animation is off");
                r.Open();
                Check.Equal("Always on top", Ticked(r.Strip), "ticks from the saved settings");
            }
        }

        public static void ChoicesAreSavedAndReadBack()
        {
            using (var r = new Rig())
            {
                r.Full(Desk, false);
                r.SameMotion("at start");
                r.Toggle("Animation");
                Check.True(!r.Saved().Animation, "animation off was not saved");
                Check.True(!r.Moving, "still moving after Animation was turned off");
                r.Toggle("Always on top");
                Check.True(r.Saved().AlwaysOnTop && r.App.Window.AlwaysOnTop, "always on top was not set and saved");
                r.App.Dispose();

                r.Full(Desk, false);
                r.Open();
                Check.Equal("Always on top", Ticked(r.Strip), "ticks in a new app");
                Check.True(!r.Moving && r.App.Window.AlwaysOnTop, "a new app did not use the choices");
                r.Toggle("Animation");
                r.Toggle("Always on top");
                Check.True(r.Saved().Animation && !r.Saved().AlwaysOnTop && !r.App.Window.AlwaysOnTop, "the opposite was not saved");
                Check.True(r.App.Pauses.AnimationOn, "the pauses don't know that animation is on");
                r.SameMotion("after turning it on again");
            }
        }

        public static void ValuesSavedByOthersAreKept()
        {
            using (var r = new Rig())
            {
                r.Full(Desk, false);
                var other = new Point(123, 456);
                Action<string, Action> keeps = delegate(string what, Action change)
                {
                    Settings settings = r.Saved();
                    settings.CheckStartsWindow = settings.CheckStartsWindow != true;
                    settings.Places["another place"] = other;
                    bool wanted = settings.CheckStartsWindow.Value;
                    Check.True(r.Store.SaveSettings(settings), "the test could not save");
                    change();
                    Check.Equal((bool?)wanted, r.Saved().CheckStartsWindow, "the window test, after " + what);
                    Check.True(r.Saved().Places.ContainsKey("another place"), "another place was lost after " + what);
                };
                keeps("Animation", delegate { r.Toggle("Animation"); });
                keeps("Always on top", delegate { r.Toggle("Always on top"); });
                keeps("a drag", delegate { r.Drag(new Point(-29000, -29500)); });
                keeps("Reset position", delegate { r.Toggle("Reset position"); });

                Settings changed = r.Saved();
                changed.AlwaysOnTop = false;
                changed.Animation = true;
                Check.True(r.Store.SaveSettings(changed), "the test could not save");
                r.Toggle("Animation");
                Check.True(!r.Saved().AlwaysOnTop, "Animation wrote an old Always on top over a newer one");
            }
        }

        public static void ASaveThatFailsStillWorksUntilClosed()
        {
            using (var r = new Rig(true))
            {
                r.Full(Desk, false);
                r.Toggle("Animation");
                r.Toggle("Always on top");
                Check.True(!r.Moving && r.App.Window.AlwaysOnTop, "the choices don't work without saving");
                r.Open();
                Check.Equal("Always on top", Ticked(r.Strip), "ticks without saving");
                var desk = new Point(-29100, -29400);
                r.Drag(desk);
                r.Change(Lap);
                Check.Equal(Start(Lap), r.App.Window.Position, "the other screens without a place");
                Check.True(r.App.Window.AlwaysOnTop && !r.Moving, "a screen change lost the choices");
                r.Change(Desk);
                Check.Equal(desk, r.App.Window.Position, "the place kept in memory");
                r.Toggle("Reset position");
                r.Change(Lap);
                r.Change(Desk);
                Check.Equal(Start(Desk), r.App.Window.Position, "the place after Reset, without saving");
                r.Toggle("Animation");
                Check.True(r.App.Pauses.AnimationOn, "animation could not be turned on again");
                r.SameMotion("without saving");
            }
        }

        public static void EachSetOfScreensHasItsPlace()
        {
            using (var r = new Rig())
            {
                r.Full(Desk, false);
                var desk = new Point(-29300, -29700);
                var lap = new Point(-19500, -19600);
                r.Drag(desk);
                Check.Equal(desk, r.Saved().Places[PositionMemory.Key(Desk)], "the dragged place");
                r.Change(Lap);
                Check.Equal(Start(Lap), r.App.Window.Position, "a set without a place");
                Check.Equal(1, r.Saved().Places.Count, "a screen change saved a place");
                r.Drag(lap);
                r.Change(Desk);
                Check.Equal(desk, r.App.Window.Position, "back on the first set");
                r.Change(Lap);
                Check.Equal(lap, r.App.Window.Position, "back on the second set");

                r.Change(None);
                Check.Equal(lap, r.App.Window.Position, "empty screens moved the widget");
                r.Raise(r.App.Window, "Moved");
                r.Toggle("Reset position");
                Check.Equal(2, r.Saved().Places.Count, "places after empty screens");
                r.App.Dispose();

                r.Full(Lap, false);
                Check.Equal(lap, r.App.Window.Position, "a new app on the second set");
                r.Toggle("Reset position");
                Point reset = r.App.Window.Position;
                Check.True(reset != lap, "Reset position did not move the widget");
                r.App.Window.MoveToStart();
                Check.Equal(r.App.Window.Position, reset, "Reset position is not the start place");
                Settings after = r.Saved();
                Check.True(!after.Places.ContainsKey(PositionMemory.Key(Lap)), "this set's place was not forgotten");
                Check.Equal(desk, after.Places[PositionMemory.Key(Desk)], "Reset changed another set's place");
                r.Change(Lap);
                Check.Equal(Start(Lap), r.App.Window.Position, "after Reset this set has no place");
                r.App.Dispose();

                r.Full(None, false);
                Check.Equal(1, r.Saved().Places.Count, "places after a start with empty screens");
            }
        }

        public static void DisplaySettingsChangedFromAnotherThread()
        {
            using (var r = new Rig())
            {
                r.Full(Desk, false);
                // The app may rely on ScreensChanged alone. If it does listen here, it must place safely.
                List<Delegate> own = SystemHandlers().Where(h => h.Method.DeclaringType.FullName.StartsWith("Campfire.LiveApp")
                    && h.Method.GetParameters().Length == 2 && h.Method.GetParameters()[1].ParameterType == typeof(EventArgs)).ToList();
                if (own.Count == 0) return;
                r.screens = Lap;
                Exception error = null;
                var thread = new Thread(delegate() { try { foreach (Delegate d in own) d.DynamicInvoke(null, EventArgs.Empty); } catch (Exception e) { error = e; } });
                thread.Start();
                thread.Join(2000);
                Check.True(error == null, "the display handler threw: " + error);
                Check.True(r.WaitFor(() => r.App.Window.Position == Start(Lap), 1500), "not placed again after DisplaySettingsChanged");
                Check.Equal(0, r.Saved().Places.Count, "a display change saved a place");
            }
        }

        public static void MotionStartsAndStopsOnce()
        {
            using (var r = new Rig())
            {
                r.Full(Desk, false);
                r.SameMotion("at start");
                bool moves = r.Moving;                 // false on a laptop with Windows animations off
                object timer = r.MotionTimer;
                r.Drag(new Point(-29200, -29200));
                r.Change(Desk);
                r.App.Pauses.Look();
                r.Toggle("Always on top");
                r.Pump(1100);                          // the pauses look again by themselves
                Check.True(object.ReferenceEquals(timer, r.MotionTimer), "the motion was started again without a reason");
                r.App.Pauses.Lock();
                Check.True(!r.Moving, "moving while locked");
                r.App.Pauses.Unlock();
                Check.Equal(moves, r.Moving, "moving after unlock");
                r.Toggle("Animation");
                Check.True(!r.Moving, "moving with animation off");
                r.App.Pauses.Lock();
                r.App.Pauses.Unlock();
                Check.True(!r.Moving, "unlocking started the motion although animation is off");
                r.Toggle("Animation");
                Check.Equal(moves, r.Moving, "moving with animation on again");
            }
        }

        public static void StartWithWindowsOnAndOff()
        {
            using (var r = new Rig())
            {
                r.Full(Desk, false);
                Check.True(!r.Startup.IsOn, "starting the app turned it on");
                r.Toggle("Start with Windows");
                Check.True(r.Startup.IsOn, "not turned on");
                r.Open();
                Check.Equal("Animation,Start with Windows", Ticked(r.Strip), "ticks when on");
                r.Toggle("Start with Windows");
                Check.True(!r.Startup.IsOn && Directory.GetFiles(r.StartupFolder).Length == 0, "not turned off");
                Check.True(r.Startup.TurnOn(), "the test could not turn it on");
                r.Open();
                Check.Equal("Animation,Start with Windows", Ticked(r.Strip), "ticks after a change from elsewhere");
                Check.True(r.Startup.TurnOff(), "the test could not turn it off");
                r.Open();
                Check.Equal("Animation", Ticked(r.Strip), "ticks after it was removed elsewhere");

                Directory.Delete(r.StartupFolder, true);       // now turning it on fails
                r.Toggle("Start with Windows");
                r.Open();
                Check.Equal("Animation", Ticked(r.Strip), "ticked although it failed");
            }
        }

        public static void ShortcutIsRepairedAtStart()
        {
            using (var r = new Rig())
            {
                Check.True(new StartWithWindows(r.StartupFolder, r.PathOf("gone\\ClaudeCampfire.exe")).TurnOn(), "no old shortcut");
                File.WriteAllText(r.Program, "");
                r.Full(Desk, false);
                Check.True(r.Startup.IsOn, "the shortcut still points to the old place");
            }
        }

        public static void CheckSignInAndQuit()
        {
            using (var r = new Rig())
            {
                r.Full(Desk, false);
                r.Live();
                int before = r.Checked;
                r.now = r.now.AddMinutes(2);
                r.Toggle("Check now");
                Check.True(r.WaitFor(() => r.Checked > before, 2000), "Check now did not check");
                r.Toggle("Sign in");
                Check.Equal(1, r.signIns, "sign-ins");
                r.Toggle("Quit");
                Check.Equal(1, r.ended, "Ended after Quit");
            }
        }

        public static void RingShowsAndBothOpenOneMenu()
        {
            if (!Hidden()) return;                     // never on the owner's screen
            using (var r = new Rig())
            {
                r.Full(Desk, true);
                TrayRing ring = r.App.Ring;
                Check.True(ring != null, "no ring");
                var icon = (Forms.NotifyIcon)Field(ring, "notify");
                Check.True(icon.Visible, "the ring is not there after the first picture");
                r.Live();
                Check.Equal(TrayRing.Tip(r.App.Numbers.Model(TimeZoneInfo.Local, CultureInfo.CurrentCulture)), icon.Text,
                    "the ring after the check");

                int[] openings = Cancel(r.Strip);
                int first = openings[0];
                r.Raise(r.App.Window, "MenuRequested", new Point(-30000, -30000));
                Check.Equal(first + 1, openings[0], "right-click on the widget");
                r.Raise(ring, "MenuRequested", new Point(-30000, -30000));
                Check.Equal(first + 2, openings[0], "right-click on the ring");

                r.App.Dispose();
                Check.True(!icon.Visible, "the ring stayed after Dispose");
            }
        }

        public static void DisposeLeavesNothing()
        {
            using (var r = new Rig())
            {
                int handlers = SystemHandlers().Count;
                List<DispatcherTimer> timers = Timers();
                r.Full(Desk, Hidden());
                r.Live();
                r.Open();
                LiveApp app = r.App;
                var raise = new List<Action>
                {
                    r.Later(app.Window, "Moved"), r.Later(app.Window, "ScreensChanged"), r.Later(app.Window, "Clicked"),
                    r.Later(app.Window, "MenuRequested", new Point(0, 0)), r.Later(app.Menu, "AnimationChanged", true),
                    r.Later(app.Menu, "AlwaysOnTopChanged", true), r.Later(app.Menu, "ResetPositionRequested")
                };
                app.Dispose();
                app.Dispose();
                foreach (Action late in raise) late();
                r.Pump(100);
                Check.True(!r.Moving, "moving after Dispose");
                Check.Equal(handlers, SystemHandlers().Count, "handlers left at SystemEvents");
                Check.Equal(0, Timers().Except(timers).Count(), "timers left running");
            }
        }

        // ---- Helpers

        private sealed class Rig : IDisposable
        {
            public LiveApp App;
            public readonly Store Store;
            public readonly string StartupFolder, Program;
            public StartWithWindows Startup;
            public IList<ScreenArea> screens = Desk;
            public DateTime now = new DateTime(2027, 3, 9, 10, 0, 10, DateTimeKind.Utc);
            public int signIns, ended, Checked;
            private readonly string folder;
            private readonly IntPtr oldContext;

            public Rig() : this(false) { }

            public Rig(bool cannotSave)
            {
                folder = Path.Combine(Path.GetTempPath(), "campfire-f17-" + Guid.NewGuid().ToString("N"));
                StartupFolder = PathOf("startup");
                Directory.CreateDirectory(StartupFolder);
                Program = PathOf("ClaudeCampfire.exe");
                if (cannotSave) File.WriteAllText(PathOf("store"), "");    // where the store wants a folder
                Store = new Store(PathOf("store"));
                Startup = new StartWithWindows(StartupFolder, Program);
                oldContext = SetThreadDpiAwarenessContext(new IntPtr(-4));
            }

            public string PathOf(string name) { return Path.Combine(folder, name); }

            private CheckResult Answer()
            {
                Interlocked.Increment(ref Checked);
                DateTime at = now;
                return new CheckResult
                {
                    Outcome = CheckOutcome.Ok,
                    Reading = new Reading
                    {
                        TakenAtUtc = at,
                        FiveHour = new Limit { Name = "5-hour", UsedPercent = 30, ResetsAtUtc = at.AddHours(3) },
                        Weekly = new Limit { Name = "Weekly", UsedPercent = 40, ResetsAtUtc = at.AddDays(3) }
                    }
                };
            }

            public LiveApp Plain()
            {
                App = new LiveApp(Answer, delegate { signIns++; }, Store, delegate { return now; });
                return Begun();
            }

            public LiveApp Full(IList<ScreenArea> set, bool ring)
            {
                screens = set;
                App = new LiveApp(Answer, delegate { signIns++; }, Store, delegate { return now; },
                    Startup, delegate { return screens; }, ring);
                return Begun();
            }

            private LiveApp Begun()
            {
                App.Ended += delegate { ended++; };
                Cancel(App.Menu.Menu);
                return App;
            }

            public Forms.ContextMenuStrip Strip { get { return App.Menu.Menu; } }
            public Settings Saved() { return Store.LoadSettings(); }
            public object MotionTimer { get { return Field(App.Motion, "timer"); } }
            public bool Moving { get { return MotionTimer != null; } }

            public void SameMotion(string when) { Check.Equal(App.Pauses.ShouldMove, Moving, "motion and pauses " + when); }

            public void Open() { App.Menu.Open(new Point(-30000, -30000)); }

            public void Choose(string name) { Click(Strip, name); }

            public void Toggle(string name)
            {
                Open();
                Click(Strip, name);
            }

            public void Drag(Point to)
            {
                App.Window.Position = to;
                Raise(App.Window, "Moved");
            }

            public void Change(IList<ScreenArea> set)
            {
                screens = set;
                Raise(App.Window, "ScreensChanged");
            }

            public void Raise(object source, string name, params object[] values) { Later(source, name, values)(); }

            // Takes the handlers now, to call them later.
            public Action Later(object source, string name, params object[] values)
            {
                var handler = (Delegate)Field(source, name);
                Check.True(handler != null, "nobody listens to " + name);
                return delegate
                {
                    handler.DynamicInvoke(values);
                    Pump(20);
                };
            }

            public void Live()
            {
                Check.True(WaitFor(() => App.View.ShownState == ScreenState.Live, 3000), "the first check did not arrive");
            }

            public void Pump(int ms) { WaitFor(() => false, ms); }

            public bool WaitFor(Func<bool> condition, int ms)
            {
                var clock = Stopwatch.StartNew();
                var frame = new DispatcherFrame();
                var timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(10) };
                timer.Tick += delegate { if (condition() || clock.ElapsedMilliseconds >= ms) frame.Continue = false; };
                timer.Start();
                try { Dispatcher.PushFrame(frame); }
                finally { timer.Stop(); }
                return condition();
            }

            public void Dispose()
            {
                try { if (App != null) App.Dispose(); }
                finally
                {
                    if (oldContext != IntPtr.Zero) SetThreadDpiAwarenessContext(oldContext);
                    try { Directory.Delete(folder, true); }
                    catch (IOException) { }
                }
            }
        }

        private static IList<ScreenArea> Screens(double x, double y, double width, double height)
        {
            return new List<ScreenArea>
            {
                new ScreenArea { Bounds = new Rect(x, y, width, height), WorkArea = new Rect(x, y, width, height), IsMain = true }
            };
        }

        private static Point Start(IList<ScreenArea> set) { return PositionMemory.Place(new Settings(), set, Widget); }

        private static IEnumerable<Forms.ToolStripMenuItem> Items(Forms.ContextMenuStrip strip)
        {
            return strip.Items.OfType<Forms.ToolStripMenuItem>();
        }

        private static string Name(Forms.ToolStripMenuItem item) { return item.Text.Replace("&", ""); }

        private static string Ticked(Forms.ContextMenuStrip strip)
        {
            return string.Join(",", Items(strip).Where(i => i.Checked).Select(Name));
        }

        private static void Click(Forms.ContextMenuStrip strip, string name)
        {
            Items(strip).Single(i => Name(i) == name).PerformClick();
        }

        // Stops the menu from ever being shown, and counts how often it tried to open.
        private static int[] Cancel(Forms.ContextMenuStrip strip)
        {
            var openings = new int[1];
            strip.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                openings[0]++;
                e.Cancel = true;
            };
            return openings;
        }

        private static object Field(object source, string name)
        {
            FieldInfo field = source.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Check.True(field != null, source.GetType().Name + " has no field " + name + ": change this test");
            return field.GetValue(source);
        }

        private static List<DispatcherTimer> Timers()
        {
            FieldInfo list = typeof(Dispatcher).GetField("_timers", BindingFlags.Instance | BindingFlags.NonPublic);
            Check.True(list != null, "this .NET has no Dispatcher._timers");
            return ((IEnumerable)list.GetValue(Dispatcher.CurrentDispatcher)).Cast<DispatcherTimer>().ToList();
        }

        private static List<Delegate> SystemHandlers()
        {
            FieldInfo field = typeof(SystemEvents).GetField("_handlers", BindingFlags.Static | BindingFlags.NonPublic);
            Check.True(field != null, "this .NET has no SystemEvents._handlers");
            var own = new List<Delegate>();
            var all = (IDictionary)field.GetValue(null);
            if (all == null) return own;
            foreach (IEnumerable list in all.Values)
                foreach (object item in list)
                {
                    var handler = (Delegate)Field(item, "_delegate");
                    if (handler.Method.DeclaringType.Assembly == typeof(LiveApp).Assembly) own.Add(handler);
                }
            return own;
        }

        // Is this the invisible desktop that test.ps1 makes?
        private static bool Hidden()
        {
            var name = new StringBuilder(256);
            int needed;
            return GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()), 2, name, 512, out needed)
                && name.ToString().StartsWith("CampfireTests", StringComparison.Ordinal);
        }

        [DllImport("kernel32.dll")] private static extern int GetCurrentThreadId();
        [DllImport("user32.dll")] private static extern IntPtr GetThreadDesktop(int thread);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetUserObjectInformation(IntPtr handle, int what, StringBuilder into, int size, out int needed);
        [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    }
}
