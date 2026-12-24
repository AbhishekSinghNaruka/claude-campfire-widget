// The program's start: the live widget, or with --sample the same campfire with made-up numbers.
// Sample mode never starts Claude Code, reads no files and writes nothing.

using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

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
        private readonly ClaudeRunner runner;          // null in the tests, which pass their own parts
        private readonly Action signIn;
        private readonly CampfireView view;
        private readonly WidgetWindow window;
        private readonly CampfireMotion motion;
        private readonly LiveMenu menu;
        private readonly LiveNumbers numbers;
        private readonly LaptopState laptop;
        private bool ended, disposed;

        public event Action Ended;

        public LiveApp() : this(new ClaudeRunner()) { }

        private LiveApp(ClaudeRunner runner)
            : this(runner.Check, runner.StartSignIn, new Store(Store.DefaultFolder), delegate { return DateTime.UtcNow; })
        {
            this.runner = runner;
            runner.SignInFinished += numbers.SignInFinished;
        }

        internal LiveApp(Func<CheckResult> check, Action signIn, Store store, Func<DateTime> clockUtc)
        {
            this.signIn = signIn;
            Settings settings = store.LoadSettings();
            view = new CampfireView();
            window = new WidgetWindow(view, view.SignInArea);
            motion = new CampfireMotion();
            menu = new LiveMenu();
            numbers = new LiveNumbers(check, store, clockUtc);
            laptop = new LaptopState(numbers);

            window.Clicked += numbers.CheckNow;
            window.SignInRequested += SignIn;
            window.MenuRequested += menu.Open;
            window.Closed += End;
            menu.CheckRequested += numbers.CheckNow;
            menu.SignInRequested += SignIn;
            menu.QuitRequested += End;
            numbers.Changed += ShowNumbers;
            numbers.CheckEnded += GC.Collect;          // the old picture's parts, so that memory stays under the limit

            if (settings.AlwaysOnTop) window.AlwaysOnTop = true;
            numbers.Start();                           // shows the first picture
            if (settings.Animation) motion.Start(view);
        }

        public WidgetWindow Window { get { return window; } }
        public CampfireView View { get { return view; } }
        public CampfireMotion Motion { get { return motion; } }
        public LiveMenu Menu { get { return menu; } }
        public LiveNumbers Numbers { get { return numbers; } }
        public LaptopState Laptop { get { return laptop; } }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            laptop.Dispose();
            numbers.Dispose();
            motion.Stop();
            menu.Dispose();
            window.Dispose();
            // Last: it may wait a moment for Claude Code to end, and the widget is off the screen by then.
            if (runner != null) runner.Dispose();
        }

        private void ShowNumbers()
        {
            if (disposed) return;
            TimeZoneInfo.ClearCachedData();            // the Windows time zone may have changed
            ScreenModel model = numbers.Model(TimeZoneInfo.Local, CultureInfo.CurrentCulture);
            view.Show(model);
            window.Show(model);
        }

        private void SignIn()
        {
            if (!disposed) signIn();
        }

        private void End()
        {
            if (ended || disposed) return;
            ended = true;
            Action what = Ended;
            if (what != null) what();
        }
    }

    // The live widget's right-click menu, until F17 replaces it.
    internal sealed class LiveMenu : IDisposable
    {
        private Forms.ContextMenuStrip menu;           // built when first needed, because it costs memory

        public event Action CheckRequested;
        public event Action SignInRequested;
        public event Action QuitRequested;

        internal Forms.ContextMenuStrip Menu
        {
            get
            {
                if (menu == null)
                {
                    menu = new Forms.ContextMenuStrip();
                    menu.Items.Add("Check now", null, delegate { Raise(CheckRequested); });
                    menu.Items.Add("Sign in", null, delegate { Raise(SignInRequested); });
                    menu.Items.Add("Quit", null, delegate { Raise(QuitRequested); });
                }
                return menu;
            }
        }

        // Brought to the front for the reason given at SampleMenu.Open.
        public void Open(Point place)
        {
            var pointer = new Drawing.Point((int)place.X, (int)place.Y);
            Drawing.Rectangle area = Forms.Screen.FromPoint(pointer).WorkingArea;
            Menu.Show(SampleMenu.Corner(pointer, Menu.PreferredSize, area));
            SetForegroundWindow(menu.Handle);
        }

        public void Dispose()
        {
            if (menu != null) menu.Dispose();
        }

        private static void Raise(Action what)
        {
            if (what != null) what();
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr window);
    }
}
