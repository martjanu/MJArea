using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// RANKED (BACKLOG 15): your rating, tier, season and the "ranked_rating" leaderboard. Logged-in players only.
    /// - Rating: pairwise Elo from the final standings of every ranked match (start 1000). Leaving mid-match = last.
    /// - Tier by your place among all ranked players (percent of the board): NEON top 1 %, DIAMOND 5 %, PLATINUM 15 %,
    ///   GOLD 35 %, SILVER 65 %, the rest BRONZE; each tier in three divisions (III lowest).
    /// - Seasons are calendar months (UTC). A new month: chests for the highest tier you reached (BRONZE 1 .. NEON 6)
    ///   and a soft reset (rating halfway back to 1000). The board itself is reset monthly in the Unity Dashboard.
    /// Counted on each player's machine (risk of faked results accepted for now; decided 2026-11-05).
    /// </summary>
    public static class Ranked
    {
        public const string BoardId = "ranked_rating";
        public const int StartRating = 1000, BucketSize = 150;
        const float K = 40f;

        public static readonly string[] TierNames = { "BRONZE", "SILVER", "GOLD", "PLATINUM", "DIAMOND", "NEON" };
        static readonly float[] TierTop = { 1f, 0.65f, 0.35f, 0.15f, 0.05f, 0.01f };   // a tier = better than this share
        public static readonly Color[] TierColors =
        {
            new Color(0.8f, 0.5f, 0.3f), new Color(0.78f, 0.82f, 0.9f), new Color(1f, 0.82f, 0.24f),
            new Color(0.4f, 0.95f, 0.85f), new Color(0.45f, 0.65f, 1f), new Color(1f, 0.24f, 0.66f),
        };

        public static int Rating
        {
            get { var s = PlayerStats.Mine; return s.rankedRating > 0 ? s.rankedRating : StartRating; }
        }

        public static int Bucket { get { return Rating / BucketSize; } }

        /// <summary>Your tier (0 BRONZE .. 5 NEON; -1 = no ranked match yet) and division (1 best .. 3), from the last board look-up.</summary>
        public static int Tier { get; private set; }
        public static int Division { get; private set; }
        public static int BoardRank { get; private set; }
        public static int BoardTotal { get; private set; }
        public static event Action Changed;

        /// <summary>The last match's rating change for the room screen ("RANKED +18 · 1018"); "" = nothing new.</summary>
        public static string PendingNote = "";
        /// <summary>A season just ended: its rewards, for the main menu.</summary>
        public static string SeasonNote = "";

        public static string TierText
        {
            get
            {
                if (PlayerStats.Mine.rankedMatches <= 0) return "UNRANKED";
                if (Tier < 0) return "RATING " + Rating;
                return TierNames[Tier] + (Tier == 5 ? "" : " " + new string('I', Division));
            }
        }

        public static Color TierColor { get { return Tier >= 0 && PlayerStats.Mine.rankedMatches > 0 ? TierColors[Tier] : NeonUIColor; } }
        static readonly Color NeonUIColor = new Color(0.55f, 0.6f, 0.75f);

        public static string Season { get { var n = DateTime.UtcNow; return n.Year + "-" + n.Month.ToString("00"); } }

        static Ranked() { Tier = -1; Division = 3; }

        static readonly string[] Months = { "JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC" };

        /// <summary>This season: from the 1st to the last day of the month (UTC). "SEASON 1  ·  1 NOV - 30 NOV  ·  25 DAYS LEFT".</summary>
        public static string SeasonDates
        {
            get
            {
                var now = DateTime.UtcNow;
                int days = DateTime.DaysInMonth(now.Year, now.Month);
                var end = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);
                var left = end - now;
                string rest = left.TotalDays >= 1 ? Mathf.FloorToInt((float)left.TotalDays) + (left.TotalDays >= 2 ? " DAYS LEFT" : " DAY LEFT")
                            : Mathf.Max(1, Mathf.CeilToInt((float)left.TotalHours)) + " H LEFT";
                string m = Months[now.Month - 1];
                return "SEASON " + SeasonNumber(Season) + "  ·  1 " + m + " - " + days + " " + m + "  ·  " + rest;
            }
        }

        /// <summary>Season 1 = November 2026 (the month ranked came out).</summary>
        public static int SeasonNumber(string season)
        {
            int y, m;
            if (string.IsNullOrEmpty(season) || season.Length < 7 || !int.TryParse(season.Substring(0, 4), out y) || !int.TryParse(season.Substring(5, 2), out m)) return 0;
            return Mathf.Max(1, (y - 2026) * 12 + m - 10);
        }

        /// <summary>Your crown this season (1 gold = CHAMPION, 2 silver, 3 bronze; 0 none).</summary>
        public static int Crown { get { var s = PlayerStats.Mine; return s.rankedCrownSeason == Season ? s.rankedCrown : 0; } }
        public static bool Champion { get { return Crown == 1; } }

        /// <summary>Everything others see about your rank, packed into NetPlayer.RankInfo:
        /// bits 0-2 tier + 1 (0 unranked), 3-4 division, 5-7 last season's tier + 1, 8-15 its season number, 16-17 crown.</summary>
        public static int MyRankInfo
        {
            get
            {
                var s = PlayerStats.Mine;
                int tier = s.rankedMatches > 0 && Tier >= 0 ? Tier + 1 : 0;
                int last = s.rankedLastTier >= 0 && s.rankedLastSeason.Length > 0 ? s.rankedLastTier + 1 : 0;
                int season = last > 0 ? Mathf.Clamp(SeasonNumber(s.rankedLastSeason), 0, 255) : 0;
                return tier | (Mathf.Clamp(Division, 1, 3) << 3) | (last << 5) | (season << 8) | (Crown << 16);
            }
        }

        public struct Info
        {
            public int tier, division, lastTier, lastSeason, crown;   // tier / lastTier: -1 = none
            public bool Champion { get { return crown == 1; } }
            /// <summary>"GOLD II" (or "").</summary>
            public string TierLabel { get { return tier >= 0 ? TierName(tier, division) : ""; } }
            /// <summary>"S1 GOLD" (or "").</summary>
            public string SeasonLabel { get { return lastTier >= 0 && lastSeason > 0 ? "S" + lastSeason + " " + TierNames[lastTier] : ""; } }
        }

        public static Info Unpack(int code)
        {
            return new Info
            {
                tier = (code & 7) - 1,
                division = Mathf.Clamp((code >> 3) & 3, 1, 3),
                lastTier = ((code >> 5) & 7) - 1,
                lastSeason = (code >> 8) & 255,
                crown = (code >> 16) & 3,
            };
        }

        public static Info Mine { get { return Unpack(MyRankInfo); } }

        public static readonly Color[] CrownColors = { Color.clear, new Color(1f, 0.82f, 0.24f), new Color(0.82f, 0.86f, 0.95f), new Color(0.85f, 0.5f, 0.28f) };

        /// <summary>Once a season: were you in the last season's top 3? (the archived board version)</summary>
        static async Task LookUpCrown()
        {
            var s = PlayerStats.Mine;
            string now = Season;
            if (s.rankedCrownSeason == now || !CloudSync.LoggedIn) return;
            try
            {
                var versions = await LeaderboardsService.Instance.GetVersionsAsync(BoardId);
                Unity.Services.Leaderboards.Models.LeaderboardVersion last = null;
                if (versions != null && versions.Results != null)
                    foreach (var v in versions.Results) if (v != null && (last == null || v.End > last.End)) last = v;
                int crown = 0;
                if (last != null)
                {
                    var top = await LeaderboardsService.Instance.GetVersionScoresAsync(BoardId, last.Id, new GetVersionScoresOptions { Limit = 3 });
                    string me = AuthenticationService.Instance.PlayerId;
                    if (top != null && top.Results != null)
                        foreach (var e in top.Results) if (e.PlayerId == me && e.Rank < 3) crown = e.Rank + 1;
                }
                s.rankedCrown = crown;
                s.rankedCrownSeason = now;
                PlayerStats.Save();
                if (crown > 0 && Changed != null) Changed();
            }
            catch (Exception e) { Debug.LogWarning("Ranked: couldn't look up last season (" + e.Message + ")"); }
        }

        // ---------- season ----------

        /// <summary>Once per launch / login: a new month closes the old season (rewards + soft reset).</summary>
        public static void CheckSeason()
        {
            var s = PlayerStats.Mine;
            string now = Season;
            if (string.IsNullOrEmpty(s.rankedSeason)) { s.rankedSeason = now; PlayerStats.Save(); return; }
            if (s.rankedSeason == now) return;
            if (s.rankedSeasonMatches > 0 && s.rankedPeakTier >= 0)
            {
                int chests = s.rankedPeakTier + 1;                 // BRONZE 1 .. NEON 6
                int epic = Mathf.Max(0, s.rankedPeakTier - 2);     // PLATINUM 1, DIAMOND 2, NEON 3 of them EPIC or better
                Economy.Mine.chests += chests - epic;
                Economy.Mine.epicChests += epic;
                Economy.Save();
                SeasonNote = "SEASON " + SeasonNumber(s.rankedSeason) + " ENDED\nYou reached " + TierNames[s.rankedPeakTier] + ":  +" + chests + (chests == 1 ? " CHEST" : " CHESTS")
                           + (epic > 0 ? "  (" + epic + " EPIC+)" : "");
                s.rankedLastTier = s.rankedPeakTier;
                s.rankedLastSeason = s.rankedSeason;
            }
            else { s.rankedLastTier = -1; s.rankedLastSeason = ""; }
            s.rankedRating = StartRating + (Rating - StartRating) / 2;   // soft reset: about one tier down
            s.rankedPeakTier = -1;
            s.rankedSeasonMatches = 0;
            s.rankedSeason = now;
            PlayerStats.Save();
        }

        // ---------- the match result ----------

        public struct Result
        {
            public bool isMe;
            public int rating;   // the player's rating when the match started
            public int place;    // 1 = best; equal places share
        }

        /// <summary>Pairwise Elo against everyone else in the match; returns the change.</summary>
        public static int Apply(List<Result> results)
        {
            int meIndex = results.FindIndex(r => r.isMe);
            if (meIndex < 0 || results.Count < 2) return 0;
            var me = results[meIndex];
            float sum = 0f;
            int n = 0;
            foreach (var o in results)
            {
                if (o.isMe) continue;
                float expected = 1f / (1f + Mathf.Pow(10f, (o.rating - me.rating) / 400f));
                float score = me.place < o.place ? 1f : (me.place == o.place ? 0.5f : 0f);
                sum += score - expected;
                n++;
            }
            int delta = Mathf.RoundToInt(K * sum / n);
            var s = PlayerStats.Mine;
            s.rankedRating = Mathf.Max(100, Rating + delta);
            s.rankedMatches++;
            s.rankedSeasonMatches++;
            if (me.place == 1) s.rankedWins++;
            PlayerStats.Save();
            PendingNote = "RANKED  " + (delta >= 0 ? "+" : "") + delta + "   ·   RATING " + Rating;
            Submit();
            return delta;
        }

        // ---------- the leaderboard ----------

        [Serializable] class Meta { public string nick; }

        static async void Submit()
        {
            if (!CloudSync.LoggedIn) return;
            try
            {
                var meta = new Dictionary<string, string> { { "nick", Net.MultiplayerGame.LocalNick } };
                await LeaderboardsService.Instance.AddPlayerScoreAsync(BoardId, Rating, new AddPlayerScoreOptions { Metadata = meta });
            }
            catch (Exception e) { Debug.LogWarning("Ranked: couldn't send the rating (" + e.Message + ")"); }
            await Refresh();
        }

        /// <summary>Looks up your place on the board and works out your tier.</summary>
        public static async Task Refresh()
        {
            if (!CloudSync.LoggedIn || UnityServices.State != ServicesInitializationState.Initialized || PlayerStats.Mine.rankedMatches <= 0) return;
            try
            {
                var mine = await LeaderboardsService.Instance.GetPlayerScoreAsync(BoardId);
                var top = await LeaderboardsService.Instance.GetScoresAsync(BoardId, new GetScoresOptions { Limit = 1 });
                BoardRank = mine.Rank + 1;
                BoardTotal = Mathf.Max(1, top.Total);
                SetTierFromPlace(BoardRank, BoardTotal);
            }
            catch (Exception e) { Debug.LogWarning("Ranked: couldn't read the board (" + e.Message + ")"); }
            if (Changed != null) Changed();
        }

        /// <summary>The tier and division of a place on the board (rank 1 = best of `total`).</summary>
        public static void TierFor(int rank, int total, out int tier, out int division)
        {
            float share = (float)rank / Mathf.Max(1, total);   // 0.01 = top 1 %
            tier = 0;
            for (int t = TierTop.Length - 1; t >= 0; t--) if (share <= TierTop[t]) { tier = t; break; }
            // divisions: thirds of the tier's band (I = the top third)
            float hi = tier < 5 ? TierTop[tier + 1] : 0f, lo = TierTop[tier];
            division = Mathf.Clamp(1 + Mathf.FloorToInt(Mathf.InverseLerp(hi, lo, share) * 3f), 1, 3);
        }

        public static string TierName(int tier, int division) { return TierNames[tier] + (tier == 5 ? "" : " " + new string('I', division)); }

        static void SetTierFromPlace(int rank, int total)
        {
            int tier, division;
            TierFor(rank, total, out tier, out division);
            Tier = tier;
            Division = division;
            var s = PlayerStats.Mine;
            if (tier > s.rankedPeakTier) { s.rankedPeakTier = tier; PlayerStats.Save(); }
        }

        public struct Entry { public int rank; public string nick; public int rating; public bool isMe; }

        public static async Task<KeyValuePair<List<Entry>, Entry>> Load(Action<int> total)
        {
            if (UnityServices.State != ServicesInitializationState.Initialized) throw new Exception("services not ready");
            var auth = AuthenticationService.Instance;
            if (!auth.IsSignedIn) await auth.SignInAnonymouslyAsync();
            var page = await LeaderboardsService.Instance.GetScoresAsync(BoardId, new GetScoresOptions { Limit = 100, IncludeMetadata = true });
            var list = new List<Entry>();
            foreach (var e in page.Results) list.Add(ToEntry(e, auth.PlayerId));
            if (total != null) total(page.Total);
            var mine = new Entry();
            if (CloudSync.LoggedIn)
            {
                try { mine = ToEntry(await LeaderboardsService.Instance.GetPlayerScoreAsync(BoardId, new GetPlayerScoreOptions { IncludeMetadata = true }), auth.PlayerId); }
                catch (Exception) { }
            }
            return new KeyValuePair<List<Entry>, Entry>(list, mine);
        }

        static Entry ToEntry(Unity.Services.Leaderboards.Models.LeaderboardEntry e, string me)
        {
            string nick = null;
            if (!string.IsNullOrEmpty(e.Metadata))
            {
                try { var m = JsonUtility.FromJson<Meta>(e.Metadata); if (m != null) nick = m.nick; } catch (Exception) { }
            }
            if (string.IsNullOrEmpty(nick))
            {
                nick = e.PlayerName ?? "Player";
                int hash = nick.LastIndexOf('#');
                if (hash > 0) nick = nick.Substring(0, hash);
            }
            return new Entry { rank = e.Rank + 1, nick = nick, rating = Mathf.RoundToInt((float)e.Score), isMe = e.PlayerId == me };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            CloudSync.Synced -= OnSynced;
            CloudSync.Synced += OnSynced;
            CloudSync.Changed -= OnSynced;
            CloudSync.Changed += OnSynced;
        }

        static bool looked;
        static void OnSynced()
        {
            if (!CloudSync.LoggedIn) return;
            CheckSeason();
            if (!looked) { looked = true; var _ = Refresh(); var __ = LookUpCrown(); }
        }
    }
}
