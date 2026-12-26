// The Handheld game scene (PLAN.md, F32): the mascot munches its way through a level on a handheld console.
// The dots left show the 5-hour limit, the hearts the week. Everything is in the design's units.

using System;
using System.Windows;
using System.Windows.Media;

namespace Campfire
{
    // The game scene's parts, in the order of their index.
    public enum GamePart
    {
        Dots, Heart, GameOver,
        Hop, EyesOpen, EyesHappy, Breathe, Blink, Shiver, Dart, Drip1, Drip2, Snooze, Bubble
    }

    public sealed class GameScene : Scene
    {
        private const double FrameLength = 0.2;     // five frames a second in every stage
        private const int DotCount = 30;

        private static readonly Matrix InView = Matrix.Identity;

        private static readonly Geometry HeartShape = Art.Path(
            "M0 3.8C-6-.5-3.5-4.5 0-1.8C3.5-4.5 6-.5 0 3.8z");

        private static readonly Drawing DayConsole = Console("#7c74d9", "#5f57bd");
        private static readonly Drawing NightConsole = Console("#3d3a78", "#2c2a5c");

        public GameScene() : base(
            new CampfirePart(0, 0, 0, 0, 1), // Dots, glowing
            new CampfirePart(0, 0, 0, 0, 1), // Heart, the last one when few are left
            new CampfirePart(0, 0, 0, 0, 1), // GameOver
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
            new CampfirePart(11.9, 12.5, 0, 0, 0.75) // Bubble
            )
        {
        }

        public override string Id { get { return "game"; } }
        public override string Name { get { return "Handheld game"; } }

        // How many dots are still to eat, for this much of the 5 hours.
        public static int DotsLeft(double left)
        {
            return (int)Math.Ceiling(Math.Max(0, Math.Min(100, left)) / 100 * DotCount);
        }

        // Where the mascot stands: place 0 to 29 along the level.
        public static int Place(double left)
        {
            return Math.Min(DotCount - 1, DotCount - DotsLeft(left));
        }

        // ---- The picture ----

        public override void Draw(ScenePainter paint, ScreenModel model, Stage stage, bool hasNumbers)
        {
            bool awake = stage != Stage.Exhausted;
            int place = hasNumbers ? Place(model.FiveHour.Left) : 0;
            int hearts = hasNumbers ? Math.Max(0, Math.Min(7, model.Logs)) : 0;
            bool low = hearts > 0 && hearts < 3;
            Drawing console = model.IsNight ? NightConsole : DayConsole;
            Drawing row = Hearts(hearts, low ? hearts - 1 : -1);

            paint.AddStillShadow(dc => dc.DrawDrawing(console));

            // From bottom to top.
            paint.AddStill(console);
            paint.AddStill(row);
            if (low) paint.AddPart((int)GamePart.Heart, InView, Heart(hearts - 1, true), false, false);
            if (hasNumbers && awake && place < DotCount - 1)
                paint.AddPart((int)GamePart.Dots, InView, Dots(place), false, false);
            Point at = At(place);
            AddMascot(paint, stage, new Matrix(0.75, 0, 0, 0.75, at.X - 10.5, at.Y - 7.3));
            if (hasNumbers && !awake) paint.AddPart((int)GamePart.GameOver, InView, GameOverText(), false, false);
        }

        private static void AddMascot(ScenePainter paint, Stage stage, Matrix place)
        {
            switch (stage)
            {
                case Stage.Low:
                    paint.AddPart((int)GamePart.Hop, place, Mascot.LowBody, true, true);
                    paint.AddNested((int)GamePart.Hop, (int)GamePart.EyesOpen, Mascot.EyesOpen, true);
                    paint.AddNested((int)GamePart.Hop, (int)GamePart.EyesHappy, Mascot.EyesHappy, true);
                    break;
                case Stage.Medium:
                    paint.AddPart((int)GamePart.Breathe, place, Mascot.MediumBody, true, true);
                    paint.AddNested((int)GamePart.Breathe, (int)GamePart.Blink, Mascot.LidsAndEyes, true);
                    break;
                case Stage.High:
                    paint.AddPart((int)GamePart.Shiver, place, Mascot.HighBody, true, true);
                    paint.AddNested((int)GamePart.Shiver, (int)GamePart.Dart, Mascot.Pupils, true);
                    paint.AddPart((int)GamePart.Drip1, place, Mascot.Drop1, true, true);
                    paint.AddPart((int)GamePart.Drip2, place, Mascot.Drop2, true, true);
                    break;
                default:
                    paint.AddPart((int)GamePart.Snooze, place, Mascot.ExhaustedBody, true, true);
                    paint.AddPart((int)GamePart.Bubble, place, Mascot.Bubble, true, false);
                    break;
            }
        }

        // The level runs along three rows, the middle one from right to left.
        private static Point At(int i)
        {
            int row = i / 10, column = i % 10;
            return new Point(17 + (row % 2 != 0 ? 9 - column : column) * 14, 45 + row * 18);
        }

        // The case, the screen, the walls of the level and the buttons.
        private static Drawing Console(string face, string edge)
        {
            return Art.Record(dc =>
            {
                // One unit short of the design's bottom, so that the shadow stays inside the window.
                dc.DrawRoundedRectangle(Art.Fill(edge), null, new Rect(0, 12, 160, 119), 13, 13);
                dc.DrawRoundedRectangle(Art.Fill(face), null, new Rect(0, 12, 160, 116), 13, 13);
                dc.DrawRoundedRectangle(Art.Fill("#10162b"), null, new Rect(5, 18, 150, 79), 7, 7);
                dc.DrawGeometry(Art.Fill("#2b3560"), null, Art.Path(
                    "M124 24.5h4v6h-4zM131 24.5h4v6h-4zM138 24.5h4v6h-4zM145 24.5h4v6h-4z"));
                dc.DrawGeometry(null, Art.Line("#4d7dff", 1.6, true),
                    Art.Path("M9 36h142M9 54h126M25 72h126M9 91h142M9 36v55M151 36v55"));
                dc.DrawGeometry(Art.Fill("#1c1f3f"), null, Art.Path("M5 112h4v-4h4v4h4v4h-4v4h-4v-4h-4z"));
                dc.DrawEllipse(Art.Fill("#ff5470"), null, new Point(145, 118), 4, 4);
                dc.DrawEllipse(Art.Fill("#ffcb52"), null, new Point(152, 109), 4, 4);
            });
        }

        // Seven hearts; the one at skip is left out, for its part draws it.
        private static Drawing Hearts(int lit, int skip)
        {
            return Art.Record(dc =>
            {
                for (int i = 0; i < 7; i++)
                    if (i != skip) dc.DrawDrawing(Heart(i, i < lit));
            });
        }

        private static Drawing Heart(int i, bool lit)
        {
            return Art.Record(dc =>
            {
                dc.PushTransform(new MatrixTransform(1.15, 0, 0, 1.15, 15 + i * 12, 27.5));
                dc.DrawGeometry(Art.Fill(lit ? "#ff5470" : "#38405f"), null, HeartShape);
                dc.Pop();
            });
        }

        // The dots after the mascot's place; every tenth is a big one.
        private static Drawing Dots(int place)
        {
            return Art.Record(dc =>
            {
                Brush small = Art.Fill("#ffe9b8"), big = Art.Fill("#ffcb52");
                for (int i = place + 1; i < DotCount; i++)
                {
                    bool end = i % 10 == 9;
                    double radius = end ? 3.2 : 1.7;
                    dc.DrawEllipse(end ? big : small, null, At(i), radius, radius);
                }
            });
        }

        private static Drawing GameOverText()
        {
            return Art.Record(dc =>
            {
                Brush red = Art.Fill("#ff8f86");
                FormattedText text = CampfireView.Write("GAME OVER", 14, FontWeights.Bold, red);
                dc.DrawText(text, new Point(80 - text.Width / 2, 62 - text.Baseline));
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
            return PoseAt((GamePart)part, FrameAt(stage, seconds));
        }

        // The mascot moves as at the campfire; the rest follows the design's keyframes.
        public static PartPose PoseAt(GamePart part, double seconds)
        {
            // From Hop on, both scenes list the mascot's parts in the same order.
            if (part >= GamePart.Hop) return CampfireScene.PoseAt(PartName.Hop + (part - GamePart.Hop), seconds);
            var pose = new PartPose { ScaleX = 1, ScaleY = 1, Opacity = 1 };
            double period = part == GamePart.GameOver ? 2 : 1;
            double faintest = part == GamePart.Dots ? 0.75 : 0.35;
            pose.Opacity = SceneMotion.Key(SceneMotion.Phase(seconds, period), SceneMotion.Ease,
                0, 1, 0.5, faintest, 1, 1);
            return pose;
        }
    }
}
