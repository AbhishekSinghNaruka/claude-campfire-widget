// The Handheld game scene (PLAN.md, F32). Opens no window. All data is made up.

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
    public static class F32GameTests
    {
        private static readonly int[] Five = { 84, 45, 15, 0 };       // for Low, Medium, High, Exhausted

        public static void CreateGivesTheSceneAfterPlanet()
        {
            Pictures.OnSta(delegate
            {
                Scene scene = Scenes.Create("game");
                Check.True(scene is GameScene, "the game scene");
                Check.Equal("game", scene.Id, "id");
                Check.Equal("Handheld game", scene.Name, "name");
                Check.Equal(Scenes.Ids.IndexOf("planet") + 1, Scenes.Ids.IndexOf("game"), "after Tiny planet");
                Check.Equal(Enum.GetValues(typeof(GamePart)).Length, scene.Parts.Count, "one name for each part");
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
                    // Two hearts left, so that the last one beats; the week also sets the stage.
                    ScreenModel model = Pictures.Numbers(Five[s], 90, 3, 4);
                    model.Logs = 2;
                    view.Show(model);
                    foreach (CampfirePart part in view.Parts.Where(p => p.IsShown))
                    {
                        shown.Add(part.Index);
                        PartPose first = view.Scene.ShownPose(part.Index, view.ShownStage, 0);
                        bool moves = false;
                        for (int f = 1; f < 100; f++)
                            moves |= !first.Equals(view.Scene.ShownPose(part.Index, view.ShownStage, f * 0.2));
                        Check.True(moves, (GamePart)part.Index + " never moves in stage " + view.ShownStage);
                        Matrix still = part.Matrix;
                        part.Move(5, 5, 1, 1, 0.5);
                        part.Still();
                        Check.Equal(still, part.Matrix, "still place of " + (GamePart)part.Index);
                    }
                }
                Check.Equal(view.Parts.Count, shown.Count, "every part is shown in some stage");
            });
        }

        public static void FramesGoForwardAtFiveASecond()
        {
            Scene scene = null;
            Pictures.OnSta(delegate { scene = new GameScene(); });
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

        public static void TheDotsFollowTheFiveHours()
        {
            Check.Equal(30, GameScene.DotsLeft(100), "all dots");
            Check.Equal(0, GameScene.Place(100), "at the start");
            Check.Equal(14, GameScene.DotsLeft(45), "dots at 45");
            Check.Equal(16, GameScene.Place(45), "place at 45");
            Check.Equal(0, GameScene.DotsLeft(0), "none at 0");
            Check.Equal(29, GameScene.Place(0), "at the end");
        }

        public static void NothingIsMadeUpWithoutNumbers()
        {
            Pictures.OnSta(delegate
            {
                CampfireView view = View();
                foreach (ScreenState state in new[] { ScreenState.SignIn, ScreenState.Error })
                {
                    view.Show(new ScreenModel { State = state });
                    foreach (GamePart part in new[] { GamePart.Dots, GamePart.Heart, GamePart.GameOver })
                        Check.True(!view.Parts[(int)part].IsShown, part + " without numbers");
                }
                foreach (int five in Five)
                {
                    view.Show(Pictures.Numbers(five, 90, 3, 4));
                    Check.Equal(five == 0, view.Parts[(int)GamePart.GameOver].IsShown, "GAME OVER at " + five);
                    Check.Equal(five > 0, view.Parts[(int)GamePart.Dots].IsShown, "dots at " + five);
                }
            });
        }

        public static void TheLastHeartBeatsWhenFewAreLeft()
        {
            Pictures.OnSta(delegate
            {
                CampfireView view = View();
                for (int hearts = 0; hearts <= 7; hearts++)
                {
                    ScreenModel model = Pictures.Numbers(45, 67, 3, 4);
                    model.Logs = hearts;
                    view.Show(model);
                    Check.Equal(hearts == 1 || hearts == 2, view.Parts[(int)GamePart.Heart].IsShown, "beating at " + hearts);
                }
            });
        }

        // Writes build\f32\sheet.png to compare with the design: day above, night below; Low to Exhausted, then signed out.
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
                            // The fifth column is signed out, without numbers.
                            ScreenModel model = s < 4 ? Pictures.Numbers(Five[s], 67, 3, 4)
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
                string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "f32");
                Directory.CreateDirectory(folder);
                using (FileStream file = File.Create(Path.Combine(folder, "sheet.png"))) encoder.Save(file);
            });
        }

        private static CampfireView View()
        {
            var view = new CampfireView();
            view.SetScene(Scenes.Create("game"));
            return view;
        }
    }
}
