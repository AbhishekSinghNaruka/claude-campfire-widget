// The Tiny planet scene (PLAN.md, F31): the mascot on its own little planet, which rocks under its feet.
// The glowing ring shows the 5-hour limit, the trees and houses the week. Everything is in the design's units.

using System;
using System.Windows;
using System.Windows.Media;

namespace Campfire
{
    // The planet scene's parts, in the order of their index.
    public enum PlanetPart
    {
        Planet, Head,
        Hop, EyesOpen, EyesHappy, Breathe, Blink, Shiver, Dart, Drip1, Drip2, Snooze, Bubble, Zz1, Zz2, Zz3
    }

    public sealed class PlanetScene : Scene
    {
        private const double FrameLength = 0.2;     // five frames a second in every stage
        private const double RingStart = 156.4;     // degrees, clockwise from the right
        private const double RingSweep = 227.2;
        private const double RingRadius = 49;

        private static readonly Point Centre = new Point(80, 72);
        private static readonly Matrix InView = Matrix.Identity;
        private static readonly Matrix InMascot = new Matrix(1, 0, 0, 1, 66, 29);

        private static readonly Brush White = Art.Fill("#ffffff");

        private static readonly Drawing Stars = Art.Record(dc =>
            dc.DrawGeometry(Art.Fill("#fff6d8"), null, Art.Path(
                "M34 22L34.5 23.5L36 24L34.5 24.5L34 26L33.5 24.5L32 24L33.5 23.5z"
                + "M47 34.6L47.35 35.65L48.4 36L47.35 36.35L47 37.4L46.65 36.35L45.6 36L46.65 35.65z"
                + "M61 17.2L61.45 18.55L62.8 19L61.45 19.45L61 20.8L60.55 19.45L59.2 19L60.55 18.55z"
                + "M78 28.4L78.4 29.6L79.6 30L78.4 30.4L78 31.6L77.6 30.4L76.4 30L77.6 29.6z"
                + "M92 19.8L92.55 21.45L94.2 22L92.55 22.55L92 24.2L91.45 22.55L89.8 22L91.45 21.45z"
                + "M104 36.6L104.35 37.65L105.4 38L104.35 38.35L104 39.4L103.65 38.35L102.6 38L103.65 37.65z"
                + "M116 26.4L116.4 27.6L117.6 28L116.4 28.4L116 29.6L115.6 28.4L114.4 28L115.6 27.6z")));

        private static readonly Drawing DayTrack = Track("#14232a");
        private static readonly Drawing NightTrack = Track("#ffffff");

        // The shade on the planet's underside, which stays where it is while the planet rocks.
        private static readonly Drawing Shade = Art.Record(dc =>
        {
            dc.PushTransform(new TranslateTransform(Centre.X, Centre.Y));
            dc.DrawGeometry(Art.Fill("#0d1216", 0.18), null,
                Art.Path("M-24 10A26 26 0 0 0 24 10A34 34 0 0 1 -24 10z"));
            dc.Pop();
        });

        private static readonly Drawing Light = Art.Record(dc =>
            dc.DrawEllipse(Art.Fill("#fff3b8"), Art.Line("#ff9f43", 1.5), new Point(0, 0), 5, 5));

        private static readonly Drawing SleepLetter = Art.Record(dc =>
        {
            FormattedText text = CampfireView.Write("z", 9, FontWeights.Bold, White);
            Geometry letter = text.BuildGeometry(new Point(92, 38 - text.Baseline));
            dc.DrawGeometry(null, Art.Line("#1f2b30", 1.8), letter);
            dc.DrawGeometry(White, null, letter);
        });

        public PlanetScene() : base(
            new CampfirePart(80, 72, 0, 0, 1), // Planet, rocking about its middle
            new CampfirePart(0, 0, 0, 0, 1), // Head, the light at the end of the ring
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

        public override string Id { get { return "planet"; } }
        public override string Name { get { return "Tiny planet"; } }

        // ---- The picture ----

        public override void Draw(ScenePainter paint, ScreenModel model, Stage stage, bool hasNumbers)
        {
            bool awake = stage != Stage.Exhausted;
            double left = hasNumbers ? Math.Max(0, Math.Min(100, model.FiveHour.Left)) : 0;
            Drawing track = model.IsNight ? NightTrack : DayTrack;
            Drawing ring = left > 0 ? Ring(left) : null;
            Drawing planet = Planet(model.IsNight, hasNumbers ? model.Logs : 0);

            paint.AddStillShadow(dc =>
            {
                dc.DrawDrawing(track);
                if (ring != null) dc.DrawDrawing(ring);
                if (!awake) dc.DrawDrawing(planet);
            });

            // From bottom to top.
            if (model.IsNight) paint.AddStill(Stars);
            paint.AddStill(track);
            if (ring != null)
            {
                paint.AddStill(ring);
                Point end = OnRing(left);
                paint.AddPart((int)PlanetPart.Head, new Matrix(1, 0, 0, 1, end.X, end.Y), Light, true, false);
            }
            if (awake) paint.AddPart((int)PlanetPart.Planet, InView, planet, true, false);
            else paint.AddStill(planet);
            paint.AddStill(Shade);
            AddMascot(paint, stage);
            if (!awake)
                for (int i = 0; i < 3; i++) paint.AddPart((int)PlanetPart.Zz1 + i, InView, SleepLetter, true, false);
        }

        private static void AddMascot(ScenePainter paint, Stage stage)
        {
            switch (stage)
            {
                case Stage.Low:
                    paint.AddPart((int)PlanetPart.Hop, InMascot, Mascot.LowBody, true, true);
                    paint.AddNested((int)PlanetPart.Hop, (int)PlanetPart.EyesOpen, Mascot.EyesOpen, true);
                    paint.AddNested((int)PlanetPart.Hop, (int)PlanetPart.EyesHappy, Mascot.EyesHappy, true);
                    break;
                case Stage.Medium:
                    paint.AddPart((int)PlanetPart.Breathe, InMascot, Mascot.MediumBody, true, true);
                    paint.AddNested((int)PlanetPart.Breathe, (int)PlanetPart.Blink, Mascot.LidsAndEyes, true);
                    break;
                case Stage.High:
                    paint.AddPart((int)PlanetPart.Shiver, InMascot, Mascot.HighBody, true, true);
                    paint.AddNested((int)PlanetPart.Shiver, (int)PlanetPart.Dart, Mascot.Pupils, true);
                    paint.AddPart((int)PlanetPart.Drip1, InMascot, Mascot.Drop1, true, true);
                    paint.AddPart((int)PlanetPart.Drip2, InMascot, Mascot.Drop2, true, true);
                    break;
                default:
                    paint.AddPart((int)PlanetPart.Snooze, InMascot, Mascot.ExhaustedBody, true, true);
                    paint.AddPart((int)PlanetPart.Bubble, InMascot, Mascot.Bubble, true, false);
                    break;
            }
        }

        // Where the ring ends when this much of the 5 hours is left.
        private static Point OnRing(double left)
        {
            double angle = (RingStart + left / 100 * RingSweep) * Math.PI / 180;
            return new Point(Centre.X + RingRadius * Math.Cos(angle), Centre.Y + RingRadius * Math.Sin(angle));
        }

        private static Geometry Arc(double left)
        {
            var path = new StreamGeometry();
            using (StreamGeometryContext line = path.Open())
            {
                line.BeginFigure(OnRing(0), false, false);
                line.ArcTo(OnRing(left), new Size(RingRadius, RingRadius), 0, left / 100 * RingSweep > 180,
                    SweepDirection.Clockwise, true, false);
            }
            path.Freeze();
            return path;
        }

        private static Drawing Track(string color)
        {
            return Art.Record(dc => dc.DrawGeometry(null, Art.Line(color, 3, true, 0.16), Arc(100)));
        }

        private static Drawing Ring(double left)
        {
            return Art.Record(dc =>
            {
                Geometry arc = Arc(left);
                dc.DrawGeometry(null, Art.Line("#ff9f43", 5, true, 0.45), arc);
                dc.DrawGeometry(null, Art.Line("#ffd95a", 3, true), arc);
            });
        }

        // The week's trees and houses, then the planet that covers their feet.
        private static Drawing Planet(bool night, int count)
        {
            double[] turns = { -104, -74, -44, 44, 70, 95, 118 };
            // The design's rain colours at the places where a house stands.
            string[] roofs = { "#ffb13d", "#5fc77a", "#8f7bea" };
            int shown = Math.Max(0, Math.Min(turns.Length, count));
            return Art.Record(dc =>
            {
                Brush wood = Art.Fill("#7d5436");
                dc.PushTransform(new TranslateTransform(Centre.X, Centre.Y));
                for (int i = 0; i < shown; i++)
                {
                    dc.PushTransform(new RotateTransform(turns[i]));
                    if (i % 2 == 0)
                    {
                        dc.DrawRectangle(wood, null, new Rect(-1, -30, 2, 5));
                        dc.DrawGeometry(Art.Fill("#3f9a5c"), null, Art.Path("M0-41L5-29H-5z"));
                    }
                    else
                    {
                        dc.DrawRectangle(Art.Fill("#fff1d6"), null, new Rect(-4.5, -32, 9, 7));
                        dc.DrawGeometry(Art.Fill(roofs[i / 2]), null, Art.Path("M-6-32L0-37.5L6-32z"));
                        dc.DrawRectangle(wood, null, new Rect(-1.2, -29, 2.4, 4));
                    }
                    dc.Pop();
                }
                dc.DrawEllipse(Art.Fill(night ? "#3f8a78" : "#62c3a0"), null, new Point(0, 0), 26, 26);
                // The design's smooth curves (t), written out as q: WPF has no t.
                dc.DrawGeometry(Art.Fill(night ? "#2f6f94" : "#4fa9dc"), null, Art.Path(
                    "M-20-12Q-12-21 -4-17Q4-13 -2-8Q-8-3 -11-3Q-14-3 -20-12z"
                    + "M6 2Q15-3 20 3Q25 9 17 15Q9 21 5 16Q1 11 2 7Q3 3 6 2z"
                    + "M-15 8Q-9 7 -8 13Q-7 19 -13 18Q-19 17 -18 11z"));
                dc.DrawEllipse(Art.Fill(night ? "#357565" : "#4fae8c"), null, new Point(8, -14), 3, 3);
                dc.Pop();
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
            return PoseAt((PlanetPart)part, FrameAt(stage, seconds));
        }

        // The mascot moves as at the campfire; the rest follows the design's keyframes.
        public static PartPose PoseAt(PlanetPart part, double seconds)
        {
            var pose = new PartPose { ScaleX = 1, ScaleY = 1, Opacity = 1 };
            // From Hop on, both scenes list the mascot's parts and the z's in the same order.
            if (part >= PlanetPart.Hop) return CampfireScene.PoseAt(PartName.Hop + (part - PlanetPart.Hop), seconds);
            if (part == PlanetPart.Planet)
            {
                double p = SceneMotion.Phase(seconds, 7);
                pose.Angle = SceneMotion.Key(p, SceneMotion.InOut, 0, -7, 0.5, 7, 1, -7);
            }
            else
            {
                double p = SceneMotion.Phase(seconds, 1.6);
                pose.ScaleX = pose.ScaleY = SceneMotion.Key(p, SceneMotion.Ease, 0, 1, 0.5, 1.25, 1, 1);
            }
            return pose;
        }
    }
}
