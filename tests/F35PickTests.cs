using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Campfire.Tests
{
    /// <summary>F35: which scenes take turns. Made-up clock and folders; the menu only on the invisible desktop.</summary>
    public static class F35PickTests
    {
        private static readonly string[] Ids = { "a", "b", "c", "d" };
        private static readonly DateTime Start = new DateTime(2027, 3, 9, 10, 0, 0, DateTimeKind.Utc);

        public static void CyclingGoesThroughTheTickedScenesOnly()
        {
            var s = new Settings { SceneHours = 1, SceneChangedUtc = Start, ScenesLeftOut = L("b", "d") };
            Check.True(SceneTimer.Advance(s, Ids, Start.AddHours(1)), "did not change");
            Check.Equal("c", s.Scene, "skips b");
            Check.True(SceneTimer.Advance(s, Ids, Start.AddHours(2)), "did not change again");
            Check.Equal("a", s.Scene, "skips d, round");
            s.Scene = "b";                                       // picked by hand, unticked
            Check.Equal("c", SceneTimer.After(s, Ids), "from an unticked one");
            s.Scene = "d";
            Check.Equal("a", SceneTimer.After(s, Ids), "from the last, unticked");
        }

        public static void TheOnlyTickedSceneStays()
        {
            var s = new Settings { Scene = "b", SceneHours = 1, SceneChangedUtc = Start, ScenesLeftOut = L("a", "c", "d") };
            Check.True(!SceneTimer.Advance(s, Ids, Start.AddDays(2)) && SceneTimer.Due(s, Ids) == null, "due");
            Check.Equal("b", SceneTimer.After(s, Ids), "next");
            s.Scene = "a";                                       // another one on show
            Check.Equal((DateTime?)Start.AddHours(1), SceneTimer.Due(s, Ids), "due from elsewhere");
            Check.True(SceneTimer.Advance(s, Ids, Start.AddDays(2)), "did not go to the ticked one");
            Check.Equal("b", s.Scene, "the ticked one");
        }

        public static void TickingKeepsTheTimeAndTheLastOne()
        {
            var s = new Settings { SceneHours = 6, SceneChangedUtc = Start, ScenesLeftOut = L("old") };
            foreach (string id in Ids) SceneTimer.SetTurn(s, Ids, id, false);
            Check.Equal("old,a,b,c", string.Join(",", s.ScenesLeftOut), "the last one stays; unknown kept");
            SceneTimer.SetTurn(s, Ids, "a", true);
            SceneTimer.SetTurn(s, Ids, "nonsense", false);
            Check.Equal("old,b,c", string.Join(",", s.ScenesLeftOut), "ticked again");
            Check.Equal((DateTime?)Start, s.SceneChangedUtc, "the time restarted");

            s.ScenesLeftOut = L("d", "c", "b", "a", "gone");      // everything: as if nothing
            Check.Equal("a,b,c,d", string.Join(",", SceneTimer.TakingTurns(s.ScenesLeftOut, Ids)), "all left out");
            SceneTimer.SetTurn(s, Ids, "b", false);
            Check.Equal("gone,b", string.Join(",", s.ScenesLeftOut), "unticking from all left out");
            Check.Equal("a,b,c,d", string.Join(",", SceneTimer.TakingTurns(L("zz"), Ids)), "unknown only");
        }

        public static void SettingsFilesOldAndBadAreRead()
        {
            string folder = Folder();
            try
            {
                var store = new Store(folder);
                Check.True(store.SaveSettings(new Settings { Animation = false, ScenesLeftOut = L("cocoa", "game") }), "save");
                Check.Equal("cocoa,game", string.Join(",", store.LoadSettings().ScenesLeftOut), "read back");
                Check.True(store.SaveSettings(new Settings { ScenesLeftOut = null }), "save without a list");

                string file = Path.Combine(folder, "settings.json");
                foreach (string bad in new[] { "", ",\"ScenesLeftOut\":null", ",\"ScenesLeftOut\":\"cocoa\"",
                    ",\"ScenesLeftOut\":5", ",\"ScenesLeftOut\":{\"a\":1}", ",\"ScenesLeftOut\":[1,null,[]]" })
                {
                    File.WriteAllText(file, "{\"Animation\":false,\"Scene\":\"cocoa\"" + bad + "}");
                    Settings s = store.LoadSettings();
                    Check.True(s.ScenesLeftOut.Count == 0 && !s.Animation && s.Scene == "cocoa", "old or bad: " + bad);
                }
            }
            finally { Delete(folder); }
        }

        public static void RealClicksTickAndTheMenuStaysOpen()
        {
            if (!Hidden()) return;                     // never on the owner's screen
            string folder = Folder();
            try
            {
                var store = new Store(folder);
                DateTime now = Start;
                using (var app = new LiveApp(delegate { return new CheckResult(); }, delegate { }, store, delegate { return now; }))
                {
                    Forms.ContextMenuStrip menu = app.Menu.Menu;
                    var scene = (Forms.ToolStripMenuItem)menu.Items[2];
                    var byItself = scene.DropDownItems.OfType<Forms.ToolStripMenuItem>().Single(i => i.Text == "Change by itself");
                    var list = byItself.DropDownItems.OfType<Forms.ToolStripMenuItem>().Single(i => i.Text == "Scenes that take turns");
                    Forms.ToolStripMenuItem[] lines = list.DropDownItems.Cast<Forms.ToolStripMenuItem>().ToArray();
                    Forms.ToolStripDropDown[] chain = { menu, scene.DropDown, byItself.DropDown, list.DropDown };
                    Check.Equal(string.Join(",", Scenes.Names), string.Join(",", lines.Select(i => i.Text)), "lines");

                    Action open = delegate
                    {
                        app.Menu.Open(new System.Windows.Point(40, 40));
                        Pump();
                        Click(scene);
                        Click(byItself);
                        Click(list);
                        Check.True(chain.All(d => d.Visible), "the list did not open");
                    };
                    open();
                    Check.True(lines.All(i => i.Checked && i.Enabled), "not all ticked at first");
                    Picture(chain, "menu-all-ticked.png");

                    Click(lines[1]);
                    Click(lines[3]);
                    Check.True(chain.All(d => d.Visible), "a click closed the menu");
                    Check.True(!lines[1].Checked && !lines[3].Checked && lines[2].Checked, "ticks after two clicks");
                    Check.Equal(Scenes.Ids[1] + "," + Scenes.Ids[3], string.Join(",", store.LoadSettings().ScenesLeftOut), "saved");
                    Click(lines[3]);
                    Check.True(lines[3].Checked && chain.All(d => d.Visible), "ticked again");
                    Picture(chain, "menu-some-ticked.png");

                    lines[2].Select();
                    Key(list.DropDown, Forms.Keys.Enter);
                    Check.True(!lines[2].Checked && chain.All(d => d.Visible), "Enter");

                    for (int i = 1; i < lines.Length; i++)
                        if (lines[i].Checked) Click(lines[i]);
                    Check.True(lines[0].Checked && !lines[0].Enabled, "the last one can be unticked");
                    Click(lines[0]);
                    Check.True(lines[0].Checked && chain.All(d => d.Visible), "clicking the last one");
                    Check.Equal(Scenes.Ids.Count - 1, store.LoadSettings().ScenesLeftOut.Count, "saved with one");
                    Picture(chain, "menu-one-ticked.png");

                    Key(list.DropDown, Forms.Keys.Escape);
                    Check.True(!list.DropDown.Visible, "Esc did not close the list");

                    // A click elsewhere closes everything.
                    menu.Close();
                    Pump();
                    open();
                    using (var elsewhere = new Forms.Form { StartPosition = Forms.FormStartPosition.Manual, Location = new Drawing.Point(900, 600) })
                    {
                        elsewhere.CreateControl();
                        Mouse(elsewhere.Handle, new Drawing.Point(5, 5));
                        Check.True(!chain.Any(d => d.Visible), "a click elsewhere did not close the menu");
                    }

                    // The one on show is unticked: picking it still works, and Next scene leaves for a ticked one.
                    open();
                    Click(lines[1]);                                  // two ticked: the first and the second
                    menu.Close();
                    scene.DropDownItems[2].PerformClick();
                    Check.Equal(Scenes.Ids[2], app.View.Scene.Id, "an unticked scene picked by hand");
                    scene.DropDownItems.OfType<Forms.ToolStripMenuItem>().Single(i => i.Text == "Next scene").PerformClick();
                    Check.Equal(Scenes.Ids[0], app.View.Scene.Id, "next ticked one");

                    // Nothing to go to: Next scene does nothing, the time is not restarted.
                    open();
                    Click(lines[1]);
                    menu.Close();
                    now = Start.AddHours(3);
                    DateTime? before = store.LoadSettings().SceneChangedUtc;
                    scene.DropDownItems.OfType<Forms.ToolStripMenuItem>().Single(i => i.Text == "Next scene").PerformClick();
                    Check.Equal(before, store.LoadSettings().SceneChangedUtc, "Next scene restarted the time");
                }
                using (var again = new LiveApp(delegate { return new CheckResult(); }, delegate { }, store, delegate { return now; }))
                {
                    Check.True(again.Menu.Menu != null, "no menu");
                    Check.Equal(Scenes.Ids.Count - 1, store.LoadSettings().ScenesLeftOut.Count, "kept after a restart");
                }
            }
            finally { Delete(folder); }
        }

        // ---- Helpers

        private static List<string> L(params string[] ids) { return new List<string>(ids); }

        private static string Folder()
        {
            return Path.Combine(Path.GetTempPath(), "campfire-f35-" + Guid.NewGuid().ToString("N"));
        }

        private static void Delete(string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        // Mouse messages to the menu's own window, as Windows sends them for a real click.
        private static void Click(Forms.ToolStripItem item)
        {
            Mouse(item.Owner.Handle, new Drawing.Point(item.Bounds.X + item.Bounds.Width / 2, item.Bounds.Y + item.Bounds.Height / 2));
        }

        private static void Mouse(IntPtr window, Drawing.Point at)
        {
            var where = new IntPtr((at.Y << 16) | (at.X & 0xFFFF));
            PostMessage(window, 0x200, IntPtr.Zero, where);           // move
            PostMessage(window, 0x201, new IntPtr(1), where);         // button down
            PostMessage(window, 0x202, IntPtr.Zero, where);           // button up
            Pump();
        }

        private static void Key(Forms.ToolStripDropDown to, Forms.Keys key)
        {
            PostMessage(to.Handle, 0x100, new IntPtr((int)key), IntPtr.Zero);
            Pump();
        }

        private static void Pump()
        {
            for (int i = 0; i < 5; i++)
            {
                Forms.Application.DoEvents();
                System.Threading.Thread.Sleep(20);
            }
        }

        // The open menus drawn where they are, into build\f35.
        private static void Picture(Forms.ToolStripDropDown[] chain, string name)
        {
            Drawing.Rectangle all = chain.Select(d => d.Bounds).Aggregate(Drawing.Rectangle.Union);
            all.Inflate(8, 8);
            string folder = Path.GetFullPath(Path.Combine(TestRunner.SamplesFolder, @"..\..\build\f35"));
            Directory.CreateDirectory(folder);
            using (var picture = new Drawing.Bitmap(all.Width, all.Height))
            using (Drawing.Graphics g = Drawing.Graphics.FromImage(picture))
            {
                g.Clear(Drawing.Color.Gray);
                foreach (Forms.ToolStripDropDown menu in chain)
                {
                    using (var one = new Drawing.Bitmap(menu.Width, menu.Height))
                    {
                        menu.DrawToBitmap(one, new Drawing.Rectangle(0, 0, menu.Width, menu.Height));
                        g.DrawImage(one, menu.Left - all.X, menu.Top - all.Y);
                    }
                }
                picture.Save(Path.Combine(folder, name), Drawing.Imaging.ImageFormat.Png);
            }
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
