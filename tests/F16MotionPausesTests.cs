using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Campfire.Tests
{
    /// <summary>
    /// F16: motion pauses. Made-up facts and a short timer, except the last two tests, which use the public
    /// constructor on a small window of their own. The laptop is never locked and no setting is changed.
    /// </summary>
    public static class F16MotionPausesTests
    {
        private static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(30);
        private static readonly TimeSpan Never = TimeSpan.FromHours(1);

        // ---- Reasons

        public static void EachReasonAlone()
        {
            using (var r = new Rig(Never))
            {
                Check.Equal(1, r.Looks, "looks in the constructor");
                Check.True(r.Pauses.AnimationOn, "AnimationOn at first");
                r.Moves(true, 0, "at first");
                r.Pauses.Look();
                Check.Equal(2, r.Looks, "looks after Look");
                r.Moves(true, 0, "after a look with no change");

                var reasons = new Action<bool>[]
                {
                    on => { r.Facts.Covered = on; r.Pauses.Look(); },
                    on => { r.Facts.BatterySaver = on; r.Pauses.Look(); },
                    on => { r.Facts.WindowsAnimations = !on; r.Pauses.Look(); },
                    on => r.Pauses.AnimationOn = !on,
                    on => { if (on) r.Pauses.Lock(); else r.Pauses.Unlock(); }
                };
                var names = new[] { "covered", "battery saver", "Windows animations off", "turned off", "locked" };
                int events = 0;
                for (int i = 0; i < reasons.Length; i++)
                {
                    reasons[i](true);
                    r.Moves(false, ++events, names[i]);
                    reasons[i](true);
                    r.Pauses.Look();
                    r.Moves(false, events, names[i] + " again");
                    reasons[i](false);
                    r.Moves(true, ++events, names[i] + " ended");
                    reasons[i](false);
                    r.Moves(true, events, names[i] + " ended again");
                }
                Check.True(r.Pauses.AnimationOn, "AnimationOn read back");
                r.Pauses.AnimationOn = false;
                Check.True(!r.Pauses.AnimationOn, "AnimationOn read back when off");
            }
        }

        public static void ReasonsTogether()
        {
            using (var r = new Rig(Never))
            {
                var random = new Random(16);
                bool locked = false, moving = true;
                int events = 0;
                for (int step = 0; step < 600; step++)
                {
                    switch (random.Next(5))
                    {
                        case 0: r.Facts.Covered = !r.Facts.Covered; r.Pauses.Look(); break;
                        case 1: r.Facts.BatterySaver = !r.Facts.BatterySaver; r.Pauses.Look(); break;
                        case 2: r.Facts.WindowsAnimations = !r.Facts.WindowsAnimations; r.Pauses.Look(); break;
                        case 3: r.Pauses.AnimationOn = !r.Pauses.AnimationOn; break;
                        default:
                            locked = !locked;
                            if (locked) r.Pauses.Lock(); else r.Pauses.Unlock();
                            break;
                    }
                    bool expected = r.Pauses.AnimationOn && !locked && !r.Facts.Covered && !r.Facts.BatterySaver
                        && r.Facts.WindowsAnimations;
                    if (expected != moving) events++;
                    moving = expected;
                    r.Moves(expected, events, "step " + step);
                }
                Check.True(events > 20, "the random steps hardly changed anything");
            }
        }

        public static void ReasonsThatSwapGiveNoEvent()
        {
            using (var r = new Rig(Never))
            {
                r.Facts.Covered = true;
                r.Pauses.Look();
                r.Facts.Covered = false;
                r.Facts.BatterySaver = true;
                r.Pauses.Look();
                r.Moves(false, 1, "covered swapped for battery saver");
                r.Facts.BatterySaver = false;
                r.Facts.WindowsAnimations = false;
                r.Pauses.Look();
                r.Moves(false, 1, "battery saver swapped for animations off");

                // Ends while locked, another begins: unlocking changes nothing.
                r.Pauses.Lock();
                r.Facts.WindowsAnimations = true;
                r.Facts.Covered = true;
                r.Pauses.Unlock();
                r.Moves(false, 1, "unlocked onto a covered widget");
                r.Pauses.AnimationOn = false;
                r.Facts.Covered = false;
                r.Facts.BatterySaver = true;
                r.Pauses.AnimationOn = true;
                r.Moves(false, 1, "turned on with battery saver");
            }
        }

        public static void WorkedOutInTheConstructor()
        {
            foreach (var facts in new[] { new MotionFacts { Covered = true }, new MotionFacts { BatterySaver = true },
                new MotionFacts { WindowsAnimations = false } })
            {
                MotionFacts f = facts;
                using (var p = new MotionPauses(() => f, Never))
                    Check.True(!p.ShouldMove, "ShouldMove right after the constructor with a reason");
            }
            Check.True(new MotionFacts().WindowsAnimations && !new MotionFacts().Covered && !new MotionFacts().BatterySaver,
                "MotionFacts defaults");
        }

        // ---- Timer

        public static void TheTimerLooks()
        {
            using (var r = new Rig(Fast))
            {
                r.Facts.Covered = true;
                Check.True(Pump(1000, () => !r.Pauses.ShouldMove), "the timer never saw the cover");
                Pump(150);
                r.Moves(false, 1, "covered for several looks");
                r.Facts.Covered = false;
                Check.True(Pump(1000, () => r.Pauses.ShouldMove), "the timer never saw the cover go");
                Pump(150);
                r.Moves(true, 2, "uncovered for several looks");
                Check.True(r.Looks > 6, "too few looks: " + r.Looks);
                Check.True(!r.WrongThread, "a look or an event was on another thread");
            }
        }

        public static void TheTimerStandsStill()
        {
            using (var r = new Rig(Fast))
            {
                r.Pauses.Lock();
                r.StandsStill("locked");
                r.Pauses.Unlock();
                r.RunsAgain("unlocked");

                r.Pauses.AnimationOn = false;
                r.StandsStill("turned off");
                r.Pauses.AnimationOn = true;
                r.RunsAgain("turned on");

                r.Pauses.Lock();
                r.Pauses.AnimationOn = false;
                r.Pauses.Unlock();
                r.StandsStill("unlocked but still off");
                r.Pauses.Lock();
                r.Pauses.AnimationOn = true;
                r.StandsStill("turned on but still locked");
                r.Pauses.Unlock();
                r.RunsAgain("both ended");
            }
        }

        public static void LooksAtOnceAfterwards()
        {
            using (var r = new Rig(Never))
            {
                r.Pauses.Lock();
                r.Facts.Covered = true;
                int before = r.Looks;
                r.Pauses.Unlock();
                Check.True(r.Looks > before, "no look at unlock");
                r.Moves(false, 1, "unlocked onto a cover");
                r.Pauses.AnimationOn = false;
                r.Facts.Covered = false;
                before = r.Looks;
                r.Pauses.AnimationOn = true;
                Check.True(r.Looks > before, "no look when turned on");
                r.Moves(true, 2, "turned on with nothing in the way");
            }
        }

        public static void ALookThatThrows()
        {
            using (var r = new Rig(Fast))
            {
                r.Facts.Covered = true;
                r.Pauses.Look();
                r.Throw = true;
                r.Pauses.Look();
                r.Moves(true, 2, "a look that throws");
                int before = r.Looks;
                Check.True(Pump(1000, () => r.Looks >= before + 4), "the timer stopped after a look that threw");
                r.Moves(true, 2, "looks that keep throwing");
                r.Pauses.Lock();
                r.Pauses.Unlock();
                r.Moves(true, 4, "lock and unlock while looks throw");
                r.Pauses.AnimationOn = false;
                r.Moves(false, 5, "turned off while looks throw");
                r.Pauses.AnimationOn = true;
                r.Moves(true, 6, "turned on while looks throw");
                r.Throw = false;
                Check.True(Pump(1000, () => !r.Pauses.ShouldMove), "no good look after the throwing ones");
            }
            using (var p = new MotionPauses(() => { throw new InvalidOperationException("made up"); }, Never))
                Check.True(p.ShouldMove, "a look that throws in the constructor");
        }

        // ---- Threads

        public static void LockFromAnotherThreadArrivesOnTheMakers()
        {
            using (var r = new Rig(Never))
            {
                FromElsewhere(r.Pauses.Lock);
                Check.True(Pump(1000, () => r.Events == 1), "no event after Lock from another thread");
                r.Moves(false, 1, "locked from another thread");
                FromElsewhere(r.Pauses.Unlock);
                Check.True(Pump(1000, () => r.Events == 2), "no event after Unlock from another thread");
                r.Moves(true, 2, "unlocked from another thread");
                Check.True(!r.WrongThread, "a look or an event was on another thread");
            }
        }

        // ---- After Dispose

        public static void NothingAfterDispose()
        {
            int timers = RunningTimers();
            var r = new Rig(Fast);
            Check.Equal(timers + 1, RunningTimers(), "timers while it lives");
            FromElsewhere(r.Pauses.Lock);             // still on its way when Dispose runs
            r.Pauses.Dispose();
            Check.Equal(timers, RunningTimers(), "timers after Dispose");
            int looks = r.Looks, events = r.Events;
            bool moving = r.Pauses.ShouldMove;
            r.Facts.Covered = true;
            Pump(150);
            r.Pauses.Look();
            r.Pauses.AnimationOn = false;
            r.Pauses.AnimationOn = true;
            r.Pauses.Lock();
            r.Pauses.Unlock();
            FromElsewhere(r.Pauses.Lock);
            Pump(100);
            r.Pauses.Dispose();
            Check.Equal(looks, r.Looks, "looks after Dispose");
            Check.Equal(events, r.Events, "events after Dispose");
            Check.Equal(moving, r.Pauses.ShouldMove, "ShouldMove after Dispose");
        }

        public static void DisposeInsideChanged()
        {
            using (var r = new Rig(Fast))
            {
                r.Pauses.Changed += r.Pauses.Dispose;
                r.Facts.Covered = true;
                Check.True(Pump(1000, () => r.Events == 1), "no event");
                int looks = r.Looks;
                Pump(150);
                Check.Equal(looks, r.Looks, "looks after Dispose inside Changed");
            }
        }

        // ---- IsCovered

        public static void CoveredShapes()
        {
            var p = new Rect(0, 0, 100, 80);
            Covered(false, p, "no windows");
            Covered(true, p, "exactly one window", p);
            Covered(true, p, "a bigger window", new Rect(-50, -50, 500, 500));
            Covered(false, p, "part of it", new Rect(0, 0, 60, 80));
            Covered(true, p, "two halves", new Rect(0, 0, 50, 80), new Rect(50, 0, 50, 80));
            Covered(true, p, "two halves, top and bottom", new Rect(0, 40, 100, 40), new Rect(0, 0, 100, 40));
            Covered(true, p, "four quarters", new Rect(50, 40, 50, 40), new Rect(0, 0, 50, 40),
                new Rect(0, 40, 50, 40), new Rect(50, 0, 50, 40));
            Covered(false, p, "three quarters", new Rect(50, 40, 50, 40), new Rect(0, 0, 50, 40), new Rect(0, 40, 50, 40));
            Covered(false, p, "a one-pixel gap", new Rect(0, 0, 50, 80), new Rect(51, 0, 49, 80));
            Covered(false, p, "a one-pixel gap across", new Rect(0, 0, 100, 39), new Rect(0, 40, 100, 40));
            Covered(false, p, "a hole in the middle", new Rect(0, 0, 100, 30), new Rect(0, 50, 100, 30),
                new Rect(0, 30, 40, 20), new Rect(60, 30, 40, 20));
            Covered(true, p, "overlaps", new Rect(-10, -10, 80, 100), new Rect(30, -10, 80, 100), new Rect(20, 20, 10, 10));
            Covered(false, p, "windows beside it", new Rect(100, 0, 100, 80), new Rect(-100, 0, 100, 80), new Rect(0, 80, 100, 80));
            var n = new Rect(-1920, -200, 100, 80);
            Covered(true, n, "negative positions", new Rect(-1930, -210, 60, 100), new Rect(-1870, -210, 60, 100));
            Covered(false, n, "negative positions, a gap", new Rect(-1930, -210, 60, 100), new Rect(-1869, -210, 60, 100));
            var f = new Rect(0, 0, 10.5, 10);
            Covered(false, f, "a quarter pixel short", new Rect(0, 0, 10.25, 10));
            Covered(true, f, "halves split inside a pixel", new Rect(0, 0, 5.25, 10), new Rect(5.25, 0, 5.25, 10));
            Covered(false, f, "a quarter-pixel gap", new Rect(0, 0, 5.25, 10), new Rect(5.5, 0, 5, 10));
            Covered(false, p, "empty windows", Rect.Empty, new Rect(0, 0, 0, 80), new Rect(0, 0, 100, 0));
            Covered(true, p, "empty windows beside a real one", Rect.Empty, new Rect(50, 0, 0, 80), p);
            Covered(false, Rect.Empty, "an empty picture", new Rect(-10, -10, 20, 20));
            Covered(false, new Rect(5, 5, 0, 10), "a picture with no width", p);
            Covered(false, new Rect(5, 5, 10, 0), "a picture with no height", p);
        }

        public static void CoveredAgreesWithPixelByPixel()
        {
            var random = new Random(1616);
            int yes = 0, no = 0;
            for (int round = 0; round < 3000; round++)
            {
                int left = random.Next(-20, 10), top = random.Next(-20, 10);
                var picture = new Rect(left, top, random.Next(1, 13), random.Next(1, 13));
                var above = new List<Rect>();
                for (int i = random.Next(0, 9); i > 0; i--)
                    above.Add(new Rect(left + random.Next(-6, 9), top + random.Next(-6, 9), random.Next(0, 16), random.Next(0, 16)));
                bool expected = true;
                for (int x = 0; x < picture.Width; x++)
                    for (int y = 0; y < picture.Height; y++)
                    {
                        var middle = new Point(left + x + 0.5, top + y + 0.5);
                        if (!above.Any(a => a.Contains(middle))) expected = false;
                    }
                if (expected) yes++; else no++;
                Check.Equal(expected, MotionPauses.IsCovered(picture, above), "round " + round + ": " + picture + " under "
                    + string.Join(" | ", above.Select(a => a.ToString()).ToArray()));
            }
            Check.True(yes > 100 && no > 100, "the random shapes are one-sided: " + yes + " covered, " + no + " not");
        }

        private static void Covered(bool expected, Rect picture, string what, params Rect[] above)
        {
            Check.Equal(expected, MotionPauses.IsCovered(picture, above), what);
        }

        // ---- Which windows are above

        public static void WindowsAboveAreFoundAndBelowAreNot()
        {
            using (var s = new Stack())
            {
                IntPtr below = s.Add(131, 83, 0), middle = s.Add(137, 89, 0), above = s.Add(149, 97, 0);
                s.TopToBottom(above, middle, below);
                s.Finds(middle, above, true, "the window above");
                s.Finds(middle, below, false, "the window below");
                s.Finds(middle, middle, false, "the window itself");
                s.TopToBottom(below, middle, above);
                s.Finds(middle, below, true, "moved above");
                s.Finds(middle, above, false, "moved below");
            }
        }

        public static void TenWindowsAboveAreAllFound()
        {
            using (var s = new Stack())
            {
                IntPtr bottom = s.Add(127, 79, 0);
                var order = new List<IntPtr>();
                for (int i = 0; i < 10; i++) order.Add(s.Add(151 + 2 * i, 101 + 2 * i, 0));
                order.Add(bottom);
                s.TopToBottom(order.ToArray());
                for (int i = 0; i < 10; i++) s.Finds(bottom, order[i], true, "window " + i + " of ten");
            }
        }

        public static void WindowsThatDoNotCount()
        {
            using (var s = new Stack())
            {
                IntPtr bottom = s.Add(127, 79, 0), plain = s.Add(139, 91, 0), hidden = s.Add(157, 103, 0),
                    minimized = s.Add(163, 107, 0), layered = s.Add(167, 109, 0x80000), through = s.Add(173, 113, 0x20);
                ShowWindow(hidden, 0);
                ShowWindow(minimized, 7);                       // minimized without taking the focus
                s.TopToBottom(through, layered, minimized, hidden, plain, bottom);
                Check.True(IsIconic(minimized), "the test could not minimize a window");
                s.Finds(bottom, plain, true, "a plain window");
                s.Finds(bottom, hidden, false, "a hidden window");
                s.Finds(bottom, minimized, false, "a minimized window");
                s.Finds(bottom, layered, false, "a layered window");
                s.Finds(bottom, through, false, "a click-through window");
            }
        }

        public static void ACloakedWindowDoesNotCount()
        {
            using (var s = new Stack())
            {
                IntPtr bottom = s.Add(127, 79, 0), cloaked = s.Add(179, 119, 0);
                s.TopToBottom(cloaked, bottom);
                int yes = 1, state;
                // Only where Windows can cloak: an invisible desktop may have no window manager for it.
                if (DwmSetWindowAttribute(cloaked, 13, ref yes, 4) != 0) return;
                if (DwmGetWindowAttribute(cloaked, 14, out state, 4) != 0 || state == 0) return;
                s.Finds(bottom, cloaked, false, "a cloaked window");
            }
        }

        public static void OwnProcessWindowsAreLeftOut()
        {
            using (var s = new Stack())
            {
                IntPtr bottom = s.Add(127, 79, 0), above = s.Add(181, 121, 0);
                s.TopToBottom(above, bottom);
                s.Finds(bottom, above, true, "with own = 0");
                uint me = (uint)Process.GetCurrentProcess().Id;
                Check.Equal(0, MotionPauses.WindowsAbove(bottom, me).Count(r => r.Size == new Size(181, 121)),
                    "windows of the own process");
            }
        }

        // ---- The public constructor

        public static void ARealWindowOnTop()
        {
            bool allowed = WindowsAllowsMotion();
            using (var w = new TopWindow())
            using (var p = new MotionPauses(w.Handle, w.Picture))
            {
                Check.Equal(allowed, p.ShouldMove, "topmost window, at first");
                p.Look();
                Check.Equal(allowed, p.ShouldMove, "topmost window, after Look");
                // A window of the widget's own process does not count.
                using (new TopWindow())
                {
                    p.Look();
                    Check.Equal(allowed, p.ShouldMove, "under another window of the same program");
                }
                p.Look();
                Stopwatch clock = Stopwatch.StartNew();
                for (int i = 0; i < 200; i++) p.Look();
                double each = clock.Elapsed.TotalMilliseconds / 200;
                Check.True(each < 0.5, "one look took " + each.ToString("0.000") + " ms");
            }
        }

        public static void SessionEventsAndTheirRemoval()
        {
            bool allowed = WindowsAllowsMotion();
            using (var w = new TopWindow())
            {
                int before = SwitchHandlers().Count;
                var p = new MotionPauses(w.Handle, w.Picture);
                try
                {
                    List<Delegate> own = SwitchHandlers();
                    Check.Equal(before + 1, own.Count, "session handlers while it lives");
                    Delegate handler = own[own.Count - 1];
                    int thread = Thread.CurrentThread.ManagedThreadId, events = 0;
                    bool wrong = false;
                    p.Changed += delegate
                    {
                        events++;
                        if (Thread.CurrentThread.ManagedThreadId != thread) wrong = true;
                    };
                    // Calls the handler as Windows would. The laptop is not locked.
                    FromElsewhere(() => handler.DynamicInvoke(null, new SessionSwitchEventArgs(SessionSwitchReason.SessionLock)));
                    Pump(100);
                    Check.True(!p.ShouldMove, "moving after SessionLock");
                    FromElsewhere(() => handler.DynamicInvoke(null, new SessionSwitchEventArgs(SessionSwitchReason.SessionUnlock)));
                    Pump(100);
                    Check.Equal(allowed, p.ShouldMove, "after SessionUnlock");
                    Check.Equal(allowed ? 2 : 0, events, "events from lock and unlock");
                    Check.True(!wrong, "an event on another thread");
                }
                finally { p.Dispose(); }
                Check.Equal(before, SwitchHandlers().Count, "session handlers after Dispose");
            }
        }

        // ---- Helpers

        private sealed class Rig : IDisposable
        {
            public readonly MotionFacts Facts = new MotionFacts();
            public readonly MotionPauses Pauses;
            public bool Throw, WrongThread;
            public int Looks, Events;
            private readonly int thread = Thread.CurrentThread.ManagedThreadId;
            private bool reported = true;

            public Rig(TimeSpan every)
            {
                Pauses = new MotionPauses(Look, every);
                reported = Pauses.ShouldMove;
                Pauses.Changed += delegate
                {
                    Events++;
                    if (Thread.CurrentThread.ManagedThreadId != thread) WrongThread = true;
                    Check.True(Pauses.ShouldMove != reported, "Changed without a change");
                    reported = Pauses.ShouldMove;
                };
            }

            private MotionFacts Look()
            {
                Looks++;
                if (Thread.CurrentThread.ManagedThreadId != thread) WrongThread = true;
                if (Throw) throw new InvalidOperationException("made up");
                // A copy, so that a kept answer does not change behind its back.
                return new MotionFacts { Covered = Facts.Covered, BatterySaver = Facts.BatterySaver, WindowsAnimations = Facts.WindowsAnimations };
            }

            public void Moves(bool moving, int events, string what)
            {
                Check.Equal(moving, Pauses.ShouldMove, "ShouldMove, " + what);
                Check.Equal(events, Events, "events, " + what);
            }

            public void StandsStill(string what)
            {
                int looks = Looks;
                Pump(150);
                Check.Equal(looks, Looks, "looks while " + what);
            }

            public void RunsAgain(string what)
            {
                int looks = Looks;
                Check.True(Pump(1000, () => Looks >= looks + 3), "the timer does not run once " + what);
            }

            public void Dispose() { Pauses.Dispose(); }
        }

        private sealed class TopWindow : IDisposable
        {
            private readonly Window window;
            public readonly IntPtr Handle;

            public TopWindow()
            {
                window = new Window
                {
                    Width = 200, Height = 120, Left = 40, Top = 40, Topmost = true, ShowActivated = false,
                    ShowInTaskbar = false, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize
                };
                window.Show();
                Handle = new WindowInteropHelper(window).Handle;
                Pump(100);
            }

            // Well inside the window, in real pixels.
            public Rect Picture()
            {
                return new Rect(window.PointToScreen(new Point(20, 20)), window.PointToScreen(new Point(180, 100)));
            }

            public void Dispose() { window.Close(); }
        }

        // Small windows of the test program, placed and measured in real pixels.
        private sealed class Stack : IDisposable
        {
            private readonly List<IntPtr> windows = new List<IntPtr>();
            private readonly IntPtr awareness = SetThreadDpiAwarenessContext(new IntPtr(-4));

            public IntPtr Add(int width, int height, int extraStyle)
            {
                // A tool window that never takes the focus; a visible popup without a border.
                IntPtr w = CreateWindowEx(0x08000080 | extraStyle, "STATIC", "", 0x90000000, 60, 60, width, height,
                    IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                Check.True(w != IntPtr.Zero, "the test could not make a window");
                windows.Add(w);
                return w;
            }

            // Each one goes behind the one before it. Nothing is moved, sized or activated.
            public void TopToBottom(params IntPtr[] order)
            {
                Check.True(SetWindowPos(order[0], IntPtr.Zero, 0, 0, 0, 0, 0x13), "SetWindowPos failed");
                for (int i = 1; i < order.Length; i++)
                    Check.True(SetWindowPos(order[i], order[i - 1], 0, 0, 0, 0, 0x13), "SetWindowPos failed");
            }

            public void Finds(IntPtr from, IntPtr window, bool expected, string what)
            {
                Native r;
                Check.True(GetWindowRect(window, out r), "GetWindowRect failed");
                var rect = new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
                List<Rect> found = MotionPauses.WindowsAbove(from, 0);
                // The rectangle it has now, so a minimized window is looked for where Windows put it.
                Check.Equal(expected, found.Contains(rect), what + ": " + rect);
            }

            public void Dispose()
            {
                foreach (IntPtr w in windows) DestroyWindow(w);
                SetThreadDpiAwarenessContext(awareness);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Native { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateWindowEx(int extra, string type, string title, uint style, int x, int y,
            int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr data);
        [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Native rect);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

        private static bool Pump(int ms, Func<bool> until = null)
        {
            if (until != null && until()) return true;
            bool met = false;
            Stopwatch clock = Stopwatch.StartNew();
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(10) };
            timer.Tick += delegate
            {
                met = until != null && until();
                if (met || clock.ElapsedMilliseconds >= ms) frame.Continue = false;
            };
            timer.Start();
            try { Dispatcher.PushFrame(frame); }
            finally { timer.Stop(); }
            return met;
        }

        // The timers running on this thread, from the dispatcher's own list.
        private static int RunningTimers()
        {
            FieldInfo list = typeof(Dispatcher).GetField("_timers", BindingFlags.Instance | BindingFlags.NonPublic);
            Check.True(list != null, "this .NET has no Dispatcher._timers");
            return ((ICollection)list.GetValue(Dispatcher.CurrentDispatcher)).Count;
        }

        // Pumps while it waits, so a call that waits for this thread does not hang.
        private static void FromElsewhere(Action action)
        {
            Exception error = null;
            var other = new Thread(delegate() { try { action(); } catch (Exception e) { error = e; } });
            other.IsBackground = true;
            other.Start();
            var clock = Stopwatch.StartNew();
            while (!other.Join(5))
            {
                Check.True(clock.ElapsedMilliseconds < 2000, "a call from another thread hangs");
                Pump(10);
            }
            if (error != null) throw new Exception("a call from another thread failed: " + error.Message);
        }

        // MotionPauses' own handlers among those Windows' session event holds.
        private static List<Delegate> SwitchHandlers()
        {
            FieldInfo field = typeof(SystemEvents).GetField("_handlers", BindingFlags.Static | BindingFlags.NonPublic);
            Check.True(field != null, "this .NET has no SystemEvents._handlers");
            var own = new List<Delegate>();
            var all = (IDictionary)field.GetValue(null);
            if (all == null) return own;
            foreach (IEnumerable list in all.Values)
                foreach (object item in list)
                {
                    var handler = (Delegate)item.GetType()
                        .GetField("_delegate", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(item);
                    Type type = handler.Method.DeclaringType;
                    while (type.DeclaringType != null) type = type.DeclaringType;
                    if (type == typeof(MotionPauses) && handler is SessionSwitchEventHandler) own.Add(handler);
                }
            return own;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PowerStatus
        {
            public byte Line, Battery, Percent, SystemStatusFlag;
            public int Life, FullLife;
        }

        [DllImport("kernel32.dll")]
        private static extern bool GetSystemPowerStatus(out PowerStatus status);

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
        private static extern bool SystemParametersInfo(uint action, uint parameter, out int value, uint ini);

        // Reads only: whether battery saver and the Windows animation setting let anything move here.
        private static bool WindowsAllowsMotion()
        {
            PowerStatus power;
            if (GetSystemPowerStatus(out power) && power.SystemStatusFlag == 1) return false;
            int animations;
            return !SystemParametersInfo(0x1042, 0, out animations, 0) || animations != 0;
        }
    }
}
