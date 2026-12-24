// The program's start. This early version runs sample mode only: the campfire on the wallpaper
// with made-up numbers. It never starts Claude Code, reads no files and writes nothing.

using System;
using System.Globalization;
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
                    if (args.Length == 1 && string.Equals(args[0], "--sample", StringComparison.OrdinalIgnoreCase))
                        RunSamples();
                    else
                        MessageBox.Show("This early version only has sample numbers. Start it with --sample.",
                            "Claude Campfire");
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

        private static void RunSamples()
        {
            // Before anything is drawn: drawing with the graphics card costs about 16 MB more.
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
            using (var app = new SampleApp())
            {
                Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
                app.Ended += delegate { dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal); };
                Dispatcher.Run();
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
}
