// Memory must not grow as the picture changes over a long day.

using System;
using System.Diagnostics;

namespace Campfire.Tests
{
    public static class F23MemoryTests
    {
        private const int Warmup = 100;
        private const int Changes = 500;
        private const long Limit = 8L * 1024 * 1024;   // generous: the test program has other parts at work

        public static void ManyPictureChangesDoNotGrowMemory()
        {
            var view = new CampfireView();
            Show(view, Warmup);
            long before = PrivateBytes();
            Show(view, Changes);
            long grown = PrivateBytes() - before;
            Check.True(grown < Limit, "private memory grew by " + grown / 1024 + " KB");
        }

        private static void Show(CampfireView view, int times)
        {
            for (int i = 0; i < times; i++)
            {
                view.Show(new ScreenModel
                {
                    State = ScreenState.Live,
                    Stage = (Stage)(i % 3),
                    IsNight = i % 2 == 0,
                    Logs = i % 8,
                    FiveHour = new LimitView { Left = i % 101 },
                    Weekly = new LimitView { Left = i % 101 }
                });
                LiveApp.FreeMemory();
            }
        }

        private static long PrivateBytes()
        {
            using (Process now = Process.GetCurrentProcess()) return now.PrivateMemorySize64;
        }
    }
}
