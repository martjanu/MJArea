using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// Levels from total XP (docs/design/XP_PLAN.md). No cap: level n -> n+1 needs 10 × (n + 1) XP, so level 1 -> 2 needs 20,
    /// 2 -> 3 needs 30 ... and reaching level L takes 5 × (L × (L + 1) − 2) XP in total. A level is only a number.
    /// XP is kept in quarters (PlayerStats.xpQuarters) because a bot in the room is worth 0.25.
    /// </summary>
    public static class PlayerLevel
    {
        /// <summary>Total XP needed to reach a level (level 1 = 0).</summary>
        public static int TotalFor(int level) { return level <= 1 ? 0 : 5 * (level * (level + 1) - 2); }

        /// <summary>XP from the start of a level to the next one.</summary>
        public static int NeedFor(int level) { return 10 * (level + 1); }

        public static int LevelOf(int quarters)
        {
            float xp = Mathf.Max(0, quarters) / 4f;
            int level = 1;
            while (xp >= TotalFor(level + 1)) level++;
            return level;
        }

        /// <summary>How far into the current level, 0-1.</summary>
        public static float Fraction(int quarters)
        {
            int level = LevelOf(quarters);
            return Mathf.Clamp01((quarters / 4f - TotalFor(level)) / NeedFor(level));
        }

        /// <summary>XP gathered inside the current level (for "12.5 / 50").</summary>
        public static float IntoLevel(int quarters) { return quarters / 4f - TotalFor(LevelOf(quarters)); }

        /// <summary>The local player's level right now.</summary>
        public static int Mine { get { return LevelOf(PlayerStats.Mine.xpQuarters); } }

        /// <summary>XP with at most one decimal: 3.75 -> "3.8", 10 -> "10".</summary>
        public static string Format(float xp)
        {
            float r = Mathf.Round(xp * 10f) / 10f;
            return r.ToString(Mathf.Approximately(r, Mathf.Round(r)) ? "0" : "0.0", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>A rival's level on a name tag / room card: "Tomas  LV 4" (0 = unknown or a bot: just the name).</summary>
        public static string WithLevel(string name, int level) { return level > 0 ? name + "  LV " + level : name; }
    }

    /// <summary>What the last XP award was, for the results card ("+3.8 XP", bar filling from `FromQuarters`).</summary>
    public static class XpAward
    {
        /// <summary>XP gained (quarters).</summary>
        public static int GainQuarters;
        /// <summary>Your total before it (the bar fills from here).</summary>
        public static int FromQuarters;
        /// <summary>Extra words: "MATCH WIN", "FIRST WIN TODAY x2".</summary>
        public static string Detail = "";
        /// <summary>When it was given (unscaled time), so the bar animates once.</summary>
        public static float At;
        /// <summary>Something was given since the run started (also +0 XP for last place: the card still shows the bar).</summary>
        public static bool Given;

        public static void Clear() { GainQuarters = 0; Detail = ""; Given = false; }

        public static void Set(int fromQuarters, int gainQuarters, string detail)
        {
            FromQuarters = fromQuarters;
            GainQuarters = gainQuarters;
            Detail = detail ?? "";
            At = Time.unscaledTime;
            Given = true;
        }
    }
}
