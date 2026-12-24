using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Campfire
{
    // What one look at Windows found.
    internal sealed class MotionFacts
    {
        public bool Covered;
        public bool BatterySaver;
        public bool WindowsAnimations = true;
    }

    // Says whether the campfire should move. The app starts and stops the motion itself.
    // Everything happens on the thread that made it.
    public sealed class MotionPauses : IDisposable
    {
        private readonly Func<MotionFacts> look;
        private readonly Dispatcher dispatcher;
        private readonly DispatcherTimer timer;
        private bool animationOn = true;
        private bool locked;
        private bool shouldMove;
        private bool watchingSession;
        private bool disposed;

        // window: the widget's window. picture: where the picture is, in real pixels.
        public MotionPauses(IntPtr window, Func<Rect> picture)
            : this(delegate { return LookAtWindows(window, picture()); }, TimeSpan.FromSeconds(1))
        {
            SystemEvents.SessionSwitch += SessionSwitched;
            watchingSession = true;
        }

        internal MotionPauses(Func<MotionFacts> look, TimeSpan every)
        {
            this.look = look;
            dispatcher = Dispatcher.CurrentDispatcher;
            timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher);
            timer.Interval = every;
            timer.Tick += delegate { Look(); };
            Look();
        }

        public event Action Changed;

        public bool ShouldMove { get { return shouldMove; } }

        // The menu's choice.
        public bool AnimationOn
        {
            get { return animationOn; }
            set
            {
                if (disposed) return;
                animationOn = value;
                Look();
            }
        }

        public void Look()
        {
            if (disposed) return;

            // While locked or turned off nothing that could be seen matters, so the timer stands still.
            bool quiet = locked || !animationOn;
            bool move = !quiet && NothingInTheWay();
            if (quiet) timer.Stop();
            else timer.Start();

            if (move == shouldMove) return;
            shouldMove = move;
            Action changed = Changed;
            if (changed != null) changed();
        }

        // Windows keeps the session handler, and so this object, until it is removed.
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            timer.Stop();
            if (watchingSession) SystemEvents.SessionSwitch -= SessionSwitched;
        }

        internal void Lock() { SetLocked(true); }
        internal void Unlock() { SetLocked(false); }

        internal static bool IsCovered(Rect picture, IList<Rect> above)
        {
            if (!HasArea(picture)) return false;

            // Cut every window out of the picture. It is covered when no piece is left.
            List<Rect> left = new List<Rect>();
            left.Add(picture);
            foreach (Rect window in above)
            {
                if (!HasArea(window)) continue;
                List<Rect> rest = new List<Rect>();
                foreach (Rect piece in left) CutOut(piece, window, rest);
                left = rest;
                if (left.Count == 0) return true;
            }
            return false;
        }

        private static bool HasArea(Rect r)
        {
            return !r.IsEmpty && r.Width > 0 && r.Height > 0;
        }

        // Adds to rest the parts of piece that hole doesn't cover.
        private static void CutOut(Rect piece, Rect hole, List<Rect> rest)
        {
            if (hole.Left >= piece.Right || hole.Right <= piece.Left ||
                hole.Top >= piece.Bottom || hole.Bottom <= piece.Top)
            {
                rest.Add(piece);
                return;
            }
            double top = Math.Max(piece.Top, hole.Top);
            double bottom = Math.Min(piece.Bottom, hole.Bottom);
            if (hole.Top > piece.Top) rest.Add(new Rect(piece.Left, piece.Top, piece.Width, hole.Top - piece.Top));
            if (hole.Bottom < piece.Bottom) rest.Add(new Rect(piece.Left, hole.Bottom, piece.Width, piece.Bottom - hole.Bottom));
            if (hole.Left > piece.Left) rest.Add(new Rect(piece.Left, top, hole.Left - piece.Left, bottom - top));
            if (hole.Right < piece.Right) rest.Add(new Rect(hole.Right, top, piece.Right - hole.Right, bottom - top));
        }

        // A look that fails counts as nothing in the way.
        private bool NothingInTheWay()
        {
            try
            {
                MotionFacts facts = look();
                return !facts.Covered && !facts.BatterySaver && facts.WindowsAnimations;
            }
            catch (Exception)
            {
                return true;
            }
        }

        // The events may come on another thread.
        private void SetLocked(bool value)
        {
            Action what = delegate
            {
                if (disposed) return;
                locked = value;
                Look();
            };
            if (dispatcher.CheckAccess()) what();
            else dispatcher.BeginInvoke(what);
        }

        private void SessionSwitched(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock) Lock();
            else if (e.Reason == SessionSwitchReason.SessionUnlock) Unlock();
        }

        private static MotionFacts LookAtWindows(IntPtr window, Rect picture)
        {
            MotionFacts facts = new MotionFacts();
            facts.Covered = IsCovered(picture, WindowsAbove(window));

            Calls.PowerStatus power;
            facts.BatterySaver = Calls.GetSystemPowerStatus(out power) && power.SystemStatusFlag == 1;

            bool animations;
            if (Calls.SystemParametersInfo(Calls.GetClientAreaAnimation, 0, out animations, 0))
                facts.WindowsAnimations = animations;
            return facts;
        }

        // Where the other programs' solid windows above the widget are. Titles and names are never read.
        private static List<Rect> WindowsAbove(IntPtr window)
        {
            List<Rect> found = new List<Rect>();
            uint own = Calls.GetCurrentProcessId();
            IntPtr other = window;
            for (int i = 0; i < 500; i++)
            {
                other = Calls.GetWindow(other, Calls.Previous);
                if (other == IntPtr.Zero) break;
                if (!Calls.IsWindowVisible(other) || Calls.IsIconic(other)) continue;

                // Layered and click-through windows may be see-through overlays.
                if ((Calls.GetWindowLong(other, Calls.ExStyle) & (Calls.Layered | Calls.Transparent)) != 0) continue;

                uint process;
                Calls.GetWindowThreadProcessId(other, out process);
                if (process == own) continue;

                // Cloaked: on another virtual desktop, or a suspended app.
                int cloaked;
                if (Calls.DwmGetWindowAttribute(other, Calls.Cloaked, out cloaked, sizeof(int)) == 0 && cloaked != 0) continue;

                // The frame without the invisible resize border, when Windows can say.
                Calls.Box box;
                if (Calls.DwmGetWindowAttribute(other, Calls.FrameBounds, out box, Marshal.SizeOf(typeof(Calls.Box))) != 0
                    && !Calls.GetWindowRect(other, out box)) continue;
                if (box.Right > box.Left && box.Bottom > box.Top)
                    found.Add(new Rect(box.Left, box.Top, box.Right - box.Left, box.Bottom - box.Top));
            }
            return found;
        }

        private static class Calls
        {
            public const uint Previous = 3;                        // GW_HWNDPREV: the window above
            public const int ExStyle = -20;                        // GWL_EXSTYLE
            public const int Layered = 0x80000;                    // WS_EX_LAYERED
            public const int Transparent = 0x20;                   // WS_EX_TRANSPARENT
            public const int FrameBounds = 9;                      // DWMWA_EXTENDED_FRAME_BOUNDS
            public const int Cloaked = 14;                         // DWMWA_CLOAKED
            public const uint GetClientAreaAnimation = 0x1042;     // SPI_GETCLIENTAREAANIMATION

            [StructLayout(LayoutKind.Sequential)]
            public struct Box { public int Left, Top, Right, Bottom; }

            [StructLayout(LayoutKind.Sequential)]
            public struct PowerStatus
            {
                public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
                public int BatteryLifeTime, BatteryFullLifeTime;
            }

            [DllImport("user32.dll")]
            public static extern IntPtr GetWindow(IntPtr window, uint which);
            [DllImport("user32.dll")]
            public static extern bool IsWindowVisible(IntPtr window);
            [DllImport("user32.dll")]
            public static extern bool IsIconic(IntPtr window);
            [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
            public static extern int GetWindowLong(IntPtr window, int index);
            [DllImport("user32.dll")]
            public static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
            [DllImport("user32.dll")]
            public static extern bool GetWindowRect(IntPtr window, out Box box);
            [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
            public static extern bool SystemParametersInfo(uint action, uint param, out bool value, uint winIni);
            [DllImport("dwmapi.dll")]
            public static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
            [DllImport("dwmapi.dll")]
            public static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Box value, int size);
            [DllImport("kernel32.dll")]
            public static extern uint GetCurrentProcessId();
            [DllImport("kernel32.dll")]
            public static extern bool GetSystemPowerStatus(out PowerStatus status);
        }
    }
}
