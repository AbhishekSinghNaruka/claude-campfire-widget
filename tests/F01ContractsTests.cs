using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;

namespace Campfire.Tests
{
    /// <summary>F01: the shared types match section 5 of docs/PLAN.md. All data is made up.</summary>
    public static class F01ContractsTests
    {
        // ---- Enums: the listed names, in order, numbered from 0

        public static void CheckOutcomeValues()
        {
            EnumIs(typeof(CheckOutcome), "Ok", "NoLimits", "Failed", "TimedOut", "SignInEnded",
                "ClaudeMissing", "ClaudeTooOld", "ReportChanged");
        }

        public static void StageValues() { EnumIs(typeof(Stage), "Low", "Medium", "High", "Exhausted"); }

        public static void ToneValues() { EnumIs(typeof(Tone), "White", "Amber", "Red"); }

        public static void ScreenStateValues() { EnumIs(typeof(ScreenState), "Live", "Faded", "SignIn", "Error"); }

        // ---- Classes: public, sealed, the listed fields and nothing else

        public static void LimitShape()
        {
            ShapeIs(typeof(Limit), "Name", typeof(string), "UsedPercent", typeof(double),
                "ResetsAtUtc", typeof(DateTime?));
        }

        public static void ReadingShape()
        {
            ShapeIs(typeof(Reading), "TakenAtUtc", typeof(DateTime), "FiveHour", typeof(Limit),
                "Weekly", typeof(Limit), "ModelWeekly", typeof(List<Limit>), "SignInEndsUtc", typeof(DateTime?));
        }

        public static void CheckResultShape()
        {
            ShapeIs(typeof(CheckResult), "Outcome", typeof(CheckOutcome), "Reading", typeof(Reading));
        }

        public static void ForecastMemoryShape()
        {
            ShapeIs(typeof(ForecastMemory), "StartUtc", typeof(DateTime), "UsedAtStart", typeof(double),
                "ResetsAtUtc", typeof(DateTime?), "LastUsed", typeof(double));
        }

        public static void LimitViewShape()
        {
            ShapeIs(typeof(LimitView), "Left", typeof(int), "Tone", typeof(Tone),
                "ResetText", typeof(string), "ResetBright", typeof(bool));
        }

        public static void ScreenModelShape()
        {
            ShapeIs(typeof(ScreenModel), "State", typeof(ScreenState), "Stage", typeof(Stage), "Logs", typeof(int),
                "FiveHour", typeof(LimitView), "Weekly", typeof(LimitView), "PlateText", typeof(string),
                "IsNight", typeof(bool), "Message", typeof(string), "HoverText", typeof(string), "RingLeft", typeof(int),
                "RingTone", typeof(Tone));
        }

        public static void SettingsShape()
        {
            ShapeIs(typeof(Settings), "Places", typeof(Dictionary<string, Point>), "Animation", typeof(bool),
                "AlwaysOnTop", typeof(bool), "CheckStartsWindow", typeof(bool?),
                "Scene", typeof(string), "SceneHours", typeof(int), "SceneChangedUtc", typeof(DateTime?),
                "ScenesLeftOut", typeof(List<string>));
        }

        // ---- Defaults: a forgotten value shows as an error, never as a live number

        public static void LimitDefaults()
        {
            Limit x = new Limit();
            Check.Equal(null, x.Name, "Name");
            Check.Equal(0.0, x.UsedPercent, "UsedPercent");
            Check.Equal(null, x.ResetsAtUtc, "ResetsAtUtc");
        }

        public static void ReadingDefaults()
        {
            Reading x = new Reading();
            Check.Equal(default(DateTime), x.TakenAtUtc, "TakenAtUtc");
            Check.Equal(null, x.FiveHour, "FiveHour");
            Check.Equal(null, x.Weekly, "Weekly");
            Check.True(x.ModelWeekly != null, "ModelWeekly is null");
            Check.Equal(0, x.ModelWeekly.Count, "ModelWeekly.Count");
            Check.Equal(null, x.SignInEndsUtc, "SignInEndsUtc");
        }

        public static void NewCheckResultIsNotOkAndHasNoReading()
        {
            CheckResult x = new CheckResult();
            Check.True(x.Outcome != CheckOutcome.Ok, "a new result is Ok");
            Check.Equal(CheckOutcome.Failed, x.Outcome, "Outcome");
            Check.Equal(null, x.Reading, "Reading");
        }

        public static void ForecastMemoryDefaults()
        {
            ForecastMemory x = new ForecastMemory();
            Check.Equal(default(DateTime), x.StartUtc, "StartUtc");
            Check.Equal(0.0, x.UsedAtStart, "UsedAtStart");
            Check.Equal(null, x.ResetsAtUtc, "ResetsAtUtc");
            Check.Equal(0.0, x.LastUsed, "LastUsed");
        }

        public static void LimitViewDefaults()
        {
            LimitView x = new LimitView();
            Check.Equal(0, x.Left, "Left");
            Check.Equal(Tone.White, x.Tone, "Tone");
            Check.Equal("", x.ResetText, "ResetText");
            Check.Equal(false, x.ResetBright, "ResetBright");
        }

        public static void NewScreenModelIsNotLive()
        {
            ScreenModel x = new ScreenModel();
            Check.True(x.State != ScreenState.Live, "a new model is Live");
            Check.Equal(ScreenState.Error, x.State, "State");
        }

        public static void ScreenModelDefaults()
        {
            ScreenModel x = new ScreenModel();
            Check.Equal(Stage.Low, x.Stage, "Stage");
            Check.Equal(0, x.Logs, "Logs");
            Check.Equal(null, x.FiveHour, "FiveHour");
            Check.Equal(null, x.Weekly, "Weekly");
            Check.Equal(null, x.PlateText, "PlateText");
            Check.Equal(false, x.IsNight, "IsNight");
            Check.Equal("", x.Message, "Message");
            Check.Equal("", x.HoverText, "HoverText");
            Check.Equal(0, x.RingLeft, "RingLeft");
            Check.Equal(Tone.White, x.RingTone, "RingTone");
        }

        public static void SettingsDefaults()
        {
            Settings x = new Settings();
            Check.True(x.Places != null, "Places is null");
            Check.Equal(0, x.Places.Count, "Places.Count");
            Check.Equal(true, x.Animation, "Animation");
            Check.Equal(false, x.AlwaysOnTop, "AlwaysOnTop");
            Check.Equal(null, x.CheckStartsWindow, "CheckStartsWindow");
        }

        // ---- Collections

        public static void ModelWeeklyIsNotShared()
        {
            Reading a = new Reading(), b = new Reading();
            Limit limit = new Limit();
            a.ModelWeekly.Add(limit);
            Check.Equal(1, a.ModelWeekly.Count, "count after adding");
            Check.True(object.ReferenceEquals(limit, a.ModelWeekly[0]), "the added limit is not kept");
            Check.Equal(0, b.ModelWeekly.Count, "the other reading's count");
        }

        public static void PlacesAreNotShared()
        {
            Settings a = new Settings(), b = new Settings();
            a.Places.Add("laptop only", new Point(10, 20));
            Check.Equal(1, a.Places.Count, "count after adding");
            Check.Equal(0, b.Places.Count, "the other settings' count");
        }

        public static void PlacesKeepNegativeCoordinates()
        {
            Settings x = new Settings();
            x.Places["laptop plus monitor"] = new Point(-2560, -360);
            Point p = x.Places["laptop plus monitor"];
            Check.Equal(-2560.0, p.X, "X");
            Check.Equal(-360.0, p.Y, "Y");
        }

        // ---- Times stay UTC

        public static void LimitKeepsUtcTime()
        {
            Limit x = new Limit();
            x.ResetsAtUtc = Utc(15);
            SameUtc(Utc(15), x.ResetsAtUtc, "Limit.ResetsAtUtc");
        }

        public static void ReadingKeepsUtcTimes()
        {
            Reading x = new Reading();
            x.TakenAtUtc = Utc(10);
            x.SignInEndsUtc = Utc(11);
            SameUtc(Utc(10), x.TakenAtUtc, "TakenAtUtc");
            SameUtc(Utc(11), x.SignInEndsUtc, "SignInEndsUtc");
        }

        public static void ForecastMemoryKeepsUtcTimes()
        {
            ForecastMemory x = new ForecastMemory();
            x.StartUtc = Utc(9);
            x.ResetsAtUtc = Utc(14);
            SameUtc(Utc(9), x.StartUtc, "StartUtc");
            SameUtc(Utc(14), x.ResetsAtUtc, "ForecastMemory.ResetsAtUtc");
        }

        // ---- Values that may be unknown

        public static void OptionalTimesCanBeSetAndCleared()
        {
            Limit limit = new Limit();
            Reading reading = new Reading();
            ForecastMemory memory = new ForecastMemory();
            limit.ResetsAtUtc = Utc(1);
            reading.SignInEndsUtc = Utc(2);
            memory.ResetsAtUtc = Utc(3);
            Check.True(limit.ResetsAtUtc.HasValue && reading.SignInEndsUtc.HasValue && memory.ResetsAtUtc.HasValue,
                "a time was not kept");
            limit.ResetsAtUtc = null;
            reading.SignInEndsUtc = null;
            memory.ResetsAtUtc = null;
            Check.Equal(null, limit.ResetsAtUtc, "Limit.ResetsAtUtc");
            Check.Equal(null, reading.SignInEndsUtc, "SignInEndsUtc");
            Check.Equal(null, memory.ResetsAtUtc, "ForecastMemory.ResetsAtUtc");
        }

        public static void CheckStartsWindowHasThreeStates()
        {
            Settings x = new Settings();
            x.CheckStartsWindow = true;
            Check.Equal<bool?>(true, x.CheckStartsWindow, "set to true");
            x.CheckStartsWindow = false;
            Check.Equal<bool?>(false, x.CheckStartsWindow, "set to false");
            x.CheckStartsWindow = null;
            Check.Equal<bool?>(null, x.CheckStartsWindow, "set to null");
        }

        // ---- Helpers

        private static DateTime Utc(int hour)
        {
            return new DateTime(2030, 1, 1, hour, 30, 15, DateTimeKind.Utc);
        }

        private static void SameUtc(DateTime expected, DateTime? actual, string what)
        {
            Check.True(actual.HasValue, what + " is null");
            Check.Equal(expected, actual.Value, what);
            Check.Equal(DateTimeKind.Utc, actual.Value.Kind, what + " kind");
        }

        private static void EnumIs(Type type, params string[] names)
        {
            Check.True(type.IsPublic, type.Name + " is not public");
            Check.Equal(string.Join(", ", names), string.Join(", ", Enum.GetNames(type)), type.Name + " names");
            for (int i = 0; i < names.Length; i++)
                Check.Equal(i, Convert.ToInt32(Enum.Parse(type, names[i])), type.Name + "." + names[i]);
        }

        // namesAndTypes alternates a field's name and its type.
        private static void ShapeIs(Type type, params object[] namesAndTypes)
        {
            Check.True(type.IsClass && type.IsPublic && type.IsSealed && !type.IsAbstract,
                type.Name + " is not a public sealed class");

            const BindingFlags own = BindingFlags.Public | BindingFlags.DeclaredOnly;
            const BindingFlags all = own | BindingFlags.Instance | BindingFlags.Static;

            FieldInfo[] fields = type.GetFields(own | BindingFlags.Instance);
            for (int i = 0; i < namesAndTypes.Length; i += 2)
            {
                string name = (string)namesAndTypes[i];
                FieldInfo field = Array.Find(fields, f => f.Name == name);
                Check.True(field != null, type.Name + " has no field " + name);
                Check.Equal((Type)namesAndTypes[i + 1], field.FieldType, type.Name + "." + name + " type");
                Check.True(!field.IsInitOnly, type.Name + "." + name + " is read-only");
            }
            Check.Equal(namesAndTypes.Length / 2, fields.Length, type.Name + " field count");
            Check.Equal(0, type.GetFields(own | BindingFlags.Static).Length, type.Name + " static fields");
            Check.Equal(0, type.GetProperties(all).Length, type.Name + " properties");
            Check.Equal(0, type.GetMethods(all).Length, type.Name + " methods");
        }
    }
}
