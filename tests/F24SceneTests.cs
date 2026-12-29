// The scene list: the contract every scene keeps, and changing the scene on show (PLAN.md, F24).

using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Campfire.Tests
{
    public static class F24SceneTests
    {
        // A second scene, made up: one square that sways and turns.
        private sealed class SwayScene : Scene
        {
            public SwayScene() : base(new CampfirePart(10, 10, 0, 0, 1)) { }

            public override string Id { get { return "sway"; } }
            public override string Name { get { return "Sway"; } }

            public override void Draw(ScenePainter paint, ScreenModel model, Stage stage, bool hasNumbers)
            {
                Drawing square = new GeometryDrawing(Brushes.Red, null, new RectangleGeometry(new Rect(5, 5, 10, 10)));
                paint.AddStillShadow(dc => dc.DrawDrawing(square));
                paint.AddPart(0, Matrix.Identity, square, true, false);
            }

            public override double FrameAt(Stage stage, double seconds)
            {
                return SceneMotion.FrameAt(new[] { 0, 0.05 }, 0.1, seconds);
            }

            public override double NextFrame(Stage stage, double seconds)
            {
                return SceneMotion.NextFrame(new[] { 0, 0.05 }, 0.1, seconds);
            }

            public override PartPose ShownPose(int part, Stage stage, double seconds)
            {
                return new PartPose { X = 1, ScaleX = 1, ScaleY = 1, Opacity = 1, Angle = 15 };
            }
        }

        public static void UnknownIdGivesTheCampfire()
        {
            OnSta(delegate
            {
                foreach (string id in new[] { "no such scene", "", null, "campfire" })
                {
                    Scene scene = Scenes.Create(id);
                    Check.Equal("campfire", scene.Id, "id for " + id);
                    Check.Equal("Forest campfire", scene.Name, "name for " + id);
                    Check.True(!scene.HasOwnPlate, "the campfire uses the view's plate");
                }
                Check.Equal(Scenes.Ids.Count, Scenes.Names.Count, "one name for each id");
                for (int i = 0; i < Scenes.Ids.Count; i++)
                {
                    Check.Equal(Scenes.Ids[i], Scenes.Create(Scenes.Ids[i]).Id, "id " + i);
                    Check.Equal(Scenes.Names[i], Scenes.Create(Scenes.Ids[i]).Name, "name " + i);
                }
                Check.Equal("campfire", new CampfireView().Scene.Id, "a new view's scene");
            });
        }

        public static void AngleTurnsAboutTheOrigin()
        {
            OnSta(delegate
            {
                var part = new CampfirePart(10, 20, 0, 0, 1);
                part.Move(3, 4, 2, 2, 1, 90);
                Point origin = part.Matrix.Transform(new Point(10, 20));
                Point right = part.Matrix.Transform(new Point(11, 20));
                Check.True((origin - new Point(13, 24)).Length < 1e-9, "the origin only shifts: " + origin);
                Check.True((right - new Point(13, 26)).Length < 1e-9, "right of it turns downwards: " + right);
                part.Move(3, 4, 2, 2, 1);
                Check.Equal(new Matrix(2, 0, 0, 2, -7, -16), part.Matrix, "no angle");
            });
        }

        public static void SceneChangesWhileMoving()
        {
            OnSta(delegate
            {
                var view = new CampfireView();
                view.Show(Live());
                var motion = new CampfireMotion();
                motion.Start(view);
                Pump(0.3);

                var sway = new SwayScene();
                view.SetScene(sway);
                Check.True(object.ReferenceEquals(sway, view.Scene), "the new scene");
                Check.Equal(1, view.Parts.Count, "only its parts");
                Check.True(view.Part(0).IsShown, "drawn with the last numbers");
                Pump(1.5);
                Check.True(!view.Part(0).Matrix.IsIdentity && view.Part(0).Matrix.M12 != 0, "the new part moves");

                view.SetScene(Scenes.Create("campfire"));
                Pump(1.5);
                Check.True(view.Part(PartName.Breathe).IsShown, "the campfire is back");
                Check.True(!view.Part(PartName.Flick).Matrix.IsIdentity || !view.Part(PartName.Breathe).Matrix.IsIdentity,
                    "and moves");

                view.SetScene(sway);
                Pump(1.5);
                motion.Stop();
                Matrix still = view.Part(0).Matrix;
                Check.True(still.IsIdentity, "still after Stop");
                Pump(0.3);
                Check.Equal(still, view.Part(0).Matrix, "and stays still");
            });
        }

        public static void OldSceneIsReleased()
        {
            OnSta(delegate
            {
                var view = new CampfireView();
                view.Show(Live());
                var motion = new CampfireMotion();
                motion.Start(view);
                WeakReference[] old = ShowAndReplace(view);
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                Check.True(!old[0].IsAlive, "the old scene is still held");
                Check.True(!old[1].IsAlive, "one of its parts is still held");
                motion.Stop();
                GC.KeepAlive(view);
            });
        }

        // In a method of its own, so that nothing here holds the old scene.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference[] ShowAndReplace(CampfireView view)
        {
            var scene = new CampfireScene();
            view.SetScene(scene);
            Pump(0.3);
            var old = new[] { new WeakReference(scene), new WeakReference(scene.Parts[0]) };
            view.SetScene(new SwayScene());
            return old;
        }

        private static ScreenModel Live()
        {
            return new ScreenModel
            {
                State = ScreenState.Live,
                Stage = Stage.Medium,
                FiveHour = new LimitView { Left = 45 },
                Weekly = new LimitView { Left = 60 }
            };
        }

        private static void Pump(double seconds)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            timer.Tick += delegate { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        private static void OnSta(Action action)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try { action(); }
                catch (Exception e) { failure = e; }
                finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) throw new Exception(failure.Message, failure);
        }
    }
}
