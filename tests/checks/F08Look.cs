using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Campfire.Tests
{
    /// <summary>
    /// Shows the desktop window with a stand-in picture, to check by eye what the tests can't.
    /// Start it with f08-look.ps1. It saves nothing, uses made-up text only and closes itself.
    /// </summary>
    public static class F08Look
    {
        [STAThread]
        public static int Main(string[] args)
        {
            bool signIn = false, onTop = false;
            int seconds = 180;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-SignIn") signIn = true;
                else if (args[i] == "-OnTop") onTop = true;
                else if (args[i] == "-Seconds" && i + 1 < args.Length && int.TryParse(args[i + 1], out seconds)) i++;
                else return 2;
            }
            seconds = Math.Max(1, Math.Min(600, seconds));

            Picture picture = new Picture(signIn);
            using (WidgetWindow window = new WidgetWindow(picture, Picture.Button))
            {
                window.Clicked += delegate { picture.Happened("Clicked"); };
                window.SignInRequested += delegate { picture.Happened("Sign in"); };
                window.MenuRequested += delegate(Point p) { picture.Happened("Menu " + Text(p)); };
                window.Moved += delegate { picture.Happened("Moved"); };
                window.ScreensChanged += delegate { picture.Happened("Screens"); };
                window.AlwaysOnTop = onTop;

                ScreenModel model = new ScreenModel();
                model.State = signIn ? ScreenState.SignIn : ScreenState.Live;
                int count = 0;
                model.HoverText = HoverText(count);
                window.Show(model);

                DispatcherTimer look = new DispatcherTimer();
                look.Interval = TimeSpan.FromMilliseconds(100);
                look.Tick += delegate
                {
                    picture.Status(Text(window.Position), window.Scale, GetForegroundWindow() == window.Handle);
                };
                look.Start();

                DispatcherTimer hover = new DispatcherTimer();
                hover.Interval = TimeSpan.FromSeconds(2);
                hover.Tick += delegate
                {
                    count++;
                    model.HoverText = HoverText(count);
                    window.Show(model);
                };
                hover.Start();

                DispatcherTimer end = new DispatcherTimer();
                end.Interval = TimeSpan.FromSeconds(seconds);
                end.Tick += delegate { Dispatcher.CurrentDispatcher.InvokeShutdown(); };
                end.Start();

                Dispatcher.Run();
                look.Stop();
                hover.Stop();
                end.Stop();
            }
            return 0;
        }

        // Four lines, the third long enough to wrap. Every third time there is one line more.
        private static string HoverText(int count)
        {
            string text = "Stand-in text, made-up numbers\nCounter: " + count
                + "\nThis line is long on purpose, so that it has to wrap at 280 units and shows how the window grows"
                + "\nLast line";
            return count % 3 == 2 ? text + "\nOne line more" : text;
        }

        private static string Text(Point p)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0}, {1}", p.X, p.Y);
        }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();

        // 160 x 120 units: a thin frame at the exact edge, shapes with clear gaps, and a plate with the state.
        private sealed class Picture : FrameworkElement
        {
            public static readonly Rect Button = new Rect(48, 98, 64, 18);

            private readonly bool signIn;
            private string last = "Nothing yet", place = "";
            private int count;
            private double scale;
            private bool focused;       // stays true once it has happened

            public Picture(bool signIn)
            {
                this.signIn = signIn;
                Width = 160;
                Height = 120;
            }

            public void Happened(string what)
            {
                count++;
                last = what;
                InvalidateVisual();
            }

            public void Status(string newPlace, double newScale, bool inFront)
            {
                if (newPlace == place && newScale == scale && (focused || !inFront)) return;
                place = newPlace;
                scale = newScale;
                focused = focused || inFront;
                InvalidateVisual();
            }

            protected override void OnRender(DrawingContext d)
            {
                d.DrawRectangle(null, new Pen(Brushes.Cyan, 1), new Rect(0.5, 0.5, 159, 119));
                d.DrawEllipse(Brushes.OrangeRed, null, new Point(30, 24), 14, 14);
                d.DrawRectangle(Brushes.Gold, null, new Rect(66, 10, 28, 28));
                d.DrawEllipse(Brushes.MediumSeaGreen, null, new Point(130, 24), 14, 14);

                Brush dark = new SolidColorBrush(Color.FromArgb(230, 24, 24, 24));
                d.DrawRoundedRectangle(dark, null, new Rect(8, 46, 144, 46), 4, 4);
                Write(d, "#" + count + " " + last, 49, Brushes.White);
                Write(d, "At " + place, 63, Brushes.White);
                Write(d, "Scale " + scale.ToString(CultureInfo.InvariantCulture) + (focused ? "  FOCUS!" : ""), 77,
                    focused ? Brushes.Red : Brushes.White);

                // Filled when it is a button, only an outline when it isn't.
                d.DrawRoundedRectangle(signIn ? Brushes.RoyalBlue : null, new Pen(Brushes.RoyalBlue, 1), Button, 5, 5);
                if (signIn) Write(d, "Sign in", 100, Brushes.White, 62);
            }

            private static void Write(DrawingContext d, string text, double y, Brush brush, double x = 12)
            {
#pragma warning disable 618     // the older constructor is enough for a check
                FormattedText t = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"), 10, brush);
#pragma warning restore 618
                t.MaxTextWidth = 152 - x;
                t.MaxLineCount = 1;
                d.DrawText(t, new Point(x, y));
            }
        }
    }
}
