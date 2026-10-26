using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace MJArena.Net
{
    // Player list helpers for the menus.
    public partial class MultiplayerGame
    {
        // ---------- helpers for the menus ----------

        public int AliveCount(MatchState ms, out int participants)
        {
            participants = 0;
            int alive = 0;
            foreach (var kv in ms.RunPoints)
            {
                participants++;
                var np = NetPlayer.Find(kv.Key);
                if (np != null && np.RunId == ms.RunNumber && !np.Dead && !np.Hidden) alive++;
                else if (np != null && np.RunId != ms.RunNumber) alive++;
            }
            return alive;
        }

        // The menus ask for the player list and every player's name each frame, so both are
        // built once per frame (or again when someone spawns / leaves) instead of on every call.
        readonly List<NetPlayer> sortedCache = new List<NetPlayer>();
        readonly Dictionary<PlayerRef, string> nameCache = new Dictionary<PlayerRef, string>();
        readonly Dictionary<string, int> nameCounts = new Dictionary<string, int>();
        int cacheFrame = -1, cacheRoster = -1;
        static readonly Comparison<NetPlayer> ByJoinOrder = (a, b) => a.Owner.PlayerId.CompareTo(b.Owner.PlayerId);

        void RefreshPlayerCache()
        {
            if (cacheFrame == Time.frameCount && cacheRoster == NetPlayer.RosterVersion) return;
            cacheFrame = Time.frameCount;
            cacheRoster = NetPlayer.RosterVersion;
            sortedCache.Clear();
            foreach (var np in NetPlayer.All) if (np != null && np.Object != null && np.Object.IsValid) sortedCache.Add(np);
            sortedCache.Sort(ByJoinOrder);
            // same names get #2, #3… in join order
            nameCache.Clear();
            nameCounts.Clear();
            foreach (var np in sortedCache)
            {
                string n = np.NickText;
                int c;
                nameCounts.TryGetValue(n, out c);
                c++;
                nameCounts[n] = c;
                nameCache[np.Owner] = c > 1 ? n + "#" + c : n;
            }
        }

        /// <summary>Players in join order, as a new list the caller may change.</summary>
        public List<NetPlayer> SortedPlayers()
        {
            RefreshPlayerCache();
            return new List<NetPlayer>(sortedCache);
        }

        /// <summary>Players in join order, shared and read-only (no allocation: for per-frame UI).</summary>
        public IReadOnlyList<NetPlayer> PlayersInOrder
        {
            get { RefreshPlayerCache(); return sortedCache; }
        }

        /// <summary>Same names get #2, #3… in join order.</summary>
        public string DisplayName(PlayerRef p)
        {
            RefreshPlayerCache();
            string n;
            return nameCache.TryGetValue(p, out n) ? n : "?";
        }
    }
}
