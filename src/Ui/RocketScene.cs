// The Rocket scene (PLAN.md, F29): a little rocket hovers over the moon, then lands and goes quiet.
// The flame shows the 5-hour limit and the fuel cans show the week. Everything is in the design's units.

using System;
using System.Windows;
using System.Windows.Media;

namespace Campfire
{
    // The rocket scene's parts, in the order of their index.
    public enum RocketPart
    {
        Glow, Flame, Rocket, Smoke1, Smoke2,
        Hop, EyesOpen, EyesHappy, Breathe, Blink, Shiver, Dart, Drip1, Drip2, Snooze, Bubble, Zz1, Zz2, Zz3
    }

    public sealed class RocketScene : Scene
    {
        private const double FrameLength = 0.2;     // five frames a second in every stage
        private const double GlowOpacity = 0.6;

        private static readonly Matrix InView = Matrix.Identity;
        private static readonly Matrix InMascot = new Matrix(2, 0, 0, 2, 97, 58);

        private static readonly Brush White = Art.Fill("#ffffff");

        private static readonly Drawing DayScenery = Scenery(false);
        private static readonly Drawing NightScenery = Scenery(true);
        private static readonly Drawing Ship = Hull();
        private static readonly Drawing Puff = Art.Record(dc =>
            dc.DrawEllipse(Art.Fill("#c9d2d4"), null, new Point(0, 88), 3, 3));
        private static readonly Drawing AwakeDome = Dome(52, 40);
        private static readonly Drawing SleepingDome = Dome(66, 30);

        private static readonly Drawing SleepLetter = Art.Record(dc =>
        {
            FormattedText text = CampfireView.Write("z", 9, FontWeights.Bold, White);
            Geometry letter = text.BuildGeometry(new Point(138, 62 - text.Baseline));
            dc.DrawGeometry(null, Art.Line("#1f2b30", 1.8), letter);
            dc.DrawGeometry(White, null, letter);
        });

        public RocketScene() : base(
            new CampfirePart(0, 0, 0, 0, GlowOpacity), // Glow
            new CampfirePart(0, -10, 0, 0, 1), // Flame, stretching from just above its top
            new CampfirePart(0, 0, 0, 0, 1), // Rocket
            new CampfirePart(0, 0, 1.5, -8, 0.65), // Smoke1
            new CampfirePart(0, 0, 3, -17, 0.45), // Smoke2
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

        public override string Id { get { return "rocket"; } }
        public override string Name { get { return "Rocket"; } }

        // ---- The picture ----

        public override void Draw(ScenePainter paint, ScreenModel model, Stage stage, bool hasNumbers)
        {
            bool flying = stage != Stage.Exhausted;
            double left = flying ? Math.Max(0, Math.Min(100, model.FiveHour.Left)) : 0;
            Drawing scenery = model.IsNight ? NightScenery : DayScenery;
            Drawing cans = Cans(hasNumbers ? model.Logs : 0);

            paint.AddStillShadow(dc =>
            {
                dc.DrawDrawing(scenery);
                if (!flying)
                {
                    dc.PushTransform(new TranslateTransform(64, 93));
                    dc.DrawDrawing(Ship);
                    dc.Pop();
                }
                dc.DrawDrawing(cans);
            });

            // From bottom to top.
            paint.AddStill(scenery);
            if (flying)
            {
                var place = new Matrix(1, 0, 0, 1, 64, 93 - (4 + left * 0.18));
                paint.AddPart((int)RocketPart.Glow, InView, Glow(left), false, false);
                paint.AddPart((int)RocketPart.Flame, place, Fire(8 + left * 0.27), true, false);
                paint.AddPart((int)RocketPart.Rocket, place, Ship, true, false);
            }
            else
            {
                paint.AddStill(Art.Record(dc =>
                {
                    dc.PushTransform(new TranslateTransform(64, 93));
                    dc.DrawDrawing(Ship);
                    dc.Pop();
                }));
                paint.AddPart((int)RocketPart.Smoke1, new Matrix(1, 0, 0, 1, 62, 0), Puff, true, false);
                paint.AddPart((int)RocketPart.Smoke2, new Matrix(1, 0, 0, 1, 66, 0), Puff, true, false);
            }
            paint.AddStill(cans);
            AddMascot(paint, stage);
            paint.AddStill(flying ? AwakeDome : SleepingDome);
            if (!flying)
                for (int i = 0; i < 3; i++) paint.AddPart((int)RocketPart.Zz1 + i, InView, SleepLetter, true, false);
        }

        private static void AddMascot(ScenePainter paint, Stage stage)
        {
            switch (stage)
            {
                case Stage.Low:
                    paint.AddPart((int)RocketPart.Hop, InMascot, Mascot.LowBody, true, true);
                    paint.AddNested((int)RocketPart.Hop, (int)RocketPart.EyesOpen, Mascot.EyesOpen, true);
                    paint.AddNested((int)RocketPart.Hop, (int)RocketPart.EyesHappy, Mascot.EyesHappy, true);
                    break;
                case Stage.Medium:
                    paint.AddPart((int)RocketPart.Breathe, InMascot, Mascot.MediumBody, true, true);
                    paint.AddNested((int)RocketPart.Breathe, (int)RocketPart.Blink, Mascot.LidsAndEyes, true);
                    break;
                case Stage.High:
                    paint.AddPart((int)RocketPart.Shiver, InMascot, Mascot.HighBody, true, true);
                    paint.AddNested((int)RocketPart.Shiver, (int)RocketPart.Dart, Mascot.Pupils, true);
                    paint.AddPart((int)RocketPart.Drip1, InMascot, Mascot.Drop1, true, true);
                    paint.AddPart((int)RocketPart.Drip2, InMascot, Mascot.Drop2, true, true);
                    break;
                default:
                    paint.AddPart((int)RocketPart.Snooze, InMascot, Mascot.ExhaustedBody, true, true);
                    paint.AddPart((int)RocketPart.Bubble, InMascot, Mascot.Bubble, true, false);
                    break;
            }
        }

        // The stars, the ringed planet and the moon's ground with its craters.
        private static Drawing Scenery(bool night)
        {
            return Art.Record(dc =>
            {
                dc.DrawGeometry(Art.Fill(night ? "#fff6d8" : "#ffd76a"), null, Art.Path(
                    "M34 22L34.5 23.5L36 24L34.5 24.5L34 26L33.5 24.5L32 24L33.5 23.5z"
                    + "M47 34.6L47.35 35.65L48.4 36L47.35 36.35L47 37.4L46.65 36.35L45.6 36L46.65 35.65z"
                    + "M61 17.2L61.45 18.55L62.8 19L61.45 19.45L61 20.8L60.55 19.45L59.2 19L60.55 18.55z"
                    + "M78 28.4L78.4 29.6L79.6 30L78.4 30.4L78 31.6L77.6 30.4L76.4 30L77.6 29.6z"
                    + "M92 19.8L92.55 21.45L94.2 22L92.55 22.55L92 24.2L91.45 22.55L89.8 22L91.45 21.45z"
                    + "M104 36.6L104.35 37.65L105.4 38L104.35 38.35L104 39.4L103.65 38.35L102.6 38L103.65 37.65z"
                    + "M116 26.4L116.4 27.6L117.6 28L116.4 28.4L116 29.6L115.6 28.4L114.4 28L115.6 27.6z"));

                dc.DrawEllipse(Art.Fill("#e58f6b"), null, new Point(131, 29), 8, 8);
                dc.DrawGeometry(null, Art.Line("#c96f4f", 1.6),
                    Art.Path("M123.5 26.5q7 3 15 0M123.5 32q7 3 15 0"));
                // The ring's gap: the design's dashes are 33 long and 13 apart, counted here in pen widths.
                var ring = new Pen(Art.Fill("#f3cf8e"), 1.8);
                ring.DashStyle = new DashStyle(new[] { 33 / 1.8, 13 / 1.8 }, -2 / 1.8);
                ring.DashCap = PenLineCap.Flat;
                ring.Freeze();
                dc.PushTransform(new RotateTransform(-18, 131, 29));
                dc.DrawEllipse(null, ring, new Point(131, 29), 14, 3.4);
                dc.Pop();

                dc.DrawGeometry(Art.Fill(night ? "#7d8492" : "#aab1bd"), null, Art.Path(
                    "M1 98c0-8 34-11 79-11s79 3 79 11c0 12-10 26-24 26H25C11 124 1 110 1 98z"));
                dc.DrawGeometry(Art.Fill(night ? "#949baa" : "#c8ced8"), null, Art.Path(
                    "M9 97c0-5 32-7 71-7s71 2 71 7-20 9-71 9S9 102 9 97z"));
                Brush crater = Art.Fill(night ? "#6b7280" : "#9aa2b0");
                dc.DrawEllipse(crater, null, new Point(20, 99), 7, 2.4);
                dc.DrawEllipse(crater, null, new Point(146, 99), 6, 2.2);
                dc.DrawEllipse(crater, null, new Point(94, 97), 5, 1.7);
            });
        }

        // The rocket, with (0, 0) on the ground under it.
        private static Drawing Hull()
        {
            return Art.Record(dc =>
            {
                Brush red = Art.Fill("#d9493c");
                dc.DrawGeometry(red, null, Art.Path("M-9-22l-8 10v7l8-6zM9-22l8 10v7l-8-6z"));
                dc.DrawGeometry(Art.Fill("#f4f7f8"), null, Art.Path("M-9-12c-3-18 0-32 9-42 9 10 12 24 9 42z"));
                dc.DrawGeometry(red, null, Art.Path("M-6.5-43Q-3-50 0-54q3 4 6.5 11z"));
                dc.DrawEllipse(Art.Fill("#4a7fa5"), null, new Point(0, -31), 5, 5);
                dc.DrawEllipse(Art.Fill("#8fd3ef"), null, new Point(0, -31), 3.5, 3.5);
                dc.DrawRectangle(Art.Fill("#5b6872"), null, new Rect(-7, -12, 14, 3));
            });
        }

        // The flame, as long as what is left of the 5 hours.
        private static Drawing Fire(double length)
        {
            return Art.Record(dc =>
            {
                Tongue(dc, Art.Fill("#f2762e"), 6, 2, length * 0.55, length, 8, length * 0.45);
                Tongue(dc, Art.Fill("#ffe05c"), 3, 1, length * 0.35, length * 0.6, 4, length * 0.25);
            });
        }

        // A flat top at y = -11, one curve down to the tip and one back up.
        private static void Tongue(DrawingContext dc, Brush fill, double half,
            double rightOut, double rightDown, double length, double leftOut, double leftUp)
        {
            var path = new StreamGeometry();
            using (StreamGeometryContext line = path.Open())
            {
                line.BeginFigure(new Point(-half, -11), true, true);
                line.LineTo(new Point(half, -11), true, false);
                line.QuadraticBezierTo(new Point(half + rightOut, -11 + rightDown), new Point(0, -11 + length), true, false);
                line.QuadraticBezierTo(new Point(-leftOut, -11 + length - leftUp), new Point(-half, -11), true, false);
            }
            dc.DrawGeometry(fill, null, path);
        }

        private static Drawing Glow(double left)
        {
            return Art.Record(dc =>
                dc.DrawEllipse(Art.Fill("#ffb14a"), null, new Point(64, 95), 10 + left * 0.12, 3));
        }

        // The week's fuel cans, four below and three on top.
        private static Drawing Cans(int count)
        {
            double[] across = { 6, 16.6, 27.2, 37.8, 11.3, 21.9, 32.5 };
            int shown = Math.Max(0, Math.Min(across.Length, count));
            return Art.Record(dc =>
            {
                for (int i = 0; i < shown; i++)
                {
                    double x = across[i], y = i < 4 ? 89 : 80;
                    dc.DrawRoundedRectangle(Art.Fill("#4caf7a"), null, new Rect(x - 4.3, y - 4, 8.6, 9), 1.5, 1.5);
                    dc.DrawRectangle(Art.Fill("#2f7d55"), null, new Rect(x - 2, y - 5.5, 4, 2));
                    dc.DrawRectangle(Art.Fill("#d6f5e2"), null, new Rect(x - 4.3, y - 1, 8.6, 2.5));
                }
            });
        }

        // The glass dome over the mascot, lower when it sleeps.
        private static Drawing Dome(double top, double height)
        {
            return Art.Record(dc =>
            {
                var box = new Rect(99, top, 52, height);
                dc.DrawRoundedRectangle(Art.Fill("#bfe6f7", 0.12), null, box, 14, 14);
                dc.DrawRoundedRectangle(null, Art.Line("#e9f7fc", 1.6), box, 14, 14);
                var shine = new Pen(White, 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                shine.Freeze();
                var path = new StreamGeometry();
                using (StreamGeometryContext line = path.Open())
                {
                    line.BeginFigure(new Point(105, top + 8), false, false);
                    line.QuadraticBezierTo(new Point(106, top + 2), new Point(112, top + 2), true, false);
                }
                dc.DrawGeometry(null, shine, path);
            });
        }

        // ---- Movements ----

        public override double FrameAt(Stage stage, double seconds)
        {
            return Math.Floor((seconds + SceneMotion.Rounding) / FrameLength) * FrameLength;
        }

        public override double NextFrame(Stage stage, double seconds)
        {
            return FrameAt(stage, seconds) + FrameLength;
        }

        public override PartPose ShownPose(int part, Stage stage, double seconds)
        {
            return PoseAt((RocketPart)part, FrameAt(stage, seconds));
        }

        // The mascot moves as at the campfire; the rest follows the design's keyframes.
        public static PartPose PoseAt(RocketPart part, double seconds)
        {
            var pose = new PartPose { ScaleX = 1, ScaleY = 1, Opacity = 1 };
            // From Hop on, both scenes list the mascot's parts and the z's in the same order.
            if (part >= RocketPart.Hop) return CampfireScene.PoseAt(PartName.Hop + (part - RocketPart.Hop), seconds);
            double p;
            if (part == RocketPart.Glow)
            {
                p = SceneMotion.Phase(seconds, 0.6);
                pose.Opacity = SceneMotion.Key(p, SceneMotion.Ease, 0, GlowOpacity, 0.5, 0.75, 1, GlowOpacity);
            }
            else if (part <= RocketPart.Rocket)
            {
                // The flame floats with the rocket.
                p = SceneMotion.Phase(seconds, 2.4);
                pose.Y = SceneMotion.Key(p, SceneMotion.InOut, 0, 0, 0.5, -4, 1, 0);
                if (part == RocketPart.Flame)
                {
                    p = SceneMotion.Phase(seconds, 0.35);
                    pose.ScaleX = SceneMotion.Key(p, SceneMotion.Ease, 0, 1, 0.5, 0.88, 1, 1);
                    pose.ScaleY = SceneMotion.Key(p, SceneMotion.Ease, 0, 1, 0.5, 1.16, 1, 1);
                }
            }
            else
            {
                double since = seconds - (part - RocketPart.Smoke1) * 1.4;
                p = SceneMotion.Phase(since, 3.6);
                pose.X = SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 1, 6);
                pose.Y = SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 1, -32);
                pose.Opacity = since < 0 ? 0 : SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 0.25, 0.75, 1, 0);
            }
            return pose;
        }
    }
}
