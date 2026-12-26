// The first scene: the forest campfire of docs/campfire.html. Its picture, and the frames and keyframes
// that move it (PLAN.md, F07). Everything is in the design's units.

using System;
using System.Windows;
using System.Windows.Media;

namespace Campfire
{
    // The campfire's parts, in the order of their index.
    public enum PartName
    {
        Glow, Ember1, Ember2, Flick, Spark1, Spark2, Spark3, Smoke1, Smoke2, Smoke3,
        Hop, EyesOpen, EyesHappy, Breathe, Blink, Shiver, Dart, Drip1, Drip2, Snooze, Bubble, Zz1, Zz2, Zz3
    }

    // The campfire's parts by name. Only right while the view shows the campfire.
    public static class CampfireParts
    {
        public static CampfirePart Part(this CampfireView view, PartName name)
        {
            return view.Part((int)name);
        }
    }

    public sealed class CampfireScene : Scene
    {
        private const double GlowOpacity = 0.36;

        private static readonly Matrix InView = Matrix.Identity;
        private static readonly Matrix InMascot = new Matrix(2, 0, 0, 2, 97, 58);

        private static readonly Brush White = Art.Fill("#ffffff");
        private static readonly Brush Amber = Art.Fill("#ffcb52");
        private static readonly Brush GlowFill = Art.Fill("#ffb14a");
        private static readonly Brush FaintGlowFill = Art.Fill("#ffb14a", 0.05);
        private static readonly Brush EmberFill = Art.Fill("#e0572f");
        private static readonly Brush SmokeFill = Art.Fill("#c9d2d4");
        private static readonly Brush Bark = Art.Fill("#8a5a35");
        private static readonly Brush Wood = Art.Fill("#d9a870");
        private static readonly Brush FlameOuter = Art.Fill("#f2762e");
        private static readonly Pen CrossedStick = Art.Line("#6b4527", 6, true);
        private static readonly Pen ToastStick = Art.Line("#5a3b22", 2);

        private static readonly Point[] LogPlaces =
        {
            new Point(1, 85), new Point(11.6, 85), new Point(22.2, 85), new Point(32.8, 85),
            new Point(6.3, 76), new Point(16.9, 76), new Point(27.5, 76)
        };

        private static readonly Geometry CrossedSticks = Art.Path("M50 92l32-6M50 86l32 6");

        private static readonly Drawing Flame = Art.Record(dc =>
        {
            dc.DrawGeometry(FlameOuter, null, Art.Path(
                "M0 0C-17 0-18-15-9-25c1 5 4 6 5 3C-6-32-1-40 5-46c-1 9 13 17 12 32C16-4 9 0 0 0z"));
            dc.DrawGeometry(Amber, null, Art.Path(
                "M1 0c-10 0-10-9-4-16 2 4 4 3 4 0 0-5 2-9 4-11 0 6 7 10 6 18C10-3 6 0 1 0z"));
        });

        private static readonly Drawing GoldenMarshmallow = Marshmallow(
            new Point(99, 78), new Point(82, 61), new Rect(77, 55, 9, 7), -42, new Point(81, 58), "#e8b27a", "#c98a4e");
        private static readonly Drawing FreshMarshmallow = Marshmallow(
            new Point(99, 80), new Point(84, 69), new Rect(79, 63, 9, 7), -35, new Point(83, 66), "#fff8ec", "#e3d3bb");

        private static readonly Drawing SleepLetter = Art.Record(dc =>
        {
            FormattedText text = CampfireView.Write("z", 9, FontWeights.Bold, White);
            Geometry letter = text.BuildGeometry(new Point(138, 62 - text.Baseline));
            dc.DrawGeometry(null, Art.Line("#1f2b30", 1.8), letter);
            dc.DrawGeometry(White, null, letter);
        });

        // ---- When the picture changes: seconds within one repeat ----

        private static readonly double[] LowFrames = { 0, 0.15, 0.33, 0.51, 0.75, 1, 1.25 };
        private static readonly double[] MediumFrames = SceneMotion.EvenSteps(27, 6);
        private static readonly double[] HighFrames = { 0, 0.08, 0.16, 0.24, 0.32, 0.4, 0.48, 0.75, 1, 1.25, 1.5, 1.75 };
        private static readonly double[] ExhaustedFrames = { 0, 0.2, 0.4 };

        public CampfireScene() : base(
            new CampfirePart(0, 0, 0, 0, GlowOpacity), // Glow
            new CampfirePart(0, 0, 0, 0, 1), // Ember1
            new CampfirePart(0, 0, 0, 0, 1), // Ember2
            new CampfirePart(1.22, 0, 0, 0, 1), // Flick
            new CampfirePart(0, 0, 3, -16, 0.4), // Spark1
            new CampfirePart(0, 0, 1, -5, 1), // Spark2
            new CampfirePart(0, 0, 2, -10, 0.75), // Spark3
            new CampfirePart(0, 0, 1.5, -8, 0.65), // Smoke1
            new CampfirePart(0, 0, 3, -17, 0.45), // Smoke2
            new CampfirePart(0, 0, 4.5, -26, 0.25), // Smoke3
            new CampfirePart(14, 18, 0, 0, 1), // Hop
            new CampfirePart(0, 0, 0, 0, 1), // EyesOpen
            new CampfirePart(0, 0, 0, 0, 0), // EyesHappy
            new CampfirePart(14, 18, 0, 0, 1), // Breathe
            new CampfirePart(13.5, 5.5, 0, 0, 1), // Blink
            new CampfirePart(0, 0, 0, 0, 1), // Shiver
            new CampfirePart(0, 0, 0, 0, 1), // Dart
            new CampfirePart(0, 0, 0, 0, 1), // Drip1
            new CampfirePart(0, 0, 0, 2, 1), // Drip2
            new CampfirePart(14, 18, 0, 0, 1), // Snooze
            new CampfirePart(11.9, 12.5, 0, 0, 0.75), // Bubble
            new CampfirePart(0, 0, 1, -2, 1), // Zz1
            new CampfirePart(0, 0, 4, -10, 0.8), // Zz2
            new CampfirePart(0, 0, 8, -19, 0.5) // Zz3
            )
        {
        }

        public override string Id { get { return "campfire"; } }
        public override string Name { get { return "Forest campfire"; } }

        // ---- The picture ----

        public override void Draw(ScenePainter paint, ScreenModel model, Stage stage, bool hasNumbers)
        {
            // From bottom to top.
            bool lit = stage != Stage.Exhausted;
            double fire = lit ? Math.Max(0, Math.Min(100, model.FiveHour.Left)) : 0;
            Drawing forest = Forest.Picture(model.IsNight, fire);
            Drawing glow = Glow(fire, lit ? GlowFill : FaintGlowFill);
            Drawing logs = Logs(hasNumbers ? model.Logs : 0);
            Drawing toast = stage == Stage.Low ? GoldenMarshmallow
                : stage == Stage.Medium ? FreshMarshmallow : null;

            Drawing still = Forest.Picture(model.IsNight, 0);
            double glowOpacity = lit ? GlowOpacity : 1;
            // One shadow for everything that never moves. The glow's shadow stays as in the still picture.
            paint.AddStillShadow(dc =>
            {
                dc.DrawDrawing(still);
                dc.PushOpacity(glowOpacity);
                dc.DrawDrawing(glow);
                dc.Pop();
                dc.DrawDrawing(logs);
                if (toast != null) dc.DrawDrawing(toast);
            });
            paint.AddStill(forest);
            if (lit) paint.AddPart((int)PartName.Glow, InView, glow, false, false);
            else paint.AddStill(glow);
            paint.AddStill(logs);
            if (lit) AddFire(paint, stage, fire);
            else AddEmbersAndSmoke(paint);
            AddMascot(paint, stage);
            if (toast != null) paint.AddStill(toast);
            if (!lit) AddSleepLetters(paint);
        }

        private void AddFire(ScenePainter paint, Stage stage, double fire)
        {
            double size = 0.42 + fire / 100 * 0.9;
            var inFlame = new Matrix(size, 0, 0, size, 66, 90);
            paint.AddPart((int)PartName.Flick, inFlame, Flame, true, false);
            if (stage == Stage.High) return;
            for (int i = 0; i < 3; i++)
            {
                var spark = new Rect(-6 + i * 6, -36, 2, 2);
                paint.AddPart((int)PartName.Spark1 + i, inFlame, Art.Record(dc => dc.DrawRectangle(Amber, null, spark)), true, false);
            }
        }

        // The embers lie on the sticks, so they need no shadow of their own.
        private void AddEmbersAndSmoke(ScenePainter paint)
        {
            paint.AddPart((int)PartName.Ember1, InView, Circle(EmberFill, 62, 88, 2.2), false, false);
            paint.AddPart((int)PartName.Ember2, InView, Circle(EmberFill, 70, 90, 1.6), false, false);
            for (int i = 0; i < 3; i++)
                paint.AddPart((int)PartName.Smoke1 + i, InView, Circle(SmokeFill, 63 + i * 3, 82, 3 + i), true, false);
        }

        private void AddMascot(ScenePainter paint, Stage stage)
        {
            switch (stage)
            {
                case Stage.Low:
                    paint.AddPart((int)PartName.Hop, InMascot, Mascot.LowBody, true, true);
                    paint.AddNested((int)PartName.Hop, (int)PartName.EyesOpen, Mascot.EyesOpen, true);
                    paint.AddNested((int)PartName.Hop, (int)PartName.EyesHappy, Mascot.EyesHappy, true);
                    break;
                case Stage.Medium:
                    paint.AddPart((int)PartName.Breathe, InMascot, Mascot.MediumBody, true, true);
                    paint.AddNested((int)PartName.Breathe, (int)PartName.Blink, Mascot.LidsAndEyes, true);
                    break;
                case Stage.High:
                    paint.AddPart((int)PartName.Shiver, InMascot, Mascot.HighBody, true, true);
                    paint.AddNested((int)PartName.Shiver, (int)PartName.Dart, Mascot.Pupils, true);
                    paint.AddPart((int)PartName.Drip1, InMascot, Mascot.Drop1, true, true);
                    paint.AddPart((int)PartName.Drip2, InMascot, Mascot.Drop2, true, true);
                    break;
                default:
                    paint.AddPart((int)PartName.Snooze, InMascot, Mascot.ExhaustedBody, true, true);
                    paint.AddPart((int)PartName.Bubble, InMascot, Mascot.Bubble, true, false);
                    break;
            }
        }

        private void AddSleepLetters(ScenePainter paint)
        {
            for (int i = 0; i < 3; i++) paint.AddPart((int)PartName.Zz1 + i, InView, SleepLetter, true, false);
        }

        private static Drawing Glow(double fire, Brush fill)
        {
            return Art.Record(dc =>
                dc.DrawEllipse(fill, null, new Point(72, 93), 26 + fire * 0.42, 5 + fire * 0.04));
        }

        // The logs of the week, and the crossed sticks that are always there.
        private static Drawing Logs(int count)
        {
            int shown = Math.Max(0, Math.Min(LogPlaces.Length, count));
            return Art.Record(dc =>
            {
                for (int i = 0; i < shown; i++)
                {
                    var center = new Point(LogPlaces[i].X + 5, LogPlaces[i].Y + 4);
                    dc.DrawEllipse(Bark, null, center, 5.3, 5.3);
                    dc.DrawEllipse(Wood, null, center, 3.3, 3.3);
                    dc.DrawEllipse(Bark, null, center, 1.2, 1.2);
                }
                dc.DrawGeometry(null, CrossedStick, CrossedSticks);
            });
        }

        private static Drawing Marshmallow(Point hand, Point tip, Rect shape, double angle, Point turn,
            string fill, string edge)
        {
            return Art.Record(dc =>
            {
                dc.DrawLine(ToastStick, hand, tip);
                dc.PushTransform(new RotateTransform(angle, turn.X, turn.Y));
                dc.DrawRoundedRectangle(Art.Fill(fill), Art.Line(edge, 1), shape, 2, 2);
                dc.Pop();
            });
        }

        private static Drawing Circle(Brush fill, double x, double y, double radius)
        {
            return Art.Record(dc => dc.DrawEllipse(fill, null, new Point(x, y), radius, radius));
        }

        // ---- Frames ----

        public override double FrameAt(Stage stage, double seconds)
        {
            return SceneMotion.FrameAt(Frames(stage), Repeat(stage), seconds);
        }

        public override double NextFrame(Stage stage, double seconds)
        {
            return SceneMotion.NextFrame(Frames(stage), Repeat(stage), seconds);
        }

        public override PartPose ShownPose(int part, Stage stage, double seconds)
        {
            double[] frames = Frames(stage);
            double start;
            int index = SceneMotion.Find(frames, Repeat(stage), seconds, out start);
            index -= index % EveryNth((PartName)part, stage);
            return PoseAt((PartName)part, start + frames[index]);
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
                    p = SceneMotion.Phase(seconds, 1.4);
                    pose.Opacity = SceneMotion.Key(p, SceneMotion.Ease, 0, 0.36, 0.5, 0.75, 1, 0.36);
                    break;
                case PartName.Ember1:
                    p = SceneMotion.Phase(seconds, 2.4);
                    pose.Opacity = SceneMotion.Key(p, SceneMotion.Ease, 0, 1, 0.5, 0.35, 1, 1);
                    break;
                case PartName.Ember2:
                    p = SceneMotion.Phase(seconds, 3);
                    pose.Opacity = SceneMotion.Key(p, SceneMotion.Ease, 0, 1, 0.5, 0.35, 1, 1);
                    break;
                case PartName.Flick:
                    p = SceneMotion.Phase(seconds, 0.7);
                    pose.ScaleX = SceneMotion.Key(p, SceneMotion.Ease, 0, 1, 0.30, 0.93, 0.65, 1.05, 1, 1);
                    pose.ScaleY = SceneMotion.Key(p, SceneMotion.Ease, 0, 1, 0.30, 1.07, 0.65, 0.93, 1, 1);
                    break;
                case PartName.Spark1: Spark(ref pose, seconds, 0); break;
                case PartName.Spark2: Spark(ref pose, seconds, 0.6); break;
                case PartName.Spark3: Spark(ref pose, seconds, 1.2); break;
                case PartName.Smoke1: Smoke(ref pose, seconds, 0); break;
                case PartName.Smoke2: Smoke(ref pose, seconds, 1.1); break;
                case PartName.Smoke3: Smoke(ref pose, seconds, 2.2); break;
                case PartName.Hop:
                    p = SceneMotion.Phase(seconds, 1.5);
                    pose.Y = SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 0.10, 0, 0.22, -5, 0.34, 0, 0.40, 0, 1, 0);
                    pose.ScaleY = SceneMotion.Key(p, SceneMotion.Ease, 0, 1, 0.10, 0.94, 0.22, 1.03, 0.34, 0.96, 0.40, 1, 1, 1);
                    break;
                case PartName.EyesOpen:
                    pose.Opacity = Squinting(seconds) ? 0 : 1;
                    break;
                case PartName.EyesHappy:
                    pose.Opacity = Squinting(seconds) ? 1 : 0;
                    break;
                case PartName.Breathe:
                    p = SceneMotion.Phase(seconds, 3.2);
                    pose.ScaleY = SceneMotion.Key(p, SceneMotion.Ease, 0, 1, 0.5, 0.965, 1, 1);
                    break;
                case PartName.Blink:
                    p = SceneMotion.Phase(seconds, 4.5);
                    pose.ScaleY = SceneMotion.Key(p, SceneMotion.Ease, 0, 1, 0.93, 1, 0.965, 0.12, 1, 1);
                    break;
                case PartName.Shiver:
                    pose.X = Shiver(seconds);
                    break;
                case PartName.Dart:
                    p = SceneMotion.Phase(seconds, 2.6);
                    pose.X = SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 0.38, 0, 0.42, 1, 0.64, 1, 0.68, 0, 0.84, 0, 0.88, 0, 1, 0);
                    pose.Y = SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 0.38, 0, 0.42, 0, 0.64, 0, 0.68, 1, 0.84, 1, 0.88, 0, 1, 0);
                    break;
                case PartName.Drip1: Drip(ref pose, seconds, 0); break;
                case PartName.Drip2: Drip(ref pose, seconds, 0.75); break;
                case PartName.Snooze:
                    p = SceneMotion.Phase(seconds, 4);
                    pose.ScaleY = SceneMotion.Key(p, SceneMotion.InOut, 0, 1, 0.5, 0.93, 1, 1);
                    break;
                case PartName.Bubble:
                    p = SceneMotion.Phase(seconds, 4);
                    pose.ScaleX = pose.ScaleY = SceneMotion.Key(p, SceneMotion.InOut, 0, 0.25, 0.55, 1, 0.62, 0.95, 1, 0.25);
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
            double p = SceneMotion.Phase(seconds - delay, 1.8);
            pose.X = SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 1, 4);
            pose.Y = SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 1, -22);
            pose.Opacity = seconds < delay ? 0 : SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 0.20, 1, 1, 0);
        }

        private static void Smoke(ref PartPose pose, double seconds, double delay)
        {
            double p = SceneMotion.Phase(seconds - delay, 3.6);
            pose.X = SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 1, 6);
            pose.Y = SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 1, -32);
            pose.Opacity = seconds < delay ? 0 : SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 0.25, 0.75, 1, 0);
        }

        private static void Drip(ref PartPose pose, double seconds, double delay)
        {
            double p = SceneMotion.Phase(seconds - delay, 1.5);
            pose.Y = SceneMotion.Key(p, SceneMotion.Ease, 0, -1, 1, 6);
            pose.Opacity = seconds < delay ? 0 : SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 0.25, 1, 0.75, 1, 1, 0);
        }

        private static void Zz(ref PartPose pose, double seconds, double delay)
        {
            double p = SceneMotion.Phase(seconds - delay, 3.9);
            pose.X = SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 1, 10);
            pose.Y = SceneMotion.Key(p, SceneMotion.Ease, 0, 3, 1, -24);
            pose.Opacity = seconds < delay ? 0 : SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 0.25, 1, 1, 0);
        }

        private static bool Squinting(double seconds)
        {
            double p = SceneMotion.Phase(seconds, 4);
            return p >= 0.625 && p < 0.945;
        }

        // Three shakes of 0.16 s, left to right and back in straight lines, then a rest.
        private static double Shiver(double seconds)
        {
            double time = SceneMotion.Phase(seconds, 2) * 2;
            if (time > 0.48 - SceneMotion.Rounding) return 0;
            double p = SceneMotion.Phase(time, 0.16);
            return SceneMotion.Key(p, SceneMotion.Linear, 0, -0.7, 0.5, 0.7, 1, -0.7);
        }
    }
}
