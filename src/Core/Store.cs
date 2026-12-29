// Saves and loads the settings, the last reading and the error log, in one folder and nowhere else
// (SPEC.md section 7). Nothing on disk makes it throw: the widget carries on without saving.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;

namespace Campfire
{
    public sealed class LastData
    {
        public Reading Reading;
        public ForecastMemory Five;
        public ForecastMemory Week;
    }

    public sealed class Store
    {
        private const int MaxBytes = 1024 * 1024;
        private const string TickTime = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";
        private const string LogTime = "yyyy-MM-dd'T'HH:mm:ss'Z'";

        private readonly string folder;
        private readonly object gate = new object();   // the screen and the check can call at once
        private bool settingsHeld;   // the last load could not open the file, so saving would lose it

        public static string DefaultFolder
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ClaudeCampfire");
            }
        }

        public Store(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) throw new ArgumentException("A folder is needed.", "folder");
            this.folder = folder;
        }

        // ---- Settings ----

        public Settings LoadSettings()
        {
            var settings = new Settings();
            Dictionary<string, object> data;
            lock (gate)
            {
                try
                {
                    data = Parse(ReadText("settings.json"));
                    settingsHeld = false;
                }
                catch (Exception error)
                {
                    data = null;
                    settingsHeld = !IsMissing(error);
                }
            }

            var places = Field(data, "Places") as Dictionary<string, object>;
            if (places != null)
            {
                foreach (KeyValuePair<string, object> place in places)
                {
                    var point = place.Value as Dictionary<string, object>;
                    double? x = Coordinate(Field(point, "X"));
                    double? y = Coordinate(Field(point, "Y"));
                    if (!string.IsNullOrWhiteSpace(place.Key) && x != null && y != null)
                        settings.Places[place.Key] = new Point(x.Value, y.Value);
                }
            }

            object value = Field(data, "Animation");
            if (value is bool) settings.Animation = (bool)value;
            value = Field(data, "AlwaysOnTop");
            if (value is bool) settings.AlwaysOnTop = (bool)value;
            value = Field(data, "CheckStartsWindow");
            if (value is bool) settings.CheckStartsWindow = (bool)value;
            settings.Scene = Field(data, "Scene") as string;
            value = Field(data, "SceneHours");
            if (value is int && (int)value >= 0 && (int)value <= SceneTimer.MaxHours) settings.SceneHours = (int)value;
            // Years from 2100 are refused. A nearer time that is still ahead is for SceneTimer: the clock was set back.
            settings.SceneChangedUtc = Time(Field(data, "SceneChangedUtc"));
            // Which ids are known, and what if all are left out, is for SceneTimer.
            var leftOut = Field(data, "ScenesLeftOut") as IList;
            if (leftOut != null)
            {
                foreach (object item in leftOut)
                {
                    var id = item as string;
                    if (id != null) settings.ScenesLeftOut.Add(id);
                }
            }
            return settings;
        }

        public bool SaveSettings(Settings settings)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            var places = new Dictionary<string, object>();
            try
            {
                foreach (KeyValuePair<string, Point> place in settings.Places ?? new Dictionary<string, Point>())
                {
                    // A number that is not finite would make the whole file unreadable.
                    if (string.IsNullOrWhiteSpace(place.Key) || !InRange(place.Value.X) || !InRange(place.Value.Y)) continue;
                    places[place.Key] = new Dictionary<string, object> { { "X", place.Value.X }, { "Y", place.Value.Y } };
                }
            }
            catch (InvalidOperationException) { return false; }   // Places changed by another thread
            lock (gate)
            {
                return !settingsHeld && SaveJson("settings.json", new Dictionary<string, object>
                {
                    { "Places", places },
                    { "Animation", settings.Animation },
                    { "AlwaysOnTop", settings.AlwaysOnTop },
                    { "CheckStartsWindow", settings.CheckStartsWindow },
                    { "Scene", settings.Scene },
                    { "SceneHours", settings.SceneHours },
                    { "SceneChangedUtc", TimeText(settings.SceneChangedUtc) },
                    { "ScenesLeftOut", settings.ScenesLeftOut ?? new List<string>() }
                });
            }
        }

        private static double? Coordinate(object value)
        {
            if (!(value is int || value is long || value is decimal || value is double)) return null;
            double number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            return InRange(number) ? number : (double?)null;
        }

        private static bool InRange(double number)
        {
            return number >= -100000 && number <= 100000;   // false for "not a number" too
        }

        // ---- Last reading: strict, because a wrong number must never look live ----

        public LastData LoadLast(DateTime nowUtc)
        {
            Dictionary<string, object> data = LoadJson("last.json");
            DateTime? taken = Time(Field(data, "TakenAtUtc"));
            if (taken == null || taken.Value - nowUtc > TimeSpan.FromMinutes(1)) return null;

            Limit weekly = ReadLimit(Field(data, "Weekly"));
            if (weekly == null || !data.ContainsKey("FiveHour")) return null;
            // Saved as null when there is no 5-hour window. Anything else must be readable.
            Limit five = ReadLimit(data["FiveHour"]);
            if (five == null && data["FiveHour"] != null) return null;

            var reading = new Reading
            {
                TakenAtUtc = taken.Value,
                FiveHour = five,
                Weekly = weekly,
                SignInEndsUtc = Time(Field(data, "SignInEndsUtc"))
            };
            var models = Field(data, "ModelWeekly") as IList;
            if (models != null)
            {
                foreach (object item in models)
                {
                    Limit limit = ReadLimit(item);
                    if (limit != null) reading.ModelWeekly.Add(limit);
                }
            }
            return new LastData
            {
                Reading = reading,
                Five = ReadMemory(Field(data, "Five")),
                Week = ReadMemory(Field(data, "Week"))
            };
        }

        public bool SaveLast(LastData last)
        {
            if (last == null) throw new ArgumentNullException("last");
            Reading reading = last.Reading;
            if (reading == null || reading.Weekly == null)
                throw new ArgumentException("A reading with a weekly limit is needed.", "last");
            // LoadLast would refuse these, so keep the good file that is there.
            if (!Usable(reading.Weekly.UsedPercent)
                || (reading.FiveHour != null && !Usable(reading.FiveHour.UsedPercent))) return false;

            var models = new List<object>();
            if (reading.ModelWeekly != null)
            {
                foreach (Limit limit in reading.ModelWeekly)
                    if (limit != null) models.Add(LimitData(limit));
            }
            return SaveJson("last.json", new Dictionary<string, object>
            {
                { "TakenAtUtc", TimeText(reading.TakenAtUtc) },
                { "FiveHour", LimitData(reading.FiveHour) },
                { "Weekly", LimitData(reading.Weekly) },
                { "ModelWeekly", models },
                { "SignInEndsUtc", TimeText(reading.SignInEndsUtc) },
                { "Five", MemoryData(last.Five) },
                { "Week", MemoryData(last.Week) }
            });
        }

        private static Dictionary<string, object> LimitData(Limit limit)
        {
            if (limit == null) return null;
            return new Dictionary<string, object>
            {
                { "Name", limit.Name },
                { "UsedPercent", NumberText(limit.UsedPercent) },
                { "ResetsAtUtc", TimeText(limit.ResetsAtUtc) }
            };
        }

        private static Limit ReadLimit(object value)
        {
            var data = value as Dictionary<string, object>;
            double? used = Percent(Field(data, "UsedPercent"));
            DateTime? resets;
            if (used == null || !OptionalTime(data, "ResetsAtUtc", out resets)) return null;
            return new Limit { Name = Field(data, "Name") as string, UsedPercent = used.Value, ResetsAtUtc = resets };
        }

        private static Dictionary<string, object> MemoryData(ForecastMemory memory)
        {
            if (memory == null) return null;
            return new Dictionary<string, object>
            {
                { "StartUtc", TimeText(memory.StartUtc) },
                { "UsedAtStart", NumberText(memory.UsedAtStart) },
                { "ResetsAtUtc", TimeText(memory.ResetsAtUtc) },
                { "LastUsed", NumberText(memory.LastUsed) }
            };
        }

        private static ForecastMemory ReadMemory(object value)
        {
            var data = value as Dictionary<string, object>;
            DateTime? start = Time(Field(data, "StartUtc"));
            double? usedAtStart = Percent(Field(data, "UsedAtStart"));
            double? lastUsed = Percent(Field(data, "LastUsed"));
            DateTime? resets;
            if (start == null || usedAtStart == null || lastUsed == null
                || !OptionalTime(data, "ResetsAtUtc", out resets)) return null;
            return new ForecastMemory
            {
                StartUtc = start.Value,
                UsedAtStart = usedAtStart.Value,
                ResetsAtUtc = resets,
                LastUsed = lastUsed.Value
            };
        }

        // Percentages are saved as text: the JSON reader can lose the last digit of a number.
        private static string NumberText(double number)
        {
            return number.ToString("G17", CultureInfo.InvariantCulture);
        }

        private static double? Percent(object value)
        {
            double number;
            if (!double.TryParse(value as string, NumberStyles.Float, CultureInfo.InvariantCulture, out number)) return null;
            return Usable(number) ? number : (double?)null;
        }

        private static bool Usable(double percent)
        {
            return percent >= 0 && !double.IsInfinity(percent);   // false for "not a number" too
        }

        // Inputs are already UTC, so the ticks are written as they are.
        private static string TimeText(DateTime? time)
        {
            return time == null ? null : time.Value.ToString(TickTime, CultureInfo.InvariantCulture);
        }

        private static DateTime? Time(object value)
        {
            DateTime time;
            if (!DateTime.TryParseExact(value as string, TickTime, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out time)) return null;
            if (time.Year < 2000 || time.Year >= 2100) return null;
            return DateTime.SpecifyKind(time, DateTimeKind.Utc);
        }

        // A saved null is fine. A missing name or an unreadable time is not.
        private static bool OptionalTime(Dictionary<string, object> data, string name, out DateTime? time)
        {
            time = Time(Field(data, name));
            return time != null || (data != null && data.ContainsKey(name) && data[name] == null);
        }

        // ---- Log: a time and a fixed wording only, never free text ----

        public bool LogError(DateTime nowUtc, CheckOutcome outcome)
        {
            if (!Enum.IsDefined(typeof(CheckOutcome), outcome)) throw new ArgumentOutOfRangeException("outcome");
            return outcome == CheckOutcome.Ok || Log(nowUtc, outcome.ToString());
        }

        public bool LogWindowTest(DateTime nowUtc, bool started)
        {
            return Log(nowUtc, started ? "Window test: started a window" : "Window test: did not start a window");
        }

        private bool Log(DateTime nowUtc, string what)
        {
            lock (gate)
            {
                try
                {
                    var lines = new List<string>(ReadText("errors.log")
                        .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
                    lines.Add(nowUtc.ToString(LogTime, CultureInfo.InvariantCulture) + " " + what);
                    // Cut well below the limit, so the oldest lines are not dropped one at a time.
                    if (lines.Count > 500) lines.RemoveRange(0, lines.Count - 250);
                    Write("errors.log", string.Join("\r\n", lines) + "\r\n");
                    return true;
                }
                catch (Exception) { return false; }
            }
        }

        // ---- Files ----

        // A virus scanner or backup can hold a file for a moment, so try a few times.
        private static void Retry(Action action)
        {
            for (int attempt = 1; ; attempt++)
            {
                try { action(); return; }
                catch (Exception error)
                {
                    bool held = error is UnauthorizedAccessException || (error is IOException && !IsMissing(error));
                    if (!held || attempt == 5) throw;
                    Thread.Sleep(50);
                }
            }
        }

        private static bool IsMissing(Exception error)
        {
            return error is FileNotFoundException || error is DirectoryNotFoundException;
        }

        // "" when the file is missing, over 1 MB or not text. Throws when it can't be opened.
        private string ReadText(string name)
        {
            var file = new FileInfo(Path.Combine(folder, name));
            if (!file.Exists || file.Length > MaxBytes) return "";
            byte[] bytes = null;
            Retry(delegate { bytes = File.ReadAllBytes(file.FullName); });
            try
            {
                string text = new UTF8Encoding(false, true).GetString(bytes);
                return text.IndexOf('\0') >= 0 ? "" : text.TrimStart('\uFEFF');
            }
            catch (DecoderFallbackException) { return ""; }
        }

        // A temporary file is put in place in one step, so a crash leaves the old file or the new one.
        private void Write(string name, string text)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, name);
            string temporary = path + ".tmp";
            byte[] bytes = new UTF8Encoding(false).GetBytes(text);
            try
            {
                Retry(delegate
                {
                    if (File.Exists(temporary)) File.SetAttributes(temporary, FileAttributes.Normal);
                    using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write))
                    {
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush(true);   // on the disk before it takes the old file's place
                    }
                });
                Retry(delegate
                {
                    if (File.Exists(path)) File.Replace(temporary, path, null);
                    else File.Move(temporary, path);
                });
            }
            catch (Exception)
            {
                try
                {
                    // Never delete the only copy: with the old file gone, the new one takes its place.
                    if (File.Exists(path)) File.Delete(temporary);
                    else
                    {
                        File.Move(temporary, path);
                        return;
                    }
                }
                catch (Exception) { }   // the next save overwrites it
                throw;
            }
        }

        private static Dictionary<string, object> Parse(string text)
        {
            try { return new JavaScriptSerializer().DeserializeObject(text) as Dictionary<string, object>; }
            catch (Exception) { return null; }
        }

        private Dictionary<string, object> LoadJson(string name)
        {
            lock (gate)
            {
                try { return Parse(ReadText(name)); }
                catch (Exception) { return null; }
            }
        }

        // No type resolver, and only plain dictionaries built here, so nothing gets in by accident.
        private bool SaveJson(string name, Dictionary<string, object> data)
        {
            lock (gate)
            {
                try
                {
                    Write(name, new JavaScriptSerializer().Serialize(data));
                    return true;
                }
                catch (Exception) { return false; }
            }
        }

        private static object Field(Dictionary<string, object> data, string name)
        {
            object value;
            return data != null && data.TryGetValue(name, out value) ? value : null;
        }
    }
}
