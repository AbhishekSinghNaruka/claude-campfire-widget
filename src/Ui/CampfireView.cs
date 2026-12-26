// The widget's picture: the scene on show, with the plate on top of it.
// Everything is drawn in the design's units. The root moves it up by 12, because the design's
// viewBox is "0 12 160 120".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Campfire
{
    public sealed class CampfireView : FrameworkElement
    {
        private const double PictureWidth = 160;
        private const double PictureHeight = 120;
        private const double DesignTop = 12;
        private const double FadedOpacity = 0.7;

        private const double PlateCenter = 80;
        private const double PlateTextWidth = 104;
        private const double OneLineBaseline = 119.9;
        private const double FirstRowBaseline = 113.5;
        private const double SecondRowBaseline = 125.7;

        private static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI");

        private static readonly Brush White = Art.Fill("#ffffff");
        private static readonly Brush Amber = Art.Fill("#ffcb52");
        private static readonly Brush Red = Art.Fill("#ff9288");
        private static readonly Brush LabelGrey = Art.Fill("#bcc8cc");
        private static readonly Brush ResetGrey = Art.Fill("#b4c2c7");
        private static readonly Brush PlateFill = Art.Fill("#11181b", 0.82);
        private static readonly Brush ButtonFill = Art.Fill("#d97757");
        private static readonly Brush ButtonInk = Art.Fill("#1f1e1d");
        private static readonly Pen Divider = Art.Line("#ffffff", 1, false, 0.16);

        private static readonly Geometry GlassOutline = Art.Path(
            "M2 1h6M2 9h6M2.900 1v1.500L5 5l2.100-2.500V1M2.900 9V7.500L5 5l2.100 2.500V9");
        private static readonly Geometry GlassSand = Art.Path("M3.700 8.600 5 7l1.300 1.600z");

        private readonly ContainerVisual root = new ContainerVisual();
        private readonly ContainerVisual shadowLayer = new ContainerVisual();
        private readonly ContainerVisual pictureLayer = new ContainerVisual();
        private Scene scene = Scenes.Create(null);
        private ScreenModel shown;

        public CampfireView()
        {
            root.Offset = new Vector(0, -DesignTop);
            root.Children.Add(shadowLayer);
            root.Children.Add(pictureLayer);
            AddVisualChild(root);
            Show(null);
        }

        public Rect SignInArea { get { return new Rect(44, 93, 72, 22); } }
        public ScreenState ShownState { get; private set; }
        public Stage ShownStage { get; private set; }
        public Scene Scene { get { return scene; } }
        public IList<CampfirePart> Parts { get { return scene.Parts; } }
        internal int SceneChanges { get; private set; }  // lets CampfireMotion notice a new scene

        public CampfirePart Part(int index)
        {
            return scene.Part(index);
        }

        // Shows the same numbers in another scene. Nothing of the old one is kept.
        public void SetScene(Scene next)
        {
            if (next == null) throw new ArgumentNullException("next");
            VerifyAccess();
            if (next == scene) return;

            Clear();
            scene = next;
            SceneChanges++;
            foreach (CampfirePart part in scene.Parts) part.Still();
            Show(shown);
        }

        public void Show(ScreenModel model)
        {
            if (model == null) model = new ScreenModel();
            bool hasNumbers = (model.State == ScreenState.Live || model.State == ScreenState.Faded)
                && model.FiveHour != null && model.Weekly != null;

            shown = model;
            ShownState = model.State;
            ShownStage = hasNumbers ? model.Stage : Stage.Exhausted;
            root.Opacity = model.State == ScreenState.Faded ? FadedOpacity : 1;

            Clear();
            Drawing plate = scene.HasOwnPlate ? null : Plate(model, hasNumbers);
            var painter = new ScenePainter(scene, shadowLayer, pictureLayer, plate);
            scene.Draw(painter, model, ShownStage, hasNumbers);
            if (plate != null) painter.AddStill(plate);
        }

        private void Clear()
        {
            shadowLayer.Children.Clear();
            pictureLayer.Children.Clear();
            foreach (CampfirePart part in scene.Parts) part.Empty();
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

        internal static FormattedText Write(string text, double size, FontWeight weight, Brush color)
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
    }
}
