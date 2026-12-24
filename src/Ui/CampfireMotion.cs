// Moves the parts of the campfire as docs/campfire.html does, in a few steps a second (PLAN.md, F07).
// One redraw of the see-through window costs a few milliseconds, so all parts of a stage change on the
// same frames, one timer sleeps from one frame to the next, and a part is only touched when its pose changes.
// No WPF animations and no CompositionTarget.Rendering: both redraw 60 times a second.

using System;
using System.Diagnostics;
using System.Windows.Media;
using System.Windows.Threading;

namespace Campfire
{
    public struct PartPose { public double X, Y, ScaleX, ScaleY, Opacity; }   // the arguments of CampfirePart.Move

    public sealed class CampfireMotion
    {
        private const double Rounding = 0.000001;      // a time this close before a frame counts as the frame
        private const double TimerSlack = 0.008;       // Windows timers can fire a little early or late
        private const double ShortestWait = 0.001;
        private const double LookAgain = 1;            // while nothing moves

        // ---- When the picture changes: seconds within one repeat ----

        private static readonly double[] LowFrames = { 0, 0.15, 0.33, 0.51, 0.75, 1, 1.25 };
        private static readonly double[] MediumFrames = EvenSteps(27, 6);
        private static readonly double[] HighFrames = { 0, 0.08, 0.16, 0.24, 0.32, 0.4, 0.48, 0.75, 1, 1.25, 1.5, 1.75 };
        private static readonly double[] ExhaustedFrames = { 0, 0.2, 0.4 };

        private CampfireView view;                     // null while stopped
        private DispatcherTimer timer;
        private readonly Stopwatch clock = new Stopwatch();
        private bool live;                             // what the view showed at the last look
        private Stage stage;
        private double frame;                          // the frame on the screen

        public void Start(CampfireView view)
        {
            if (view == null) throw new ArgumentNullException("view");
            view.VerifyAccess();
            if (view == this.view)
            {
                Look();
                return;
            }

            Stop();
            this.view = view;
            timer = new DispatcherTimer(DispatcherPriority.Normal, view.Dispatcher);
            timer.Tick += delegate { Look(); };
            Begin();
            Wait(0);
            timer.Start();
        }

        public void Stop()
        {
            if (view == null) return;
            timer.Stop();
            timer = null;
            clock.Reset();
            foreach (CampfirePart part in view.Parts) part.Still();
            view = null;
        }

        // The view has no event, so every tick reads what it shows.
        private void Look()
        {
            if (view == null) return;
            bool nowLive = view.ShownState == ScreenState.Live;
            double time = clock.Elapsed.TotalSeconds + TimerSlack;

            if (nowLive != live || (nowLive && view.ShownStage != stage))
            {
                Begin();
                time = 0;
            }
            else if (live)
            {
                double latest = FrameAt(stage, time);
                if (latest != frame)
                {
                    frame = latest;
                    Place(view, time);
                }
            }
            Wait(time);
        }

        // Time starts at 0, with the parts where they are then.
        private void Begin()
        {
            live = view.ShownState == ScreenState.Live;
            stage = view.ShownStage;
            frame = 0;
            clock.Restart();
            Place(view, 0);
        }

        // Sleeps until the frame after the one just placed.
        private void Wait(double placed)
        {
            double wait = LookAgain;
            if (live) wait = Math.Max(ShortestWait, NextFrame(stage, placed) - clock.Elapsed.TotalSeconds);
            timer.Interval = TimeSpan.FromSeconds(wait);
        }

        public static void Place(CampfireView view, double seconds)
        {
            bool live = view.ShownState == ScreenState.Live;
            foreach (CampfirePart part in view.Parts)
            {
                // WPF does not redraw for a value that is already there, so Still needs no test of its own.
                if (!live || !part.IsShown)
                {
                    part.Still();
                    continue;
                }
                PartPose pose = ShownPose(part.Name, view.ShownStage, seconds);
                if (!IsAt(part, pose)) part.Move(pose.X, pose.Y, pose.ScaleX, pose.ScaleY, pose.Opacity);
            }
        }

        // The matrix is the one CampfirePart.Move builds.
        private static bool IsAt(CampfirePart part, PartPose pose)
        {
            var wanted = new Matrix(pose.ScaleX, 0, 0, pose.ScaleY,
                part.Origin.X + pose.X - pose.ScaleX * part.Origin.X,
                part.Origin.Y + pose.Y - pose.ScaleY * part.Origin.Y);
            return part.Matrix == wanted && part.Opacity == pose.Opacity;
        }

        // ---- Frames ----

        public static double FrameAt(Stage stage, double seconds)
        {
            double[] frames = Frames(stage);
            double start;
            int index = Find(stage, seconds, out start);
            return start + frames[index];
        }

        public static double NextFrame(Stage stage, double seconds)
        {
            double[] frames = Frames(stage);
            double start;
            int next = Find(stage, seconds, out start) + 1;
            return next < frames.Length ? start + frames[next] : start + Repeat(stage);
        }

        public static PartPose ShownPose(PartName part, Stage stage, double seconds)
        {
            double[] frames = Frames(stage);
            double start;
            int index = Find(stage, seconds, out start);
            index -= index % EveryNth(part, stage);
            return PoseAt(part, start + frames[index]);
        }

        // The last frame at or before seconds: its place in the repeat, and when that repeat started.
        private static int Find(Stage stage, double seconds, out double start)
        {
            double[] frames = Frames(stage);
            double repeat = Repeat(stage);
            start = Math.Floor((seconds + Rounding) / repeat) * repeat;
            int index = frames.Length - 1;
            while (index > 0 && start + frames[index] > seconds + Rounding) index--;
            return index;
        }

        private static double[] Frames(Stage stage)
        {
            switch (stage)
            {
                case Stage.Low: return LowFrames;
                case Stage.Medium: return MediumFrames;
                case Stage.High: return HighFrames;
                default: return ExhaustedFrames;
            }
        }

        private static double Repeat(Stage stage)
        {
            switch (stage)
            {
                case Stage.Low: return 1.5;
                case Stage.Medium: return 4.5;
                case Stage.High: return 2;
                default: return 0.6;
            }
        }

        private static double[] EvenSteps(int count, int perSecond)
        {
            var steps = new double[count];
            for (int i = 0; i < count; i++) steps[i] = (double)i / perSecond;
            return steps;
        }

        // Slow parts change only at every n-th frame of the repeat.
        private static int EveryNth(PartName part, Stage stage)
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

        // ---- Movements: the keyframes of docs/campfire.html ----
        // Key takes pairs of position (0 to 1 of the period) and value.

        public static PartPose PoseAt(PartName part, double seconds)
        {
            var pose = new PartPose { ScaleX = 1, ScaleY = 1, Opacity = 1 };
            double p;
            switch (part)
            {
                case PartName.Glow:
                    p = Phase(seconds, 1.4);
                    pose.Opacity = Key(p, Ease, 0, 0.36, 0.5, 0.75, 1, 0.36);
                    break;
                case PartName.Ember1:
                    p = Phase(seconds, 2.4);
                    pose.Opacity = Key(p, Ease, 0, 1, 0.5, 0.35, 1, 1);
                    break;
                case PartName.Ember2:
                    p = Phase(seconds, 3);
                    pose.Opacity = Key(p, Ease, 0, 1, 0.5, 0.35, 1, 1);
                    break;
                case PartName.Flick:
                    p = Phase(seconds, 0.7);
                    pose.ScaleX = Key(p, Ease, 0, 1, 0.30, 0.93, 0.65, 1.05, 1, 1);
                    pose.ScaleY = Key(p, Ease, 0, 1, 0.30, 1.07, 0.65, 0.93, 1, 1);
                    break;
                case PartName.Spark1: Spark(ref pose, seconds, 0); break;
                case PartName.Spark2: Spark(ref pose, seconds, 0.6); break;
                case PartName.Spark3: Spark(ref pose, seconds, 1.2); break;
                case PartName.Smoke1: Smoke(ref pose, seconds, 0); break;
                case PartName.Smoke2: Smoke(ref pose, seconds, 1.1); break;
                case PartName.Smoke3: Smoke(ref pose, seconds, 2.2); break;
                case PartName.Hop:
                    p = Phase(seconds, 1.5);
                    pose.Y = Key(p, Ease, 0, 0, 0.10, 0, 0.22, -5, 0.34, 0, 0.40, 0, 1, 0);
                    pose.ScaleY = Key(p, Ease, 0, 1, 0.10, 0.94, 0.22, 1.03, 0.34, 0.96, 0.40, 1, 1, 1);
                    break;
                case PartName.EyesOpen:
                    pose.Opacity = Squinting(seconds) ? 0 : 1;
                    break;
                case PartName.EyesHappy:
                    pose.Opacity = Squinting(seconds) ? 1 : 0;
                    break;
                case PartName.Breathe:
                    p = Phase(seconds, 3.2);
                    pose.ScaleY = Key(p, Ease, 0, 1, 0.5, 0.965, 1, 1);
                    break;
                case PartName.Blink:
                    p = Phase(seconds, 4.5);
                    pose.ScaleY = Key(p, Ease, 0, 1, 0.93, 1, 0.965, 0.12, 1, 1);
                    break;
                case PartName.Shiver:
                    pose.X = Shiver(seconds);
                    break;
                case PartName.Dart:
                    p = Phase(seconds, 2.6);
                    pose.X = Key(p, Ease, 0, 0, 0.38, 0, 0.42, 1, 0.64, 1, 0.68, 0, 0.84, 0, 0.88, 0, 1, 0);
                    pose.Y = Key(p, Ease, 0, 0, 0.38, 0, 0.42, 0, 0.64, 0, 0.68, 1, 0.84, 1, 0.88, 0, 1, 0);
                    break;
                case PartName.Drip1: Drip(ref pose, seconds, 0); break;
                case PartName.Drip2: Drip(ref pose, seconds, 0.75); break;
                case PartName.Snooze:
                    p = Phase(seconds, 4);
                    pose.ScaleY = Key(p, InOut, 0, 1, 0.5, 0.93, 1, 1);
                    break;
                case PartName.Bubble:
                    p = Phase(seconds, 4);
                    pose.ScaleX = pose.ScaleY = Key(p, InOut, 0, 0.25, 0.55, 1, 0.62, 0.95, 1, 0.25);
                    pose.Opacity = 0.75;
                    break;
                case PartName.Zz1: Zz(ref pose, seconds, 0); break;
                case PartName.Zz2: Zz(ref pose, seconds, 1.3); break;
                case PartName.Zz3: Zz(ref pose, seconds, 2.6); break;
            }
            return pose;
        }

        private static void Spark(ref PartPose pose, double seconds, double delay)
        {
            double p = Phase(seconds - delay, 1.8);
            pose.X = Key(p, Ease, 0, 0, 1, 4);
            pose.Y = Key(p, Ease, 0, 0, 1, -22);
            pose.Opacity = seconds < delay ? 0 : Key(p, Ease, 0, 0, 0.20, 1, 1, 0);
        }

        private static void Smoke(ref PartPose pose, double seconds, double delay)
        {
            double p = Phase(seconds - delay, 3.6);
            pose.X = Key(p, Ease, 0, 0, 1, 6);
            pose.Y = Key(p, Ease, 0, 0, 1, -32);
            pose.Opacity = seconds < delay ? 0 : Key(p, Ease, 0, 0, 0.25, 0.75, 1, 0);
        }

        private static void Drip(ref PartPose pose, double seconds, double delay)
        {
            double p = Phase(seconds - delay, 1.5);
            pose.Y = Key(p, Ease, 0, -1, 1, 6);
            pose.Opacity = seconds < delay ? 0 : Key(p, Ease, 0, 0, 0.25, 1, 0.75, 1, 1, 0);
        }

        private static void Zz(ref PartPose pose, double seconds, double delay)
        {
            double p = Phase(seconds - delay, 3.9);
            pose.X = Key(p, Ease, 0, 0, 1, 10);
            pose.Y = Key(p, Ease, 0, 3, 1, -24);
            pose.Opacity = seconds < delay ? 0 : Key(p, Ease, 0, 0, 0.25, 1, 1, 0);
        }

        private static bool Squinting(double seconds)
        {
            double p = Phase(seconds, 4);
            return p >= 0.625 && p < 0.945;
        }

        // Three shakes of 0.16 s, left to right and back in straight lines, then a rest.
        private static double Shiver(double seconds)
        {
            double time = Phase(seconds, 2) * 2;
            if (time > 0.48 - Rounding) return 0;
            double p = Phase(time, 0.16);
            return Key(p, Linear, 0, -0.7, 0.5, 0.7, 1, -0.7);
        }

        // The part of the period that has passed, 0 up to 1. Before its delay is over a part stands at 0.
        private static double Phase(double sinceDelay, double period)
        {
            if (sinceDelay < 0) return 0;
            double periods = sinceDelay / period;
            return periods - Math.Floor(periods);
        }

        // ---- Keyframes and easing ----

        // As in CSS, each interval between two keyframes is eased on its own.
        private static double Key(double p, Func<double, double> ease, params double[] keys)
        {
            int to = 2;
            while (to < keys.Length - 2 && p >= keys[to]) to += 2;
            double into = (p - keys[to - 2]) / (keys[to] - keys[to - 2]);
            return keys[to - 1] + (keys[to + 1] - keys[to - 1]) * ease(into);
        }

        private static double Linear(double x)
        {
            return x;
        }

        private static double Ease(double x)
        {
            return CubicBezier(0.25, 0.1, 0.25, 1, x);
        }

        private static double InOut(double x)
        {
            return CubicBezier(0.42, 0, 0.58, 1, x);
        }

        // CSS cubic-bezier: finds where the curve reaches x, by halving, and gives its height there.
        private static double CubicBezier(double x1, double y1, double x2, double y2, double x)
        {
            double low = 0, high = 1;
            for (int i = 0; i < 25; i++)
            {
                double middle = (low + high) / 2;
                if (Curve(x1, x2, middle) < x) low = middle;
                else high = middle;
            }
            return Curve(y1, y2, (low + high) / 2);
        }

        // One coordinate of a curve from 0 to 1 with the control values a and b.
        private static double Curve(double a, double b, double s)
        {
            double r = 1 - s;
            return 3 * r * r * s * a + 3 * r * s * s * b + s * s * s;
        }
    }
}
