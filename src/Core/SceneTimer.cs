// Which scene to show and when it changes (PLAN.md, section 11, rules 2 to 5). No screen, no clock of its own:
// the time is passed in, and what changes is written into the settings, which the caller saves.

using System;
using System.Collections.Generic;

namespace Campfire
{
    public static class SceneTimer
    {
        public const int MaxHours = 720;

        // The stored scene, or the first when there is none or its name is unknown.
        public static string Shown(Settings settings, IList<string> ids)
        {
            return ids[Math.Max(0, ids.IndexOf(settings.Scene))];
        }

        // The scenes that take turns, in the menu's order: all but those left out, or all when that would be none.
        public static IList<string> TakingTurns(IList<string> leftOut, IList<string> ids)
        {
            var turns = new List<string>();
            foreach (string id in ids)
                if (leftOut == null || !leftOut.Contains(id)) turns.Add(id);
            return turns.Count > 0 ? turns : new List<string>(ids);
        }

        // The next scene that takes turns after the one on show, in the menu's order, then round.
        // The one on show when no other takes turns.
        public static string After(Settings settings, IList<string> ids)
        {
            IList<string> turns = TakingTurns(settings.ScenesLeftOut, ids);
            string shown = Shown(settings, ids);
            int at = ids.IndexOf(shown);
            for (int step = 1; step < ids.Count; step++)
            {
                string id = ids[(at + step) % ids.Count];
                if (turns.Contains(id)) return id;
            }
            return shown;
        }

        // Ticks or unticks a scene. The last ticked one stays ticked. The time is left as it is.
        public static void SetTurn(Settings settings, IList<string> ids, string id, bool takesTurns)
        {
            IList<string> turns = TakingTurns(settings.ScenesLeftOut, ids);
            if (!ids.Contains(id) || (!takesTurns && turns.Count == 1 && turns[0] == id)) return;
            var leftOut = new List<string>();
            foreach (string other in settings.ScenesLeftOut ?? new List<string>())
                if (!ids.Contains(other)) leftOut.Add(other);      // perhaps a scene of another version
            foreach (string known in ids)
                if (!(known == id ? takesTurns : turns.Contains(known))) leftOut.Add(known);
            settings.ScenesLeftOut = leftOut;
        }

        // Moves on by one, never by several, when the time has passed. True when the settings changed.
        public static bool Advance(Settings settings, IList<string> ids, DateTime nowUtc)
        {
            if (!Cycles(settings, ids)) return false;
            DateTime? changed = settings.SceneChangedUtc;
            if (changed == null || nowUtc < changed.Value)     // not counting yet, or the clock was set back
            {
                settings.SceneChangedUtc = nowUtc;
                return true;
            }
            if (nowUtc - changed.Value < TimeSpan.FromHours(settings.SceneHours)) return false;
            Choose(settings, After(settings, ids), nowUtc);
            return true;
        }

        // By hand: the time starts again and cycling stays as it is.
        public static void Choose(Settings settings, string id, DateTime nowUtc)
        {
            settings.Scene = id;
            settings.SceneChangedUtc = nowUtc;
        }

        // 0 is off. The time starts again.
        public static void SetHours(Settings settings, int hours, DateTime nowUtc)
        {
            if (hours < 0 || hours > MaxHours) throw new ArgumentOutOfRangeException("hours");
            settings.SceneHours = hours;
            settings.SceneChangedUtc = nowUtc;
        }

        // When the next change is due, or null when nothing will change.
        public static DateTime? Due(Settings settings, IList<string> ids)
        {
            if (!Cycles(settings, ids) || settings.SceneChangedUtc == null) return null;
            return settings.SceneChangedUtc.Value.AddHours(settings.SceneHours);
        }

        private static bool Cycles(Settings settings, IList<string> ids)
        {
            return settings.SceneHours > 0 && After(settings, ids) != Shown(settings, ids);
        }
    }
}
