// The live widget's right-click menu, for the campfire and for the ring in the taskbar.

using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Drawing = System.Drawing;
using Point = System.Windows.Point;

namespace Campfire
{
    // The choices that have a tick.
    public sealed class MenuState
    {
        public bool Animation;
        public bool AlwaysOnTop;
        public bool StartWithWindows;
    }

    public sealed class WidgetMenu : IDisposable
    {
        private readonly Func<MenuState> state;
        private ContextMenuStrip menu;                 // built when first needed, because it costs memory
        private ToolStripMenuItem animation, alwaysOnTop, startWithWindows;
        private bool disposed;

        public event Action CheckRequested;
        public event Action ResetPositionRequested;
        public event Action SignInRequested;
        public event Action QuitRequested;
        public event Action<bool> AnimationChanged;    // these three give the new value
        public event Action<bool> AlwaysOnTopChanged;
        public event Action<bool> StartWithWindowsChanged;

        // state is asked each time the menu opens, so that the ticks are always true.
        public WidgetMenu(Func<MenuState> state)
        {
            if (state == null) throw new ArgumentNullException("state");
            this.state = state;
        }

        internal ContextMenuStrip Menu
        {
            get
            {
                if (menu == null) CreateMenu();
                return menu;
            }
        }

        // The place is in real pixels. Brought to the front for the reason given at SampleMenu.Open.
        public void Open(Point place)
        {
            if (disposed) return;
            var pointer = new Drawing.Point((int)place.X, (int)place.Y);
            Drawing.Rectangle area = Screen.FromPoint(pointer).WorkingArea;
            Menu.Show(SampleMenu.Corner(pointer, Menu.PreferredSize, area));
            SetForegroundWindow(menu.Handle);
        }

        public void Dispose()
        {
            disposed = true;
            if (menu != null) menu.Dispose();
        }

        private void CreateMenu()
        {
            menu = new ContextMenuStrip();
            Add("Check now", delegate { Raise(CheckRequested); });
            menu.Items.Add(new ToolStripSeparator());
            animation = AddChoice("Animation", delegate(bool on) { Raise(AnimationChanged, on); });
            alwaysOnTop = AddChoice("Always on top", delegate(bool on) { Raise(AlwaysOnTopChanged, on); });
            startWithWindows = AddChoice("Start with Windows", delegate(bool on) { Raise(StartWithWindowsChanged, on); });
            menu.Items.Add(new ToolStripSeparator());
            Add("Reset position", delegate { Raise(ResetPositionRequested); });
            Add("Sign in", delegate { Raise(SignInRequested); });
            Add("Quit", delegate { Raise(QuitRequested); });

            SetTicks();
            menu.Opening += delegate { SetTicks(); };
        }

        private void SetTicks()
        {
            MenuState now = state();
            animation.Checked = now.Animation;
            alwaysOnTop.Checked = now.AlwaysOnTop;
            startWithWindows.Checked = now.StartWithWindows;
        }

        private ToolStripMenuItem Add(string text, Action click)
        {
            var item = new ToolStripMenuItem(text);
            item.Click += delegate { click(); };
            menu.Items.Add(item);
            return item;
        }

        // Windows Forms turns the tick over before it raises Click, so Checked is the new value there.
        private ToolStripMenuItem AddChoice(string text, Action<bool> changed)
        {
            ToolStripMenuItem item = null;
            item = Add(text, delegate { changed(item.Checked); });
            item.CheckOnClick = true;
            return item;
        }

        private static void Raise(Action what)
        {
            if (what != null) what();
        }

        private static void Raise(Action<bool> what, bool value)
        {
            if (what != null) what(value);
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr window);
    }
}
