// Moves the parts of the scene on show, in a few steps a second (PLAN.md, F07).
// One redraw of the see-through window costs a few milliseconds, so all parts of a stage change on the
// same frames, one timer sleeps from one frame to the next, and a part is only touched when its pose changes.
// No WPF animations and no CompositionTarget.Rendering: both redraw 60 times a second.

using System;
using System.Diagnostics;
using System.Windows.Media;
using System.Windows.Threading;

namespace Campfire
{
    public sealed class CampfireMotion
    {
        private const double TimerSlack = 0.008;       // Windows timers can fire a little early or late
        private const double ShortestWait = 0.001;
        private const double LookAgain = 1;            // while nothing moves

        private CampfireView view;                     // null while stopped
        private DispatcherTimer timer;
        private readonly Stopwatch clock = new Stopwatch();
        private bool live;                             // what the view showed at the last look
        private Stage stage;
        private double frame;                          // the frame on the screen
        private int scenes;                            // view.SceneChanges at the last look

        public void Start(CampfireView view)
        {
            if (view == null) throw new ArgumentNullException("view");
            view.VerifyAccess();
            if (view == this.view)
            {
                Look();
                return;
            }

            Stop();
            this.view = view;
            timer = new DispatcherTimer(DispatcherPriority.Normal, view.Dispatcher);
            timer.Tick += delegate { Look(); };
            Begin();
            Wait(0);
            timer.Start();
        }

        public void Stop()
        {
            if (view == null) return;
            timer.Stop();
            timer = null;
            clock.Reset();
            foreach (CampfirePart part in view.Parts) part.Still();
            view = null;
        }

        // The view has no event, so every tick reads what it shows.
        private void Look()
        {
            if (view == null) return;
            bool nowLive = view.ShownState == ScreenState.Live;
            double time = clock.Elapsed.TotalSeconds + TimerSlack;

            if (view.SceneChanges != scenes || nowLive != live || (nowLive && view.ShownStage != stage))
            {
                Begin();
                time = 0;
            }
            else if (live)
            {
                double latest = view.Scene.FrameAt(stage, time);
                if (latest != frame)
                {
                    frame = latest;
                    Place(view, time);
                }
            }
            Wait(time);
        }

        // Time starts at 0, with the parts where they are then.
        private void Begin()
        {
            scenes = view.SceneChanges;
            live = view.ShownState == ScreenState.Live;
            stage = view.ShownStage;
            frame = 0;
            clock.Restart();
            Place(view, 0);
        }

        // Sleeps until the frame after the one just placed.
        private void Wait(double placed)
        {
            double wait = LookAgain;
            if (live) wait = Math.Max(ShortestWait, view.Scene.NextFrame(stage, placed) - clock.Elapsed.TotalSeconds);
            timer.Interval = TimeSpan.FromSeconds(wait);
        }

        public static void Place(CampfireView view, double seconds)
        {
            bool live = view.ShownState == ScreenState.Live;
            foreach (CampfirePart part in view.Parts)
            {
                // WPF does not redraw for a value that is already there, so Still needs no test of its own.
                if (!live || !part.IsShown)
                {
                    part.Still();
                    continue;
                }
                PartPose pose = view.Scene.ShownPose(part.Index, view.ShownStage, seconds);
                if (!IsAt(part, pose)) part.Move(pose.X, pose.Y, pose.ScaleX, pose.ScaleY, pose.Opacity, pose.Angle);
            }
        }

        // The matrix is the one CampfirePart.Move builds.
        private static bool IsAt(CampfirePart part, PartPose pose)
        {
            Matrix wanted = CampfirePart.Placed(part.Origin, pose.X, pose.Y, pose.ScaleX, pose.ScaleY, pose.Angle);
            return part.Matrix == wanted && part.Opacity == pose.Opacity;
        }
    }
}
