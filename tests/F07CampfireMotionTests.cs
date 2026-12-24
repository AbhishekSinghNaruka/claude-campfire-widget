using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Pictures = Campfire.Tests.F06CampfireViewTests;

namespace Campfire.Tests
{
    /// <summary>
    /// F07: when each part moves, how far, and that nothing moves when it shouldn't. Opens no window.
    /// The movements are written down here a second time, from docs/campfire.html, with an easing of their own.
    /// </summary>
    public static class F07CampfireMotionTests
    {
        private const double Close = 0.002;
        private const double Noise = 1e-6;            // a time this close before a frame counts as the frame
        private const double Early = 0.010;           // a running motion may show a frame this long before its time
        private const double Far = 100000;            // seconds, a little over a day

        private static readonly PartName[] AllParts = (PartName[])Enum.GetValues(typeof(PartName));

        // ---- Values worked out by hand

        public static void ValuesToCheck()
        {
            // Smoke rises 32 in one eased interval, and the bubble grows by 0.75 in the first 55% of 4 seconds.
            double[] at = { 0.1, 0.25, 0.5, 0.75 };
            double[] ease = { 0.0948, 0.4085, 0.8024, 0.9605 }, inOut = { 0.0197, 0.1292, 0.5, 0.8708 };
            for (int i = 0; i < 4; i++)
            {
                Near(ease[i], Eased(at[i], Curve.Ease), "this test's own ease at " + Text(at[i]));
                Near(inOut[i], Eased(at[i], Curve.InOut), "this test's own in-out at " + Text(at[i]));
                Near(ease[i], CampfireMotion.PoseAt(PartName.Smoke1, 3.6 * at[i]).Y / -32, "ease at " + Text(at[i]));
                Near(inOut[i], (CampfireMotion.PoseAt(PartName.Bubble, 2.2 * at[i]).ScaleX - 0.25) / 0.75,
                    "in-out at " + Text(at[i]));
            }

            IsPose(PartName.Hop, 0, 0, 0, 1, 1, 1);
            IsPose(PartName.Hop, 0.15, 0, 0, 1, 0.94, 1);
            IsPose(PartName.Hop, 0.33, 0, -5, 1, 1.03, 1);
            IsPose(PartName.Hop, 0.51, 0, 0, 1, 0.96, 1);
            IsPose(PartName.Hop, 0.75, 0, 0, 1, 1, 1);
            IsPose(PartName.Flick, 0.105, 0, 0, 0.9438, 1.0562, 1);
            IsPose(PartName.Flick, 0.21, 0, 0, 0.93, 1.07, 1);
            IsPose(PartName.Flick, 0.33, 0, 0, 1.0250, 0.9591, 1);
            IsPose(PartName.Flick, 0.455, 0, 0, 1.05, 0.93, 1);
            IsPose(PartName.Glow, 0, 0, 0, 1, 1, 0.36);
            IsPose(PartName.Glow, 0.35, 0, 0, 1, 1, 0.6729);
            IsPose(PartName.Glow, 0.7, 0, 0, 1, 1, 0.75);
            IsPose(PartName.Glow, 1.05, 0, 0, 1, 1, 0.4371);
            IsPose(PartName.Spark1, 0.45, 1.6340, -8.9872, 1, 1, 0.9544);
            IsPose(PartName.Smoke1, 1.8, 4.8144, -25.6769, 1, 1, 0.3181);
            IsPose(PartName.Drip1, 0.375, 0, 1.8596, 1, 1, 1);
            IsPose(PartName.Zz1, 1.95, 8.0240, -18.6649, 1, 1, 0.4241);
            IsPose(PartName.Breathe, 0.8, 0, 0, 1, 0.9719, 1);
            IsPose(PartName.Snooze, 1, 0, 0, 1, 0.9650, 1);
            IsPose(PartName.Bubble, 1.1, 0, 0, 0.6250, 0.6250, 0.75);
            IsPose(PartName.Bubble, 2.2, 0, 0, 1, 1, 0.75);
            IsPose(PartName.Bubble, 2.48, 0, 0, 0.95, 0.95, 0.75);
            IsPose(PartName.Blink, 4.3333, 0, 0, 1, 0.1217, 1);
            IsPose(PartName.Dart, 1.04, 0.8024, 0, 1, 1, 1);
        }

        public static void AllMovementsMatchTheDesign()
        {
            Check.Equal(24, AllParts.Length, "parts");
            Check.True(Movements.Select(m => m.Part).SequenceEqual(AllParts), "this test has a row for each part, in order");
            foreach (Movement m in Movements)
            {
                int compared = 0;
                for (int i = 0; i < 200; i++)
                {
                    double t = 0.0131 + i * 0.0997;
                    if (m.IsNearJump(t)) continue;
                    IsPose(m.At(t), CampfireMotion.PoseAt(m.Part, t), Close, m.Part + " at " + Text(t));
                    compared++;
                }
                Check.True(compared >= 180, m.Part + ": only " + compared + " of 200 times were compared");
            }
        }

        public static void DelayedPartsAreHiddenUntilTheirTurn()
        {
            foreach (Movement m in Movements)
            {
                if (m.Delay > 0)
                {
                    foreach (double t in new[] { 0, m.Delay / 2, m.Delay - 0.001 })
                    {
                        PartPose hidden = CampfireMotion.PoseAt(m.Part, t);
                        Check.Equal(0.0, hidden.Opacity, m.Part + " opacity at " + Text(t) + ", before its delay is over");
                        PartPose start = m.At(m.Delay);
                        start.Opacity = 0;
                        IsPose(start, hidden, Close, m.Part + " at " + Text(t) + ", before its delay is over");
                    }
                }
                double early = m.Delay + m.Period / 10;
                double opacity = CampfireMotion.PoseAt(m.Part, early).Opacity;
                if (m.Part == PartName.EyesHappy) Check.Equal(0.0, opacity, "the happy eyes come later");
                else Check.True(opacity > 0.05, m.Part + " should show at " + Text(early) + ", opacity is " + Text(opacity));
            }
            Check.Equal(7, Movements.Count(m => m.Delay > 0), "parts with a delay");
        }

        public static void MovementsRepeatForEver()
        {
            foreach (Movement m in Movements)
            {
                double later = Math.Round(Far / m.Period) * m.Period;
                for (int i = 0; i < 60; i++)
                {
                    double t = m.Delay + m.Period * (i + 0.37) / 60;
                    if (m.IsNearJump(t)) continue;
                    PartPose first = CampfireMotion.PoseAt(m.Part, t);
                    IsPose(first, CampfireMotion.PoseAt(m.Part, t + m.Period), 1e-4, m.Part + " one period after " + Text(t));
                    IsPose(first, CampfireMotion.PoseAt(m.Part, t + later), 1e-4, m.Part + " " + Text(later) + " s after " + Text(t));
                }
            }
        }

        public static void PosesAreAlwaysUsable()
        {
            foreach (Movement m in Movements)
            {
                // Both odd times and the exact ends of the periods and keyframes, where rounding could go wrong.
                List<double> times = new List<double>();
                foreach (double start in new[] { 0, Math.Round(Far / m.Period) * m.Period })
                    for (int i = 0; i <= 400; i++)
                    {
                        times.Add(start + i * m.Period / 200);
                        times.Add(start + i * 0.0737);
                        times.Add(start + m.Delay + i * m.Period);
                    }
                foreach (double t in times)
                {
                    PartPose p = CampfireMotion.PoseAt(m.Part, t);
                    string what = m.Part + " at " + Text(t);
                    foreach (double v in new[] { p.X, p.Y, p.ScaleX, p.ScaleY, p.Opacity })
                        Check.True(!double.IsNaN(v) && !double.IsInfinity(v), what + " is not a number");
                    Check.True(p.Opacity >= 0 && p.Opacity <= 1, what + ": opacity " + Text(p.Opacity));
                    if (m.Part == PartName.Bubble) Near(0.75, p.Opacity, what + " opacity");
                    if (m.Part == PartName.Glow)
                        Check.True(p.Opacity > 0.36 - 1e-6 && p.Opacity < 0.75 + 1e-6, what + ": opacity " + Text(p.Opacity));
                }
            }
        }

        public static void ExactlyOnePairOfEyes()
        {
            int happy = 0, frames = 0;
            for (double t = 0; t < 12; t = CampfireMotion.NextFrame(Stage.Low, t))
            {
                double open = CampfireMotion.ShownPose(PartName.EyesOpen, Stage.Low, t).Opacity;
                double closed = CampfireMotion.ShownPose(PartName.EyesHappy, Stage.Low, t).Opacity;
                Check.True((open == 1 && closed == 0) || (open == 0 && closed == 1),
                    "eyes at " + Text(t) + ": open " + Text(open) + ", happy " + Text(closed));
                if (closed == 1) happy++;
                if (++frames > 1000) throw new Exception("NextFrame doesn't get to 12 seconds");
            }
            Check.True(happy >= 12 && happy <= 24, "happy in " + happy + " of " + frames + " frames");
        }

        // ---- Frames

        public static void FramesAreAsAgreed()
        {
            foreach (Stage stage in Pictures.AllStages)
            {
                Same(0, CampfireMotion.FrameAt(stage, 0), stage + ", the first frame");
                double t = 0;
                for (int i = 1; i <= 3 * Frames[(int)stage].Length; i++)
                {
                    t = CampfireMotion.NextFrame(stage, t);
                    Same(FrameTime(stage, i), t, stage + ", frame " + i);
                }
            }
        }

        public static void NoFrameIsLostOrDoubled()
        {
            foreach (Stage stage in Pictures.AllStages)
            {
                int count = Frames[(int)stage].Length;
                foreach (int start in new[] { 0, (int)Math.Round(Far / Repeats[(int)stage]) * count })
                {
                    // Step by step, each with the number NextFrame gave.
                    double walk = CampfireMotion.FrameAt(stage, FrameTime(stage, start));
                    for (int i = start; i < start + 10 * count; i++)
                    {
                        double frame = FrameTime(stage, i), next = FrameTime(stage, i + 1);
                        string what = stage + ", frame " + i + " at " + Text(frame);
                        Same(frame, walk, what + ", step by step");
                        Same(walk, CampfireMotion.FrameAt(stage, walk), what + ": FrameAt(NextFrame)");
                        double following = CampfireMotion.NextFrame(stage, walk);
                        Check.True(following > walk, what + ": NextFrame doesn't move on");
                        walk = following;

                        foreach (double t in new[] { frame, frame - 0.0000005, (frame + next) / 2, next - 0.000002 })
                        {
                            Same(frame, CampfireMotion.FrameAt(stage, Math.Max(0, t)), what + ": FrameAt(" + Exact(t) + ")");
                            Same(next, CampfireMotion.NextFrame(stage, Math.Max(0, t)), what + ": NextFrame(" + Exact(t) + ")");
                            Check.True(CampfireMotion.FrameAt(stage, Math.Max(0, t)) <= Math.Max(0, t) + Noise,
                                what + ": FrameAt is after the time");
                        }
                    }
                }
            }
        }

        public static void FramesStayInTheBudget()
        {
            int[] most = { 280, 360, 360, 300 };
            foreach (Stage stage in Pictures.AllStages)
                foreach (double start in new[] { 0.0, 90000 })          // both are the start of a repeat in every stage
                {
                    int frames = 0;
                    for (double t = start; t < start + 60 - Noise; t = CampfireMotion.NextFrame(stage, t))
                        if (++frames > most[(int)stage]) break;
                    Check.True(frames <= most[(int)stage], stage + ": more than " + most[(int)stage] + " frames in 60 seconds");
                }
        }

        public static void FramesShowTheKeyMoments()
        {
            PartPose[] hop = ShownIn(PartName.Hop, Stage.Low, 0, 7);
            Check.True(hop.Any(p => Math.Abs(p.Y) < Close && Math.Abs(p.ScaleY - 0.94) < Close), "the squash before the hop");
            Check.True(hop.Any(p => Math.Abs(p.Y + 5) < Close && Math.Abs(p.ScaleY - 1.03) < Close), "the top of the hop");
            Check.True(hop.Any(p => Math.Abs(p.Y) < Close && Math.Abs(p.ScaleY - 0.96) < Close), "the landing");

            for (int blink = 0; blink < 5; blink++)
                Check.Equal(1, ShownIn(PartName.Blink, Stage.Medium, 27 * blink, 27).Count(p => p.ScaleY < 0.15),
                    "frames with closed eyes in blink " + blink);

            double[] shake = { -0.7, 0.7, -0.7, 0.7, -0.7, 0.7, 0, 0, 0, 0, 0, 0 };
            foreach (int repeat in new[] { 0, 1, 2, 50000 })
            {
                PartPose[] shiver = ShownIn(PartName.Shiver, Stage.High, 12 * repeat, 12);
                for (int i = 0; i < 12; i++) Near(shake[i], shiver[i].X, "shiver " + repeat + ", frame " + i);
            }
        }

        public static void SlowPartsKeepTheirPose()
        {
            foreach (Stage stage in Pictures.AllStages)
            {
                int count = Frames[(int)stage].Length;
                foreach (Movement m in Movements.Where(m => m.In(stage)))
                    foreach (int start in new[] { 0, (int)Math.Round(Far / Repeats[(int)stage]) * count })
                        for (int i = start; i < start + 6 * count; i++)
                        {
                            double frame = FrameTime(stage, i), next = FrameTime(stage, i + 1);
                            double changed = FrameTime(stage, i - i % count % Every(m.Part, stage));
                            foreach (double t in new[] { frame, Math.Max(0, frame - 0.0000005), (frame + next) / 2, next - 0.000002 })
                            {
                                PartPose shown = CampfireMotion.ShownPose(m.Part, stage, t);
                                if (m.Fits(changed, shown)) continue;
                                throw new Exception(stage + ", " + m.Part + " at " + Exact(t) + ": expected its pose of "
                                    + Text(changed) + ", " + Text(m.At(changed)) + ", got " + Text(shown));
                            }
                        }
            }
        }

        // ---- Place

        public static void PlaceGivesEveryPartItsPose()
        {
            Pictures.OnSta(delegate
            {
                CampfireView still = new CampfireView();
                CampfireView kept = new CampfireView();             // goes through all stages, so it could keep something
                foreach (bool night in new[] { false, true })
                    foreach (Stage stage in Pictures.AllStages)
                    {
                        ScreenModel model = Pictures.ModelFor(stage);
                        model.IsNight = night;
                        CampfireView fresh = new CampfireView();
                        fresh.Show(model);
                        kept.Show(model);
                        foreach (double t in new[] { 0, 0.33, 0.4, 1.3, 2.6, 7.77, 100000.4 })
                            foreach (CampfireView view in new[] { fresh, kept })
                            {
                                foreach (CampfirePart part in view.Parts.Where(p => !p.IsShown)) part.Move(1, 2, 1.1, 1.2, 0.3);
                                CampfireMotion.Place(view, t);
                                ArePlaced(view, still, stage, t, stage + (night ? " by night" : " by day") + " at " + Text(t));
                            }
                    }
            });
        }

        public static void PlaceKeepsOtherStatesStill()
        {
            Pictures.OnSta(delegate
            {
                CampfireView still = new CampfireView();
                CampfireView never = new CampfireView();
                foreach (CampfirePart part in never.Parts) part.Move(1, 2, 1.1, 1.2, 0.3);
                CampfireMotion.Place(never, 1.3);
                AreStill(never, still, "a view that was never shown");

                foreach (Stage stage in Pictures.AllStages)
                    foreach (ScreenState state in new[] { ScreenState.Faded, ScreenState.SignIn, ScreenState.Error })
                    {
                        CampfireView view = new CampfireView();
                        view.Show(Pictures.ModelFor(stage));
                        CampfireMotion.Place(view, 1.3);
                        ScreenModel model = Pictures.ModelFor(stage);
                        model.State = state;
                        view.Show(model);
                        CampfireMotion.Place(view, 1.3);
                        AreStill(view, still, stage + ", then " + state);
                    }
            });
        }

        // Every change of a part costs a redraw, also a change there and back.
        public static void PlaceTouchesOnlyWhatChanges()
        {
            Pictures.OnSta(delegate
            {
                foreach (Stage stage in Pictures.AllStages)
                {
                    CampfireView view = new CampfireView();
                    view.Show(Pictures.ModelFor(stage));
                    int[] changes = new int[AllParts.Length];
                    foreach (PartName name in AllParts)
                    {
                        int i = (int)name;
                        view.Part(name).Picture.Transform.Changed += delegate { changes[i]++; };
                    }
                    CampfireMotion.Place(view, 0);
                    Array.Clear(changes, 0, changes.Length);
                    CampfireMotion.Place(view, 0);
                    CampfireMotion.Place(view, 0.05);
                    Check.Equal(0, changes.Sum(), stage + ": changes when nothing has to change");
                    for (int frame = 1; frame < 60; frame++)
                    {
                        Matrix[] before = view.Parts.Select(p => p.Matrix).ToArray();
                        Array.Clear(changes, 0, changes.Length);
                        CampfireMotion.Place(view, FrameTime(stage, frame));
                        foreach (PartName name in AllParts)
                            Check.Equal(view.Part(name).Matrix == before[(int)name] ? 0 : 1, changes[(int)name],
                                stage + ", " + name + ": changes at frame " + frame);
                    }
                }
            });
        }

        public static void PosesReachThePicture()
        {
            Pictures.OnSta(delegate
            {
                double[] times = { 0.33, 0.5, 0.4, 1.4 };
                foreach (Stage stage in Pictures.AllStages)
                {
                    CampfireView view = new CampfireView();
                    view.Show(Pictures.ModelFor(stage));
                    Pictures.Shot still = Pictures.Render(view, Pictures.Close);
                    CampfireMotion.Place(view, 0);
                    Pictures.Shot first = Pictures.Render(view, Pictures.Close);
                    CampfireMotion.Place(view, times[(int)stage]);
                    Pictures.Shot second = Pictures.Render(view, Pictures.Close);
                    Pictures.IsOtherPicture(first, second, stage + " at 0 and at " + Text(times[(int)stage]));
                    if (stage != Stage.Low) continue;

                    // The jump lifts the body by 5 of its own units, which are 2 each. At the top it is also stretched
                    // by 3% of its height of 18 units, so its highest pixel goes up a little more.
                    double top = BodyTop(still), up = BodyTop(second);
                    Pictures.Near(46, top, 0.6, "top of the body");
                    Pictures.Near(46 - 10 - 0.03 * 18 * 2, up, 0.6, "top of the body in the hop");
                }
            });
        }

        // ---- Running, on a real dispatcher

        public static void RunningShowsTheFramesInOrder()
        {
            Together(Pictures.AllStages.Select(stage => (Func<Task>)(async delegate
            {
                Live live = new Live(stage);
                Follower follower = live.Start();
                await live.Run(3.2, follower.Look);
                follower.IsUpToDate(live.LongestGap);
                int possible = FramesUntil(stage, follower.Now);
                Check.True(follower.Changes <= possible + 1, stage + ": " + follower.Changes + " changes in " + possible + " frames");
                Check.True(follower.Changes >= possible / 3, stage + ": only " + follower.Changes + " changes in " + possible + " frames");
                live.Motion.Stop();
            })).ToArray());
        }

        // All four stages at once, on one dispatcher: a timer that ticks without a reason would add far more.
        public static void NothingRunsBetweenFrames()
        {
            Pictures.OnSta(delegate
            {
                Live[] lives = Pictures.AllStages.Select(stage => new Live(stage)).ToArray();
                foreach (Live live in lives) live.Start();
                // A timer may be a few milliseconds early and then has to wait once more, so twice as many is still fine.
                int possible = Pictures.AllStages.Sum(stage => FramesUntil(stage, 2.5));
                int moving = CountWork(2.5);
                Check.True(moving <= 2 * possible + 10, moving + " ticks for " + possible + " frames");
                Check.True(moving >= possible / 3, "only " + moving + " ticks for " + possible + " frames");

                foreach (Live live in lives) live.Show(live.View.ShownStage, ScreenState.Faded);
                CountWork(0.4);
                int faded = CountWork(1.5);
                Check.True(faded <= 20, "faded: " + faded + " ticks in 1.5 seconds, for 4 views that look once a second");

                foreach (Live live in lives) live.Motion.Stop();
                CountWork(0.1);
                int stopped = CountWork(0.6);                       // WPF may tidy up once
                Check.True(stopped <= 1, stopped + " ticks after Stop");
            });
        }

        public static void ABusyThreadIsNotCaughtUp()
        {
            Together(async delegate
            {
                Live live = new Live(Stage.High);
                Follower follower = live.Start();
                await live.Run(0.2, follower.Look);
                Thread.Sleep(1300);
                double awake = follower.Now;
                int changes = follower.Changes;
                await live.RunUntil(delegate { follower.Look(); return follower.Changes > changes; }, 1, "the first change after a busy second");
                Check.True(FrameTime(Stage.High, follower.Frame + 1) > awake - follower.StartTook - Noise,
                    "after a busy second it shows the frame of " + Text(FrameTime(Stage.High, follower.Frame))
                    + ", but it was already " + Text(awake));
                live.Motion.Stop();
            });
        }

        // ---- Start and Stop

        public static void StartPlacesThePartsAtOnce()
        {
            Pictures.OnSta(delegate
            {
                foreach (Stage stage in Pictures.AllStages)
                {
                    Live live = new Live(stage);
                    live.Motion.Start(live.View);
                    ArePlaced(live.View, live.Still, stage, 0, stage + " just after Start");
                    Check.Equal(1, Timers(), stage + ": timers after Start");
                    live.Motion.Stop();
                    Check.Equal(0, Timers(), stage + ": timers after Stop");
                }
            });
        }

        public static void StartNeedsAView()
        {
            Pictures.OnSta(delegate
            {
                try
                {
                    new CampfireMotion().Start(null);
                }
                catch (ArgumentNullException)
                {
                    Check.Equal(0, Timers(), "timers after Start(null)");
                    return;
                }
                throw new Exception("Start(null) should throw ArgumentNullException");
            });
        }

        public static void StopLeavesTheStillPicture()
        {
            Together(Pictures.AllStages.Select(stage => (Func<Task>)(async delegate
            {
                Live live = new Live(stage);
                Pictures.Shot before = Pictures.Render(live.View, Pictures.Close);
                live.Motion.Stop();                                 // before any Start
                AreStill(live.View, live.Still, stage + ", Stop before Start");

                Follower follower = live.Start();
                await live.Run(0.45, follower.Look);
                Pictures.IsOtherPicture(before, Pictures.Render(live.View, Pictures.Close), stage + " while moving");
                CampfirePart hidden = live.View.Parts.First(p => !p.IsShown);
                hidden.Move(1, 2, 1.1, 1.2, 0.3);
                live.Motion.Stop();
                AreStill(live.View, live.Still, stage + ", just after Stop");
                await live.Run(0.5, delegate { AreStill(live.View, live.Still, stage + ", some time after Stop"); });
                live.Motion.Stop();
                AreStill(live.View, live.Still, stage + ", Stop twice");
                Pictures.IsSamePicture(before, Pictures.Render(live.View, Pictures.Close), stage + " after Stop");

                follower = live.Start();                            // begins at time 0 again
                await live.Run(0.5, follower.Look);
                Check.True(follower.Changes > 0, stage + ": no motion after Stop and Start");
                live.Motion.Stop();
            })).ToArray());
        }

        public static void StartTwiceCarriesOn()
        {
            Together(async delegate
            {
                Live live = new Live(Stage.Low);
                Follower follower = live.Start();
                await live.Run(0.7, follower.Look);
                live.Motion.Start(live.View);
                follower.Look();
                Check.Equal(1, Timers(), "timers after a second Start");
                await live.Run(0.8, follower.Look);
                follower.IsUpToDate(live.LongestGap);

                // The second Start looks at the view at once, without waiting for the next frame.
                live.View.Show(Pictures.ModelFor(Stage.High));
                follower = live.Start();
                Check.Equal(1, Timers(), "timers after a third Start");
                await live.Run(0.5, follower.Look);
                Check.True(follower.Changes > 0, "no motion after a third Start");
                live.Motion.Stop();
                Check.Equal(0, Timers(), "timers after Stop");
            });
        }

        public static void StartWithAnotherViewLeavesTheFirst()
        {
            Together(async delegate
            {
                Live live = new Live(Stage.Low);
                CampfireView first = live.View;
                Follower follower = live.Start();
                await live.Run(0.4, follower.Look);

                live.View = new CampfireView();
                live.View.Show(Pictures.ModelFor(Stage.Medium));
                follower = live.Start();
                AreStill(first, live.Still, "the first view after Start with a second");
                Check.Equal(1, Timers(), "timers with a second view");
                await live.Run(0.7, delegate
                {
                    follower.Look();
                    AreStill(first, live.Still, "the first view while the second moves");
                });
                Check.True(follower.Changes > 0, "the second view doesn't move");
                live.Motion.Stop();
                AreStill(live.View, live.Still, "the second view after Stop");
            });
        }

        // ---- Show while it runs

        public static void NewNumbersDontDisturbTheMotion()
        {
            Together(Pictures.AllStages.Select(stage => (Func<Task>)(async delegate
            {
                Live live = new Live(stage);
                Follower follower = live.Start();
                for (int i = 1; i <= 4; i++)
                {
                    await live.Run(0.4, follower.Look);
                    ScreenModel model = Pictures.ModelFor(stage);
                    model.Logs = i;
                    model.Weekly.Left = 10 * i;
                    if (stage != Stage.Exhausted) model.FiveHour.Left += i;
                    model.IsNight = i % 2 == 0;
                    live.View.Show(model);
                    follower.Look();
                }
                await live.Run(0.4, follower.Look);
                follower.IsUpToDate(live.LongestGap);
                live.Motion.Stop();
            })).ToArray());
        }

        public static void AnotherStageStartsAtItsBeginning()
        {
            Stage[] from = { Stage.Low, Stage.Medium, Stage.High, Stage.Exhausted };
            Stage[] to = { Stage.High, Stage.Exhausted, Stage.Low, Stage.Medium };
            Together(from.Select((stage, i) => (Func<Task>)(async delegate
            {
                Live live = new Live(stage);
                await live.Run(0.55, live.Start().Look);
                live.Show(to[i], ScreenState.Live);
                Follower follower = await live.WaitForMotion(to[i], 0.35, stage + " to " + to[i]);
                await live.Run(0.8, follower.Look);
                Check.True(follower.Changes > 0, stage + " to " + to[i] + ": no motion");
                live.Motion.Stop();
            })).ToArray());
        }

        public static void OnlyALiveScreenMoves()
        {
            ScreenState[] others = { ScreenState.Faded, ScreenState.SignIn, ScreenState.Error };
            List<Func<Task>> works = others.Select((state, i) => (Func<Task>)(async delegate
            {
                Stage stage = Pictures.AllStages[i];
                string what = stage + ", " + state;
                Live live = new Live(stage);
                await live.Run(0.6, live.Start().Look);
                live.Show(stage, state);
                await live.RunUntil(delegate { return IsStill(live.View, live.Still); }, 0.35, what + ": still");
                await live.Run(1.3, delegate { AreStill(live.View, live.Still, what + ", some time later"); });

                live.Show(stage, ScreenState.Live);
                Follower follower = await live.WaitForMotion(stage, 1.2, what + ", then Live");
                await live.Run(0.6, follower.Look);
                Check.True(follower.Changes > 0, what + ", then Live: no motion");
                live.Motion.Stop();
            })).ToList();
            works.Add(async delegate
            {
                // Started before there are any numbers.
                Live live = new Live(Stage.Low);
                live.View = new CampfireView();
                live.Motion.Start(live.View);
                await live.Run(0.3, delegate { AreStill(live.View, live.Still, "before the first Show"); });
                live.Show(Stage.Low, ScreenState.Live);
                Follower follower = await live.WaitForMotion(Stage.Low, 1.2, "the first Show");
                await live.Run(0.4, follower.Look);
                live.Motion.Stop();
            });
            Together(works.ToArray());
        }

        // ---- The movements of docs/campfire.html, lines 39 to 54 and 89 to 135

        private enum Curve { Linear, Ease, InOut }

        private sealed class Movement
        {
            public PartName Part;
            public string Stages;
            public double Period, Delay;
            public Curve Curve = Curve.Ease;
            public double[] X, Y, ScaleX, ScaleY, Opacity;      // percent, value, percent, value and so on

            public bool In(Stage stage) { return Stages.Contains(stage.ToString()); }

            private bool IsEyes { get { return Part == PartName.EyesOpen || Part == PartName.EyesHappy; } }

            // Where the pose is different just before and just after.
            public bool IsNearJump(double t)
            {
                List<double> jumps = new List<double> { 0, Period };
                if (IsEyes) { jumps.Add(2.5); jumps.Add(3.78); }
                if (Part == PartName.Shiver) jumps.Add(0.48);
                double inPeriod = t < Delay ? t - Delay : (t - Delay) % Period;
                return jumps.Any(j => Math.Abs(inPeriod - j) < 0.001);
            }

            // At exactly a jump, rounding decides which side it is. Only the shiver has a rule for that.
            public bool Fits(double t, PartPose pose)
            {
                if (IsSame(At(t), pose, Close)) return true;
                return Part != PartName.Shiver && IsNearJump(t)
                    && (IsSame(At(t + Noise), pose, Close) || (t > Noise && IsSame(At(t - Noise), pose, Close)));
            }

            public PartPose At(double t)
            {
                double since = t - Delay;
                bool waiting = since < 0;
                double inPeriod = waiting ? 0 : since - Math.Floor(since / Period) * Period;
                PartPose pose = new PartPose
                {
                    X = Value(X, inPeriod, 0),
                    Y = Value(Y, inPeriod, 0),
                    ScaleX = Value(ScaleX, inPeriod, 1),
                    ScaleY = Value(ScaleY, inPeriod, 1),
                    Opacity = waiting ? 0 : Value(Opacity, inPeriod, 1)
                };
                if (IsEyes)
                {
                    bool happy = inPeriod >= 2.5 && inPeriod < 3.78;
                    pose.Opacity = happy == (Part == PartName.EyesHappy) ? 1 : 0;
                }
                if (Part == PartName.Shiver && inPeriod >= 0.48 - Noise) pose.X = 0;
                return pose;
            }

            private double Value(double[] track, double inPeriod, double without)
            {
                if (track == null) return without;
                double percent = inPeriod / Period * 100;
                int i = 0;
                while (i + 4 < track.Length && percent >= track[i + 2]) i += 2;
                double part = Math.Max(0, Math.Min(1, (percent - track[i]) / (track[i + 2] - track[i])));
                return track[i + 1] + (track[i + 3] - track[i + 1]) * Eased(part, Curve);
            }
        }

        private static readonly double[] SparkOpacity = { 0, 0, 20, 1, 100, 0 };
        private static readonly double[] SmokeOpacity = { 0, 0, 25, 0.75, 100, 0 };
        private static readonly double[] DripOpacity = { 0, 0, 25, 1, 75, 1, 100, 0 };
        private static readonly double[] ZzOpacity = { 0, 0, 25, 1, 100, 0 };
        private static readonly double[] EmberOpacity = { 0, 1, 50, 0.35, 100, 1 };
        private static readonly double[] BubbleScale = { 0, 0.25, 55, 1, 62, 0.95, 100, 0.25 };

        private static readonly Movement[] Movements =
        {
            new Movement { Part = PartName.Glow, Stages = "Low Medium High", Period = 1.4,
                Opacity = new[] { 0, 0.36, 50, 0.75, 100, 0.36 } },
            new Movement { Part = PartName.Ember1, Stages = "Exhausted", Period = 2.4, Opacity = EmberOpacity },
            new Movement { Part = PartName.Ember2, Stages = "Exhausted", Period = 3, Opacity = EmberOpacity },
            new Movement { Part = PartName.Flick, Stages = "Low Medium High", Period = 0.7,
                ScaleX = new[] { 0, 1, 30, 0.93, 65, 1.05, 100, 1 }, ScaleY = new[] { 0, 1, 30, 1.07, 65, 0.93, 100, 1 } },
            Rising(PartName.Spark1, "Low Medium", 1.8, 0, 4, 0, -22, SparkOpacity),
            Rising(PartName.Spark2, "Low Medium", 1.8, 0.6, 4, 0, -22, SparkOpacity),
            Rising(PartName.Spark3, "Low Medium", 1.8, 1.2, 4, 0, -22, SparkOpacity),
            Rising(PartName.Smoke1, "Exhausted", 3.6, 0, 6, 0, -32, SmokeOpacity),
            Rising(PartName.Smoke2, "Exhausted", 3.6, 1.1, 6, 0, -32, SmokeOpacity),
            Rising(PartName.Smoke3, "Exhausted", 3.6, 2.2, 6, 0, -32, SmokeOpacity),
            new Movement { Part = PartName.Hop, Stages = "Low", Period = 1.5,
                Y = new double[] { 0, 0, 10, 0, 22, -5, 34, 0, 40, 0, 100, 0 },
                ScaleY = new[] { 0, 1, 10, 0.94, 22, 1.03, 34, 0.96, 40, 1, 100, 1 } },
            new Movement { Part = PartName.EyesOpen, Stages = "Low", Period = 4 },
            new Movement { Part = PartName.EyesHappy, Stages = "Low", Period = 4 },
            new Movement { Part = PartName.Breathe, Stages = "Medium", Period = 3.2,
                ScaleY = new[] { 0, 1, 50, 0.965, 100, 1 } },
            new Movement { Part = PartName.Blink, Stages = "Medium", Period = 4.5,
                ScaleY = new[] { 0, 1, 93, 1, 96.5, 0.12, 100, 1 } },
            // Three shakes of the design's 0.16 seconds, then a rest up to 2 seconds.
            new Movement { Part = PartName.Shiver, Stages = "High", Period = 2, Curve = Curve.Linear,
                X = new[] { 0, -0.7, 4, 0.7, 8, -0.7, 12, 0.7, 16, -0.7, 20, 0.7, 24, -0.7 } },
            new Movement { Part = PartName.Dart, Stages = "High", Period = 2.6,
                X = new double[] { 0, 0, 38, 0, 42, 1, 64, 1, 68, 0, 100, 0 },
                Y = new double[] { 0, 0, 64, 0, 68, 1, 84, 1, 88, 0, 100, 0 } },
            Rising(PartName.Drip1, "High", 1.5, 0, 0, -1, 6, DripOpacity),
            Rising(PartName.Drip2, "High", 1.5, 0.75, 0, -1, 6, DripOpacity),
            new Movement { Part = PartName.Snooze, Stages = "Exhausted", Period = 4, Curve = Curve.InOut,
                ScaleY = new[] { 0, 1, 50, 0.93, 100, 1 } },
            new Movement { Part = PartName.Bubble, Stages = "Exhausted", Period = 4, Curve = Curve.InOut,
                ScaleX = BubbleScale, ScaleY = BubbleScale, Opacity = new[] { 0, 0.75, 100, 0.75 } },
            Rising(PartName.Zz1, "Exhausted", 3.9, 0, 10, 3, -24, ZzOpacity),
            Rising(PartName.Zz2, "Exhausted", 3.9, 1.3, 10, 3, -24, ZzOpacity),
            Rising(PartName.Zz3, "Exhausted", 3.9, 2.6, 10, 3, -24, ZzOpacity)
        };

        private static Movement Rising(PartName part, string stages, double period, double delay,
            double x, double fromY, double toY, double[] opacity)
        {
            return new Movement
            {
                Part = part, Stages = stages, Period = period, Delay = delay, Opacity = opacity,
                X = new[] { 0, 0, 100, x }, Y = new[] { 0, fromY, 100, toY }
            };
        }

        // The CSS curves, solved by halving.
        private static double Eased(double part, Curve curve)
        {
            if (curve == Curve.Linear) return part;
            double x1 = 0.25, y1 = 0.1, x2 = 0.25;
            if (curve == Curve.InOut) { x1 = 0.42; y1 = 0; x2 = 0.58; }
            double low = 0, high = 1;
            for (int i = 0; i < 50; i++)
            {
                double middle = (low + high) / 2;
                if (Bezier(middle, x1, x2) < part) low = middle;
                else high = middle;
            }
            return Bezier(low, y1, 1);
        }

        private static double Bezier(double s, double first, double second)
        {
            double r = 1 - s;
            return 3 * r * r * s * first + 3 * r * s * s * second + s * s * s;
        }

        // ---- The frames, in the order of Stage

        private static readonly double[] Repeats = { 1.5, 4.5, 2, 0.6 };

        private static readonly double[][] Frames =
        {
            new[] { 0, 0.15, 0.33, 0.51, 0.75, 1, 1.25 },
            Enumerable.Range(0, 27).Select(i => i / 6.0).ToArray(),
            new[] { 0, 0.08, 0.16, 0.24, 0.32, 0.4, 0.48, 0.75, 1, 1.25, 1.5, 1.75 },
            new[] { 0, 0.2, 0.4 }
        };

        private static double FrameTime(Stage stage, int frame)
        {
            double[] frames = Frames[(int)stage];
            return frame / frames.Length * Repeats[(int)stage] + frames[frame % frames.Length];
        }

        // The number of frames after the first one, up to this time.
        private static int FramesUntil(Stage stage, double seconds)
        {
            int frames = 0;
            while (FrameTime(stage, frames + 1) <= seconds) frames++;
            return frames;
        }

        private static int Every(PartName part, Stage stage)
        {
            switch (part)
            {
                case PartName.Glow: return stage == Stage.Medium ? 3 : 2;
                case PartName.Breathe:
                case PartName.Snooze:
                case PartName.Ember1:
                case PartName.Ember2: return 3;
                default: return 1;
            }
        }

        private static PartPose[] ShownIn(PartName part, Stage stage, int firstFrame, int count)
        {
            return Enumerable.Range(firstFrame, count)
                .Select(i => CampfireMotion.ShownPose(part, stage, FrameTime(stage, i))).ToArray();
        }

        // ---- Comparing

        private static string Text(double value) { return value.ToString("0.####", CultureInfo.InvariantCulture); }

        private static string Exact(double value) { return value.ToString("0.0000000", CultureInfo.InvariantCulture); }

        private static string Text(PartPose p)
        {
            return "x " + Text(p.X) + ", y " + Text(p.Y) + ", scale " + Text(p.ScaleX) + " by " + Text(p.ScaleY)
                + ", opacity " + Text(p.Opacity);
        }

        private static void Near(double expected, double actual, string what)
        {
            Check.True(Math.Abs(expected - actual) <= Close, what + ": expected " + Text(expected) + ", got " + Text(actual));
        }

        // The same time, apart from rounding.
        private static void Same(double expected, double actual, string what)
        {
            Check.True(Math.Abs(expected - actual) <= 1e-7, what + ": expected " + Exact(expected) + ", got " + Exact(actual));
        }

        private static bool IsSame(PartPose a, PartPose b, double within)
        {
            return Math.Abs(a.X - b.X) <= within && Math.Abs(a.Y - b.Y) <= within && Math.Abs(a.ScaleX - b.ScaleX) <= within
                && Math.Abs(a.ScaleY - b.ScaleY) <= within && Math.Abs(a.Opacity - b.Opacity) <= within;
        }

        private static void IsPose(PartPose expected, PartPose actual, double within, string what)
        {
            Check.True(IsSame(expected, actual, within), what + ": expected " + Text(expected) + ", got " + Text(actual));
        }

        private static void IsPose(PartName part, double t, double x, double y, double scaleX, double scaleY, double opacity)
        {
            PartPose expected = new PartPose { X = x, Y = y, ScaleX = scaleX, ScaleY = scaleY, Opacity = opacity };
            IsPose(expected, CampfireMotion.PoseAt(part, t), Close, part + " at " + Text(t));
        }

        // What is wrong with a part, or null.
        private static string Difference(CampfirePart part, Matrix matrix, double opacity)
        {
            const double noise = 1e-6;
            Matrix now = part.Matrix;
            if (Math.Abs(now.M11 - matrix.M11) < noise && Math.Abs(now.M22 - matrix.M22) < noise
                && Math.Abs(now.M12) < noise && Math.Abs(now.M21) < noise
                && Math.Abs(now.OffsetX - matrix.OffsetX) < noise && Math.Abs(now.OffsetY - matrix.OffsetY) < noise
                && Math.Abs(part.Opacity - opacity) < noise) return null;
            return part.Name + " should have matrix " + matrix.ToString(CultureInfo.InvariantCulture) + " and opacity "
                + Text(opacity) + ", but has " + now.ToString(CultureInfo.InvariantCulture) + " and " + Text(part.Opacity);
        }

        private static string FromStill(CampfireView view, CampfireView still)
        {
            return view.Parts.Select(p => Difference(p, still.Part(p.Name).Matrix, still.Part(p.Name).Opacity))
                .FirstOrDefault(d => d != null);
        }

        private static string FromPlaced(CampfireView view, CampfireView still, Stage stage, double seconds)
        {
            foreach (CampfirePart part in view.Parts)
            {
                string difference;
                if (part.IsShown)
                {
                    PartPose p = CampfireMotion.ShownPose(part.Name, stage, seconds);
                    Matrix matrix = new Matrix(p.ScaleX, 0, 0, p.ScaleY,
                        part.Origin.X + p.X - p.ScaleX * part.Origin.X, part.Origin.Y + p.Y - p.ScaleY * part.Origin.Y);
                    difference = Difference(part, matrix, p.Opacity);
                }
                else difference = Difference(part, still.Part(part.Name).Matrix, still.Part(part.Name).Opacity);
                if (difference != null) return difference;
            }
            return null;
        }

        private static bool IsStill(CampfireView view, CampfireView still) { return FromStill(view, still) == null; }

        private static void AreStill(CampfireView view, CampfireView still, string what)
        {
            string difference = FromStill(view, still);
            Check.True(difference == null, what + ": " + difference);
        }

        private static void ArePlaced(CampfireView view, CampfireView still, Stage stage, double seconds, string what)
        {
            string difference = FromPlaced(view, still, stage, seconds);
            Check.True(difference == null, what + ": " + difference);
        }

        // The highest pixel in the mascot's own colour, in the column F06's hop test uses.
        private static double BodyTop(Pictures.Shot shot)
        {
            double top = double.MaxValue;
            shot.Each(new Rect(125, 0, 2 / shot.Scale, 90), delegate(Pictures.Px p, int i)
            {
                if (p.A > 250 && p.IsNear(0xd97757, 3)) top = Math.Min(top, shot.Y(i));
            });
            return top;
        }

        // ---- Running

        // Side by side, to save time, but all on one thread: WPF can crash when several threads draw at the same time.
        private static void Together(params Func<Task>[] works)
        {
            Pictures.OnSta(delegate
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                DispatcherFrame frame = new DispatcherFrame();
                Task all = Task.WhenAll(works.Select(work => work()).ToArray());
                all.ContinueWith(delegate { frame.Continue = false; }, TaskScheduler.FromCurrentSynchronizationContext());
                Dispatcher.PushFrame(frame);
                if (all.IsFaulted) throw all.Exception.InnerException;
            });
        }

        // The running timers that belong to CampfireMotion on this thread. WPF keeps the list to itself.
        private static int Timers()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            FieldInfo list = typeof(Dispatcher).GetField("_timers", hidden);
            FieldInfo tick = typeof(DispatcherTimer).GetField("Tick", hidden);
            Check.True(list != null && tick != null, "this .NET keeps its timers somewhere else");
            return ((IEnumerable<DispatcherTimer>)list.GetValue(Dispatcher.CurrentDispatcher)).Count(delegate(DispatcherTimer t)
            {
                Delegate handler = (Delegate)tick.GetValue(t);
                Type type = handler == null ? null : handler.Method.DeclaringType;
                while (type != null && type != typeof(CampfireMotion)) type = type.DeclaringType;
                return type != null;
            });
        }

        // The pieces of work this thread's dispatcher does in this time. Every tick of a timer is one.
        private static int CountWork(double seconds)
        {
            int count = 0;
            DispatcherHookEventHandler done = delegate { count++; };
            DispatcherFrame frame = new DispatcherFrame();
            DispatcherTimer end = new DispatcherTimer(DispatcherPriority.Normal);
            end.Interval = TimeSpan.FromSeconds(seconds);
            end.Tick += delegate { end.Stop(); frame.Continue = false; };
            end.Start();
            Dispatcher.CurrentDispatcher.Hooks.OperationCompleted += done;
            Dispatcher.PushFrame(frame);
            Dispatcher.CurrentDispatcher.Hooks.OperationCompleted -= done;
            return Math.Max(0, count - 1);        // without the tick that ends it
        }

        // A view with its motion, on the dispatcher of this thread.
        private sealed class Live
        {
            public CampfireView View = new CampfireView();
            public readonly CampfireMotion Motion = new CampfireMotion();
            public readonly CampfireView Still = new CampfireView();
            public double LongestGap;                 // between two looks: how busy the machine is
            private readonly Stopwatch clock = Stopwatch.StartNew();
            private readonly Stage first;

            public Live(Stage stage)
            {
                first = stage;
                View.Show(Pictures.ModelFor(stage));
            }

            private double Now { get { return clock.Elapsed.TotalSeconds; } }

            public void Show(Stage stage, ScreenState state)
            {
                ScreenModel model = Pictures.ModelFor(stage);
                model.State = state;
                View.Show(model);
            }

            public Follower Start()
            {
                double before = Now;
                Motion.Start(View);
                Follower follower = new Follower(View, Still, View.ShownStage, clock, before, Now, 0);
                ArePlaced(View, Still, View.ShownStage, 0, first + ", just after Start");
                return follower;
            }

            public Task Run(double seconds, Action look)
            {
                double end = Now + seconds;
                return Loop(delegate { look(); return Now >= end; });
            }

            // Fails if it takes longer than this. A machine too busy to look gets the time it was away.
            public Task RunUntil(Func<bool> done, double seconds, string what)
            {
                double start = Now;
                LongestGap = 0;
                return Loop(delegate
                {
                    if (done()) return true;
                    Check.True(Now - start <= seconds + LongestGap + 0.02, what + ": not within " + Text(seconds) + " seconds");
                    return false;
                });
            }

            // After Show: the parts stand still, and then move from time 0 on.
            public async Task<Follower> WaitForMotion(Stage stage, double seconds, string what)
            {
                Follower follower = null;
                double last = Now;
                HashSet<PartName> shown = new HashSet<PartName>(View.Parts.Where(p => p.IsShown).Select(p => p.Name));
                await RunUntil(delegate
                {
                    double now = Now;
                    // Normally frame 0. More only if nobody looked for a while.
                    for (int i = 0; follower == null && FrameTime(stage, i) <= now - last + Early; i++)
                        if (FromPlaced(View, Still, stage, FrameTime(stage, i)) == null)
                            follower = new Follower(View, Still, stage, clock, last, now, i);
                    if (follower != null) return true;
                    foreach (CampfirePart part in View.Parts.Where(p => shown.Contains(p.Name)))
                    {
                        // The flame and glow of the stage before are in both stages, and may still be in their old pose.
                        if (part.Name <= PartName.Spark3) continue;
                        string difference = Difference(part, Still.Part(part.Name).Matrix, Still.Part(part.Name).Opacity);
                        Check.True(difference == null, what + ", neither still nor at time 0: " + difference);
                    }
                    last = now;
                    return false;
                }, seconds, what + ": motion from time 0");
                return follower;
            }

            private Task Loop(Func<bool> look)
            {
                TaskCompletionSource<bool> end = new TaskCompletionSource<bool>();
                DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Normal);
                timer.Interval = TimeSpan.FromMilliseconds(5);
                double last = Now;
                timer.Tick += delegate
                {
                    LongestGap = Math.Max(LongestGap, Now - last);
                    last = Now;
                    try
                    {
                        if (!look()) return;
                        timer.Stop();
                        end.SetResult(true);
                    }
                    catch (Exception e)
                    {
                        timer.Stop();
                        end.SetException(e);
                    }
                };
                timer.Start();
                return end.Task;
            }
        }

        // Checks at every look that the parts show one of the frames: the same as before or a later one, never one
        // that is still to come, apart from the 8 ms the motion adds because timers are not exact.
        // The motion's time 0 lies between earliest and latest on the clock.
        private sealed class Follower
        {
            private readonly CampfireView view, still;
            private readonly Stage stage;
            private readonly Stopwatch clock;
            private readonly double earliest, latest;

            public int Frame;
            public int Changes;

            public Follower(CampfireView view, CampfireView still, Stage stage, Stopwatch clock,
                double earliest, double latest, int frame)
            {
                this.view = view;
                this.still = still;
                this.stage = stage;
                this.clock = clock;
                this.earliest = earliest;
                this.latest = latest;
                Frame = frame;
            }

            public double Now { get { return clock.Elapsed.TotalSeconds - earliest; } }

            public double StartTook { get { return latest - earliest; } }

            public void Look()
            {
                double now = Now;
                string difference = FromPlaced(view, still, stage, FrameTime(stage, Frame));
                if (difference == null) return;
                int i = Frame + 1;
                for (; FrameTime(stage, i) <= now + Early; i++)
                {
                    if (FromPlaced(view, still, stage, FrameTime(stage, i)) != null) continue;
                    Frame = i;
                    Changes++;
                    return;
                }
                throw new Exception(stage + " at " + Text(now) + ": the parts show no frame from "
                    + Text(FrameTime(stage, Frame)) + " up to now. For " + Text(FrameTime(stage, i - 1)) + ", "
                    + (FromPlaced(view, still, stage, FrameTime(stage, i - 1)) ?? "all is well"));
            }

            // The frame on show is over by no more than a moment.
            public void IsUpToDate(double gap)
            {
                double late = Now - StartTook - FrameTime(stage, Frame + 1);
                Check.True(late < 0.1 + 2 * gap, stage + ": the picture is " + Text(late) + " s behind");
            }
        }
    }
}
