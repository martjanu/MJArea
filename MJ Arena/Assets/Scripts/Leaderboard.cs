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
    /// The all-time total XP leaderboard (BACKLOG item 11), on Unity Gaming Services Leaderboards.
    /// Only logged-in players are listed: a score is sent only while CloudSync.LoggedIn, whenever the total XP
    /// differs from what was sent last (checked after every cloud sync). Guests can still look at the board:
    /// reading needs a signed-in player, so a guest is signed in anonymously for that (no score, no account).
    /// The board itself ("total_xp", descending) is created in the Unity Dashboard. No server-side checks yet
    /// (Cloud Code validation can come later if cheaters show up).
    /// </summary>
    public static class Leaderboard
    {
        public const string Id = "total_xp";
        public const int Top = 100;

        public struct Entry
        {
            public int rank;        // 1 = first
            public string nick;
            public float xp;
            public bool isMe;
            public int Level { get { return PlayerLevel.LevelOf(Mathf.RoundToInt(xp * 4f)); } }
        }

        /// <summary>The nickname travels with the score as metadata (UGS player names get a "#1234" tag).</summary>
        [Serializable]
        class Meta { public string nick; }

        static int sentQuarters = -1;
        static string sentNick;
        static bool sending;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            // after every upload / download, and when logging in (a login with nothing new to sync uploads nothing)
            CloudSync.Synced -= SubmitIfChanged;
            CloudSync.Synced += SubmitIfChanged;
            CloudSync.Changed -= SubmitIfChanged;
            CloudSync.Changed += SubmitIfChanged;
        }

        /// <summary>Send the total XP if it changed since the last send (logged-in players with some XP only).</summary>
        static async void SubmitIfChanged()
        {
            int q = PlayerStats.Mine.xpQuarters;
            string nick = Net.MultiplayerGame.LocalNick;
            // 0 XP isn't a place on the board: you appear once you have earned something
            if (!CloudSync.LoggedIn || sending || q <= 0 || (q == sentQuarters && nick == sentNick)) return;
            sending = true;
            try
            {
                // metadata is serialised by the SDK: a dictionary comes back as {"nick":"..."}
                var meta = new Dictionary<string, string> { { "nick", nick } };
                await LeaderboardsService.Instance.AddPlayerScoreAsync(Id, q / 4.0, new AddPlayerScoreOptions { Metadata = meta });
                sentQuarters = q;
                sentNick = nick;
            }
            catch (Exception e) { Debug.LogWarning("Leaderboard: couldn't send the score (" + e.Message + ")"); }
            finally { sending = false; }
        }

        /// <summary>The top players, your own entry (rank 0 = not listed: a guest or no score yet) and the number
        /// of players on the board. Throws on network / setup errors.</summary>
        public static async Task<KeyValuePair<List<Entry>, Entry>> Load(Action<int> total)
        {
            if (UnityServices.State != ServicesInitializationState.Initialized) throw new Exception("services not ready");
            var auth = AuthenticationService.Instance;
            if (!auth.IsSignedIn) await auth.SignInAnonymouslyAsync();   // a guest only reads

            var page = await LeaderboardsService.Instance.GetScoresAsync(Id, new GetScoresOptions { Limit = Top, IncludeMetadata = true });
            var list = new List<Entry>();
            string me = auth.PlayerId;
            foreach (var e in page.Results) list.Add(ToEntry(e, me));
            if (total != null) total(page.Total);

            var mine = new Entry();
            if (CloudSync.LoggedIn)
            {
                try { mine = ToEntry(await LeaderboardsService.Instance.GetPlayerScoreAsync(Id, new GetPlayerScoreOptions { IncludeMetadata = true }), me); }
                catch (Exception) { }   // no score yet
            }
            return new KeyValuePair<List<Entry>, Entry>(list, mine);
        }

        static Entry ToEntry(Unity.Services.Leaderboards.Models.LeaderboardEntry e, string me)
        {
            string nick = null;
            if (!string.IsNullOrEmpty(e.Metadata))
            {
                try { var m = JsonUtility.FromJson<Meta>(e.Metadata); if (m != null) nick = m.nick; }
                catch (Exception) { }
            }
            if (string.IsNullOrEmpty(nick))
            {
                nick = e.PlayerName ?? "Player";
                int hash = nick.LastIndexOf('#');
                if (hash > 0) nick = nick.Substring(0, hash);
            }
            return new Entry { rank = e.Rank + 1, nick = nick, xp = (float)e.Score, isMe = e.PlayerId == me };
        }
    }
}
