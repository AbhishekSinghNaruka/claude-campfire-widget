// The Dinosaur family scene (PLAN.md, F30): the mascot in its dinosaur suit with seven babies and a volcano.
// The lava shows the 5-hour limit, the babies awake the week. Everything is in the design's units.

using System;
using System.Windows;
using System.Windows.Media;

namespace Campfire
{
    // The dinosaur scene's parts, in the order of their index. The babies move in pairs of groups.
    public enum DinoPart
    {
        NapA, NapB, AwakeA, AwakeB, Lava1, Lava2, Lava3, Erupt1, Erupt2, Erupt3, Smoke,
        Hop, EyesOpen, EyesHappy, Breathe, Blink, Shiver, Dart, Drip1, Drip2, Snooze, Bubble, Zz1, Zz2, Zz3
    }

    public sealed class DinoScene : Scene
    {
        private const double FrameLength = 0.25;    // four frames a second: five went over the processor limit
        private const int Babies = 7;
        private const double Floor = 97;            // where the babies stand

        private static readonly Matrix InView = Matrix.Identity;
        private static readonly Matrix InMascot = new Matrix(2, 0, 0, 2, 97, 58);

        private static readonly Brush Dark = Art.Fill("#1f1e1d");
        private static readonly Brush White = Art.Fill("#ffffff");
        private static readonly Brush Orange = Art.Fill("#d97757");
        private static readonly Brush Spike = Art.Fill("#ffb13d");
        private static readonly Brush Cheek = Art.Fill("#ff7f8f", 0.7);

        // The design's seventh baby reaches past the left edge, so it stands a little further in.
        private static readonly double[] Places = { 88, 74.3, 60.6, 46.9, 33.2, 19.5, 8.5 };

        // Body, spikes and belly of each baby.
        private static readonly string[] Skins =
            { "#8fdc80", "#7fcdf2", "#ffbd75", "#cdaaf6", "#ffabc6", "#ffe06e", "#7fe0ca" };
        private static readonly string[] Spikes =
            { "#ff9f43", "#ffd95a", "#e8705a", "#ff8fd0", "#a78bf0", "#5fcf8a", "#ff9a6c" };
        private static readonly string[] Bellies =
            { "#d8f7cf", "#d6f1fd", "#ffeacb", "#efe2ff", "#ffe3ec", "#fff6cd", "#d8f8f0" };

        private static readonly Drawing Stars = Art.Record(dc =>
        {
            Brush light = Art.Fill("#fff6d8");
            dc.DrawGeometry(light, null, Art.Path(
                "M34 22L34.5 23.5L36 24L34.5 24.5L34 26L33.5 24.5L32 24L33.5 23.5z"
                + "M47 34.6L47.35 35.65L48.4 36L47.35 36.35L47 37.4L46.65 36.35L45.6 36L46.65 35.65z"
                + "M61 17.2L61.45 18.55L62.8 19L61.45 19.45L61 20.8L60.55 19.45L59.2 19L60.55 18.55z"
                + "M78 28.4L78.4 29.6L79.6 30L78.4 30.4L78 31.6L77.6 30.4L76.4 30L77.6 29.6z"
                + "M92 19.8L92.55 21.45L94.2 22L92.55 22.55L92 24.2L91.45 22.55L89.8 22L91.45 21.45z"
                + "M104 36.6L104.35 37.65L105.4 38L104.35 38.35L104 39.4L103.65 38.35L102.6 38L103.65 37.65z"
                + "M116 26.4L116.4 27.6L117.6 28L116.4 28.4L116 29.6L115.6 28.4L114.4 28L115.6 27.6z"));
            dc.DrawGeometry(Art.Fill("#fff0bf"), null,
                Art.Path("M129.8 21a6 6 0 1 0 6.9 8.1a5.1 5.1 0 0 1 -6.9 -8.1z"));
        });

        private static readonly Drawing Cloud = Art.Record(dc =>
        {
            dc.PushOpacity(0.9);
            dc.PushTransform(new MatrixTransform(0.9, 0, 0, 0.9, 90, 20));
            var shape = new GeometryGroup { FillRule = FillRule.Nonzero };
            shape.Children.Add(new EllipseGeometry(new Point(5, 5), 4, 4));
            shape.Children.Add(new EllipseGeometry(new Point(11, 3), 5, 5));
            shape.Children.Add(new EllipseGeometry(new Point(17, 5), 4, 4));
            shape.Children.Add(new RectangleGeometry(new Rect(3, 4.5, 16, 4.5), 2.25, 2.25));
            dc.DrawGeometry(White, null, shape);
            dc.Pop();
            dc.Pop();
        });

        private static readonly Drawing SleepLetter = Art.Record(dc =>
        {
            FormattedText text = CampfireView.Write("z", 9, FontWeights.Bold, White);
            Geometry letter = text.BuildGeometry(new Point(138, 62 - text.Baseline));
            dc.DrawGeometry(null, Art.Line("#1f2b30", 1.8), letter);
            dc.DrawGeometry(White, null, letter);
        });

        public DinoScene() : base(
            new CampfirePart(0, Floor, 0, 0, 1), // NapA, breathing from the ground up
            new CampfirePart(0, Floor, 0, 0, 1), // NapB
            new CampfirePart(0, Floor, 0, 0, 1), // AwakeA
            new CampfirePart(0, Floor, 0, 0, 1), // AwakeB
            new CampfirePart(0, 0, 0, -6, 0.8), // Lava1
            new CampfirePart(0, 0, 0, -18, 0.5), // Lava2
            new CampfirePart(0, 0, 0, -11, 0.7), // Lava3
            new CampfirePart(0, 0, -6, -13, 1), // Erupt1
            new CampfirePart(0, 0, 1, -20, 1), // Erupt2
            new CampfirePart(0, 0, 7, -12, 1), // Erupt3
            new CampfirePart(0, 0, 1.5, -8, 0.65), // Smoke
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

        public override string Id { get { return "dinos"; } }
        public override string Name { get { return "Dinosaur family"; } }

        // ---- The picture ----

        public override void Draw(ScenePainter paint, ScreenModel model, Stage stage, bool hasNumbers)
        {
            bool night = model.IsNight;
            bool lava = stage != Stage.Exhausted;
            double left = hasNumbers ? Math.Max(0, Math.Min(100, model.FiveHour.Left)) : 0;
            int awake = hasNumbers ? Math.Max(0, Math.Min(Babies, model.Logs)) : 0;
            Drawing land = Land(night, lava ? 84 - left * 0.38 : -1);

            paint.AddStillShadow(dc => dc.DrawDrawing(land));

            // From bottom to top.
            paint.AddStill(night ? Stars : Cloud);
            paint.AddStill(land);
            AddVolcano(paint, stage);
            AddBabies(paint, stage, awake);
            AddMascot(paint, stage, night);
            if (!lava)
                for (int i = 0; i < 3; i++) paint.AddPart((int)DinoPart.Zz1 + i, InView, SleepLetter, true, false);
        }

        // Ground, palm and volcano. lavaTop is below 0 when there is no lava.
        private static Drawing Land(bool night, double lavaTop)
        {
            return Art.Record(dc =>
            {
                dc.DrawGeometry(Art.Fill(night ? "#4a6440" : "#9cbf5f"), null, Art.Path(
                    "M1 98c0-8 34-11 79-11s79 3 79 11c0 12-10 26-24 26H25C11 124 1 110 1 98z"));
                dc.DrawGeometry(Art.Fill(night ? "#6a5540" : "#c09868"), null, Art.Path(
                    "M9 97c0-5 32-7 71-7s71 2 71 7-20 9-71 9S9 102 9 97z"));
                dc.DrawGeometry(null, Art.Line("#7d5436", 3), Art.Path("M150 92q3-20-1-34"));
                dc.DrawGeometry(Art.Fill(night ? "#2f6b4c" : "#5fb05c"), null, Art.Path(
                    "M149 58q-9-7-15 1 8-2 15-1zM149 58q-3-10-11-9 6 3 11 9zM149 58q4-8 10-6-5 2-10 6z"));
                dc.DrawGeometry(Art.Fill(night ? "#4b3a3c" : "#7a5a50"), null, Art.Path("M36 38h22l28 52H8z"));
                dc.DrawGeometry(Art.Fill(night ? "#3b2d30" : "#64483f"), null, Art.Path("M58 38l28 52H62L50 38z"));
                Geometry throat = Art.Path("M40 44h14l15 40H25z");
                dc.DrawGeometry(Art.Fill("#2c1f22"), null, throat);
                if (lavaTop >= 0)
                {
                    dc.PushClip(throat);
                    dc.DrawRectangle(Art.Fill("#f2562e"), null, new Rect(10, lavaTop, 80, 60));
                    dc.DrawRectangle(Art.Fill("#ffd05a"), null, new Rect(10, lavaTop, 80, 3));
                    dc.Pop();
                }
                dc.DrawRectangle(Art.Fill(night ? "#5d494b" : "#8f6c60"), null, new Rect(34, 37, 26, 4));
            });
        }

        // Bubbles in the lava, then sparks while there is plenty, or one puff of smoke.
        private static void AddVolcano(ScenePainter paint, Stage stage)
        {
            if (stage != Stage.Exhausted)
                for (int i = 0; i < 3; i++)
                    paint.AddPart((int)DinoPart.Lava1 + i, InView,
                        Dot("#ffcb52", new double[] { 38, 47, 55 }[i], 82, 1.7 + i * 0.3), false, false);
            if (stage == Stage.Low || stage == Stage.Medium)
                for (int i = 0; i < 3; i++)
                    paint.AddPart((int)DinoPart.Erupt1 + i, InView,
                        Dot(i == 1 ? "#ffcb52" : "#f2562e", 43 + i * 4, 35, 2), true, false);
            else
                paint.AddPart((int)DinoPart.Smoke, InView, Dot("#c9d2d4", 47, 36, 3.5), true, false);
        }

        private static Drawing Dot(string color, double x, double y, double radius)
        {
            return Art.Record(dc => dc.DrawEllipse(Art.Fill(color), null, new Point(x, y), radius, radius));
        }

        // Every other baby shares a part, and the napping ones lie under the awake ones.
        private static void AddBabies(ScenePainter paint, Stage stage, int awake)
        {
            AddGroup(paint, DinoPart.NapA, awake, Babies, 0, false, stage);
            AddGroup(paint, DinoPart.NapB, awake, Babies, 1, false, stage);
            AddGroup(paint, DinoPart.AwakeA, 0, awake, 0, true, stage);
            AddGroup(paint, DinoPart.AwakeB, 0, awake, 1, true, stage);
        }

        private static void AddGroup(ScenePainter paint, DinoPart part, int from, int to, int parity,
            bool up, Stage stage)
        {
            int count = 0;
            for (int i = from; i < to; i++) if (i % 2 == parity) count++;
            if (count == 0) return;

            Drawing group = Art.Record(dc =>
            {
                for (int i = from; i < to; i++)
                {
                    if (i % 2 != parity) continue;
                    dc.PushTransform(new TranslateTransform(Places[i], Floor));
                    if (up) Awake(dc, i, stage == Stage.High);
                    else Napping(dc, i);
                    dc.Pop();
                }
            });
            paint.AddPart((int)part, InView, group, true, false);
        }

        private static void Awake(DrawingContext dc, int i, bool worried)
        {
            Brush skin = Art.Fill(Skins[i]);
            dc.DrawGeometry(skin, null, Art.Path("M-2.5 -3.5q-4 1 -5 -2.5q-1 6 5.5 5.3z"));
            dc.DrawRoundedRectangle(skin, null, new Rect(-3.4, -7, 7.8, 6.5), 3, 3);
            dc.DrawEllipse(Art.Fill(Bellies[i]), null, new Point(0.9, -3.3), 2.3, 2.5);
            dc.DrawRoundedRectangle(skin, null, new Rect(-2.8, -1.6, 2.6, 1.9), 0.9, 0.9);
            dc.DrawRoundedRectangle(skin, null, new Rect(1.5, -1.6, 2.6, 1.9), 0.9, 0.9);
            dc.DrawGeometry(Art.Fill(Spikes[i]), null, Art.Path(
                "M-3.7 -13.5l-2.3 -0.6 1.6 -2.2zM-1.6 -15.8l-0.7 -2.6 3 1.2zM2 -16.3l1 -2.4 1.8 2.2z"));
            dc.DrawRoundedRectangle(skin, null, new Rect(-5, -16.5, 12, 10.5), 5, 5);
            foreach (double x in new[] { -1.3, 4 })
            {
                dc.DrawEllipse(Dark, null, new Point(x, -11), 1.75, 2.15);
                dc.DrawEllipse(White, null, new Point(x - 0.5, -11.9), 0.8, 0.8);
                dc.DrawEllipse(White, null, new Point(x + 0.6, -10.1), 0.4, 0.4);
            }
            Cheeks(dc, -3, 5.7, -8.5);
            if (worried) dc.DrawGeometry(null, Art.Line("#1f1e1d", 0.7, true), Art.Path("M0.5 -7.5q0.9 -0.8 1.8 0"));
            else dc.DrawGeometry(Art.Fill("#c9414f"), null,
                Art.Path("M0.3 -8.5h2.2q0 1.7 -1.1 1.7q-1.1 0 -1.1 -1.7z"));
        }

        private static void Napping(DrawingContext dc, int i)
        {
            Brush skin = Art.Fill(Skins[i]);
            Brush spikes = Art.Fill(Spikes[i]);
            dc.PushOpacity(0.85);
            dc.DrawGeometry(skin, null, Art.Path("M-4 -1.5q-4 0.5 -4 -3q1.5 1.8 4.5 0.8z"));
            dc.DrawGeometry(spikes, null, Art.Path("M-4.5 -5.5l0.3 -2.6 2.4 1.3z"));
            dc.DrawRoundedRectangle(skin, null, new Rect(-5.5, -6.5, 9, 6.5), 3.2, 3.2);
            dc.DrawRoundedRectangle(skin, null, new Rect(-2.5, -8, 10, 8), 3.9, 3.9);
            dc.DrawGeometry(spikes, null, Art.Path("M-0.5 -9.5l1.5 1.7h-2.6zM3 -9.8l1.3 2h-2.6z"));
            dc.DrawGeometry(null, Art.Line("#1f1e1d", 0.8, true),
                Art.Path("M-0.6 -3.9q1.1 1 2.2 0M3.6 -3.9q1.1 1 2.2 0"));
            Cheeks(dc, -0.8, 6, -2.2);
            dc.Pop();
        }

        private static void Cheeks(DrawingContext dc, double left, double right, double y)
        {
            dc.DrawEllipse(Cheek, null, new Point(left, y), 1.3, 0.8);
            dc.DrawEllipse(Cheek, null, new Point(right, y), 1.3, 0.8);
        }

        private static void AddMascot(ScenePainter paint, Stage stage, bool night)
        {
            Brush green = Art.Fill(night ? "#3f8a5c" : "#4fa565");
            Brush deep = Art.Fill(night ? "#2f6b48" : "#377a49");
            switch (stage)
            {
                case Stage.Low:
                    paint.AddPart((int)DinoPart.Hop, InMascot, Suit(Mascot.LowBody, green, deep, null), true, true);
                    paint.AddNested((int)DinoPart.Hop, (int)DinoPart.EyesOpen, Mascot.EyesOpen, true);
                    paint.AddNested((int)DinoPart.Hop, (int)DinoPart.EyesHappy, Mascot.EyesHappy, true);
                    break;
                case Stage.Medium:
                    paint.AddPart((int)DinoPart.Breathe, InMascot, Suit(Mascot.MediumBody, green, deep, null), true, true);
                    paint.AddNested((int)DinoPart.Breathe, (int)DinoPart.Blink, Mascot.LidsAndEyes, true);
                    break;
                case Stage.High:
                    // The arm and the brows lie over the suit.
                    paint.AddPart((int)DinoPart.Shiver, InMascot, Suit(Mascot.HighBody, green, deep, dc =>
                    {
                        Box(dc, 24, 8, 3, 4, Orange);
                        Box(dc, 6, 2, 2, 1, Dark);
                        Box(dc, 8, 1, 3, 1, Dark);
                        Box(dc, 16, 1, 3, 1, Dark);
                        Box(dc, 19, 2, 2, 1, Dark);
                    }), true, true);
                    paint.AddNested((int)DinoPart.Shiver, (int)DinoPart.Dart, Mascot.Pupils, true);
                    paint.AddPart((int)DinoPart.Drip1, InMascot, Mascot.Drop1, true, true);
                    paint.AddPart((int)DinoPart.Drip2, InMascot, Mascot.Drop2, true, true);
                    break;
                default:
                    paint.AddPart((int)DinoPart.Snooze, InMascot, SleepingSuit(green), true, true);
                    paint.AddPart((int)DinoPart.Bubble, InMascot, Mascot.Bubble, true, false);
                    break;
            }
        }

        // Hood with spikes and teeth, sides and tail.
        private static Drawing Suit(Drawing body, Brush green, Brush deep, Action<DrawingContext> over)
        {
            return Art.Record(dc =>
            {
                dc.DrawDrawing(body);
                Box(dc, 4, -2, 20, 4, green);
                Box(dc, 4, 2, 2, 12, green);
                Box(dc, 22, 2, 2, 12, green);
                foreach (int x in new[] { 5, 10, 15, 20 })
                {
                    Box(dc, x, -4, 3, 2, Spike);
                    Box(dc, x + 1, -5, 1, 1, Spike);
                }
                foreach (int x in new[] { 6, 9, 17, 20 }) Box(dc, x, 1, 1, 1, White);
                Box(dc, 24, 11, 3, 3, green);
                Box(dc, 27, 12, 2, 2, deep);
                if (over != null) over(dc);
            });
        }

        private static Drawing SleepingSuit(Brush green)
        {
            return Art.Record(dc =>
            {
                dc.DrawDrawing(Mascot.ExhaustedBody);
                Box(dc, 3, 4, 22, 4, green);
                foreach (int x in new[] { 5, 10, 15, 20 }) Box(dc, x, 2, 3, 2, Spike);
                Box(dc, 3, 8, 2, 8, green);
                Box(dc, 23, 8, 2, 8, green);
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
            return PoseAt((DinoPart)part, stage, FrameAt(stage, seconds));
        }

        // The mascot and the smoke move as at the campfire; the rest follows the design's keyframes.
        public static PartPose PoseAt(DinoPart part, Stage stage, double seconds)
        {
            // From Hop on, both scenes list the mascot's parts and the z's in the same order.
            if (part >= DinoPart.Hop) return CampfireScene.PoseAt(PartName.Hop + (part - DinoPart.Hop), seconds);
            if (part == DinoPart.Smoke) return CampfireScene.PoseAt(PartName.Smoke1, seconds);

            var pose = new PartPose { ScaleX = 1, ScaleY = 1, Opacity = 1 };
            double p;
            if (part == DinoPart.NapA || part == DinoPart.NapB)
            {
                p = SceneMotion.Phase(seconds + (part - DinoPart.NapA), 4);
                pose.ScaleY = SceneMotion.Key(p, SceneMotion.InOut, 0, 1, 0.5, 0.93, 1, 1);
            }
            else if (part == DinoPart.AwakeA || part == DinoPart.AwakeB)
            {
                int group = part - DinoPart.AwakeA;
                if (stage == Stage.Exhausted)
                {
                    p = SceneMotion.Phase(seconds + group * 1.5, 3);
                    pose.ScaleY = SceneMotion.Key(p, SceneMotion.Ease, 0, 1, 0.5, 0.965, 1, 1);
                }
                else if (stage == Stage.High)
                {
                    // The design shivers faster than the frames, so it is made in steps.
                    int frame = (int)Math.Floor(seconds / FrameLength + SceneMotion.Rounding);
                    pose.X = (frame + group) % 2 == 0 ? -0.7 : 0.7;
                }
                else
                {
                    p = SceneMotion.Phase(seconds + group * 0.6, 1.2);
                    pose.Y = SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 0.20, -3.5, 0.45, 0, 1, 0);
                }
            }
            else if (part <= DinoPart.Lava3)
            {
                int i = part - DinoPart.Lava1;
                double delay = i * 0.6;
                p = SceneMotion.Phase(seconds - delay, new[] { 1.7, 2.1, 1.9 }[i]);
                pose.Y = SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 1, -30);
                pose.Opacity = seconds < delay ? 0 : SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 0.20, 0.8, 1, 0);
            }
            else
            {
                int i = part - DinoPart.Erupt1;
                double delay = i * 0.5;
                double top = new[] { 0.5, 0.6, 0.5 }[i];
                p = SceneMotion.Phase(seconds - delay, 1.7);
                pose.X = SceneMotion.Key(p, SceneMotion.Ease, 0, 0, top, new double[] { -7, 1, 7 }[i],
                    1, new double[] { -15, 2, 15 }[i]);
                pose.Y = SceneMotion.Key(p, SceneMotion.Ease, 0, 0, top, new double[] { -18, -22, -17 }[i],
                    1, new double[] { -2, -12, 0 }[i]);
                pose.Opacity = seconds < delay ? 0 : SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 0.15, 1, 1, 0);
            }
            return pose;
        }
    }
}
