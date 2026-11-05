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

        // ---------- season ----------

        /// <summary>Once per launch / login: a new month closes the old season (rewards + soft reset).</summary>
        public static void CheckSeason()
        {
            var s = PlayerStats.Mine;
            string now = Season;
            if (string.IsNullOrEmpty(s.rankedSeason)) { s.rankedSeason = now; PlayerStats.Save(); return; }
            if (s.rankedSeason == now) return;
            if (s.rankedMatches > 0 && s.rankedPeakTier >= 0)
            {
                int chests = s.rankedPeakTier + 1;   // BRONZE 1 .. NEON 6
                Economy.Mine.chests += chests;
                Economy.Save();
                SeasonNote = "SEASON " + s.rankedSeason + " ENDED\nYou reached " + TierNames[s.rankedPeakTier] + ":  +" + chests + (chests == 1 ? " CHEST" : " CHESTS");
            }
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
            if (!looked) { looked = true; var _ = Refresh(); }
        }
    }
}
