// The whole picture from docs/campfire.html, standing still, with the parts that CampfireMotion moves.
// Everything is drawn in the design's units. The root moves it up by 12, because the design's
// viewBox is "0 12 160 120".

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace Campfire
{
    public enum PartName
    {
        Glow, Ember1, Ember2, Flick, Spark1, Spark2, Spark3, Smoke1, Smoke2, Smoke3,
        Hop, EyesOpen, EyesHappy, Breathe, Blink, Shiver, Dart, Drip1, Drip2, Snooze, Bubble, Zz1, Zz2, Zz3
    }

    // One thing that can move. It lives as long as the view: Show changes what is in it, never where it is.
    public sealed class CampfirePart
    {
        private readonly MatrixTransform transform = new MatrixTransform();
        private readonly double stillX;
        private readonly double stillY;
        private readonly double stillOpacity;

        internal CampfirePart(PartName name, double originX, double originY,
            double stillX, double stillY, double stillOpacity)
        {
            Name = name;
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

        public PartName Name { get; private set; }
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
            transform.Matrix = new Matrix(scaleX, 0, 0, scaleY,
                Origin.X + x - scaleX * Origin.X, Origin.Y + y - scaleY * Origin.Y);
            Picture.Opacity = opacity;
            Shadow.Opacity = opacity;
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

    public sealed class CampfireView : FrameworkElement
    {
        private const double PictureWidth = 160;
        private const double PictureHeight = 120;
        private const double DesignTop = 12;
        private const double FadedOpacity = 0.7;
        private const double GlowOpacity = 0.36;

        private const double ShadowOpacity = 0.45;
        private const double ShadowDown = 1;
        private const double ShadowBlur = 4.5;     // 3 x the design's sigma of 1.5
        private const double ShadowMargin = 6;
        private static readonly Color ShadowColor = Color.FromRgb(10, 20, 25);

        private const double PlateCenter = 80;
        private const double PlateTextWidth = 104;
        private const double OneLineBaseline = 119.9;
        private const double FirstRowBaseline = 113.5;
        private const double SecondRowBaseline = 125.7;

        private static readonly Matrix InView = Matrix.Identity;
        private static readonly Matrix InMascot = new Matrix(2, 0, 0, 2, 97, 58);

        private static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI");

        private static readonly Brush White = Art.Fill("#ffffff");
        private static readonly Brush Amber = Art.Fill("#ffcb52");
        private static readonly Brush Red = Art.Fill("#ff9288");
        private static readonly Brush LabelGrey = Art.Fill("#bcc8cc");
        private static readonly Brush ResetGrey = Art.Fill("#b4c2c7");
        private static readonly Brush PlateFill = Art.Fill("#11181b", 0.82);
        private static readonly Brush ButtonFill = Art.Fill("#d97757");
        private static readonly Brush ButtonInk = Art.Fill("#1f1e1d");
        private static readonly Brush GlowFill = Art.Fill("#ffb14a");
        private static readonly Brush FaintGlowFill = Art.Fill("#ffb14a", 0.05);
        private static readonly Brush EmberFill = Art.Fill("#e0572f");
        private static readonly Brush SmokeFill = Art.Fill("#c9d2d4");
        private static readonly Brush Bark = Art.Fill("#8a5a35");
        private static readonly Brush Wood = Art.Fill("#d9a870");
        private static readonly Brush FlameOuter = Art.Fill("#f2762e");
        private static readonly Pen Divider = Art.Line("#ffffff", 1, false, 0.16);
        private static readonly Pen CrossedStick = Art.Line("#6b4527", 6, true);
        private static readonly Pen ToastStick = Art.Line("#5a3b22", 2);

        private static readonly Point[] LogPlaces =
        {
            new Point(1, 85), new Point(11.6, 85), new Point(22.2, 85), new Point(32.8, 85),
            new Point(6.3, 76), new Point(16.9, 76), new Point(27.5, 76)
        };

        private static readonly Geometry CrossedSticks = Art.Path("M50 92l32-6M50 86l32 6");
        private static readonly Geometry GlassOutline = Art.Path(
            "M2 1h6M2 9h6M2.900 1v1.500L5 5l2.100-2.500V1M2.900 9V7.500L5 5l2.100 2.500V9");
        private static readonly Geometry GlassSand = Art.Path("M3.700 8.600 5 7l1.300 1.600z");

        private static readonly Drawing Flame = Art.Record(dc =>
        {
            dc.DrawGeometry(FlameOuter, null, Art.Path(
                "M0 0C-17 0-18-15-9-25c1 5 4 6 5 3C-6-32-1-40 5-46c-1 9 13 17 12 32C16-4 9 0 0 0z"));
            dc.DrawGeometry(Amber, null, Art.Path(
                "M1 0c-10 0-10-9-4-16 2 4 4 3 4 0 0-5 2-9 4-11 0 6 7 10 6 18C10-3 6 0 1 0z"));
        });

        private static readonly Drawing GoldenMarshmallow = Marshmallow(
            new Point(99, 78), new Point(82, 61), new Rect(77, 55, 9, 7), -42, new Point(81, 58), "#e8b27a", "#c98a4e");
        private static readonly Drawing FreshMarshmallow = Marshmallow(
            new Point(99, 80), new Point(84, 69), new Rect(79, 63, 9, 7), -35, new Point(83, 66), "#fff8ec", "#e3d3bb");

        private static readonly Drawing SleepLetter = Art.Record(dc =>
        {
            FormattedText text = Write("z", 9, FontWeights.Bold, White);
            Geometry letter = text.BuildGeometry(new Point(138, 62 - text.Baseline));
            dc.DrawGeometry(null, Art.Line("#1f2b30", 1.8), letter);
            dc.DrawGeometry(White, null, letter);
        });

        private readonly ContainerVisual root = new ContainerVisual();
        private readonly ContainerVisual shadowLayer = new ContainerVisual();
        private readonly ContainerVisual pictureLayer = new ContainerVisual();
        private readonly ReadOnlyCollection<CampfirePart> parts;

        public CampfireView()
        {
            parts = new ReadOnlyCollection<CampfirePart>(new[]
            {
                new CampfirePart(PartName.Glow, 0, 0, 0, 0, GlowOpacity),
                new CampfirePart(PartName.Ember1, 0, 0, 0, 0, 1),
                new CampfirePart(PartName.Ember2, 0, 0, 0, 0, 1),
                new CampfirePart(PartName.Flick, 1.22, 0, 0, 0, 1),
                new CampfirePart(PartName.Spark1, 0, 0, 3, -16, 0.4),
                new CampfirePart(PartName.Spark2, 0, 0, 1, -5, 1),
                new CampfirePart(PartName.Spark3, 0, 0, 2, -10, 0.75),
                new CampfirePart(PartName.Smoke1, 0, 0, 1.5, -8, 0.65),
                new CampfirePart(PartName.Smoke2, 0, 0, 3, -17, 0.45),
                new CampfirePart(PartName.Smoke3, 0, 0, 4.5, -26, 0.25),
                new CampfirePart(PartName.Hop, 14, 18, 0, 0, 1),
                new CampfirePart(PartName.EyesOpen, 0, 0, 0, 0, 1),
                new CampfirePart(PartName.EyesHappy, 0, 0, 0, 0, 0),
                new CampfirePart(PartName.Breathe, 14, 18, 0, 0, 1),
                new CampfirePart(PartName.Blink, 13.5, 5.5, 0, 0, 1),
                new CampfirePart(PartName.Shiver, 0, 0, 0, 0, 1),
                new CampfirePart(PartName.Dart, 0, 0, 0, 0, 1),
                new CampfirePart(PartName.Drip1, 0, 0, 0, 0, 1),
                new CampfirePart(PartName.Drip2, 0, 0, 0, 2, 1),
                new CampfirePart(PartName.Snooze, 14, 18, 0, 0, 1),
                new CampfirePart(PartName.Bubble, 11.9, 12.5, 0, 0, 0.75),
                new CampfirePart(PartName.Zz1, 0, 0, 1, -2, 1),
                new CampfirePart(PartName.Zz2, 0, 0, 4, -10, 0.8),
                new CampfirePart(PartName.Zz3, 0, 0, 8, -19, 0.5)
            });

            root.Offset = new Vector(0, -DesignTop);
            root.Children.Add(shadowLayer);
            root.Children.Add(pictureLayer);
            AddVisualChild(root);
            Show(null);
        }

        public Rect SignInArea { get { return new Rect(44, 93, 72, 22); } }
        public ScreenState ShownState { get; private set; }
        public Stage ShownStage { get; private set; }
        public IList<CampfirePart> Parts { get { return parts; } }

        public CampfirePart Part(PartName name)
        {
            return parts[(int)name];
        }

        public void Show(ScreenModel model)
        {
            if (model == null) model = new ScreenModel();
            bool hasNumbers = (model.State == ScreenState.Live || model.State == ScreenState.Faded)
                && model.FiveHour != null && model.Weekly != null;

            ShownState = model.State;
            ShownStage = hasNumbers ? model.Stage : Stage.Exhausted;
            root.Opacity = model.State == ScreenState.Faded ? FadedOpacity : 1;

            shadowLayer.Children.Clear();
            pictureLayer.Children.Clear();
            foreach (CampfirePart part in parts) part.Empty();

            // From bottom to top.
            bool lit = ShownStage != Stage.Exhausted;
            double fire = lit ? Math.Max(0, Math.Min(100, model.FiveHour.Left)) : 0;
            Drawing forest = Forest.Picture(model.IsNight, fire);
            Drawing glow = Glow(fire, lit ? GlowFill : FaintGlowFill);
            Drawing logs = Logs(hasNumbers ? model.Logs : 0);
            Drawing toast = ShownStage == Stage.Low ? GoldenMarshmallow
                : ShownStage == Stage.Medium ? FreshMarshmallow : null;
            Drawing plate = Plate(model, hasNumbers);

            AddStillShadow(Forest.Picture(model.IsNight, 0), glow, lit ? GlowOpacity : 1, logs, toast, plate);
            AddStill(forest);
            if (lit) AddPart(PartName.Glow, InView, glow, false);
            else AddStill(glow);
            AddStill(logs);
            if (lit) AddFire(fire);
            else AddEmbersAndSmoke();
            AddMascot();
            if (toast != null) AddStill(toast);
            if (!lit) AddSleepLetters();
            AddStill(plate);
        }

        // Always the same size, whatever space there is, and never cut off.
        protected override Size MeasureOverride(Size availableSize)
        {
            return new Size(PictureWidth, PictureHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            return new Size(PictureWidth, PictureHeight);
        }

        protected override Geometry GetLayoutClip(Size layoutSlotSize)
        {
            return null;
        }

        protected override int VisualChildrenCount { get { return 1; } }

        protected override Visual GetVisualChild(int index)
        {
            if (index != 0) throw new ArgumentOutOfRangeException("index");
            return root;
        }

        // ---- The scene ----

        private void AddFire(double fire)
        {
            double size = 0.42 + fire / 100 * 0.9;
            var inFlame = new Matrix(size, 0, 0, size, 66, 90);
            AddPart(PartName.Flick, inFlame, Flame, true);
            if (ShownStage == Stage.High) return;
            for (int i = 0; i < 3; i++)
            {
                var spark = new Rect(-6 + i * 6, -36, 2, 2);
                AddPart(PartName.Spark1 + i, inFlame, Art.Record(dc => dc.DrawRectangle(Amber, null, spark)), true);
            }
        }

        // The embers lie on the sticks, so they need no shadow of their own.
        private void AddEmbersAndSmoke()
        {
            AddPart(PartName.Ember1, InView, Circle(EmberFill, 62, 88, 2.2), false);
            AddPart(PartName.Ember2, InView, Circle(EmberFill, 70, 90, 1.6), false);
            for (int i = 0; i < 3; i++)
                AddPart(PartName.Smoke1 + i, InView, Circle(SmokeFill, 63 + i * 3, 82, 3 + i), true);
        }

        private void AddMascot()
        {
            switch (ShownStage)
            {
                case Stage.Low:
                    AddPart(PartName.Hop, InMascot, Mascot.LowBody, true);
                    AddNested(PartName.Hop, PartName.EyesOpen, Mascot.EyesOpen);
                    AddNested(PartName.Hop, PartName.EyesHappy, Mascot.EyesHappy);
                    break;
                case Stage.Medium:
                    AddPart(PartName.Breathe, InMascot, Mascot.MediumBody, true);
                    AddNested(PartName.Breathe, PartName.Blink, Mascot.LidsAndEyes);
                    break;
                case Stage.High:
                    AddPart(PartName.Shiver, InMascot, Mascot.HighBody, true);
                    AddNested(PartName.Shiver, PartName.Dart, Mascot.Pupils);
                    AddPart(PartName.Drip1, InMascot, Mascot.Drop1, true);
                    AddPart(PartName.Drip2, InMascot, Mascot.Drop2, true);
                    break;
                default:
                    AddPart(PartName.Snooze, InMascot, Mascot.ExhaustedBody, true);
                    AddPart(PartName.Bubble, InMascot, Mascot.Bubble, true);
                    break;
            }
        }

        private void AddSleepLetters()
        {
            for (int i = 0; i < 3; i++) AddPart(PartName.Zz1 + i, InView, SleepLetter, true);
        }

        private static Drawing Glow(double fire, Brush fill)
        {
            return Art.Record(dc =>
                dc.DrawEllipse(fill, null, new Point(72, 93), 26 + fire * 0.42, 5 + fire * 0.04));
        }

        // The logs of the week, and the crossed sticks that are always there.
        private static Drawing Logs(int count)
        {
            int shown = Math.Max(0, Math.Min(LogPlaces.Length, count));
            return Art.Record(dc =>
            {
                for (int i = 0; i < shown; i++)
                {
                    var center = new Point(LogPlaces[i].X + 5, LogPlaces[i].Y + 4);
                    dc.DrawEllipse(Bark, null, center, 5.3, 5.3);
                    dc.DrawEllipse(Wood, null, center, 3.3, 3.3);
                    dc.DrawEllipse(Bark, null, center, 1.2, 1.2);
                }
                dc.DrawGeometry(null, CrossedStick, CrossedSticks);
            });
        }

        private static Drawing Marshmallow(Point hand, Point tip, Rect shape, double angle, Point turn,
            string fill, string edge)
        {
            return Art.Record(dc =>
            {
                dc.DrawLine(ToastStick, hand, tip);
                dc.PushTransform(new RotateTransform(angle, turn.X, turn.Y));
                dc.DrawRoundedRectangle(Art.Fill(fill), Art.Line(edge, 1), shape, 2, 2);
                dc.Pop();
            });
        }

        private static Drawing Circle(Brush fill, double x, double y, double radius)
        {
            return Art.Record(dc => dc.DrawEllipse(fill, null, new Point(x, y), radius, radius));
        }

        // ---- The plate ----

        private static Drawing Plate(ScreenModel model, bool hasNumbers)
        {
            return Art.Record(dc =>
            {
                dc.DrawRoundedRectangle(PlateFill, null, new Rect(22, 101, 116, 30), 10, 10);
                if (model.State == ScreenState.SignIn) DrawButton(dc);
                else if (model.PlateText != null) DrawPlateText(dc, model.PlateText);
                else if (hasNumbers)
                {
                    dc.DrawLine(Divider, new Point(80, 106.5), new Point(80, 125.5));
                    DrawLimit(dc, 51, "5h", model.FiveHour);
                    DrawLimit(dc, 109, "wk", model.Weekly);
                }
            });
        }

        private static void DrawButton(DrawingContext dc)
        {
            dc.DrawRoundedRectangle(ButtonFill, null, new Rect(44, 105, 72, 22), 7, 7);
            DrawCentered(dc, Write("Sign in", 11, FontWeights.Bold, ButtonInk), PlateCenter, OneLineBaseline);
        }

        private static void DrawLimit(DrawingContext dc, double x, string label, LimitView limit)
        {
            string number = limit.Left.ToString(CultureInfo.InvariantCulture) + "%";
            FormattedText text = Write(label + " " + number, 11, FontWeights.Normal, LabelGrey);
            text.SetFontWeight(FontWeights.Bold, label.Length + 1, number.Length);
            text.SetForegroundBrush(ToneBrush(limit.Tone), label.Length + 1, number.Length);
            DrawCentered(dc, text, x, FirstRowBaseline);

            Brush quiet = limit.ResetBright ? White : ResetGrey;
            dc.PushTransform(new MatrixTransform(0.9, 0, 0, 0.9, x - 12.5, 117.5));
            dc.DrawGeometry(null, Art.Line(quiet, 1.3, true), GlassOutline);
            dc.DrawGeometry(quiet, null, GlassSand);
            dc.Pop();

            if (string.IsNullOrEmpty(limit.ResetText)) return;
            FormattedText reset = Write(limit.ResetText, 10,
                limit.ResetBright ? FontWeights.Bold : FontWeights.Medium, quiet);
            dc.DrawText(reset, new Point(x, SecondRowBaseline - reset.Baseline));
        }

        // One line if it fits, otherwise two, broken after the second word.
        private static void DrawPlateText(DrawingContext dc, string text)
        {
            string[] words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return;

            FormattedText line = Write(text, 11, FontWeights.SemiBold, White);
            if (WidthOf(line) <= PlateTextWidth || words.Length < 3)
            {
                DrawCentered(dc, Write(text, FittingSize(11, text), FontWeights.SemiBold, White),
                    PlateCenter, OneLineBaseline);
                return;
            }

            string first = words[0] + " " + words[1];
            string second = string.Join(" ", words, 2, words.Length - 2);
            double size = Math.Min(FittingSize(10, first), FittingSize(10, second));
            DrawCentered(dc, Write(first, size, FontWeights.SemiBold, White), PlateCenter, FirstRowBaseline);
            DrawCentered(dc, Write(second, size, FontWeights.SemiBold, White), PlateCenter, SecondRowBaseline);
        }

        // The size itself, or the largest smaller one at which the line fits the plate.
        private static double FittingSize(double size, string text)
        {
            double width = WidthOf(Write(text, size, FontWeights.SemiBold, White));
            return width <= PlateTextWidth ? size : size * PlateTextWidth / width;
        }

        private static FormattedText Write(string text, double size, FontWeight weight, Brush color)
        {
            return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(Font, FontStyles.Normal, weight, FontStretches.Normal), size, color,
                null, TextFormattingMode.Ideal, 1);
        }

        private static double WidthOf(FormattedText text)
        {
            return text.WidthIncludingTrailingWhitespace;
        }

        private static void DrawCentered(DrawingContext dc, FormattedText text, double x, double baseline)
        {
            dc.DrawText(text, new Point(x - WidthOf(text) / 2, baseline - text.Baseline));
        }

        private static Brush ToneBrush(Tone tone)
        {
            switch (tone)
            {
                case Tone.Amber: return Amber;
                case Tone.Red: return Red;
                default: return White;
            }
        }

        // ---- Layers and shadows ----

        private void AddStill(Drawing drawing)
        {
            pictureLayer.Children.Add(VisualOf(drawing, false));
        }

        // Puts a part on top of the picture so far. Mascot units mean crisp pixels, except for the bubble.
        private void AddPart(PartName name, Matrix place, Drawing drawing, bool hasShadow)
        {
            CampfirePart part = Part(name);
            Transform frame = Frozen(place);
            part.IsShown = true;
            part.Picture.Children.Add(VisualOf(drawing, place == InMascot && name != PartName.Bubble));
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

        // Eyes lie on the solid body: they move with it and need no shadow.
        private void AddNested(PartName parent, PartName name, Drawing drawing)
        {
            CampfirePart part = Part(name);
            part.IsShown = true;
            part.Picture.Children.Add(VisualOf(drawing, true));
            Part(parent).Picture.Children.Add(part.Picture);
        }

        // One shadow for everything that never moves. The glow's shadow stays as in the still picture.
        private void AddStillShadow(Drawing forest, Drawing glow, double glowOpacity, Drawing logs,
            Drawing toast, Drawing plate)
        {
            Drawing all = Art.Record(dc =>
            {
                dc.DrawDrawing(forest);
                dc.PushOpacity(glowOpacity);
                dc.DrawDrawing(glow);
                dc.Pop();
                dc.DrawDrawing(logs);
                if (toast != null) dc.DrawDrawing(toast);
                dc.DrawDrawing(plate);
            });
            shadowLayer.Children.Add(ShadowOf(all, InView));
        }

        // A small ready-made picture of the shadow, because a live effect would cost time on every movement.
        private static DrawingVisual ShadowOf(Drawing drawing, Matrix place)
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
}
