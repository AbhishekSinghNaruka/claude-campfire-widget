// The Snowman scene (PLAN.md, F28): snow falls while the snowman stands tall, and it melts to a puddle.
// The snowman shows the 5-hour limit and the snowballs show the week. Everything is in the design's units.

using System;
using System.Windows;
using System.Windows.Media;

namespace Campfire
{
    // The snowman scene's parts, in the order of their index.
    public enum SnowmanPart
    {
        Flake1, Flake2, Flake3, Flake4, Flake5, Flake6, Snowman,
        Hop, EyesOpen, EyesHappy, Breathe, Blink, Shiver, Dart, Drip1, Drip2, Snooze, Bubble, Zz1, Zz2, Zz3
    }

    public sealed class SnowmanScene : Scene
    {
        private const double FrameLength = 0.2;     // five frames a second in every stage

        private static readonly Matrix InView = Matrix.Identity;
        private static readonly Matrix InMascot = new Matrix(2, 0, 0, 2, 97, 58);

        // Where each flake starts and how long it falls, in seconds.
        private static readonly double[] FlakeAt = { 14, 38, 57, 84, 108, 134 };
        private static readonly double[] FlakeTime = { 3.4, 4.2, 3.8, 4.6, 3.6, 4 };

        private static readonly Brush White = Art.Fill("#ffffff");
        private static readonly Brush Coal = Art.Fill("#1f1e1d");
        private static readonly Brush HatDark = Art.Fill("#2b3a42");
        private static readonly Brush Red = Art.Fill("#e0533f");
        private static readonly Brush Carrot = Art.Fill("#f2762e");

        private static readonly Drawing DayScenery = Scenery(false);
        private static readonly Drawing NightScenery = Scenery(true);
        private static readonly Drawing DaySnowman = Standing(false);
        private static readonly Drawing NightSnowman = Standing(true);

        // The mascot's bodies in a woolly hat and a scarf.
        private static readonly Drawing LowBody = Dressed(Mascot.LowBody);
        private static readonly Drawing MediumBody = Dressed(Mascot.MediumBody);
        private static readonly Drawing HighBody = Dressed(Mascot.HighBody);
        private static readonly Drawing SleepingBody = Art.Record(dc =>
        {
            dc.DrawDrawing(Mascot.ExhaustedBody);
            Box(dc, 3, 14, 22, 2, Art.Fill("#3f8fc4"));
            Box(dc, 6, 4, 16, 2, Red);
            Box(dc, 9, 2, 10, 2, Red);
        });

        // What is left of the snowman: the hat on its side and the carrot.
        private static readonly Drawing Melted = Art.Record(dc =>
        {
            dc.PushTransform(new RotateTransform(-9, 66, 90));
            Box(dc, 58, 83, 16, 9, HatDark);
            Box(dc, 54, 92.5, 24, 2.6, HatDark);
            dc.Pop();
            dc.DrawGeometry(Carrot, null, Art.Path("M80 95l9-1-8-2z"));
        });

        private static readonly Drawing Flake = Art.Record(dc =>
            dc.DrawEllipse(White, Art.Line("#9fbccd", 0.3), new Point(0, 16), 1.5, 1.5));

        private static readonly Drawing SleepLetter = Art.Record(dc =>
        {
            FormattedText text = CampfireView.Write("z", 9, FontWeights.Bold, White);
            Geometry letter = text.BuildGeometry(new Point(138, 62 - text.Baseline));
            dc.DrawGeometry(null, Art.Line("#1f2b30", 1.8), letter);
            dc.DrawGeometry(White, null, letter);
        });

        public SnowmanScene() : base(
            new CampfirePart(0, 0, 1, 14, 1), // Flake1
            new CampfirePart(0, 0, 4, 50, 1), // Flake2
            new CampfirePart(0, 0, 2.5, 30, 1), // Flake3
            new CampfirePart(0, 0, 5, 62, 1), // Flake4
            new CampfirePart(0, 0, 2, 22, 1), // Flake5
            new CampfirePart(0, 0, 3.5, 44, 1), // Flake6
            new CampfirePart(-0.5, 1, 0, 0, 1), // Snowman, turning about the middle of its foot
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

        public override string Id { get { return "snowman"; } }
        public override string Name { get { return "Snowman"; } }

        // ---- The picture ----

        public override void Draw(ScenePainter paint, ScreenModel model, Stage stage, bool hasNumbers)
        {
            bool lit = stage != Stage.Exhausted;
            double left = lit ? Math.Max(0, Math.Min(100, model.FiveHour.Left)) : 0;
            Drawing scenery = model.IsNight ? NightScenery : DayScenery;
            Drawing puddle = Puddle(lit, left);
            Drawing snowballs = Snowballs(model.IsNight, hasNumbers ? model.Logs : 0);

            paint.AddStillShadow(dc =>
            {
                dc.DrawDrawing(scenery);
                if (!lit) dc.DrawDrawing(Melted);
                dc.DrawDrawing(snowballs);
            });

            // From bottom to top.
            paint.AddStill(scenery);
            paint.AddStill(puddle);
            if (lit)
            {
                double size = 0.38 + left * 0.0066;
                paint.AddPart((int)SnowmanPart.Snowman, new Matrix(size, 0, 0, size, 66, 94),
                    model.IsNight ? NightSnowman : DaySnowman, true, false);
            }
            else paint.AddStill(Melted);
            paint.AddStill(snowballs);
            AddMascot(paint, stage);
            for (int i = 0; i < FlakeAt.Length; i++)
                paint.AddPart((int)SnowmanPart.Flake1 + i, new Matrix(1, 0, 0, 1, FlakeAt[i], 0), Flake, true, false);
            if (!lit)
                for (int i = 0; i < 3; i++) paint.AddPart((int)SnowmanPart.Zz1 + i, InView, SleepLetter, true, false);
        }

        private static void AddMascot(ScenePainter paint, Stage stage)
        {
            switch (stage)
            {
                case Stage.Low:
                    paint.AddPart((int)SnowmanPart.Hop, InMascot, LowBody, true, true);
                    paint.AddNested((int)SnowmanPart.Hop, (int)SnowmanPart.EyesOpen, Mascot.EyesOpen, true);
                    paint.AddNested((int)SnowmanPart.Hop, (int)SnowmanPart.EyesHappy, Mascot.EyesHappy, true);
                    break;
                case Stage.Medium:
                    paint.AddPart((int)SnowmanPart.Breathe, InMascot, MediumBody, true, true);
                    paint.AddNested((int)SnowmanPart.Breathe, (int)SnowmanPart.Blink, Mascot.LidsAndEyes, true);
                    break;
                case Stage.High:
                    paint.AddPart((int)SnowmanPart.Shiver, InMascot, HighBody, true, true);
                    paint.AddNested((int)SnowmanPart.Shiver, (int)SnowmanPart.Dart, Mascot.Pupils, true);
                    paint.AddPart((int)SnowmanPart.Drip1, InMascot, Mascot.Drop1, true, true);
                    paint.AddPart((int)SnowmanPart.Drip2, InMascot, Mascot.Drop2, true, true);
                    break;
                default:
                    paint.AddPart((int)SnowmanPart.Snooze, InMascot, SleepingBody, true, true);
                    paint.AddPart((int)SnowmanPart.Bubble, InMascot, Mascot.Bubble, true, false);
                    break;
            }
        }

        // The sky, three pines and the snowy ground.
        private static Drawing Scenery(bool night)
        {
            return Art.Record(dc =>
            {
                if (night)
                {
                    dc.DrawGeometry(Art.Fill("#fff6d8"), null, Art.Path(
                        "M34 22L34.5 23.5L36 24L34.5 24.5L34 26L33.5 24.5L32 24L33.5 23.5z"
                        + "M47 34.6L47.35 35.65L48.4 36L47.35 36.35L47 37.4L46.65 36.35L45.6 36L46.65 35.65z"
                        + "M61 17.2L61.45 18.55L62.8 19L61.45 19.45L61 20.8L60.55 19.45L59.2 19L60.55 18.55z"
                        + "M78 28.4L78.4 29.6L79.6 30L78.4 30.4L78 31.6L77.6 30.4L76.4 30L77.6 29.6z"
                        + "M92 19.8L92.55 21.45L94.2 22L92.55 22.55L92 24.2L91.45 22.55L89.8 22L91.45 21.45z"
                        + "M104 36.6L104.35 37.65L105.4 38L104.35 38.35L104 39.4L103.65 38.35L102.6 38L103.65 37.65z"
                        + "M116 26.4L116.4 27.6L117.6 28L116.4 28.4L116 29.6L115.6 28.4L114.4 28L115.6 27.6z"));
                    dc.DrawGeometry(Art.Fill("#fff0bf"), null,
                        Art.Path("M129.8 21a6 6 0 1 0 6.9 8.1a5.1 5.1 0 0 1 -6.9 -8.1z"));
                }
                else
                {
                    // One cloud, faded as a whole.
                    dc.PushTransform(new MatrixTransform(0.9, 0, 0, 0.9, 62, 20));
                    dc.PushOpacity(0.95);
                    dc.DrawEllipse(White, null, new Point(5, 5), 4, 4);
                    dc.DrawEllipse(White, null, new Point(11, 3), 5, 5);
                    dc.DrawEllipse(White, null, new Point(17, 5), 4, 4);
                    dc.DrawRoundedRectangle(White, null, new Rect(3, 4.5, 16, 4.5), 2.25, 2.25);
                    dc.Pop();
                    dc.Pop();
                }
                Brush cap = Art.Fill(night ? "#dfeaf2" : "#ffffff");
                Pine(dc, night, cap, 26, 50);
                Pine(dc, night, cap, 94, 42);
                dc.PushClip(new RectangleGeometry(new Rect(0, 0, 159, 120)));    // the design's pine reaches past the picture
                Pine(dc, night, cap, 150, 54);
                dc.Pop();
                dc.DrawGeometry(Art.Fill(night ? "#c3d5e2" : "#eef6fb"), null, Art.Path(
                    "M1 98c0-8 34-11 79-11s79 3 79 11c0 12-10 26-24 26H25C11 124 1 110 1 98z"));
                dc.DrawGeometry(cap, null, Art.Path(
                    "M9 97c0-5 32-7 71-7s71 2 71 7-20 9-71 9S9 102 9 97z"));
            });
        }

        private static void Pine(DrawingContext dc, bool night, Brush cap, double x, double height)
        {
            double top = 90 - height;
            Box(dc, x - 1.5, 86, 3, 6, Art.Fill("#7d5436"));
            Shape(dc, Art.Fill(night ? "#24504a" : "#4f8f78"),
                new Point(x, top), new Point(x + height * 0.24, 90), new Point(x - height * 0.24, 90));
            double low = top + height * 0.42;
            Shape(dc, cap, new Point(x, top), new Point(x + height * 0.1, low),
                new Point(x, low - 3), new Point(x - height * 0.1, low));
        }

        private static void Shape(DrawingContext dc, Brush fill, params Point[] corners)
        {
            var path = new StreamGeometry();
            using (StreamGeometryContext line = path.Open())
            {
                line.BeginFigure(corners[0], true, true);
                for (int i = 1; i < corners.Length; i++) line.LineTo(corners[i], true, false);
            }
            dc.DrawGeometry(fill, null, path);
        }

        // The meltwater grows as the snowman shrinks.
        private static Drawing Puddle(bool lit, double left)
        {
            return Art.Record(dc => dc.DrawEllipse(Art.Fill("#7fc4e6", lit ? 0.75 - left * 0.006 : 0.8), null,
                new Point(66, 94), lit ? 26 - left * 0.08 : 24, lit ? 4 - left * 0.015 : 4));
        }

        // Around its foot at (0, 0), at full size.
        private static Drawing Standing(bool night)
        {
            return Art.Record(dc =>
            {
                Pen edge = Art.Line(night ? "#a9bfd0" : "#d3e4ef", 1);
                Brush belly = Art.Fill(night ? "#c3d5e2" : "#eef6fb");
                Brush head = Art.Fill(night ? "#dfeaf2" : "#ffffff");
                dc.DrawGeometry(null, Art.Line("#6b4527", 2), Art.Path("M-10-24l-15-9m4 2-1-6M11-24l13-11"));
                dc.DrawEllipse(belly, edge, new Point(0, -13), 14, 14);
                dc.DrawEllipse(head, edge, new Point(0, -32), 10, 10);
                dc.DrawGeometry(Red, null, Art.Path("M-9-25q9 5 18 0v4q-9 5-18 0z"));
                Box(dc, 4, -22, 5, 10, Art.Fill("#c4412f"));
                Box(dc, -7, -54, 14, 12, HatDark);
                Box(dc, -11, -43, 22, 3, HatDark);
                Box(dc, -7, -46, 14, 3, Red);
                dc.DrawEllipse(Coal, null, new Point(-3.5, -35), 1.4, 1.4);
                dc.DrawEllipse(Coal, null, new Point(3.5, -35), 1.4, 1.4);
                dc.DrawGeometry(Carrot, null, Art.Path("M0-33l9 2-9 2z"));
                dc.DrawEllipse(Coal, null, new Point(0, -15), 1.5, 1.5);
                dc.DrawEllipse(Coal, null, new Point(0, -9), 1.5, 1.5);
            });
        }

        // The week's snowballs, four below and three on top.
        private static Drawing Snowballs(bool night, int count)
        {
            double[] across = { 6, 16.6, 27.2, 37.8, 11.3, 21.9, 32.5 };
            int shown = Math.Max(0, Math.Min(across.Length, count));
            Brush fill = Art.Fill(night ? "#c3d5e2" : "#eef6fb");
            Pen edge = Art.Line(night ? "#a9bfd0" : "#d3e4ef", 1);
            return Art.Record(dc =>
            {
                for (int i = 0; i < shown; i++)
                {
                    double x = across[i], y = i < 4 ? 89 : 80;
                    dc.DrawEllipse(fill, edge, new Point(x, y), 5.3, 5.3);
                    dc.DrawEllipse(White, null, new Point(x - 1.5, y - 1.6), 1.8, 1.8);
                }
            });
        }

        private static Drawing Dressed(Drawing body)
        {
            return Art.Record(dc =>
            {
                dc.DrawDrawing(body);
                Box(dc, 4, 12, 20, 2, Art.Fill("#3f8fc4"));
                Box(dc, 18, 14, 3, 3, Art.Fill("#2f76a6"));
                Box(dc, 6, -2, 16, 2, Art.Fill("#e0533f"));
                Box(dc, 8, -4, 12, 2, Art.Fill("#e0533f"));
                Box(dc, 12, -6, 4, 2, Art.Fill("#ffffff"));
            });
        }

        private static void Box(DrawingContext dc, double x, double y, double width, double height, Brush fill)
        {
            dc.DrawRectangle(fill, null, new Rect(x, y, width, height));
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
            return PoseAt((SnowmanPart)part, FrameAt(stage, seconds));
        }

        // The mascot moves as at the campfire; the rest follows the design's keyframes.
        public static PartPose PoseAt(SnowmanPart part, double seconds)
        {
            var pose = new PartPose { ScaleX = 1, ScaleY = 1, Opacity = 1 };
            if (part <= SnowmanPart.Flake6)
            {
                // Each flake is already on its way at the start, 0.9 s ahead of the one before.
                int i = part - SnowmanPart.Flake1;
                double p = SceneMotion.Phase(seconds + i * 0.9, FlakeTime[i]);
                pose.X = 6 * p;
                pose.Y = 76 * p;
                pose.Opacity = SceneMotion.Key(p, SceneMotion.Linear, 0, 0, 0.1, 1, 0.85, 1, 1, 0);
                return pose;
            }
            if (part == SnowmanPart.Snowman)
            {
                pose.Angle = SceneMotion.Key(SceneMotion.Phase(seconds, 2.8), SceneMotion.InOut,
                    0, -2, 0.5, 2, 1, -2);
                return pose;
            }
            // From Hop on, both scenes list the mascot's parts and the z's in the same order.
            return CampfireScene.PoseAt(PartName.Hop + (part - SnowmanPart.Hop), seconds);
        }
    }
}
