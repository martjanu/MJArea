using UnityEngine;

namespace MJArena.Net
{
    // XP for the local player (docs/design/XP_PLAN.md), given where the statistics count places and matches
    // (MultiplayerGame.Stats.cs): online rooms and bot matches only, never practice, bots or ghosts.
    //   run:   W × (your run points / the winner's points), W = humans × 1 + bots × 0.25
    //   match: +10 for winning online, +5 for a bot match; the first won match of the day counts double
    // Leaving mid-match keeps the XP of the runs already finished (no win, no daily bonus).
    public partial class MultiplayerGame
    {
        public const int OnlineWinXp = 10, BotWinXp = 5;
        /// <summary>The match's fastest single run: +25 XP, given when the match ends (developer 2026-12-01).</summary>
        public const int FastestRunXp = 25;

        /// <summary>XP (quarters) earned by the runs of the match in progress, for the daily double.</summary>
        int matchXpQuarters;

        void BotRunXp(BotMatch bm)
        {
            int bots = 0, best = 0;
            foreach (var p in bm.Players)
            {
                if (p.IsBot) bots++;
                best = Mathf.Max(best, p.RunPoints);
            }
            RunXp(bm.RunNumber, bm.Players.Count - bots, bots, bm.Me.RunPoints, best);
        }

        void OnlineRunXp(MatchState ms, int myPoints)
        {
            int humans = 0, bots = 0, best = 0;
            foreach (var kv in ms.RunPlaces)
            {
                if (NetPlayer.IsBotRef(kv.Key)) bots++; else humans++;
                int pts;
                if (ms.RunPoints.TryGet(kv.Key, out pts)) best = Mathf.Max(best, pts);
            }
            RunXp(ms.RunNumber, humans, bots, myPoints, best);
        }

        void RunXp(int runNumber, int humans, int bots, int myPoints, int winnerPoints)
        {
            if (!PlayerStats.Counting) return;
            if (runNumber <= 1) matchXpQuarters = 0;   // a new match
            // W in quarters is a whole number: 4 per human, 1 per bot
            int weightQuarters = humans * 4 + bots;
            int gain = winnerPoints > 0 ? Mathf.RoundToInt(weightQuarters * Mathf.Max(0, myPoints) / (float)winnerPoints) : 0;
            matchXpQuarters += gain;
            GiveXp(gain, "");
        }

        /// <summary>Match over: the win bonus, then the card shows everything the match brought (runs + bonus).</summary>
        void MatchXp(bool online, bool won, bool fastestRun = false)
        {
            if (!PlayerStats.Counting) return;
            var s = PlayerStats.Mine;
            int bonus = 0;
            string detail = "THIS MATCH";
            if (won)
            {
                bonus = (online ? OnlineWinXp : BotWinXp) * 4;
                detail = "MATCH WIN";
                string today = System.DateTime.Now.ToString("yyyy-MM-dd");
                if (s.dailyWinDay != today)
                {
                    // the whole match counts twice: its runs (already given) once more, and the win bonus twice
                    s.dailyWinDay = today;
                    bonus = bonus * 2 + matchXpQuarters;
                    detail = "FIRST WIN TODAY x2";
                }
            }
            if (fastestRun)
            {
                bonus += FastestRunXp * 4;
                detail = won ? detail + "  ·  FASTEST RUN" : "FASTEST RUN +" + FastestRunXp;
            }
            GiveXp(bonus, detail);
            int total = matchXpQuarters + bonus;
            XpAward.Set(s.xpQuarters - total, total, detail);
            matchXpQuarters = 0;
        }

        static void GiveXp(int quarters, string detail)
        {
            var s = PlayerStats.Mine;
            XpAward.Set(s.xpQuarters, quarters, detail);
            int before = PlayerLevel.LevelOf(s.xpQuarters);
            s.xpQuarters += Mathf.Max(0, quarters);
            Economy.LevelUp(PlayerLevel.LevelOf(s.xpQuarters) - before);   // coins and a free CHEST per new level
            PlayerStats.Changed();
            PlayerStats.Save();
        }
    }
}
