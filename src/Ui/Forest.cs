// The ground and sky behind the campfire: the forest clearing from docs/campfire.html, by day and by night.
// It never moves, so both pictures are made once, in the design's units. Only the warm light on the
// ground depends on the fire.

using System;
using System.Windows;
using System.Windows.Media;

namespace Campfire
{
    internal static class Forest
    {
        // The path strings are the design's own. F1 fills overlapping blades of grass as SVG does.
        private static readonly Geometry BackGrass = Art.Path("F1 M8.83 91q0.2 -3.77 0.64 -5.38q1.6 2.69 1.8 5.38zM18.94 91q0.2 -4.48 -0.94 -6.41q1.6 3.2 1.8 6.41zM27.57 91q0.2 -2.41 -1.12 -3.45q1.6 1.72 1.8 3.45zM45.71 91q0.2 -2.36 0.81 -3.37q1.6 1.68 1.8 3.37zM49.07 91q0.2 -4.62 0.19 -6.6q1.6 3.3 1.8 6.6zM67.88 91q0.2 -3.1 -0.2 -4.43q1.6 2.21 1.8 4.43zM79.06 91q0.2 -3.83 -1.03 -5.47q1.6 2.73 1.8 5.47zM85.91 91q0.2 -2.55 0.92 -3.64q1.6 1.82 1.8 3.64zM104.93 91q0.2 -4.2 0.45 -6q1.6 3 1.8 6zM113.89 91q0.2 -3.96 -0.13 -5.66q1.6 2.83 1.8 5.66zM116.74 91q0.2 -3.31 0.41 -4.73q1.6 2.37 1.8 4.73zM121.36 91q0.2 -2.92 0.44 -4.17q1.6 2.08 1.8 4.17zM127.65 91q0.2 -3.96 0.5 -5.66q1.6 2.83 1.8 5.66zM130.23 91q0.2 -2.62 0.79 -3.74q1.6 1.87 1.8 3.74zM144.67 91q0.2 -2.32 -0.56 -3.32q1.6 1.66 1.8 3.32zM154.58 91q0.2 -2.58 0.45 -3.69q1.6 1.84 1.8 3.69z");
        private static readonly Geometry BackBlades = Art.Path("F1 M2 91q0.2 -3.67 0.93 -5.25q1.6 2.62 1.8 5.25zM14.1 91q0.2 -4.03 -0.38 -5.76q1.6 2.88 1.8 5.76zM21.7 91q0.2 -2.92 -0.01 -4.17q1.6 2.08 1.8 4.17zM31.14 91q0.2 -3.69 -0.06 -5.27q1.6 2.64 1.8 5.27zM35.71 91q0.2 -3.62 -0.96 -5.18q1.6 2.59 1.8 5.18zM38.75 91q0.2 -2.51 -0.1 -3.59q1.6 1.8 1.8 3.59zM52.05 91q0.2 -3.36 -0.79 -4.81q1.6 2.4 1.8 4.81zM59.64 91q0.2 -2.26 -0.79 -3.23q1.6 1.61 1.8 3.23zM64.13 91q0.2 -2.82 0.33 -4.02q1.6 2.01 1.8 4.02zM72.12 91q0.2 -4.06 0.9 -5.8q1.6 2.9 1.8 5.8zM77.02 91q0.2 -4.53 0.25 -6.47q1.6 3.24 1.8 6.47zM91.13 91q0.2 -3.65 -0.06 -5.21q1.6 2.61 1.8 5.21zM93.98 91q0.2 -3.52 -0.21 -5.03q1.6 2.51 1.8 5.03zM98.34 91q0.2 -2.81 0.65 -4.01q1.6 2.01 1.8 4.01zM107.53 91q0.2 -2.81 0.02 -4.02q1.6 2.01 1.8 4.02zM135.09 91q0.2 -3.6 -0.16 -5.14q1.6 2.57 1.8 5.14zM140.24 91q0.2 -2.68 -0.58 -3.82q1.6 1.91 1.8 3.82zM147.35 91q0.2 -3.65 -0.83 -5.22q1.6 2.61 1.8 5.22z");
        private static readonly Geometry FrontGrass = Art.Path("F1 M7.21 113q0.2 -2.16 -0.81 -3.08q1.6 1.54 1.8 3.08zM18.41 113q0.2 -1.74 -0.17 -2.49q1.6 1.24 1.8 2.49zM142.37 113q0.2 -3.27 0.81 -4.68q1.6 2.34 1.8 4.68zM145.19 113q0.2 -3.08 -0.6 -4.4q1.6 2.2 1.8 4.4zM149.03 113q0.2 -1.7 -1.14 -2.43q1.6 1.22 1.8 2.43zM151.43 113q0.2 -2.75 0.01 -3.93q1.6 1.96 1.8 3.93z");
        private static readonly Geometry FrontBlades = Art.Path("F1 M4.53 113q0.2 -2.29 -0.15 -3.26q1.6 1.63 1.8 3.26zM5.8 113q0.2 -2.2 -0.04 -3.14q1.6 1.57 1.8 3.14zM9.59 113q0.2 -1.62 -0.46 -2.32q1.6 1.16 1.8 2.32zM12.08 113q0.2 -2.25 -0.64 -3.22q1.6 1.61 1.8 3.22zM14.27 113q0.2 -1.6 -0.89 -2.29q1.6 1.15 1.8 2.29zM16.01 113q0.2 -3.36 1.1 -4.8q1.6 2.4 1.8 4.8zM140.55 113q0.2 -2.66 -0.4 -3.8q1.6 1.9 1.8 3.8zM143.84 113q0.2 -2.03 -0.45 -2.89q1.6 1.45 1.8 2.89zM147.13 113q0.2 -1.62 -0.4 -2.31q1.6 1.16 1.8 2.31zM154.02 113q0.2 -3.15 0.84 -4.49q1.6 2.25 1.8 4.49z");
        private static readonly Geometry Stars = Art.Path("F1 M34 22L34.5 23.5L36 24L34.5 24.5L34 26L33.5 24.5L32 24L33.5 23.5zM47 34.6L47.35 35.65L48.4 36L47.35 36.35L47 37.4L46.65 36.35L45.6 36L46.65 35.65zM61 17.2L61.45 18.55L62.8 19L61.45 19.45L61 20.8L60.55 19.45L59.2 19L60.55 18.55zM78 28.4L78.4 29.6L79.6 30L78.4 30.4L78 31.6L77.6 30.4L76.4 30L77.6 29.6zM92 19.8L92.55 21.45L94.2 22L92.55 22.55L92 24.2L91.45 22.55L89.8 22L91.45 21.45zM104 36.6L104.35 37.65L105.4 38L104.35 38.35L104 39.4L103.65 38.35L102.6 38L103.65 37.65zM116 26.4L116.4 27.6L117.6 28L116.4 28.4L116 29.6L115.6 28.4L114.4 28L115.6 27.6z");
        private static readonly Geometry Moon = Art.Path(
            "F1 M129.8 21a6 6 0 1 0 6.9 8.1a5.1 5.1 0 0 1 -6.9 -8.1z");
        private static readonly Geometry Trunks = Art.Path(
            "F1 M26.500 85h3v6h-3zM110.500 85h3v6h-3zM130.500 85h3v6h-3zM10.500 85h3v6h-3zM147.500 85h3v6h-3z");
        private static readonly Geometry FarPines = Art.Path("F1 M28 40l7.15 19h-2.6l5.2 15h-2.6l5.85 13.5H15l5.85 -13.5h-2.6l5.2 -15h-2.6zM112 44l6.6 17.48h-2.4l4.8 13.8h-2.4l5.4 12.42H100l5.4 -12.42h-2.4l4.8 -13.8h-2.4zM132 50l6.05 15.2h-2.2l4.4 12h-2.2l4.95 10.8H121l4.95 -10.8h-2.2l4.4 -12h-2.2z");
        private static readonly Geometry NearPines = Art.Path("F1 M12 26l7.15 24.32h-2.6l5.2 19.2h-2.6l5.85 17.28H-1l5.85 -17.28h-2.6l5.2 -19.2h-2.6zM149 30l6.6 22.8h-2.4l4.8 18h-2.4l5.4 16.2H137l5.4 -16.2h-2.4l4.8 -18h-2.4z");
        private static readonly Geometry Ground = Art.Path(
            "F1 M1 98c0-8 34-11 79-11s79 3 79 11c0 12-10 26-24 26H25C11 124 1 110 1 98z");
        private static readonly Geometry Earth = Art.Path(
            "F1 M9 97c0-5 32-7 71-7s71 2 71 7-20 9-71 9S9 102 9 97z");
        private static readonly Geometry MushroomStem = Art.Path("F1 M148 104v-5h3v5z");
        private static readonly Geometry MushroomCap = Art.Path("F1 M144.500 100c0-7 10-7 10 0z");
        private static readonly Geometry MushroomDots = Together(Matrix.Identity,
            Oval(148, 97.5, 0.9, 0.9), Oval(151.5, 98, 0.8, 0.8));
        private static readonly Geometry Stones = Together(Matrix.Identity,
            Oval(46, 96, 3.5, 2.2), Oval(53, 98.5, 3, 2), Oval(80, 98.5, 3, 2), Oval(87, 96.5, 3.5, 2.2));
        private static readonly Geometry Cloud = Together(new Matrix(0.9, 0, 0, 0.9, 62, 20),
            Oval(5, 5, 4, 4), Oval(11, 3, 5, 5), Oval(17, 5, 4, 4),
            new RectangleGeometry(new Rect(3, 4.5, 16, 4.5), 2.25, 2.25));

        private static readonly Brush White = Art.Fill("#ffffff");

        // The warm light lies between the two halves: on the earth, under the stones.
        private static readonly Drawing NightBack = Art.Record(dc =>
        {
            DrawNightSky(dc);
            DrawBack(dc, "#3f6e46", "#294f38", "#5d432f", "#433023", "#1f3f3c", "#2d5350");
        });
        private static readonly Drawing NightFront = Art.Record(dc => DrawFront(dc, "#3f6e46", "#294f38", "#7d8790"));

        private static readonly Drawing Night = Art.Record(dc =>
        {
            dc.DrawDrawing(NightBack);
            dc.DrawDrawing(NightFront);
        });
        private static readonly Drawing Day = Art.Record(dc =>
        {
            dc.DrawGeometry(Art.Fill("#ffffff", 0.95), null, Cloud);
            DrawBack(dc, "#74b553", "#4f8f3f", "#a06f48", "#7d5436", "#4f8f66", "#76b088");
            DrawFront(dc, "#74b553", "#4f8f3f", "#c3c9c6");
        });

        // Fire is what the flame uses: 0 to 100, and 0 when it is out.
        public static Drawing Picture(bool night, double fire)
        {
            if (!night) return Day;
            if (fire <= 0) return Night;

            double share = fire / 100;
            return Art.Record(dc =>
            {
                dc.DrawDrawing(NightBack);
                dc.DrawEllipse(WarmLight(Math.Min(1, 0.4 + 0.72 * share)), null,
                    new Point(70, 95), 28 + 36 * share, 10);
                dc.DrawDrawing(NightFront);
            });
        }

        private static void DrawNightSky(DrawingContext dc)
        {
            dc.DrawGeometry(Art.Fill("#fff6d8"), null, Stars);
            dc.DrawEllipse(Art.Fill("#fff3c9", 0.12), null, new Point(131, 27), 10.2, 10.2);
            dc.DrawGeometry(Art.Fill("#fff0bf"), null, Moon);
        }

        private static void DrawBack(DrawingContext dc, string grass, string blade, string soil, string trunk,
            string near, string far)
        {
            dc.DrawGeometry(Art.Fill(trunk), null, Trunks);
            dc.DrawGeometry(Art.Fill(far), null, FarPines);
            dc.DrawGeometry(Art.Fill(near), null, NearPines);
            dc.DrawGeometry(Art.Fill(grass), null, BackGrass);
            dc.DrawGeometry(Art.Fill(blade), null, BackBlades);
            dc.DrawGeometry(Art.Fill(grass), null, Ground);
            dc.DrawGeometry(Art.Fill(soil), null, Earth);
        }

        private static void DrawFront(DrawingContext dc, string grass, string blade, string stone)
        {
            dc.DrawGeometry(Art.Fill(stone), null, Stones);
            dc.DrawGeometry(Art.Fill("#f4e6cf"), null, MushroomStem);
            dc.DrawGeometry(Art.Fill("#d9493c"), null, MushroomCap);
            dc.DrawGeometry(White, null, MushroomDots);

            dc.DrawGeometry(Art.Fill(grass), null, FrontGrass);
            dc.DrawGeometry(Art.Fill(blade), null, FrontBlades);
        }

        private static Brush WarmLight(double opacity)
        {
            Color warm = Color.FromRgb(255, 177, 74);             // #ffb14a
            var brush = new RadialGradientBrush(
                Color.FromArgb(140, warm.R, warm.G, warm.B),      // opacity .55
                Color.FromArgb(0, warm.R, warm.G, warm.B));
            brush.Opacity = opacity;
            brush.Freeze();
            return brush;
        }

        private static Geometry Oval(double x, double y, double radiusX, double radiusY)
        {
            return new EllipseGeometry(new Point(x, y), radiusX, radiusY);
        }

        // One shape is quicker to draw than several, and one see-through fill doesn't show where they overlap.
        private static Geometry Together(Matrix place, params Geometry[] shapes)
        {
            var group = new GeometryGroup { FillRule = FillRule.Nonzero, Transform = new MatrixTransform(place) };
            foreach (Geometry shape in shapes) group.Children.Add(shape);
            group.Freeze();
            return group;
        }
    }
}
