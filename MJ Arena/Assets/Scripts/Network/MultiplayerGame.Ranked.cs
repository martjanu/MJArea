using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace MJArena.Net
{
    // RANKED (BACKLOG 15, decided 2026-11-05): logged-in players only, 2-8 people, never bots, 3 runs, mode + map random.
    // Matchmaking without a server: every ranked room carries its rating bucket ("rb" = rating / 150). You first try to
    // join a room in your own bucket, otherwise you make one and wait. While you wait alone the range widens by one
    // bucket every 20 s: you briefly leave your empty room, try the rooms within the range, and make yours again if
    // there is none. With 2+ people the room waits up to 30 s more (8 = at once) and starts by itself, like QUICK PLAY.
    public partial class MultiplayerGame
    {
        public const int RankedMaxPlayers = 8, RankedRuns = 3, RankedMinHumans = 2;
        public const float RankedWiden = 20f, RankedWait = 30f;

        /// <summary>Looking for a ranked match (out of a room between tries, or alone in your own ranked room).</summary>
        public bool RankedSearching { get; private set; }
        public bool RoomRanked { get; private set; }
        /// <summary>How many buckets either side are accepted right now (grows every 20 s alone).</summary>
        public int RankedRange { get; private set; }

        readonly Queue<int> rankedTries = new Queue<int>();
        float rankedAloneSince = -1f, rankedStartAt = -1f;
        readonly Dictionary<PlayerRef, int> rankedRatings = new Dictionary<PlayerRef, int>();
        bool rankedCounted;

        /// <summary>The RANKED button.</summary>
        public void RankedPlay()
        {
            if (Status != State.Offline) return;
            if (!CloudSync.LoggedIn) { if (Notice != null) Notice("Log in to play ranked."); return; }
            Ranked.CheckSeason();
            RankedSearching = true;
            RankedRange = 0;
            rankedTries.Clear();
            rankedTries.Enqueue(Ranked.Bucket);
            TryNextRanked();
        }

        public void CancelRanked()
        {
            RankedSearching = false;
            rankedTries.Clear();
            if (Status != State.Offline && RoomRanked && HumansInRoom() < RankedMinHumans) Leave();
        }

        /// <summary>The next bucket to try; none left = make your own room.</summary>
        void TryNextRanked()
        {
            if (!RankedSearching) return;
            if (rankedTries.Count > 0)
            {
                int b = rankedTries.Dequeue();
                StartSession(null, null, true, false, RankedMaxPlayers, RankedRuns, false, 0, false, b);
                return;
            }
            bool sprint = Random.value < 0.5f;
            int map = Random.Range(0, Maps.OnlineCount(sprint));
            StartSession(NewCode(), "RANKED", true, true, RankedMaxPlayers, RankedRuns, sprint, map, false, Ranked.Bucket);
        }

        /// <summary>The ranked session properties: the filter for joining, or the room's own when making it.</summary>
        static Dictionary<string, SessionProperty> RankedFilter(int bucket)
        {
            return new Dictionary<string, SessionProperty> { { "rk", 1 }, { "ver", NetVersion }, { "rb", bucket } };
        }

        /// <summary>Every frame in a ranked room (every player): rating snapshot, widening, and the host's start.</summary>
        /// <returns>true when it just left the room (the caller must stop using `ms`).</returns>
        bool UpdateRanked(MatchState ms)
        {
            // everyone's rating when the match starts (a player who leaves still counts, as last)
            if (ms.Phase == MatchPhase.Waiting) { rankedRatings.Clear(); rankedCounted = false; }
            else if (rankedRatings.Count == 0)
            {
                foreach (var np in NetPlayer.All)
                    if (np != null && np.Object != null && np.Object.IsValid && !np.IsBot) rankedRatings[np.Owner] = np.Rating > 0 ? np.Rating : Ranked.StartRating;
            }

            int humans = HumansInRoom();
            if (ms.Phase == MatchPhase.Waiting && humans < RankedMinHumans)
            {
                rankedStartAt = -1f;
                if (rankedAloneSince < 0f) rankedAloneSince = Time.time;
                if (!RankedSearching) { RankedSearching = true; RankedRange = 0; }   // the others left: look for new ones
                if (RankedSearching && Time.time - rankedAloneSince >= RankedWiden && ms.HasStateAuthority)
                {
                    // alone too long: widen the range and look around (your room is made again if nothing is found)
                    RankedRange++;
                    rankedTries.Clear();
                    int b = Ranked.Bucket;
                    for (int k = 1; k <= RankedRange; k++) { rankedTries.Enqueue(b - k); rankedTries.Enqueue(b + k); }
                    rankedAloneSince = -1f;
                    LeaveForRanked();
                    TryNextRanked();
                    return true;
                }
                return false;
            }
            rankedAloneSince = -1f;
            if (ms.Phase != MatchPhase.Waiting) { rankedStartAt = -1f; return false; }
            RankedSearching = false;   // found people: no more hopping
            if (!ms.HasStateAuthority) return false;
            if (rankedStartAt < 0f) rankedStartAt = Time.time + RankedWait;
            if (humans >= RankedMaxPlayers || Time.time >= rankedStartAt)
            {
                rankedStartAt = -1f;
                ms.StartMatch(true);
            }
            return false;
        }

        /// <summary>The host: seconds until this ranked match starts (-1 = waiting for a second player).</summary>
        public float RankedStartsIn { get { return rankedStartAt > 0f ? Mathf.Max(0f, rankedStartAt - Time.time) : -1f; } }

        /// <summary>Leave the empty room to look elsewhere (keeps the search going).</summary>
        void LeaveForRanked()
        {
            bool keep = RankedSearching;
            int range = RankedRange;
            Leave();
            RankedSearching = keep;
            RankedRange = range;
        }

        /// <summary>The match is over: count it (once).</summary>
        void RankedMatchOver(MatchState ms)
        {
            if (rankedCounted || !RoomRanked) return;
            rankedCounted = true;
            Ranked.Apply(RankedResults(ms, false));
        }

        /// <summary>Leaving a ranked match before its end: you are last against everyone who started it.</summary>
        void RankedForfeit()
        {
            var ms = MatchState.Instance;
            if (!RoomRanked || rankedCounted || ms == null || ms.Object == null || !ms.Object.IsValid || ms.Phase == MatchPhase.Waiting || ms.Phase == MatchPhase.MatchOver || rankedRatings.Count < 2) return;
            rankedCounted = true;
            Ranked.Apply(RankedResults(ms, true));
        }

        List<Ranked.Result> RankedResults(MatchState ms, bool iLeft)
        {
            var list = new List<Ranked.Result>();
            var me = net != null ? net.LocalPlayer : PlayerRef.None;
            // places by total points (equal totals share); players who left are last
            var totals = new Dictionary<PlayerRef, int>();
            foreach (var kv in ms.Totals) totals[kv.Key] = kv.Value;
            foreach (var kv in rankedRatings)
            {
                bool isMe = kv.Key == me;
                bool gone = isMe ? iLeft : NetPlayer.Find(kv.Key) == null;
                int total;
                if (!totals.TryGetValue(kv.Key, out total) || gone) total = -1;
                int place = 1;
                foreach (var o in rankedRatings)
                {
                    if (o.Key == kv.Key) continue;
                    bool oGone = o.Key == me ? iLeft : NetPlayer.Find(o.Key) == null;
                    int ot;
                    if (!totals.TryGetValue(o.Key, out ot) || oGone) ot = -1;
                    if (ot > total) place++;
                }
                list.Add(new Ranked.Result { isMe = isMe, rating = kv.Value, place = place });
            }
            return list;
        }
    }
}
