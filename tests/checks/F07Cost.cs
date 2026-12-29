using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Campfire.Tests
{
    /// <summary>
    /// Measures the processor time and memory of the real picture, motion and window. Start it with f07-cost.ps1.
    /// It uses made-up numbers only, saves nothing and closes itself.
    /// </summary>
    public static class F07Cost
    {
        private static readonly CampfireScene Fire = new CampfireScene();

        private const double MostMilliseconds = 20;    // a second: 2% of one core
        private const double MostMegabytes = 60;
        private static readonly Point Away = new Point(-30000, -30000);

        private static double cyclesPerMillisecond;

        [STAThread]
        public static int Main(string[] args)
        {
            int seconds = 60;
            bool onScreen = false, software = false;
            List<Stage> stages = new List<Stage>();
            for (int i = 0; i < args.Length; i++)
            {
                Stage stage;
                if (args[i] == "-OnScreen") onScreen = true;
                else if (args[i] == "-Software") software = true;
                else if (args[i] == "-Seconds" && i + 1 < args.Length && int.TryParse(args[i + 1], out seconds)) i++;
                else if (args[i] == "-Stage" && i + 1 < args.Length && Enum.TryParse(args[i + 1], out stage))
                {
                    stages.Add(stage);
                    i++;
                }
                else return 2;
            }
            seconds = Math.Max(5, Math.Min(60, seconds));
            if (software) RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
            cyclesPerMillisecond = Calibrate();

            Print("{0} seconds each, {1}, {2}", seconds, onScreen ? "on the screen" : "outside the screens",
                software ? "SoftwareOnly" : "normal render mode");
            Print("{0,-10} {1,-5} {2,8} {3,7} {4,7} {5,9} {6,12} {7,12} {8,11}", "Stage", "", "ms/s", "% core", "frames",
                "ms/frame", "clock ms/s", "working set", "private MB");

            if (onScreen)
            {
                // One second goes to the start, so that it is there for 60 seconds at most.
                Stage one = stages.Count > 0 ? stages[0] : Stage.Low;
                return Measure(one, true, true, Math.Min(59, seconds), true) ? 0 : 1;
            }
            if (stages.Count == 0) stages.AddRange(new[] { Stage.Low, Stage.Medium, Stage.High, Stage.Exhausted });
            bool good = true;
            Measure(stages[0], true, false, seconds, false);
            foreach (Stage stage in stages)
                foreach (bool night in new[] { true, false })
                    good &= Measure(stage, night, true, seconds, false);
            if (!good) Print("TOO MUCH: a stage used {0} ms a second or more", MostMilliseconds);
            return good ? 0 : 1;
        }

        private static bool Measure(Stage stage, bool night, bool moving, int seconds, bool onScreen)
        {
            CampfireView view = new CampfireView();
            ScreenModel model = ModelFor(stage, night);
            view.Show(model);
            CampfireMotion motion = new CampfireMotion();
            using (WidgetWindow window = new WidgetWindow(view, view.SignInArea))
            {
                if (!onScreen) window.Position = Away;
                window.Show(model);
                Stopwatch clock = Stopwatch.StartNew();
                if (moving) motion.Start(view);
                Run(1);
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();

                Process process = Process.GetCurrentProcess();
                double from = clock.Elapsed.TotalSeconds;
                TimeSpan ticksBefore = process.TotalProcessorTime;
                ulong before = Cycles();
                Run(seconds);
                ulong after = Cycles();
                double to = clock.Elapsed.TotalSeconds;
                process.Refresh();
                double perSecond = (after - before) / cyclesPerMillisecond / (to - from);
                double byClock = (process.TotalProcessorTime - ticksBefore).TotalMilliseconds / (to - from);
                double workingSet = process.WorkingSet64 / 1048576.0, privateMemory = process.PrivateMemorySize64 / 1048576.0;

                int frames = moving ? FramesBetween(stage, from, to) : 0;
                Print("{0,-10} {1,-5} {2,8:0.0} {3,7:0.00} {4,7} {5,9} {6,12:0.0} {7,12:0.0} {8,11:0.0}",
                    moving ? stage.ToString() : "Still", night ? "night" : "day", perSecond, perSecond / 10, frames,
                    frames > 0 ? (perSecond * (to - from) / frames).ToString("0.0", CultureInfo.InvariantCulture) : "",
                    byClock, workingSet, privateMemory);
                if (workingSet > MostMegabytes || privateMemory > MostMegabytes)
                    Print("  Warning: more than {0} MB", MostMegabytes);
                if (!onScreen && window.Position != Away) Print("  Warning: the window moved to {0}", window.Position);
                motion.Stop();
                return perSecond < MostMilliseconds;
            }
        }

        // The frames there should have been.
        private static int FramesBetween(Stage stage, double from, double to)
        {
            int frames = 0;
            for (double t = Fire.NextFrame(stage, from); t <= to; t = Fire.NextFrame(stage, t)) frames++;
            return frames;
        }

        // The largest flame of each stage.
        private static ScreenModel ModelFor(Stage stage, bool night)
        {
            int left = new[] { 100, 60, 25, 0 }[(int)stage];
            return new ScreenModel
            {
                State = ScreenState.Live,
                Stage = stage,
                Logs = new[] { 7, 5, 3, 2 }[(int)stage],
                FiveHour = new LimitView { Left = left, Tone = LookRules.ToneFor(left), ResetText = "3h", ResetBright = left == 0 },
                Weekly = new LimitView { Left = 60, Tone = Tone.White, ResetText = "4d" },
                IsNight = night
            };
        }

        private static void Run(double seconds)
        {
            DispatcherFrame frame = new DispatcherFrame();
            DispatcherTimer end = new DispatcherTimer(DispatcherPriority.Normal);
            end.Interval = TimeSpan.FromSeconds(seconds);
            end.Tick += delegate
            {
                end.Stop();
                frame.Continue = false;
            };
            end.Start();
            Dispatcher.PushFrame(frame);
        }

        // Windows counts processor time in cycles. A busy loop of a known length says how many make a millisecond.
        private static double Calibrate()
        {
            Stopwatch clock = Stopwatch.StartNew();
            ulong before = Cycles();
            while (clock.Elapsed.TotalMilliseconds < 400) { }
            return (Cycles() - before) / clock.Elapsed.TotalMilliseconds;
        }

        private static ulong Cycles()
        {
            ulong cycles;
            if (!QueryProcessCycleTime(GetCurrentProcess(), out cycles)) throw new InvalidOperationException("No cycle count");
            return cycles;
        }

        private static void Print(string format, params object[] values)
        {
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, format, values));
        }

        [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool QueryProcessCycleTime(IntPtr process, out ulong cycles);
    }
}
