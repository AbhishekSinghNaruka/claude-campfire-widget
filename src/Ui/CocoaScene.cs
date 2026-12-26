// The Hot cocoa scene (PLAN.md, F27): the mascot sips from a giant glass mug through a straw.
// The cocoa shows the 5-hour limit and the cookies show the week. Everything is in the design's units.

using System;
using System.Windows;
using System.Windows.Media;

namespace Campfire
{
    // The cocoa scene's parts, in the order of their index.
    public enum CocoaPart
    {
        Steam1, Steam2, Steam3, Marshmallows, Sip1, Sip2, Sip3, Sip4,
        Hop, EyesOpen, EyesHappy, Breathe, Blink, Shiver, Dart, Drip1, Drip2, Snooze, Bubble, Zz1, Zz2, Zz3
    }

    public sealed class CocoaScene : Scene
    {
        private const double FrameLength = 0.2;     // five frames a second in every stage

        private static readonly Matrix InView = Matrix.Identity;
        private static readonly Matrix InMascot = new Matrix(2, 0, 0, 2, 99, 58);

        private static readonly Brush White = Art.Fill("#ffffff");
        private static readonly Brush Cocoa = Art.Fill("#7b4526");
        private static readonly Brush Foam = Art.Fill("#c08a5e");

        private static readonly Geometry Handle = Art.Path("M45 58H39q-6 0-6 7v9q0 8 9 8h3");
        private static readonly Geometry Glass = Art.Path("M44 49h40v37q0 8-8 8H52q-8 0-8-8z");
        private static readonly Geometry Inside = Art.Path("M46.5 49h35v36q0 6.5-6.5 6.5H53q-6.5 0-6.5-6.5z");
        private static readonly Geometry Straw = Art.Path("M72 88L80 45l20 24");

        private static readonly Drawing DayScenery = Scenery(false);
        private static readonly Drawing NightScenery = Scenery(true);

        private static readonly Drawing Shine = Art.Record(dc =>
            dc.DrawLine(Art.Line("#ffffff", 2, true, 0.7), new Point(48.5, 55), new Point(48.5, 82)));

        private static readonly Drawing WhiteStraw = Art.Record(dc =>
        {
            var pen = new Pen(White, 3) { LineJoin = PenLineJoin.Round };
            pen.Freeze();
            dc.DrawGeometry(null, pen, Straw);
        });

        // The red stripes, a quarter of their pattern further in each picture.
        private static readonly Drawing[] Stripes = { Striped(0), Striped(1), Striped(2), Striped(3) };

        private static readonly Drawing SleepLetter = Art.Record(dc =>
        {
            FormattedText text = CampfireView.Write("z", 9, FontWeights.Bold, White);
            Geometry letter = text.BuildGeometry(new Point(138, 62 - text.Baseline));
            dc.DrawGeometry(null, Art.Line("#1f2b30", 1.8), letter);
            dc.DrawGeometry(White, null, letter);
        });

        public CocoaScene() : base(
            new CampfirePart(0, 0, 0, 1, 0.6), // Steam1
            new CampfirePart(0, 0, 0, -3, 0.55), // Steam2
            new CampfirePart(0, 0, 0, -6, 0.3), // Steam3
            new CampfirePart(0, 0, 0, 0, 1), // Marshmallows
            new CampfirePart(0, 0, 0, 0, 1), // Sip1
            new CampfirePart(0, 0, 0, 0, 0), // Sip2
            new CampfirePart(0, 0, 0, 0, 0), // Sip3
            new CampfirePart(0, 0, 0, 0, 0), // Sip4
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

        public override string Id { get { return "cocoa"; } }
        public override string Name { get { return "Hot cocoa"; } }

        // ---- The picture ----

        public override void Draw(ScenePainter paint, ScreenModel model, Stage stage, bool hasNumbers)
        {
            bool lit = stage != Stage.Exhausted;
            double left = lit ? Math.Max(0, Math.Min(100, model.FiveHour.Left)) : 0;
            double top = 90 - left * 0.36;              // of the cocoa
            Drawing scenery = model.IsNight ? NightScenery : DayScenery;
            Drawing mug = Mug(model.IsNight, left, top);
            Drawing marshmallows = left > 0 ? Marshmallows(top) : null;
            Drawing cookies = Cookies(hasNumbers ? model.Logs : 0);

            paint.AddStillShadow(dc =>
            {
                dc.DrawDrawing(scenery);
                dc.DrawDrawing(mug);
                if (marshmallows != null) dc.DrawDrawing(marshmallows);
                if (lit) dc.DrawDrawing(WhiteStraw);
                dc.DrawDrawing(cookies);
            });

            // From bottom to top.
            paint.AddStill(scenery);
            if (left > 0)
                for (int i = 0; i < 3; i++)
                    paint.AddPart((int)CocoaPart.Steam1 + i, InView, Steam(56 + i * 8), true, false);
            paint.AddStill(mug);
            if (marshmallows != null)
                paint.AddPart((int)CocoaPart.Marshmallows, InView, marshmallows, false, false);
            paint.AddStill(Shine);
            if (lit)
            {
                paint.AddStill(WhiteStraw);
                for (int i = 0; i < Stripes.Length; i++)
                    paint.AddPart((int)CocoaPart.Sip1 + i, InView, Stripes[i], false, false);
            }
            paint.AddStill(cookies);
            AddMascot(paint, stage);
            if (!lit)
                for (int i = 0; i < 3; i++) paint.AddPart((int)CocoaPart.Zz1 + i, InView, SleepLetter, true, false);
        }

        private static void AddMascot(ScenePainter paint, Stage stage)
        {
            switch (stage)
            {
                case Stage.Low:
                    paint.AddPart((int)CocoaPart.Hop, InMascot, Mascot.LowBody, true, true);
                    paint.AddNested((int)CocoaPart.Hop, (int)CocoaPart.EyesOpen, Mascot.EyesOpen, true);
                    paint.AddNested((int)CocoaPart.Hop, (int)CocoaPart.EyesHappy, Mascot.EyesHappy, true);
                    break;
                case Stage.Medium:
                    paint.AddPart((int)CocoaPart.Breathe, InMascot, Mascot.MediumBody, true, true);
                    paint.AddNested((int)CocoaPart.Breathe, (int)CocoaPart.Blink, Mascot.LidsAndEyes, true);
                    break;
                case Stage.High:
                    paint.AddPart((int)CocoaPart.Shiver, InMascot, Mascot.HighBody, true, true);
                    paint.AddNested((int)CocoaPart.Shiver, (int)CocoaPart.Dart, Mascot.Pupils, true);
                    paint.AddPart((int)CocoaPart.Drip1, InMascot, Mascot.Drop1, true, true);
                    paint.AddPart((int)CocoaPart.Drip2, InMascot, Mascot.Drop2, true, true);
                    break;
                default:
                    paint.AddPart((int)CocoaPart.Snooze, InMascot, Mascot.ExhaustedBody, true, true);
                    paint.AddPart((int)CocoaPart.Bubble, InMascot, Mascot.Bubble, true, false);
                    break;
            }
        }

        // The sky and the wooden table.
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
                    dc.PushTransform(new MatrixTransform(0.9, 0, 0, 0.9, 8, 20));
                    dc.PushOpacity(0.95);
                    dc.DrawEllipse(White, null, new Point(5, 5), 4, 4);
                    dc.DrawEllipse(White, null, new Point(11, 3), 5, 5);
                    dc.DrawEllipse(White, null, new Point(17, 5), 4, 4);
                    dc.DrawRoundedRectangle(White, null, new Rect(3, 4.5, 16, 4.5), 2.25, 2.25);
                    dc.Pop();
                    dc.Pop();
                }
                string edge = night ? "#5a3c28" : "#a8703f";
                dc.DrawGeometry(Art.Fill(edge), null, Art.Path(
                    "M1 98c0-8 34-11 79-11s79 3 79 11c0 12-10 26-24 26H25C11 124 1 110 1 98z"));
                dc.DrawGeometry(Art.Fill(night ? "#6f4c33" : "#c48a53"), null, Art.Path(
                    "M9 97c0-5 32-7 71-7s71 2 71 7-20 9-71 9S9 102 9 97z"));
                dc.DrawGeometry(null, Art.Line(edge, 1), Art.Path("M22 96h44M84 99h50M18 101h20"));
            });
        }

        // The handle, the glass and the cocoa in it. An empty mug keeps one line at the bottom.
        private static Drawing Mug(bool night, double left, double top)
        {
            return Art.Record(dc =>
            {
                dc.DrawGeometry(null, Art.Line(night ? "#a9bcc4" : "#ffffff", 4), Handle);
                dc.DrawGeometry(Art.Fill(night ? "#90a8b3" : "#e6f2f5", 0.75), null, Glass);
                if (left > 0)
                {
                    dc.PushClip(Inside);
                    dc.DrawRectangle(Cocoa, null, new Rect(44, top, 40, 50));
                    dc.DrawRectangle(Foam, null, new Rect(44, top, 40, 3));
                    dc.Pop();
                }
                else dc.DrawLine(Art.Line("#7b4526", 2, true), new Point(50, 90), new Point(78, 90));
            });
        }

        private static Drawing Marshmallows(double top)
        {
            return Art.Record(dc =>
            {
                dc.DrawRoundedRectangle(Art.Fill("#fff8ec"), null, new Rect(51, top - 3, 8, 6), 2, 2);
                dc.DrawRoundedRectangle(Art.Fill("#ffe3ea"), null, new Rect(61, top - 2.5, 7, 5.5), 2, 2);
            });
        }

        private static Drawing Steam(double x)
        {
            return Art.Record(dc =>
            {
                var path = new StreamGeometry();
                using (StreamGeometryContext line = path.Open())
                {
                    line.BeginFigure(new Point(x, 46), false, false);
                    line.QuadraticBezierTo(new Point(x - 4, 41), new Point(x, 37), true, false);
                    line.QuadraticBezierTo(new Point(x + 4, 33), new Point(x, 28), true, false);
                }
                dc.DrawGeometry(null, Art.Line("#ffffff", 2.2, true), path);
            });
        }

        private static Drawing Striped(int step)
        {
            return Art.Record(dc =>
            {
                // Dashes and offset are counted in pen widths: 3 on, 3 off.
                var pen = new Pen(Art.Fill("#ef5b5b"), 3)
                {
                    DashStyle = new DashStyle(new double[] { 1, 1 }, step * 0.5),
                    DashCap = PenLineCap.Flat,
                    MiterLimit = 4
                };
                pen.Freeze();
                dc.DrawGeometry(null, pen, Straw);
            });
        }

        // The week's cookies, stacked from the bottom up.
        private static Drawing Cookies(int count)
        {
            double[] aside = { 0, 1.5, -1, 0.8, -1.2, 1, 0 };
            int shown = Math.Max(0, Math.Min(aside.Length, count));
            Brush side = Art.Fill("#a8672f"), face = Art.Fill("#dca05c"), chip = Art.Fill("#5b3519");
            return Art.Record(dc =>
            {
                for (int i = 0; i < shown; i++)
                {
                    double x = 16 + aside[i], y = 91 - i * 5.4;
                    dc.DrawEllipse(side, null, new Point(x, y + 1.6), 12, 3.6);
                    dc.DrawEllipse(face, null, new Point(x, y), 12, 3.4);
                    dc.DrawEllipse(chip, null, new Point(x - 5, y - 0.3), 1.2, 1.2);
                    dc.DrawEllipse(chip, null, new Point(x + 1, y + 1.2), 1.2, 1.2);
                    dc.DrawEllipse(chip, null, new Point(x + 5.5, y - 0.8), 1.2, 1.2);
                }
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
            return PoseAt((CocoaPart)part, FrameAt(stage, seconds));
        }

        // The mascot moves as at the campfire; the rest follows the design's keyframes.
        public static PartPose PoseAt(CocoaPart part, double seconds)
        {
            var pose = new PartPose { ScaleX = 1, ScaleY = 1, Opacity = 1 };
            int frame = (int)Math.Floor((seconds + SceneMotion.Rounding) / FrameLength);
            switch (part)
            {
                case CocoaPart.Steam1:
                case CocoaPart.Steam2:
                case CocoaPart.Steam3:
                    double delay = part - CocoaPart.Steam1;
                    double p = SceneMotion.Phase(seconds - delay, 3);
                    pose.Y = SceneMotion.Key(p, SceneMotion.Ease, 0, 5, 1, -9);
                    pose.Opacity = seconds + SceneMotion.Rounding < delay ? 0
                        : SceneMotion.Key(p, SceneMotion.Ease, 0, 0, 0.4, 0.8, 1, 0);
                    return pose;
                case CocoaPart.Marshmallows:
                    pose.Y = SceneMotion.Key(SceneMotion.Phase(seconds, 2.6), SceneMotion.InOut,
                        0, -1, 0.5, 1.5, 1, -1);
                    return pose;
                case CocoaPart.Sip1:
                case CocoaPart.Sip2:
                case CocoaPart.Sip3:
                case CocoaPart.Sip4:
                    // One picture of the stripes at a time: the design's 0.8 s in four steps.
                    pose.Opacity = frame % 4 == part - CocoaPart.Sip1 ? 1 : 0;
                    return pose;
                case CocoaPart.Shiver:
                    // Three shakes and a rest every 2 s, one side each frame.
                    int beat = frame % 10;
                    pose.X = beat >= 6 ? 0 : beat % 2 == 0 ? -0.7 : 0.7;
                    return pose;
                default:
                    // From Hop on, both scenes list the mascot's parts and the z's in the same order.
                    return CampfireScene.PoseAt(PartName.Hop + (part - CocoaPart.Hop), seconds);
            }
        }
    }
}
