// The Dinosaur family scene (PLAN.md, F30). Opens no window. All data is made up.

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
    public static class F30DinoTests
    {
        private static readonly int[] Five = { 84, 45, 15, 0 };       // for Low, Medium, High, Exhausted

        public static void CreateGivesTheSceneBetweenRocketAndPlanet()
        {
            Pictures.OnSta(delegate
            {
                Scene scene = Scenes.Create("dinos");
                Check.True(scene is DinoScene, "the dinosaur scene");
                Check.Equal("dinos", scene.Id, "id");
                Check.Equal("Dinosaur family", scene.Name, "name");
                Check.Equal(Scenes.Ids.IndexOf("rocket") + 1, Scenes.Ids.IndexOf("dinos"), "after Rocket");
                Check.Equal(Scenes.Ids.IndexOf("planet") - 1, Scenes.Ids.IndexOf("dinos"), "before Tiny planet");
                Check.Equal(Enum.GetValues(typeof(DinoPart)).Length, scene.Parts.Count, "one name for each part");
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
                    view.Show(Week(Five[s], 3, false));
                    foreach (CampfirePart part in view.Parts.Where(p => p.IsShown))
                    {
                        shown.Add(part.Index);
                        PartPose first = view.Scene.ShownPose(part.Index, view.ShownStage, 0);
                        bool moves = false;
                        for (int f = 1; f < 100; f++)
                            moves |= !first.Equals(view.Scene.ShownPose(part.Index, view.ShownStage, f * 0.25));
                        Check.True(moves, (DinoPart)part.Index + " never moves in stage " + view.ShownStage);
                        Matrix still = part.Matrix;
                        part.Move(5, 5, 1, 1, 0.5);
                        part.Still();
                        Check.Equal(still, part.Matrix, "still place of " + (DinoPart)part.Index);
                    }
                }
                Check.Equal(view.Parts.Count, shown.Count, "every part is shown in some stage");
            });
        }

        public static void FramesGoForwardAtFourASecond()
        {
            Scene scene = null;
            Pictures.OnSta(delegate { scene = new DinoScene(); });
            foreach (Stage stage in new[] { Stage.Low, Stage.Medium, Stage.High, Stage.Exhausted })
            {
                double time = 0;
                for (int i = 0; i < 5000; i++)
                {
                    double next = scene.NextFrame(stage, time);
                    Check.True(next > time + 0.24 && next < time + 0.26, "next frame after " + time + " is " + next);
                    Check.True(Math.Abs(scene.FrameAt(stage, next) - next) < 1e-6, "frame at " + next);
                    Check.True(Math.Abs(scene.FrameAt(stage, next - 0.01) - time) < 1e-6, "just before " + next);
                    time = next;
                }
            }
        }

        public static void AsManyBabiesAreAwakeAsTheWeekGives()
        {
            Pictures.OnSta(delegate
            {
                CampfireView view = View();
                for (int logs = 0; logs <= 7; logs++)
                {
                    view.Show(Week(45, logs, false));
                    Check.Equal(logs > 0, view.Parts[(int)DinoPart.AwakeA].IsShown, "first awake group at " + logs);
                    Check.Equal(logs > 1, view.Parts[(int)DinoPart.AwakeB].IsShown, "second awake group at " + logs);
                    Check.Equal(logs < 7, Napping(view), "someone naps at " + logs);
                }
                // Without numbers all nap, whatever the model still holds.
                foreach (ScreenState state in new[] { ScreenState.SignIn, ScreenState.Error })
                {
                    ScreenModel model = Week(45, 5, false);
                    model.State = state;
                    view.Show(model);
                    Check.True(!view.Parts[(int)DinoPart.AwakeA].IsShown && !view.Parts[(int)DinoPart.AwakeB].IsShown,
                        "a baby awake without numbers");
                    Check.True(!view.Parts[(int)DinoPart.Lava1].IsShown, "lava without numbers");
                    view.Show(new ScreenModel { State = state });
                }
            });
        }

        public static void TheVolcanoCalmsDown()
        {
            Pictures.OnSta(delegate
            {
                CampfireView view = View();
                for (int s = 0; s < 4; s++)
                {
                    view.Show(Week(Five[s], 3, false));
                    Check.Equal(s < 3, view.Parts[(int)DinoPart.Lava1].IsShown, "lava bubbles at " + Five[s]);
                    Check.Equal(s < 2, view.Parts[(int)DinoPart.Erupt1].IsShown, "sparks at " + Five[s]);
                    Check.Equal(s >= 2, view.Parts[(int)DinoPart.Smoke].IsShown, "smoke at " + Five[s]);
                }
            });
        }

        // Shadows aside, everything stays whole inside the 160 x 120 picture at every frame.
        public static void NoMovingPartLeavesThePicture()
        {
            Pictures.OnSta(delegate
            {
                CampfireView view = View();
                for (int s = 0; s < 4; s++)
                    foreach (int logs in new[] { 0, 7 })
                    {
                        view.Show(Week(Five[s], logs, false));
                        foreach (CampfirePart part in view.Parts.Where(p => p.IsShown
                            && p.Index <= (int)DinoPart.Smoke))
                            for (int f = 0; f < 200; f++)
                            {
                                PartPose pose = view.Scene.ShownPose(part.Index, view.ShownStage, f * 0.25);
                                if (pose.Opacity == 0) continue;
                                part.Move(pose.X, pose.Y, pose.ScaleX, pose.ScaleY, pose.Opacity, pose.Angle);
                                Rect box = part.Matrix.IsIdentity ? VisualTreeHelper.GetDescendantBounds(part.Picture)
                                    : Rect.Transform(VisualTreeHelper.GetDescendantBounds(part.Picture), part.Matrix);
                                Check.True(box.Left >= 0 && box.Right <= 160 && box.Top >= 0 && box.Bottom <= 124,
                                    (DinoPart)part.Index + " leaves the picture: " + box);
                            }
                    }
            });
        }

        // Writes build\f30\sheet.png: day above, night below; Low to Exhausted, then without numbers.
        public static void SavePictures()
        {
            Pictures.OnSta(delegate
            {
                const int width = 704, height = 544;                 // one view with its margin, 4 times
                CampfireView view = View();
                var sheet = new DrawingVisual();
                using (DrawingContext dc = sheet.RenderOpen())
                {
                    dc.DrawRectangle(Brushes.SlateGray, null, new Rect(0, 0, width * 5, height * 2));
                    for (int night = 0; night < 2; night++)
                        for (int s = 0; s < 5; s++)
                        {
                            ScreenModel model = s < 4 ? Pictures.Numbers(Five[s], new[] { 86, 57, 28, 14 }[s], 3, 4)
                                : new ScreenModel { State = ScreenState.SignIn };
                            model.IsNight = night == 1;
                            view.Show(model);
                            Pictures.Shot shot = Pictures.Render(view, 4);
                            dc.DrawImage(BitmapSource.Create(shot.Width, shot.Height, 96, 96, PixelFormats.Pbgra32,
                                null, shot.Pixels, shot.Width * 4), new Rect(s * width, night * height, width, height));
                        }
                }
                var bitmap = new RenderTargetBitmap(width * 5, height * 2, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(sheet);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "f30");
                Directory.CreateDirectory(folder);
                using (FileStream file = File.Create(Path.Combine(folder, "sheet.png"))) encoder.Save(file);
            });
        }

        private static ScreenModel Week(int five, int logs, bool night)
        {
            ScreenModel model = Pictures.Numbers(five, 67, 3, 4);
            model.Logs = logs;
            model.IsNight = night;
            return model;
        }

        private static bool Napping(CampfireView view)
        {
            return view.Parts[(int)DinoPart.NapA].IsShown || view.Parts[(int)DinoPart.NapB].IsShown;
        }

        private static CampfireView View()
        {
            var view = new CampfireView();
            view.SetScene(Scenes.Create("dinos"));
            return view;
        }
    }
}
