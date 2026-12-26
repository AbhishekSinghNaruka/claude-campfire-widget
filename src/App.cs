// The program's start: the live widget, or with --sample the same campfire with made-up numbers.
// Sample mode never starts Claude Code, reads no files and writes nothing.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Campfire
{
    public static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // Taken before any window exists. A second copy ends without a word.
            Mutex mutex;
            try
            {
                mutex = new Mutex(false, @"Local\ClaudeCampfire");
            }
            catch (UnauthorizedAccessException)
            {
                return 0;                              // a copy run as administrator holds it
            }
            using (Mutex onlyCopy = mutex)
            {
                if (!Take(onlyCopy)) return 0;
                try
                {
                    Run(args.Length == 1 && string.Equals(args[0], "--sample", StringComparison.OrdinalIgnoreCase));
                }
                finally
                {
                    onlyCopy.ReleaseMutex();
                }
            }
            return 0;
        }

        // Nothing is ever typed into the widget. Left on, Windows loads its typing services the first time the menu
        // takes the keyboard, about 2.5 MB that then stays. Works only before the first window exists.
        internal static void DisableTextInput()
        {
            Native.ImmDisableIME(Native.EveryThread);
        }

        private static bool Take(Mutex mutex)
        {
            try
            {
                return mutex.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                return true;                           // its owner ended without letting go, so it is free
            }
        }

        private static void Run(bool samples)
        {
            DisableTextInput();
            // Before anything is drawn: drawing with the graphics card costs about 16 MB more.
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
            Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
            Action end = delegate { dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal); };
            if (samples)
            {
                using (var app = new SampleApp())
                {
                    app.Ended += end;
                    Dispatcher.Run();
                }
            }
            else
            {
                using (var app = new LiveApp())
                {
                    app.Ended += end;
                    Dispatcher.Run();
                }
            }
        }
    }

    // The campfire, its window, the motion and the sample menu, wired together.
    internal sealed class SampleApp : IDisposable
    {
        private readonly CampfireView view;
        private readonly WidgetWindow window;
        private readonly CampfireMotion motion;
        private readonly SampleMenu menu;
        private readonly DispatcherTimer everyMinute;  // so that night begins and ends by itself
        private bool animation = true;
        private bool ended, disposed;

        public event Action Ended;

        public SampleApp()
        {
            view = new CampfireView();
            window = new WidgetWindow(view, view.SignInArea);
            motion = new CampfireMotion();
            menu = new SampleMenu();

            window.Clicked += menu.Next;
            window.SignInRequested += delegate { menu.Choose(0); };
            window.MenuRequested += menu.Open;
            window.Closed += End;
            menu.Changed += delegate
            {
                ShowSample();
                GC.Collect();                          // the old picture's parts, so that memory stays under the limit
            };
            menu.AnimationChanged += SetAnimation;
            menu.AlwaysOnTopChanged += delegate(bool on) { window.AlwaysOnTop = on; };
            menu.ResetPositionRequested += window.MoveToStart;
            menu.QuitRequested += End;

            ShowSample();
            motion.Start(view);
            everyMinute = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            everyMinute.Tick += delegate { ShowSample(); };
            everyMinute.Start();
        }

        public WidgetWindow Window { get { return window; } }
        public CampfireView View { get { return view; } }
        public CampfireMotion Motion { get { return motion; } }
        public SampleMenu Menu { get { return menu; } }
        public bool Animation { get { return animation; } }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            everyMinute.Stop();
            motion.Stop();
            menu.Dispose();
            window.Dispose();
        }

        private void ShowSample()
        {
            if (disposed) return;
            TimeZoneInfo.ClearCachedData();            // the Windows time zone may have changed
            ScreenModel model = menu.Model(DateTime.UtcNow, TimeZoneInfo.Local, CultureInfo.CurrentCulture);
            view.Show(model);
            window.Show(model);
        }

        private void SetAnimation(bool on)
        {
            if (disposed) return;
            animation = on;
            if (on) motion.Start(view);
            else motion.Stop();
        }

        private void End()
        {
            if (ended || disposed) return;
            ended = true;
            Action what = Ended;
            if (what != null) what();
        }
    }

    // The same campfire with the owner's real numbers.
    internal sealed class LiveApp : IDisposable
    {
        private static readonly Size PictureSize = new Size(160, 120);   // units

        private readonly ClaudeRunner runner;          // null in the tests, which pass their own parts
        private readonly Action signIn;
        private readonly Store store;
        private readonly StartWithWindows startup;
        private readonly Func<IList<ScreenArea>> screens;
        private readonly Settings settings;            // the choices in use, also when saving them failed
        private readonly CampfireView view;
        private readonly WidgetWindow window;
        private readonly CampfireMotion motion;
        private readonly WidgetMenu menu;
        private readonly LiveNumbers numbers;
        private readonly LaptopState laptop;
        private readonly TrayRing ring;                // null in tests without one
        private readonly MotionPauses pauses;
        private bool ended, disposed;

        public event Action Ended;

        public LiveApp() : this(new ClaudeRunner()) { }

        private LiveApp(ClaudeRunner runner)
            : this(runner.Check, runner.StartSignIn, new Store(Store.DefaultFolder), delegate { return DateTime.UtcNow; },
                new StartWithWindows(), PositionMemory.CurrentScreens, true)
        {
            this.runner = runner;
            runner.SignInFinished += numbers.SignInFinished;
        }

        // For tests: no Startup shortcut and no ring in the taskbar.
        internal LiveApp(Func<CheckResult> check, Action signIn, Store store, Func<DateTime> clockUtc)
            : this(check, signIn, store, clockUtc, new StartWithWindows("", ""), PositionMemory.CurrentScreens, false)
        {
        }

        internal LiveApp(Func<CheckResult> check, Action signIn, Store store, Func<DateTime> clockUtc,
            StartWithWindows startup, Func<IList<ScreenArea>> screens, bool ring)
        {
            this.signIn = signIn;
            this.store = store;
            this.startup = startup;
            this.screens = screens;
            settings = store.LoadSettings();
            view = new CampfireView();
            window = new WidgetWindow(view, view.SignInArea);
            motion = new CampfireMotion();
            menu = new WidgetMenu(State);
            numbers = new LiveNumbers(check, store, clockUtc);
            laptop = new LaptopState(numbers);

            window.Clicked += numbers.CheckNow;
            window.SignInRequested += SignIn;
            window.MenuRequested += menu.Open;
            window.Moved += RememberPlace;
            // Half a second after Windows' own message, and never during a drag. Windows Forms knows the new screens by then.
            window.ScreensChanged += PlaceWindow;
            window.Closed += End;
            menu.CheckRequested += numbers.CheckNow;
            menu.AnimationChanged += SetAnimation;
            menu.AlwaysOnTopChanged += SetAlwaysOnTop;
            menu.StartWithWindowsChanged += SetStartWithWindows;
            menu.ResetPositionRequested += ResetPosition;
            menu.SignInRequested += SignIn;
            menu.QuitRequested += End;
            numbers.Changed += ShowNumbers;
            numbers.CheckEnded += FreeMemory;          // so that memory stays under the limit

            PlaceWindow();
            window.AlwaysOnTop = settings.AlwaysOnTop;
            numbers.Start();                           // shows the first picture
            if (ring)
            {
                this.ring = new TrayRing();
                this.ring.MenuRequested += menu.Open;
                this.ring.Show(CurrentModel());
            }

            pauses = new MotionPauses(window.Handle, PictureOnScreen);
            pauses.AnimationOn = settings.Animation;
            pauses.Changed += StartOrStopMotion;
            if (pauses.ShouldMove) StartOrStopMotion();
            startup.Repair();
        }

        public WidgetWindow Window { get { return window; } }
        public CampfireView View { get { return view; } }
        public CampfireMotion Motion { get { return motion; } }
        public WidgetMenu Menu { get { return menu; } }
        public LiveNumbers Numbers { get { return numbers; } }
        public LaptopState Laptop { get { return laptop; } }
        public TrayRing Ring { get { return ring; } }
        public MotionPauses Pauses { get { return pauses; } }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            laptop.Dispose();
            numbers.Dispose();
            pauses.Dispose();
            motion.Stop();
            menu.Dispose();
            if (ring != null) ring.Dispose();
            window.Dispose();
            // Last: it may wait a moment for Claude Code to end, and the widget is off the screen by then.
            if (runner != null) runner.Dispose();
        }

        // ---- Memory ----

        // The old picture's parts, then the room in Windows' own memory pools that they leave empty. Without the
        // second step the pools keep that room and private memory creeps up all day.
        internal static void FreeMemory()
        {
            GC.Collect();
            var all = new Native.HeapOptimizeInformation { Version = 1 };
            Native.HeapSetInformation(IntPtr.Zero, Native.HeapOptimizeResources, ref all,
                (UIntPtr)Marshal.SizeOf(typeof(Native.HeapOptimizeInformation)));
        }

        // ---- The picture ----

        private ScreenModel CurrentModel()
        {
            return numbers.Model(TimeZoneInfo.Local, CultureInfo.CurrentCulture);
        }

        private void ShowNumbers()
        {
            if (disposed) return;
            TimeZoneInfo.ClearCachedData();            // the Windows time zone may have changed
            ScreenModel model = CurrentModel();
            view.Show(model);
            window.Show(model);
            if (ring != null) ring.Show(model);
        }

        private Rect PictureOnScreen()
        {
            return new Rect(window.Position, new Size(PictureSize.Width * window.Scale, PictureSize.Height * window.Scale));
        }

        private void StartOrStopMotion()
        {
            if (pauses.ShouldMove) motion.Start(view);
            else motion.Stop();
        }

        // ---- The menu's choices ----

        private MenuState State()
        {
            return new MenuState
            {
                Animation = settings.Animation,
                AlwaysOnTop = settings.AlwaysOnTop,
                StartWithWindows = startup.IsOn
            };
        }

        // The only way settings are changed. Other parts save settings too, so the file is read again first
        // and only this one value changes in it. If saving fails, the choice still holds until the widget closes.
        private void Change(Action<Settings> change)
        {
            change(settings);
            Settings saved = store.LoadSettings();
            change(saved);
            store.SaveSettings(saved);
        }

        private void SetAnimation(bool on)
        {
            if (disposed) return;
            Change(delegate(Settings s) { s.Animation = on; });
            pauses.AnimationOn = on;
        }

        private void SetAlwaysOnTop(bool on)
        {
            if (disposed) return;
            Change(delegate(Settings s) { s.AlwaysOnTop = on; });
            window.AlwaysOnTop = on;
        }

        // If it fails, the menu shows the truth the next time it opens.
        private void SetStartWithWindows(bool on)
        {
            if (disposed) return;
            if (on) startup.TurnOn();
            else startup.TurnOff();
        }

        private void SignIn()
        {
            if (!disposed) signIn();
        }

        private void End()
        {
            if (ended || disposed) return;
            ended = true;
            if (ring != null) ring.Dispose();
            Action what = Ended;
            if (what != null) what();
        }

        // ---- The place on the screen ----

        // Never saved: only the owner's own moves are.
        private void PlaceWindow()
        {
            IList<ScreenArea> now = screens();
            if (AnyScreen(now)) window.Position = PositionMemory.Place(settings, now, PictureSize);
        }

        private void RememberPlace()
        {
            IList<ScreenArea> now = screens();
            Point place = window.Position;
            if (AnyScreen(now)) Change(delegate(Settings s) { PositionMemory.Remember(s, now, place); });
            pauses.Look();
        }

        private void ResetPosition()
        {
            if (disposed) return;
            IList<ScreenArea> now = screens();
            if (AnyScreen(now)) Change(delegate(Settings s) { PositionMemory.Forget(s, now); });
            window.MoveToStart();
            pauses.Look();
        }

        // Windows can say for a moment that there are none.
        private static bool AnyScreen(IList<ScreenArea> now)
        {
            return PositionMemory.Key(now).Length > 0;
        }
    }
}
