// The see-through window that lives on the wallpaper and holds any picture of 160 x 120 units
// (PLAN.md section 5, "How F06 to F08 share the screen").
// Places on the screen are in real pixels. Places inside the picture are in units: 1 unit is 1 pixel at 100% scaling.

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Campfire
{
    public sealed class WidgetWindow : IDisposable
    {
        private const double PictureWidth = 160, PictureHeight = 120;
        private const double Edge = 4;                 // clear units around the picture, for its shadow
        private const double DragUnits = 4;
        private const double StartMargin = 24;
        private const double HoverGap = 8;
        private const uint InPlace = Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER;

        private readonly HwndSource source;
        private readonly Grid holder;
        private readonly Rect signInArea;
        private IntPtr handle;
        private double scale = 1;
        private Point lastPosition;                    // only for reading Position after Dispose
        private bool disposed;

        private ScreenState state = ScreenState.Error;
        private string hoverText = "";
        private bool shown;
        private bool alwaysOnTop;
        private bool wasRaised;                        // the desktop was above the widget, and may drop back

        // The guard. The delegate stays in a field, or it would be garbage collected while Windows still calls it.
        private readonly Native.WinEventProc foregroundChanged;
        private IntPtr foregroundHook;
        private readonly DispatcherTimer everySecond, soonAfter, laterAfter;

        // The mouse
        private bool pressed, dragging, rightPressed;
        private bool pressedSignIn;                    // the press was on the Sign in button
        private Point pressedAt;                       // pixels
        private Point grabbed;                         // units from the picture's corner
        private double pressScale;
        private Point pointer;                         // pixels, from the last mouse message
        private bool pointerOnPicture, trackingLeave;

        // The hover text
        private readonly DispatcherTimer hoverDelay;
        private bool hoverDue;                         // the pointer has been here long enough
        private bool hoverBlocked;                     // a press sent it away until the pointer leaves
        private HoverWindow hover;

        // Moving and scaling
        private readonly DispatcherTimer settle;
        private Func<double, Point> target;            // during a move: the wanted Position at a given scale
        private bool corrected;                        // the current move already changed the scale once
        private bool changingScale, forwarding;
        private int waitingDpi;                        // a scaling change put off, so that two screens can't take turns

        public event Action Clicked;
        public event Action SignInRequested;
        public event Action<Point> MenuRequested;
        public event Action Moved;
        public event Action ScreensChanged;
        public event Action Closed;                    // something other than Dispose closed the window

        public WidgetWindow(FrameworkElement picture, Rect signInArea)
        {
            if (picture == null) throw new ArgumentNullException("picture");
            this.signInArea = signInArea;

            // Alpha 1 of 255 can't be seen but takes the mouse, so the gaps in the picture belong to the widget too.
            picture.IsHitTestVisible = false;
            holder = new Grid { Width = PictureWidth, Height = PictureHeight };
            holder.Children.Add(new Rectangle { Fill = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) });
            holder.Children.Add(picture);
            var root = new Canvas();
            root.Children.Add(holder);

            Rect main = WorkAreaOf(Native.MonitorFromPoint(new Native.POINT(), Native.MONITOR_DEFAULTTOPRIMARY));
            var parameters = new HwndSourceParameters("Claude Campfire");
            parameters.WindowStyle = Native.WS_POPUP;
            parameters.ExtendedWindowStyle = Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
            parameters.UsesPerPixelTransparency = true;
            parameters.SetPosition((int)main.Left, (int)main.Top);
            parameters.SetSize((int)(PictureWidth + 2 * Edge), (int)(PictureHeight + 2 * Edge));
            source = new HwndSource(parameters);
            source.SizeToContent = SizeToContent.Manual;
            source.RootVisual = root;
            handle = source.Handle;
            ReadScale();

            everySecond = Timer(1000, delegate { Guard(false); });
            soonAfter = Timer(100, delegate { soonAfter.Stop(); Guard(true); });
            laterAfter = Timer(500, delegate { laterAfter.Stop(); Guard(true); });
            hoverDelay = Timer(400, delegate { hoverDelay.Stop(); hoverDue = true; UpdateHover(); });
            settle = Timer(500, delegate { OnSettled(); });
            foregroundChanged = OnForegroundChanged;

            source.AddHook(OnMessage);
            source.Disposed += delegate { OnSourceClosed(); };
            MoveToStart();
        }

        // ---- What the app uses ----

        public IntPtr Handle { get { return handle; } }

        public double Scale { get { return scale; } }

        public Point Position
        {
            get
            {
                Native.RECT now;
                if (disposed || !Native.GetWindowRect(handle, out now)) return lastPosition;
                double edge = Math.Round(Edge * scale);
                return new Point(now.Left + edge, now.Top + edge);
            }
            set
            {
                if (disposed) return;
                var place = new Point(Math.Round(value.X), Math.Round(value.Y));
                MoveTo(delegate { return place; });
            }
        }

        public bool AlwaysOnTop
        {
            get { return alwaysOnTop; }
            set
            {
                if (disposed || alwaysOnTop == value) return;
                alwaysOnTop = value;
                if (value) wasRaised = false;
                PutInOrder();
            }
        }

        public void MoveToStart()
        {
            if (disposed) return;
            Rect main = WorkAreaOf(Native.MonitorFromPoint(new Native.POINT(), Native.MONITOR_DEFAULTTOPRIMARY));
            MoveTo(delegate(double s) { return StartPosition(main, s); });
        }

        public void Show(ScreenModel model)
        {
            if (model == null) throw new ArgumentNullException("model");
            if (disposed) return;
            state = model.State;
            hoverText = model.HoverText;
            if (pointerOnPicture) ShowPointer();

            if (!shown)
            {
                shown = true;
                PutInOrder();
                MakeVisible();
                foregroundHook = Native.SetWinEventHook(Native.EVENT_SYSTEM_FOREGROUND, Native.EVENT_SYSTEM_FOREGROUND,
                    IntPtr.Zero, foregroundChanged, 0, 0, Native.WINEVENT_OUTOFCONTEXT);
                everySecond.Start();
            }
            UpdateHover();
        }

        public void Dispose()
        {
            if (disposed) return;
            lastPosition = Position;
            disposed = true;
            everySecond.Stop();
            soonAfter.Stop();
            laterAfter.Stop();
            hoverDelay.Stop();
            settle.Stop();
            if (foregroundHook != IntPtr.Zero) Native.UnhookWinEvent(foregroundHook);
            foregroundHook = IntPtr.Zero;
            HideHover();
            holder.Children.Clear();                   // the picture can be used again
            handle = IntPtr.Zero;
            source.Dispose();
        }

        private void OnSourceClosed()
        {
            if (disposed) return;                      // the app's own Dispose
            Dispose();
            Raise(Closed);
        }

        // ---- Pure functions ----

        public static bool IsDrag(Point pressed, Point now, double scale)
        {
            return Math.Abs(now.X - pressed.X) > DragUnits * scale || Math.Abs(now.Y - pressed.Y) > DragUnits * scale;
        }

        public static Point StartPosition(Rect workArea, double scale)
        {
            return new Point(
                workArea.Right - Math.Round(StartMargin * scale) - Math.Round(PictureWidth * scale),
                workArea.Top + Math.Round(StartMargin * scale));
        }

        public static Rect KeepInside(Rect picture, Rect workArea)
        {
            return new Rect(
                Inside(picture.Left, picture.Width, workArea.Left, workArea.Right),
                Inside(picture.Top, picture.Height, workArea.Top, workArea.Bottom),
                picture.Width, picture.Height);
        }

        public static Rect PlaceHover(Rect picture, Size hover, Rect workArea, double scale)
        {
            double gap = HoverGap * scale;
            double x = Inside(picture.Left + (picture.Width - hover.Width) / 2, hover.Width, workArea.Left, workArea.Right);

            double below = picture.Bottom + gap;
            if (below >= workArea.Top && below + hover.Height <= workArea.Bottom)
                return new Rect(new Point(x, below), hover);

            double above = picture.Top - gap - hover.Height;
            if (above >= workArea.Top && above + hover.Height <= workArea.Bottom)
                return new Rect(new Point(x, above), hover);

            bool left = picture.Left - workArea.Left >= workArea.Right - picture.Right;
            x = left ? picture.Left - gap - hover.Width : picture.Right + gap;
            double y = picture.Top + (picture.Height - hover.Height) / 2;
            return KeepInside(new Rect(new Point(x, y), hover), workArea);
        }

        // The nearest start that keeps the length between low and high. Too long: it starts at low.
        private static double Inside(double start, double length, double low, double high)
        {
            return Math.Max(low, Math.Min(start, high - length));
        }

        // ---- Staying on the wallpaper ----

        // This and PutAboveDesktop are the only places that know how Explorer builds the desktop. If a Windows update
        // breaks them, the fallback is to go topmost while the desktop is raised, and back afterwards.
        private static IntPtr FindDesktop()
        {
            IntPtr shell = Native.GetShellWindow();
            if (shell != IntPtr.Zero && HasIcons(shell)) return shell;

            IntPtr worker = IntPtr.Zero;
            while ((worker = Native.FindWindowEx(IntPtr.Zero, worker, "WorkerW", null)) != IntPtr.Zero)
                if (Native.IsWindowVisible(worker) && HasIcons(worker)) return worker;
            return IntPtr.Zero;
        }

        private static bool HasIcons(IntPtr window)
        {
            return Native.FindWindowEx(window, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero;
        }

        // The desktop is never made the owner or parent: a busy widget could then freeze it.
        private void PutAboveDesktop(IntPtr desktop)
        {
            if (IsTopmost(handle)) Native.SetWindowPos(handle, Native.HWND_NOTOPMOST, 0, 0, 0, 0, InPlace);
            // The window found can move before SetWindowPos uses it, so look again until the widget is in place.
            for (int i = 0; i < 5; i++)
            {
                IntPtr above = Native.GetWindow(desktop, Native.GW_HWNDPREV);
                if (above == handle) return;
                Native.SetWindowPos(handle, above == IntPtr.Zero ? Native.HWND_TOP : above, 0, 0, 0, 0, InPlace);
            }
        }

        private void PutInOrder()
        {
            if (alwaysOnTop)
            {
                Native.SetWindowPos(handle, Native.HWND_TOPMOST, 0, 0, 0, 0, InPlace);
                return;
            }
            IntPtr desktop = FindDesktop();
            if (desktop != IntPtr.Zero) PutAboveDesktop(desktop);
            else Native.SetWindowPos(handle, Native.HWND_BOTTOM, 0, 0, 0, 0, InPlace);
        }

        private static bool IsTopmost(IntPtr window)
        {
            return (Native.GetWindowLongPtr(window, Native.GWL_EXSTYLE).ToInt64() & Native.WS_EX_TOPMOST) != 0;
        }

        private void MakeVisible()
        {
            Native.SetWindowPos(handle, IntPtr.Zero, 0, 0, 0, 0, InPlace | Native.SWP_NOZORDER | Native.SWP_SHOWWINDOW);
        }

        private void Guard(bool afterForegroundChange)
        {
            if (disposed || !shown) return;
            if (!Native.IsWindowVisible(handle)) MakeVisible();
            if (alwaysOnTop)
            {
                if (!IsTopmost(handle)) PutInOrder();
                return;
            }

            IntPtr desktop = FindDesktop();
            if (desktop == IntPtr.Zero) return;
            bool windowBetween = false;
            IntPtr below = Native.GetWindow(handle, Native.GW_HWNDNEXT);
            // The limit is for a list that changes while it is being read.
            for (int i = 0; i < 10000 && below != IntPtr.Zero && below != desktop; i++)
            {
                if (Native.IsWindowVisible(below)) windowBetween = true;
                below = Native.GetWindow(below, Native.GW_HWNDNEXT);
            }
            bool desktopIsAbove = below != desktop;
            // Being put above a topmost desktop makes the widget topmost too. That must not outlast the desktop's turn.
            bool leftTopmost = IsTopmost(handle) && !IsTopmost(desktop);
            if (MustGoBack(ref wasRaised, desktopIsAbove, leftTopmost, windowBetween, afterForegroundChange))
                PutAboveDesktop(desktop);
        }

        // Must the widget go back to its place directly above the desktop? A window in between normally counts only
        // after a foreground change, so that two programs can't fight every second. But a raised desktop took the
        // widget up with it and can drop back without a foreground change, so that allows it once more.
        internal static bool MustGoBack(ref bool wasRaised, bool desktopIsAbove, bool leftTopmost, bool windowBetween,
            bool afterForegroundChange)
        {
            bool result = desktopIsAbove || leftTopmost || (windowBetween && (afterForegroundChange || wasRaised));
            if (desktopIsAbove) wasRaised = true;
            else if (windowBetween) wasRaised = false;
            return result;
        }

        private void OnForegroundChanged(IntPtr hook, uint what, IntPtr window, int objectId, int childId, uint thread, uint time)
        {
            if (disposed) return;
            Restart(soonAfter);
            Restart(laterAfter);
        }

        // ---- Messages ----

        private IntPtr OnMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (disposed) return IntPtr.Zero;
            switch (message)
            {
                case Native.WM_MOUSEACTIVATE:
                    handled = true;
                    return new IntPtr(Native.MA_NOACTIVATE);

                case Native.WM_SETCURSOR:
                    if ((lParam.ToInt64() & 0xFFFF) != Native.HTCLIENT) break;
                    ShowPointer();
                    handled = true;
                    return new IntPtr(1);

                case Native.WM_LBUTTONDOWN:
                case Native.WM_LBUTTONDBLCLK:
                    handled = true;
                    OnLeftDown(ScreenPoint(lParam));
                    break;

                case Native.WM_MOUSEMOVE:
                    handled = true;
                    OnMove(ScreenPoint(lParam));
                    break;

                case Native.WM_LBUTTONUP:
                    handled = true;
                    if (pressed)
                    {
                        OnMove(ScreenPoint(lParam));
                        EndPress(true);
                    }
                    break;

                case Native.WM_CAPTURECHANGED:
                    if (pressed && lParam != handle) EndPress(false);
                    break;

                case Native.WM_RBUTTONDOWN:
                case Native.WM_RBUTTONDBLCLK:
                    handled = true;
                    OnRightDown(ScreenPoint(lParam));
                    break;

                case Native.WM_RBUTTONUP:
                    handled = true;
                    OnRightUp(ScreenPoint(lParam));
                    break;

                case Native.WM_MOUSELEAVE:
                    handled = true;
                    trackingLeave = false;
                    OnLeave();
                    break;

                case Native.WM_DISPLAYCHANGE:
                    Restart(settle);
                    break;

                case Native.WM_DPICHANGED:
                    if (forwarding)
                    {
                        forwarding = false;            // our own copy, on its way to WPF
                        break;
                    }
                    handled = true;
                    OnDpiChanged((int)(wParam.ToInt64() & 0xFFFF));
                    break;
            }
            return IntPtr.Zero;
        }

        private Point ScreenPoint(IntPtr lParam)
        {
            long both = lParam.ToInt64();
            var point = new Native.POINT { X = unchecked((short)both), Y = unchecked((short)(both >> 16)) };
            Native.ClientToScreen(handle, ref point);
            return new Point(point.X, point.Y);
        }

        // ---- Mouse ----

        private Point ToUnits(Point place)
        {
            Point corner = Position;
            return new Point((place.X - corner.X) / scale, (place.Y - corner.Y) / scale);
        }

        // The shadow in the edge may take the mouse too, but it isn't part of the widget.
        private bool IsOnPicture(Point place)
        {
            Point units = ToUnits(place);
            return units.X >= 0 && units.Y >= 0 && units.X < PictureWidth && units.Y < PictureHeight;
        }

        private void OnLeftDown(Point place)
        {
            pointer = place;
            if (!IsOnPicture(place)) return;
            rightPressed = false;
            pressed = true;
            dragging = false;
            pressedAt = place;
            pressScale = scale;
            grabbed = ToUnits(place);
            pressedSignIn = state == ScreenState.SignIn && signInArea.Contains(grabbed);
            Native.SetCapture(handle);
            BlockHover();
        }

        private void OnMove(Point place)
        {
            pointer = place;
            if (pressed)
            {
                if (!dragging && IsDrag(pressedAt, place, pressScale)) dragging = true;
                if (dragging) MoveTo(DragPosition);
            }
            pointerOnPicture = IsOnPicture(place);
            ShowPointer();
            if (pressed) return;
            if (!pointerOnPicture)
            {
                OnLeave();
                return;
            }
            TrackLeave();
            if (!hoverBlocked && !hoverDue && !hoverDelay.IsEnabled) hoverDelay.Start();
        }

        private Point DragPosition(double s)
        {
            return new Point(pointer.X - Math.Round(grabbed.X * s), pointer.Y - Math.Round(grabbed.Y * s));
        }

        private void EndPress(bool released)
        {
            bool wasDrag = dragging;
            pressed = false;                           // first, because ReleaseCapture sends WM_CAPTURECHANGED at once
            dragging = false;
            if (released) Native.ReleaseCapture();
            BlockHover();

            if (wasDrag)
            {
                Rect area = WorkAreaOf(Native.MonitorFromPoint(ToNative(pointer), Native.MONITOR_DEFAULTTONEAREST));
                MoveTo(delegate(double s) { return KeepInside(PictureAt(DragPosition(s), s), area).TopLeft; });
                Raise(Moved);
            }
            else if (released)
            {
                Raise(pressedSignIn && state == ScreenState.SignIn ? SignInRequested : Clicked);
            }
        }

        private void OnRightDown(Point place)
        {
            if (pressed) return;
            pointer = place;
            rightPressed = IsOnPicture(place);
            if (rightPressed) BlockHover();
        }

        private void OnRightUp(Point place)
        {
            if (pressed) return;
            pointer = place;
            bool asked = rightPressed && IsOnPicture(place);
            rightPressed = false;
            Action<Point> raise = MenuRequested;
            if (asked && raise != null) raise(place);
        }

        private void ShowPointer()
        {
            bool button = pointerOnPicture && state == ScreenState.SignIn && signInArea.Contains(ToUnits(pointer));
            Native.SetCursor(Native.LoadCursor(IntPtr.Zero, new IntPtr(button ? Native.IDC_HAND : Native.IDC_ARROW)));
        }

        private void OnLeave()
        {
            pointerOnPicture = false;
            rightPressed = false;
            hoverDelay.Stop();
            hoverDue = false;
            if (!pressed) hoverBlocked = false;
            HideHover();
        }

        // If the pointer is already gone, Windows sends WM_MOUSELEAVE right away.
        private void TrackLeave()
        {
            if (trackingLeave) return;
            var track = new Native.TRACKMOUSEEVENT { Flags = Native.TME_LEAVE, Window = handle };
            track.Size = System.Runtime.InteropServices.Marshal.SizeOf(track);
            trackingLeave = Native.TrackMouseEvent(ref track);
        }

        // ---- Hover text ----

        private void BlockHover()
        {
            hoverBlocked = true;
            hoverDelay.Stop();
            hoverDue = false;
            HideHover();
            TrackLeave();
        }

        private void HideHover()
        {
            if (hover == null) return;
            hover.Dispose();
            hover = null;
        }

        private void UpdateHover()
        {
            if (!hoverDue || !shown || string.IsNullOrEmpty(hoverText))
            {
                HideHover();
                return;
            }
            Rect picture = PictureAt(Position, scale);
            Rect area = WorkAreaOf(Native.MonitorFromPoint(Centre(picture), Native.MONITOR_DEFAULTTONEAREST));
            if (hover == null) hover = new HoverWindow(area);
            hover.Show(hoverText, picture, area, scale);
        }

        // ---- Moving, scaling and screens ----

        private static Rect PictureAt(Point corner, double s)
        {
            return new Rect(corner.X, corner.Y, Math.Round(PictureWidth * s), Math.Round(PictureHeight * s));
        }

        private static Native.RECT WindowAt(Point corner, double s)
        {
            var window = new Native.RECT();
            window.Left = (int)(corner.X - Math.Round(Edge * s));
            window.Top = (int)(corner.Y - Math.Round(Edge * s));
            window.Right = window.Left + (int)Math.Ceiling((PictureWidth + 2 * Edge) * s);
            window.Bottom = window.Top + (int)Math.Ceiling((PictureHeight + 2 * Edge) * s);
            return window;
        }

        // Every move goes through here. Reaching a screen with another scaling sends WM_DPICHANGED during the move,
        // and OnDpiChanged then asks the same function for the place at the new scale.
        private void MoveTo(Func<double, Point> place)
        {
            Func<double, Point> outer = target;
            target = place;
            corrected = false;
            try
            {
                Place(place(scale));
                if (waitingDpi != 0 && !corrected && WaitingDpiFits(place)) ChangeScale(waitingDpi);
                Place(place(scale));
            }
            finally
            {
                target = outer;
            }
            if (hover != null) UpdateHover();
        }

        private void Place(Point corner)
        {
            Native.RECT now, wanted = WindowAt(corner, scale);
            if (Native.GetWindowRect(handle, out now) && now.Left == wanted.Left && now.Top == wanted.Top
                && now.Right == wanted.Right && now.Bottom == wanted.Bottom) return;
            Native.SetWindowPos(handle, IntPtr.Zero, wanted.Left, wanted.Top,
                wanted.Right - wanted.Left, wanted.Bottom - wanted.Top,
                Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
        }

        private void OnDpiChanged(int dpi)
        {
            Restart(settle);
            // Between two screens the new size can put the window back on the old screen, and so on without end.
            // So one move changes the scale once, and a second change waits for the next move.
            if (changingScale || (corrected && (target != null || dragging))) waitingDpi = dpi;
            else ChangeScale(dpi);
        }

        // Would the window, at the size for the waiting scaling, really be on a screen with that scaling?
        private bool WaitingDpiFits(Func<double, Point> place)
        {
            double s = waitingDpi / 96.0;
            Native.RECT window = WindowAt(place(s), s);
            uint x, y;
            IntPtr monitor = Native.MonitorFromRect(ref window, Native.MONITOR_DEFAULTTONEAREST);
            return Native.GetDpiForMonitor(monitor, 0, out x, out y) == 0 && x == waitingDpi;
        }

        private void ChangeScale(int dpi)
        {
            waitingDpi = 0;
            corrected = true;
            Point stay = Position;
            Func<double, Point> place = target;
            if (place == null && dragging) place = DragPosition;
            if (place == null) place = delegate { return stay; };

            changingScale = true;
            try
            {
                // WPF resizes the window to the rectangle that comes with the message, so it gets the right one.
                Native.RECT wanted = WindowAt(place(dpi / 96.0), dpi / 96.0);
                forwarding = true;
                Native.SendMessage(handle, Native.WM_DPICHANGED, new IntPtr(dpi | (dpi << 16)), ref wanted);
                forwarding = false;
                ReadScale();
                Place(place(scale));
            }
            finally
            {
                changingScale = false;
            }
            if (hover != null && target == null) UpdateHover();
        }

        private void ReadScale()
        {
            scale = source.CompositionTarget.TransformToDevice.M11;
            double edge = Math.Round(Edge * scale) / scale;    // whole pixels, so the picture stays sharp
            Canvas.SetLeft(holder, edge);
            Canvas.SetTop(holder, edge);
        }

        private void OnSettled()
        {
            if (pressed) return;                       // the timer keeps running: never move the widget out of the user's hand
            settle.Stop();
            Point corner = Position;
            if (waitingDpi != 0) MoveTo(delegate { return corner; });

            Native.POINT centre = Centre(PictureAt(corner, scale));
            if (Native.MonitorFromPoint(centre, Native.MONITOR_DEFAULTTONULL) == IntPtr.Zero)
            {
                Rect area = WorkAreaOf(Native.MonitorFromPoint(centre, Native.MONITOR_DEFAULTTONEAREST));
                MoveTo(delegate(double s) { return KeepInside(PictureAt(corner, s), area).TopLeft; });
            }
            settle.Stop();                             // these moves may have started it again
            Raise(ScreensChanged);
        }

        // ---- Small helpers ----

        private static DispatcherTimer Timer(int milliseconds, EventHandler tick)
        {
            var timer = new DispatcherTimer(DispatcherPriority.Normal);
            timer.Interval = TimeSpan.FromMilliseconds(milliseconds);
            timer.Tick += tick;
            return timer;
        }

        private static void Restart(DispatcherTimer timer)
        {
            timer.Stop();
            timer.Start();
        }

        private static void Raise(Action what)
        {
            if (what != null) what();
        }

        private static Native.POINT ToNative(Point point)
        {
            return new Native.POINT { X = (int)Math.Floor(point.X), Y = (int)Math.Floor(point.Y) };
        }

        private static Native.POINT Centre(Rect rect)
        {
            return ToNative(new Point(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2));
        }

        private static Rect WorkAreaOf(IntPtr monitor)
        {
            var info = new Native.MONITORINFO();
            info.Size = System.Runtime.InteropServices.Marshal.SizeOf(info);
            if (!Native.GetMonitorInfo(monitor, ref info)) return SystemParameters.WorkArea;
            return new Rect(info.Work.Left, info.Work.Top, info.Work.Right - info.Work.Left, info.Work.Bottom - info.Work.Top);
        }

        // The small window with the hover text. It is made each time the text appears, on the widget's screen, so that
        // it gets that screen's scaling and the colours of the moment.
        private sealed class HoverWindow : IDisposable
        {
            private readonly HwndSource source;
            private readonly Border root;
            private readonly TextBlock words;
            private bool visible;

            public HoverWindow(Rect area)
            {
                Color back, text, line;
                ReadColours(out back, out text, out line);

                words = new TextBlock();
                words.FontFamily = new FontFamily("Segoe UI");
                words.FontSize = 12;
                words.Foreground = new SolidColorBrush(text);
                words.TextWrapping = TextWrapping.Wrap;
                words.MaxWidth = 280;
                root = new Border();
                root.Background = new SolidColorBrush(back);
                root.BorderBrush = new SolidColorBrush(line);
                root.BorderThickness = new Thickness(1);
                root.CornerRadius = new CornerRadius(4);
                root.Padding = new Thickness(8, 5, 8, 6);
                root.UseLayoutRounding = true;
                root.Child = words;
                TextOptions.SetTextFormattingMode(root, TextFormattingMode.Display);

                var parameters = new HwndSourceParameters("Claude Campfire hover text");
                parameters.WindowStyle = Native.WS_POPUP;
                parameters.ExtendedWindowStyle = Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW
                    | Native.WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT;
                // WS_EX_TRANSPARENT lets the mouse through only on a layered window, and WPF makes one only this way.
                // Just the rounded corners are see-through.
                parameters.UsesPerPixelTransparency = true;
                parameters.SetPosition((int)area.Left, (int)area.Top);
                parameters.SetSize(1, 1);
                source = new HwndSource(parameters);
                source.SizeToContent = SizeToContent.Manual;
                source.RootVisual = root;
            }

            public void Show(string text, Rect picture, Rect area, double scale)
            {
                words.Text = text;
                root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double own = source.CompositionTarget.TransformToDevice.M11;
                var pixels = new Size(Math.Ceiling(root.DesiredSize.Width * own), Math.Ceiling(root.DesiredSize.Height * own));
                Rect place = PlaceHover(picture, pixels, area, scale);
                Native.SetWindowPos(source.Handle, Native.HWND_TOPMOST, (int)Math.Round(place.Left), (int)Math.Round(place.Top),
                    (int)pixels.Width, (int)pixels.Height,
                    Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER | (visible ? 0 : Native.SWP_SHOWWINDOW));
                visible = true;

                // WPF lays out again by itself only if the window's size changed.
                var units = new Size(pixels.Width / own, pixels.Height / own);
                root.Measure(units);
                root.Arrange(new Rect(units));
            }

            public void Dispose()
            {
                source.Dispose();
            }

            private static void ReadColours(out Color back, out Color text, out Color line)
            {
                var contrast = new Native.HIGHCONTRAST();
                contrast.Size = System.Runtime.InteropServices.Marshal.SizeOf(contrast);
                if (Native.SystemParametersInfo(Native.SPI_GETHIGHCONTRAST, contrast.Size, ref contrast, 0)
                    && (contrast.Flags & Native.HCF_HIGHCONTRASTON) != 0)
                {
                    back = SystemColour(Native.COLOR_WINDOW);
                    text = SystemColour(Native.COLOR_WINDOWTEXT);
                    line = SystemColour(Native.COLOR_WINDOWFRAME);
                }
                else if (IsDarkTheme())
                {
                    back = Color.FromRgb(0x2B, 0x2B, 0x2B);
                    text = Color.FromRgb(0xFF, 0xFF, 0xFF);
                    line = Color.FromRgb(0x45, 0x45, 0x45);
                }
                else
                {
                    back = Color.FromRgb(0xF9, 0xF9, 0xF9);
                    text = Color.FromRgb(0x1A, 0x1A, 0x1A);
                    line = Color.FromRgb(0xD0, 0xD0, 0xD0);
                }
            }

            private static bool IsDarkTheme()
            {
                try
                {
                    object value = Registry.GetValue(
                        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                        "AppsUseLightTheme", null);
                    return value is int && (int)value == 0;
                }
                catch (Exception)
                {
                    return false;                      // can't be read: light, like a missing value
                }
            }

            private static Color SystemColour(int index)
            {
                uint value = Native.GetSysColor(index);    // 0x00BBGGRR
                return Color.FromRgb((byte)value, (byte)(value >> 8), (byte)(value >> 16));
            }
        }
    }
}
