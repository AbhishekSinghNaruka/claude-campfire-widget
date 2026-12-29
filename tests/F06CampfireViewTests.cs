using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Campfire.Tests
{
    /// <summary>
    /// F06: the still picture of docs/campfire.html, drawn into memory and read back. Opens no window.
    /// Positions are view units: the design's x, and its y minus 12. All data is made up.
    /// </summary>
    public static class F06CampfireViewTests
    {
        internal const double Close = 2.45;           // the scale of the large pictures in the design
        internal const double Margin = 8;             // clear units around the view in every picture
        private const uint Flame = 0xf2762e;
        private const uint InnerFlame = 0xffcb52;
        private const uint Body = 0xd97757;
        private const uint AsleepBody = 0xc0705a;
        private const uint Log = 0xd9a870;
        private const uint Plate = 0x11181b;
        private const uint White = 0xffffff;
        private const uint Dark = 0x1f1e1d;
        private const uint Grass = 0x74b553;          // the ground by day, which lies behind most of the plate
        private const uint Soil = 0xa06f48;
        private const uint NearTree = 0x4f8f66;
        private const uint FarTree = 0x76b088;

        private static readonly double[] AllScales = { 1, 1.25, 1.5, 2, Close };
        internal static readonly Stage[] AllStages = { Stage.Low, Stage.Medium, Stage.High, Stage.Exhausted };
        private static readonly uint[] ToneColours = { White, 0xffcb52, 0xff9288 };   // in the order of Tone

        private static readonly double[,] LogPoints =
        {
            { 8.25, 77 }, { 18.85, 77 }, { 29.45, 77 }, { 40.05, 77 }, { 13.55, 68 }, { 24.15, 68 }, { 34.75, 68 }
        };

        // A point of each log with solid ground or a tree behind it, and the design's colour there without the log.
        private static readonly double[,] BehindLogs =
        {
            { 6, 73, NearTree }, { 18, 80.5, Grass }, { 27.2, 80.7, Soil }, { 40, 77, Grass },
            { 9.5, 68, NearTree }, { 24.15, 68, FarTree }, { 34.75, 68, FarTree }
        };

        private static readonly string[] OneLine =
        {
            "Claude Code too old", "Report changed", "Checking", "No internet", "Can't update", "Can't update yet",
            "Reset due, checking", "From 4:51 PM"
        };

        private static readonly string[] TwoLines = { "Claude Code not found", "From 1/2/2030 12:00 PM" };

        // ---- Stages: shape, colour, place and layer

        public static void StagePointsMatchTheDesign()
        {
            // Point, what it is, then Low, Medium, High, Exhausted. "" is not checked: a flame or a spark is there.
            string[] rows =
            {
                "123   54   body               d97757 d97757 d97757 clear",
                "106   60   left-edge          f09a72 f09a72 f09a72 c0705a",
                "117   54   eye                1f1e1d d97757 ffffff 76b088",
                "113.8 52.8 eye-corner         ffffff d97757 ffffff 76b088",
                "116   54.6 lid                1f1e1d bb6446 ffffff 76b088",
                "117   48.8 brow               d97757 d97757 1f1e1d 76b088",
                "110   63   cheek              ffb3a3 d97757 d97757 c0705a",
                "124   63   mouth              1f1e1d d97757 d97757 c0705a",
                "124   67   tongue             e4574c 1f1e1d d97757 c0705a",
                "112   67   closed-eye         d97757 d97757 d97757 1f1e1d",
                "96    55   raised-hand        clear  clear  d97757 clear",
                "67    72   inner-flame        ffcb52 ffcb52 ffcb52 clear",
                "56    68   outer-flame        f2762e f2762e clear  clear",
                "81.5  46.5 golden-marshmallow e8b27a clear  clear  clear",
                "91    58   stick              5a3b22 clear  clear  clear",
                "150   48   first-drop         4f8f66 4f8f66 a5e6ff 4f8f66",
                "62    76   ember              -      -      -      e0572f",
                "56    79   crossed-sticks     6b4527 6b4527 6b4527 6b4527",
                "113   74   bubble             d97757 d97757 d97757 cbced2"
            };
            OnSta(delegate
            {
                for (int s = 0; s < 4; s++)
                {
                    Shot shot = Draw(ModelFor(AllStages[s]), Close);
                    foreach (string row in rows)
                    {
                        string[] cell = row.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        string expected = cell[3 + s];
                        if (expected == "-") continue;
                        double x = Number(cell[0]), y = Number(cell[1]);
                        string what = AllStages[s] + ", " + cell[2];
                        if (expected == "clear") IsClear(shot, x, y, what);
                        else IsColour(shot, x, y, Convert.ToUInt32(expected, 16), what);
                    }
                    int logs = ModelFor(AllStages[s]).Logs;
                    for (int i = 0; i < 7; i++) IsLog(shot, i, i < logs, AllStages[s].ToString());
                }
            });
        }

        public static void SmokeIsHalfClear()
        {
            OnSta(delegate
            {
                int alpha = Draw(ModelFor(Stage.Exhausted), Close).At(64.5, 62).A;
                Near(187, alpha, 6, "smoke alpha at 64.5, 62");
            });
        }

        public static void SticksCrossInEveryStage()
        {
            OnSta(delegate
            {
                foreach (Stage stage in AllStages)
                {
                    Shot shot = Draw(ModelFor(stage), Close);
                    // Each end belongs to one stick only.
                    IsColour(shot, 49, 81.5, 0x6b4527, stage + ", rising stick, left end");
                    IsColour(shot, 83, 72.5, 0x6b4527, stage + ", rising stick, right end");
                    IsColour(shot, 49, 72.5, 0x6b4527, stage + ", falling stick, left end");
                    IsColour(shot, 83, 81.5, 0x6b4527, stage + ", falling stick, right end");
                }
            });
        }

        public static void SmallThingsAreInPlace()
        {
            OnSta(delegate
            {
                Shot low = Draw(ModelFor(Stage.Low), Close);
                Shot medium = Draw(ModelFor(Stage.Medium), Close);
                Shot high = Draw(ModelFor(Stage.High), Close);
                Shot asleep = Draw(ModelFor(Stage.Exhausted), Close);
                IsColour(asleep, 62, 76, 0xe0572f, "first ember");
                IsColour(asleep, 70, 78, 0xe0572f, "second ember");
                // Inside the marshmallow at -42 degrees, outside it at 42.
                IsColour(low, 83.55, 43.3, 0xe8b27a, "golden marshmallow, upper right end");
                // Just inside the top and bottom of each hand.
                AreBody(low, "Low", 98, 57, 98, 63, 152, 57, 152, 63);
                AreBody(medium, "Medium", 98, 59, 98, 65, 152, 61, 152, 67);
                AreBody(high, "High", 94, 55, 94, 59, 94, 65, 94, 69, 150, 63, 150, 69);
            });
        }

        public static void EachSleepLetterHasAShadow()
        {
            OnSta(delegate
            {
                CampfireView view = new CampfireView();
                view.Show(ModelFor(Stage.Exhausted));
                Shot still = Render(view, Close);
                // A pine stands behind the letters and hides their shadows, so each one goes to the clear sky in turn.
                const double skyX = -46, skyY = -26;
                // Just below the letter's dark outline, which ends 0.9 under its baseline.
                double x = 138 + skyX + 2.3, y = 50 + skyY + 2.2;
                Check.Equal(0, (int)still.At(x, y).A, "alpha of the clear sky");
                foreach (PartRule rule in PartRules.Where(r => r.Name >= PartName.Zz1))
                {
                    view.Part(rule.Name).Move(skyX, skyY, 1, 1, rule.Opacity);
                    Px p = Render(view, Close).At(x, y);
                    Check.True(p.A > 30 * rule.Opacity && p.A < 150 && p.R < 60, "shadow under " + rule.Name + ", got " + p);
                    view.Part(rule.Name).Still();
                }
            });
        }

        // ---- Logs

        public static void EachLogCountDrawsThatManyLogs()
        {
            OnSta(delegate
            {
                foreach (int logs in new[] { -1, 0, 1, 2, 3, 4, 5, 6, 7, 9 })
                {
                    // Asleep, because the glow of a burning fire lies under some of the logs.
                    ScreenModel model = ModelFor(Stage.Exhausted);
                    model.Logs = logs;
                    Shot shot = Draw(model, Close);
                    for (int i = 0; i < 7; i++)
                    {
                        IsLog(shot, i, i < logs, "Logs " + logs);
                        if (i >= logs) IsColour(shot, BehindLogs[i, 0], BehindLogs[i, 1], (uint)BehindLogs[i, 2],
                            "Logs " + logs + ", behind log " + (i + 1));
                    }
                }
            });
        }

        public static void LogsComeFromTheModelNotThePercentage()
        {
            OnSta(delegate
            {
                ScreenModel model = ModelFor(Stage.Low);
                model.Weekly.Left = 90;
                model.Logs = 3;
                Shot shot = Draw(model, Close);
                for (int i = 0; i < 7; i++) IsLog(shot, i, i < 3, "Logs 3 with 90% of the week left");
            });
        }

        // ---- Flame

        public static void FlameHeightFollowsTheFiveHourLimit()
        {
            OnSta(delegate
            {
                int[] left = { 100, 61, 26, 1 };
                Stage[] stage = { Stage.Low, Stage.Low, Stage.Medium, Stage.High };
                for (int i = 0; i < left.Length; i++)
                {
                    ScreenModel model = ModelFor(stage[i]);
                    model.FiveHour.Left = left[i];
                    model.Weekly.Left = 50;
                    double k = 0.42 + left[i] / 100.0 * 0.9;
                    Near(78 - 46 * k, FlameTop(Draw(model, Close)), 1.5, "flame top with " + left[i] + "% left");
                }
            });
        }

        public static void GlowWidthFollowsTheFiveHourLimit()
        {
            OnSta(delegate
            {
                foreach (Stage stage in new[] { Stage.Low, Stage.High })
                {
                    ScreenModel model = ModelFor(stage);
                    model.Logs = 0;                        // they would lie on the left end
                    CampfireView view = new CampfireView();
                    view.Show(model);
                    Shot shot = Render(view, Close);
                    view.Part(PartName.Glow).Move(0, 0, 1, 1, 0);
                    Shot without = Render(view, Close);
                    double end = 72 - (26 + model.FiveHour.Left * 0.42);
                    // The ground lies behind the glow, which covers 36% of it.
                    Px ground = without.At(end + 2.3, 81);
                    Check.Equal(255, (int)ground.A, stage + ": alpha of the ground");
                    Same(new Px(255, Over(0xffb14a, 0.36, ground.Rgb)), shot.At(end + 2.3, 81), 3,
                        stage + ": the glow should reach almost to " + end);
                    Same(without.At(end - 2.7, 81), shot.At(end - 2.7, 81), 0, stage + ", beside the glow");
                }
            });
        }

        public static void NoFlameWhenTheWeekIsUsedUp()
        {
            OnSta(delegate
            {
                ScreenModel model = ModelFor(Stage.Exhausted);
                model.FiveHour = Limit(70, Tone.White, "3h", false);
                model.Weekly = Limit(0, Tone.Red, "4d", true);
                model.Logs = 0;
                Shot shot = Draw(model, Close);
                HasNoFlame(shot, "5-hour 70, week 0");
                IsColour(shot, 62, 76, 0xe0572f, "ember with 5-hour 70, week 0");
            });
        }

        public static void StageComesFromTheModelNotThePercentage()
        {
            OnSta(delegate
            {
                ScreenModel model = ModelFor(Stage.Low);
                model.FiveHour.Left = 10;
                CampfireView view = new CampfireView();
                view.Show(model);
                Check.Equal(Stage.Low, view.ShownStage, "ShownStage");
                IsColour(Render(view, Close), 124, 67, 0xe4574c, "Low mouth with 10% left");
            });
        }

        // ---- Numbers

        public static void EachToneColoursItsOwnPercentage()
        {
            OnSta(delegate
            {
                foreach (Tone five in Enum.GetValues(typeof(Tone)))
                {
                    foreach (Tone week in Enum.GetValues(typeof(Tone)))
                    {
                        ScreenModel model = ModelFor(Stage.Low);
                        // Percentages that would give another colour.
                        model.FiveHour = Limit(five == Tone.White ? 5 : 88, five, "4h", false);
                        model.Weekly = Limit(week == Tone.White ? 5 : 88, week, "6d", false);
                        Shot shot = Draw(model, 4);
                        HasOnlyTone(shot, five, 22, 79, "5-hour " + five + ", week " + week + ": 5-hour side");
                        HasOnlyTone(shot, week, 81, 138, "5-hour " + five + ", week " + week + ": week side");
                    }
                }
            });
        }

        public static void PercentagesAreTheRightWayRound()
        {
            OnSta(delegate
            {
                ScreenModel same = ModelFor(Stage.High);
                same.FiveHour = Limit(8, Tone.White, "", false);
                same.Weekly = Limit(100, Tone.White, "", false);
                Shot shot = DrawOnPlate(same);
                Rect five = Light(shot, new Rect(22, 91, 57, 12), "5-hour percentage");
                Rect week = Light(shot, new Rect(81, 91, 57, 12), "week percentage");
                Check.True(week.Width > five.Width + 8, "8% is on the 5-hour side and 100% on the week side");
                Near(51, Middle(five), 1, "middle of the 5-hour percentage");
                Near(109, Middle(week), 1, "middle of the week percentage");
            });
        }

        public static void OnlyTheUsedUpLimitHasABrightReset()
        {
            OnSta(delegate
            {
                for (int bright = 0; bright < 4; bright++)
                {
                    ScreenModel model = ModelFor(Stage.Exhausted);
                    // The percentages would give the opposite.
                    model.FiveHour = Limit((bright & 1) != 0 ? 40 : 0, Tone.Amber, "4h", (bright & 1) != 0);
                    model.Weekly = Limit((bright & 2) != 0 ? 40 : 0, Tone.Amber, "6d", (bright & 2) != 0);
                    Shot shot = Draw(model, 4);
                    IsBrightReset(shot, 51, (bright & 1) != 0, "5-hour reset, case " + bright);
                    IsBrightReset(shot, 109, (bright & 2) != 0, "week reset, case " + bright);
                }
            });
        }

        public static void HourglassStaysWithoutAResetTime()
        {
            OnSta(delegate
            {
                ScreenModel with = ModelFor(Stage.Low);
                ScreenModel without = ModelFor(Stage.Low);
                without.FiveHour.ResetText = "";
                without.Weekly.ResetText = "";
                Shot a = Draw(with, 4), b = Draw(without, 4);
                foreach (double x in new[] { 51.0, 109.0 })
                {
                    Rect icon = new Rect(x - 12.5, 104, 9, 12), right = new Rect(x - 2, 104, 26, 12);
                    Check.True(LightPixels(a, icon) > 50, "hourglass at " + x);
                    IsColour(a, x - 8, 112.6, 0xb4c2c7, "sand in the hourglass");
                    Check.Equal(LightPixels(a, icon), LightPixels(b, icon), "hourglass at " + x + " without a time");
                    Check.True(LightPixels(a, right) > 50, "time beside the hourglass at " + x);
                    Check.Equal(0, LightPixels(b, right), "light pixels beside the hourglass at " + x + " without a time");
                }
            });
        }

        public static void NumbersFitThePlate()
        {
            OnSta(delegate
            {
                ScreenModel model = ModelFor(Stage.Low);
                model.FiveHour = Limit(100, Tone.White, "5h", false);
                model.Weekly = Limit(100, Tone.White, "7d", false);
                Shot shot = DrawOnPlate(model);
                FitsPlate(shot, "5h 100% and wk 100%");
                Rect five = Light(shot, new Rect(22, 91, 57.5, 12), "5h 100%");
                Rect week = Light(shot, new Rect(80.5, 91, 57.5, 12), "wk 100%");
                Near(51, Middle(five), 1, "middle of 5h 100%");
                Near(109, Middle(week), 1, "middle of wk 100%");
                Near(101.5, five.Bottom, 0.7, "baseline of 5h 100%");
                Near(101.5, week.Bottom, 0.7, "baseline of wk 100%");
                Near(113.7, Light(shot, new Rect(49, 105, 28, 14), "5h").Bottom, 0.7, "baseline of the reset time");
                Shot whole = Draw(model, 4);
                Check.True(whole.At(80, 104).G > whole.At(30, 104).G + 15, "divider between the numbers");
            });
        }

        // ---- PlateText

        public static void PlateTextFitsOnOneLine()
        {
            OnSta(delegate
            {
                foreach (string text in OneLine)
                {
                    List<Rect> lines = Lines(text);
                    Check.Equal(1, lines.Count, "lines of <" + text + ">");
                    Near(80, Middle(lines[0]), 1, "middle of <" + text + ">");
                }
                // No letter of this one goes below the baseline.
                Rect plain = Lines("No internet")[0];
                Near(107.9, plain.Bottom, 0.7, "baseline of one line");
                Near(7.8, plain.Height, 1, "height of the capitals at size 11");
            });
        }

        public static void LongPlateTextBreaksAfterTheSecondWord()
        {
            OnSta(delegate
            {
                foreach (string text in TwoLines)
                {
                    List<Rect> lines = Lines(text);
                    Check.Equal(2, lines.Count, "lines of <" + text + ">");
                    Check.True(lines[0].Width > lines[1].Width, "<" + text + ">: the first line is the wider one");
                    Near(80, Middle(lines[0]), 1, "middle of line 1 of <" + text + ">");
                    Near(80, Middle(lines[1]), 1, "middle of line 2 of <" + text + ">");
                }
                List<Rect> plain = Lines("Claude Code not found");
                Near(101.5, plain[0].Bottom, 0.7, "baseline of line 1");
                Near(113.7, plain[1].Bottom, 0.7, "baseline of line 2");
            });
        }

        public static void AnyPlateTextFits()
        {
            OnSta(delegate
            {
                Lines("From Wed 12:00 PM");
                Lines("From Wednesday 12/31/2030 12:00 PM");
                Lines("From 31.12.2030 12:00 nachmittags");
                Check.Equal(1, Lines("Donaudampfschifffahrtsgesellschaft").Count, "lines of one very long word");
                Check.Equal(1, Lines("Donaudampfschiff fahrtsgesellschaft").Count, "lines of two long words");
                Lines("Donaudampfschifffahrts gesellschaftskapitaen und Mannschaft");
            });
        }

        public static void RealTextsFit()
        {
            OnSta(delegate
            {
                DateTime now = new DateTime(2030, 1, 10, 6, 30, 0, DateTimeKind.Utc);
                TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone("Made up", TimeSpan.FromHours(5.5), "Made up", "Made up");
                foreach (string culture in new[] { "en-US", "en-IN", "en-GB", "de-DE" })
                {
                    foreach (double hours in new[] { 1.0, 30, 200 })
                    {
                        Reading reading = new Reading
                        {
                            TakenAtUtc = now.AddHours(-hours),
                            FiveHour = new Limit { Name = "5-hour", UsedPercent = 30, ResetsAtUtc = now.AddHours(2) },
                            Weekly = new Limit { Name = "Weekly", UsedPercent = 45, ResetsAtUtc = now.AddDays(3) }
                        };
                        ScreenModel model = ScreenRules.Build(null, reading, null, null, now, zone,
                            CultureInfo.GetCultureInfo(culture));
                        Check.True(model.PlateText != null && model.State == ScreenState.Faded, "an old reading is faded");
                        FitsPlate(DrawOnPlate(model), culture + " <" + model.PlateText + ">");
                    }
                }
            });
        }

        public static void PlateTextReplacesTheNumbers()
        {
            OnSta(delegate
            {
                foreach (ScreenState state in new[] { ScreenState.Live, ScreenState.Faded })
                {
                    foreach (string text in new[] { "Reset due, checking", "Claude Code not found" })
                    {
                        ScreenModel model = ModelFor(Stage.Low);
                        model.State = state;
                        model.PlateText = text;
                        model.FiveHour.Tone = Tone.Amber;
                        model.Weekly.Tone = Tone.Red;
                        Shot shot = Draw(model, 4);
                        string what = state + " with <" + text + ">";
                        Rect plate = new Rect(22, 89, 116, 30);
                        Check.Equal(0, Count(shot, plate, ToneColours[1]), what + ": amber pixels");
                        Check.Equal(0, Count(shot, plate, ToneColours[2]), what + ": red pixels");
                        // The divider would run from 94.5 to 113.5. These points are clear of the letters.
                        double y = text == TwoLines[0] ? 104 : 97;
                        Same(shot.At(30, 104), shot.At(80, y), 3, what + ": no divider at 80, " + y);

                        // The text alone, whatever the numbers are.
                        model.FiveHour.Left = 84;
                        model.Weekly = Limit(3, Tone.White, "1d", true);
                        IsSamePicture(shot, Draw(model, 4), what + " and other numbers");
                    }
                }
            });
        }

        // ---- Not live

        public static void WithoutNumbersNothingLooksLive()
        {
            OnSta(delegate
            {
                foreach (string plateText in new[] { null, "Checking" })
                {
                    ScreenModel plain = new ScreenModel { PlateText = plateText };
                    Shot empty = Draw(plain, Close);
                    LooksAsleep(empty, "error, " + plateText);

                    ScreenModel error = ModelFor(Stage.Low);
                    error.State = ScreenState.Error;
                    error.PlateText = plateText;
                    IsWithoutNumbers(error, empty, "Error with numbers in the model, " + plateText);

                    ScreenModel noFive = ModelFor(Stage.Low);
                    noFive.FiveHour = null;
                    noFive.PlateText = plateText;
                    IsWithoutNumbers(noFive, empty, "Live without FiveHour, " + plateText);

                    ScreenModel noWeek = ModelFor(Stage.Low);
                    noWeek.Weekly = null;
                    noWeek.PlateText = plateText;
                    IsWithoutNumbers(noWeek, empty, "Live without Weekly, " + plateText);

                    ScreenModel signIn = ModelFor(Stage.Low);
                    signIn.State = ScreenState.SignIn;
                    signIn.PlateText = plateText;
                    Shot button = Draw(new ScreenModel { State = ScreenState.SignIn }, Close);
                    LooksAsleep(button, "sign in");
                    IsWithoutNumbers(signIn, button, "SignIn with numbers in the model, " + plateText);
                }
            });
        }

        public static void EmptyModelsGiveAnEmptyPlate()
        {
            OnSta(delegate
            {
                CampfireView never = new CampfireView();
                CampfireView shown = new CampfireView();
                shown.Show(new ScreenModel());
                CampfireView nothing = new CampfireView();
                nothing.Show(ModelFor(Stage.Low));
                nothing.Show(null);
                Shot first = Render(never, Close);
                IsSamePicture(first, Render(shown, Close), "never shown, and new ScreenModel()");
                IsSamePicture(first, Render(nothing, Close), "never shown, and null");
                foreach (CampfireView view in new[] { never, shown, nothing })
                {
                    Check.Equal(ScreenState.Error, view.ShownState, "ShownState");
                    Check.Equal(Stage.Exhausted, view.ShownStage, "ShownStage");
                }
                LooksAsleep(first, "never shown");
                IsEvenPlate(first, "never shown");

                ScreenModel half = ModelFor(Stage.Low);
                half.Weekly = null;
                IsEvenPlate(Draw(half, Close), "Live without Weekly");
            });
        }

        // ---- Faded

        public static void FadedDrawsEverythingAtOneOpacity()
        {
            OnSta(delegate
            {
                foreach (string text in new[] { null, "From 4:51 PM" })
                {
                    ScreenModel model = ModelFor(Stage.Low);
                    model.PlateText = text;
                    Shot live = Draw(model, Close);
                    model.State = ScreenState.Faded;
                    Shot faded = Draw(model, Close);
                    Near(255, live.At(126, 56).A, 3, "Live body alpha");
                    Near(226, live.At(80, 117).A, 3, "Live plate alpha, below the ground");
                    Near(255, live.At(30, 104).A, 3, "Live plate alpha, on the ground");
                    Near(178, faded.At(126, 56).A, 3, "Faded body alpha");
                    Near(158, faded.At(80, 117).A, 3, "Faded plate alpha, below the ground");
                    Near(178, faded.At(30, 104).A, 3, "Faded plate alpha, on the ground");
                    for (int i = 3; i < live.Pixels.Length; i += 4)
                    {
                        if (Math.Abs(live.Pixels[i] * 0.7 - faded.Pixels[i]) > 3)
                            throw new Exception("Faded is not 0.7 of Live at " + live.Place(i / 4) + ": alpha "
                                + live.Pixels[i] + " became " + faded.Pixels[i]);
                    }
                }
            });
        }

        public static void FadedTextIsReadableOnEveryWallpaper()
        {
            OnSta(delegate
            {
                foreach (string text in new[] { "From 4:51 PM", "Reset due, checking", "From 1/2/2030 12:00 PM" })
                {
                    ScreenModel model = ModelFor(Stage.Medium);
                    model.State = ScreenState.Faded;
                    model.PlateText = text;
                    Shot shot = Draw(model, 4);
                    // With the ground behind the plate, and below the ground, where it is more see-through.
                    Px plate = shot.At(30, 104), low = shot.At(80, 117), letters = plate;
                    shot.Each(new Rect(24, 91, 112, 26), delegate(Px p, int i) { if (p.G > letters.G) letters = p; });
                    foreach (uint wall in new uint[] { 0xffffff, 0x0d1216, 0x5f8790 })
                    {
                        double contrast = Math.Min(Contrast(letters, plate, wall), Contrast(letters, low, wall));
                        Check.True(contrast >= 4.5, string.Format(CultureInfo.InvariantCulture,
                            "Faded <{0}> on #{1:x6}: contrast is {2:0.0}, expected at least 4.5", text, wall, contrast));
                    }
                }
            });
        }

        // ---- Sign in

        public static void ButtonIsExactlyTheSignInArea()
        {
            OnSta(delegate
            {
                Shot shot = Draw(new ScreenModel { State = ScreenState.SignIn, PlateText = "Sign in" }, 4);
                Rect area = new CampfireView().SignInArea;
                double x = area.X + area.Width / 2, y = area.Y + area.Height / 2, d = 0.8;
                IsColour(shot, area.Left + d, y, Body, "button, left edge");
                IsColour(shot, area.Right - d, y, Body, "button, right edge");
                IsColour(shot, x, area.Top + d, Body, "button, top edge");
                IsColour(shot, x, area.Bottom - d, Body, "button, bottom edge");
                IsColour(shot, area.Left - d, y, Over(Plate, 0.82, Grass), "left of the button");
                IsColour(shot, area.Right + d, y, Over(Plate, 0.82, Grass), "right of the button");
                IsColour(shot, x, area.Top - d, Over(Plate, 0.82, Soil), "above the button");
                IsColour(shot, x, area.Bottom + d, Plate, "below the button");
                Px corner = shot.At(area.Left + 0.6, area.Top + 0.6);     // on the edge between grass and earth
                Check.True(IsPlateOnGround(corner), "outside the rounded corner: expected the plate, got " + corner);

                // Without the rounded corners, where the plate is as dark as the letters.
                Rect inside = new Rect(area.X + 7, area.Y, area.Width - 14, area.Height);
                Rect letters = Bounds(shot, inside, delegate(Px p) { return p.A > 250 && p.R < 60; }, "dark letters");
                Near(80, Middle(letters), 1, "middle of Sign in");
                Check.True(letters.Width > 30 && letters.Width < 50, "width of Sign in: " + letters.Width);
                Check.True(Count(shot, area, Dark) > 50, "Sign in is #1f1e1d");
            });
        }

        public static void SignInAreaNeverChanges()
        {
            OnSta(delegate
            {
                CampfireView view = new CampfireView();
                Rect expected = new Rect(44, 93, 72, 22);
                Check.Equal(expected, view.SignInArea, "SignInArea before Show");
                foreach (ScreenState state in Enum.GetValues(typeof(ScreenState)))
                {
                    ScreenModel model = ModelFor(Stage.Medium);
                    model.State = state;
                    view.Show(model);
                    Check.Equal(expected, view.SignInArea, "SignInArea in " + state);
                    Check.Equal(state, view.ShownState, "ShownState");
                }
            });
        }

        // ---- Crisp pixels and scales

        public static void MascotHasNoSoftEdges()
        {
            uint[][] colours =
            {
                new uint[] { Body, 0xf09a72, Dark, White, 0xffb3a3, 0xe4574c },
                new uint[] { Body, 0xf09a72, Dark, White, 0xbb6446 },
                new uint[] { Body, 0xf09a72, Dark, White },
                new uint[] { AsleepBody, Dark, 0xad6250 }
            };
            OnSta(delegate
            {
                for (int s = 0; s < 4; s++)
                {
                    Rect area = AllStages[s] == Stage.Exhausted ? new Rect(124, 60, 20, 12) : new Rect(107, 48, 37, 24);
                    foreach (double scale in AllScales)
                    {
                        Shot shot = Draw(ModelFor(AllStages[s]), scale);
                        uint[] allowed = colours[s];
                        string what = AllStages[s] + " at scale " + scale.ToString(CultureInfo.InvariantCulture);
                        shot.Each(area, delegate(Px p, int i)
                        {
                            if (p.A != 255 || !allowed.Contains(p.Rgb))
                                throw new Exception(what + ": a mixed colour " + p + " at " + shot.Place(i));
                        });
                    }
                }
            });
        }

        public static void EveryScaleShowsTheSamePicture()
        {
            OnSta(delegate
            {
                foreach (double scale in AllScales)
                {
                    Shot shot = Draw(ModelFor(Stage.Low), scale);
                    string at = " at scale " + scale.ToString(CultureInfo.InvariantCulture);
                    IsColour(shot, 126, 56, Body, "body" + at);
                    IsColour(shot, 67, 72, InnerFlame, "inner flame" + at);
                    IsColour(shot, 8.25, 77, Log, "log 1" + at);
                    Same(new Px(255, Over(Plate, 0.82, Grass)), shot.At(30, 104), 3, "plate on the grass" + at);
                    Same(new Px(226, Plate), shot.At(80, 117), 3, "plate below the ground" + at);
                }
            });
        }

        // ---- Parts

        public static void PartsAreAsAgreed()
        {
            OnSta(delegate
            {
                CampfireView view = new CampfireView();
                PartName[] names = (PartName[])Enum.GetValues(typeof(PartName));
                Check.Equal(24, names.Length, "part names");
                Check.Equal(24, PartRules.Length, "rules in this test");
                Check.Equal(24, view.Parts.Count, "parts");
                Check.True(view.Parts.IsReadOnly, "Parts is read-only");
                for (int i = 0; i < 24; i++)
                {
                    PartRule rule = PartRules[i];
                    Check.Equal((int)rule.Name, view.Parts[i].Index, "part " + i);
                    Check.True(object.ReferenceEquals(view.Parts[i], view.Part(rule.Name)), "Part(" + rule.Name + ")");
                    Near(rule.OriginX, view.Parts[i].Origin.X, 0.01, rule.Name + " origin x");
                    Near(rule.OriginY, view.Parts[i].Origin.Y, 0.01, rule.Name + " origin y");
                    IsStill(view.Parts[i], rule, "new view");
                }
                foreach (Stage stage in AllStages)
                {
                    view.Show(ModelFor(stage));
                    ShowsPartsOf(view, stage, stage.ToString());
                }
                ScreenModel error = ModelFor(Stage.Low);
                error.State = ScreenState.Error;
                view.Show(error);
                ShowsPartsOf(view, Stage.Exhausted, "Error");
            });
        }

        public static void MoveWorksLikeTheDesign()
        {
            OnSta(delegate
            {
                CampfireView view = new CampfireView();
                foreach (PartRule rule in PartRules)
                {
                    CampfirePart part = view.Part(rule.Name);
                    part.Move(3, -4, 1.5, 0.5, 0.3);
                    Matrix expected = new Matrix(1.5, 0, 0, 0.5,
                        part.Origin.X + 3 - 1.5 * part.Origin.X, part.Origin.Y - 4 - 0.5 * part.Origin.Y);
                    IsMatrix(expected, part.Matrix, rule.Name + " after Move");
                    Near(0.3, part.Opacity, 1e-9, rule.Name + " opacity after Move");
                    part.Still();
                    IsStill(part, rule, "after Still");
                }
            });
        }

        public static void EveryPartMovesSomething()
        {
            OnSta(delegate
            {
                foreach (Stage stage in AllStages)
                {
                    CampfireView view = new CampfireView();
                    view.Show(ModelFor(stage));
                    Shot still = Render(view, Close);
                    foreach (PartRule rule in PartRules.Where(r => r.In(stage)))
                    {
                        CampfirePart part = view.Part(rule.Name);
                        string what = stage + ", " + rule.Name;
                        double opacity = rule.Name == PartName.EyesHappy ? 1 : 0;
                        part.Move(rule.X, rule.Y, 1, 1, opacity);
                        IsOtherPicture(still, Render(view, Close), what + " with opacity " + opacity);
                        part.Move(rule.X + 3, rule.Y, 1, 1, rule.Name == PartName.EyesHappy ? 1 : rule.Opacity);
                        IsOtherPicture(still, Render(view, Close), what + " moved to the right");
                        part.Still();
                        IsSamePicture(still, Render(view, Close), what + " after Still");
                    }
                }
            });
        }

        public static void PartsThatAreNotShownDrawNothing()
        {
            OnSta(delegate
            {
                foreach (Stage stage in AllStages)
                {
                    CampfireView view = new CampfireView();
                    view.Show(ModelFor(stage));
                    Shot still = Render(view, Close);
                    foreach (CampfirePart part in view.Parts.Where(p => !p.IsShown)) part.Move(5, 5, 1.2, 1.2, 1);
                    IsSamePicture(still, Render(view, Close), stage + " with the hidden parts moved");
                }
            });
        }

        public static void AHopTakesItsShadowAlong()
        {
            OnSta(delegate
            {
                CampfireView view = new CampfireView();
                view.Show(ModelFor(Stage.Low));
                Shot still = Render(view, Close);
                view.Part(PartName.Hop).Move(0, -5, 1, 1, 1);
                Shot up = Render(view, Close);
                Near(46, Top(still, 125, Body), 0.6, "top of the body");
                Near(36, Top(up, 125, Body), 0.6, "top of the body after a hop of 5");
                // Trees and grass hide the shadow between the feet. Under the left hand there is only sky.
                Px under = still.At(101, 64), after = up.At(101, 64);
                Check.True(under.A > 80 && under.A < 150 && under.R < 60, "shadow under the hand, got " + under);
                Check.True(after.A < 10, "the shadow under the hand went along, got " + after);
                // The hand is 10 higher now. A shadow that moved only half as far would be here.
                Px halfway = up.At(101, 58);
                Check.True(halfway.A < 10, "the shadow went as far as the hand, got " + halfway + " halfway");
            });
        }

        public static void ScalingKeepsTheOriginInPlace()
        {
            OnSta(delegate
            {
                CampfireView view = new CampfireView();
                view.Show(ModelFor(Stage.Medium));
                view.Part(PartName.Breathe).Move(0, 0, 1, 0.5, 1);
                Shot half = Render(view, Close);
                // 18 mascot units above feet at view y 82, at half height.
                Near(64, Top(half, 125, Body), 0.6, "top of the body at half height");
                IsColour(half, 119, 81, Body, "feet stay on the ground");

                ScreenModel model = ModelFor(Stage.High);
                model.FiveHour.Left = 100;                 // k = 1.32
                view.Show(model);
                double before = FlameTop(Render(view, Close));
                view.Part(PartName.Flick).Move(0, -5, 1, 1, 1);
                Near(before - 5 * 1.32, FlameTop(Render(view, Close)), 0.6, "flame top after moving 5 of its own units");
            });
        }

        // ---- Show again

        public static void ShowKeepsTheMotion()
        {
            OnSta(delegate
            {
                CampfireView view = new CampfireView();
                CampfirePart[] first = view.Parts.ToArray();
                Matrix[] matrix = new Matrix[24];
                for (int i = 0; i < 24; i++)
                {
                    first[i].Move(i * 0.1, -i * 0.2, 1 + i * 0.01, 1 - i * 0.01, 0.3 + i * 0.02);
                    matrix[i] = first[i].Matrix;
                }
                foreach (Stage stage in AllStages.Concat(AllStages))
                {
                    view.Show(ModelFor(stage));
                    for (int i = 0; i < 24; i++)
                    {
                        string what = stage + ", " + (PartName)first[i].Index;
                        Check.True(object.ReferenceEquals(first[i], view.Parts[i]), what + " is the same object");
                        IsMatrix(matrix[i], first[i].Matrix, what + " after Show");
                        Near(0.3 + i * 0.02, first[i].Opacity, 1e-9, what + " opacity after Show");
                    }
                }

                // The picture carries on too, also through a stage without that part.
                CampfireView hopping = new CampfireView();
                hopping.Show(ModelFor(Stage.Low));
                hopping.Part(PartName.Hop).Move(0, -5, 1, 1, 1);
                Shot up = Render(hopping, Close);
                hopping.Show(ModelFor(Stage.Exhausted));
                hopping.Show(ModelFor(Stage.Low));
                IsSamePicture(up, Render(hopping, Close), "a hop, through another stage and back");
            });
        }

        public static void ShowLeavesNothingBehind()
        {
            OnSta(delegate
            {
                foreach (Stage a in AllStages)
                {
                    CampfireView view = new CampfireView();
                    view.Show(ModelFor(a));
                    Shot first = Render(view, Close);
                    foreach (Stage b in AllStages)
                    {
                        ScreenModel other = ModelFor(b);
                        other.State = b == Stage.High ? ScreenState.Faded : ScreenState.Live;
                        other.PlateText = b == Stage.Medium ? "Checking" : null;
                        view.Show(other);
                        Render(view, Close);
                        view.Show(ModelFor(a));
                        IsSamePicture(first, Render(view, Close), a + ", " + b + ", " + a);
                    }
                }
            });
        }

        public static void ShowNeitherKeepsNorChangesTheModel()
        {
            OnSta(delegate
            {
                ScreenModel model = ModelFor(Stage.Low);
                model.Logs = 9;
                model.FiveHour.Left = 120;
                model.Message = "Made up";
                model.HoverText = "Made up too";
                model.RingLeft = 33;
                model.RingTone = Tone.Amber;
                LimitView five = model.FiveHour, week = model.Weekly;
                string before = Describe(model);
                CampfireView view = new CampfireView();
                view.Show(model);
                Shot first = Render(view, Close);
                Check.Equal(before, Describe(model), "the model after Show");
                Check.True(object.ReferenceEquals(five, model.FiveHour) && object.ReferenceEquals(week, model.Weekly),
                    "the model's limits are the same objects");

                model.State = ScreenState.SignIn;
                model.Stage = Stage.High;
                model.Logs = 1;
                model.PlateText = "Checking";
                model.IsNight = true;
                five.Left = 3;
                five.Tone = Tone.Red;
                five.ResetText = "1h";
                week.ResetBright = true;
                model.Weekly = null;
                view.InvalidateVisual();
                IsSamePicture(first, Render(view, Close), "after changing the model without Show");
                Check.Equal(ScreenState.Live, view.ShownState, "ShownState");
                Check.Equal(Stage.Low, view.ShownStage, "ShownStage");
            });
        }

        // ---- Size and shadow

        public static void SizeIsAlways160By120()
        {
            OnSta(delegate
            {
                Shot normal = Draw(ModelFor(Stage.Low), Close);
                foreach (double offered in new[] { 50.0, 160, 500, double.PositiveInfinity })
                {
                    CampfireView view = new CampfireView();
                    view.Show(ModelFor(Stage.Low));
                    string what = "offered " + offered.ToString(CultureInfo.InvariantCulture);
                    Size size = offered == 160 ? new Size(160, 120) : new Size(offered, offered);
                    view.Measure(size);
                    // WPF itself never lets an element ask for more than it is offered.
                    Check.Equal(new Size(Math.Min(160, size.Width), Math.Min(120, size.Height)), view.DesiredSize,
                        "desired size, " + what);
                    view.Arrange(new Rect(double.IsInfinity(offered) ? view.DesiredSize : size));
                    Check.Equal(new Size(160, 120), new Size(view.ActualWidth, view.ActualHeight), "actual size, " + what);
                    Check.Equal(new Size(160, 120), view.RenderSize, "render size, " + what);
                }

                CampfireView tight = new CampfireView();
                tight.Show(ModelFor(Stage.Low));
                Canvas canvas = Place(tight);
                tight.Measure(new Size(50, 50));
                tight.Arrange(new Rect(Margin, Margin, 50, 50));
                IsSamePicture(normal, Capture(canvas, Close), "arranged at 50 x 50: whole and not stretched");
            });
        }

        public static void ShadowIsSoftAndShort()
        {
            OnSta(delegate
            {
                Shot shot = Draw(ModelFor(Stage.Low), 1);
                Near(60, shot.At(80, 119).A, 8, "shadow alpha at 80, 119");
                Near(34, shot.At(80, 120).A, 8, "shadow alpha at 80, 120");
                Near(13, shot.At(80, 121).A, 8, "shadow alpha at 80, 121");
                for (int y = 124; y < 128; y++) Check.Equal(0, (int)shot.At(80, y).A, "shadow alpha at 80, " + y);
                Px p = shot.At(80, 119);
                Same(new Px(p.A, 0x0a1419), p, 10, "shadow colour");
            });
        }

        public static void LivePicturesStayInsideTheWindow()
        {
            OnSta(delegate
            {
                List<ScreenModel> models = AllStages.Select(s => ModelFor(s)).ToList();
                models.Add(Numbers(100, 100, 5, 7));
                foreach (ScreenModel model in models)
                {
                    foreach (double scale in new[] { 1, Close })
                    {
                        Shot shot = Draw(model, scale);
                        for (int i = 0; i < shot.Width * shot.Height; i++)
                        {
                            if (shot.Pixels[i * 4 + 3] == 0) continue;
                            // The nearest edge of the pixel, because it may straddle the limit.
                            double x = i % shot.Width / scale - Margin, y = i / shot.Width / scale - Margin;
                            double size = 1 / scale;
                            if (x + size <= -4 || x >= 164 || y + size <= -4 || y >= 124)
                                throw new Exception(model.Stage + " draws outside the window at " + shot.Place(i));
                        }
                    }
                }
            });
        }

        // ---- Pictures for tests/compare-campfire.ps1

        public static void SavePictures()
        {
            OnSta(delegate
            {
                string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "f06");
                Directory.CreateDirectory(folder);
                Dictionary<string, ScreenModel> ours = new Dictionary<string, ScreenModel>();
                ours["low"] = Numbers(84, 90, 4, 6);
                ours["medium"] = Numbers(45, 67, 3, 5);
                ours["high"] = Numbers(15, 40, 2, 3);
                ours["out"] = Numbers(0, 25, 1, 2);
                ours["week"] = Numbers(70, 0, 3, 4);
                ours["full"] = Numbers(100, 100, 5, 7);
                int[] week = { 0, 14, 28, 42, 57, 71, 85, 100 };
                for (int i = 0; i < week.Length; i++)
                {
                    ours["logs" + i] = Numbers(84, week[i], 4, 6);
                    Check.Equal(i, ours["logs" + i].Logs, "logs with " + week[i] + "% of the week left");
                }
                foreach (string name in new[] { "low", "medium", "high", "out", "week", "full" })
                    ours[name + "-night"] = AtNight(ours[name]);
                foreach (KeyValuePair<string, ScreenModel> pair in ours)
                {
                    Save(Draw(pair.Value, 1), Path.Combine(folder, "ours-" + pair.Key + "-1.png"));
                    Save(Draw(pair.Value, Close), Path.Combine(folder, "ours-" + pair.Key + "-2.45.png"));
                }

                foreach (string text in OneLine.Concat(TwoLines).Concat(new[] { "From Wed 12:00 PM" }))
                {
                    // "From ..." and "Reset due" come with numbers and a faded picture, the others without.
                    bool faded = text.StartsWith("From") || text.StartsWith("Reset");
                    ScreenModel model = faded ? Numbers(45, 67, 3, 5) : new ScreenModel();
                    if (faded) model.State = ScreenState.Faded;
                    model.PlateText = text;
                    string name = new string(text.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
                    Save(Draw(model, 2), Path.Combine(folder, "extra-" + name + ".png"));
                    if (text == "No internet") Save(Draw(AtNight(model), 2), Path.Combine(folder, "extra-" + name + "-night.png"));
                }
                ScreenModel signIn = new ScreenModel { State = ScreenState.SignIn, PlateText = "Sign in" };
                Save(Draw(signIn, 2), Path.Combine(folder, "extra-sign-in.png"));
                Save(Draw(AtNight(signIn), 2), Path.Combine(folder, "extra-sign-in-night.png"));
                ScreenModel numbers = Numbers(84, 90, 4, 6);
                numbers.State = ScreenState.Faded;
                Save(Draw(numbers, 2), Path.Combine(folder, "extra-faded.png"));
                Save(Draw(AtNight(numbers), 2), Path.Combine(folder, "extra-faded-night.png"));
            });
        }

        // ---- What part 3 of the brief says about each part

        private sealed class PartRule
        {
            public PartName Name;
            public string Stages;
            public double OriginX, OriginY, X, Y, Opacity;

            public bool In(Stage stage) { return Stages.Contains(stage.ToString()); }
        }

        private static PartRule Rule(PartName name, string stages, double ox, double oy, double x, double y, double opacity)
        {
            return new PartRule { Name = name, Stages = stages, OriginX = ox, OriginY = oy, X = x, Y = y, Opacity = opacity };
        }

        private static readonly PartRule[] PartRules =
        {
            Rule(PartName.Glow, "Low Medium High", 0, 0, 0, 0, 0.36),
            Rule(PartName.Ember1, "Exhausted", 0, 0, 0, 0, 1),
            Rule(PartName.Ember2, "Exhausted", 0, 0, 0, 0, 1),
            Rule(PartName.Flick, "Low Medium High", 1.22, 0, 0, 0, 1),
            Rule(PartName.Spark1, "Low Medium", 0, 0, 3, -16, 0.4),
            Rule(PartName.Spark2, "Low Medium", 0, 0, 1, -5, 1),
            Rule(PartName.Spark3, "Low Medium", 0, 0, 2, -10, 0.75),
            Rule(PartName.Smoke1, "Exhausted", 0, 0, 1.5, -8, 0.65),
            Rule(PartName.Smoke2, "Exhausted", 0, 0, 3, -17, 0.45),
            Rule(PartName.Smoke3, "Exhausted", 0, 0, 4.5, -26, 0.25),
            Rule(PartName.Hop, "Low", 14, 18, 0, 0, 1),
            Rule(PartName.EyesOpen, "Low", 0, 0, 0, 0, 1),
            Rule(PartName.EyesHappy, "Low", 0, 0, 0, 0, 0),
            Rule(PartName.Breathe, "Medium", 14, 18, 0, 0, 1),
            Rule(PartName.Blink, "Medium", 13.5, 5.5, 0, 0, 1),
            Rule(PartName.Shiver, "High", 0, 0, 0, 0, 1),
            Rule(PartName.Dart, "High", 0, 0, 0, 0, 1),
            Rule(PartName.Drip1, "High", 0, 0, 0, 0, 1),
            Rule(PartName.Drip2, "High", 0, 0, 0, 2, 1),
            Rule(PartName.Snooze, "Exhausted", 14, 18, 0, 0, 1),
            Rule(PartName.Bubble, "Exhausted", 11.9, 12.5, 0, 0, 0.75),
            Rule(PartName.Zz1, "Exhausted", 0, 0, 1, -2, 1),
            Rule(PartName.Zz2, "Exhausted", 0, 0, 4, -10, 0.8),
            Rule(PartName.Zz3, "Exhausted", 0, 0, 8, -19, 0.5)
        };

        // ---- Models

        private static LimitView Limit(int left, Tone tone, string resetText, bool bright)
        {
            return new LimitView { Left = left, Tone = tone, ResetText = resetText, ResetBright = bright };
        }

        // The four pictures of the design, live. A new model every time.
        internal static ScreenModel ModelFor(Stage stage)
        {
            ScreenModel model = new ScreenModel { State = ScreenState.Live, Stage = stage };
            switch (stage)
            {
                case Stage.Low:
                    model.Logs = 7;
                    model.FiveHour = Limit(84, Tone.White, "4h", false);
                    model.Weekly = Limit(90, Tone.White, "6d", false);
                    break;
                case Stage.Medium:
                    model.Logs = 5;
                    model.FiveHour = Limit(45, Tone.White, "3h", false);
                    model.Weekly = Limit(67, Tone.White, "5d", false);
                    break;
                case Stage.High:
                    model.Logs = 3;
                    model.FiveHour = Limit(15, Tone.Amber, "2h", false);
                    model.Weekly = Limit(40, Tone.White, "3d", false);
                    break;
                default:
                    model.Logs = 2;
                    model.FiveHour = Limit(0, Tone.Red, "1h", true);
                    model.Weekly = Limit(25, Tone.Amber, "2d", false);
                    break;
            }
            return model;
        }

        // Any live numbers, with the look F03 gives them.
        internal static ScreenModel Numbers(int five, int week, int hours, int days)
        {
            return new ScreenModel
            {
                State = ScreenState.Live,
                Stage = LookRules.StageFor(five, week),
                Logs = LookRules.Logs(week),
                FiveHour = Limit(five, LookRules.ToneFor(five), hours + "h", five == 0),
                Weekly = Limit(week, LookRules.ToneFor(week), days + "d", week == 0)
            };
        }

        internal static ScreenModel Copy(ScreenModel m)
        {
            return new ScreenModel
            {
                State = m.State, Stage = m.Stage, Logs = m.Logs, FiveHour = m.FiveHour, Weekly = m.Weekly,
                PlateText = m.PlateText, IsNight = m.IsNight, Message = m.Message, HoverText = m.HoverText,
                RingLeft = m.RingLeft, RingTone = m.RingTone
            };
        }

        internal static ScreenModel AtNight(ScreenModel m)
        {
            ScreenModel night = Copy(m);
            night.IsNight = true;
            return night;
        }

        private static string Describe(ScreenModel m)
        {
            return string.Join("|", m.State, m.Stage, m.Logs, Describe(m.FiveHour), Describe(m.Weekly),
                m.PlateText ?? "null", m.IsNight, m.Message, m.HoverText, m.RingLeft, m.RingTone);
        }

        private static string Describe(LimitView v)
        {
            return string.Join(",", v.Left, v.Tone, v.ResetText, v.ResetBright);
        }

        // ---- Drawing

        // WPF needs an STA thread. A new one each time, so no test can disturb another.
        internal static void OnSta(Action work)
        {
            Exception problem = null;
            Thread thread = new Thread(delegate()
            {
                try { work(); }
                catch (Exception e) { problem = e; }
                finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (problem != null) throw new Exception(problem.Message, problem);
        }

        internal static Shot Draw(ScreenModel model, double scale)
        {
            CampfireView view = new CampfireView();
            view.Show(model);
            return Render(view, scale);
        }

        // Only what is written on the plate, at scale 4: every pixel that an empty plate shows too is made clear.
        // The ground beside the plate is as light as the letters.
        private static Shot DrawOnPlate(ScreenModel model)
        {
            ScreenModel empty = Copy(model);
            empty.PlateText = "";
            Shot shot = Draw(model, 4), without = Draw(empty, 4);
            for (int i = 0; i < shot.Pixels.Length; i += 4)
            {
                bool same = true;
                for (int c = 0; c < 4; c++) same &= shot.Pixels[i + c] == without.Pixels[i + c];
                if (same) for (int c = 0; c < 4; c++) shot.Pixels[i + c] = 0;
            }
            return shot;
        }

        internal static Shot Render(CampfireView view, double scale)
        {
            Canvas canvas = VisualTreeHelper.GetParent(view) as Canvas;
            return Capture(canvas ?? Place(view), scale);
        }

        private static Canvas Place(CampfireView view)
        {
            Canvas canvas = new Canvas();
            Canvas.SetLeft(view, Margin);
            Canvas.SetTop(view, Margin);
            canvas.Children.Add(view);
            Size size = new Size(160 + 2 * Margin, 120 + 2 * Margin);
            canvas.Measure(size);
            canvas.Arrange(new Rect(size));
            canvas.UpdateLayout();
            return canvas;
        }

        private static Shot Capture(Canvas canvas, double scale)
        {
            int width = (int)Math.Ceiling(176 * scale), height = (int)Math.Ceiling(136 * scale);
            RenderTargetBitmap bitmap = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(canvas);
            Shot shot = new Shot { Width = width, Height = height, Scale = scale, Pixels = new byte[width * height * 4] };
            bitmap.CopyPixels(shot.Pixels, width * 4, 0);
            return shot;
        }

        private static void Save(Shot shot, string file)
        {
            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(shot.Width, shot.Height, 96, 96,
                PixelFormats.Pbgra32, null, shot.Pixels, shot.Width * 4)));
            using (FileStream stream = File.Create(file)) encoder.Save(stream);
        }

        // One pixel, not premultiplied.
        internal struct Px
        {
            public readonly byte A, R, G, B;

            public Px(byte a, byte r, byte g, byte b) { A = a; R = r; G = g; B = b; }

            public Px(byte a, uint rgb) : this(a, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb) { }

            public uint Rgb { get { return (uint)(R << 16 | G << 8 | B); } }

            public bool IsNear(uint rgb, int tolerance)
            {
                return Math.Abs(R - (int)(rgb >> 16 & 255)) <= tolerance && Math.Abs(G - (int)(rgb >> 8 & 255)) <= tolerance
                    && Math.Abs(B - (int)(rgb & 255)) <= tolerance;
            }

            public override string ToString() { return "#" + Rgb.ToString("x6") + " with alpha " + A; }
        }

        internal sealed class Shot
        {
            public int Width, Height;
            public double Scale;
            public byte[] Pixels;                     // premultiplied, blue first

            public Px At(double x, double y)
            {
                return Pixel((int)Math.Floor((Margin + y) * Scale) * Width + (int)Math.Floor((Margin + x) * Scale));
            }

            public Px Pixel(int index)
            {
                int i = index * 4, a = Pixels[i + 3];
                if (a == 0) return new Px();
                return new Px((byte)a, Full(Pixels[i + 2], a), Full(Pixels[i + 1], a), Full(Pixels[i], a));
            }

            private static byte Full(int value, int alpha) { return (byte)Math.Min(255, (value * 255 + alpha / 2) / alpha); }

            // Every pixel that lies completely inside the area.
            public void Each(Rect area, Action<Px, int> look)
            {
                const double noise = 1e-6;
                int left = (int)Math.Ceiling((Margin + area.Left) * Scale - noise);
                int right = (int)Math.Floor((Margin + area.Right) * Scale + noise);
                int top = (int)Math.Ceiling((Margin + area.Top) * Scale - noise);
                int bottom = (int)Math.Floor((Margin + area.Bottom) * Scale + noise);
                for (int y = Math.Max(0, top); y < Math.Min(Height, bottom); y++)
                    for (int x = Math.Max(0, left); x < Math.Min(Width, right); x++)
                        look(Pixel(y * Width + x), y * Width + x);
            }

            public double X(int index) { return index % Width / Scale - Margin; }

            public double Y(int index) { return index / Width / Scale - Margin; }

            public string Place(int index)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0:0.0}, {1:0.0}", X(index), Y(index));
            }
        }

        // ---- Looking at pictures

        private static double Number(string text) { return double.Parse(text, CultureInfo.InvariantCulture); }

        internal static void Near(double expected, double actual, double within, string what)
        {
            if (!(Math.Abs(expected - actual) <= within))
                throw new Exception(string.Format(CultureInfo.InvariantCulture,
                    "{0}: expected {1:0.###} within {2}, got {3:0.###}", what, expected, within, actual));
        }

        internal static void Same(Px expected, Px actual, int within, string what)
        {
            Check.True(Math.Abs(expected.A - actual.A) <= within && actual.IsNear(expected.Rgb, within),
                what + ": expected " + expected + ", got " + actual);
        }

        // Solid, or the plate, which is a little see-through.
        internal static void IsColour(Shot shot, double x, double y, uint rgb, string what)
        {
            Px p = shot.At(x, y);
            int alpha = rgb == Plate ? 226 : 255;
            Check.True(Math.Abs(p.A - alpha) <= 3 && p.IsNear(rgb, 3), string.Format(CultureInfo.InvariantCulture,
                "{0} at {1}, {2}: expected #{3:x6}, got {4}", what, x, y, rgb, p));
        }

        // A see-through colour on a solid one.
        internal static uint Over(uint top, double opacity, uint below)
        {
            uint result = 0;
            for (int shift = 16; shift >= 0; shift -= 8)
                result = result << 8 | (uint)Math.Round((top >> shift & 255) * opacity + (below >> shift & 255) * (1 - opacity));
            return result;
        }

        // The empty plate by day, on earth, on grass, on nothing, or on the edge between two of them.
        private static bool IsPlateOnGround(Px p)
        {
            for (double part = 0; part <= 1; part += 0.05)
            {
                if (p.A >= 252 && p.IsNear(Over(Plate, 0.82, Over(Grass, part, Soil)), 5)) return true;
                // Beside the grass, the plate lies on its own shadow, which covers about 37%.
                double behind = part + 0.37 * (1 - part), alpha = 0.82 + 0.18 * behind;
                uint ground = Over(Grass, part / behind, 0x0a1419);
                if (Math.Abs(p.A - 255 * alpha) <= 8 && p.IsNear(Over(Plate, 0.82 / alpha, ground), 5)) return true;
            }
            return false;
        }

        // Pairs of x and y.
        private static void AreBody(Shot shot, string what, params double[] points)
        {
            for (int i = 0; i < points.Length; i += 2) IsColour(shot, points[i], points[i + 1], Body, what + ", hand");
        }

        // A soft shadow may still reach there.
        private static void IsClear(Shot shot, double x, double y, string what)
        {
            Px p = shot.At(x, y);
            Check.True(p.A < 20, string.Format(CultureInfo.InvariantCulture,
                "{0} at {1}, {2}: expected clear, got {3}", what, x, y, p));
        }

        private static void IsLog(Shot shot, int log, bool there, string what)
        {
            Px p = shot.At(LogPoints[log, 0], LogPoints[log, 1]);
            Check.True((p.A > 250 && p.IsNear(Log, 3)) == there,
                what + ": log " + (log + 1) + (there ? " is missing, got " : " should not be there, got ") + p);
        }

        private static int Count(Shot shot, Rect area, uint rgb)
        {
            int count = 0;
            shot.Each(area, delegate(Px p, int i) { if (p.A > 100 && p.IsNear(rgb, 3)) count++; });
            return count;
        }

        private static void HasNoFlame(Shot shot, string what)
        {
            Rect scene = new Rect(-Margin, -Margin, 176, 96);
            Check.Equal(0, Count(shot, scene, Flame), what + ": pixels of the outer flame");
            Check.Equal(0, Count(shot, scene, InnerFlame), what + ": pixels of the inner flame");
        }

        private static double FlameTop(Shot shot)
        {
            return Bounds(shot, new Rect(30, -Margin, 65, 96),
                delegate(Px p) { return p.A > 250 && p.IsNear(Flame, 3); }, "outer flame").Top;
        }

        // The highest pixel of a colour in one column.
        private static double Top(Shot shot, double x, uint rgb)
        {
            return Bounds(shot, new Rect(x, -Margin, 2 / shot.Scale, 96),
                delegate(Px p) { return p.A > 250 && p.IsNear(rgb, 3); }, "column " + x).Top;
        }

        private static Rect Bounds(Shot shot, Rect area, Func<Px, bool> wanted, string what)
        {
            Rect found = Rect.Empty;
            double size = 1 / shot.Scale;
            shot.Each(area, delegate(Px p, int i)
            {
                if (wanted(p)) found.Union(new Rect(shot.X(i), shot.Y(i), size, size));
            });
            Check.True(!found.IsEmpty, what + ": nothing found");
            return found;
        }

        private static bool IsLight(Px p) { return p.A > 100 && p.G > 110; }

        private static int LightPixels(Shot shot, Rect area)
        {
            int count = 0;
            shot.Each(area, delegate(Px p, int i) { if (IsLight(p)) count++; });
            return count;
        }

        private static Rect Light(Shot shot, Rect area, string what) { return Bounds(shot, area, IsLight, what); }

        private static double Middle(Rect r) { return r.X + r.Width / 2; }

        private static void HasOnlyTone(Shot shot, Tone tone, double left, double right, string what)
        {
            Rect area = new Rect(left, 91, right - left, 12);
            foreach (Tone other in Enum.GetValues(typeof(Tone)))
            {
                int count = Count(shot, area, ToneColours[(int)other]);
                if (other == tone) Check.True(count > 20, what + ": no pixels in " + other);
                else Check.Equal(0, count, what + ": pixels in " + other);
            }
        }

        private static void IsBrightReset(Shot shot, double x, bool bright, string what)
        {
            Rect icon = new Rect(x - 12.5, 104, 9, 12), time = new Rect(x - 2, 104, 26, 12);
            foreach (Rect area in new[] { icon, time })
            {
                string part = what + (area == icon ? ", hourglass" : ", time");
                Px best = new Px();
                shot.Each(area, delegate(Px p, int i) { if (p.G > best.G) best = p; });
                uint expected = bright ? White : 0xb4c2c7;
                Check.True(best.IsNear(expected, 3), part + ": expected #" + expected.ToString("x6") + ", got " + best);
            }
        }

        // Light pixels exist, and only well inside the plate. Looks below and beside the plate too.
        private static Rect FitsPlate(Shot shot, string what)
        {
            Rect found = Light(shot, new Rect(-Margin, 89, 176, 39), what);
            Check.True(found.Left >= 24 && found.Right <= 136 && found.Top >= 91 && found.Bottom <= 117,
                what + " leaves the plate: it covers " + found.ToString(CultureInfo.InvariantCulture));
            return found;
        }

        // Draws a PlateText, checks that it fits, and returns the area of each line.
        private static List<Rect> Lines(string text)
        {
            Shot shot = DrawOnPlate(new ScreenModel { PlateText = text });
            Rect all = FitsPlate(shot, "<" + text + ">");
            List<Rect> lines = new List<Rect>();
            Rect line = Rect.Empty;
            for (double y = all.Top; y < all.Bottom + 0.5; y += 1 / shot.Scale)
            {
                Rect row = new Rect(24, y, 112, 1 / shot.Scale);
                if (LightPixels(shot, row) > 0) line.Union(Light(shot, row, text));
                else if (!line.IsEmpty)
                {
                    lines.Add(line);
                    line = Rect.Empty;
                }
            }
            return lines;
        }

        private static void LooksAsleep(Shot shot, string what)
        {
            HasNoFlame(shot, what);
            for (int i = 0; i < 7; i++) IsLog(shot, i, false, what);
            IsColour(shot, 124, 63, AsleepBody, what + ", sleeping mascot");
            IsColour(shot, 62, 76, 0xe0572f, what + ", ember");
        }

        private static void IsWithoutNumbers(ScreenModel model, Shot expected, string what)
        {
            CampfireView view = new CampfireView();
            view.Show(model);
            Check.Equal(Stage.Exhausted, view.ShownStage, what + ": ShownStage");
            Check.Equal(model.State, view.ShownState, what + ": ShownState");
            IsSamePicture(expected, Render(view, Close), what);
        }

        private static void IsEvenPlate(Shot shot, string what)
        {
            // Not exactly even: the shadow under the plate is a little weaker near its edges, also in the design.
            foreach (Rect area in new[] { new Rect(33, 91, 94, 26), new Rect(24, 100, 112, 8) })
                shot.Each(area, delegate(Px p, int i)
                {
                    if (!IsPlateOnGround(p))
                        throw new Exception(what + ": the plate is not empty, " + p + " at " + shot.Place(i));
                });
        }

        private static int FirstDifference(Shot a, Shot b)
        {
            Check.Equal(a.Pixels.Length, b.Pixels.Length, "size of the pictures");
            for (int i = 0; i < a.Pixels.Length; i++) if (a.Pixels[i] != b.Pixels[i]) return i / 4;
            return -1;
        }

        internal static void IsSamePicture(Shot expected, Shot actual, string what)
        {
            int i = FirstDifference(expected, actual);
            if (i >= 0)
                throw new Exception(what + ": the pictures differ at " + expected.Place(i) + ": " + expected.Pixel(i)
                    + " and " + actual.Pixel(i));
        }

        internal static void IsOtherPicture(Shot expected, Shot actual, string what)
        {
            Check.True(FirstDifference(expected, actual) >= 0, what + ": the picture didn't change");
        }

        // WCAG contrast of two see-through colours on a wallpaper.
        private static double Contrast(Px a, Px b, uint wall)
        {
            double x = Luminance(a, wall), y = Luminance(b, wall);
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }

        private static double Luminance(Px p, uint wall)
        {
            double a = p.A / 255.0;
            return 0.2126 * Linear(p.R * a + (wall >> 16 & 255) * (1 - a))
                + 0.7152 * Linear(p.G * a + (wall >> 8 & 255) * (1 - a))
                + 0.0722 * Linear(p.B * a + (wall & 255) * (1 - a));
        }

        private static double Linear(double value)
        {
            double c = value / 255;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        // ---- Parts

        internal static void IsMatrix(Matrix expected, Matrix actual, string what)
        {
            const double noise = 1e-9;
            Check.True(Math.Abs(expected.M11 - actual.M11) < noise && Math.Abs(expected.M12 - actual.M12) < noise
                && Math.Abs(expected.M21 - actual.M21) < noise && Math.Abs(expected.M22 - actual.M22) < noise
                && Math.Abs(expected.OffsetX - actual.OffsetX) < noise && Math.Abs(expected.OffsetY - actual.OffsetY) < noise,
                what + ": expected matrix " + expected.ToString(CultureInfo.InvariantCulture)
                + ", got " + actual.ToString(CultureInfo.InvariantCulture));
        }

        private static void IsStill(CampfirePart part, PartRule rule, string what)
        {
            IsMatrix(new Matrix(1, 0, 0, 1, rule.X, rule.Y), part.Matrix, rule.Name + ", " + what);
            Near(rule.Opacity, part.Opacity, 1e-9, rule.Name + " opacity, " + what);
        }

        private static void ShowsPartsOf(CampfireView view, Stage stage, string what)
        {
            foreach (PartRule rule in PartRules)
                Check.Equal(rule.In(stage), view.Part(rule.Name).IsShown, what + ": " + rule.Name + ".IsShown");
        }
    }
}
