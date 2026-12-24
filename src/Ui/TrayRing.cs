using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Campfire
{
    // The ring in the notification area, for when windows cover the campfire.
    // Use it on the thread that made it.
    public sealed class TrayRing : IDisposable
    {
        private const int TipLimit = 63;           // Windows allows no more

        private readonly NotifyIcon notify = new NotifyIcon();
        private Icon icon;                         // null until the first Show
        private IntPtr handle;                     // ours to destroy
        private int shownSize;
        private int shownLeft;
        private Tone shownTone;
        private bool shownLive;
        private bool disposed;

        // Right-click: the pointer's place in real pixels.
        public event Action<System.Windows.Point> MenuRequested;

        public TrayRing()
        {
            notify.MouseUp += OnMouseUp;
        }

        public void Show(ScreenModel model)
        {
            if (model == null) throw new ArgumentNullException("model");
            if (disposed) return;

            bool known = HasNumbers(model);
            int left = known ? model.RingLeft : 0;
            Tone tone = known ? model.RingTone : Tone.White;
            bool live = known && model.State == ScreenState.Live;
            int size = SystemInformation.SmallIconSize.Width;

            notify.Text = Tip(model);
            if (icon == null || size != shownSize || left != shownLeft || tone != shownTone || live != shownLive)
            {
                SetIcon(size, left, tone, live);
                shownSize = size;
                shownLeft = left;
                shownTone = tone;
                shownLive = live;
            }
            notify.Visible = true;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            notify.MouseUp -= OnMouseUp;
            notify.Visible = false;
            notify.Dispose();
            Release(icon, handle);
        }

        internal static Bitmap Draw(int size, int left, Tone tone, bool live)
        {
            float thickness = Math.Max(3, (int)Math.Round(size / 5.0));
            float diameter = size - 2 - thickness;             // one clear pixel around the ring
            float start = 1 + thickness / 2;
            RectangleF circle = new RectangleF(start, start, diameter, diameter);

            Bitmap picture = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics graphics = Graphics.FromImage(picture))
            using (Pen track = new Pen(Color.FromArgb(71, 255, 255, 255), thickness))   // 28%
            using (Pen arc = new Pen(ArcColor(tone, live), thickness))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.DrawEllipse(track, circle);
                if (left > 0)
                {
                    // Never shorter than 2 pixels, or 1% would not be seen.
                    float shortest = (float)(2 / (diameter / 2) * 180 / Math.PI);
                    float sweep = Math.Max(shortest, Math.Min(left, 100) * 3.6f);
                    graphics.DrawArc(arc, circle, -90, sweep);
                }
            }
            return picture;
        }

        internal static string Tip(ScreenModel model)
        {
            List<string> lines = new List<string>();
            if (!HasNumbers(model)) lines.Add("Claude Campfire");
            if (model.State != ScreenState.Live && model.PlateText != null) lines.Add(model.PlateText);
            if (HasNumbers(model))
            {
                lines.Add("5-hour " + model.FiveHour.Left + "% left");
                lines.Add("Weekly " + model.Weekly.Left + "% left");
            }

            string tip = string.Join("\n", lines);
            while (tip.Length > TipLimit && lines.Count > 1)
            {
                lines.RemoveAt(lines.Count - 1);
                tip = string.Join("\n", lines);
            }
            return tip.Length > TipLimit ? tip.Substring(0, TipLimit) : tip;
        }

        // SignIn, Error and a missing limit all mean that no number is known.
        private static bool HasNumbers(ScreenModel model)
        {
            return (model.State == ScreenState.Live || model.State == ScreenState.Faded)
                && model.FiveHour != null && model.Weekly != null;
        }

        // The same colours as the numbers on the campfire.
        private static Color ArcColor(Tone tone, bool live)
        {
            if (!live) return Color.FromArgb(150, 150, 150);
            if (tone == Tone.Amber) return Color.FromArgb(0xff, 0xcb, 0x52);
            if (tone == Tone.Red) return Color.FromArgb(0xff, 0x92, 0x88);
            return Color.White;
        }

        private void SetIcon(int size, int left, Tone tone, bool live)
        {
            IntPtr newHandle;
            using (Bitmap picture = Draw(size, left, tone, live)) newHandle = picture.GetHicon();
            Icon newIcon = Icon.FromHandle(newHandle);     // does not own the handle

            Icon oldIcon = icon;
            IntPtr oldHandle = handle;
            icon = newIcon;
            handle = newHandle;
            notify.Icon = newIcon;
            Release(oldIcon, oldHandle);                   // only after the new one is in place
        }

        private static void Release(Icon oldIcon, IntPtr oldHandle)
        {
            if (oldIcon != null) oldIcon.Dispose();
            if (oldHandle != IntPtr.Zero) DestroyIcon(oldHandle);
        }

        private void OnMouseUp(object sender, MouseEventArgs e)
        {
            Action<System.Windows.Point> wanted = MenuRequested;
            if (disposed || e.Button != MouseButtons.Right || wanted == null) return;
            System.Drawing.Point pointer = Cursor.Position;
            wanted(new System.Windows.Point(pointer.X, pointer.Y));
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr icon);
    }
}
