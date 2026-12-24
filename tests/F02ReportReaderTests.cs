using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace Campfire.Tests
{
    /// <summary>
    /// F02: a report becomes the right result, and never a guessed number. All data is made up.
    /// JSON in this file is written with ' in place of ". Read() swaps them.
    /// </summary>
    public static class F02ReportReaderTests
    {
        private static readonly DateTime Now = At(1, 12);

        private const string Session = "{'kind':'session','group':'session','percent':30,'resets_at':'2030-01-01T15:00:00+00:00','scope':null,'severity':'normal','is_active':false}";
        private const string Weekly = "{'kind':'weekly_all','group':'weekly','percent':60,'resets_at':'2030-01-05T08:00:00+00:00','scope':null,'severity':'normal','is_active':true}";
        private const string Both = "[" + Session + "," + Weekly + "]";
        private const string Future = "'2030-01-20T00:00:00Z'";
        private const string Past = "'2030-01-01T09:00:00Z'";
        private const string ErrorLine = "{'type':'result','is_error':true}";

        // Percentages that must be refused. null means that the key is missing.
        private static readonly string[] BadPercents =
            { null, "null", "'30'", "''", "true", "false", "{}", "[]", "[30]", "-1", "-0.5" };

        // Dates in the accepted shape, each with the UTC time it stands for.
        private static readonly Dictionary<string, DateTime> GoodDates = new Dictionary<string, DateTime>
        {
            { "2030-01-01T15:00:00Z", At(1, 15) },
            { "2030-01-01T15:00:00+00:00", At(1, 15) },
            { "2030-01-01T20:30:00+05:30", At(1, 15) },
            { "2030-01-01T07:00:00-08:00", At(1, 15) },
            { "2030-01-02T05:00:00+14:00", At(1, 15) },
            { "2030-01-01T01:00:00-14:00", At(1, 15) },
            { "2030-01-01T15:00:00.1Z", At(1, 15).AddTicks(1000000) },
            { "2030-01-01T15:00:00.123456+00:00", At(1, 15).AddTicks(1234560) },
            { "2030-01-01T20:30:00.1234567+05:30", At(1, 15).AddTicks(1234567) },
            { "2000-01-01T00:00:00Z", new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc) },       // the earliest one accepted
            { "2028-02-29T23:59:59Z", new DateTime(2028, 2, 29, 23, 59, 59, DateTimeKind.Utc) },   // past, leap day
            { "2099-12-31T23:59:59Z", new DateTime(2099, 12, 31, 23, 59, 59, DateTimeKind.Utc) },  // the last second accepted
            { "2100-01-01T05:29:59+05:30", new DateTime(2099, 12, 31, 23, 59, 59, DateTimeKind.Utc) },   // still 2099 in UTC
        };

        // Text in any other shape, or outside the years 2000 to 2099 in UTC, as it stands between the quotes in the JSON.
        private static readonly string[] BadDates =
        {
            "soon", "2030-01-01", "1893510000", "15:00:00Z",
            "2030-01-01T15:00:00", "2030-01-01T15:00Z", "2030-01-01 15:00:00Z",
            "2030-01-01t15:00:00Z", "2030-01-01T15:00:00z", "2030-1-1T15:00:00Z",
            "2030-01-01T15:00:00+0000", "2030-01-01T15:00:00+00", "2030-01-01T15:00:00 +00:00",
            "2030-01-01T15:00:00+14:01", "2030-01-01T15:00:00-15:00",
            "2030-01-01T15:00:00.Z", "2030-01-01T15:00:00.12345678Z", "2030-01-01T15:00:00,5Z",
            "2030-13-01T15:00:00Z", "2030-02-30T15:00:00Z", "2030-01-01T25:00:00Z", "2030-01-01T15:60:00Z",
            " 2030-01-01T15:00:00Z", "2030-01-01T15:00:00Z ", "2030-01-01T15:00:00Z\\n", "2030-01-01T15:00:00Zx",
            "1999-12-31T23:59:59Z", "2000-01-01T00:00:00+05:30", "0001-01-01T00:00:00Z", "0001-01-01T00:00:00+14:00",
            "2100-01-01T00:00:00Z", "2099-12-31T23:59:59-05:00", "9999-12-31T23:59:59Z",
            "01/01/2030 15:00:00", "\\/Date(1893510000000)\\/"   // Windows' own JSON reader turns this one into a date
        };

        // ---- Samples

        public static void SampleOutcomes()
        {
            var expected = new Dictionary<string, CheckOutcome>
            {
                { "normal", CheckOutcome.Ok }, { "limits-null", CheckOutcome.NoLimits },
                { "rate-limits-null", CheckOutcome.NoLimits }, { "no-session", CheckOutcome.Ok },
                { "empty-resets-at", CheckOutcome.Ok }, { "model-weekly", CheckOutcome.Ok },
                { "unknown-kinds-and-fields", CheckOutcome.Ok }, { "broken-line", CheckOutcome.Ok },
                { "changed-format", CheckOutcome.ReportChanged }, { "over-100", CheckOutcome.Ok },
                { "sign-in-ended", CheckOutcome.SignInEnded }
            };
            foreach (var pair in expected) Is(pair.Value, Sample(pair.Key), "sample " + pair.Key);
        }

        public static void SampleNormal()
        {
            Reading r = Ok(Sample("normal"), "normal");
            IsNormal(r, "normal");
            SameTime(At(20, 0), r.SignInEndsUtc, "sign-in end");
        }

        public static void SampleVariations()
        {
            Reading r = Ok(Sample("no-session"), "no-session");
            Check.True(r.FiveHour == null, "no-session: FiveHour must be null");
            IsLimit(r.Weekly, "Weekly", 60, At(5, 8), "no-session");

            r = Ok(Sample("empty-resets-at"), "empty-resets-at");
            IsLimit(r.FiveHour, "5-hour", 0, null, "empty-resets-at");
            IsLimit(r.Weekly, "Weekly", 60, At(5, 8), "empty-resets-at");

            r = Ok(Sample("model-weekly"), "model-weekly");
            IsLimit(r.FiveHour, "5-hour", 30, At(1, 15), "model-weekly");
            IsLimit(r.Weekly, "Weekly", 60, At(5, 8), "model-weekly");
            Check.Equal(1, r.ModelWeekly.Count, "model-weekly count");
            IsLimit(r.ModelWeekly[0], "Example", 10, At(6, 8), "model-weekly");
            SameTime(At(18, 0), r.SignInEndsUtc, "model-weekly sign-in end");

            IsNormal(Ok(Sample("unknown-kinds-and-fields"), "unknown"), "unknown-kinds-and-fields");
            IsNormal(Ok(Sample("broken-line"), "broken"), "broken-line");

            r = Ok(Sample("over-100"), "over-100");
            IsLimit(r.FiveHour, "5-hour", 130, At(1, 15), "over-100");
            IsLimit(r.Weekly, "Weekly", 100.5, At(5, 8), "over-100");
        }

        // ---- Which outcome, first match wins

        public static void NoOutputIsFailed()
        {
            foreach (string output in new[] { null, "", " ", "\n", " \t\r\n\r\n ", "\uFEFF", "\uFEFF \r\n" })
                Is(CheckOutcome.Failed, output, "empty output");
        }

        public static void IsErrorBeatsEverything()
        {
            string end = "\n{'type':'result','is_error':true,'credential_expires_at':" + Past + "}";
            foreach (string limits in new[] { Both, "null", "[]", "[5]", "'x'" })
                Is(CheckOutcome.Failed, Usage(limits) + end, "is_error with limits " + limits);
            Is(CheckOutcome.Failed, ErrorLine, "is_error without a usage line");
            Is(CheckOutcome.Failed, "{'type':'assistant','usage_report':null}" + end, "is_error with a null report");
        }

        public static void OnlyTrueIsAnError()
        {
            foreach (string value in new[] { "false", "null", "'true'", "1", "0", "{}", "[true]" })
                IsNormal(Ok(Usage(Both) + "\n{'type':'result','is_error':" + value + "}", value), "is_error " + value);
            IsNormal(Ok(Usage(Both) + "\n{'type':'result'}", "no is_error"), "no is_error");
            IsNormal(Ok(Usage(Both) + "\n{'type':'result','is_error':false,'extra':{'is_error':true}}", "nested"), "nested is_error");
        }

        public static void NoUsageLineIsReportChanged()
        {
            string report = "'usage_report':{'rate_limits':{'limits':" + Both + "}}";
            foreach (string output in new[]
            {
                "Current session: 30% used", "{'type':'assistant','usa", "{}", Result(Past),
                "{'type':'assistant','message':{'content':[]}}",
                "{'type':'assistant','message':{" + report + "}}",
                "{'type':'result','is_error':false," + report + "}",
                "{'type':'user'," + report + "}",
                "{'type':'assistant','rate_limits':{'limits':" + Both + "}}"
            })
                Is(CheckOutcome.ReportChanged, output, output);
        }

        public static void WrongLevelsAreReportChanged()
        {
            // A passed sign-in date must not hide a changed report.
            foreach (string end in new[] { Result(Future), Result(Past) })
            {
                foreach (string report in new[] { "null", "1", "'x'", "''", "[]", "true", "{}", "{'limits':" + Both + "}" })
                    Is(CheckOutcome.ReportChanged, "{'type':'assistant','usage_report':" + report + "}\n" + end, "usage_report " + report);
                foreach (string rates in new[] { "1", "0", "'x'", "''", "[]", "false", "{}", "{'extra_usage':null}" })
                    Is(CheckOutcome.ReportChanged, UsageRates(rates) + "\n" + end, "rate_limits " + rates);
                foreach (string limits in new[] { "1", "0", "'x'", "''", "false", "{}", Session })
                    Is(CheckOutcome.ReportChanged, Usage(limits) + "\n" + end, "limits " + limits);
            }
        }

        public static void NoLimitsOrSignInEnded()
        {
            foreach (string usage in new[] { Usage("null"), Usage("[]"), UsageRates("null") })
            {
                Is(CheckOutcome.NoLimits, usage, "no result line");
                foreach (string date in new[] { null, "null", "''", "'2029-01-01'", "'1893488400'", "'1999-12-31T23:59:59Z'", "1", "true", "{}", Future,
                    "'2030-01-01T12:00:01Z'", "'2030-01-01T17:30:01+05:30'", "1893499201", "1893499200001" })
                    Is(CheckOutcome.NoLimits, usage + "\n" + Result(date), "sign-in end " + date);
                foreach (string date in new[] { Past, "'2030-01-01T12:00:00Z'", "'2030-01-01T17:30:00+05:30'",
                    "1893499200", "1893499200000", "1893488400" })
                    Is(CheckOutcome.SignInEnded, usage + "\n" + Result(date), "sign-in end " + date);
            }
        }

        public static void GoodLimitsWithAPassedSignInDateAreOk()
        {
            Reading r = Ok(Report(Both, Past), "passed date");
            IsNormal(r, "passed date");
            SameTime(At(1, 9), r.SignInEndsUtc, "passed date");
        }

        // ---- Lines

        public static void OtherLinesAreSkipped()
        {
            string bad = "'usage_report':null,'is_error':true}";
            foreach (string line in new[]
            {
                "", "   ", "plain text 99%", "{'type':'result','is_error':true", "{'type':'assistant','usage_report':{",
                "null", "42", "true", "'text'", "[]", "[" + ErrorLine + "]", "{}",
                "{" + bad, "{'type':null," + bad, "{'type':1," + bad, "{'type':['result']," + bad,
                "{'type':'system'," + bad, "{'type':'Assistant'," + bad, "{'type':'RESULT'," + bad, "{'type':'result '," + bad,
                "{'type':'assistant','message':{'usage_report':null}}",
                "{'type':'system','deep':" + new string('[', 5000) + new string(']', 5000) + "}"
            })
            {
                Reading r = Ok(line + "\n" + Usage(Both) + "\n" + line + "\n" + Result(Future) + "\n" + line, "with line " + line);
                IsNormal(r, "with line " + line);
                SameTime(At(20, 0), r.SignInEndsUtc, "with line " + line);
            }
        }

        public static void LineEndsAndSurroundings()
        {
            string lf = Usage(Both) + "\n\n" + Result(Future);
            string crlf = lf.Replace("\n", "\r\n");
            foreach (string output in new[] { lf, lf + "\n", crlf, crlf + "\r\n", "\uFEFF" + lf, "\uFEFF" + crlf,
                " \r\n\t" + lf + " \n ", "  " + lf.Replace("\n", "  \n  "), Result(Future) + "\n" + Usage(Both) })
            {
                Reading r = Ok(output, "line ends");
                IsNormal(r, "line ends");
                SameTime(At(20, 0), r.SignInEndsUtc, "line ends");
            }
        }

        public static void LastUsageLineWins()
        {
            string other = Usage("[" + Entry("weekly_all", "99", "null") + "]");
            IsNormal(Ok(other + "\n" + Usage(Both), "two usage lines"), "two usage lines");
            IsNormal(Ok("{'type':'assistant','usage_report':null}\n" + Usage(Both), "null, then good"), "null, then good");
            Is(CheckOutcome.ReportChanged, Usage(Both) + "\n{'type':'assistant','usage_report':null}", "good, then null");
            Is(CheckOutcome.NoLimits, Usage(Both) + "\n" + Usage("null"), "good, then limits null");
        }

        public static void LastResultLineWins()
        {
            string good = Usage(Both) + "\n";
            Reading r = Ok(good + ErrorLine + "\n" + Result(Past) + "\n" + Result(Future), "last result");
            SameTime(At(20, 0), r.SignInEndsUtc, "last result");
            r = Ok(good + Result(Future) + "\n" + Result(null), "last result has no date");
            SameTime(null, r.SignInEndsUtc, "last result has no date");
            Is(CheckOutcome.Failed, good + Result(Future) + "\n" + ErrorLine, "last result is an error");
        }

        public static void NoResultLineIsStillOk()
        {
            Reading r = Ok(Usage(Both), "no result line");
            IsNormal(r, "no result line");
            SameTime(null, r.SignInEndsUtc, "no result line");
        }

        // Cut a good report short at every character: nothing is read until its line is complete.
        public static void CutShortNeverThrowsOrGuesses()
        {
            string usage = Usage(Both), whole = usage + "\n" + Result(Future);
            for (int length = 1; length <= whole.Length; length++)
                Is(length < usage.Length ? CheckOutcome.ReportChanged : CheckOutcome.Ok,
                    whole.Substring(0, length), "cut at " + length);
        }

        // ---- Entries

        public static void BadElementsAreReportChanged()
        {
            foreach (string bad in new[] { "null", "5", "'session'", "true", "[]", "{}", "{'group':'weekly','percent':5}",
                "{'kind':null}", "{'kind':1}", "{'kind':{}}", "{'kind':['session']}" })
            {
                Is(CheckOutcome.ReportChanged, Usage("[" + bad + "," + Session + "," + Weekly + "]"), "first element " + bad);
                Is(CheckOutcome.ReportChanged, Usage("[" + Session + "," + Weekly + "," + bad + "]"), "last element " + bad);
            }
        }

        public static void MissingAndDoubleEntries()
        {
            string model = Model("'Example'", "10", Future);
            foreach (string list in new[] { Session, Session + "," + model, Both.Trim('[', ']') + "," + Session,
                Both.Trim('[', ']') + "," + Weekly, Session + "," + Weekly.Replace("weekly_all", "Weekly_All") })
                Is(CheckOutcome.ReportChanged, Usage("[" + list + "]"), list);
            IsNormal(Ok(Usage("[" + Weekly + "," + Session + "]"), "other order"), "other order");
        }

        // Without a session entry, any group but "weekly" may be the 5-hour limit under a new name.
        public static void NoSessionEntry()
        {
            string odd = ",{'kind':'new','group':'weekly','percent':'many','resets_at':'soon'}";
            foreach (string other in new[] { "", ",{'kind':'new','group':'weekly'}", odd, odd + odd })
                IsWeeklyOnly(Ok(Usage("[" + Weekly + other + "]"), "no session" + other), "no session" + other);

            // The group of weekly_all itself doesn't count.
            foreach (string group in new[] { "'session'", "'other'", "null" })
                IsWeeklyOnly(Ok(Usage("[" + Weekly.Replace("'group':'weekly'", "'group':" + group) + "]"), group), "weekly_all in group " + group);

            Reading r = Ok(Usage("[" + Weekly + "," + Model("'Example'", "10", Future) + "]"), "no session, one model");
            Check.True(r.FiveHour == null, "no session, one model: FiveHour must be null");
            Check.Equal(1, r.ModelWeekly.Count, "no session, one model: count");
        }

        public static void RenamedSessionIsReportChanged()
        {
            foreach (string group in new[] { null, "null", "'session'", "'Session'", "'five_hour'", "'Weekly'", "' weekly'", "''",
                "5", "true", "{}", "['weekly']" })
            {
                string entry = "{'kind':'five_hour'" + Field("group", group) + ",'percent':30,'resets_at':'2030-01-01T15:00:00Z'}";
                Is(CheckOutcome.ReportChanged, Usage("[" + Weekly + "," + entry + "]"), "no session, after: " + entry);
                Is(CheckOutcome.ReportChanged, Usage("[" + entry + "," + Weekly + "]"), "no session, before: " + entry);
                IsNormal(Ok(Usage("[" + entry + "," + Session + "," + Weekly + "]"), entry), "with session: " + entry);
            }
        }

        public static void UnknownEntriesAreIgnored()
        {
            string odd = ",'percent':'many','resets_at':'soon'}";
            string named = "'scope':{'model':{'display_name':'Example'}}";
            foreach (string entry in new[]
            {
                "{'kind':'new'" + odd, "{'kind':''" + odd, "{'kind':'new','group':'session'" + odd,
                "{'kind':'new','group':'weekly'" + odd, "{'kind':'new','percent':99," + named + "}",
                "{'kind':'new','group':'Weekly','percent':99," + named + "}",
                "{'kind':'new','group':null,'percent':99," + named + "}",
                "{'kind':'new','group':'session','percent':99," + named + "}",
                Scoped("null"), Scoped("'Example'"), Scoped("['Example']"), Scoped("5"), Scoped("{}"),
                Model("null", "99", Future), Model("5", "99", Future), Model("true", "99", Future),
                Model("''", "99", Future), Model("'  '", "99", Future), Model("['Example']", "99", Future),
                Model("{}", "99", Future), Model("{'id':'Example'}", "99", Future),
                Model("{'id':'Example','display_name':' ','name':''}", "99", Future),
                Model("{'display_name':5,'name':null}", "99", Future)
            })
                IsNormal(Ok(Usage("[" + entry + "," + Session + "," + Weekly + "," + entry + "]"), entry), entry);
        }

        public static void UnusedFieldsAreIgnored()
        {
            const string scope = "'scope':{'model':{'display_name':'Example'}},'severity':5,'is_active':'x','new':[1]}";
            string limits = "[{'kind':'session','group':'weekly','percent':30,'resets_at':'2030-01-01T15:00:00Z'," + scope +
                ",{'kind':'weekly_all','group':'session','percent':60,'resets_at':'2030-01-05T08:00:00Z'," + scope + "]";
            IsNormal(Ok("{'type':'assistant','new':1,'usage_report':{'new':2,'rate_limits':{'new':3,'limits':" + limits +
                ",'extra_usage':{'is_enabled':true,'utilization':99}}}}", "unused fields"), "unused fields");
        }

        public static void ModelNames()
        {
            foreach (string model in new[]
            {
                "'Example'", "'  Example '", "{'id':null,'display_name':'Example'}", "{'display_name':' Example '}",
                "{'id':'x','display_name':'Example','name':'Other'}", "{'display_name':null,'name':'Example'}",
                "{'display_name':' ','name':' Example '}", "{'display_name':5,'name':'Example'}", "{'name':'Example'}"
            })
            {
                Reading r = Ok(WithModels(Model(model, "10", Future)), model);
                IsNormalMain(r, model);
                Check.Equal(1, r.ModelWeekly.Count, "count for " + model);
                IsLimit(r.ModelWeekly[0], "Example", 10, At(20, 0), model);
            }
        }

        public static void ModelsKeepOrderAndDuplicates()
        {
            Reading r = Ok(Usage("[" + Model("'B'", "1", Future) + "," + Weekly + "," + Model("'A'", "120.5", "null") + "," +
                Session + "," + Model("'B'", "3", "''").Replace("weekly_scoped", "another_kind") + "]"), "models");
            IsNormalMain(r, "models");
            Check.Equal(3, r.ModelWeekly.Count, "models count");
            IsLimit(r.ModelWeekly[0], "B", 1, At(20, 0), "first model");
            IsLimit(r.ModelWeekly[1], "A", 120.5, null, "second model");
            IsLimit(r.ModelWeekly[2], "B", 3, null, "third model");
        }

        public static void BadModelEntriesAreLeftOut()
        {
            var bad = new List<string>();
            foreach (string percent in BadPercents) bad.Add(Model("'Bad'", percent, Future));
            foreach (string date in BadDates) bad.Add(Model("'Bad'", "10", "'" + date + "'"));
            foreach (string date in new[] { null, "1893510000", "true", "{}", "[]" }) bad.Add(Model("'Bad'", "10", date));
            foreach (string entry in bad)
            {
                Reading r = Ok(WithModels(entry + "," + Model("'Example'", "10", Future)), entry);
                IsNormalMain(r, entry);
                Check.Equal(1, r.ModelWeekly.Count, "count with " + entry);
                Check.Equal("Example", r.ModelWeekly[0].Name, "model kept with " + entry);
            }
        }

        // ---- percent

        public static void PercentIsKeptAsReported()
        {
            var good = new Dictionary<string, double>
            {
                { "0", 0 }, { "0.0", 0 }, { "30", 30 }, { "12.5", 12.5 }, { "33.333333333", 33.333333333 }, { "99.99", 99.99 },
                { "100", 100 }, { "130", 130 }, { "3e1", 30 }, { "1.25E+1", 12.5 }, { "5e-1", 0.5 }, { "1e30", 1e30 }
            };
            foreach (var pair in good)
            {
                Reading r = Ok(Usage("[" + Entry("session", pair.Key, "null") + "," + Entry("weekly_all", pair.Key, "null") + "," +
                    Model("'Example'", pair.Key, "null") + "]"), "percent " + pair.Key);
                IsLimit(r.FiveHour, "5-hour", pair.Value, null, "percent " + pair.Key);
                IsLimit(r.Weekly, "Weekly", pair.Value, null, "percent " + pair.Key);
                Check.Equal(1, r.ModelWeekly.Count, "model with percent " + pair.Key);
                IsLimit(r.ModelWeekly[0], "Example", pair.Value, null, "percent " + pair.Key);
            }
        }

        public static void BadPercentIsReportChanged()
        {
            var bad = new List<string>(BadPercents) { "NaN", "Infinity", "-Infinity", "1e999" };
            foreach (string percent in bad)
            {
                Is(CheckOutcome.ReportChanged, Usage("[" + Entry("session", percent, "null") + "," + Weekly + "]"), "session percent " + percent);
                Is(CheckOutcome.ReportChanged, Usage("[" + Session + "," + Entry("weekly_all", percent, "null") + "]"), "weekly percent " + percent);
            }
        }

        // ---- resets_at and credential_expires_at

        public static void GoodDatesBecomeUtc()
        {
            foreach (var pair in GoodDates)
            {
                string date = "'" + pair.Key + "'";
                Reading r = Ok(Dated(date) + "\n" + Result(date), date);
                HasResets(r, pair.Value, date);
                SameTime(pair.Value, r.SignInEndsUtc, "sign-in end " + date);
            }
        }

        public static void NoResetTimeKeepsTheLimit()
        {
            foreach (string date in new[] { "null", "''", "' '", "' \\t '" })
                HasResets(Ok(Dated(date), "resets_at " + date), null, "resets_at " + date);
        }

        public static void BadResetTimeIsReportChanged()
        {
            var bad = new List<string> { null, "1893510000", "0", "true", "false", "{}", "[]" };   // null: no key
            foreach (string date in BadDates) bad.Add("'" + date + "'");
            foreach (string date in bad)
            {
                Is(CheckOutcome.ReportChanged, Usage("[" + Entry("session", "30", date) + "," + Weekly + "]"), "session resets_at " + date);
                Is(CheckOutcome.ReportChanged, Usage("[" + Session + "," + Entry("weekly_all", "60", date) + "]"), "weekly resets_at " + date);
            }
        }

        public static void SignInEndAsANumber()
        {
            var good = new Dictionary<string, DateTime>
            {
                { "1893456000", At(1, 0) }, { "1893456000000", At(1, 0) }, { "1893456000123", At(1, 0).AddMilliseconds(123) },
                { "1000000000", new DateTime(2001, 9, 9, 1, 46, 40, DateTimeKind.Utc) },
                { "1000000000000", new DateTime(2001, 9, 9, 1, 46, 40, DateTimeKind.Utc) },
                { "99999999999", new DateTime(5138, 11, 16, 9, 46, 39, DateTimeKind.Utc) },
                { "99999999999999", new DateTime(5138, 11, 16, 9, 46, 39, 999, DateTimeKind.Utc) }
            };
            foreach (var pair in good)
                SameTime(pair.Value, Ok(Report(Both, pair.Key), pair.Key).SignInEndsUtc, "sign-in end " + pair.Key);
        }

        public static void BadSignInEndIsNull()
        {
            var bad = new List<string> { null, "null", "''", "' '", "true", "false", "{}", "[]", "[1893456000]", "0", "-1893456000",
                "999999999", "100000000000", "999999999999", "100000000000000", "1893456000.5", "1893456000000.5",
                "99999999999999999999999999", "1e300" };
            foreach (string date in BadDates) bad.Add("'" + date + "'");
            foreach (string date in bad)
            {
                Reading r = Ok(Report(Both, date), "sign-in end " + date);
                IsNormal(r, "sign-in end " + date);
                SameTime(null, r.SignInEndsUtc, "sign-in end " + date);
            }
        }

        // In UTC this falls after the year 9999. The contract only says: never throw.
        public static void DateAfterTheEndOfTimeDoesNotThrow()
        {
            const string date = "'9999-12-31T23:59:59-14:00'";
            Read(Dated(date) + "\n" + Result(date), date);
        }

        // ---- Safety

        public static void TextIsNeverReadForNumbers()
        {
            const string text = "Current session: 71% used, resets 2030-01-09T09:00:00Z. Current week: 82% used. credential_expires_at 1893456000";
            string message = "'message':{'content':[{'type':'text','text':'" + text + "'}]},";
            string end = "\n{'type':'result','is_error':false,'result':'" + text + "'}";
            Reading r = Ok(Usage(Both).Replace("'usage_report'", message + "'usage_report'") + end, "other numbers in the text");
            IsNormal(r, "other numbers in the text");
            SameTime(null, r.SignInEndsUtc, "date in the text");
            foreach (string usage in new[] { Usage("null"), Usage("[]"), UsageRates("null") })
                Is(CheckOutcome.NoLimits, usage.Replace("'usage_report'", message + "'usage_report'") + end, "numbers only in the text");
            Is(CheckOutcome.ReportChanged, "{'type':'assistant'," + message + "'new':1}" + end, "text without a report");
        }

        public static void WindowsCultureDoesNotMatter()
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                foreach (string name in new[] { "de-DE", "ar-SA", "th-TH" })   // decimal comma, then two other calendars
                {
                    Thread.CurrentThread.CurrentCulture = new CultureInfo(name);
                    Reading r = Ok(Usage("[" + Entry("session", "12.5", "'2030-01-01T20:30:00.5+05:30'") + "," + Weekly + "]") +
                        "\n" + Result(Future), name);
                    IsLimit(r.FiveHour, "5-hour", 12.5, At(1, 15).AddMilliseconds(500), name);
                    IsLimit(r.Weekly, "Weekly", 60, At(5, 8), name);
                    SameTime(At(20, 0), r.SignInEndsUtc, name);
                }
            }
            finally { Thread.CurrentThread.CurrentCulture = before; }
        }

        public static void ManyLines()
        {
            var many = new StringBuilder();
            for (int i = 0; i < 20000; i++) many.Append("{'type':'system','step':").Append(i).Append("}\n");
            IsNormal(Ok(many + Usage(Both) + "\n" + many + Result(Future), "many lines"), "many lines");
        }

        public static void VeryLongLines()
        {
            string pad = "{'pad':'" + new string('x', 2097152) + "',";
            Reading r = Ok(pad + "'type':'system'}\n" + pad + Usage(Both).Substring(1) + "\n" + pad + Result(Future).Substring(1), "long lines");
            IsNormal(r, "long lines");
            SameTime(At(20, 0), r.SignInEndsUtc, "long lines");
        }

        // ---- Building reports

        private static DateTime At(int day, int hour) { return new DateTime(2030, 1, day, hour, 0, 0, DateTimeKind.Utc); }

        private static string Sample(string name)
        {
            return File.ReadAllText(Path.Combine(TestRunner.SamplesFolder, "f02-" + name + ".jsonl"), Encoding.UTF8);
        }

        private static string UsageRates(string rateLimits)
        {
            return "{'type':'assistant','usage_report':{'rate_limits':" + rateLimits + "}}";
        }

        private static string Usage(string limits) { return UsageRates("{'limits':" + limits + "}"); }

        private static string Field(string name, string value) { return value == null ? "" : ",'" + name + "':" + value; }

        private static string Result(string signInEnd)
        {
            return "{'type':'result','is_error':false" + Field("credential_expires_at", signInEnd) + "}";
        }

        private static string Report(string limits, string signInEnd) { return Usage(limits) + "\n" + Result(signInEnd); }

        // In all of these, null leaves the key out.
        private static string Entry(string kind, string percent, string resetsAt)
        {
            return "{'kind':'" + kind + "'" + Field("percent", percent) + Field("resets_at", resetsAt) + "}";
        }

        private static string Model(string model, string percent, string resetsAt)
        {
            return "{'kind':'weekly_scoped','group':'weekly'" + Field("percent", percent) + Field("resets_at", resetsAt) +
                ",'scope':{'model':" + model + ",'surface':null}}";
        }

        private static string Scoped(string scope) { return "{'kind':'weekly_scoped','group':'weekly','percent':99,'scope':" + scope + "}"; }

        private static string WithModels(string models) { return Usage("[" + Session + "," + Weekly + "," + models + "]"); }

        // The same reset time on all three kinds of entry.
        private static string Dated(string resetsAt)
        {
            return Usage("[" + Entry("session", "30", resetsAt) + "," + Entry("weekly_all", "60", resetsAt) + "," +
                Model("'Example'", "10", resetsAt) + "]");
        }

        // ---- Checking results

        // Every test reads through here, so the promises that hold for any input are checked each time.
        private static CheckResult Read(string output, string what)
        {
            what = Short(what);
            CheckResult result;
            try { result = ReportReader.Read(output == null ? null : output.Replace('\'', '"'), Now); }
            catch (Exception e) { throw new Exception(what + ": threw " + e.GetType().Name); }

            Check.True(result != null, what + ": no result");
            CheckOutcome o = result.Outcome;
            Check.True(o == CheckOutcome.Ok || o == CheckOutcome.NoLimits || o == CheckOutcome.Failed ||
                o == CheckOutcome.SignInEnded || o == CheckOutcome.ReportChanged, what + ": outcome " + o);
            Check.Equal(o == CheckOutcome.Ok, result.Reading != null, what + ": has a reading (" + o + ")");
            if (result.Reading != null)
            {
                SameTime(Now, result.Reading.TakenAtUtc, what + ": TakenAtUtc");
                Check.True(result.Reading.Weekly != null, what + ": Ok without Weekly");
                Check.True(result.Reading.ModelWeekly != null, what + ": ModelWeekly is null");
            }
            return result;
        }

        private static void Is(CheckOutcome expected, string output, string what)
        {
            Check.Equal(expected, Read(output, what).Outcome, Short(what));
        }

        private static Reading Ok(string output, string what)
        {
            CheckResult result = Read(output, what);
            Check.Equal(CheckOutcome.Ok, result.Outcome, Short(what));
            return result.Reading;
        }

        private static void IsNormalMain(Reading r, string what)
        {
            IsLimit(r.FiveHour, "5-hour", 30, At(1, 15), what);
            IsLimit(r.Weekly, "Weekly", 60, At(5, 8), what);
        }

        private static void IsNormal(Reading r, string what)
        {
            IsNormalMain(r, what);
            Check.Equal(0, r.ModelWeekly.Count, Short(what) + ": ModelWeekly count");
        }

        private static void IsWeeklyOnly(Reading r, string what)
        {
            Check.True(r.FiveHour == null, Short(what) + ": FiveHour must be null");
            IsLimit(r.Weekly, "Weekly", 60, At(5, 8), what);
            Check.Equal(0, r.ModelWeekly.Count, Short(what) + ": ModelWeekly count");
        }

        private static void HasResets(Reading r, DateTime? expected, string what)
        {
            IsLimit(r.FiveHour, "5-hour", 30, expected, what);
            IsLimit(r.Weekly, "Weekly", 60, expected, what);
            Check.Equal(1, r.ModelWeekly.Count, what + ": ModelWeekly count");
            IsLimit(r.ModelWeekly[0], "Example", 10, expected, what);
        }

        private static void IsLimit(Limit limit, string name, double used, DateTime? resetsAtUtc, string what)
        {
            what = Short(what) + ": " + name;
            Check.True(limit != null, what + " is missing");
            Check.Equal(name, limit.Name, what + " name");
            Check.True(Math.Abs(used - limit.UsedPercent) <= 1e-9, what + ": expected " + used + ", got " + limit.UsedPercent);
            SameTime(resetsAtUtc, limit.ResetsAtUtc, what + " reset");
        }

        private static void SameTime(DateTime? expected, DateTime? actual, string what)
        {
            Check.Equal(Show(expected), Show(actual), Short(what));   // "o" shows every tick, and Z only for Utc
        }

        private static string Show(DateTime? time)
        {
            return time.HasValue ? time.Value.ToString("o", CultureInfo.InvariantCulture) : "null";
        }

        private static string Short(string what) { return what.Length <= 160 ? what : what.Substring(0, 160) + "..."; }
    }
}
