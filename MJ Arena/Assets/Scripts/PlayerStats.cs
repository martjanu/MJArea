using System;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// The local player's lifetime statistics, saved on this device. Only your own runner is counted
    /// (never bots, never other players' ghosts); the counting is done in MultiplayerGame.Stats.cs and Soap.cs.
    ///
    /// Kept as one small serialisable class so it can be sent as a single blob later (Cloud Save, backlog
    /// item 1) and read by XP / unlock goals: JsonUtility turns it into one JSON string under one PlayerPrefs
    /// key. Adding a field is safe (old saves just read 0 for it); renaming or removing one loses that value,
    /// so bump `version` and convert in Load if that is ever needed.
    /// </summary>
    [Serializable]
    public class PlayerStats
    {
        public const string Key = "MJArena.Stats";
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;

        // ---- runs (every mode: practice, bot match, online) ----
        /// <summary>Runs you set off in (a run counts once you start running).</summary>
        public int runs;
        /// <summary>Runs that ended at the finish line.</summary>
        public int finishes;
        /// <summary>Times you crashed (a SECOND LIFE save is not a crash).</summary>
        public int crashes;
        /// <summary>All the metres you have run, in every mode.</summary>
        public float totalMeters;
        /// <summary>Furthest run on the full 2.5 km track (2500 = reached the finish).</summary>
        public float bestDistance;
        /// <summary>Seconds spent running: from setting off until the run ends (crash, finish, leave), every mode.
        /// Game time, so a paused game doesn't count.</summary>
        public float playSeconds;
        /// <summary>Fastest 1 km sprint to the line, in seconds (0 = none yet). Sprint mode, sprint practice and tie-break runs.</summary>
        public float bestSprintSeconds;
        /// <summary>Fastest full 2.5 km track to the line, in seconds (0 = never finished). Every mode.</summary>
        public float bestFullSeconds;

        // ---- races against rivals (bot match + online, not practice) ----
        /// <summary>Runs placed against at least one rival.</summary>
        public int raceRuns;
        /// <summary>Runs won (1st place, a shared 1st counts).</summary>
        public int runWins;
        /// <summary>Runs in the top 3.</summary>
        public int podiums;
        /// <summary>Run points earned in bot matches and online (MatchState.PointsFor), added up.</summary>
        public int totalPoints;

        // ---- whole matches (counted when the match-over card shows) ----
        public int botMatches, botMatchWins;
        /// <summary>Runs won in online rooms (achievements, Economy).</summary>
        public int onlineRunWins;
        /// <summary>RANKED (Ranked.cs): rating (0 = never played: 1000), the season it belongs to ("2026-11"), the best tier
        /// reached this season (-1 none), matches in all / this season, match wins.</summary>
        public int rankedRating, rankedMatches, rankedSeasonMatches, rankedWins;
        public int rankedPeakTier = -1;
        public string rankedSeason = "";
        /// <summary>The last season you played: its peak tier (-1 none) and name - the "S1 GOLD" badge for this season.</summary>
        public int rankedLastTier = -1;
        public string rankedLastSeason = "";
        /// <summary>Your crown from the last season's top 3 (1 gold = CHAMPION, 2 silver, 3 bronze; 0 none), valid in rankedCrownSeason.</summary>
        public int rankedCrown;
        public string rankedCrownSeason = "";
        public int onlineMatches, onlineMatchWins;

        // ---- mystery boxes ----
        public int boxesOpened;
        /// <summary>LIGHTNING boxes you opened.</summary>
        public int lightningCast;
        /// <summary>Times lightning stunned you (a shield or ice that took it doesn't count).</summary>
        public int lightningTaken;
        /// <summary>Times a rival stepped on your soap.</summary>
        public int soapHits;
        /// <summary>Times you slipped on someone's soap.</summary>
        public int soapSlips;

        // ---- XP and level (docs/design/XP_PLAN.md; awarded in MultiplayerGame.Xp.cs, maths in PlayerLevel.cs) ----
        /// <summary>All the XP you have earned, in quarters (XP comes in steps of 0.25: a bot is worth a quarter).</summary>
        public int xpQuarters;
        /// <summary>Local calendar day ("yyyy-MM-dd") of your last won match: the first win of a day counts double.</summary>
        public string dailyWinDay = "";

        // ---------- the saved copy ----------

        static PlayerStats mine;
        /// <summary>This device's statistics (loaded on first use).</summary>
        public static PlayerStats Mine { get { if (mine == null) mine = Load(); return mine; } }
        static bool dirty;

        public static PlayerStats Load()
        {
            string json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return new PlayerStats();
            try
            {
                var s = JsonUtility.FromJson<PlayerStats>(json);
                return s ?? new PlayerStats();
            }
            catch (Exception e)
            {
                Debug.LogWarning("PlayerStats: unreadable save, starting fresh (" + e.Message + ")");
                return new PlayerStats();
            }
        }

        /// <summary>The whole thing as one JSON string (what is saved; also what Cloud Save would send).</summary>
        public string ToJson() { return JsonUtility.ToJson(this); }

        /// <summary>Something changed: Save writes it.</summary>
        public static void Changed() { dirty = true; }

        /// <summary>Writes the statistics if anything changed (called at the end of every run and match).</summary>
        public static void Save()
        {
            if (!dirty || mine == null) return;
            dirty = false;
            mine.version = CurrentVersion;
            PlayerPrefs.SetString(Key, mine.ToJson());
            PlayerPrefs.Save();
        }

        /// <summary>Takes over a whole save (an account's, from CloudSync) and writes it.</summary>
        public static void Replace(PlayerStats s)
        {
            if (s == null) return;
            mine = s;
            dirty = true;
            Save();
        }

        /// <summary>Wipes everything (tests / a future reset button).</summary>
        public static void ResetAll()
        {
            mine = new PlayerStats();
            dirty = true;
            Save();
        }

        // ---------- what the last run brought (for the results card) ----------

        /// <summary>A short line about the run that just ended ("NEW BEST DISTANCE!"), or "" - cleared when the next run starts.</summary>
        public static string LastRunNote = "";
        public static void AddNote(string note)
        {
            if (string.IsNullOrEmpty(note)) return;
            LastRunNote = LastRunNote.Length > 0 ? LastRunNote + "   " + note : note;
        }

        /// <summary>Off while the editor's automated tests drive the runner (TestSuite, BoxCheck, BotSim, NetCheck),
        /// so test runs never end up in the developer's statistics. Back on after every script reload.</summary>
        public static bool Counting = true;

        /// <summary>Win rate of placed race runs, 0-100.</summary>
        /// <summary>Play time as "12 h 34 min" (or "34 min" under an hour).</summary>
        public static string FormatPlayTime(float seconds)
        {
            int minutes = Mathf.FloorToInt(Mathf.Max(0f, seconds) / 60f);
            return minutes >= 60 ? (minutes / 60) + " h " + (minutes % 60) + " min" : minutes + " min";
        }

        public int WinPercent { get { return raceRuns > 0 ? Mathf.RoundToInt(100f * runWins / raceRuns) : 0; } }
    }
}
