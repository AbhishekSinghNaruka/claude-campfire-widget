// The mascot from docs/campfire.html, on its 28 x 18 pixel grid, facing the fire on its left.
// Every drawing is frozen and in mascot units. CampfireView puts it in place and adds the motion.

using System.Windows;
using System.Windows.Media;

namespace Campfire
{
    // Crisp pixels. RenderOptions.SetEdgeMode does nothing on a DrawingVisual, so this sets it from inside.
    internal sealed class PixelVisual : DrawingVisual
    {
        public PixelVisual()
        {
            VisualEdgeMode = EdgeMode.Aliased;
        }
    }

    internal static class Mascot
    {
        private static readonly Brush Orange = Art.Fill("#d97757");
        private static readonly Brush Dark = Art.Fill("#1f1e1d");
        private static readonly Brush White = Art.Fill("#ffffff");
        private static readonly Brush Warm = Art.Fill("#f09a72");
        private static readonly Brush Cheek = Art.Fill("#ffb3a3");
        private static readonly Brush Tongue = Art.Fill("#e4574c");
        private static readonly Brush Lid = Art.Fill("#bb6446");
        private static readonly Brush Faded = Art.Fill("#c0705a");
        private static readonly Brush FadedCheek = Art.Fill("#ad6250");
        private static readonly Brush Water = Art.Fill("#a5e6ff");
        private static readonly Brush BubbleFill = Art.Fill("#cfeefb");

        // The bodies come without the eyes that move, which are drawn on top.
        public static readonly Drawing LowBody = Art.Record(dc =>
        {
            Upright(dc);
            Box(dc, 4, 0, 2, 14, Warm);
            Box(dc, 0, 5, 4, 4, Orange);
            Box(dc, 24, 5, 4, 4, Orange);
            Box(dc, 6, 8, 2, 1, Cheek);
            Box(dc, 19, 8, 2, 1, Cheek);
            Box(dc, 11, 8, 5, 1, Dark);
            Box(dc, 11, 9, 5, 1, Dark);
            Box(dc, 12, 10, 3, 1, Tongue);
        });

        public static readonly Drawing EyesOpen = Art.Record(dc =>
        {
            Box(dc, 8, 3, 3, 4, Dark);
            Box(dc, 16, 3, 3, 4, Dark);
            Box(dc, 8, 3, 1, 1, White);
            Box(dc, 16, 3, 1, 1, White);
        });

        public static readonly Drawing EyesHappy = Art.Record(dc =>
        {
            foreach (int x in new[] { 7, 15 })
            {
                Box(dc, x, 6, 1, 1, Dark);
                Box(dc, x + 1, 5, 1, 1, Dark);
                Box(dc, x + 2, 4, 1, 1, Dark);
                Box(dc, x + 3, 5, 1, 1, Dark);
                Box(dc, x + 4, 6, 1, 1, Dark);
            }
        });

        public static readonly Drawing MediumBody = Art.Record(dc =>
        {
            Upright(dc);
            Box(dc, 4, 0, 2, 14, Warm);
            Box(dc, 0, 6, 4, 4, Orange);
            Box(dc, 24, 7, 4, 4, Orange);
            Box(dc, 11, 9, 1, 1, Dark);
            Box(dc, 12, 10, 3, 1, Dark);
            Box(dc, 15, 9, 1, 1, Dark);
        });

        public static readonly Drawing LidsAndEyes = Art.Record(dc =>
        {
            Box(dc, 8, 4, 3, 1, Lid);
            Box(dc, 16, 4, 3, 1, Lid);
            Box(dc, 8, 5, 3, 2, Dark);
            Box(dc, 16, 5, 3, 2, Dark);
            Box(dc, 8, 5, 1, 1, White);
            Box(dc, 16, 5, 1, 1, White);
        });

        public static readonly Drawing HighBody = Art.Record(dc =>
        {
            Upright(dc);
            Box(dc, 4, 5, 2, 9, Warm);
            Box(dc, -2, 4, 6, 3, Orange);
            Box(dc, -2, 9, 6, 3, Orange);
            Box(dc, 24, 8, 3, 4, Orange);
            Box(dc, 6, 2, 2, 1, Dark);
            Box(dc, 8, 1, 3, 1, Dark);
            Box(dc, 16, 1, 3, 1, Dark);
            Box(dc, 19, 2, 2, 1, Dark);
            Box(dc, 7, 3, 4, 5, White);
            Box(dc, 15, 3, 4, 5, White);
            Box(dc, 9, 11, 2, 1, Dark);
            Box(dc, 11, 10, 2, 1, Dark);
            Box(dc, 13, 11, 2, 1, Dark);
            Box(dc, 15, 10, 2, 1, Dark);
        });

        public static readonly Drawing Pupils = Art.Record(dc =>
        {
            Box(dc, 7, 5, 2, 2, Dark);
            Box(dc, 15, 5, 2, 2, Dark);
        });

        public static readonly Drawing Drop1 = Art.Record(dc =>
        {
            Box(dc, 26, -1, 1, 1, Water);
            Box(dc, 25, 0, 3, 3, Water);
        });

        public static readonly Drawing Drop2 = Art.Record(dc =>
        {
            Box(dc, 22, -5, 1, 1, Water);
            Box(dc, 21.5, -4, 2, 2, Water);
        });

        public static readonly Drawing ExhaustedBody = Art.Record(dc =>
        {
            Box(dc, 5, 16, 4, 2, Faded);
            Box(dc, 19, 16, 4, 2, Faded);
            Box(dc, 3, 6, 22, 10, Faded);
            Box(dc, 0, 13, 3, 4, Faded);
            Box(dc, 25, 13, 3, 4, Faded);
            Box(dc, 6, 11, 1, 1, Dark);
            Box(dc, 7, 10, 2, 1, Dark);
            Box(dc, 9, 9, 2, 1, Dark);
            Box(dc, 15, 9, 2, 1, Dark);
            Box(dc, 17, 10, 2, 1, Dark);
            Box(dc, 19, 11, 1, 1, Dark);
            Box(dc, 8, 12, 2, 1, FadedCheek);
            Box(dc, 16, 12, 2, 1, FadedCheek);
            Box(dc, 12, 12, 2, 2, Dark);
        });

        // The only smooth shape: it needs an ordinary DrawingVisual.
        public static readonly Drawing Bubble = Art.Record(dc =>
            dc.DrawEllipse(BubbleFill, Art.Line("#ffffff", 0.5), new Point(9.8, 14.6), 2.5, 2.5));

        // Legs and body, the same for the three stages in which it stands.
        private static void Upright(DrawingContext dc)
        {
            foreach (int x in new[] { 6, 10, 16, 20 }) Box(dc, x, 14, 2, 4, Orange);
            Box(dc, 4, 0, 20, 14, Orange);
        }

        private static void Box(DrawingContext dc, double x, double y, double width, double height, Brush fill)
        {
            dc.DrawRectangle(fill, null, new Rect(x, y, width, height));
        }
    }

    // Small helpers that make frozen drawing tools.
    internal static class Art
    {
        public static Brush Fill(string color, double opacity = 1)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            brush.Opacity = opacity;
            brush.Freeze();
            return brush;
        }

        // Flat ends and mitred corners, as in SVG, unless round is asked for.
        public static Pen Line(string color, double width, bool round = false, double opacity = 1)
        {
            return Line(Fill(color, opacity), width, round);
        }

        public static Pen Line(Brush brush, double width, bool round)
        {
            var pen = new Pen(brush, width);
            pen.MiterLimit = 4;               // SVG's default; WPF's is 10
            if (round)
            {
                pen.StartLineCap = PenLineCap.Round;
                pen.EndLineCap = PenLineCap.Round;
                pen.LineJoin = PenLineJoin.Round;
            }
            pen.Freeze();
            return pen;
        }

        public static Geometry Path(string data)
        {
            Geometry geometry = Geometry.Parse(data);
            geometry.Freeze();
            return geometry;
        }

        public static Drawing Record(System.Action<DrawingContext> draw)
        {
            var group = new DrawingGroup();
            using (DrawingContext dc = group.Open()) draw(dc);
            group.Freeze();
            return group;
        }
    }
}
