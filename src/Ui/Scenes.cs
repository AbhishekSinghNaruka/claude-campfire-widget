// The contract every scene keeps (PLAN.md, section 11): its parts, its picture and how it moves.
// Also the list of scenes, the painter they draw with and the motion helpers they share.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace Campfire
{
    public struct PartPose { public double X, Y, ScaleX, ScaleY, Opacity, Angle; }   // the arguments of CampfirePart.Move

    // One thing that can move. It lives as long as its scene: Show changes what is in it, never where it is.
    public sealed class CampfirePart
    {
        private readonly MatrixTransform transform = new MatrixTransform();
        private readonly double stillX;
        private readonly double stillY;
        private readonly double stillOpacity;

        public CampfirePart(double originX, double originY,
            double stillX, double stillY, double stillOpacity)
        {
            Origin = new Point(originX, originY);
            this.stillX = stillX;
            this.stillY = stillY;
            this.stillOpacity = stillOpacity;

            Picture = new ContainerVisual { Transform = transform };
            Shadow = new ContainerVisual { Transform = transform };
            PictureFrame = new ContainerVisual();
            ShadowFrame = new ContainerVisual();
            ShadowFrame.Children.Add(Shadow);
            Still();
        }

        public int Index { get; internal set; }               // its place in Scene.Parts
        public bool IsShown { get; internal set; }
        public Point Origin { get; private set; }
        public Matrix Matrix { get { return transform.Matrix; } }
        public double Opacity { get { return Picture.Opacity; } }

        // The picture and its shadow share one transform, so they always move together.
        internal ContainerVisual Picture { get; private set; }
        internal ContainerVisual Shadow { get; private set; }

        // These hold the part's fixed place and size. Nested parts use their parent's.
        internal ContainerVisual PictureFrame { get; private set; }
        internal ContainerVisual ShadowFrame { get; private set; }

        // Scale about Origin, then shift, as CSS does. All in the part's own units.
        public void Move(double x, double y, double scaleX, double scaleY, double opacity)
        {
            Move(x, y, scaleX, scaleY, opacity, 0);
        }

        // The same, turned about Origin by angle degrees, clockwise, after scaling.
        public void Move(double x, double y, double scaleX, double scaleY, double opacity, double angle)
        {
            transform.Matrix = Placed(Origin, x, y, scaleX, scaleY, angle);
            Picture.Opacity = opacity;
            Shadow.Opacity = opacity;
        }

        internal static Matrix Placed(Point origin, double x, double y, double scaleX, double scaleY, double angle)
        {
            var matrix = new Matrix(scaleX, 0, 0, scaleY,
                origin.X + x - scaleX * origin.X, origin.Y + y - scaleY * origin.Y);
            if (angle != 0) matrix.RotateAt(angle, origin.X + x, origin.Y + y);
            return matrix;
        }

        public void Still()
        {
            Move(stillX, stillY, 1, 1, stillOpacity);
        }

        internal void Empty()
        {
            IsShown = false;
            Picture.Children.Clear();
            Shadow.Children.Clear();
            PictureFrame.Children.Clear();
        }
    }

    // One animated picture around the numbers. The view holds the one on show.
    public abstract class Scene
    {
        private readonly ReadOnlyCollection<CampfirePart> parts;

        // The parts are the scene's own, and each is reached by its place in this list.
        protected Scene(params CampfirePart[] own)
        {
            for (int i = 0; i < own.Length; i++) own[i].Index = i;
            parts = new ReadOnlyCollection<CampfirePart>(own);
        }

        public abstract string Id { get; }
        public abstract string Name { get; }
        public virtual bool HasOwnPlate { get { return false; } }
        public IList<CampfirePart> Parts { get { return parts; } }

        public CampfirePart Part(int index)
        {
            return parts[index];
        }

        // Adds stills, parts, nested parts and shadows, from bottom to top.
        public abstract void Draw(ScenePainter paint, ScreenModel model, Stage stage, bool hasNumbers);

        // The last frame at or before seconds, and the one after it.
        public abstract double FrameAt(Stage stage, double seconds);
        public abstract double NextFrame(Stage stage, double seconds);

        // Where a part is on the screen at this time.
        public abstract PartPose ShownPose(int part, Stage stage, double seconds);
    }

    // Every scene, in the menu's order.
    public static class Scenes
    {
        private static readonly ReadOnlyCollection<string> ids =
            new ReadOnlyCollection<string>(new[] { "campfire", "cocoa", "snowman", "rocket", "dinos", "planet", "game" });
        private static readonly ReadOnlyCollection<string> names =
            new ReadOnlyCollection<string>(new[] { "Forest campfire", "Hot cocoa", "Snowman", "Rocket", "Dinosaur family", "Tiny planet", "Handheld game" });

        public static IList<string> Ids { get { return ids; } }
        public static IList<string> Names { get { return names; } }

        // A new scene each time. An unknown id gives the campfire.
        public static Scene Create(string id)
        {
            switch (id)
            {
                case "cocoa": return new CocoaScene();
                case "snowman": return new SnowmanScene();
                case "rocket": return new RocketScene();
                case "dinos": return new DinoScene();
                case "planet": return new PlanetScene();
                case "game": return new GameScene();
                default: return new CampfireScene();
            }
        }
    }

    // What a scene draws with. Everything is added from bottom to top.
    public sealed class ScenePainter
    {
        private const double ShadowOpacity = 0.45;
        private const double ShadowDown = 1;
        private const double ShadowBlur = 4.5;     // 3 x the design's sigma of 1.5
        private const double ShadowMargin = 6;
        private static readonly Color ShadowColor = Color.FromRgb(10, 20, 25);

        private readonly Scene scene;
        private readonly ContainerVisual shadowLayer;
        private readonly ContainerVisual pictureLayer;
        private readonly Drawing plate;                 // null when the scene draws its own

        internal ScenePainter(Scene scene, ContainerVisual shadowLayer, ContainerVisual pictureLayer, Drawing plate)
        {
            this.scene = scene;
            this.shadowLayer = shadowLayer;
            this.pictureLayer = pictureLayer;
            this.plate = plate;
        }

        public void AddStill(Drawing drawing)
        {
            pictureLayer.Children.Add(VisualOf(drawing, false));
        }

        // Puts a part on top of the picture so far. crisp keeps the pixels of pixel art sharp.
        public void AddPart(int index, Matrix place, Drawing drawing, bool hasShadow, bool crisp)
        {
            CampfirePart part = scene.Part(index);
            Transform frame = Frozen(place);
            part.IsShown = true;
            part.Picture.Children.Add(VisualOf(drawing, crisp));
            part.PictureFrame.Transform = frame;
            part.PictureFrame.Children.Add(part.Picture);
            pictureLayer.Children.Add(part.PictureFrame);
            if (!hasShadow) return;

            // The shadow picture is in view units, so the part's place is undone inside its motion.
            Matrix undo = place;
            undo.Invert();
            DrawingVisual shadow = ShadowOf(drawing, place);
            shadow.Transform = Frozen(undo);
            part.Shadow.Children.Add(shadow);
            part.ShadowFrame.Transform = frame;
            shadowLayer.Children.Add(part.ShadowFrame);
        }

        // A part that lies on another one: it moves with it and needs no shadow.
        public void AddNested(int parent, int index, Drawing drawing, bool crisp)
        {
            CampfirePart part = scene.Part(index);
            part.IsShown = true;
            part.Picture.Children.Add(VisualOf(drawing, crisp));
            scene.Part(parent).Picture.Children.Add(part.Picture);
        }

        // One shadow for everything that never moves, with the plate's, which lies on top.
        public void AddStillShadow(Action<DrawingContext> draw)
        {
            Drawing all = Art.Record(dc =>
            {
                draw(dc);
                if (plate != null) dc.DrawDrawing(plate);
            });
            shadowLayer.Children.Add(ShadowOf(all, Matrix.Identity));
        }

        // A small ready-made picture of the shadow, because a live effect would cost time on every movement.
        public static DrawingVisual ShadowOf(Drawing drawing, Matrix place)
        {
            Rect area = Rect.Transform(drawing.Bounds, place);
            area.Inflate(ShadowMargin, ShadowMargin);
            double left = Math.Floor(area.Left);
            double top = Math.Floor(area.Top);
            int width = (int)(Math.Ceiling(area.Right) - left);
            int height = (int)(Math.Ceiling(area.Bottom) - top);

            var shape = new DrawingVisual
            {
                Effect = new BlurEffect
                {
                    Radius = ShadowBlur,
                    KernelType = KernelType.Gaussian,
                    RenderingBias = RenderingBias.Quality
                }
            };
            using (DrawingContext dc = shape.RenderOpen())
            {
                dc.PushTransform(Frozen(place));
                dc.DrawDrawing(drawing);
            }
            var holder = new ContainerVisual { Transform = Frozen(new Matrix(1, 0, 0, 1, -left, -top)) };
            holder.Children.Add(shape);
            var blurred = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            blurred.Render(holder);

            // Keep the shape's alpha and replace its colours.
            int stride = width * 4;
            var pixels = new byte[stride * height];
            blurred.CopyPixels(pixels, stride, 0);
            for (int i = 0; i < pixels.Length; i += 4)
            {
                double alpha = pixels[i + 3] * ShadowOpacity;
                pixels[i] = ToByte(ShadowColor.B * alpha / 255);
                pixels[i + 1] = ToByte(ShadowColor.G * alpha / 255);
                pixels[i + 2] = ToByte(ShadowColor.R * alpha / 255);
                pixels[i + 3] = ToByte(alpha);
            }
            BitmapSource image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
            image.Freeze();

            var shadow = new DrawingVisual();
            using (DrawingContext dc = shadow.RenderOpen())
                dc.DrawImage(image, new Rect(left, top + ShadowDown, width, height));
            return shadow;
        }

        private static byte ToByte(double value)
        {
            return (byte)Math.Round(value);
        }

        private static DrawingVisual VisualOf(Drawing drawing, bool crisp)
        {
            DrawingVisual visual = crisp ? new PixelVisual() : new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen()) dc.DrawDrawing(drawing);
            return visual;
        }

        private static Transform Frozen(Matrix matrix)
        {
            var transform = new MatrixTransform(matrix);
            transform.Freeze();
            return transform;
        }
    }

    // Frames and keyframes, for every scene.
    public static class SceneMotion
    {
        public const double Rounding = 0.000001;      // a time this close before a frame counts as the frame

        // ---- Frames: the times within one repeat at which the picture changes ----

        public static double FrameAt(double[] frames, double repeat, double seconds)
        {
            double start;
            int index = Find(frames, repeat, seconds, out start);
            return start + frames[index];
        }

        public static double NextFrame(double[] frames, double repeat, double seconds)
        {
            double start;
            int next = Find(frames, repeat, seconds, out start) + 1;
            return next < frames.Length ? start + frames[next] : start + repeat;
        }

        // The last frame at or before seconds: its place in the repeat, and when that repeat started.
        public static int Find(double[] frames, double repeat, double seconds, out double start)
        {
            start = Math.Floor((seconds + Rounding) / repeat) * repeat;
            int index = frames.Length - 1;
            while (index > 0 && start + frames[index] > seconds + Rounding) index--;
            return index;
        }

        public static double[] EvenSteps(int count, int perSecond)
        {
            var steps = new double[count];
            for (int i = 0; i < count; i++) steps[i] = (double)i / perSecond;
            return steps;
        }

        // The part of the period that has passed, 0 up to 1. Before its delay is over a part stands at 0.
        public static double Phase(double sinceDelay, double period)
        {
            if (sinceDelay < 0) return 0;
            double periods = sinceDelay / period;
            return periods - Math.Floor(periods);
        }

        // ---- Keyframes and easing ----

        // As in CSS, each interval between two keyframes is eased on its own.
        public static double Key(double p, Func<double, double> ease, params double[] keys)
        {
            int to = 2;
            while (to < keys.Length - 2 && p >= keys[to]) to += 2;
            double into = (p - keys[to - 2]) / (keys[to] - keys[to - 2]);
            return keys[to - 1] + (keys[to + 1] - keys[to - 1]) * ease(into);
        }

        public static double Linear(double x)
        {
            return x;
        }

        public static double Ease(double x)
        {
            return CubicBezier(0.25, 0.1, 0.25, 1, x);
        }

        public static double InOut(double x)
        {
            return CubicBezier(0.42, 0, 0.58, 1, x);
        }

        // CSS cubic-bezier: finds where the curve reaches x, by halving, and gives its height there.
        private static double CubicBezier(double x1, double y1, double x2, double y2, double x)
        {
            double low = 0, high = 1;
            for (int i = 0; i < 25; i++)
            {
                double middle = (low + high) / 2;
                if (Curve(x1, x2, middle) < x) low = middle;
                else high = middle;
            }
            return Curve(y1, y2, (low + high) / 2);
        }

        // One coordinate of a curve from 0 to 1 with the control values a and b.
        private static double Curve(double a, double b, double s)
        {
            double r = 1 - s;
            return 3 * r * r * s * a + 3 * r * s * s * b + s * s * s;
        }
    }
}
