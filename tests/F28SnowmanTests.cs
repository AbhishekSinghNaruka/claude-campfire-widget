// The Snowman scene (PLAN.md, F28). Opens no window. All data is made up.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Pictures = Campfire.Tests.F06CampfireViewTests;

namespace Campfire.Tests
{
    public static class F28SnowmanTests
    {
        private static readonly int[] Five = { 84, 45, 15, 0 };       // for Low, Medium, High, Exhausted

        public static void CreateGivesTheSceneAfterHotCocoa()
        {
            Pictures.OnSta(delegate
            {
                Scene scene = Scenes.Create("snowman");
                Check.True(scene is SnowmanScene, "the snowman scene");
                Check.Equal("snowman", scene.Id, "id");
                Check.Equal("Snowman", scene.Name, "name");
                Check.Equal(Scenes.Ids.IndexOf("cocoa") + 1, Scenes.Ids.IndexOf("snowman"), "after Hot cocoa");
                Check.Equal(Enum.GetValues(typeof(SnowmanPart)).Length, scene.Parts.Count, "one name for each part");
            });
        }

        public static void DrawsEverySituationInsideThePicture()
        {
            Pictures.OnSta(delegate
            {
                var models = new List<ScreenModel>();
                foreach (int five in new[] { 100, 84, 45, 15, 1, 0 })
                    foreach (int week in new[] { 100, 40, 0 })
                        models.Add(Pictures.Numbers(five, week, 3, 4));
                models.Add(new ScreenModel { State = ScreenState.Error });
                models.Add(new ScreenModel { State = ScreenState.SignIn });
                ScreenModel faded = Pictures.Numbers(45, 67, 3, 4);
                faded.State = ScreenState.Faded;
                models.Add(faded);

                CampfireView view = View();
                foreach (ScreenModel model in models)
                    foreach (bool night in new[] { false, true })
                    {
                        model.IsNight = night;
                        view.Show(model);
                        Pictures.Shot shot = Pictures.Render(view, 2);
                        for (int i = 0; i < shot.Width * shot.Height; i++)
                        {
                            if (shot.Pixels[i * 4 + 3] == 0) continue;
                            double x = shot.X(i), y = shot.Y(i);
                            // The window's limits, as for the campfire: soft shadows reach a little past the view.
                            Check.True(x > -4.5 && x < 164 && y > -4.5 && y < 124, "drawn outside the window at " + shot.Place(i));
                        }
                    }
            });
        }

        public static void EveryWeekLooksDifferent()
        {
            Pictures.OnSta(delegate
            {
                CampfireView view = View();
                foreach (bool night in new[] { false, true })
                {
                    var seen = new List<byte[]>();
                    for (int logs = 0; logs <= 7; logs++)
                    {
                        ScreenModel model = Pictures.Numbers(45, 67, 3, 4);
                        model.Logs = logs;
                        model.PlateText = "";
                        model.IsNight = night;
                        view.Show(model);
                        byte[] pixels = Pictures.Render(view, 2).Pixels;
                        Check.True(seen.All(other => !other.SequenceEqual(pixels)), "week " + logs + " looks like another");
                        seen.Add(pixels);
                    }
                }
            });
        }

        public static void EveryShownPartMovesAndStandsStill()
        {
            Pictures.OnSta(delegate
            {
                CampfireView view = View();
                var shown = new HashSet<int>();
                for (int s = 0; s < 4; s++)
                {
                    view.Show(Pictures.Numbers(Five[s], 90, 3, 4));
                    foreach (CampfirePart part in view.Parts.Where(p => p.IsShown))
                    {
                        shown.Add(part.Index);
                        PartPose first = view.Scene.ShownPose(part.Index, view.ShownStage, 0);
                        bool moves = false;
                        for (int f = 1; f < 100; f++)
                            moves |= !first.Equals(view.Scene.ShownPose(part.Index, view.ShownStage, f * 0.2));
                        Check.True(moves, (SnowmanPart)part.Index + " never moves in stage " + view.ShownStage);
                        Matrix still = part.Matrix;
                        part.Move(5, 5, 1, 1, 0.5);
                        part.Still();
                        Check.Equal(still, part.Matrix, "still place of " + (SnowmanPart)part.Index);
                    }
                }
                Check.Equal(view.Parts.Count, shown.Count, "every part is shown in some stage");
            });
        }

        public static void FramesGoForwardAtFiveASecond()
        {
            Scene scene = null;
            Pictures.OnSta(delegate { scene = new SnowmanScene(); });
            foreach (Stage stage in new[] { Stage.Low, Stage.Medium, Stage.High, Stage.Exhausted })
            {
                double time = 0;
                for (int i = 0; i < 5000; i++)
                {
                    double next = scene.NextFrame(stage, time);
                    Check.True(next > time + 0.19 && next < time + 0.21, "next frame after " + time + " is " + next);
                    Check.True(Math.Abs(scene.FrameAt(stage, next) - next) < 1e-6, "frame at " + next);
                    Check.True(Math.Abs(scene.FrameAt(stage, next - 0.01) - time) < 1e-6, "just before " + next);
                    time = next;
                }
            }
        }

        public static void TheSnowmanMeltsAwayWhenExhausted()
        {
            Pictures.OnSta(delegate
            {
                CampfireView view = View();
                foreach (int five in Five)
                {
                    view.Show(Pictures.Numbers(five, 90, 3, 4));
                    CampfirePart snowman = view.Parts[(int)SnowmanPart.Snowman];
                    Check.Equal(five > 0, snowman.IsShown, "a snowman at " + five);
                    for (int i = 0; i < 6; i++)
                        Check.True(view.Parts[(int)SnowmanPart.Flake1 + i].IsShown, "snow at " + five);
                }
                // Without numbers it gets the exhausted picture and reads no limits.
                view.Show(new ScreenModel { State = ScreenState.SignIn });
                Check.True(!view.Parts[(int)SnowmanPart.Snowman].IsShown, "no snowman without numbers");
            });
        }

        public static void SnowFallsAndTheSnowmanRocks()
        {
            PartPose early = SnowmanScene.PoseAt(SnowmanPart.Flake1, 0.4);
            PartPose late = SnowmanScene.PoseAt(SnowmanPart.Flake1, 2);
            Check.True(late.Y > early.Y && late.X > early.X, "the flake falls and drifts");
            Check.True(Math.Abs(SnowmanScene.PoseAt(SnowmanPart.Snowman, 0).Angle + 2) < 1e-6, "leans left");
            Check.True(Math.Abs(SnowmanScene.PoseAt(SnowmanPart.Snowman, 1.4).Angle - 2) < 1e-6, "leans right");
        }

        // Writes build\f28\sheet.png to compare with the design: day above, night below; Low to Exhausted.
        public static void SavePictures()
        {
            Pictures.OnSta(delegate
            {
                const int width = 704, height = 544;                 // one view with its margin, 4 times
                CampfireView view = View();
                var sheet = new DrawingVisual();
                using (DrawingContext dc = sheet.RenderOpen())
                {
                    dc.DrawRectangle(Brushes.SlateGray, null, new Rect(0, 0, width * 4, height * 2));
                    for (int night = 0; night < 2; night++)
                        for (int s = 0; s < 4; s++)
                        {
                            ScreenModel model = Pictures.Numbers(Five[s], 67, 3, 4);
                            model.IsNight = night == 1;
                            view.Show(model);
                            Pictures.Shot shot = Pictures.Render(view, 4);
                            dc.DrawImage(BitmapSource.Create(shot.Width, shot.Height, 96, 96, PixelFormats.Pbgra32,
                                null, shot.Pixels, shot.Width * 4), new Rect(s * width, night * height, width, height));
                        }
                }
                var bitmap = new RenderTargetBitmap(width * 4, height * 2, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(sheet);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "f28");
                Directory.CreateDirectory(folder);
                using (FileStream file = File.Create(Path.Combine(folder, "sheet.png"))) encoder.Save(file);
            });
        }

        private static CampfireView View()
        {
            var view = new CampfireView();
            view.SetScene(Scenes.Create("snowman"));
            return view;
        }
    }
}
