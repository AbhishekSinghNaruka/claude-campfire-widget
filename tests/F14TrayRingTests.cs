// Tests for the taskbar ring (F14). The pictures come from TrayRing.Draw; the few tests that need
// the real icon show it briefly, find the NotifyIcon by its type and always dispose it.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Campfire.Tests
{
    public static class F14TrayRingTests
    {
        private static readonly int[] Sizes = { 16, 20, 24, 32 };
        private static readonly Tone[] Tones = { Tone.White, Tone.Amber, Tone.Red };
        private const int Solid = 163;          // above: the arc; below: the faint track (about 71)

        // ---- The picture ----

        public static void ArcStartsAtTheTopRunsClockwiseAndIsAsLongAsWhatIsLeft()
        {
            foreach (int size in Sizes)
                foreach (int left in new[] { 100, 75, 50, 25, 10, 0 })
                    using (Bitmap picture = TrayRing.Draw(size, left, Tone.White, true))
                    {
                        Check.Equal(size, picture.Width, "width");
                        Check.Equal(size, picture.Height, "height");
                        double radius = size / 2.0 - 1 - size / 10.0;       // middle of the band
                        double margin = 1.2 / radius * 180 / Math.PI;       // a little over one pixel
                        double end = left * 3.6;
                        for (int a = 0; a < 360; a++)
                        {
                            double alpha = AlphaAt(picture, radius, a);
                            string at = "size " + size + ", " + left + "% left, " + a + " degrees, alpha " + (int)alpha;
                            if (left == 100 || (left > 0 && a > margin && a < end - margin))
                                Check.True(alpha > Solid, at + ": the arc should be here");
                            else if (left == 0 || (a > end + margin && a < 360 - margin))
                                Check.True(alpha > 30 && alpha < 110, at + ": only the track should be here");
                        }
                    }
        }

        public static void OnePercentShowsAShortBitOfArcAtTheTop()
        {
            foreach (int size in Sizes)
                using (Bitmap picture = TrayRing.Draw(size, 1, Tone.White, true))
                {
                    int solid = 0;
                    for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++)
                        {
                            if (picture.GetPixel(x, y).A <= 150) continue;
                            solid++;
                            Check.True(y < size / 2 && Math.Abs(x + 0.5 - size / 2.0) <= size / 4.0,
                                "size " + size + ": 1% arc away from the top at " + x + "," + y);
                        }
                    Check.True(solid >= 1, "size " + size + ": 1% left shows nothing");
                    Check.True(solid <= size, "size " + size + ": 1% left shows " + solid + " solid pixels");
                }
        }

        public static void ColoursFollowTheTone()
        {
            Color[] wanted = { Color.FromArgb(255, 255, 255), Color.FromArgb(0xff, 0xcb, 0x52), Color.FromArgb(0xff, 0x92, 0x88) };
            foreach (int size in Sizes)
                for (int i = 0; i < Tones.Length; i++)
                    using (Bitmap picture = TrayRing.Draw(size, 100, Tones[i], true))
                        CheckColour(picture, wanted[i], Tones[i] + " at " + size);
        }

        public static void ArcIsGreyWhenNotLive()
        {
            foreach (int size in Sizes)
                foreach (Tone tone in Tones)
                    using (Bitmap picture = TrayRing.Draw(size, 100, tone, false))
                        CheckColour(picture, Color.FromArgb(150, 150, 150), "not live, " + tone + " at " + size);
        }

        public static void TrackIsFaintWhite()
        {
            foreach (int size in Sizes)
                using (Bitmap picture = TrayRing.Draw(size, 0, Tone.Red, true))
                {
                    int most = 0;
                    for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++)
                        {
                            Color c = picture.GetPixel(x, y);
                            most = Math.Max(most, c.A);
                            if (c.A > 50)
                                Check.True(c.R > 240 && c.G > 240 && c.B > 240, "track is not white at " + size + ": " + c);
                        }
                    Check.True(most >= 64 && most <= 80, "track opacity at " + size + " should be 28% (71), got " + most);
                }
        }

        public static void CornersCentreAndOuterPixelAreClearAndEdgesSmooth()
        {
            foreach (int size in Sizes)
                foreach (int left in new[] { 100, 37, 0 })
                    using (Bitmap picture = TrayRing.Draw(size, left, Tone.Amber, true))
                    {
                        bool smooth = false;
                        for (int y = 0; y < size; y++)
                            for (int x = 0; x < size; x++)
                            {
                                int a = picture.GetPixel(x, y).A;
                                double dx = x + 0.5 - size / 2.0, dy = y + 0.5 - size / 2.0;
                                double far = Math.Sqrt(dx * dx + dy * dy);
                                string at = "size " + size + ", pixel " + x + "," + y + ", alpha " + a;
                                if (x == 0 || y == 0 || x == size - 1 || y == size - 1)
                                    Check.True(a <= 64, at + ": the outer pixel should be clear");
                                if (far < size * 0.16) Check.Equal(0, a, at + ": centre");
                                if (far > size / 2.0 + 0.5) Check.Equal(0, a, at + ": corner");
                                int full = left == 0 ? 71 : 255;
                                if (a > 8 && a < full - 12) smooth = true;
                            }
                        Check.True(smooth, "edges are not smoothed at " + size + ", " + left + "%");
                    }
        }

        // ---- The hover text ----

        public static void TipWhenLiveHasBothLimits()
        {
            Check.Equal("5-hour 51% left\nWeekly 16% left", Tip(Model(ScreenState.Live, 51, 16, null)), "live");
            Check.Equal("5-hour 100% left\nWeekly 0% left", Tip(Model(ScreenState.Live, 100, 0, null)), "live, ends");
        }

        public static void TipWhenFadedStartsWithThePlate()
        {
            foreach (string plate in new[] { "From 4:51 PM", "From 16:51", "From 12:05 AM", "From 00:05", "Reset due, checking" })
            {
                string tip = Tip(Model(ScreenState.Faded, 100, 100, plate));
                Check.Equal(plate + "\n5-hour 100% left\nWeekly 100% left", tip, "faded");
                Check.True(tip.Length <= 63, "too long: " + tip.Length);
            }
        }

        public static void TipForSignInAndErrorHasNoNumbers()
        {
            Check.Equal("Claude Campfire\nSign in", Tip(Model(ScreenState.SignIn, 51, 16, "Sign in")), "sign in");
            foreach (string plate in new[] { "Checking", "No internet", "Can't update", "Claude Code not found", "Claude Code too old", "Report changed" })
                Check.Equal("Claude Campfire\n" + plate, Tip(Model(ScreenState.Error, 51, 16, plate)), "error");
        }

        public static void TipWithAMissingLimitIsLikeAnError()
        {
            foreach (ScreenState state in new[] { ScreenState.Live, ScreenState.Faded })
                for (int which = 0; which < 2; which++)
                {
                    ScreenModel model = Model(state, 51, 16, "From 16:51");
                    if (which == 0) model.FiveHour = null; else model.Weekly = null;
                    Check.Equal("Claude Campfire\nFrom 16:51", Tip(model), "missing limit, " + state);
                }
        }

        public static void TipCutsWholeLinesThenCharacters()
        {
            const string two = "\n5-hour 51% left\nWeekly 16% left";
            string fits = new string('a', 31), over = new string('b', 32), one = new string('c', 60), huge = new string('d', 200);
            Check.Equal(fits + two, Tip(Model(ScreenState.Faded, 51, 16, fits)), "exactly 63 is kept");
            Check.Equal(over + "\n5-hour 51% left", Tip(Model(ScreenState.Faded, 51, 16, over)), "last line cut");
            Check.Equal(one, Tip(Model(ScreenState.Faded, 51, 16, one)), "two lines cut");
            Check.Equal(huge.Substring(0, 63), Tip(Model(ScreenState.Faded, 51, 16, huge)), "characters cut");
            Check.Equal("Claude Campfire", Tip(Model(ScreenState.Error, 51, 16, huge)), "error, long plate");
            Check.True(Tip(Model(ScreenState.SignIn, 51, 16, huge)).Length <= 63, "sign in, long plate");
        }

        // ---- The icon ----

        public static void NoIconBeforeTheFirstShow()
        {
            Sta(delegate
            {
                using (TrayRing ring = new TrayRing())
                {
                    NotifyIcon icon = Notify(ring);
                    Check.True(icon == null || !icon.Visible, "an icon is in the taskbar before Show");
                }
            });
        }

        public static void ShowDrawsTheStateAndSetsTheText()
        {
            Sta(delegate
            {
                int size = SystemInformation.SmallIconSize.Width;
                using (TrayRing ring = new TrayRing())
                {
                    ScreenModel live = Model(ScreenState.Live, 51, 16, null);
                    live.RingTone = Tone.Amber;
                    ring.Show(live);
                    NotifyIcon icon = Notify(ring);
                    Check.True(icon != null && icon.Visible, "no icon after Show");
                    Check.Equal(Tip(live), Unix(icon.Text), "text");
                    Same(icon, size, 16, Tone.Amber, true, "live");

                    ScreenModel faded = Model(ScreenState.Faded, 51, 16, "From 16:51");
                    faded.RingTone = Tone.Amber;
                    ring.Show(faded);
                    Check.Equal(Tip(faded), Unix(icon.Text), "faded text");
                    Same(icon, size, 16, Tone.Amber, false, "faded");

                    foreach (ScreenState state in new[] { ScreenState.SignIn, ScreenState.Error })
                    {
                        ring.Show(live);
                        ring.Show(Model(state, 51, 16, "Sign in"));
                        Same(icon, size, 0, Tone.White, true, state.ToString());
                    }

                    ScreenModel missing = Model(ScreenState.Live, 51, 16, null);
                    missing.Weekly = null;
                    ring.Show(live);
                    ring.Show(missing);
                    Same(icon, size, 0, Tone.White, true, "missing limit");

                    ring.Show(Model(ScreenState.Faded, 51, 16, new string('x', 200)));
                    Check.True(icon.Text.Length <= 63, "long plate");
                }
            });
        }

        public static void ANewIconOnlyWhenTheRingChanges()
        {
            Sta(delegate
            {
                using (TrayRing ring = new TrayRing())
                {
                    ring.Show(Model(ScreenState.Live, 51, 16, null));
                    NotifyIcon icon = Notify(ring);
                    Icon first = icon.Icon;
                    ring.Show(Model(ScreenState.Live, 50, 16, null));       // only the text differs
                    Check.True(object.ReferenceEquals(first, icon.Icon), "new icon although the ring is the same");
                    Check.Equal("5-hour 50% left\nWeekly 16% left", Unix(icon.Text), "text still updates");
                    ScreenModel red = Model(ScreenState.Live, 50, 16, null);
                    red.RingTone = Tone.Red;
                    ring.Show(red);
                    Check.True(!object.ReferenceEquals(first, icon.Icon), "no new icon for a new tone");
                }
            });
        }

        public static void AThousandChangesLeakNothing()
        {
            Sta(delegate
            {
                using (TrayRing ring = new TrayRing())
                {
                    for (int i = 0; i < 20; i++) ring.Show(Changing(i));
                    int gdi = Count(0), user = Count(1);
                    for (int i = 0; i < 1000; i++) ring.Show(Changing(i));
                    Check.True(Count(0) - gdi <= 5, "GDI objects grew by " + (Count(0) - gdi));
                    Check.True(Count(1) - user <= 5, "USER objects grew by " + (Count(1) - user));
                }
            });
        }

        public static void DisposeFreesTheLastIcon()
        {
            Sta(delegate
            {
                Action once = delegate
                {
                    using (TrayRing ring = new TrayRing()) ring.Show(Model(ScreenState.Live, 51, 16, null));
                };
                for (int i = 0; i < 3; i++) once();
                int gdi = Count(0), user = Count(1);
                for (int i = 0; i < 25; i++) once();
                Check.True(Count(0) - gdi <= 5, "GDI objects grew by " + (Count(0) - gdi));
                Check.True(Count(1) - user <= 5, "USER objects grew by " + (Count(1) - user));
            });
        }

        public static void ShowNullThrows()
        {
            Sta(delegate
            {
                using (TrayRing ring = new TrayRing())
                {
                    try { ring.Show(null); }
                    catch (ArgumentNullException) { return; }
                    throw new Exception("Show(null) did not throw ArgumentNullException");
                }
            });
        }

        public static void NothingHappensAfterDispose()
        {
            Sta(delegate
            {
                TrayRing ring = new TrayRing();
                int asked = 0;
                ring.MenuRequested += delegate { asked++; };
                ring.Show(Model(ScreenState.Live, 51, 16, null));
                NotifyIcon icon = Notify(ring);
                ring.Dispose();
                Check.True(!icon.Visible || icon.Icon == null, "the icon stays after Dispose");
                ring.Show(Model(ScreenState.Live, 40, 10, null));
                NotifyIcon later = Notify(ring);
                Check.True(later == null || !later.Visible || later.Icon == null, "Show after Dispose brings an icon back");
                Click(icon, MouseButtons.Right);
                Check.Equal(0, asked, "event after Dispose");
                ring.Dispose();
            });
        }

        public static void OnlyARightClickAsksForTheMenu()
        {
            Sta(delegate
            {
                using (TrayRing ring = new TrayRing())
                {
                    List<System.Windows.Point> asked = new List<System.Windows.Point>();
                    ring.MenuRequested += delegate(System.Windows.Point p) { asked.Add(p); };
                    ring.Show(Model(ScreenState.Live, 51, 16, null));
                    NotifyIcon icon = Notify(ring);
                    Click(icon, MouseButtons.Left);
                    Raise(icon, "OnDoubleClick", new MouseEventArgs(MouseButtons.Left, 2, 0, 0, 0));
                    Raise(icon, "OnMouseDoubleClick", new MouseEventArgs(MouseButtons.Left, 2, 0, 0, 0));
                    Check.Equal(0, asked.Count, "left click or double click");
                    Point before = Cursor.Position;
                    Click(icon, MouseButtons.Right);
                    Point after = Cursor.Position;
                    Check.Equal(1, asked.Count, "right click");
                    Check.True(Near(asked[0], before) || Near(asked[0], after), "not the pointer's place: " + asked[0]);
                }
            });
        }

        // ---- Helpers ----

        private static ScreenModel Model(ScreenState state, int five, int week, string plate)
        {
            return new ScreenModel
            {
                State = state,
                FiveHour = new LimitView { Left = five },
                Weekly = new LimitView { Left = week },
                PlateText = plate,
                RingLeft = Math.Min(five, week),
                RingTone = Tone.White
            };
        }

        private static ScreenModel Changing(int i)
        {
            ScreenModel model = Model(i % 7 == 0 ? ScreenState.Faded : ScreenState.Live, 100, i % 101, "From 16:51");
            model.RingTone = Tones[i % 3];
            return model;
        }

        private static string Unix(string text) { return text.Replace("\r\n", "\n"); }

        private static string Tip(ScreenModel model) { return Unix(TrayRing.Tip(model)); }

        // Alpha at a point of the ring, degrees clockwise from the top, between the four nearest pixels.
        private static double AlphaAt(Bitmap picture, double radius, double degrees)
        {
            double angle = degrees * Math.PI / 180;
            double x = picture.Width / 2.0 + radius * Math.Sin(angle) - 0.5;
            double y = picture.Height / 2.0 - radius * Math.Cos(angle) - 0.5;
            int left = (int)Math.Floor(x), top = (int)Math.Floor(y);
            double fx = x - left, fy = y - top;
            return picture.GetPixel(left, top).A * (1 - fx) * (1 - fy)
                + picture.GetPixel(left + 1, top).A * fx * (1 - fy)
                + picture.GetPixel(left, top + 1).A * (1 - fx) * fy
                + picture.GetPixel(left + 1, top + 1).A * fx * fy;
        }

        private static void CheckColour(Bitmap picture, Color wanted, string what)
        {
            int full = 0;
            for (int y = 0; y < picture.Height; y++)
                for (int x = 0; x < picture.Width; x++)
                {
                    Color c = picture.GetPixel(x, y);
                    if (c.A < 250) continue;
                    full++;
                    Check.True(Math.Abs(c.R - wanted.R) <= 4 && Math.Abs(c.G - wanted.G) <= 4 && Math.Abs(c.B - wanted.B) <= 4,
                        what + ": " + c);
                }
            Check.True(full >= picture.Width, what + ": hardly any solid arc (" + full + " pixels)");
        }

        private static void Same(NotifyIcon icon, int size, int left, Tone tone, bool live, string what)
        {
            using (Bitmap shown = icon.Icon.ToBitmap())
            using (Bitmap wanted = TrayRing.Draw(size, left, tone, live))
            {
                Check.Equal(size, shown.Width, what + ": icon size");
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        Color a = wanted.GetPixel(x, y), b = shown.GetPixel(x, y);
                        bool same = Math.Abs(a.A - b.A) <= 12 && (a.A < 250
                            || (Math.Abs(a.R - b.R) <= 12 && Math.Abs(a.G - b.G) <= 12 && Math.Abs(a.B - b.B) <= 12));
                        Check.True(same, what + ": the icon differs at " + x + "," + y + ", wanted " + a + ", got " + b);
                    }
            }
        }

        private static NotifyIcon Notify(TrayRing ring)
        {
            foreach (FieldInfo field in typeof(TrayRing).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
                if (field.FieldType == typeof(NotifyIcon)) return (NotifyIcon)field.GetValue(ring);
            throw new Exception("TrayRing has no NotifyIcon field");
        }

        private static void Raise(NotifyIcon icon, string method, EventArgs args)
        {
            MethodInfo found = typeof(NotifyIcon).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            found.Invoke(icon, new object[] { args });
        }

        // The events in the order Windows raises them.
        private static void Click(NotifyIcon icon, MouseButtons button)
        {
            MouseEventArgs args = new MouseEventArgs(button, 1, 0, 0, 0);
            Raise(icon, "OnMouseDown", args);
            Raise(icon, "OnClick", args);
            Raise(icon, "OnMouseClick", args);
            Raise(icon, "OnMouseUp", args);
        }

        private static bool Near(System.Windows.Point point, Point pointer)
        {
            return Math.Abs(point.X - pointer.X) <= 3 && Math.Abs(point.Y - pointer.Y) <= 3;
        }

        [DllImport("user32.dll")]
        private static extern int GetGuiResources(IntPtr process, int flags);

        private static int Count(int kind)
        {
            using (Process me = Process.GetCurrentProcess()) return GetGuiResources(me.Handle, kind);
        }

        private static void Sta(Action body)
        {
            Exception failed = null;
            Thread thread = new Thread(delegate()
            {
                try { body(); }
                catch (Exception e) { failed = e; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failed != null) ExceptionDispatchInfo.Capture(failed).Throw();
        }
    }
}
