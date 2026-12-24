using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;

namespace Campfire
{
    // Everything here is in real pixels on the whole desktop, except widget sizes, which are in units of Scale pixels.
    public sealed class ScreenArea
    {
        public Rect Bounds;
        public Rect WorkArea;
        public double Scale = 1;
        public bool IsMain;
    }

    public static class PositionMemory
    {
        private const double Margin = 24;   // units, from the top and right edges on a first start

        public static Point Place(Settings settings, IList<ScreenArea> screens, Size widget)
        {
            List<ScreenArea> known = Known(screens);
            Point saved = new Point();
            bool remembered = settings.Places != null
                && settings.Places.TryGetValue(Key(known), out saved) && IsReal(saved);

            if (known.Count == 0)
                return remembered ? new Point(Math.Round(saved.X), Math.Round(saved.Y)) : new Point(0, 0);

            if (!remembered)
            {
                ScreenArea main = known.Find(delegate(ScreenArea s) { return s.IsMain; }) ?? known[0];
                double scale = ScaleOf(main);
                var corner = new Point(main.WorkArea.Right - (widget.Width + Margin) * scale,
                                       main.WorkArea.Top + Margin * scale);
                return Inside(main, corner, widget);
            }

            // The screen under the picture's centre, else the nearest; a tie goes to the smaller move.
            Point best = saved;
            double bestAway = double.MaxValue, bestMove = double.MaxValue;
            foreach (ScreenArea screen in known)
            {
                double half = ScaleOf(screen) / 2;
                double away = Distance(screen.Bounds, saved.X + widget.Width * half, saved.Y + widget.Height * half);
                Point moved = Inside(screen, saved, widget);
                double move = (moved - saved).Length;
                if (away < bestAway || (away == bestAway && move < bestMove))
                {
                    best = moved;
                    bestAway = away;
                    bestMove = move;
                }
            }
            return best;
        }

        public static void Remember(Settings settings, IList<ScreenArea> screens, Point place)
        {
            List<ScreenArea> known = Known(screens);
            if (known.Count == 0 || !IsReal(place)) return;
            if (settings.Places == null) settings.Places = new Dictionary<string, Point>();
            settings.Places[Key(known)] = place;
        }

        public static void Forget(Settings settings, IList<ScreenArea> screens)
        {
            List<ScreenArea> known = Known(screens);
            if (known.Count > 0 && settings.Places != null) settings.Places.Remove(Key(known));
        }

        public static string Key(IList<ScreenArea> screens)
        {
            var parts = new List<string>();
            foreach (ScreenArea s in Known(screens))
                parts.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3}{4}",
                    s.Bounds.X, s.Bounds.Y, s.Bounds.Width, s.Bounds.Height, s.IsMain ? ",main" : ""));
            parts.Sort(StringComparer.Ordinal);
            return string.Join(";", parts.ToArray());
        }

        public static IList<ScreenArea> CurrentScreens()
        {
            return Windows.Screens();
        }

        private static List<ScreenArea> Known(IList<ScreenArea> screens)
        {
            var known = new List<ScreenArea>();
            if (screens != null)
                foreach (ScreenArea screen in screens)
                    if (screen != null) known.Add(screen);
            return known;
        }

        private static bool IsReal(Point p)
        {
            return !double.IsNaN(p.X) && !double.IsInfinity(p.X) && !double.IsNaN(p.Y) && !double.IsInfinity(p.Y);
        }

        private static double ScaleOf(ScreenArea screen)
        {
            return screen.Scale > 0 ? screen.Scale : 1;
        }

        // The nearest whole-pixel place with the whole picture in the work area; its top left if it can't fit.
        private static Point Inside(ScreenArea screen, Point place, Size widget)
        {
            Rect area = screen.WorkArea;
            double scale = ScaleOf(screen);
            double x = Math.Min(Math.Round(place.X), Math.Floor(area.Right - widget.Width * scale));
            double y = Math.Min(Math.Round(place.Y), Math.Floor(area.Bottom - widget.Height * scale));
            return new Point(Math.Max(area.Left, x), Math.Max(area.Top, y));
        }

        private static double Distance(Rect area, double x, double y)
        {
            double dx = Math.Max(0, Math.Max(area.Left - x, x - area.Right));
            double dy = Math.Max(0, Math.Max(area.Top - y, y - area.Bottom));
            return Math.Sqrt(dx * dx + dy * dy);
        }

        private static class Windows
        {
            private const uint NearestMonitor = 2;
            private const int EffectiveDpi = 0;

            [DllImport("user32.dll")]
            private static extern IntPtr MonitorFromPoint(System.Drawing.Point point, uint flags);

            [DllImport("shcore.dll")]
            private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

            public static IList<ScreenArea> Screens()
            {
                var screens = new List<ScreenArea>();
                foreach (System.Windows.Forms.Screen screen in System.Windows.Forms.Screen.AllScreens)
                {
                    try
                    {
                        System.Drawing.Rectangle all = screen.Bounds, work = screen.WorkingArea;
                        if (all.Width <= 0 || all.Height <= 0) continue;
                        screens.Add(new ScreenArea
                        {
                            Bounds = new Rect(all.X, all.Y, all.Width, all.Height),
                            WorkArea = new Rect(work.X, work.Y, work.Width, work.Height),
                            Scale = ScaleAt(new System.Drawing.Point(all.X + all.Width / 2, all.Y + all.Height / 2)),
                            IsMain = screen.Primary
                        });
                    }
                    catch (System.ComponentModel.Win32Exception) { }   // unplugged while being asked
                }
                return screens;
            }

            private static double ScaleAt(System.Drawing.Point point)
            {
                uint x, y;
                int failed = GetDpiForMonitor(MonitorFromPoint(point, NearestMonitor), EffectiveDpi, out x, out y);
                return failed == 0 && x > 0 ? x / 96.0 : 1;
            }
        }
    }
}
