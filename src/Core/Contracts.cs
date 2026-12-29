// The data every feature uses (PLAN.md section 5). Data only, no logic.
// Times are UTC inside the program and become local only when shown.

using System;
using System.Collections.Generic;
using System.Windows;

namespace Campfire
{
    public enum CheckOutcome { Ok, NoLimits, Failed, TimedOut, SignInEnded, ClaudeMissing, ClaudeTooOld, ReportChanged }
    public enum Stage { Low, Medium, High, Exhausted }
    public enum Tone { White, Amber, Red }
    public enum ScreenState { Live, Faded, SignIn, Error }

    public sealed class Limit                 // one limit, as reported
    {
        public string Name;                   // "5-hour", "Weekly", or a model's name
        public double UsedPercent;
        public DateTime? ResetsAtUtc;         // null: no window is running
    }

    public sealed class Reading
    {
        public DateTime TakenAtUtc;
        public Limit FiveHour;                // null: no 5-hour window in the report
        public Limit Weekly;
        public List<Limit> ModelWeekly = new List<Limit>();   // hover text only
        public DateTime? SignInEndsUtc;
    }

    public sealed class CheckResult
    {
        public CheckOutcome Outcome = CheckOutcome.Failed;
        public Reading Reading;               // null unless Outcome is Ok
    }

    public sealed class ForecastMemory        // where the average pace starts
    {
        public DateTime StartUtc;
        public double UsedAtStart;
        public DateTime? ResetsAtUtc;
        public double LastUsed;
    }

    public sealed class LimitView
    {
        public int Left;
        public Tone Tone;
        public string ResetText = "";         // "4h", "6d" or ""
        public bool ResetBright;
    }

    public sealed class ScreenModel           // everything the campfire, window and ring draw
    {
        public ScreenState State = ScreenState.Error;
        public Stage Stage;
        public int Logs;                      // 0 to 7
        public LimitView FiveHour;
        public LimitView Weekly;
        public string PlateText;              // replaces the numbers when not null
        public bool IsNight;                  // 6 PM to 6 AM on the laptop's clock
        public string Message = "";           // the bottom line
        public string HoverText = "";
        public int RingLeft;
        public Tone RingTone;
    }

    public sealed class Settings
    {
        public Dictionary<string, Point> Places = new Dictionary<string, Point>();   // one for each set of screens
        public bool Animation = true;
        public bool AlwaysOnTop;
        public bool? CheckStartsWindow;            // test 3b: null until settled
        public string Scene;                       // its id; null: the first
        public int SceneHours;                     // between changes, 1 to 720; 0: off
        public DateTime? SceneChangedUtc;          // when the time to the next change began
        public List<string> ScenesLeftOut = new List<string>();   // ids that don't take turns
    }
}
