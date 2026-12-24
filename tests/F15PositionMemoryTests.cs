// F15 Position memory: a remembered place for each set of screens, never off screen.
// All screens here are made up. Positions are real pixels, the picture is 160 x 120 units.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows;

namespace Campfire.Tests
{
    public static class F15PositionMemoryTests
    {
        private static readonly Size Widget = new Size(160, 120);

        private static ScreenArea Screen(double x, double y, double w, double h, double scale, bool main)
        {
            // taskbar below, 48 units high
            return Screen(new Rect(x, y, w, h), new Rect(x, y, w, h - 48 * scale), scale, main);
        }

        private static ScreenArea Screen(Rect bounds, Rect work, double scale, bool main)
        {
            ScreenArea s = new ScreenArea();
            s.Bounds = bounds;
            s.WorkArea = work;
            s.Scale = scale;
            s.IsMain = main;
            return s;
        }

        private static IList<ScreenArea> Set(params ScreenArea[] screens)
        {
            return new List<ScreenArea>(screens);
        }

        private static ScreenArea Laptop() { return Screen(0, 0, 2880, 1800, 2, true); }
        private static ScreenArea LeftMonitor() { return Screen(-1920, 0, 1920, 1080, 1, false); }
        private static ScreenArea Full(double x, double y, double w, double h, bool main) { return Screen(x, y, w, h, 1, main); }

        private static Point Place(Settings settings, IList<ScreenArea> screens)
        {
            return PositionMemory.Place(settings, screens, Widget);
        }

        // Remembers a place in fresh settings and returns where the widget then goes.
        private static Point Moved(IList<ScreenArea> screens, double x, double y)
        {
            Settings s = new Settings();
            PositionMemory.Remember(s, screens, new Point(x, y));
            return Place(s, screens);
        }

        private static void At(double x, double y, Point actual, string what)
        {
            Check.Equal(new Point(x, y), actual, what);
        }

        public static void FirstStartIsTopRightOfTheLaptop()
        {
            At(2880 - 184 * 2, 48, Place(new Settings(), Set(Laptop())), "first start");
        }

        public static void FirstStartUsesTheMainScreenWhereverItIsInTheList()
        {
            At(2880 - 368, 48, Place(new Settings(), Set(LeftMonitor(), Laptop())), "laptop is main");
            IList<ScreenArea> monitorMain = Set(Screen(0, 0, 2880, 1800, 2, false), Screen(-1920, 0, 1920, 1080, 1, true));
            At(-184, 24, Place(new Settings(), monitorMain), "monitor is main");
        }

        public static void NoScreenMarkedMainMeansTheFirst()
        {
            At(-184, 24, Place(new Settings(), Set(LeftMonitor(), Screen(0, 0, 2880, 1800, 2, false))), "first screen");
        }

        public static void KeyNamesTheSetOfScreens()
        {
            string both = PositionMemory.Key(Set(Laptop(), LeftMonitor()));
            Check.Equal(both, PositionMemory.Key(Set(LeftMonitor(), Laptop())), "order does not matter");
            Check.True(both != PositionMemory.Key(Set(Laptop())), "screen removed");
            Check.True(both != PositionMemory.Key(Set(Laptop(), LeftMonitor(), Full(2880, 0, 800, 600, false))), "screen added");
            Check.True(both != PositionMemory.Key(Set(Laptop(), Full(2880, 0, 1920, 1080, false))), "screen moved sideways");
            Check.True(both != PositionMemory.Key(Set(Laptop(), Full(-1920, 100, 1920, 1080, false))), "screen moved down");
            Check.True(both != PositionMemory.Key(Set(Laptop(), Full(-1920, 0, 1600, 1080, false))), "other width");
            Check.True(both != PositionMemory.Key(Set(Laptop(), Full(-1920, 0, 1920, 1200, false))), "other height");
            IList<ScreenArea> swapped = Set(Screen(0, 0, 2880, 1800, 2, false), Screen(-1920, 0, 1920, 1080, 1, true));
            Check.True(both != PositionMemory.Key(swapped), "other main screen");
        }

        public static void KeyIgnoresWorkAreaAndScale()
        {
            ScreenArea changed = Screen(new Rect(0, 0, 2880, 1800), new Rect(0, 90, 2880, 1710), 1.5, true);
            ScreenArea other = Screen(new Rect(-1920, 0, 1920, 1080), new Rect(-1824, 0, 1824, 1080), 1.25, false);
            Check.Equal(PositionMemory.Key(Set(Laptop(), LeftMonitor())), PositionMemory.Key(Set(changed, other)), "key");
        }

        public static void KeyUsesTheInvariantCulture()
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            string usual = PositionMemory.Key(Set(Laptop(), LeftMonitor()));
            try
            {
                CultureInfo odd = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                odd.NumberFormat.NegativeSign = "~";
                odd.NumberFormat.NumberDecimalSeparator = ";";
                Thread.CurrentThread.CurrentCulture = odd;
                Check.Equal(usual, PositionMemory.Key(Set(Laptop(), LeftMonitor())), "key under another culture");
            }
            finally { Thread.CurrentThread.CurrentCulture = before; }
        }

        public static void EachSetOfScreensHasItsOwnPlace()
        {
            Settings s = new Settings();
            IList<ScreenArea> alone = Set(Laptop());
            IList<ScreenArea> both = Set(Laptop(), LeftMonitor());
            PositionMemory.Remember(s, alone, new Point(100, 200));
            PositionMemory.Remember(s, both, new Point(-1700, 300));
            Check.Equal(2, s.Places.Count, "two places");
            Check.Equal(new Point(100, 200), s.Places[PositionMemory.Key(alone)], "stored under the key");
            At(100, 200, Place(s, alone), "laptop only");
            At(-1700, 300, Place(s, both), "with the monitor");
            PositionMemory.Remember(s, alone, new Point(400, 500));
            At(400, 500, Place(s, alone), "replaced");
            At(-1700, 300, Place(s, both), "other set untouched");
            PositionMemory.Forget(s, alone);
            Check.Equal(1, s.Places.Count, "one place left");
            At(2880 - 368, 48, Place(s, alone), "forgotten: back to the start place");
            At(-1700, 300, Place(s, both), "other set not forgotten");
            PositionMemory.Forget(s, alone);
            Check.Equal(1, s.Places.Count, "forgetting twice");
        }

        public static void UnpluggedAndPluggedInAgain()
        {
            Settings s = new Settings();
            IList<ScreenArea> alone = Set(Laptop());
            IList<ScreenArea> both = Set(Laptop(), LeftMonitor());
            PositionMemory.Remember(s, both, new Point(-1700, 300));
            At(2880 - 368, 48, Place(s, alone), "unplugged, nothing remembered for the laptop");
            PositionMemory.Remember(s, alone, new Point(600, 700));
            At(600, 700, Place(s, alone), "unplugged");
            At(-1700, 300, Place(s, both), "plugged in again");
        }

        public static void ScalingChangedAtTheSameResolution()
        {
            IList<ScreenArea> at200 = Set(Laptop());
            IList<ScreenArea> at150 = Set(Screen(0, 0, 2880, 1800, 1.5, true));
            Settings s = new Settings();
            PositionMemory.Remember(s, at200, new Point(2500, 100));
            At(2500, 100, Place(s, at150), "200% to 150%, still inside");
            PositionMemory.Remember(s, at150, new Point(2640, 1500));
            At(2880 - 320, 1704 - 240, Place(s, at200), "150% to 200%, pushed back in");
            At(2880 - 276, 36, Place(new Settings(), at150), "start place at 150%");
        }

        public static void TaskbarAtTheTopOrTheSide()
        {
            Rect all = new Rect(0, 0, 2880, 1800);
            IList<ScreenArea> top = Set(Screen(all, new Rect(0, 96, 2880, 1704), 2, true));
            IList<ScreenArea> left = Set(Screen(all, new Rect(96, 0, 2784, 1800), 2, true));
            IList<ScreenArea> right = Set(Screen(all, new Rect(0, 0, 2784, 1800), 2, true));
            At(100, 96, Moved(top, 100, 0), "under a top taskbar");
            At(96, 500, Moved(left, 0, 500), "beside a left taskbar");
            At(2784 - 320, 500, Moved(right, 2600, 500), "beside a right taskbar");
            At(2880 - 368, 96 + 48, Place(new Settings(), top), "start, taskbar top");
            At(2880 - 368, 48, Place(new Settings(), left), "start, taskbar left");
            At(2784 - 368, 48, Place(new Settings(), right), "start, taskbar right");
        }

        public static void HalfOverTheEdgeGoesToTheScreenWithTheCentre()
        {
            IList<ScreenArea> two = Set(Full(0, 0, 1920, 1080, true), Full(1920, 0, 1920, 1080, false));
            At(1760, 300, Moved(two, 1820, 300), "centre on the first");
            At(1920, 300, Moved(two, 1860, 300), "centre on the second");
        }

        public static void CentreUsesTheScaleOfThatScreen()
        {
            IList<ScreenArea> two = Set(Screen(0, 0, 1920, 1200, 2, true), Full(1920, 0, 1920, 1080, false));
            At(1600, 300, Moved(two, 1700, 300), "centre at 200% still on the first");
            At(1920, 300, Moved(two, 1850, 300), "centre at 100% on the second");
        }

        public static void ScreensOfDifferentHeightsWithAGap()
        {
            IList<ScreenArea> two = Set(Full(0, 0, 1920, 1080, true), Full(2200, 300, 1280, 720, false));
            At(2200, 500, Moved(two, 2050, 500), "gap, nearer the second");
            At(1760, 500, Moved(two, 1930, 500), "gap, nearer the first");
            At(500, 1032 - 120, Moved(two, 500, 2000), "far below the first");
            At(3480 - 160, 972 - 120, Moved(two, 9000, 9000), "far away");
            At(0, 0, Moved(two, -5000, -5000), "far above and left");
            At(2300, 300, Moved(two, 2300, 100), "above the lower screen");
        }

        public static void BadNumbersCountAsNoPlace()
        {
            foreach (Point bad in new[] { new Point(double.NaN, 10), new Point(10, double.NaN),
                new Point(double.PositiveInfinity, 10), new Point(10, double.NegativeInfinity) })
            {
                Settings s = new Settings();
                s.Places[PositionMemory.Key(Set(Laptop()))] = bad;
                At(2880 - 368, 48, Place(s, Set(Laptop())), "stored " + bad);
            }
        }

        public static void MissingDictionary()
        {
            Settings s = new Settings();
            s.Places = null;
            At(2880 - 368, 48, Place(s, Set(Laptop())), "no dictionary");
            Check.True(s.Places == null, "Place changes nothing");
            PositionMemory.Remember(s, Set(Laptop()), new Point(100, 200));
            Check.True(s.Places != null, "Remember makes one");
            At(100, 200, Place(s, Set(Laptop())), "remembered");
        }

        public static void NoScreens()
        {
            Settings s = new Settings();
            IList<ScreenArea> none = Set();
            At(0, 0, Place(s, none), "empty list");
            At(0, 0, Place(s, null), "null list");
            PositionMemory.Remember(s, none, new Point(5, 6));
            PositionMemory.Remember(s, null, new Point(5, 6));
            Check.Equal(0, s.Places.Count, "nothing remembered");
            s.Places[PositionMemory.Key(none)] = new Point(-700, 80);
            At(-700, 80, Place(s, none), "remembered place kept");
            PositionMemory.Forget(s, none);
            PositionMemory.Forget(s, null);
            Check.Equal(1, s.Places.Count, "nothing forgotten");
        }

        public static void NullScreensAreSkipped()
        {
            IList<ScreenArea> holes = Set(null, Laptop(), null);
            At(2880 - 368, 48, Place(new Settings(), holes), "start place");
            At(100, 200, Moved(holes, 100, 200), "remembered");
            Check.Equal(PositionMemory.Key(Set(Laptop())), PositionMemory.Key(holes), "key");
            At(0, 0, Place(new Settings(), Set((ScreenArea)null)), "only null screens");
        }

        public static void ScaleNotAboveZeroCountsAsOne()
        {
            foreach (double scale in new[] { 0, -2, double.NaN })
            {
                ScreenArea s = Screen(new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1032), scale, true);
                At(1920 - 184, 24, Place(new Settings(), Set(s)), "start, scale " + scale);
                At(1760, 912, Moved(Set(s), 5000, 5000), "clamp, scale " + scale);
            }
        }

        public static void PictureLargerThanTheWorkAreaGoesToItsTopLeft()
        {
            IList<ScreenArea> tiny = Set(Screen(new Rect(-100, -50, 100, 100), new Rect(-100, -40, 100, 90), 1, true));
            At(-100, -40, Place(new Settings(), tiny), "start place");
            At(-100, -40, Moved(tiny, 30, 70), "remembered place");
        }

        public static void ResultsAreWholePixels()
        {
            IList<ScreenArea> odd = Set(Screen(0, 0, 2000, 1200, 1.333, true));
            foreach (Point p in new[] { Place(new Settings(), odd), Moved(odd, 100.4, 200.6), Moved(odd, 5000.5, 5000.5) })
            {
                Check.True(p.X == Math.Floor(p.X) && p.Y == Math.Floor(p.Y), "not whole: " + p);
                Check.True(p.X >= 0 && p.Y >= 0 && p.X + 160 * 1.333 < 2001 && p.Y + 120 * 1.333 <= odd[0].WorkArea.Bottom + 1,
                    "outside: " + p);
            }
        }

        public static void PlaceChangesNothing()
        {
            Settings s = new Settings();
            IList<ScreenArea> screens = Set(LeftMonitor(), null, Screen(0, 0, 2880, 1800, 0, true));
            string key = PositionMemory.Key(screens);
            s.Places[key] = new Point(9000.5, 9000.5);
            ScreenArea last = screens[2];
            Rect bounds = last.Bounds, work = last.WorkArea;
            Place(s, screens);
            Check.Equal(1, s.Places.Count, "places");
            Check.Equal(new Point(9000.5, 9000.5), s.Places[key], "stored place");
            Check.True(screens.Count == 3 && screens[1] == null && screens[2] == last, "list");
            Check.True(last.Bounds == bounds && last.WorkArea == work && last.Scale == 0 && last.IsMain, "screen");
        }

        public static void ManyPlacesAlwaysEndUpInsideOneWorkArea()
        {
            IList<ScreenArea>[] sets =
            {
                Set(Laptop()),
                Set(Laptop(), LeftMonitor()),
                Set(Full(0, 0, 1920, 1080, true), Full(2200, 300, 1280, 720, false)),
                Set(Screen(0, 0, 1920, 1200, 1.25, true), Screen(300, -1440, 2560, 1440, 1.5, false),
                    Screen(new Rect(1920, 200, 1080, 1920), new Rect(1968, 200, 1032, 1920), 1, false))
            };
            Random random = new Random(15);
            foreach (IList<ScreenArea> screens in sets)
            {
                for (int i = 0; i < 1000; i++)
                {
                    Point from = new Point(random.Next(-4000, 5000), random.Next(-2500, 3000));
                    Point to = Moved(screens, from.X, from.Y);
                    Check.True(screens.Any(a => Inside(a, to)), "place " + from + " gave " + to + ", not inside a work area");
                    // Unchanged when inside, unless another screen (at its own scale) also claims the centre.
                    ScreenArea home = screens.FirstOrDefault(a => Inside(a, from));
                    if (home != null && !screens.Any(o => o != home && o.Bounds.Contains(Centre(o, from))))
                        Check.Equal(from, to, "a place already inside");
                }
                // Random places rarely hit the edges, so try each work area's corners too.
                foreach (ScreenArea a in screens)
                {
                    double right = a.WorkArea.Right - 160 * a.Scale, bottom = a.WorkArea.Bottom - 120 * a.Scale;
                    foreach (Point corner in new[] { a.WorkArea.TopLeft, new Point(right, a.WorkArea.Top),
                        new Point(a.WorkArea.Left, bottom), new Point(right, bottom) })
                    {
                        if (!screens.Any(o => o != a && o.Bounds.Contains(Centre(o, corner))))
                            Check.Equal(corner, Moved(screens, corner.X, corner.Y), "a corner of a work area");
                    }
                }
            }
        }

        private static bool Inside(ScreenArea a, Point p)
        {
            return a.WorkArea.Contains(new Rect(p.X, p.Y, 160 * a.Scale, 120 * a.Scale));
        }

        private static Point Centre(ScreenArea a, Point p)
        {
            return new Point(p.X + 80 * a.Scale, p.Y + 60 * a.Scale);
        }

        public static void CurrentScreensAreSensible()
        {
            IList<ScreenArea> screens = PositionMemory.CurrentScreens();
            Check.True(screens != null && screens.Count >= 1, "at least one screen");
            Check.Equal(1, screens.Count(a => a.IsMain), "main screens");
            foreach (ScreenArea a in screens)
            {
                Check.True(a.Bounds.Width >= 200 && a.Bounds.Width <= 40000 && a.Bounds.Height >= 200 && a.Bounds.Height <= 40000, "bounds size");
                Check.True(a.WorkArea.Width > 0 && a.WorkArea.Height > 0 && a.Bounds.Contains(a.WorkArea), "work area inside bounds");
                Check.True(a.Scale >= 0.5 && a.Scale <= 10, "scale");
            }
        }
    }
}
