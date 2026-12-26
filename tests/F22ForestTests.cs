using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Pictures = Campfire.Tests.F06CampfireViewTests;
using Rules = Campfire.Tests.F05ScreenRulesTests;

namespace Campfire.Tests
{
    /// <summary>
    /// F22: the forest clearing of docs/campfire.html, by day and by night. Opens no window.
    /// Positions are view units: the design's x, and its y minus 12. The expected colours were read from
    /// Edge's picture of the design. All data is made up.
    /// </summary>
    public static class F22ForestTests
    {
        private const uint Glow = 0xffb14a;
        private const uint NightSoil = 0x5d432f;

        // Point, what it is, colour by day, colour by night. Nothing of the campfire ever covers these.
        private static readonly string[] Ground =
        {
            "12    40   first-near-pine   4f8f66 1f3f3c",
            "4     70   first-near-pine   4f8f66 1f3f3c",
            "152   45   second-near-pine  4f8f66 1f3f3c",
            "154   62   second-near-pine  4f8f66 1f3f3c",
            "28    40   first-far-pine    76b088 2d5350",
            "22    55   first-far-pine    76b088 2d5350",
            "112   40   second-far-pine   76b088 2d5350",
            "132   44   third-far-pine    76b088 2d5350",
            "4     95   grass-left        74b553 3f6e46",
            "150   95   grass-right       74b553 3f6e46",
            "21.3  104  grass-by-plate    74b553 3f6e46",
            "17.1  99.6 dark-grass-left   4f8f3f 294f38",
            "155.3 99.8 dark-grass-right  4f8f3f 294f38",
            "14    88   earth-left        a06f48 5d432f",
            "145   85   earth-right       a06f48 5d432f",
            "149.5 90.5 mushroom-stem     f4e6cf f4e6cf",
            "149.5 84   mushroom-cap      d9493c d9493c",
            "148   85.5 mushroom-dot      ffffff ffffff",
            "151.6 85.9 second-dot        ffffff ffffff",
            "155.5 78.7 back-grass        74b553 3f6e46"
        };

        private static readonly double[,] Stars = { { 34, 12 }, { 47, 24 }, { 61, 7 }, { 78, 18 }, { 92, 10 }, { 104, 26 }, { 116, 16 } };

        // ---- Night

        public static void NightIsFromSixToSixOnTheLocalClock()
        {
            // The offsets are written out, so the test doesn't repeat the code's own conversion.
            NightHours("India Standard Time", 5.5, 2030, 1, 2);
            NightHours("India Standard Time", 5.5, 2030, 7, 2);
            NightHours("US Mountain Standard Time", -7, 2030, 1, 2);          // no daylight saving
            NightHours("Eastern Standard Time", -5, 2030, 3, 9);              // the clocks go forward on 10 March
            NightHours("Eastern Standard Time", -4, 2030, 3, 11);
            NightHours("Eastern Standard Time", -4, 2030, 11, 2);             // and back on 3 November
            NightHours("Eastern Standard Time", -5, 2030, 11, 4);
        }

        public static void NightOnTheDaysTheClocksChange()
        {
            TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
            // At 2 AM the offset changes, so 6 AM already has the new one.
            IsNight(true, Utc(2030, 3, 10, 9, 59, 59), zone, "10 March, 5:59:59 AM");
            IsNight(false, Utc(2030, 3, 10, 10, 0, 0), zone, "10 March, 6 AM");
            IsNight(false, Utc(2030, 3, 10, 21, 59, 59), zone, "10 March, 5:59:59 PM");
            IsNight(true, Utc(2030, 3, 10, 22, 0, 0), zone, "10 March, 6 PM");
            IsNight(true, Utc(2030, 11, 3, 10, 59, 59), zone, "3 November, 5:59:59 AM");
            IsNight(false, Utc(2030, 11, 3, 11, 0, 0), zone, "3 November, 6 AM");
            IsNight(false, Utc(2030, 11, 3, 22, 59, 59), zone, "3 November, 5:59:59 PM");
            IsNight(true, Utc(2030, 11, 3, 23, 0, 0), zone, "3 November, 6 PM");
        }

        public static void NightThirteenHoursAheadOfUtc()
        {
            NightHours(TimeZoneInfo.CreateCustomTimeZone("Made up", TimeSpan.FromHours(13), "Made up", "Made up"), 13, 2030, 1, 2);
        }

        // Every row of the screen table, 12 hours apart, with a culture that writes every time and day the same way.
        public static void OnlyIsNightDiffersBetweenDayAndNight()
        {
            HashSet<string> screens = new HashSet<string>();
            Dictionary<string, Rules.Case> days = Rules.EveryRow(), nights = Rules.EveryRow();
            foreach (string row in days.Keys)
            {
                Rules.Case day = days[row], night = nights[row];
                day.Culture = SameTimes();
                night.Culture = SameTimes();
                Later(night, TimeSpan.FromHours(12));
                ScreenModel a = day.Build(), b = night.Build();
                Check.Equal(false, a.IsNight, row + ", by day");
                Check.Equal(true, b.IsNight, row + ", by night");
                Check.Equal(Everything(a), Everything(b), row + ": the rest of the model");
                screens.Add(a.State + " " + a.PlateText);
            }
            foreach (string screen in new[] { "Live ", "Faded Reset due, checking", "Faded From time", "SignIn Sign in",
                "Error Checking", "Error No internet", "Error Can't update", "Error Report changed",
                "Error Claude Code not found", "Error Claude Code too old" })
                Check.True(screens.Contains(screen), "no row gives <" + screen + ">, only " + string.Join(", ", screens));
        }

        // ---- Points

        public static void TheForestIsInEveryPicture()
        {
            Pictures.OnSta(delegate
            {
                foreach (KeyValuePair<string, ScreenModel> pair in Models())
                {
                    HasForest(Pictures.Draw(pair.Value, Pictures.Close), false, pair.Key + " by day");
                    HasForest(Pictures.Draw(Pictures.AtNight(pair.Value), Pictures.Close), true, pair.Key + " by night");
                }
            });
        }

        public static void WithoutAModelItIsDay()
        {
            Pictures.OnSta(delegate
            {
                CampfireView view = new CampfireView();
                HasForest(Pictures.Render(view, Pictures.Close), false, "new view");
                view.Show(Pictures.AtNight(Pictures.ModelFor(Stage.Low)));
                view.Show(null);
                HasForest(Pictures.Render(view, Pictures.Close), false, "null after a night");
            });
        }

        public static void TrunksAndGrassShowWhereNothingStandsBeforeThem()
        {
            Pictures.OnSta(delegate
            {
                foreach (bool night in new[] { false, true })
                {
                    uint trunk = night ? 0x433023u : 0x7d5436u;
                    Pictures.Shot low = Draw(Stage.Low, night);
                    Pictures.IsColour(low, 149, 76, trunk, "right trunk, night " + night);
                    Pictures.IsColour(low, 135.7, 76.9, night ? 0x294f38u : 0x4f8f3fu, "dark back grass, night " + night);
                    Pictures.IsColour(Draw(Stage.Exhausted, night), 27.7, 76.7, trunk, "far trunk, night " + night);
                    ScreenModel empty = new ScreenModel { IsNight = night };
                    Pictures.IsColour(Pictures.Draw(empty, Pictures.Close), 12, 77, trunk, "left trunk, night " + night);
                }
            });
        }

        public static void StonesLieOverTheWarmLightAndUnderTheGlow()
        {
            Pictures.OnSta(delegate
            {
                double[,] stones = { { 46, 84 }, { 53, 86.5 }, { 80, 86.5 }, { 87, 84.5 } };
                foreach (bool night in new[] { false, true })
                {
                    uint stone = night ? 0x7d8790u : 0xc3c9c6u;
                    CampfireView view = new CampfireView();
                    ScreenModel model = Pictures.ModelFor(Stage.Low);
                    model.IsNight = night;
                    view.Show(model);
                    Pictures.Shot lit = Pictures.Render(view, Pictures.Close);
                    view.Part(PartName.Glow).Move(0, 0, 1, 1, 0);
                    Pictures.Shot plain = Pictures.Render(view, Pictures.Close);
                    for (int i = 0; i < 4; i++)
                    {
                        string what = "stone " + (i + 1) + ", night " + night;
                        Pictures.IsColour(lit, stones[i, 0], stones[i, 1], Pictures.Over(Glow, 0.36, stone), what + ", with the glow");
                        Pictures.IsColour(plain, stones[i, 0], stones[i, 1], stone, what + ", without the glow");
                    }
                }
            });
        }

        // ---- Warm light

        public static void WarmLightFollowsTheFireAtNight()
        {
            Pictures.OnSta(delegate
            {
                double[,] points = { { 66, 85.5 }, { 60, 87 }, { 40, 86 }, { 30, 84 }, { 20, 85 }, { 14, 87 },
                    { 100, 86 }, { 110, 84 }, { 120, 86 }, { 130, 87 } };
                foreach (int left in new[] { 100, 84, 45, 15, 1 })
                {
                    CampfireView view = WithoutGlow(left, true);
                    Pictures.Shot shot = Pictures.Render(view, Pictures.Close);
                    double fire = left / 100.0, opacity = Math.Min(1, 0.4 + 0.72 * fire);
                    for (int i = 0; i < points.GetLength(0); i++)
                    {
                        double x = points[i, 0], y = points[i, 1];
                        double across = (x - 70) / (28 + 36 * fire), down = (y + 12 - 95) / 10;
                        double part = Math.Max(0, 1 - Math.Sqrt(across * across + down * down));
                        Pictures.Px expected = new Pictures.Px(255, Pictures.Over(Glow, 0.55 * part * opacity, NightSoil));
                        Pictures.Same(expected, shot.At(x, y), 5, string.Format(CultureInfo.InvariantCulture,
                            "{0}% left, the earth at {1}, {2}", left, x, y));
                    }
                }
            });
        }

        public static void WarmLightGrowsWithTheFire()
        {
            Pictures.OnSta(delegate
            {
                double lastWidth = 0;
                int lastRed = 0;
                foreach (int left in new[] { 1, 15, 45, 84 })
                {
                    Pictures.Shot shot = Pictures.Render(WithoutGlow(left, true), Pictures.Close);
                    int red = shot.At(66, 85.5).R;
                    double end = 70;
                    while (end < 145 && shot.At(end, 85).R > (NightSoil >> 16) + 4) end += 0.5;
                    Check.True(red > lastRed + 4, left + "% left: not stronger, red is " + red + " after " + lastRed);
                    Check.True(end - 70 > lastWidth + 2, left + "% left: not wider, " + (end - 70) + " after " + lastWidth);
                    lastRed = red;
                    lastWidth = end - 70;
                }
            });
        }

        public static void NoWarmLightByDay()
        {
            Pictures.OnSta(delegate
            {
                HasPlainEarth(Pictures.Render(WithoutGlow(100, false), Pictures.Close), 0xa06f48, 0, "day, 100% left");
            });
        }

        public static void NoWarmLightWithoutAFire()
        {
            Pictures.OnSta(delegate
            {
                ScreenModel weekUsedUp = Pictures.AtNight(Pictures.Numbers(70, 0, 3, 4));
                Check.Equal(Stage.Exhausted, weekUsedUp.Stage, "stage with the week used up");
                ScreenModel error = Pictures.AtNight(Pictures.ModelFor(Stage.Low));
                error.State = ScreenState.Error;
                ScreenModel half = Pictures.AtNight(Pictures.ModelFor(Stage.Low));
                half.Weekly = null;
                HasPlainEarth(Draw(Stage.Exhausted, true), NightSoil, 0.05, "Exhausted");
                HasPlainEarth(Pictures.Draw(weekUsedUp, Pictures.Close), NightSoil, 0.05, "week used up");
                HasPlainEarth(Pictures.Draw(new ScreenModel { IsNight = true }, Pictures.Close), NightSoil, 0.05, "no numbers");
                HasPlainEarth(Pictures.Draw(error, Pictures.Close), NightSoil, 0.05, "error with numbers in the model");
                HasPlainEarth(Pictures.Draw(half, Pictures.Close), NightSoil, 0.05, "live without the week");
            });
        }

        public static void TheForestIsNotAPart()
        {
            Pictures.OnSta(delegate
            {
                CampfireView view = new CampfireView();
                view.Show(Pictures.AtNight(Pictures.ModelFor(Stage.Low)));
                Check.Equal(24, view.Parts.Count, "parts");
                Check.Equal(24, Enum.GetValues(typeof(PartName)).Length, "part names");
                foreach (CampfirePart part in view.Parts) part.Move(0, -400, 1, 1, 1);
                Pictures.Shot shot = Pictures.Render(view, Pictures.Close);
                HasForest(shot, true, "every part moved away");
                // The warm light stays too. The glow, which is a part, is gone.
                double part84 = 1 - Math.Sqrt(Math.Pow(4 / (28 + 36 * 0.84), 2) + Math.Pow(2.5 / 10, 2));
                Pictures.Same(new Pictures.Px(255, Pictures.Over(Glow, 0.55 * part84, NightSoil)), shot.At(66, 85.5), 5,
                    "warm light with every part moved away");
            });
        }

        // ---- Layers

        public static void TheCampfireLiesOverTheForest()
        {
            Pictures.OnSta(delegate
            {
                foreach (bool night in new[] { false, true })
                {
                    string at = night ? " by night" : " by day";
                    Pictures.Shot low = Draw(Stage.Low, night), asleep = Draw(Stage.Exhausted, night);
                    Pictures.IsColour(low, 13.55, 68, 0xd9a870, "log before the near pine" + at);
                    Pictures.IsColour(low, 24.15, 68, 0xd9a870, "log before the far pine" + at);
                    Pictures.IsColour(low, 40.05, 77, 0xd9a870, "log before the grass" + at);
                    Pictures.IsColour(low, 57, 76, 0xf2762e, "flame before the grass" + at);
                    Pictures.IsColour(low, 49, 81.5, 0x6b4527, "crossed sticks before the earth" + at);
                    Pictures.IsColour(low, 132, 64, 0xd97757, "body before a far pine" + at);
                    Pictures.IsColour(low, 151, 61, 0xd97757, "hand before a near pine" + at);
                    Pictures.IsColour(asleep, 132, 64, 0xc0705a, "sleeping body before a far pine" + at);
                    Pictures.IsColour(asleep, 62, 76, 0xe0572f, "ember" + at);
                    Pictures.IsColour(low, 30, 104, Pictures.Over(0x11181b, 0.82, night ? 0x3f6e46u : 0x74b553u), "plate on the grass" + at);

                    // The glow covers 36% of the earth. By night the warm light is below it.
                    CampfireView view = new CampfireView();
                    ScreenModel model = Pictures.ModelFor(Stage.Low);
                    model.IsNight = night;
                    view.Show(model);
                    view.Part(PartName.Glow).Move(0, 0, 1, 1, 0);
                    uint earth = Pictures.Render(view, Pictures.Close).At(30, 84).Rgb;
                    Pictures.IsColour(low, 30, 84, Pictures.Over(Glow, 0.36, earth), "glow on the earth" + at);
                }
            });
        }

        public static void BehindAPartIsTheForestWithoutAShadow()
        {
            Pictures.OnSta(delegate
            {
                foreach (bool night in new[] { false, true })
                {
                    uint near = night ? 0x1f3f3cu : 0x4f8f66u, far = night ? 0x2d5350u : 0x76b088u;
                    CampfireView view = new CampfireView();
                    ScreenModel model = Pictures.ModelFor(Stage.Low);
                    model.IsNight = night;
                    view.Show(model);
                    string at = night ? " by night" : " by day";
                    Pictures.Shot still = Pictures.Render(view, Pictures.Close);
                    // Close to the mascot and the plate, where a shadow would be at its darkest.
                    Pictures.IsColour(still, 153.7, 62, near, "pine beside the hand" + at);
                    Pictures.IsColour(still, 125, 75, far, "pine between the feet" + at);
                    Pictures.IsColour(still, 21.3, 104, night ? 0x3f6e46u : 0x74b553u, "grass beside the plate" + at);

                    view.Part(PartName.Hop).Move(0, -200, 1, 1, 1);
                    Pictures.Shot gone = Pictures.Render(view, Pictures.Close);
                    Pictures.IsColour(gone, 112, 64, far, "second far pine behind the mascot" + at);
                    Pictures.IsColour(gone, 132, 64, far, "third far pine behind the mascot" + at);
                    Pictures.IsColour(gone, 145, 64, near, "near pine behind the mascot" + at);
                    Pictures.IsColour(gone, 125, 75, far, "pine between the feet, without the mascot" + at);
                }
            });
        }

        // One soft shadow for the whole outline, below everything. Alphas from the design's picture.
        public static void TheForestCastsASoftShadow()
        {
            Pictures.OnSta(delegate
            {
                foreach (bool night in new[] { false, true })
                {
                    Pictures.Shot shot = Pictures.Draw(new ScreenModel { IsNight = night }, Pictures.Close);
                    double[,] points = { { 34.5, 48, 41 }, { 155, 41.5, 48 }, { 20, 113, 40 }, { 139.5, 113, 48 },
                        { 70, 18, night ? 0 : 37 } };
                    for (int i = 0; i < points.GetLength(0); i++)
                    {
                        Pictures.Px p = shot.At(points[i, 0], points[i, 1]);
                        string what = string.Format(CultureInfo.InvariantCulture, "shadow at {0}, {1}, night {2}",
                            points[i, 0], points[i, 1], night);
                        Pictures.Near(points[i, 2], p.A, 8, what);
                        Check.True(p.R < 40 && p.G < 50 && p.B < 55, what + ": not dark, got " + p);
                    }
                }
            });
        }

        // ---- Show

        public static void DayNightDayLeavesNothingBehind()
        {
            Pictures.OnSta(delegate
            {
                foreach (Stage stage in Pictures.AllStages)
                {
                    ScreenModel day = Pictures.ModelFor(stage), night = Pictures.AtNight(day);
                    CampfireView view = new CampfireView();
                    view.Show(day);
                    Pictures.Shot first = Pictures.Render(view, Pictures.Close);
                    view.Show(night);
                    Pictures.Shot dark = Pictures.Render(view, Pictures.Close);
                    Pictures.IsOtherPicture(first, dark, stage + ", day and night");
                    Pictures.IsSamePicture(Pictures.Draw(night, Pictures.Close), dark, stage + ", night after day");
                    view.Show(day);
                    Pictures.IsSamePicture(first, Pictures.Render(view, Pictures.Close), stage + ", day after night");
                }
            });
        }

        public static void NightKeepsTheMotion()
        {
            Pictures.OnSta(delegate
            {
                CampfireView view = new CampfireView();
                CampfirePart[] parts = view.Parts.ToArray();
                Matrix[] matrix = new Matrix[parts.Length];
                for (int i = 0; i < parts.Length; i++)
                {
                    parts[i].Move(i * 0.1, -i * 0.2, 1 + i * 0.01, 1 - i * 0.01, 0.3 + i * 0.02);
                    matrix[i] = parts[i].Matrix;
                }
                foreach (Stage stage in Pictures.AllStages)
                {
                    foreach (bool night in new[] { false, true, false })
                    {
                        ScreenModel model = Pictures.ModelFor(stage);
                        model.IsNight = night;
                        view.Show(model);
                        for (int i = 0; i < parts.Length; i++)
                        {
                            string what = stage + ", night " + night + ", " + (PartName)parts[i].Index;
                            Check.True(object.ReferenceEquals(parts[i], view.Parts[i]), what + " is the same object");
                            Pictures.IsMatrix(matrix[i], parts[i].Matrix, what);
                            Pictures.Near(0.3 + i * 0.02, parts[i].Opacity, 1e-9, what + " opacity");
                        }
                    }
                }
            });
        }

        // ---- Faded, and the edges of the window

        public static void FadedFadesTheForestToo()
        {
            Pictures.OnSta(delegate
            {
                foreach (bool night in new[] { false, true })
                {
                    ScreenModel model = Pictures.ModelFor(Stage.Low);
                    model.IsNight = night;
                    Pictures.Shot live = Pictures.Draw(model, Pictures.Close);
                    model.State = ScreenState.Faded;
                    Pictures.Shot faded = Pictures.Draw(model, Pictures.Close);
                    foreach (string row in Ground)
                    {
                        string[] cell = Cells(row);
                        double x = Number(cell[0]), y = Number(cell[1]);
                        uint colour = Convert.ToUInt32(cell[night ? 4 : 3], 16);
                        Pictures.Same(new Pictures.Px(178, colour), faded.At(x, y), 4, "Faded, night " + night + ", " + cell[2]);
                    }
                    for (int i = 3; i < live.Pixels.Length; i += 4)
                        if (Math.Abs(live.Pixels[i] * 0.7 - faded.Pixels[i]) > 3)
                            throw new Exception("Faded, night " + night + ", is not 0.7 of Live at " + live.Place(i / 4)
                                + ": alpha " + live.Pixels[i] + " became " + faded.Pixels[i]);
                }
            });
        }

        public static void NothingIsOutsideTheWindow()
        {
            Pictures.OnSta(delegate
            {
                List<KeyValuePair<string, ScreenModel>> models = Models();
                models.Add(new KeyValuePair<string, ScreenModel>("everything left", Pictures.Numbers(100, 100, 5, 7)));
                foreach (KeyValuePair<string, ScreenModel> pair in models)
                    foreach (ScreenModel model in new[] { pair.Value, Pictures.AtNight(pair.Value) })
                        foreach (double scale in new[] { 1, Pictures.Close })
                        {
                            Pictures.Shot shot = Pictures.Draw(model, scale);
                            double size = 1 / scale;
                            for (int i = 0; i < shot.Width * shot.Height; i++)
                            {
                                if (shot.Pixels[i * 4 + 3] == 0) continue;
                                double x = shot.X(i), y = shot.Y(i);
                                if (x + size <= -4 || x >= 164 || y + size <= -4 || y >= 124)
                                    throw new Exception(pair.Key + ", night " + model.IsNight
                                        + ": something outside the window at " + shot.Place(i));
                            }
                        }
                // One pine starts at x = -1 and is not cut off at the edge of the picture.
                foreach (bool night in new[] { false, true })
                {
                    Pictures.Px corner = Draw(Stage.Low, night).At(-0.5, 74.5);
                    Check.True(corner.A > 200 && corner.IsNear(night ? 0x1f3f3cu : 0x4f8f66u, 6),
                        "corner of the first pine, night " + night + ", got " + corner);
                }
            });
        }

        // ---- Helpers: night

        private static void NightHours(string zone, double offset, int year, int month, int day)
        {
            NightHours(TimeZoneInfo.FindSystemTimeZoneById(zone), offset, year, month, day);
        }

        private static void NightHours(TimeZoneInfo zone, double offset, int year, int month, int day)
        {
            foreach (string row in new[] { "00:00:00 night", "05:59:59 night", "06:00:00 day", "12:00:00 day",
                "17:59:59 day", "18:00:00 night", "23:59:59 night" })
            {
                TimeSpan time = TimeSpan.Parse(row.Substring(0, 8), CultureInfo.InvariantCulture);
                DateTime utc = Utc(year, month, day, 0, 0, 0) + time - TimeSpan.FromHours(offset);
                IsNight(row.EndsWith("night"), utc, zone, string.Format(CultureInfo.InvariantCulture,
                    "{0}, {1}-{2}-{3} {4}", zone.Id, year, month, day, row.Substring(0, 8)));
            }
        }

        private static void IsNight(bool expected, DateTime nowUtc, TimeZoneInfo zone, string what)
        {
            ScreenModel model = ScreenRules.Build(null, null, null, null, nowUtc, zone, Rules.Culture());
            Check.Equal(expected, model.IsNight, what + ", IsNight without a reading");
            Reading reading = new Reading
            {
                TakenAtUtc = nowUtc,
                FiveHour = new Limit { Name = "5-hour", UsedPercent = 30, ResetsAtUtc = nowUtc.AddHours(2) },
                Weekly = new Limit { Name = "Weekly", UsedPercent = 45, ResetsAtUtc = nowUtc.AddDays(3) }
            };
            model = ScreenRules.Build(null, reading, null, null, nowUtc, zone, Rules.Culture());
            Check.Equal(ScreenState.Live, model.State, what + ", State");
            Check.Equal(expected, model.IsNight, what + ", IsNight with numbers");
        }

        private static DateTime Utc(int year, int month, int day, int hour, int minute, int second)
        {
            return new DateTime(year, month, day, hour, minute, second, DateTimeKind.Utc);
        }

        // Writes every time as "time", every day as "day" and every date as "date".
        private static CultureInfo SameTimes()
        {
            CultureInfo culture = Rules.Culture("'time'");
            string[] days = Enumerable.Repeat("day", 7).ToArray();
            culture.DateTimeFormat.ShortDatePattern = "'date'";
            culture.DateTimeFormat.DayNames = days;
            culture.DateTimeFormat.AbbreviatedDayNames = days;
            return culture;
        }

        private static void Later(Rules.Case c, TimeSpan time)
        {
            c.Now += time;
            c.R.TakenAtUtc += time;
            c.R.SignInEndsUtc += time;
            c.R.FiveHour.ResetsAtUtc += time;
            c.R.Weekly.ResetsAtUtc += time;
            foreach (ForecastMemory memory in new[] { c.Five, c.Week })
            {
                memory.StartUtc += time;
                memory.ResetsAtUtc += time;
            }
        }

        private static string Everything(ScreenModel m)
        {
            return string.Join("|", m.State, m.Stage, m.Logs, Rules.View(m.FiveHour), Rules.View(m.Weekly),
                m.PlateText ?? "null", m.Message, m.HoverText, m.RingLeft, m.RingTone);
        }

        // ---- Helpers: pictures

        private static List<KeyValuePair<string, ScreenModel>> Models()
        {
            var models = Pictures.AllStages.ToDictionary(s => s.ToString(), s => Pictures.ModelFor(s));
            models.Add("no numbers", new ScreenModel());
            models.Add("no internet", new ScreenModel { PlateText = "No internet" });
            models.Add("sign in", new ScreenModel { State = ScreenState.SignIn, PlateText = "Sign in" });
            return models.ToList();
        }

        private static Pictures.Shot Draw(Stage stage, bool night)
        {
            ScreenModel model = Pictures.ModelFor(stage);
            model.IsNight = night;
            return Pictures.Draw(model, Pictures.Close);
        }

        // A burning fire without the glow, which would lie over the warm light.
        private static CampfireView WithoutGlow(int left, bool night)
        {
            ScreenModel model = Pictures.Numbers(left, 50, 4, 6);
            model.IsNight = night;
            model.Logs = 0;
            CampfireView view = new CampfireView();
            view.Show(model);
            view.Part(PartName.Glow).Move(0, 0, 1, 1, 0);
            return view;
        }

        // The colour of the earth, with only the faint glow of a dead fire (radius 26 by 5) on it.
        private static void HasPlainEarth(Pictures.Shot shot, uint earth, double faint, string what)
        {
            foreach (double x in new[] { 30.0, 40, 100 })
                Pictures.IsColour(shot, x, 86, earth, what + ", earth beside the fire");
            Pictures.IsColour(shot, 66, 85.5, Pictures.Over(Glow, faint, earth), what + ", earth before the fire");
        }

        private static void HasForest(Pictures.Shot shot, bool night, string what)
        {
            foreach (string row in Ground)
            {
                string[] cell = Cells(row);
                Pictures.IsColour(shot, Number(cell[0]), Number(cell[1]), Convert.ToUInt32(cell[night ? 4 : 3], 16),
                    what + ", " + cell[2]);
            }
            Pictures.Px cloud = shot.At(73, 12.5), moon = shot.At(126.8, 15), halo = shot.At(124, 15);
            if (night)
            {
                for (int i = 0; i < Stars.GetLength(0); i++)
                    Pictures.IsColour(shot, Stars[i, 0], Stars[i, 1], 0xfff6d8, what + ", star " + (i + 1));
                Pictures.IsColour(shot, 126.8, 15, 0xfff0bf, what + ", moon");
                Pictures.Same(new Pictures.Px(55, 0x909079), halo, 6, what + ", ring of light around the moon");
                Check.True(cloud.A < 5, what + ": a cloud, got " + cloud);
            }
            else
            {
                // A soft shadow may reach a star's place.
                for (int i = 0; i < Stars.GetLength(0); i++)
                {
                    Pictures.Px p = shot.At(Stars[i, 0], Stars[i, 1]);
                    Check.True(p.A < 40 && p.R < 60, what + ": star " + (i + 1) + ", got " + p);
                }
                Check.True(moon.A < 5 && halo.A < 5, what + ": a moon, got " + moon + " and " + halo);
                Pictures.Same(new Pictures.Px(247, 0xfafafa), cloud, 4, what + ", cloud");
                Pictures.Same(new Pictures.Px(247, 0xfafafa), shot.At(70, 14.5), 4, what + ", cloud, lower part");
            }
        }

        private static string[] Cells(string row)
        {
            return row.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static double Number(string text) { return double.Parse(text, CultureInfo.InvariantCulture); }
    }
}