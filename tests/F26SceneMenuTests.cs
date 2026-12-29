using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Forms = System.Windows.Forms;

namespace Campfire.Tests
{
    /// <summary>F26: the Scene menu with made-up scenes, and the Other window on the invisible desktop only.</summary>
    public static class F26SceneMenuTests
    {
        public static void MenuLinesDotsAndEvents()
        {
            var state = new MenuState { SceneIds = new[] { "a", "b" }, SceneNames = new[] { "A", "B" }, Scene = "b" };
            using (var menu = new WidgetMenu(delegate { return state; }))
            {
                Forms.ContextMenuStrip strip = menu.Menu;
                var scene = (Forms.ToolStripMenuItem)strip.Items[2];
                Check.Equal("Scene", scene.Text, "third line");
                Check.Equal("A,B,,Next scene,,Change by itself", Texts(scene), "submenu");
                var byItself = (Forms.ToolStripMenuItem)scene.DropDownItems[5];
                Check.Equal("Off,Every hour,Every 6 hours,Every day,Every week,Other...,,Scenes that take turns", Texts(byItself), "intervals");
                Check.Equal("B", Dotted(scene), "dot at the one on show");
                Check.Equal("Off", Dotted(byItself), "off");

                var raised = new List<string>();
                menu.SceneChosen += delegate(string id) { raised.Add(id); };
                menu.NextSceneRequested += delegate { raised.Add("next"); };
                menu.SceneHoursChanged += delegate(int hours) { raised.Add(hours.ToString()); };
                menu.OtherIntervalRequested += delegate { raised.Add("other"); };
                scene.DropDownItems[0].PerformClick();
                scene.DropDownItems[3].PerformClick();
                foreach (Forms.ToolStripItem item in byItself.DropDownItems) item.PerformClick();
                Check.Equal("a,next,0,1,6,24,168,other", string.Join(",", raised), "events");

                strip.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e) { e.Cancel = true; };
                state.SceneHours = 72;
                menu.Open(new System.Windows.Point(-30000, -30000));
                Check.Equal("Other (every 3 days)...", Dotted(byItself), "another value");
                state.SceneHours = 5;
                menu.Open(new System.Windows.Point(-30000, -30000));
                Check.Equal("Other (every 5 hours)...", Dotted(byItself), "another value in hours");
            }
        }

        public static void OneSceneGreysOutCycling()
        {
            var state = new MenuState { SceneIds = new[] { "a" }, SceneNames = new[] { "A" }, Scene = "a" };
            using (var menu = new WidgetMenu(delegate { return state; }))
            {
                var scene = (Forms.ToolStripMenuItem)menu.Menu.Items[2];
                Check.True(!scene.DropDownItems[2].Enabled && !scene.DropDownItems[4].Enabled, "not greyed out");
            }
        }

        public static void OtherWindowStartsAtTheValueAndTakesEnterAndEscape()
        {
            if (!Hidden()) return;                     // never on the owner's screen
            var chosen = new List<int>();
            using (var other = new SceneInterval(chosen.Add))
            {
                var near = new System.Drawing.Point(100000, 100000);
                other.Open(72, near);
                Forms.Form window = other.Window;
                Check.True(other.Number.Value == 3 && other.Unit.SelectedIndex == 1 && other.Number.Maximum == 30, "3 days");
                Check.True(Forms.Screen.FromPoint(near).WorkingArea.Contains(window.Bounds), "outside the screen");
                other.Open(1, near);
                Check.True(other.Window == window, "a second window");
                other.Unit.SelectedIndex = 0;
                Check.Equal(720m, other.Number.Maximum, "hours limit");
                other.Number.Text = "900";
                Press(other, Forms.Keys.Enter);
                Check.True(other.Window == null && window.IsDisposed, "not disposed");
                Check.Equal("720", string.Join(",", chosen), "Enter, within limits");

                other.Open(5, near);
                Check.True(other.Number.Value == 5 && other.Unit.SelectedIndex == 0, "5 hours");
                Press(other, Forms.Keys.Escape);
                Check.True(other.Window == null && chosen.Count == 1, "Escape");
            }
        }

        // As a real key press arrives: a message to the control with the keyboard.
        private static void Press(SceneInterval other, Forms.Keys key)
        {
            IntPtr to = other.Number.Controls[1].Handle;       // the text box
            PostMessage(to, 0x100, new IntPtr((int)key), IntPtr.Zero);
            Forms.Application.DoEvents();
        }

        private static string Texts(Forms.ToolStripMenuItem parent)
        {
            return string.Join(",", parent.DropDownItems.Cast<Forms.ToolStripItem>().Select(i => i.Text));
        }

        private static string Dotted(Forms.ToolStripMenuItem parent)
        {
            return string.Join(",", parent.DropDownItems.OfType<Forms.ToolStripMenuItem>().Where(i => i.Checked).Select(i => i.Text));
        }

        private static bool Hidden()
        {
            var name = new StringBuilder(256);
            int needed;
            return GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()), 2, name, 512, out needed)
                && name.ToString().StartsWith("CampfireTests", StringComparison.Ordinal);
        }

        [DllImport("kernel32.dll")] private static extern int GetCurrentThreadId();
        [DllImport("user32.dll")] private static extern IntPtr GetThreadDesktop(int thread);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetUserObjectInformation(IntPtr handle, int what, StringBuilder into, int size, out int needed);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    }
}
