// Tests for F10, the save folder. Every test works in its own new folder under the temp folder.
// The real DefaultFolder is never touched. All data is made up.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;

namespace Campfire.Tests
{
    public static class F10StoreTests
    {
        private static readonly DateTime Now = new DateTime(2032, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime LogTime = new DateTime(2030, 1, 2, 6, 30, 0, DateTimeKind.Utc);
        private const string Stamp = "2030-01-02T06:30:00Z";

        // ---- where and when files are written (points 1 and 2)

        public static void DefaultFolderIsInTheUserProfile()
        {
            Check.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ClaudeCampfire"),
                Store.DefaultFolder, "DefaultFolder");
        }

        public static void BlankFolderIsRefused()
        {
            foreach (string bad in new string[] { null, "", "   " })
            {
                string folder = bad;
                Throws<ArgumentException>(() => new Store(folder), "new Store(<" + bad + ">)");
            }
        }

        public static void LoadingCreatesNothing()
        {
            InNewFolder(root =>
            {
                var store = new Store(Path.Combine(root, "store"));
                CheckDefaults(store.LoadSettings(), "no folder");
                Check.True(store.LoadLast(Now) == null, "LoadLast without a folder must be null");
                Check.True(store.LogError(LogTime, CheckOutcome.Ok), "Ok returns true");
                Check.Equal(0, Directory.GetFileSystemEntries(root).Length, "entries made by constructing and loading");
            });
        }

        public static void EachFirstSaveMakesTheFolder()
        {
            InNewFolder(root =>
            {
                Check.True(new Store(Path.Combine(root, "a")).SaveSettings(new Settings()), "SaveSettings");
                Check.True(new Store(Path.Combine(root, "b")).SaveLast(Simple()), "SaveLast");
                Check.True(new Store(Path.Combine(root, "c")).LogError(LogTime, CheckOutcome.Failed), "LogError");
                Check.True(new Store(Path.Combine(root, "d")).LogWindowTest(LogTime, true), "LogWindowTest");
                Check.Equal("a\\settings.json|b\\last.json|c\\errors.log|d\\errors.log", Files(root), "files");
            });
        }

        public static void OnlyTheThreeFilesAreWrittenWithoutBom()
        {
            string outside = Listing(Environment.CurrentDirectory);
            InNewFolder(root =>
            {
                string folder = Path.Combine(root, "store");
                var store = new Store(folder);
                for (int i = 0; i < 3; i++)
                {
                    Check.True(store.SaveSettings(new Settings()), "SaveSettings");
                    Check.True(store.SaveLast(Simple()), "SaveLast");
                    Check.True(store.LogError(LogTime, CheckOutcome.Failed), "LogError");
                }
                Check.Equal("store\\errors.log|store\\last.json|store\\settings.json", Files(root), "files");
                Check.Equal(1, Directory.GetDirectories(root, "*", SearchOption.AllDirectories).Length, "folders");
                foreach (string file in Directory.GetFiles(folder))
                {
                    byte[] bytes = File.ReadAllBytes(file);
                    Check.True(bytes.Length > 0 && bytes[0] != 0xEF && bytes[0] != 0xFF && bytes[0] != 0xFE
                        && Array.IndexOf(bytes, (byte)0) < 0, "UTF-8 without BOM: " + Path.GetFileName(file));
                }
            });
            Check.Equal(outside, Listing(Environment.CurrentDirectory), "files in the current folder");
        }

        // A reader that opened the old file must keep seeing the old text: the new one is put in place,
        // not written over it.
        public static void SavingReplacesTheFileInOneStep()
        {
            InNewFolder(root =>
            {
                var store = new Store(root);
                Check.True(store.SaveSettings(new Settings()), "first save");
                Check.True(store.SaveLast(Simple()), "first save of last");
                var changed = new Settings { Animation = false, AlwaysOnTop = true };
                LastData other = Simple();
                other.Reading.Weekly.UsedPercent = 77;
                foreach (string name in new string[] { "settings.json", "last.json" })
                {
                    string path = Path.Combine(root, name);
                    string before = File.ReadAllText(path);
                    using (var old = new FileStream(path, FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete))
                    {
                        Check.True(name == "settings.json" ? store.SaveSettings(changed) : store.SaveLast(other),
                            "second save of " + name);
                        Check.Equal(before, new StreamReader(old).ReadToEnd(), "old handle of " + name);
                    }
                    Check.True(before != File.ReadAllText(path), name + " was not updated");
                }
                Check.Equal("last.json|settings.json", Files(root), "no temporary file left");
            });
        }

        public static void LeftoversFromACrashDoNotStopSaving()
        {
            InNewFolder(root =>
            {
                foreach (string name in new string[] { "settings.json.tmp", "settings.tmp", "last.json.tmp",
                    "last.tmp", "errors.log.tmp", "errors.tmp" })
                    File.WriteAllText(Path.Combine(root, name), new string('#', 5000));
                var store = new Store(root);
                Check.True(store.SaveSettings(new Settings { Animation = false }), "SaveSettings");
                Check.True(store.SaveLast(Simple()), "SaveLast");
                Check.True(store.LogError(LogTime, CheckOutcome.Failed), "LogError");
                Check.Equal(false, store.LoadSettings().Animation, "Animation");
                Check.True(store.LoadLast(Now) != null, "LoadLast");
                Check.Equal(Stamp + " Failed\r\n", Log(root), "log");
            });
        }

        // ---- trouble on disk (point 3)

        public static void NullArgumentsThrowAndWriteNothing()
        {
            InNewFolder(root =>
            {
                var store = new Store(Path.Combine(root, "store"));
                Throws<ArgumentNullException>(() => store.SaveSettings(null), "SaveSettings(null)");
                Throws<ArgumentNullException>(() => store.SaveLast(null), "SaveLast(null)");
                Throws<ArgumentException>(() => store.SaveLast(new LastData()), "SaveLast without a Reading");
                LastData noWeek = Simple();
                noWeek.Reading.Weekly = null;
                Throws<ArgumentException>(() => store.SaveLast(noWeek), "SaveLast without Weekly");
                Check.Equal(0, Directory.GetFileSystemEntries(root).Length, "entries after refused saves");
            });
        }

        public static void LockedFilesGiveDefaultsAndFalse()
        {
            InNewFolder(root =>
            {
                Store store = Filled(root);
                string before = Everything(root);
                var locks = new List<FileStream>();
                try
                {
                    foreach (string file in Directory.GetFiles(root))
                        locks.Add(new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None));
                    CheckDefaults(store.LoadSettings(), "locked");
                    Check.True(store.LoadLast(Now) == null, "locked LoadLast");
                    CheckSavesFail(store, "locked");
                }
                finally
                {
                    foreach (FileStream s in locks) s.Dispose();
                }
                Check.Equal(before, Everything(root, "errors.log|last.json|settings.json"), "locked files changed");
                Check.Equal("errors.log|last.json|settings.json", Files(root), "left after failed saves on locked files");
            });
        }

        public static void ReadOnlyFilesAreLeftAlone()
        {
            InNewFolder(root =>
            {
                Store store = Filled(root);
                string before = Everything(root);
                foreach (string file in Directory.GetFiles(root))
                    File.SetAttributes(file, FileAttributes.ReadOnly);
                CheckSavesFail(store, "read-only");
                Check.Equal(before, Everything(root, "errors.log|last.json|settings.json"), "read-only files changed");
                Check.Equal("errors.log|last.json|settings.json", Files(root), "left after failed saves on read-only files");
                Check.Equal(false, store.LoadSettings().Animation, "read-only can still be read");
                Check.True(store.LoadLast(Now) != null, "read-only last can still be read");
            });
        }

        public static void AFolderWhereAFileShouldBe()
        {
            InNewFolder(root =>
            {
                foreach (string name in new string[] { "settings.json", "last.json", "errors.log" })
                    Directory.CreateDirectory(Path.Combine(root, name));
                var store = new Store(root);
                CheckDefaults(store.LoadSettings(), "folder in place of file");
                Check.True(store.LoadLast(Now) == null, "LoadLast");
                CheckSavesFail(store, "folder in place of file");
            });
        }

        public static void AFileWhereTheFolderShouldBe()
        {
            InNewFolder(root =>
            {
                string path = Path.Combine(root, "store");
                File.WriteAllText(path, "x");
                var store = new Store(path);
                CheckDefaults(store.LoadSettings(), "file in place of folder");
                Check.True(store.LoadLast(Now) == null, "LoadLast");
                CheckSavesFail(store, "file in place of folder");
                Check.Equal("x", File.ReadAllText(path), "the file");
            });
        }

        // File.Replace keeps the old file's attributes. A delete followed by a move loses them, and leaves
        // a moment with no file. (Watching File.Exists can't tell the two apart: Replace has such a moment too.)
        public static void TheOldFileIsReplacedNotDeletedFirst()
        {
            InNewFolder(root =>
            {
                Store store = Filled(root);
                foreach (string file in Directory.GetFiles(root))
                    File.SetAttributes(file, FileAttributes.Hidden);
                Check.True(store.SaveSettings(new Settings()), "SaveSettings");
                Check.True(store.SaveLast(Simple()), "SaveLast");
                Check.True(store.LogError(LogTime, CheckOutcome.TimedOut), "LogError");
                foreach (string file in Directory.GetFiles(root))
                    Check.True((File.GetAttributes(file) & FileAttributes.Hidden) != 0,
                        Path.GetFileName(file) + " was deleted and made again");
            });
        }

        // ---- a file held by another program (points 11 to 13)

        public static void ALockReleasedSoonIsWaitedFor()
        {
            InNewFolder(root =>
            {
                Store store = Filled(root);
                WhileHeldBriefly(root, "settings.json", () =>
                    Check.Equal(false, store.LoadSettings().Animation, "LoadSettings"));
                WhileHeldBriefly(root, "last.json", () => Check.True(store.LoadLast(Now) != null, "LoadLast"));
                WhileHeldBriefly(root, "settings.json", () =>
                    Check.True(store.SaveSettings(new Settings()), "SaveSettings"));
                WhileHeldBriefly(root, "last.json", () => Check.True(store.SaveLast(Simple()), "SaveLast"));
                WhileHeldBriefly(root, "errors.log", () =>
                    Check.True(store.LogError(LogTime, CheckOutcome.TimedOut), "LogError"));
                Check.Equal(Stamp + " Failed\r\n" + Stamp + " TimedOut\r\n", Log(root), "log");
                Check.Equal("errors.log|last.json|settings.json", Files(root), "files");
            });
        }

        public static void ALockThatStaysIsTriedForAWhileOnly()
        {
            InNewFolder(root =>
            {
                Store store = Filled(root);
                using (Hold(root, "last.json"))
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    Check.Equal(false, store.SaveLast(Simple()), "SaveLast");
                    long saving = clock.ElapsedMilliseconds;
                    clock.Restart();
                    Check.True(store.LoadLast(Now) == null, "LoadLast");
                    long loading = clock.ElapsedMilliseconds;
                    Check.True(saving >= 150 && saving < 2000, "saving gave up after " + saving + " ms");
                    Check.True(loading >= 150 && loading < 2000, "loading gave up after " + loading + " ms");
                }
                var missing = new Store(Path.Combine(root, "none"));
                var quick = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 20; i++)
                {
                    missing.LoadSettings();
                    missing.LoadLast(Now);
                }
                Check.True(quick.ElapsedMilliseconds < 1000, "a missing file or folder must not be retried");
            });
        }

        public static void SettingsSurviveALockedLoad()
        {
            InNewFolder(root =>
            {
                Check.True(new Store(root).SaveSettings(OddSettings()), "save");
                string before = Everything(root);
                var store = new Store(root);
                using (Hold(root, "settings.json"))
                    CheckDefaults(store.LoadSettings(), "locked");
                Check.Equal(false, store.SaveSettings(new Settings()), "save after a locked load");
                Check.Equal(before, Everything(root), "settings after a locked load and a save");
                Check.Equal("settings.json", Files(root), "files");
                Same(OddSettings(), store.LoadSettings(), "loaded once the lock is gone");
                Check.True(store.SaveSettings(new Settings()), "save after a good load");

                File.WriteAllText(Path.Combine(root, "settings.json"), "damaged");
                store.LoadSettings();
                Check.True(store.SaveSettings(new Settings()), "a damaged file must not block saving");
            });
        }

        public static void AReadOnlyLeftoverDoesNotBlockSaving()
        {
            InNewFolder(root =>
            {
                Filled(root);
                string[] names = { "settings.json", "last.json", "errors.log" };
                foreach (string name in names)
                {
                    string path = Path.Combine(root, name + ".tmp");
                    File.WriteAllText(path, "left over");
                    File.SetAttributes(path, FileAttributes.ReadOnly);
                }
                var store = new Store(root);
                Check.True(store.SaveSettings(new Settings()), "SaveSettings");
                Check.True(store.SaveLast(Simple()), "SaveLast");
                Check.True(store.LogError(LogTime, CheckOutcome.TimedOut), "LogError");
                Check.Equal(true, store.LoadSettings().Animation, "Animation");
                Check.Equal("errors.log|last.json|settings.json", Files(root), "files");
            });
        }

        // ---- refused values and a changing list (point 14)

        public static void ABadMainPercentageIsNotSaved()
        {
            InNewFolder(root =>
            {
                var store = new Store(root);
                Check.True(store.SaveLast(Simple()), "good save");
                string before = Everything(root);
                foreach (double bad in new double[] { -1, -0.001, double.NaN,
                    double.PositiveInfinity, double.NegativeInfinity })
                {
                    LastData five = Simple();
                    five.Reading.FiveHour.UsedPercent = bad;
                    Check.Equal(false, store.SaveLast(five), "5-hour " + bad);
                    LastData week = Simple();
                    week.Reading.Weekly.UsedPercent = bad;
                    Check.Equal(false, store.SaveLast(week), "weekly " + bad);
                }
                Check.Equal(before, Everything(root), "old file");
                Check.Equal("last.json", Files(root), "files");
            });
        }

        public static void PlacesChangedDuringASaveDoNotThrow()
        {
            InNewFolder(root =>
            {
                var store = new Store(root);
                var settings = new Settings();
                for (int i = 0; i < 2000; i++) settings.Places["place " + i] = new Point(i, i);
                bool done = false;
                var changer = new Thread(() =>
                {
                    while (!Volatile.Read(ref done))
                    {
                        settings.Places["extra"] = new Point(1, 1);
                        settings.Places.Remove("extra");
                    }
                });
                changer.Start();
                try
                {
                    for (int i = 0; i < 10; i++) store.SaveSettings(settings);
                }
                catch (Exception e)
                {
                    throw new Exception("SaveSettings threw " + e.GetType().Name);
                }
                finally
                {
                    Volatile.Write(ref done, true);
                    changer.Join();
                }
            });
        }

        // ---- settings (point 4)

        public static void EverySettingComesBack()
        {
            InNewFolder(root =>
            {
                foreach (bool? starts in new bool?[] { true, false, null })
                {
                    Settings saved = OddSettings();
                    saved.CheckStartsWindow = starts;
                    InCulture("de-DE", () => Check.True(new Store(root).SaveSettings(saved), "save"));
                    Settings loaded = null;
                    InCulture("ar-SA", () => loaded = new Store(root).LoadSettings());
                    Same(saved, loaded, "Settings");
                }
                // A new field must be given a value other than its default, or it isn't really tested.
                foreach (FieldInfo f in typeof(Settings).GetFields())
                    Check.True(f.Name == "Places" || f.Name == "CheckStartsWindow"
                        || !object.Equals(f.GetValue(OddSettings()), f.GetValue(new Settings())),
                        "OddSettings does not change " + f.Name);
                Check.Equal(8, typeof(Settings).GetFields().Length, "number of settings (update this test)");
            });
        }

        public static void AWrongOrMissingSettingGetsItsDefault()
        {
            InNewFolder(root =>
            {
                Settings saved = OddSettings();
                saved.CheckStartsWindow = true;
                Check.True(new Store(root).SaveSettings(saved), "save");
                string path = Path.Combine(root, "settings.json");
                string good = File.ReadAllText(path);
                foreach (FieldInfo f in typeof(Settings).GetFields())
                {
                    foreach (object wrong in new object[] { "nonsense", 5, null, new object[] { 1 }, Missing.Value })
                    {
                        // These are good values: any name is kept, and 5 hours is in range.
                        if ((f.Name == "Scene" && "nonsense".Equals(wrong)) || (f.Name == "SceneHours" && 5.Equals(wrong))) continue;
                        var json = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(good);
                        string key = null;
                        foreach (string k in json.Keys)
                            if (string.Equals(k, f.Name, StringComparison.OrdinalIgnoreCase)) key = k;
                        Check.True(key != null, "settings.json has no name " + f.Name);
                        if (wrong == Missing.Value) json.Remove(key); else json[key] = wrong;
                        json["SomethingNew"] = new object[] { "ignored" };
                        File.WriteAllText(path, new JavaScriptSerializer().Serialize(json));

                        Settings expected = OddSettings();
                        expected.CheckStartsWindow = true;
                        f.SetValue(expected, f.GetValue(new Settings()));
                        Same(expected, new Store(root).LoadSettings(),
                            f.Name + " = " + (wrong == null ? "null" : wrong.GetType().Name + " " + wrong));
                    }
                }
            });
        }

        public static void BadPlacesAreLeftOut()
        {
            InNewFolder(root =>
            {
                var saved = new Settings();
                saved.Places["good"] = new Point(100000, -100000);
                saved.Places["victim"] = new Point(111.5, 222.5);
                Check.True(new Store(root).SaveSettings(saved), "save");
                string path = Path.Combine(root, "settings.json");
                string good = File.ReadAllText(path);
                Check.True(good.Contains("111.5") && good.Contains("222.5") && good.Contains("victim"), "places in file");
                var changes = new List<string[]>();
                foreach (string number in new string[] { "111.5", "222.5" })
                    foreach (string bad in new string[] { "100001", "-100001", "\"NaN\"", "\"x\"", "null" })
                        changes.Add(new string[] { number, bad });
                changes.Add(new string[] { "victim", "" });
                changes.Add(new string[] { "victim", "   " });
                foreach (string[] change in changes)
                {
                    File.WriteAllText(path, Valid(good.Replace(change[0], change[1])));
                    Settings loaded = new Store(root).LoadSettings();
                    string what = change[0] + " -> <" + change[1] + ">";
                    Check.Equal(1, loaded.Places.Count, "places after " + what);
                    Check.Equal(new Point(100000, -100000), loaded.Places["good"], "good place after " + what);
                }
                var odd = new Settings();
                odd.Places["nan"] = new Point(double.NaN, 1);
                odd.Places["inf"] = new Point(1, double.PositiveInfinity);
                odd.Places["far"] = new Point(1e9, 1);
                new Store(root).SaveSettings(odd);
                Check.Equal(0, new Store(root).LoadSettings().Places.Count, "places that were bad before saving");
            });
        }

        public static void UnreadableSettingsGiveTheDefaults()
        {
            InNewFolder(root =>
            {
                Check.True(new Store(root).SaveSettings(OddSettings()), "save");
                string path = Path.Combine(root, "settings.json");
                string good = File.ReadAllText(path);
                foreach (string text in Damaged(good))
                {
                    File.WriteAllText(path, text);
                    CheckDefaults(new Store(root).LoadSettings(), "damaged <" + Short(text) + ">");
                }
            });
        }

        // ---- the last reading (point 5)

        public static void EveryFieldOfTheLastReadingComesBack()
        {
            foreach (DateTimeKind kind in new DateTimeKind[] {
                DateTimeKind.Utc, DateTimeKind.Unspecified, DateTimeKind.Local })
            {
                InNewFolder(root =>
                {
                    var saved = (LastData)Fill(typeof(LastData), kind, new int[1]);
                    Check.True(new Store(root).SaveLast(saved), "SaveLast " + kind);
                    Same(saved, new Store(root).LoadLast(Now), kind + " LastData");
                });
            }
        }

        public static void EmptyPartsComeBackEmpty()
        {
            InNewFolder(root =>
            {
                LastData saved = Simple();
                saved.Reading.FiveHour = null;
                saved.Reading.Weekly.ResetsAtUtc = null;
                Check.True(new Store(root).SaveLast(saved), "save");
                Same(saved, new Store(root).LoadLast(Now), "LastData");
            });
        }

        public static void TheMachinesLanguageChangesNothing()
        {
            string[] cultures = { "de-DE", "ar-SA", "th-TH", "fa-IR", "en-US" };
            InNewFolder(root =>
            {
                for (int i = 0; i < cultures.Length; i++)
                {
                    var saved = (LastData)Fill(typeof(LastData), DateTimeKind.Utc, new int[1]);
                    InCulture(cultures[i], () => Check.True(new Store(root).SaveLast(saved), "save " + cultures[i]));
                    string text = File.ReadAllText(Path.Combine(root, "last.json"));
                    Check.True(text.Contains(Iso(saved.Reading.TakenAtUtc)),
                        cultures[i] + ": TakenAtUtc is not ISO 8601 with ticks");
                    foreach (string reader in new string[] { cultures[i], cultures[(i + 1) % cultures.Length] })
                        InCulture(reader, () => Same(saved, new Store(root).LoadLast(Now),
                            "saved in " + cultures[i] + ", read in " + reader));
                }
            });
        }

        // ---- strict loading (point 6)

        public static void AReadingFromTheFutureIsNotUsed()
        {
            InNewFolder(root =>
            {
                LastData data = Simple();
                Check.True(new Store(root).SaveLast(data), "save");
                DateTime taken = data.Reading.TakenAtUtc;
                Check.True(new Store(root).LoadLast(taken.AddMinutes(-1)) != null, "1 minute ahead is allowed");
                Check.True(new Store(root).LoadLast(taken.AddMinutes(-1).AddTicks(-1)) == null, "over 1 minute ahead");
                Check.True(new Store(root).LoadLast(taken.AddDays(-30)) == null, "30 days ahead");
            });
        }

        public static void DamagedOrHugeLastFileGivesNull()
        {
            InNewFolder(root =>
            {
                Check.True(new Store(root).LoadLast(Now) == null, "missing file");
                string good = SaveKnown(root);
                string path = Path.Combine(root, "last.json");
                foreach (string text in Damaged(good))
                {
                    File.WriteAllText(path, text);
                    Check.True(new Store(root).LoadLast(Now) == null, "damaged <" + Short(text) + ">");
                }
                File.WriteAllText(path, good + new string(' ', 900000));
                Check.True(new Store(root).LoadLast(Now) != null, "under 1 MB is read");
                File.WriteAllText(path, good + new string(' ', 1100000));
                Check.True(new Store(root).LoadLast(Now) == null, "over 1 MB");
            });
        }

        public static void ABadMainLimitGivesNull()
        {
            InNewFolder(root =>
            {
                string good = SaveKnown(root);
                foreach (string number in new string[] { "11.5", "22.25" })
                {
                    foreach (string bad in new string[] { number, "\"1e999\"", "\"-1e999\"", "\"NaN\"", "\"-1\"",
                        "\"-0.001\"", "\"Infinity\"", "\"\"", "\"1,5\"", "\"x\"", "null", "true" })
                        Check.True(Load(root, WithPercent(good, number, bad)) == null, number + " -> " + bad);
                    Check.True(Load(root, Without(good, number, false)) == null, "no percentage " + number);
                }
                Check.True(Load(root, Without(good, "22.25", true)) == null, "no Weekly");
                Check.True(Load(root, WithTime(good, Time(1), "null")) == null, "TakenAtUtc null");
                Check.True(Load(root, Without(good, Iso(Time(1)), false)) == null, "TakenAtUtc missing");
                Check.True(Load(root, WithTime(good, Time(1), "\"soon\"")) == null, "TakenAtUtc unreadable");
                foreach (int n in new int[] { 2, 3 })
                    foreach (string bad in new string[] { "\"soon\"", "\"2030-13-01T00:00:00.0000000Z\"",
                        "\"1999-12-31T23:59:59.0000000Z\"", "\"2100-01-01T00:00:00.0000000Z\"", "5", "\"\"" })
                        Check.True(Load(root, WithTime(good, Time(n), bad)) == null, "reset time " + n + " -> " + bad);
                foreach (string edge in new string[] { "\"2000-01-01T00:00:00.0000000Z\"", "\"2099-12-31T23:59:59.0000000Z\"" })
                    Check.True(Load(root, WithTime(good, Time(2), edge)) != null, "allowed year " + edge);
            });
        }

        public static void AMissingNameIsNotTheSameAsASavedNull()
        {
            InNewFolder(root =>
            {
                string good = SaveKnown(root);
                Check.True(Load(root, WithoutName(good, null, "FiveHour")) == null, "FiveHour name missing");
                Check.True(Load(root, WithoutName(good, "FiveHour", "ResetsAtUtc")) == null, "5-hour ResetsAtUtc missing");
                Check.True(Load(root, WithoutName(good, "Weekly", "ResetsAtUtc")) == null, "weekly ResetsAtUtc missing");

                LastData expected = Known();
                expected.Reading.FiveHour.ResetsAtUtc = null;
                Same(expected, Load(root, WithTime(good, Time(2), "null")), "5-hour ResetsAtUtc saved null");
                expected = Known();
                expected.Reading.Weekly.ResetsAtUtc = null;
                Same(expected, Load(root, WithTime(good, Time(3), "null")), "weekly ResetsAtUtc saved null");

                expected = Known();
                expected.Reading.FiveHour = null;
                Check.True(new Store(root).SaveLast(expected), "save without a 5-hour window");
                Same(expected, new Store(root).LoadLast(Now), "FiveHour saved null");
            });
        }

        public static void SeventeenDigitsComeBackExactly()
        {
            InNewFolder(root =>
            {
                LastData saved = Known();
                saved.Reading.FiveHour.UsedPercent = 0.1 + 0.2;
                saved.Reading.Weekly.UsedPercent = 99.999999999999986;
                saved.Reading.ModelWeekly[0].UsedPercent = 33.333333333333336;
                saved.Five.UsedAtStart = 14.285714285714286;
                saved.Week.LastUsed = 66.666666666666671;
                Check.True(new Store(root).SaveLast(saved), "save");
                Check.True(File.ReadAllText(Path.Combine(root, "last.json")).Contains("\"0.30000000000000004\""),
                    "percentage is not saved as G17 text");
                Same(saved, new Store(root).LoadLast(Now), "17 digits");
            });
        }

        public static void BadExtrasAreLeftOut()
        {
            InNewFolder(root =>
            {
                string good = SaveKnown(root);
                foreach (string text in new string[] {
                    WithPercent(good, "33.125", "\"1e999\""), WithPercent(good, "33.125", "\"-1\""),
                    WithPercent(good, "33.125", "\"x\""), WithPercent(good, "33.125", "33.125"),
                    WithPercent(good, "33.125", "null"), Without(good, "33.125", false),
                    WithTime(good, Time(4), "\"soon\""), WithTime(good, Time(4), "\"1999-01-01T00:00:00.0000000Z\"") })
                {
                    LastData expected = Known();
                    expected.Reading.ModelWeekly.RemoveAt(0);
                    Same(expected, Load(root, text), "bad one-model limit");
                }
                foreach (string text in new string[] {
                    WithPercent(good, "55.5", "\"x\""), WithPercent(good, "55.5", "\"1e999\""),
                    WithPercent(good, "55.5", "\"-1\""), WithPercent(good, "57.5", "\"-1\""),
                    Without(good, "55.5", false), WithTime(good, Time(7), "\"soon\""),
                    WithTime(good, Time(7), "null"), Without(good, "55.5", true) })
                {
                    LastData expected = Known();
                    expected.Five = null;
                    Same(expected, Load(root, text), "bad 5-hour forecast");
                }
                foreach (string text in new string[] { WithPercent(good, "66.5", "\"x\""),
                    WithPercent(good, "66.5", "\"-1\""), WithPercent(good, "67.5", "\"-1\"") })
                {
                    LastData noWeek = Known();
                    noWeek.Week = null;
                    Same(noWeek, Load(root, text), "bad week forecast");
                }
                foreach (string bad in new string[] { "\"soon\"", "5", "true" })
                {
                    LastData expected = Known();
                    expected.Reading.SignInEndsUtc = null;
                    Same(expected, Load(root, WithTime(good, Time(6), bad)), "bad SignInEndsUtc " + bad);
                }
            });
        }

        // ---- the log (point 7)

        public static void LogLinesAreExact()
        {
            InNewFolder(root =>
            {
                var store = new Store(root);
                var expected = new StringBuilder();
                DateTime late = DateTime.SpecifyKind(LogTime.AddTicks(9999999), DateTimeKind.Unspecified);
                foreach (string culture in new string[] { "ar-SA", "th-TH" })
                    InCulture(culture, () =>
                    {
                        foreach (CheckOutcome outcome in Enum.GetValues(typeof(CheckOutcome)))
                        {
                            Check.True(store.LogError(late, outcome), "LogError " + outcome);
                            if (outcome != CheckOutcome.Ok) expected.Append(Stamp + " " + outcome + "\r\n");
                        }
                        Check.True(store.LogWindowTest(late, true), "window test true");
                        Check.True(store.LogWindowTest(late, false), "window test false");
                        expected.Append(Stamp + " Window test: started a window\r\n");
                        expected.Append(Stamp + " Window test: did not start a window\r\n");
                    });
                Check.Equal(expected.ToString(), Log(root), "log");
                Throws<ArgumentOutOfRangeException>(() => store.LogError(LogTime, (CheckOutcome)99), "99");
                Throws<ArgumentOutOfRangeException>(() => store.LogError(LogTime, (CheckOutcome)(-1)), "-1");
                Check.Equal(expected.ToString(), Log(root), "log after refused values");
            });
        }

        public static void NoMethodTakesFreeText()
        {
            foreach (MethodInfo m in typeof(Store).GetMethods(
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                foreach (ParameterInfo p in m.GetParameters())
                    Check.True(p.ParameterType != typeof(string) && p.ParameterType != typeof(object)
                        && !typeof(Exception).IsAssignableFrom(p.ParameterType), m.Name + " takes " + p.ParameterType);
        }

        public static void TheLogStaysSmall()
        {
            InNewFolder(root =>
            {
                var store = new Store(root);
                string path = Path.Combine(root, "errors.log");
                string added = Stamp + " TimedOut";

                File.WriteAllText(path, Lines(0, 499));
                Check.True(store.LogError(LogTime, CheckOutcome.TimedOut), "500th line");
                Check.Equal(Lines(0, 499) + added + "\r\n", Log(root), "500 lines stay");

                Check.True(store.LogError(LogTime, CheckOutcome.TimedOut), "501st line");
                Check.Equal(Lines(251, 248) + added + "\r\n" + added + "\r\n", Log(root), "newest 250 stay");

                File.WriteAllText(path, Lines(0, 700));
                Check.True(store.LogWindowTest(LogTime, true), "window test on a long log");
                Check.Equal(Lines(451, 249) + Stamp + " Window test: started a window\r\n", Log(root), "long log");

                var big = new StringBuilder();
                for (int i = 0; i < 400; i++) big.Append(new string('a', 3000)).Append("\r\n");
                File.WriteAllText(path, big.ToString());
                Check.True(store.LogError(LogTime, CheckOutcome.TimedOut), "log over 1 MB");
                Check.Equal(added + "\r\n", Log(root), "over 1 MB starts again");
            });
        }

        // ---- two threads (point 8)

        public static void TwoThreadsCanSaveAtOnce()
        {
            InNewFolder(root =>
            {
                var store = new Store(root);
                var problems = new List<string>();
                ThreadStart work = () =>
                {
                    try
                    {
                        for (int i = 0; i < 20; i++)
                        {
                            bool ok = store.LogError(LogTime, CheckOutcome.Failed)
                                && store.SaveSettings(OddSettings()) && store.SaveLast(Simple());
                            store.LoadSettings();
                            if (!ok || store.LoadLast(Now) == null)
                                lock (problems) problems.Add("a call failed in round " + i);
                        }
                    }
                    catch (Exception e)
                    {
                        lock (problems) problems.Add(e.GetType().Name);
                    }
                };
                var a = new Thread(work);
                var b = new Thread(work);
                a.Start();
                b.Start();
                a.Join();
                b.Join();
                Check.True(problems.Count == 0, problems.Count + " problems, first: " + (problems.Count > 0 ? problems[0] : ""));
                Check.Equal(40, Log(root).Split(new string[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries).Length, "log lines");
                Check.Equal("errors.log|last.json|settings.json", Files(root), "files");
            });
        }

        // ---- helpers

        private static void InNewFolder(Action<string> test)
        {
            string root = Path.Combine(Path.GetTempPath(), "campfire-f10-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                test(root);
            }
            finally
            {
                foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                    File.SetAttributes(file, FileAttributes.Normal);
                Directory.Delete(root, true);
            }
        }

        private static FileStream Hold(string root, string name)
        {
            return new FileStream(Path.Combine(root, name), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }

        // Another program holds the file and lets go after about 100 ms.
        private static void WhileHeldBriefly(string root, string name, Action action)
        {
            FileStream held = Hold(root, name);
            var release = new Thread(() =>
            {
                Thread.Sleep(100);
                held.Dispose();
            });
            release.Start();
            try
            {
                action();
            }
            finally
            {
                release.Join();
            }
        }

        private static void InCulture(string name, Action action)
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo(name);
                action();
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }

        private static void Throws<T>(Action action, string what) where T : Exception
        {
            try
            {
                action();
            }
            catch (T)
            {
                return;
            }
            throw new Exception(what + " did not throw " + typeof(T).Name);
        }

        private static string Files(string root)
        {
            var names = new List<string>();
            foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                names.Add(file.Substring(root.Length + 1));
            names.Sort(StringComparer.Ordinal);
            return string.Join("|", names.ToArray());
        }

        private static string Listing(string folder)
        {
            string[] names = Directory.GetFileSystemEntries(folder);
            Array.Sort(names, StringComparer.Ordinal);
            return string.Join("|", names);
        }

        // The text of the named files, so a change shows.
        private static string Everything(string root, string names = null)
        {
            var all = new StringBuilder();
            foreach (string name in (names ?? Files(root)).Split('|'))
                all.Append(name).Append(':').Append(File.ReadAllText(Path.Combine(root, name))).Append('\n');
            return all.ToString();
        }

        private static string Log(string root)
        {
            return File.ReadAllText(Path.Combine(root, "errors.log"));
        }

        private static string Lines(int first, int count)
        {
            var text = new StringBuilder();
            for (int i = first; i < first + count; i++)
                text.Append(LogTime.AddSeconds(i - 100000).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture))
                    .Append(" Failed\r\n");
            return text.ToString();
        }

        private static Settings OddSettings()
        {
            var s = new Settings { Animation = false, AlwaysOnTop = true, CheckStartsWindow = false };
            s.Scene = "a scene";
            s.SceneHours = 6;
            s.SceneChangedUtc = new DateTime(2027, 3, 9, 8, 7, 6, DateTimeKind.Utc);
            s.ScenesLeftOut.Add("a scene");
            s.ScenesLeftOut.Add("another");
            s.Places["0,0,1920,1080"] = new Point(-1234.5625, 0.1 + 0.2);
            s.Places["two screens; \"b\" \\ \u00e9"] = new Point(99999.5, -7);
            return s;
        }

        private static void CheckDefaults(Settings s, string what)
        {
            Check.True(s != null, "LoadSettings is null: " + what);
            Same(new Settings(), s, "defaults, " + what);
        }

        private static Store Filled(string root)
        {
            var store = new Store(root);
            Check.True(store.SaveSettings(OddSettings()), "SaveSettings");
            Check.True(store.SaveLast(Simple()), "SaveLast");
            Check.True(store.LogError(LogTime, CheckOutcome.Failed), "LogError");
            return store;
        }

        private static void CheckSavesFail(Store store, string what)
        {
            Check.Equal(false, store.SaveSettings(new Settings()), what + " SaveSettings");
            LastData other = Simple();
            other.Reading.Weekly.UsedPercent = 88;
            Check.Equal(false, store.SaveLast(other), what + " SaveLast");
            Check.Equal(false, store.LogError(LogTime, CheckOutcome.TimedOut), what + " LogError");
            Check.Equal(false, store.LogWindowTest(LogTime, true), what + " LogWindowTest");
        }

        private static LastData Simple()
        {
            return new LastData
            {
                Reading = new Reading
                {
                    TakenAtUtc = new DateTime(2030, 1, 2, 6, 0, 0, DateTimeKind.Utc),
                    FiveHour = new Limit { Name = "5-hour", UsedPercent = 10 },
                    Weekly = new Limit { Name = "Weekly", UsedPercent = 20 }
                }
            };
        }

        private static DateTime Time(int n)
        {
            return new DateTime(2030, 1, 2, 0, 0, 0, DateTimeKind.Utc).AddHours(n).AddTicks(1234567);
        }

        private static string Iso(DateTime time)
        {
            return time.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff", CultureInfo.InvariantCulture);
        }

        // Every number and time is different, so one can be found and spoilt in the file.
        private static LastData Known()
        {
            var reading = new Reading
            {
                TakenAtUtc = Time(1),
                FiveHour = new Limit { Name = "5-hour", UsedPercent = 11.5, ResetsAtUtc = Time(2) },
                Weekly = new Limit { Name = "Weekly", UsedPercent = 22.25, ResetsAtUtc = Time(3) },
                SignInEndsUtc = Time(6)
            };
            reading.ModelWeekly.Add(new Limit { Name = "Model A", UsedPercent = 33.125, ResetsAtUtc = Time(4) });
            reading.ModelWeekly.Add(new Limit { Name = "Model B", UsedPercent = 44.5, ResetsAtUtc = Time(5) });
            return new LastData
            {
                Reading = reading,
                Five = new ForecastMemory { StartUtc = Time(7), UsedAtStart = 55.5, ResetsAtUtc = Time(8), LastUsed = 57.5 },
                Week = new ForecastMemory { StartUtc = Time(9), UsedAtStart = 66.5, ResetsAtUtc = Time(10), LastUsed = 67.5 }
            };
        }

        private static string SaveKnown(string root)
        {
            Check.True(new Store(root).SaveLast(Known()), "save");
            string text = File.ReadAllText(Path.Combine(root, "last.json"));
            foreach (string part in new string[] { "\"11.5\"", "\"22.25\"", "\"33.125\"", "\"55.5\"",
                "\"57.5\"", "\"66.5\"", "\"67.5\"", Iso(Time(1)), Iso(Time(2)) })
                Check.True(text.Contains(part), "last.json does not contain " + part);
            Same(Known(), new Store(root).LoadLast(Now), "known data");
            return text;
        }

        private static LastData Load(string root, string text)
        {
            File.WriteAllText(Path.Combine(root, "last.json"), text);
            return new Store(root).LoadLast(Now);
        }

        // Replaces the whole text value that holds this time.
        private static string WithTime(string json, DateTime time, string replacement)
        {
            var value = new Regex("\"" + Regex.Escape(Iso(time)) + "[^\"]*\"");
            Check.True(value.IsMatch(json), "time not found in last.json");
            return Valid(value.Replace(json, replacement));
        }

        // Replaces the whole quoted percentage, quotes included.
        private static string WithPercent(string json, string number, string replacement)
        {
            string quoted = "\"" + number + "\"";
            Check.True(json.Contains(quoted), "percentage not found in last.json: " + number);
            return Valid(json.Replace(quoted, replacement));
        }

        // Throws unless the changed file is still JSON, so a test can't pass only because it broke the file.
        private static string Valid(string json)
        {
            new JavaScriptSerializer().DeserializeObject(json);
            return json;
        }

        private static string WithoutName(string json, string parent, string name)
        {
            var serializer = new JavaScriptSerializer();
            var tree = (Dictionary<string, object>)serializer.DeserializeObject(json);
            var map = parent == null ? tree : (Dictionary<string, object>)tree[parent];
            Check.True(map.Remove(name), "no name " + name + " in last.json");
            return serializer.Serialize(tree);
        }

        // Removes the entry with this number or time, or the whole object that holds it.
        private static string Without(string json, string value, bool wholeObject)
        {
            var serializer = new JavaScriptSerializer();
            object tree = serializer.DeserializeObject(json);
            Check.True(Remove(tree, value, wholeObject), "nothing to remove for " + value);
            return serializer.Serialize(tree);
        }

        private static bool Remove(object node, string value, bool wholeObject)
        {
            var map = node as Dictionary<string, object>;
            if (map != null)
            {
                foreach (KeyValuePair<string, object> pair in map)
                {
                    var child = pair.Value as Dictionary<string, object>;
                    bool here = wholeObject ? child != null && Holds(child, value) : Matches(pair.Value, value);
                    if (here)
                    {
                        map.Remove(pair.Key);
                        return true;
                    }
                    if (Remove(pair.Value, value, wholeObject)) return true;
                }
                return false;
            }
            var list = node as object[];
            if (list != null)
                foreach (object item in list)
                    if (Remove(item, value, wholeObject)) return true;
            return false;
        }

        private static bool Holds(Dictionary<string, object> map, string value)
        {
            foreach (object v in map.Values)
                if (Matches(v, value)) return true;
            return false;
        }

        private static bool Matches(object v, string value)
        {
            if (v is string) return ((string)v).StartsWith(value, StringComparison.Ordinal);
            return (v is decimal || v is double || v is int)
                && Convert.ToString(v, CultureInfo.InvariantCulture) == value;
        }

        private static string[] Damaged(string good)
        {
            return new string[] { "", "   ", good.Substring(0, good.Length / 4), good.Substring(0, good.Length / 2),
                good.Substring(0, good.Length - 1), "\0\0\0\0\0\0", "not json", "[1,2]", "null", "5", "\"text\"",
                "{}", new string('[', 5000) };
        }

        private static string Short(string text)
        {
            return text.Length > 30 ? text.Substring(0, 30) + "..." + text.Length : text;
        }

        // Gives every field a value of its own. A field of a new kind stops the test.
        private static object Fill(Type type, DateTimeKind kind, int[] n)
        {
            Type plain = Nullable.GetUnderlyingType(type) ?? type;
            n[0]++;
            if (plain == typeof(DateTime)) return DateTime.SpecifyKind(Time(n[0]), kind);
            if (plain == typeof(double)) return n[0] + 1.0 / 3;
            if (plain == typeof(string)) return "made up " + n[0] + " \"\\ \u00e9";
            if (plain == typeof(List<Limit>))
                return new List<Limit> { (Limit)Fill(typeof(Limit), kind, n), (Limit)Fill(typeof(Limit), kind, n) };
            Check.True(plain == typeof(LastData) || plain == typeof(Reading) || plain == typeof(Limit)
                || plain == typeof(ForecastMemory), "no test value for " + plain.Name);
            object made = Activator.CreateInstance(plain);
            foreach (FieldInfo f in plain.GetFields()) f.SetValue(made, Fill(f.FieldType, kind, n));
            return made;
        }

        // Compares field by field. Times must keep their ticks and come back as UTC.
        private static void Same(object expected, object actual, string what)
        {
            if (expected == null || actual == null)
            {
                Check.True(expected == null && actual == null,
                    what + (actual == null ? " is missing" : " should be null"));
                return;
            }
            Check.Equal(expected.GetType(), actual.GetType(), what + " type");
            if (expected is DateTime)
            {
                Check.Equal(((DateTime)expected).Ticks, ((DateTime)actual).Ticks, what + " ticks");
                Check.Equal(DateTimeKind.Utc, ((DateTime)actual).Kind, what + " kind");
            }
            else if (expected is int || expected is double || expected is string || expected is bool || expected is Point)
                Check.Equal(expected, actual, what);
            else if (expected is IDictionary)
            {
                var a = (IDictionary)expected;
                var b = (IDictionary)actual;
                Check.Equal(a.Count, b.Count, what + " count");
                foreach (object key in a.Keys)
                {
                    Check.True(b.Contains(key), what + " has no " + key);
                    Same(a[key], b[key], what + "[" + key + "]");
                }
            }
            else if (expected is IList)
            {
                var a = (IList)expected;
                var b = (IList)actual;
                Check.Equal(a.Count, b.Count, what + " count");
                for (int i = 0; i < a.Count; i++) Same(a[i], b[i], what + "[" + i + "]");
            }
            else
                foreach (FieldInfo f in expected.GetType().GetFields())
                    Same(f.GetValue(expected), f.GetValue(actual), what + "." + f.Name);
        }
    }
}
