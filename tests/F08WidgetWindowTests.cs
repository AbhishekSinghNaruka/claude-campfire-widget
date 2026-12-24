using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Campfire.Tests
{
    /// <summary>
    /// F08: the desktop window (docs/SPEC.md section 5, docs/PLAN.md section 5).
    /// The mouse is played with messages to the window itself; the real pointer is never touched.
    /// The picture is empty, so the window can't be seen, and it stays far off screen except where
    /// a check needs a real screen. Hover text stays empty, so no hover window opens.
    /// Not covered here, because they need the real pointer or disturb the owner: hover behaviour,
    /// which pixels take the mouse, Win + D, covering by other windows and real scaling changes.
    /// </summary>
    public static class F08WidgetWindowTests
    {
        private static readonly Rect A = new Rect(0, 0, 1920, 1032);        // the laptop
        private static readonly Rect B = new Rect(-2560, 0, 2560, 1392);    // a monitor to the left
        private static readonly double[] Scales = { 1, 1.25, 1.5, 2 };
        private static readonly Rect SignInArea = new Rect(48, 80, 64, 20); // whole pixels at every scale above
        private static readonly Point Away = new Point(-30000, -30000);

        // ---- Start position

        public static void StartPositionExamples()
        {
            Check.Equal(new Point(1736, 24), WidgetWindow.StartPosition(A, 1), "example 1");
            Check.Equal(new Point(1644, 36), WidgetWindow.StartPosition(A, 1.5), "example 2");
            Check.Equal(new Point(-230, 30), WidgetWindow.StartPosition(B, 1.25), "example 3");
        }

        public static void StartPositionEveryScale()
        {
            double[] left = { 184, 230, 276, 368 };
            double[] top = { 24, 30, 36, 48 };
            Rect inner = new Rect(100, 50, 1000, 800);
            for (int i = 0; i < Scales.Length; i++)
            {
                string at = " at scale " + Scales[i];
                Check.Equal(new Point(1920 - left[i], top[i]), WidgetWindow.StartPosition(A, Scales[i]), "A" + at);
                Check.Equal(new Point(-left[i], top[i]), WidgetWindow.StartPosition(B, Scales[i]), "B" + at);
                Check.Equal(new Point(1100 - left[i], 50 + top[i]), WidgetWindow.StartPosition(inner, Scales[i]), "taskbar left and top" + at);
            }
        }

        public static void NewWindowIsHiddenAtTheStart()
        {
            using (Rig r = new Rig(false))
            {
                Check.True(r.Handle != IntPtr.Zero, "Handle must exist before the first Show");
                Check.True(!IsWindowVisible(r.Handle), "the window must be hidden before the first Show");
                Check.True(!r.W.AlwaysOnTop, "AlwaysOnTop must be false at first");
                Check.Equal(WidgetWindow.StartPosition(MainWorkArea(), r.W.Scale), r.W.Position, "place after the constructor");
            }
        }

        public static void MoveToStartUsesTheMainScreen()
        {
            using (Rig r = new Rig())      // never shown, so nobody sees it move
            {
                r.W.MoveToStart();
                Check.Equal(WidgetWindow.StartPosition(MainWorkArea(), r.W.Scale), r.W.Position, "place after MoveToStart");
                r.ExpectEvents(0, 0, 0, 0, "MoveToStart");
            }
        }

        // ---- KeepInside

        public static void KeepInsideExamples()
        {
            Inside(1800, 1000, A, 1760, 912, "example 6");
            Inside(-2600, -50, B, -2560, 0, "example 7");
            Inside(-100, 500, A, 0, 500, "example 8 on A");
            Inside(-100, 500, B, -160, 500, "example 8 on B");
            Inside(500, 500, A, 500, 500, "example 9");
        }

        public static void KeepInsideSidesAndCorners()
        {
            foreach (Rect area in new[] { A, B })
            {
                double[] xs = { area.Left - 7, area.Left, area.Left + 300, area.Right - 160, area.Right - 153 };
                double[] goodX = { area.Left, area.Left, area.Left + 300, area.Right - 160, area.Right - 160 };
                double[] ys = { area.Top - 900, area.Top, area.Top + 200, area.Bottom - 120, area.Bottom + 40 };
                double[] goodY = { area.Top, area.Top, area.Top + 200, area.Bottom - 120, area.Bottom - 120 };
                for (int x = 0; x < xs.Length; x++)
                    for (int y = 0; y < ys.Length; y++)
                        Inside(xs[x], ys[y], area, goodX[x], goodY[y], "from " + xs[x] + ", " + ys[y]);
            }
        }

        public static void KeepInsideLargerThanTheArea()
        {
            Rect area = new Rect(-500, 30, 100, 90);
            Check.Equal(new Rect(-500, 30, 160, 120), WidgetWindow.KeepInside(new Rect(-450, 70, 160, 120), area), "larger on both axes");
            Rect low = new Rect(-500, 30, 400, 90);
            Check.Equal(new Rect(-260, 30, 160, 120), WidgetWindow.KeepInside(new Rect(-200, 0, 160, 120), low), "larger on one axis");
        }

        private static void Inside(double x, double y, Rect area, double goodX, double goodY, string what)
        {
            Check.Equal(new Rect(goodX, goodY, 160, 120), WidgetWindow.KeepInside(new Rect(x, y, 160, 120), area), "KeepInside " + what);
        }

        // ---- IsDrag

        public static void IsDragExamples()
        {
            Point p = new Point(100, 100);
            Check.Equal(false, WidgetWindow.IsDrag(p, new Point(104, 96), 1), "example 4, exactly 4 on both axes");
            Check.Equal(true, WidgetWindow.IsDrag(p, new Point(105, 100), 1), "example 4, 5 right");
            Check.Equal(true, WidgetWindow.IsDrag(p, new Point(100, 95), 1), "example 4, 5 up");
            Check.Equal(false, WidgetWindow.IsDrag(p, new Point(108, 100), 2), "example 5, 8 pixels at scale 2");
            Check.Equal(true, WidgetWindow.IsDrag(p, new Point(109, 100), 2), "example 5, 9 pixels at scale 2");
        }

        public static void IsDragBothSidesOfFourUnits()
        {
            foreach (Point p in new[] { new Point(100, 100), new Point(-2000, -3) })
                foreach (double scale in Scales)
                    foreach (Vector way in new[] { new Vector(1, 0), new Vector(-1, 0), new Vector(0, 1), new Vector(0, -1) })
                    {
                        string what = way + " from " + p + " at scale " + scale;
                        Check.Equal(false, WidgetWindow.IsDrag(p, p, scale), "no move, " + what);
                        Check.Equal(false, WidgetWindow.IsDrag(p, p + way * (4 * scale), scale), "exactly 4 units, " + what);
                        Check.Equal(true, WidgetWindow.IsDrag(p, p + way * (4 * scale + 1), scale), "1 pixel more than 4 units, " + what);
                    }
        }

        // ---- PlaceHover

        public static void PlaceHoverExamples()
        {
            Hover(new Rect(800, 400, 160, 120), 240, 80, A, 1, new Rect(760, 528, 240, 80), "example 10");
            Hover(new Rect(1736, 24, 160, 120), 240, 80, A, 1, new Rect(1680, 152, 240, 80), "example 11");
            Hover(new Rect(0, 912, 160, 120), 240, 80, A, 1, new Rect(0, 824, 240, 80), "example 12");
            Hover(new Rect(800, 824, 160, 120), 240, 80, A, 1, new Rect(760, 952, 240, 80), "example 13, touching");
            Hover(new Rect(800, 825, 160, 120), 240, 80, A, 1, new Rect(760, 737, 240, 80), "example 13, one lower");
            Hover(new Rect(-2560, 24, 320, 240), 480, 160, B, 2, new Rect(-2560, 280, 480, 160), "example 14");
            Hover(new Rect(100, 20, 160, 120), 200, 100, new Rect(0, 0, 800, 160), 1, new Rect(268, 30, 200, 100), "example 15");
        }

        public static void PlaceHoverBesideThePicture()
        {
            Rect low = new Rect(0, 0, 800, 160);
            Hover(new Rect(540, 20, 160, 120), 200, 100, low, 1, new Rect(332, 30, 200, 100), "more room on the left");
            Hover(new Rect(320, 20, 160, 120), 200, 100, low, 1, new Rect(112, 30, 200, 100), "a tie goes left");
            Hover(new Rect(100, 0, 160, 120), 200, 140, low, 1, new Rect(268, 0, 200, 140), "moved down to be inside");
            Hover(new Rect(100, 40, 160, 120), 200, 140, low, 1, new Rect(268, 20, 200, 140), "moved up to be inside");
            Rect small = new Rect(0, 0, 300, 160);
            Hover(new Rect(70, 20, 160, 120), 200, 100, small, 1, new Rect(0, 30, 200, 100), "no room at all: covers the picture");
            Hover(new Rect(70, 20, 160, 120), 400, 200, small, 1, new Rect(0, 0, 400, 200), "larger than the area");
        }

        public static void PlaceHoverEdgeCases()
        {
            Hover(new Rect(300, 60, 160, 120), 200, 52, new Rect(0, 0, 800, 230), 1, new Rect(280, 0, 200, 52), "above, touching the top");
            Hover(new Rect(150, 60, 160, 120), 400, 80, new Rect(100, 50, 300, 600), 1, new Rect(100, 188, 400, 80), "below, wider than the area");
        }

        public static void PlaceHoverAllOverTheScreens()
        {
            foreach (Rect area in new[] { A, B })
                foreach (double s in Scales)
                    foreach (Size units in new[] { new Size(120, 30), new Size(280, 140) })
                        foreach (double x in Slide(area.Left, area.Right - 160 * s))
                            foreach (double y in Slide(area.Top, area.Bottom - 120 * s))
                            {
                                Rect picture = new Rect(x, y, 160 * s, 120 * s);
                                double w = units.Width * s, h = units.Height * s, gap = 8 * s;
                                bool below = picture.Bottom + gap + h <= area.Bottom;
                                double goodX = Math.Max(area.Left, Math.Min(x + 80 * s - w / 2, area.Right - w));
                                Rect good = new Rect(goodX, below ? picture.Bottom + gap : y - gap - h, w, h);
                                Rect got = Hover(picture, w, h, area, s, good, "sliding");
                                string what = "hover " + got + " for picture " + picture + " in " + area;
                                Check.True(got.Left >= area.Left - 0.001 && got.Top >= area.Top - 0.001
                                    && got.Right <= area.Right + 0.001 && got.Bottom <= area.Bottom + 0.001, "off screen: " + what);
                                Check.True(!got.IntersectsWith(picture), "touches the picture: " + what);
                            }
        }

        // From one end to the other in 12 steps, both ends included, plus one pixel from each end.
        private static IEnumerable<double> Slide(double from, double to)
        {
            for (int i = 0; i <= 12; i++) yield return from + Math.Floor((to - from) * i / 12);
            yield return from + 1;
            yield return to - 1;
        }

        private static Rect Hover(Rect picture, double w, double h, Rect area, double scale, Rect good, string what)
        {
            Rect got = WidgetWindow.PlaceHover(picture, new Size(w, h), area, scale);
            bool same = Math.Abs(good.X - got.X) < 0.001 && Math.Abs(good.Y - got.Y) < 0.001
                && Math.Abs(good.Width - got.Width) < 0.001 && Math.Abs(good.Height - got.Height) < 0.001;
            Check.True(same, string.Format("PlaceHover {0}: picture {1}, text {2} x {3}, area {4}, scale {5}: expected <{6}>, got <{7}>",
                what, picture, w, h, area, scale, good, got));
            return got;
        }

        // ---- Styles, showing and the stack

        public static void Styles()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                long style = GetWindowLongPtr(r.Handle, -16).ToInt64(), ex = GetWindowLongPtr(r.Handle, -20).ToInt64();
                Check.True((style & 0x80000000L) != 0, "WS_POPUP is missing");
                Check.True((style & 0x40000000L) == 0, "WS_CHILD is set");
                Check.True((style & 0x00020000L) == 0, "WS_MINIMIZEBOX is set");
                Check.True((ex & 0x00080000L) != 0, "WS_EX_LAYERED is missing");
                Check.True((ex & 0x00000080L) != 0, "WS_EX_TOOLWINDOW is missing");
                Check.True((ex & 0x08000000L) != 0, "WS_EX_NOACTIVATE is missing");
                Check.True((ex & 0x00040000L) == 0, "WS_EX_APPWINDOW is set");
                Check.True((ex & 0x00000020L) == 0, "WS_EX_TRANSPARENT is set, so the picture can't take the mouse");
                Check.Equal(IntPtr.Zero, GetWindow(r.Handle, 4), "owner");
                Check.Equal(IntPtr.Zero, GetWindowLongPtr(r.Handle, -8), "parent");
                Check.Equal(new IntPtr(3), SendMessage(r.Handle, 0x0021, r.Handle, Pack(1, 0x0201)), "answer to WM_MOUSEACTIVATE");
            }
        }

        public static void ShowNeverTakesFocus()
        {
            using (Rig r = new Rig())
            {
                IntPtr handle = r.Handle;
                Check.True(!IsWindowVisible(handle), "visible before the first Show");
                r.Show(ScreenState.Live);
                Check.True(IsWindowVisible(handle), "not visible after Show");
                r.NotInFront("Show");
                Pump(100);
                r.NotInFront("Show and a moment");
                r.Press(80, 40);
                r.Release();
                r.Show(ScreenState.Faded);
                Pump(50);
                r.NotInFront("a click and a second Show");
                r.W.AlwaysOnTop = true;
                Pump(50);
                r.NotInFront("AlwaysOnTop");
                Check.Equal(handle, r.Handle, "Handle for the window's whole life");
            }
        }

        public static void SitsDirectlyAboveTheDesktop()
        {
            if (NoDesktop("SitsDirectlyAboveTheDesktop")) return;
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                r.OnTheDesktop("after Show");
                Check.True(!IsTopmost(r.Handle), "topmost after Show");
                r.Press(80, 40);
                r.Release();
                r.OnTheDesktop("after a click");

                r.W.AlwaysOnTop = true;
                Check.True(r.W.AlwaysOnTop, "AlwaysOnTop reads back true");
                Check.True(IsTopmost(r.Handle), "not topmost while AlwaysOnTop is true");
                r.W.AlwaysOnTop = false;
                Check.True(!IsTopmost(r.Handle), "still topmost after AlwaysOnTop became false");
                r.OnTheDesktop("after AlwaysOnTop true, then false");
            }
        }

        // ---- The guard

        public static void GuardShowsAHiddenWindowAgain()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                ShowWindow(r.Handle, 0);
                Check.True(!IsWindowVisible(r.Handle), "the test could not hide the window");
                Check.True(WaitFor(() => IsWindowVisible(r.Handle), 2500), "still hidden after 2.5 seconds");
                r.NotInFront("the guard");
            }
        }

        public static void GuardKeepsTopmost()
        {
            using (Rig r = new Rig())
            {
                r.W.AlwaysOnTop = true;
                r.Show(ScreenState.Live);
                Check.True(IsTopmost(r.Handle), "AlwaysOnTop set before the first Show");
                Restack(r.Handle, new IntPtr(-2));
                Check.True(!IsTopmost(r.Handle), "the test could not take topmost away");
                Check.True(WaitFor(() => IsTopmost(r.Handle), 2500), "not topmost again after 2.5 seconds");
            }
        }

        // Every row: desktop above, left topmost, window between, after a foreground change, was raised.
        public static void MustGoBackEveryCombination()
        {
            for (int i = 0; i < 32; i++)
            {
                bool above = (i & 16) != 0, topmost = (i & 8) != 0, between = (i & 4) != 0, change = (i & 2) != 0, before = (i & 1) != 0;
                bool raised = before;
                bool back = WidgetWindow.MustGoBack(ref raised, above, topmost, between, change);
                string what = string.Format("desktopIsAbove {0}, leftTopmost {1}, windowBetween {2}, afterForegroundChange {3}, wasRaised {4}",
                    above, topmost, between, change, before);
                Check.Equal(above || topmost || (between && (change || before)), back, "MustGoBack: " + what);
                Check.Equal(above ? true : between ? false : before, raised, "wasRaised afterwards: " + what);
            }
        }

        public static void MustGoBackOnceAfterTheDesktopDrops()
        {
            bool raised = false;
            Check.True(WidgetWindow.MustGoBack(ref raised, true, false, false, false), "desktop raised");
            Check.True(WidgetWindow.MustGoBack(ref raised, true, false, false, false), "desktop still raised");
            Check.True(WidgetWindow.MustGoBack(ref raised, false, false, true, false), "desktop dropped, a window between");
            for (int i = 0; i < 3; i++)
                Check.True(!WidgetWindow.MustGoBack(ref raised, false, false, true, false), "must not fight over the place every second");
        }

        // Not tested: coming back after Win + D. Windows keeps the desktop below every window, so no
        // program can make that order with its own window.

        // ---- Position and size

        public static void PositionAndSize()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                foreach (Point p in new[] { new Point(-30000, -30000), new Point(-29999, 20001), new Point(20003, -15001) })
                {
                    r.W.Position = p;
                    Check.Equal(p, r.W.Position, "Position read back");
                    r.SizeIsRight(p);
                }
                r.W.Position = new Point(-20000.6, -15000.4);
                Check.Equal(new Point(-20001, -15000), r.W.Position, "rounded to whole pixels");

                RECT now = r.Window();
                SetWindowPos(r.Handle, IntPtr.Zero, now.Left + 11, now.Top - 13, 0, 0, 0x0015);   // no size, no order, no focus
                Check.Equal(new Point(-19990, -15013), r.W.Position, "the window's real place, after something else moved it");
                Pump(50);
                r.ExpectEvents(0, 0, 0, 0, "setting Position");
                Check.Equal(0, r.Screens, "ScreensChanged after setting Position");
            }
        }

        // ---- Clicks

        public static void OneClickForEachPress()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                r.Press(80, 60);
                r.ExpectEvents(0, 0, 0, 0, "a press alone");
                Check.Equal(r.Handle, GetCapture(), "the window that has the mouse during a press");
                r.Release();
                r.ExpectEvents(1, 0, 0, 0, "press and release");
                Check.True(GetCapture() != r.Handle, "the window kept the mouse after the release");

                r.Release();
                r.ExpectEvents(1, 0, 0, 0, "a release without a press");
                r.MoveBy(60, 0);
                Check.Equal(Away, r.W.Position, "place after a move without a press");

                r.Press(1, 1);          // a corner of the picture
                r.Release();
                r.Press(158, 118);
                r.Release();
                r.ExpectEvents(3, 0, 0, 0, "two quick clicks");
            }
        }

        public static void DoubleClickGivesTwoClicks()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                r.Press(80, 60);
                r.Release();
                r.PressAgain(80, 60);
                r.ExpectEvents(1, 0, 0, 0, "before the second release");
                r.Release();
                r.ExpectEvents(2, 0, 0, 0, "a double click");
            }
        }

        public static void SmallMovesAndLongPressesAreClicks()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                int four = (int)Math.Floor(4 * r.W.Scale);
                foreach (Vector v in new[] { new Vector(four, 0), new Vector(-four, 0), new Vector(0, four), new Vector(four, -four) })
                {
                    r.Clicks = 0;
                    r.Press(80, 60);
                    r.MoveBy(v.X, v.Y);
                    Check.Equal(Away, r.W.Position, "place 4 units from the press");
                    r.Release();
                    r.ExpectEvents(1, 0, 0, 0, "a release 4 units away, " + v);
                }
                r.Clicks = 0;
                r.Press(80, 60);
                Pump(700);
                r.Release();
                r.ExpectEvents(1, 0, 0, 0, "a long press");
            }
        }

        public static void TheEdgeTakesNoClicks()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                foreach (Point p in new[] { new Point(-2, 60), new Point(162, 60), new Point(80, -2), new Point(80, 122) })
                {
                    r.Press(p.X, p.Y);
                    r.Release();
                    r.RightPress(p.X, p.Y);
                    r.RightRelease();
                    r.ExpectEvents(0, 0, 0, 0, "a press on the edge at " + p);
                }
            }
        }

        // ---- Sign in

        public static void SignInButton()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.SignIn);
                double px = 1 / r.W.Scale;      // one pixel, in units
                Point[] inside = { new Point(80, 90), new Point(48, 80), new Point(112, 80), new Point(48, 100), new Point(112, 100) };
                Point[] outside = { new Point(80, 40), new Point(48 - px, 90), new Point(112 + px, 90), new Point(80, 80 - px), new Point(80, 100 + px) };
                foreach (Point p in inside) r.ClickAt(p, 0, 1, "SignIn, inside or on the edge at " + p);
                foreach (Point p in outside) r.ClickAt(p, 1, 0, "SignIn, outside at " + p);

                r.Reset();
                r.Press(112, 90);
                r.MoveBy(3, 0);
                r.Release();
                r.ExpectEvents(0, 1, 0, 0, "pressed inside, released outside");
                r.Reset();
                r.Press(112 + 3 * px, 90);
                r.MoveBy(-3, 0);
                r.Release();
                r.ExpectEvents(1, 0, 0, 0, "pressed outside, released inside");

                r.Reset();
                r.Press(80, 90);
                r.Release();
                r.PressAgain(80, 90);
                r.Release();
                r.ExpectEvents(0, 2, 0, 0, "a double click on the button");
            }
        }

        public static void SignInAreaIsNoButtonInOtherStates()
        {
            using (Rig r = new Rig())
            {
                r.ClickAt(new Point(80, 90), 1, 0, "before the first Show");
                foreach (ScreenState s in new[] { ScreenState.Live, ScreenState.Faded, ScreenState.Error })
                {
                    r.Show(ScreenState.SignIn);
                    r.Show(s);
                    r.ClickAt(new Point(80, 90), 1, 0, s + " state");
                }
            }
        }

        public static void SignInIsDecidedAtThePress()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                r.Press(80, 90);
                r.Show(ScreenState.SignIn);
                r.Release();
                r.ExpectEvents(1, 0, 0, 0, "pressed in Live, released in SignIn");
                r.Reset();
                r.Press(80, 90);
                r.Show(ScreenState.Live);
                r.Release();
                r.ExpectEvents(1, 0, 0, 0, "pressed on the button, released in Live");
            }
        }

        // ---- Dragging

        public static void DragFollowsThePointerExactly()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.SignIn);
                int over = (int)Math.Floor(4 * r.W.Scale) + 1;
                r.Press(80, 90);                // on the button: a drag from there must not press it
                foreach (Vector v in new[] { new Vector(over, 0), new Vector(-300, -200), new Vector(451, 333), new Vector(2, 1), new Vector(0, 0) })
                {
                    r.MoveBy(v.X - r.FromPress.X, v.Y - r.FromPress.Y);
                    Check.Equal(Away + v, r.W.Position, "place while dragging by " + v);
                }
                r.ExpectEvents(0, 0, 0, 0, "during a drag");
                r.Release();
                r.ExpectEvents(0, 0, 0, 1, "a drag that came back to where it began");
                r.InsideAWorkArea("after the release");
                Check.Equal(r.W.Position, r.MovedAt, "Position when Moved was raised");
            }
        }

        public static void DragStartsOnEitherAxis()
        {
            foreach (Vector way in new[] { new Vector(-1, 0), new Vector(0, 1), new Vector(0, -1) })
                using (Rig r = new Rig())
                {
                    r.Show(ScreenState.Live);
                    Vector v = way * (Math.Floor(4 * r.W.Scale) + 1);
                    r.Press(80, 60);
                    r.MoveBy(v.X, v.Y);
                    Check.Equal(Away + v, r.W.Position, "place just past 4 units, " + way);
                }
        }

        public static void DragEndsInsideTheScreenUnderThePointer()
        {
            Rect main = MainWorkArea();
            Point[] targets = { new Point(main.Right - 3, main.Top + 2), new Point(main.Left + 2, main.Bottom - 3) };
            foreach (Point target in targets)
                using (Rig r = new Rig())
                {
                    r.Show(ScreenState.Live);
                    r.Press(80, 60);
                    r.MoveTo(target);
                    Check.Equal(0, r.Moves, "Moved before the release");
                    double s = r.W.Scale;
                    Rect loose = new Rect(target.X - 80 * s, target.Y - 60 * s, 160 * s, 120 * s);
                    r.Release();
                    r.ExpectEvents(0, 0, 0, 1, "a drag");
                    Check.Equal(WidgetWindow.KeepInside(loose, main).TopLeft, r.W.Position, "place after a release at " + target);
                    Check.Equal(r.W.Position, r.MovedAt, "Position when Moved was raised");
                    r.NotInFront("a drag");

                    r.W.Position = Away;
                    r.Release();
                    r.ExpectEvents(0, 0, 0, 1, "a second release");
                }
        }

        // The pointer is just inside one screen while the middle of the picture is on the next one.
        public static void DropUsesTheScreenUnderThePointer()
        {
            using (Rig r = new Rig())
            {
                Point pointer, grab;
                IntPtr screen;
                if (!FindScreenEdge(r.W.Scale, out pointer, out grab, out screen))
                {
                    Console.WriteLine("SKIPPED DropUsesTheScreenUnderThePointer: it needs two screens side by side");
                    return;
                }
                r.Show(ScreenState.Live);
                r.Press(grab.X, grab.Y);
                r.MoveTo(pointer);
                double s = r.W.Scale;
                Rect loose = new Rect(pointer.X - grab.X * s, pointer.Y - grab.Y * s, 160 * s, 120 * s);
                r.Release();
                Check.Equal(WidgetWindow.KeepInside(loose, WorkArea(screen)).TopLeft, r.W.Position, "place after a release at " + pointer);
            }
        }

        private static bool FindScreenEdge(double s, out Point pointer, out Point grab, out IntPtr screen)
        {
            List<IntPtr> screens = new List<IntPtr>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero,
                delegate(IntPtr m, IntPtr dc, IntPtr rect, IntPtr p) { screens.Add(m); return true; }, IntPtr.Zero);
            foreach (IntPtr m in screens)
            {
                RECT b = Info(m).Monitor;
                for (int i = 1; i < 10; i++)
                {
                    int x = b.Left + (b.Right - b.Left) * i / 10, y = b.Top + (b.Bottom - b.Top) * i / 10;
                    Point[] places = { new Point(b.Left, y), new Point(b.Right - 1, y), new Point(x, b.Top), new Point(x, b.Bottom - 1) };
                    Point[] grabs = { new Point(156, 60), new Point(4, 60), new Point(80, 116), new Point(80, 4) };
                    for (int k = 0; k < 4; k++)
                    {
                        POINT middle;
                        middle.X = (int)(places[k].X + (80 - grabs[k].X) * s);
                        middle.Y = (int)(places[k].Y + (60 - grabs[k].Y) * s);
                        IntPtr other = MonitorFromPoint(middle, 0);
                        if (other == IntPtr.Zero || other == m) continue;
                        pointer = places[k];
                        grab = grabs[k];
                        screen = m;
                        return true;
                    }
                }
            }
            pointer = grab = new Point();
            screen = IntPtr.Zero;
            return false;
        }

        public static void ReleaseCountsItsOwnPlace()
        {
            Rect main = MainWorkArea();
            Point target = new Point(main.Left + 700, main.Top + 400);
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                r.Press(80, 60);
                r.MoveTo(target);
                r.ReleaseAt(37, -21);
                double s = r.W.Scale;
                Check.Equal(target + new Vector(37 - 80 * s, -21 - 60 * s), r.W.Position, "place after a release beside the last move");
                r.ExpectEvents(0, 0, 0, 1, "that release");
            }
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                r.Press(80, 60);
                r.ReleaseAt(Math.Floor(4 * r.W.Scale) + 1, 0);
                r.ExpectEvents(0, 0, 0, 1, "a release past 4 units without a move before it");
            }
        }

        public static void LosingTheMouseEndsADrag()
        {
            using (Rig r = new Rig())
            using (HwndSource other = new HwndSource(0, 0, 0, 0, 0, "Campfire test", IntPtr.Zero))   // stays hidden
            {
                r.Show(ScreenState.Live);
                Rect main = MainWorkArea();
                r.Press(80, 60);
                r.MoveTo(new Point(main.Right - 3, main.Top + 2));
                SetCapture(other.Handle);       // Windows tells the widget with WM_CAPTURECHANGED
                ReleaseCapture();
                r.ExpectEvents(0, 0, 0, 1, "losing the mouse during a drag");
                r.InsideAWorkArea("after losing the mouse");
                Check.Equal(r.W.Position, r.MovedAt, "Position when Moved was raised");
                Point end = r.W.Position;
                r.MoveBy(-40, 40);
                r.Release();
                Check.Equal(end, r.W.Position, "place after the drag had ended");
                r.ExpectEvents(0, 0, 0, 1, "the late release");
            }
        }

        public static void LosingTheMouseForgetsAPress()
        {
            using (Rig r = new Rig())
            using (HwndSource other = new HwndSource(0, 0, 0, 0, 0, "Campfire test", IntPtr.Zero))
            {
                r.Show(ScreenState.Live);
                r.Press(80, 60);
                r.MoveBy(2, 0);
                SetCapture(other.Handle);
                ReleaseCapture();
                r.MoveBy(50, 0);
                Check.Equal(Away, r.W.Position, "place after a forgotten press");
                r.Release();
                r.ExpectEvents(0, 0, 0, 0, "a forgotten press");
                r.Press(80, 60);
                r.Release();
                r.ExpectEvents(1, 0, 0, 0, "the next click");
            }
        }

        // ---- Right click

        public static void RightClickAsksForTheMenu()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.SignIn);
                foreach (Point p in new[] { Away, new Point(20001, 15003), new Point(-20001, 15003) })
                {
                    r.Reset();
                    r.W.Position = p;
                    r.RightPress(80, 90);
                    r.ExpectEvents(0, 0, 0, 0, "a right press alone");
                    r.MoveBy(30, -20);
                    Check.Equal(p, r.W.Position, "place after moving with the right button down");
                    r.RightRelease();
                    r.ExpectEvents(0, 0, 1, 0, "a right click");
                    Check.Equal(r.Pointer, r.Menus[0], "place in MenuRequested");
                }
                r.Reset();
                r.RightRelease();
                r.ExpectEvents(0, 0, 0, 0, "a right release without a press");
            }
        }

        public static void RightClickIsIgnoredWhileTheLeftButtonIsDown()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                r.Press(80, 60);
                r.RightPress(80, 60);
                r.RightRelease();
                r.ExpectEvents(0, 0, 0, 0, "a right click during a left press");
                r.Release();
                r.ExpectEvents(1, 0, 0, 0, "the left release after it");
            }
        }

        public static void RightPressIsForgotten()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                r.RightPress(80, 60);
                SendMessage(r.Handle, 0x02A3, IntPtr.Zero, IntPtr.Zero);      // WM_MOUSELEAVE
                r.RightRelease();
                r.ExpectEvents(0, 0, 0, 0, "a right release after the pointer had left");
                r.RightPress(80, 60);
                r.RightRelease();
                r.ExpectEvents(0, 0, 1, 0, "the next right click");

                r.Reset();
                r.RightPress(80, 60);
                r.Press(80, 60);
                r.Release();
                r.RightRelease();
                r.ExpectEvents(1, 0, 0, 0, "a left click during a right press");
            }
        }

        // ---- Scaling

        public static void ScalingChangesSizeAndLimits()
        {
            foreach (int dpi in new[] { 120, 144, 192 })
                using (Rig r = new Rig())
                {
                    double s = dpi / 96.0;
                    int four = (int)(4 * s);
                    string at = " at scale " + s;
                    r.Show(ScreenState.SignIn);
                    r.SendDpi(dpi);
                    Check.Equal(s, r.W.Scale, "Scale after WM_DPICHANGED");
                    Check.Equal(Away, r.W.Position, "Position" + at);
                    r.SizeIsRight(Away);

                    r.ClickAt(new Point(112, 100), 0, 1, "the button's corner" + at);
                    r.ClickAt(new Point(112 + 1 / s, 100), 1, 0, "beside the button" + at);
                    r.Reset();
                    r.Press(80, 40);
                    r.MoveBy(four, 0);
                    r.Release();
                    r.ExpectEvents(1, 0, 0, 0, "4 units away" + at);
                    r.Reset();
                    r.Press(80, 40);
                    r.MoveBy(four + 1, 0);
                    Check.Equal(Away + new Vector(four + 1, 0), r.W.Position, "place just past 4 units" + at);
                    r.Release();
                    r.ExpectEvents(0, 0, 0, 1, "a drag" + at);
                }
        }

        public static void ScalingBackTo100Percent()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                r.SendDpi(144);
                RECT w = r.Window();
                Check.Equal(252, w.Right - w.Left, "width at 1.5");
                Check.Equal(192, w.Bottom - w.Top, "height at 1.5");
                r.SendDpi(96);
                Check.Equal(1.0, r.W.Scale, "Scale after going back to 96");
                Check.Equal(Away, r.W.Position, "Position after going back to 96");
                r.SizeIsRight(Away);
                r.Press(80, 60);
                r.MoveBy(5, 0);
                Check.Equal(Away + new Vector(5, 0), r.W.Position, "5 pixels is a drag again");
            }
        }

        public static void ScalingDuringADragKeepsTheGrabbedPoint()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                r.SendDpi(96);
                r.Press(100, 60);
                r.MoveBy(200, 100);
                Check.Equal(r.Pointer - new Vector(100, 60), r.W.Position, "place before the change");
                r.SendDpi(144);
                Check.Equal(r.Pointer - new Vector(150, 90), r.W.Position, "place just after the change");
                r.MoveBy(31, -17);
                Check.Equal(r.Pointer - new Vector(150, 90), r.W.Position, "place after the next move");
                r.ExpectEvents(0, 0, 0, 0, "a drag with a scaling change");
                r.Release();
                r.ExpectEvents(0, 0, 0, 1, "its release");
            }
        }

        public static void DragLimitUsesTheScaleAtThePress()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                r.SendDpi(96);
                r.Press(80, 60);
                r.SendDpi(144);
                r.MoveBy(5, 0);
                Check.Equal(r.Pointer - new Vector(120, 90), r.W.Position, "5 pixels, pressed at scale 1: a drag");
            }
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                r.SendDpi(144);
                r.Press(80, 60);
                r.SendDpi(96);
                r.MoveBy(5, 0);
                r.Release();
                r.ExpectEvents(1, 0, 0, 0, "5 pixels, pressed at scale 1.5");
            }
        }

        // Two screens that each push the window to the other would otherwise swing it back and forth.
        public static void OneScalingCorrectionForEachMove()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                r.SendDpi(96);
                r.Press(100, 60);
                r.MoveBy(200, 100);
                r.SendDpi(144);
                Point corrected = r.Pointer - new Vector(150, 90);
                Check.Equal(corrected, r.W.Position, "place after the first change");
                r.SendDpi(96);
                Check.Equal(corrected, r.W.Position, "place after a second change without a move");
                r.MoveBy(10, 10);
                Check.Equal(r.Pointer - new Vector(100, 60), r.W.Position, "place after the next move");
            }
        }

        // ---- Screens

        public static void ScreenChangesSettleIntoOneEvent()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                Point atEvent = new Point();
                Stopwatch sinceLast = new Stopwatch();
                long waited = 0;
                r.W.ScreensChanged += delegate { atEvent = r.W.Position; waited = sinceLast.ElapsedMilliseconds; };
                for (int i = 0; i < 3; i++)
                {
                    if (i > 0) Pump(300);
                    sinceLast.Restart();
                    r.SendDisplayChange();
                }
                Check.Equal(0, r.Screens, "ScreensChanged before the changes had settled");
                Check.True(WaitFor(() => r.Screens > 0, 2500), "no ScreensChanged after 2.5 seconds");
                Check.True(waited >= 450, "ScreensChanged came " + waited + " ms after the last change, not 500");
                r.InsideAWorkArea("a lost window after a screen change");
                Check.Equal(r.W.Position, atEvent, "Position when ScreensChanged was raised");
                Pump(700);
                Check.Equal(1, r.Screens, "ScreensChanged after three changes in a row");
                r.ExpectEvents(0, 0, 0, 0, "a screen change");
            }
        }

        public static void ScreenChangeWaitsForTheButton()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                r.Press(80, 60);
                r.SendDisplayChange();
                Pump(900);
                Check.Equal(0, r.Screens, "ScreensChanged while the button is down");
                Check.Equal(Away, r.W.Position, "place while the button is down");
                r.Release();
                r.ExpectEvents(1, 0, 0, 0, "the release");
                Check.True(WaitFor(() => r.Screens > 0, 2500), "no ScreensChanged after the release");
            }
        }

        // The middle of the picture is still on the screen, though its lower part is behind the taskbar.
        public static void ScreenChangeLeavesAVisibleWindowAlone()
        {
            using (Rig r = new Rig())
            {
                Rect main = MainWorkArea();
                Point place = new Point(main.Left + 300, main.Bottom - Math.Round(70 * r.W.Scale));
                r.W.Position = place;
                r.Show(ScreenState.Live);
                r.SendDisplayChange();
                Check.True(WaitFor(() => r.Screens > 0, 2500), "no ScreensChanged after 2.5 seconds");
                Check.Equal(place, r.W.Position, "place of a window that was still on a screen");
            }
        }

        public static void ScalingChangeAlsoRaisesScreensChanged()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                r.W.ScreensChanged += delegate { r.W.Position = Away; };       // what the app may do
                r.SendDpi(144);
                Check.Equal(0, r.Screens, "ScreensChanged at once");
                Check.True(WaitFor(() => r.Screens > 0, 2500), "no ScreensChanged after 2.5 seconds");
                Pump(100);
                Check.Equal(Away, r.W.Position, "the Position the app set in ScreensChanged");
                Check.Equal(1, r.Screens, "ScreensChanged after one scaling change");
                r.ExpectEvents(0, 0, 0, 0, "a scaling change");
            }
        }

        // ---- Dispose

        public static void DisposeLeavesNothing()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                IntPtr old = r.Handle;
                r.Press(80, 60);
                r.SendDisplayChange();
                r.W.Dispose();
                Check.Equal(IntPtr.Zero, r.W.Handle, "Handle after Dispose");
                Check.True(!IsWindow(old), "the window still exists after Dispose");
                r.W.Dispose();
                Pump(1200);                     // longer than the guard and the screen timer
                r.ExpectEvents(0, 0, 0, 0, "Dispose");
                Check.Equal(0, r.Screens, "ScreensChanged after Dispose");
                Check.Equal(0, r.Closes, "Closed after Dispose");
                int left = 0;
                EnumThreadWindows(GetCurrentThreadId(), delegate(IntPtr h, IntPtr p) { if (IsWindowVisible(h)) left++; return true; }, IntPtr.Zero);
                Check.Equal(0, left, "visible windows left after Dispose");
            }
        }

        public static void ClosedByAnother()
        {
            using (Rig r = new Rig())
            {
                r.Show(ScreenState.Live);
                IntPtr old = r.Handle;
                PostMessage(old, 0x0010, IntPtr.Zero, IntPtr.Zero);     // WM_CLOSE
                Check.True(WaitFor(() => r.Closes > 0, 2500), "no Closed after WM_CLOSE");
                Check.Equal(IntPtr.Zero, r.Handle, "Handle after Closed");
                Check.True(!IsWindow(old), "the window still exists after Closed");
                r.W.Dispose();
                Pump(100);
                Check.Equal(1, r.Closes, "Closed, with a Dispose after it");
                r.ExpectEvents(0, 0, 0, 0, "WM_CLOSE");
            }
        }

        // ---- One window, its events and a pretend mouse

        private sealed class Rig : IDisposable
        {
            public readonly WidgetWindow W;
            public int Clicks, SignIns, Moves, Screens, Closes;
            public readonly List<Point> Menus = new List<Point>();
            public Point MovedAt, Pointer;      // screen pixels
            public Vector FromPress;
            private readonly IntPtr oldContext;
            private int buttons;                // MK_LBUTTON 1, MK_RBUTTON 2

            public Rig() : this(true) { }

            public Rig(bool away)
            {
                oldContext = SetThreadDpiAwarenessContext(new IntPtr(-4));   // per-monitor aware, version 2
                try
                {
                    W = new WidgetWindow(new Border { Width = 160, Height = 120 }, SignInArea);
                    W.Clicked += delegate { Clicks++; };
                    W.SignInRequested += delegate { SignIns++; };
                    W.MenuRequested += delegate(Point p) { Menus.Add(p); };
                    W.Moved += delegate { Moves++; MovedAt = W.Position; };
                    W.ScreensChanged += delegate { Screens++; };
                    W.Closed += delegate { Closes++; };
                    if (away) W.Position = Away;
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            public IntPtr Handle { get { return W.Handle; } }

            public void Dispose()
            {
                try { if (W != null) W.Dispose(); }
                finally { if (oldContext != IntPtr.Zero) SetThreadDpiAwarenessContext(oldContext); }
            }

            public void Show(ScreenState state) { W.Show(new ScreenModel { State = state, HoverText = "" }); }

            public RECT Window()
            {
                RECT r;
                Check.True(GetWindowRect(Handle, out r), "GetWindowRect failed");
                return r;
            }

            // The mouse. Places in the picture are in units.
            public void Press(double x, double y) { Down(0x0201, 1, x, y); }
            public void PressAgain(double x, double y) { Down(0x0203, 1, x, y); }     // WM_LBUTTONDBLCLK
            public void RightPress(double x, double y) { Down(0x0204, 2, x, y); }
            public void Release() { buttons &= ~1; Send(0x0202); }
            public void ReleaseAt(double x, double y)       // beside the last move, without a move message
            {
                Pointer += new Vector(x, y);
                Release();
            }

            public void RightRelease() { buttons &= ~2; Send(0x0205); }

            private void Down(int message, int button, double x, double y)
            {
                RECT w = Window();
                double s = W.Scale;
                Pointer = new Point(w.Left + Math.Round((4 + x) * s), w.Top + Math.Round((4 + y) * s));
                FromPress = new Vector();
                buttons |= button;
                Send(message);
            }

            public void MoveBy(double x, double y)
            {
                Pointer += new Vector(x, y);
                FromPress += new Vector(x, y);
                Send(0x0200);
            }

            // In hops, because a message holds only 16 bits for each axis.
            public void MoveTo(Point target)
            {
                while (Pointer != target)
                {
                    Vector left = target - Pointer;
                    MoveBy(Math.Max(-20000, Math.Min(20000, left.X)), Math.Max(-20000, Math.Min(20000, left.Y)));
                }
            }

            private void Send(int message)
            {
                RECT w = Window();
                SendMessage(Handle, message, new IntPtr(buttons), Pack((int)Pointer.X - w.Left, (int)Pointer.Y - w.Top));
            }

            public void ClickAt(Point p, int clicks, int signIns, string what)
            {
                Reset();
                Press(p.X, p.Y);
                Release();
                ExpectEvents(clicks, signIns, 0, 0, what);
            }

            public void SendDisplayChange() { SendMessage(Handle, 0x007E, new IntPtr(32), Pack(1920, 1080)); }

            // Like Windows: the suggested rectangle keeps the window's corner, not the picture's.
            public void SendDpi(int dpi)
            {
                RECT r = Window();
                r.Right = r.Left + (int)Math.Ceiling(168 * dpi / 96.0);
                r.Bottom = r.Top + (int)Math.Ceiling(128 * dpi / 96.0);
                IntPtr memory = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(RECT)));
                try
                {
                    Marshal.StructureToPtr(r, memory, false);
                    SendMessage(Handle, 0x02E0, Pack(dpi, dpi), memory);
                }
                finally { Marshal.FreeHGlobal(memory); }
            }

            public void Reset()
            {
                Clicks = SignIns = Moves = 0;
                Menus.Clear();
            }

            public void ExpectEvents(int clicks, int signIns, int menus, int moves, string what)
            {
                Check.Equal(string.Format("Clicked {0}, SignInRequested {1}, MenuRequested {2}, Moved {3}", clicks, signIns, menus, moves),
                    string.Format("Clicked {0}, SignInRequested {1}, MenuRequested {2}, Moved {3}", Clicks, SignIns, Menus.Count, Moves),
                    "events after " + what);
            }

            public void SizeIsRight(Point position)
            {
                double s = W.Scale;
                RECT w = Window();
                string at = " with the picture at " + position + ", scale " + s;
                Check.Equal((int)Math.Ceiling(168 * s), w.Right - w.Left, "window width" + at);
                Check.Equal((int)Math.Ceiling(128 * s), w.Bottom - w.Top, "window height" + at);
                Check.Equal((int)(position.X - Math.Round(4 * s)), w.Left, "window left" + at);
                Check.Equal((int)(position.Y - Math.Round(4 * s)), w.Top, "window top" + at);
            }

            public void InsideAWorkArea(string what)
            {
                Rect picture = new Rect(W.Position, new Size(160 * W.Scale, 120 * W.Scale));
                foreach (Rect area in WorkAreas())
                    if (area.Contains(picture)) return;
                throw new Exception(what + ": the picture " + picture + " is not fully inside a work area");
            }

            public void NotInFront(string what)
            {
                Check.True(GetForegroundWindow() != Handle, "the widget is the foreground window after " + what);
            }

            // Waits a little, because another program may open a window at this moment.
            public void OnTheDesktop(string what)
            {
                if (!WaitFor(() => NextVisibleBelow(Handle) == Desktop(), 3000))
                    throw new Exception("the next visible window below is not the desktop " + what + ". In between: " + Between(Handle));
                NotInFront("placing it " + what);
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

        private static bool NoDesktop(string test)
        {
            if (GetShellWindow() != IntPtr.Zero && Desktop() != IntPtr.Zero) return false;
            Console.WriteLine("SKIPPED {0}: no desktop window here", test);
            return true;
        }

        private static IntPtr Desktop()
        {
            IntPtr shell = GetShellWindow();
            if (shell != IntPtr.Zero && FindWindowEx(shell, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) return shell;
            IntPtr worker = IntPtr.Zero;
            while ((worker = FindWindowEx(IntPtr.Zero, worker, "WorkerW", null)) != IntPtr.Zero)
                if (IsWindowVisible(worker) && FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) return worker;
            return IntPtr.Zero;
        }

        private static IntPtr NextVisibleBelow(IntPtr h)
        {
            do { h = GetWindow(h, 2); } while (h != IntPtr.Zero && !IsWindowVisible(h));
            return h;
        }

        // Class names only: a title could show what the owner is doing.
        private static string Between(IntPtr h)
        {
            StringBuilder all = new StringBuilder();
            IntPtr desktop = Desktop();
            while ((h = NextVisibleBelow(h)) != IntPtr.Zero)
            {
                if (h == desktop) return all.ToString();
                StringBuilder name = new StringBuilder(256);
                GetClassName(h, name, name.Capacity);
                all.Append('[').Append(name).Append("] ");
            }
            return all + "and the desktop is not below at all";
        }

        private static bool IsTopmost(IntPtr h) { return (GetWindowLongPtr(h, -20).ToInt64() & 8) != 0; }

        private static void Restack(IntPtr h, IntPtr after) { SetWindowPos(h, after, 0, 0, 0, 0, 0x0013); }   // no size, move or focus

        private static Rect MainWorkArea()
        {
            IntPtr old = SetThreadDpiAwarenessContext(new IntPtr(-4));
            try { return WorkArea(MonitorFromPoint(new POINT(), 1)); }
            finally { if (old != IntPtr.Zero) SetThreadDpiAwarenessContext(old); }
        }

        private static List<Rect> WorkAreas()
        {
            List<Rect> all = new List<Rect>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero,
                delegate(IntPtr m, IntPtr dc, IntPtr r, IntPtr p) { all.Add(WorkArea(m)); return true; }, IntPtr.Zero);
            return all;
        }

        private static Rect WorkArea(IntPtr monitor)
        {
            RECT w = Info(monitor).Work;
            return new Rect(w.Left, w.Top, w.Right - w.Left, w.Bottom - w.Top);
        }

        private static MONITORINFO Info(IntPtr monitor)
        {
            MONITORINFO info = new MONITORINFO();
            info.Size = Marshal.SizeOf(typeof(MONITORINFO));
            Check.True(GetMonitorInfo(monitor, ref info), "GetMonitorInfo failed");
            return info;
        }

        // ---- Windows

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO { public int Size; public RECT Monitor; public RECT Work; public uint Flags; }

        private delegate bool WindowCallback(IntPtr h, IntPtr p);
        private delegate bool MonitorCallback(IntPtr m, IntPtr dc, IntPtr r, IntPtr p);

        [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr h, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool PostMessage(IntPtr h, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder name, int size);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int index);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, uint which);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int how);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string type, string title);
        [DllImport("user32.dll")] private static extern IntPtr GetCapture();
        [DllImport("user32.dll")] private static extern IntPtr SetCapture(IntPtr h);
        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT p, uint otherwise);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO info);
        [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorCallback call, IntPtr p);
        [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint thread, WindowCallback call, IntPtr p);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    }
}
