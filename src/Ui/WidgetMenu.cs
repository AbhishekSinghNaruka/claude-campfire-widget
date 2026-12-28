// The live widget's right-click menu, for the campfire and for the ring in the taskbar.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Drawing = System.Drawing;
using Point = System.Windows.Point;

namespace Campfire
{
    // The choices that have a tick or a dot.
    public sealed class MenuState
    {
        public bool Animation;
        public bool AlwaysOnTop;
        public bool StartWithWindows;
        public IList<string> SceneIds = Scenes.Ids;    // in the menu's order
        public IList<string> SceneNames = Scenes.Names;
        public string Scene;                           // the one on show
        public int SceneHours;                         // 0: off
        public IList<string> ScenesLeftOut;            // ids that don't take turns; null: none
    }

    public sealed class WidgetMenu : IDisposable
    {
        private readonly Func<MenuState> state;
        private ContextMenuStrip menu;                 // built when first needed, because it costs memory
        private ToolStripMenuItem animation, alwaysOnTop, startWithWindows;
        private ToolStripMenuItem nextScene, byItself, other;
        private ToolStripMenuItem[] scenes, intervals, turns;
        private bool disposed;

        private static readonly int[] Hours = { 0, 1, 6, 24, 168 };
        private static readonly string[] HourNames = { "Off", "Every hour", "Every 6 hours", "Every day", "Every week" };

        public event Action CheckRequested;
        public event Action ResetPositionRequested;
        public event Action SignInRequested;
        public event Action QuitRequested;
        public event Action<bool> AnimationChanged;    // these three give the new value
        public event Action<bool> AlwaysOnTopChanged;
        public event Action<bool> StartWithWindowsChanged;
        public event Action<string> SceneChosen;        // the scene's id
        public event Action NextSceneRequested;
        public event Action<int> SceneHoursChanged;
        public event Action OtherIntervalRequested;
        public event Action<string, bool> SceneTurnChanged;   // the scene's id and whether it now takes turns

        internal Drawing.Point Place { get; private set; }   // where it was last opened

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
            Place = pointer;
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
            AddScenes();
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

            for (int i = 0; i < scenes.Length; i++) scenes[i].Checked = (string)scenes[i].Tag == now.Scene;
            bool several = scenes.Length > 1;
            nextScene.Enabled = byItself.Enabled = several;
            for (int i = 0; i < intervals.Length; i++) intervals[i].Checked = Hours[i] == now.SceneHours;
            other.Checked = !Hours.Contains(now.SceneHours);
            other.Text = other.Checked ? "Other (every " + Length(now.SceneHours) + ")..." : "Other...";
            SetTurns(now);
        }

        // The last ticked scene is greyed out, so that it can't be unticked.
        private void SetTurns(MenuState now)
        {
            IList<string> ticked = SceneTimer.TakingTurns(now.ScenesLeftOut, now.SceneIds);
            foreach (ToolStripMenuItem item in turns)
            {
                item.Checked = ticked.Contains((string)item.Tag);
                item.Enabled = !item.Checked || ticked.Count > 1;
            }
        }

        private static string Length(int hours)
        {
            bool days = hours % 24 == 0;
            int count = days ? hours / 24 : hours;
            return count + (days ? " day" : " hour") + (count == 1 ? "" : "s");
        }

        private void AddScenes()
        {
            MenuState now = state();
            var scene = new ToolStripMenuItem("Scene");
            menu.Items.Add(scene);
            var dots = new DotRenderer();
            scene.DropDown.Renderer = dots;
            scenes = new ToolStripMenuItem[now.SceneIds.Count];
            for (int i = 0; i < scenes.Length; i++)
            {
                string id = now.SceneIds[i];
                scenes[i] = Sub(scene, now.SceneNames[i], delegate { if (SceneChosen != null) SceneChosen(id); });
                scenes[i].Tag = id;
            }
            scene.DropDownItems.Add(new ToolStripSeparator());
            nextScene = Sub(scene, "Next scene", delegate { Raise(NextSceneRequested); });
            scene.DropDownItems.Add(new ToolStripSeparator());
            byItself = Sub(scene, "Change by itself", delegate { });
            byItself.DropDown.Renderer = dots;
            intervals = new ToolStripMenuItem[Hours.Length];
            for (int i = 0; i < intervals.Length; i++)
            {
                int hours = Hours[i];
                intervals[i] = Sub(byItself, HourNames[i], delegate { if (SceneHoursChanged != null) SceneHoursChanged(hours); });
            }
            other = Sub(byItself, "Other...", delegate { Raise(OtherIntervalRequested); });
            byItself.DropDownItems.Add(new ToolStripSeparator());
            AddTurns(now);
        }

        // Its own list keeps the usual tick, and stays open so that several can be ticked in a row.
        private void AddTurns(MenuState now)
        {
            ToolStripMenuItem list = Sub(byItself, "Scenes that take turns", delegate { });
            list.DropDown.Closing += delegate(object sender, ToolStripDropDownClosingEventArgs e)
            {
                if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) e.Cancel = true;
            };
            turns = new ToolStripMenuItem[now.SceneIds.Count];
            for (int i = 0; i < turns.Length; i++)
            {
                string id = now.SceneIds[i];
                ToolStripMenuItem item = null;
                item = Sub(list, now.SceneNames[i], delegate
                {
                    if (SceneTurnChanged != null) SceneTurnChanged(id, !item.Checked);
                    SetTurns(state());
                });
                item.Tag = id;
                turns[i] = item;
            }
        }

        private static ToolStripMenuItem Sub(ToolStripMenuItem parent, string text, Action click)
        {
            var item = new ToolStripMenuItem(text);
            item.Click += delegate { click(); };
            parent.DropDownItems.Add(item);
            return item;
        }

        // The menu's usual look, with a dot instead of a tick: in these lists only one line can hold.
        private sealed class DotRenderer : ToolStripProfessionalRenderer
        {
            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                Drawing.Rectangle box = e.ImageRectangle;
                int size = box.Height * 3 / 8;
                Drawing.Drawing2D.SmoothingMode before = e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.FillEllipse(Drawing.SystemBrushes.MenuText,
                    box.X + (box.Width - size) / 2, box.Y + (box.Height - size) / 2, size, size);
                e.Graphics.SmoothingMode = before;
            }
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
