using UnityEngine;

namespace MJArena.Net
{
    // QUICK PLAY (BACKLOG 6): a public room that runs itself. Once at least two people are in it, it waits 30 s for more,
    // fills up to 6 runners with bots and starts - no READY, no host button. After the match it does the same again.
    public partial class MultiplayerGame
    {
        public const int QuickPlayMaxPlayers = 8, QuickPlayRuns = 3, QuickPlayFillTo = 6, QuickPlayMinHumans = 2;

        /// <summary>
        /// The network version: builds with a different one never meet in a room (they would break each other's runs).
        /// **Change it whenever a [Networked] field, an RPC, the BoxEffect enum or the track generation changes** -
        /// the same moments the notes say "new builds". Rooms carry it as the session property "ver".
        /// </summary>
        public const int NetVersion = 2026120106;   // 2026-12-01 (6th): GALAXY RUN (map 3, hoverboard lanes, random box heights); (5th): marathon jumps keep full speed, pace 19; (4th): marathon low / high boxes, pace 20; (3rd): marathon boxes every 25 m (track generation); (2nd): MARATHON 10 KM (BoxEffect.Stamina, TrackMode 3, MatchState times / pursuit / fastest run), match ghost RPCs; before: 2026120101 sprint ghost
        public const float QuickPlayWait = 30f;

        float quickPlayAt = -1f, quickPlayStartAt = -1f;

        /// <summary>The host: seconds until this quick-play match starts (-1 = waiting for a second player).</summary>
        public float QuickPlayStartsIn { get { return quickPlayAt > 0f ? Mathf.Max(0f, quickPlayAt - Time.time) : -1f; } }

        /// <summary>People (not bots) in this room right now.</summary>
        public int HumansInRoom()
        {
            var ms = MatchState.Instance;
            int n = 0;
            foreach (var np in NetPlayer.All)
                if (np != null && np.Object != null && np.Object.IsValid && !np.IsBot && (ms == null || ms.IsPresent(np.Owner))) n++;
            return n;
        }

        /// <summary>The host, every frame in a quick-play room.</summary>
        void UpdateQuickPlay(MatchState ms)
        {
            if (ms.Phase != MatchPhase.Waiting) { quickPlayAt = -1f; quickPlayStartAt = -1f; return; }
            if (quickPlayStartAt > 0f)
            {
                // the bots have had a moment to spawn: go
                if (Time.time >= quickPlayStartAt) { quickPlayStartAt = -1f; quickPlayAt = -1f; ms.StartMatch(true); }
                return;
            }
            if (HumansInRoom() < QuickPlayMinHumans) { quickPlayAt = -1f; return; }   // alone: wait for a second person
            if (quickPlayAt < 0f) { quickPlayAt = Time.time + QuickPlayWait; return; }
            if (Time.time < quickPlayAt) return;
            AddBots(QuickPlayFillTo);   // empty seats: bots, up to 6 runners in all
            quickPlayStartAt = Time.time + 1.5f;
        }
    }
}
