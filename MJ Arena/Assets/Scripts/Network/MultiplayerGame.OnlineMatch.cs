using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace MJArena.Net
{
    // Online match: bots in the room, host duties, starting runs, the last-one-standing chase.
    public partial class MultiplayerGame
    {
        /// <summary>Metres between places in the start line of a full-track run.</summary>
        public const float StartLineGap = 3f;

        /// <summary>Host: fill the empty slots of the room with bots (Normal difficulty).</summary>
        /// <param name="upTo">Fill only up to this many runners in all (QUICK PLAY); -1 = every empty seat.</param>
        public void AddBots(int upTo = -1)
        {
            var ms = MatchState.Instance;
            if (net == null || ms == null || !ms.HasStateAuthority || ms.Phase != MatchPhase.Waiting) return;
            var players = SortedPlayers();
            int max = RoomMaxPlayers > 0 ? RoomMaxPlayers : MatchState.MaxPlayers;
            if (upTo > 0) max = Mathf.Min(max, upTo);
            var used = new HashSet<string>();
            var ids = new HashSet<int>();
            foreach (var np in players) { used.Add(np.NickText); if (np.IsBot) ids.Add(np.BotId); }
            var names = new List<string>();
            foreach (var n in BotMatch.Names) if (!used.Contains(n)) names.Add(n);
            var rnd = new System.Random();
            int id = 1;
            for (int i = players.Count; i < max && names.Count > 0; i++)
            {
                while (ids.Contains(id)) id++;
                ids.Add(id);
                string name = names[rnd.Next(names.Count)];
                names.Remove(name);
                int botId = id;
                net.Spawn(playerPrefab, SpawnPoint, Quaternion.identity, net.LocalPlayer, (runner, obj) =>
                {
                    var np = obj.GetComponent<NetPlayer>();
                    np.BotId = botId;
                    np.Nick = name;
                });
            }
        }

        /// <summary>Host: remove one bot from the room.</summary>
        public void RemoveBot(NetPlayer bot)
        {
            if (net == null || bot == null || !bot.IsBot || !bot.HasStateAuthority) return;
            net.Despawn(bot.Object);
        }

        /// <summary>The host, about once a second: makes room for real players (a bot leaves) and keeps the
        /// room list entry up to date (open/closed, host name).</summary>
        void HostDuties(MatchState ms)
        {
            if (Time.time < hostDutyTime) return;
            hostDutyTime = Time.time + 1f;
            // a real player joined a room full of bots: a bot makes room
            if (ms.Phase == MatchPhase.Waiting)
            {
                var players = SortedPlayers();
                int max = RoomMaxPlayers > 0 ? RoomMaxPlayers : MatchState.MaxPlayers;
                if (players.Count > max)
                    for (int i = players.Count - 1; i >= 0 && players.Count > max; i--)
                        if (players[i].IsBot && players[i].HasStateAuthority) { RemoveBot(players[i]); players.RemoveAt(i); }
            }
            var info = net.SessionInfo;
            if (info == null || !info.IsValid) return;
            try
            {
                bool shouldBeOpen = ms.Phase == MatchPhase.Waiting;
                if (info.IsOpen != shouldBeOpen) info.IsOpen = shouldBeOpen;
                if (ReadProperty(info.Properties, "host", "") != LocalNick)
                {
                    info.UpdateCustomProperties(new Dictionary<string, SessionProperty>
                    {
                        { "name", RoomName ?? RoomCode },
                        { "host", LocalNick },
                        { "runs", ms.RunsPerMatch },
                        { "mode", ms.Marathon ? 2 : ms.Sprint ? 1 : 0 },
                        { "map", ms.MapId },
                        { "qp", RoomQuickPlay && !RoomRanked ? 1 : 0 },
                        { "ver", NetVersion },
                        { "rk", RoomRanked ? 1 : 0 },
                        { "rb", RoomBucket },
                    });
                }
            }
            catch (Exception e) { Debug.LogWarning("Room update failed: " + e.Message); }
        }

        void PrepareRun(int runId, int seed, LevelGenerator.TrackKind kind, bool spectator, NetPlayer me)
        {
            localRunId = runId;
            var ms = MatchState.Instance;
            runner.ResetAt(ms != null ? StartSpot(ms, net.LocalPlayer) : SpawnPoint, SpawnPoint.x);
            level.ClearInterestRange();
            level.ResetTrack(seed, kind, ms != null ? ms.MapFor(kind) : 0);
            runner.SetHidden(spectator);
            me.ResetForRun(runId, spectator);
            cameraFollow.target = runner.transform;
            cameraFollow.Snap();
        }

        /// <summary>
        /// Where a player stands at the start - the same answer on every machine. A sprint: everyone on the same
        /// spot. The full track: a line, 1 m apart, the most points at the back and the fewest at the front;
        /// equal points (and the first run) in a random order that comes from the run's seed.
        /// </summary>
        Vector3 StartSpot(MatchState ms, PlayerRef who)
        {
            if (ms.Pursuit)
            {
                // the marathon pursuit: a queue behind the line, the best total time at the front
                int k = ms.PursuitOrder().IndexOf(who);
                return SpawnPoint - new Vector3(Mathf.Max(0, k) * BotMatch.QueueGap, 0f, 0f);
            }
            if (ms.RunKind != LevelGenerator.TrackKind.Normal) return SpawnPoint;   // sprint and marathon: all on one spot
            var line = new List<PlayerRef>();
            foreach (var kv in ms.Totals) if (ms.IsPresent(kv.Key)) line.Add(kv.Key);
            int seed = ms.Seed;
            line.Sort((a, b) =>
            {
                int ta, tb;
                ms.Totals.TryGet(a, out ta); ms.Totals.TryGet(b, out tb);
                if (ta != tb) return tb.CompareTo(ta);   // more points first = further back
                return TieKey(seed, a.PlayerId).CompareTo(TieKey(seed, b.PlayerId));
            });
            int place = line.IndexOf(who);
            return place < 0 ? SpawnPoint : SpawnPoint + new Vector3(place * StartLineGap, 0f, 0f);
        }

        /// <summary>A shuffle key for equal points: random-looking, but the same on every machine for this run.</summary>
        public static uint TieKey(int seed, int id)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u ^ (uint)id * 2246822519u;
                h ^= h >> 15; h *= 2654435761u; h ^= h >> 13;
                return h;
            }
        }

        void OnLocalDied(string reason)
        {
            if (Status == State.Practice && Practice == PracticePhase.Running)
            {
                practiceLastDistance = Mathf.Max(0f, runner.Distance);
                Practice = PracticePhase.Crashed;
                // only a run that reaches the finish line counts (both modes); then the faster time is the better one
                float t = PracticeTime;
                if (runner.Finished && (PracticeBest <= 0f || t < PracticeBest)) SavePracticeBest(t, PracticeBestKeyOf(PracticeMode));
                return;
            }
            if (Status == State.InRoom && NetPlayer.Local != null)
                NetPlayer.Local.ReportDeath(Mathf.Max(0f, runner.Distance));
        }

        /// <summary>Speed the run plays at when only the host's bots are still running.</summary>
        public const float BotsOnlySpeed = 3f;
        /// <summary>Host: every human is out and only bots still run - the rest plays faster.</summary>
        public bool BotFastForward { get; private set; }

        /// <summary>
        /// Host: when every human in the run has crashed or finished and only bots are left, play the rest
        /// x3 (like a bot match), so nobody waits for the bots. Bots run on the host's machine, so speeding
        /// up the host's time speeds them up; everyone else sees it through the network.
        /// </summary>
        void UpdateBotFastForward(MatchState ms, MatchPhase phase)
        {
            bool fast = false;
            if (phase == MatchPhase.Running)
            {
                bool humanIn = false, botIn = false;
                foreach (var kv in ms.RunPoints)
                {
                    var np = NetPlayer.Find(kv.Key);
                    if (np == null || !ms.IsPresent(kv.Key) || np.RunId != ms.RunNumber) continue;
                    bool stillRunning = !np.Dead && !np.Finished && !np.Outran;
                    if (!stillRunning) continue;
                    if (np.IsBot) botIn = true; else humanIn = true;
                }
                fast = botIn && !humanIn;
            }
            BotFastForward = fast;
            float scale = fast ? BotsOnlySpeed : 1f;
            if (!Mathf.Approximately(Time.timeScale, scale)) Time.timeScale = scale;
        }

        void SavePracticeBest(float value, string key)
        {
            if (!PlayerStats.Counting) return;   // tests (autopilot runs) never set the player's best time
            PracticeBest = value;
            PracticeNewBest = true;
            PlayerPrefs.SetFloat(key, value);
            PlayerPrefs.Save();
        }

        // ---------- last one standing: outrun the furthest crash ----------

        /// <summary>Must be this much past the furthest crash to win (same as "same moment" for ties).</summary>
        public const float OutrunMargin = 0.2f;
        /// <summary>Distance the last runner standing has to beat, or -1 when it isn't that moment.</summary>
        public float ChaseTarget { get; set; }

        float OnlineChaseTarget(MatchState ms)
        {
            int parts = 0, alive = 0;
            float best = 0f;
            foreach (var kv in ms.RunPoints)
            {
                parts++;
                var np = NetPlayer.Find(kv.Key);
                bool present = np != null && ms.IsPresent(kv.Key);
                bool thisRun = present && np.RunId == ms.RunNumber;
                bool dead = !present || (thisRun && np.Dead);
                if (thisRun && np.Finished) return -1f;   // someone's over the line: no chase, just run to the finish
                if (!dead) alive++;
                else if (thisRun) best = Mathf.Max(best, np.DeathDistance);
            }
            return parts >= 2 && alive == 1 ? best : -1f;
        }

        LineRenderer chaseLine;

        /// <summary>A glowing finish line across the track at that distance (negative hides it).</summary>
        public void ShowChaseLine(float distance)
        {
            bool on = distance >= 0f && level != null;
            if (!on) { if (chaseLine != null && chaseLine.gameObject.activeSelf) chaseLine.gameObject.SetActive(false); return; }
            if (chaseLine == null)
            {
                var go = new GameObject("ChaseLine");
                chaseLine = NeonDraw.Line(go.transform, "Line", NeonDraw.Hdr(MJArena.UI.NeonUI.Yellow, 2.2f), 0.14f, false,
                    new[] { new Vector3(0f, -60f, 0f), new Vector3(0f, 60f, 0f) }, 5);
                chaseLine.useWorldSpace = false;
            }
            if (!chaseLine.gameObject.activeSelf) chaseLine.gameObject.SetActive(true);
            chaseLine.transform.parent.position = new Vector3(level.XOf(distance + OutrunMargin), level.baseGroundY, 0f);
            if (!chaseLine.transform.parent.gameObject.activeSelf) chaseLine.transform.parent.gameObject.SetActive(true);
        }
    }
}
