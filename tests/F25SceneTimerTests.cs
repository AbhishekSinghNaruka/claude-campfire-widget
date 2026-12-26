using System;
using System.IO;

namespace Campfire.Tests
{
    public static class F25SceneTimerTests
    {
        private static readonly string[] Ids = { "a", "b", "c" };
        private static readonly DateTime Start = new DateTime(2027, 3, 9, 10, 0, 0, DateTimeKind.Utc);

        public static void MovesOnByOneHoweverLongItWas()
        {
            var s = new Settings { SceneHours = 6, SceneChangedUtc = Start };
            Check.True(!SceneTimer.Advance(s, Ids, Start.AddHours(6).AddSeconds(-1)), "changed early");
            Check.True(SceneTimer.Advance(s, Ids, Start.AddDays(30)), "did not change");
            Check.Equal("b", s.Scene, "one step");
            Check.Equal((DateTime?)Start.AddDays(30), s.SceneChangedUtc, "counts from now");
            Check.Equal((DateTime?)Start.AddDays(30).AddHours(6), SceneTimer.Due(s, Ids), "due");
            s.Scene = "c";
            SceneTimer.Advance(s, Ids, Start.AddDays(31));
            Check.Equal("a", s.Scene, "starts again");
        }

        public static void ChoosingAndASetBackClockRestartTheTime()
        {
            var s = new Settings { SceneHours = 1, SceneChangedUtc = Start };
            SceneTimer.Choose(s, "c", Start.AddMinutes(59));
            Check.True(!SceneTimer.Advance(s, Ids, Start.AddHours(1)), "the time did not restart");
            Check.True(SceneTimer.Advance(s, Ids, Start.AddDays(-1)), "clock set back not noticed");
            Check.Equal("c", s.Scene, "set back must not change the scene");
            Check.Equal((DateTime?)Start.AddDays(-1), s.SceneChangedUtc, "restarted");
        }

        public static void OffOneSceneAndUnknown()
        {
            var s = new Settings { Scene = "gone" };
            Check.Equal("a", SceneTimer.Shown(s, Ids), "unknown");
            Check.Equal("b", SceneTimer.After(s, Ids), "after unknown");
            Check.True(!SceneTimer.Advance(s, Ids, Start) && SceneTimer.Due(s, Ids) == null, "off");
            s.SceneHours = 1;
            var one = new[] { "a" };
            Check.True(!SceneTimer.Advance(s, one, Start) && SceneTimer.Due(s, one) == null, "one scene");
        }

        public static void StoredAndBadValuesFallBackAlone()
        {
            string folder = Path.Combine(Path.GetTempPath(), "campfire-f25-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new Store(folder);
                Check.True(store.SaveSettings(new Settings { Scene = "b", SceneHours = 720, SceneChangedUtc = Start }), "save");
                Settings s = store.LoadSettings();
                Check.True(s.Scene == "b" && s.SceneHours == 720 && s.SceneChangedUtc == Start, "read back");

                string file = Path.Combine(folder, "settings.json");
                foreach (string bad in new[] {
                    "\"Scene\":5,\"SceneHours\":721,\"SceneChangedUtc\":\"9999-01-01T00:00:00.0000000Z\"",
                    "\"Scene\":[],\"SceneHours\":-1,\"SceneChangedUtc\":7",
                    "\"SceneHours\":\"6\"", "\"SceneHours\":1.5" })
                {
                    File.WriteAllText(file, "{\"Animation\":false," + bad + "}");
                    s = store.LoadSettings();
                    Check.True(s.Scene == null && s.SceneHours == 0 && s.SceneChangedUtc == null && !s.Animation, bad);
                }
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
