// The Rocket scene (PLAN.md, F29). Opens no window. All data is made up.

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
    public static class F29RocketTests
    {
        private static readonly int[] Five = { 84, 45, 15, 0 };       // for Low, Medium, High, Exhausted

        public static void CreateGivesTheSceneAfterSnowman()
        {
            Pictures.OnSta(delegate
            {
                Scene scene = Scenes.Create("rocket");
                Check.True(scene is RocketScene, "the rocket scene");
                Check.Equal("rocket", scene.Id, "id");
                Check.Equal("Rocket", scene.Name, "name");
                Check.Equal(Scenes.Ids.IndexOf("snowman") + 1, Scenes.Ids.IndexOf("rocket"), "after Snowman");
                Check.Equal(Enum.GetValues(typeof(RocketPart)).Length, scene.Parts.Count, "one name for each part");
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
                        Check.True(moves, (RocketPart)part.Index + " never moves in stage " + view.ShownStage);
                        Matrix still = part.Matrix;
                        part.Move(5, 5, 1, 1, 0.5);
                        part.Still();
                        Check.Equal(still, part.Matrix, "still place of " + (RocketPart)part.Index);
                    }
                }
                Check.Equal(view.Parts.Count, shown.Count, "every part is shown in some stage");
            });
        }

        public static void FramesGoForwardAtFiveASecond()
        {
            Scene scene = null;
            Pictures.OnSta(delegate { scene = new RocketScene(); });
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

        public static void TheRocketLandsWhenExhausted()
        {
            Pictures.OnSta(delegate
            {
                CampfireView view = View();
                foreach (int five in Five)
                {
                    view.Show(Pictures.Numbers(five, 90, 3, 4));
                    Check.Equal(five > 0, view.Parts[(int)RocketPart.Rocket].IsShown, "flying at " + five);
                    Check.Equal(five > 0, view.Parts[(int)RocketPart.Flame].IsShown, "a flame at " + five);
                    Check.Equal(five == 0, view.Parts[(int)RocketPart.Smoke1].IsShown, "smoke at " + five);
                }
                // Without numbers it gets the exhausted picture and reads no limits.
                view.Show(new ScreenModel { State = ScreenState.SignIn });
                Check.True(!view.Parts[(int)RocketPart.Flame].IsShown, "no flame without numbers");
            });
        }

        public static void TheFlameAndTheRocketFloatTogether()
        {
            PartPose rocket = RocketScene.PoseAt(RocketPart.Rocket, 1.2);
            Check.True(Math.Abs(rocket.Y + 4) < 1e-6, "highest at half the time");
            Check.Equal(rocket.Y, RocketScene.PoseAt(RocketPart.Flame, 1.2).Y, "the flame goes with it");
            Check.True(RocketScene.PoseAt(RocketPart.Flame, 0.2).ScaleY > 1, "the flame stretches");
            Check.Equal(0.0, RocketScene.PoseAt(RocketPart.Smoke2, 1).Opacity, "the second puff waits");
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
                string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "f29");
                Directory.CreateDirectory(folder);
                using (FileStream file = File.Create(Path.Combine(folder, "sheet.png"))) encoder.Save(file);
            });
        }

        private static CampfireView View()
        {
            var view = new CampfireView();
            view.SetScene(Scenes.Create("rocket"));
            return view;
        }
    }
}
