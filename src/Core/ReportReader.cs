// Turns Claude Code's usage report into a reading, or the reason there is none.
// Numbers come only from the data fields, never from the report's text (SPEC.md sections 6 and 14).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Campfire
{
    public static class ReportReader
    {
        private static readonly Regex TimeShape = new Regex(
            @"\A[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(\.[0-9]{1,7})?(Z|[+-][0-9]{2}:[0-9]{2})\z");

        public static CheckResult Read(string output, DateTime nowUtc)
        {
            string text = (output ?? "").Trim().TrimStart('\uFEFF').Trim();
            if (text.Length == 0) return Without(CheckOutcome.Failed);

            Dictionary<string, object> usageLine, resultLine;
            bool signedOut;
            FindLines(text, out usageLine, out resultLine, out signedOut);

            if (true.Equals(Field(resultLine, "is_error"))) return Without(CheckOutcome.Failed);
            if (signedOut) return Without(CheckOutcome.SignInEnded);

            var report = Field(usageLine, "usage_report") as Dictionary<string, object>;
            if (report == null || !report.ContainsKey("rate_limits")) return Without(CheckOutcome.ReportChanged);

            DateTime? signInEnds = SignInEnd(Field(resultLine, "credential_expires_at"));
            CheckOutcome noLimits = signInEnds <= nowUtc ? CheckOutcome.SignInEnded : CheckOutcome.NoLimits;

            if (report["rate_limits"] == null) return Without(noLimits);
            var rateLimits = report["rate_limits"] as Dictionary<string, object>;
            if (rateLimits == null || !rateLimits.ContainsKey("limits")) return Without(CheckOutcome.ReportChanged);

            if (rateLimits["limits"] == null) return Without(noLimits);
            var entries = rateLimits["limits"] as IList;
            if (entries == null) return Without(CheckOutcome.ReportChanged);
            if (entries.Count == 0) return Without(noLimits);

            Reading reading = ReadEntries(entries);
            if (reading == null) return Without(CheckOutcome.ReportChanged);
            reading.TakenAtUtc = nowUtc;
            reading.SignInEndsUtc = signInEnds;
            return new CheckResult { Outcome = CheckOutcome.Ok, Reading = reading };
        }

        private static CheckResult Without(CheckOutcome outcome)
        {
            return new CheckResult { Outcome = outcome };
        }

        // The last line of each kind wins. Lines that can't be read are skipped.
        // Signed out: the usage command ran, but there is no report and no sign-in end date.
        private static void FindLines(string text, out Dictionary<string, object> usageLine,
            out Dictionary<string, object> resultLine, out bool signedOut)
        {
            bool commandRan = false, reportSeen = false;
            usageLine = null;
            resultLine = null;
            var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            foreach (string line in text.Split('\n'))
            {
                Dictionary<string, object> data;
                try { data = json.DeserializeObject(line.Trim()) as Dictionary<string, object>; }
                catch (Exception) { continue; }

                string type = Field(data, "type") as string;
                if (type == "assistant" && data.ContainsKey("usage_report")) usageLine = data;
                if (type == "result") resultLine = data;

                var command = Field(data, "local_command_run") as Dictionary<string, object>;
                if (type == "assistant" && "usage".Equals(Field(command, "command"))) commandRan = true;
                if (data != null && data.ContainsKey("usage_report")) reportSeen = true;
            }
            signedOut = commandRan && !reportSeen && resultLine != null
                && !resultLine.ContainsKey("credential_expires_at");
        }

        // Null when any part of the main limits can't be trusted.
        private static Reading ReadEntries(IList entries)
        {
            var reading = new Reading();
            bool maybeSession = false;
            foreach (object item in entries)
            {
                var entry = item as Dictionary<string, object>;
                string kind = Field(entry, "kind") as string;
                if (kind == null) return null;

                if (kind == "session")
                {
                    if (reading.FiveHour != null) return null;
                    reading.FiveHour = ReadLimit(entry, "5-hour");
                    if (reading.FiveHour == null) return null;
                }
                else if (kind == "weekly_all")
                {
                    if (reading.Weekly != null) return null;
                    reading.Weekly = ReadLimit(entry, "Weekly");
                    if (reading.Weekly == null) return null;
                }
                else
                {
                    string group = Field(entry, "group") as string;
                    if (group != "weekly") maybeSession = true;

                    // A limit for one model is only hover text, so a bad one is left out.
                    string model = group == "weekly" ? ModelName(entry) : null;
                    Limit limit = model == null ? null : ReadLimit(entry, model);
                    if (limit != null) reading.ModelWeekly.Add(limit);
                }
            }

            // A renamed session limit must not look like "no 5-hour window", which shows 100% left.
            if (reading.FiveHour == null && maybeSession) return null;
            return reading.Weekly == null ? null : reading;
        }

        // Null when the percentage or the reset time can't be trusted.
        private static Limit ReadLimit(Dictionary<string, object> entry, string name)
        {
            double? used = Number(Field(entry, "percent"));
            if (!(used >= 0) || double.IsInfinity(used.Value)) return null;

            if (!entry.ContainsKey("resets_at")) return null;
            object resets = entry["resets_at"];
            string resetsText = resets as string;
            bool noWindow = resets == null || (resetsText != null && resetsText.Trim().Length == 0);
            DateTime? resetsAt = Time(resetsText);
            if (!noWindow && resetsAt == null) return null;

            return new Limit { Name = name, UsedPercent = used.Value, ResetsAtUtc = resetsAt };
        }

        private static string ModelName(Dictionary<string, object> entry)
        {
            object model = Field(Field(entry, "scope") as Dictionary<string, object>, "model");
            var parts = model as Dictionary<string, object>;
            return NotBlank(model) ?? NotBlank(Field(parts, "display_name")) ?? NotBlank(Field(parts, "name"));
        }

        private static string NotBlank(object value)
        {
            string text = value as string;
            return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        }

        // The real shape hasn't been seen: accepts a time, Unix seconds or Unix milliseconds.
        private static DateTime? SignInEnd(object value)
        {
            double? number = Number(value);
            if (number == null) return Time(value as string);
            if (number != Math.Floor(number.Value)) return null;

            var epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            if (number >= 1e9 && number < 1e11) return epoch.AddSeconds(number.Value);
            if (number >= 1e12 && number < 1e14) return epoch.AddMilliseconds(number.Value);
            return null;
        }

        // Null for any other shape, and for dates before 2000 or from 2100, which can't be real.
        private static DateTime? Time(string text)
        {
            DateTimeOffset time;
            if (text == null || !TimeShape.IsMatch(text)) return null;
            if (!DateTimeOffset.TryParseExact(text, "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out time)) return null;
            if (time.UtcDateTime.Year < 2000 || time.UtcDateTime.Year >= 2100) return null;
            return time.UtcDateTime;
        }

        private static double? Number(object value)
        {
            if (value is int || value is long || value is decimal || value is double)
                return Convert.ToDouble(value, CultureInfo.InvariantCulture);
            return null;
        }

        private static object Field(Dictionary<string, object> data, string name)
        {
            object value;
            return data != null && data.TryGetValue(name, out value) ? value : null;
        }
    }
}
