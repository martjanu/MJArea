using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace MJArena.Net
{
    public enum MatchPhase { Waiting, Countdown, Running, RunResults, MatchOver }

    /// <summary>
    /// The match rules, run by the host (Photon "master client").
    /// If the host leaves, Photon hands this object to another player automatically.
    /// </summary>
    public class MatchState : NetworkBehaviour
    {
        public static MatchState Instance { get; private set; }

        public const int MaxPlayers = 15;
        public const int MinRoomPlayers = 2;
        public const int MaxRuns = 10;
        /// <summary>Networked dictionary size; must be >= MaxPlayers.</summary>
        const int Cap = 16;

        [Header("Rules")]
        public int runsPerMatch = 3;
        public int minPlayersToStart = 2;
        [Tooltip("Deaths closer than this (meters) count as the same moment.")]
        public float sameMomentDistance = 0.15f;
        [Tooltip("Finish-line crossings closer than this (seconds) share a place.")]
        public float sameMomentSeconds = 0.02f;

        [Header("Timing (seconds)")]
        public float countdownSeconds = 3f;
        public float resultsSeconds = 5f;
        public float matchOverSeconds = 7f;

        [Networked] public MatchPhase Phase { get; set; }
        [Networked] public int RunNumber { get; set; }
        /// <summary>Runs per match chosen when the room was created (0 = not set yet).</summary>
        [Networked] public int Runs { get; set; }
        public int RunsPerMatch { get { return Runs > 0 ? Runs : runsPerMatch; } }
        [Networked] public int Seed { get; set; }
        /// <summary>Track of the room, chosen when it was created: 0 = not set yet, 1 = full track, 2 = 1 km sprint.</summary>
        [Networked] public int TrackMode { get; set; }
        /// <summary>The room's sprint map (Maps; picked by whoever created the room). A full-track room's
        /// tie-break sprint runs on NEON DASH.</summary>
        [Networked] public int MapId { get; set; }
        /// <summary>The map of a run of this kind.</summary>
        public int MapFor(LevelGenerator.TrackKind kind) { return MapId; }   // a castle has the same id as a full track and a sprint
        public bool Sprint { get { return TrackMode == 2; } }
        /// <summary>MARATHON 10 KM room (TrackMode 3): times instead of points, the last run a pursuit start.</summary>
        public bool Marathon { get { return TrackMode == 3; } }
        /// <summary>The track of the current run: a sprint room always sprints, and so does a match's tie-break
        /// (final) run - a plain race to the line on the straight, everyone from the same start.</summary>
        public LevelGenerator.TrackKind RunKind { get { return Marathon ? LevelGenerator.TrackKind.Marathon : Sprint || IsFinalRun ? LevelGenerator.TrackKind.Sprint : LevelGenerator.TrackKind.Normal; } }
        /// <summary>MARATHON pursuit: the last run of 2+ - everyone sets off as far behind the leader as their total time is.</summary>
        public bool Pursuit { get { return Marathon && RunsPerMatch >= 2 && RunNumber == RunsPerMatch; } }
        /// <summary>Network time the current run's start gun went (the countdown's end, set by the host).</summary>
        [Networked] public float RunStartTime { get; set; }
        /// <summary>MARATHON: time over the runs so far / in the last run, per player (seconds).</summary>
        [Networked, Capacity(Cap)] public NetworkDictionary<PlayerRef, float> TotalTimes => default;
        [Networked, Capacity(Cap)] public NetworkDictionary<PlayerRef, float> RunTimes => default;
        /// <summary>The match's fastest single run by a human (the stopwatch icon, +25 XP at the end; developer 2026-12-01).</summary>
        [Networked] public PlayerRef FastestRunner { get; set; }
        [Networked] public float FastestRunTime { get; set; }

        /// <summary>How long after the start gun this player sets off: 0, or in the pursuit their total time behind the leader.</summary>
        public float StartDelayOf(PlayerRef p)
        {
            if (!Pursuit) return 0f;
            float mine, best = float.MaxValue;
            if (!TotalTimes.TryGet(p, out mine)) return 0f;
            foreach (var kv in TotalTimes) if (IsPresent(kv.Key)) best = Mathf.Min(best, kv.Value);
            return best == float.MaxValue ? 0f : Mathf.Max(0f, mine - best);
        }

        /// <summary>The pursuit queue: present players by total time (the first sets off first).</summary>
        public List<PlayerRef> PursuitOrder()
        {
            var list = new List<PlayerRef>();
            foreach (var kv in TotalTimes) if (IsPresent(kv.Key)) list.Add(kv.Key);
            list.Sort((a, b) => { float ta, tb; TotalTimes.TryGet(a, out ta); TotalTimes.TryGet(b, out tb); return ta.CompareTo(tb); });
            return list;
        }
        [Networked] public TickTimer Timer { get; set; }
        [Networked] public PlayerRef Winner { get; set; }

        /// <summary>Match points of everyone who started the match.</summary>
        [Networked, Capacity(Cap)] public NetworkDictionary<PlayerRef, int> Totals => default;
        /// <summary>Players in the current run. -1 while running, then points earned.</summary>
        [Networked, Capacity(Cap)] public NetworkDictionary<PlayerRef, int> RunPoints => default;
        /// <summary>Place (1 = first) in the last finished run.</summary>
        [Networked, Capacity(Cap)] public NetworkDictionary<PlayerRef, int> RunPlaces => default;

        public PlayerRef Host { get { return Object.StateAuthority; } }
        public bool IsFinalRun { get { return RunNumber > RunsPerMatch; } }

        public float SecondsLeft
        {
            get
            {
                float? t = Timer.RemainingTime(Runner);
                return t.HasValue ? t.Value : 0f;
            }
        }

        public override void Spawned()
        {
            Instance = this;
            if (HasStateAuthority && Runs <= 0)
            {
                var game = MultiplayerGame.Instance;
                Runs = Mathf.Clamp(game != null ? game.RoomRuns : runsPerMatch, 1, MaxRuns);
            }
            if (HasStateAuthority && TrackMode == 0)
            {
                var game = MultiplayerGame.Instance;
                TrackMode = game != null && game.RoomMarathon ? 3 : game != null && game.RoomSprint ? 2 : 1;
                MapId = game != null ? game.RoomMap : 0;
            }
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (Instance == this) Instance = null;
        }

        public bool IsParticipant(PlayerRef p) { return RunPoints.ContainsKey(p); }

        public bool IsPresent(PlayerRef p)
        {
            if (NetPlayer.IsBotRef(p)) return NetPlayer.Find(p) != null;   // a bot is "present" while the host keeps it
            foreach (var a in Runner.ActivePlayers) if (a == p) return true;
            return false;
        }

        public int PresentPlayerCount()
        {
            int n = 0;
            foreach (var np in NetPlayer.All) if (np != null && np.Object != null && np.Object.IsValid && IsPresent(np.Owner)) n++;
            return n;
        }

        /// <summary>Everyone except the host has pressed READY.</summary>
        public bool AllReady
        {
            get
            {
                foreach (var np in NetPlayer.All)
                {
                    if (np == null || np.Object == null || !np.Object.IsValid || !IsPresent(np.Owner)) continue;
                    if (np.Owner == Host) continue;
                    if (!np.Ready) return false;
                }
                return true;
            }
        }

        public bool CanStart
        {
            get { return HasStateAuthority && Phase == MatchPhase.Waiting && PresentPlayerCount() >= minPlayersToStart && AllReady; }
        }

        // ---------- host actions ----------

        /// <param name="quickPlay">QUICK PLAY starts by itself: nobody presses READY.</param>
        public void StartMatch(bool quickPlay = false)
        {
            if (quickPlay ? !(HasStateAuthority && Phase == MatchPhase.Waiting && PresentPlayerCount() >= minPlayersToStart) : !CanStart) return;
            Totals.Clear();
            TotalTimes.Clear();
            RunTimes.Clear();
            FastestRunner = PlayerRef.None;
            FastestRunTime = 0f;
            foreach (var np in NetPlayer.All)
                if (np != null && np.Object != null && np.Object.IsValid && IsPresent(np.Owner) && Totals.Count < Cap)
                {
                    Totals.Set(np.Owner, 0);
                    TotalTimes.Set(np.Owner, 0f);
                }
            RunNumber = 0;
            Winner = PlayerRef.None;
            BeginRun();
        }

        void BeginRun()
        {
            RunNumber++;
            RunStartTime = 0f;   // (set again when this run's gun goes)
            Seed = Random.Range(1, int.MaxValue);
            RunPoints.Clear();
            RunPlaces.Clear();
            foreach (var p in Keys(Totals)) if (IsPresent(p)) RunPoints.Set(p, -1);
            Phase = MatchPhase.Countdown;
            Timer = TickTimer.CreateFromSeconds(Runner, countdownSeconds);
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority) return;

            switch (Phase)
            {
                case MatchPhase.Countdown:
                    if (Timer.Expired(Runner)) { Phase = MatchPhase.Running; Timer = TickTimer.None; RunStartTime = (float)Runner.SimulationTime; }
                    break;
                case MatchPhase.Running:
                    CheckRunEnd();
                    break;
                case MatchPhase.RunResults:
                    if (Timer.Expired(Runner)) AfterResults();
                    break;
                case MatchPhase.MatchOver:
                    if (Timer.Expired(Runner)) { Phase = MatchPhase.Waiting; Timer = TickTimer.None; }
                    break;
            }
        }

        bool IsOut(PlayerRef p)
        {
            if (!IsPresent(p)) return true;
            var np = NetPlayer.Find(p);
            if (np == null) return true;
            return np.RunId == RunNumber && (np.Dead || np.Finished);
        }

        bool AnyoneFinished()
        {
            foreach (var np in NetPlayer.All)
                if (np != null && np.Object != null && np.Object.IsValid && np.RunId == RunNumber && np.Finished) return true;
            return false;
        }

        void CheckRunEnd()
        {
            var parts = Keys(RunPoints);
            int alive = 0;
            PlayerRef last = PlayerRef.None;
            foreach (var p in parts) if (!IsOut(p)) { alive++; last = p; }
            if (alive == 0) { FinishRun(parts); return; }
            if (Marathon) return;   // a flat 10 km: everyone runs to the line (no "last one standing")
            if (parts.Count < 2) return;   // alone in the run: go until you crash
            // The last one standing has to outrun the furthest crash; their own client reports
            // when they're past it (NetPlayer.Outran) - or they crash and are ranked by distance.
            if (alive == 1 && !AnyoneFinished())   // once someone has finished, the rest just run to the line (or crash)
            {
                var np = NetPlayer.Find(last);
                if (np != null && np.Outran) FinishRun(parts);
            }
        }

        readonly List<RunScore> scores = new List<RunScore>();

        void FinishRun(List<PlayerRef> parts)
        {
            scores.Clear();
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                var s = new RunScore { index = i };
                var np = NetPlayer.Find(p);
                if (!IsPresent(p) || np == null) s.outcome = RunOutcome.Left;           // left the game: 0 points
                else if (np.RunId == RunNumber && np.Finished)                          // crossed the line: by order of crossing
                {
                    s.outcome = RunOutcome.Finished;
                    s.value = np.FinishTime;
                }
                else if (!IsOut(p)) s.outcome = RunOutcome.Standing;                    // last one standing
                else { s.outcome = RunOutcome.Crashed; s.value = np.DeathDistance; }
                scores.Add(s);
            }
            // the same moment: crashes within sameMomentDistance metres, or crossings within sameMomentSeconds
            RunRanking.Rank(scores, sameMomentDistance, sameMomentSeconds);

            int n = scores.Count;
            foreach (var s in scores)
            {
                var player = parts[s.index];
                int pts = s.outcome == RunOutcome.Left ? 0 : PointsFor(s.place, n);
                RunPlaces.Set(player, s.place + 1);
                RunPoints.Set(player, pts);
                int total;
                if (Totals.TryGet(player, out total)) Totals.Set(player, total + pts);
                // the run's time, from the player's own start (the pursuit gap isn't run time)
                var np2 = NetPlayer.Find(player);
                bool finished = s.outcome == RunOutcome.Finished && np2 != null;
                float rt = finished ? np2.FinishTime - (RunStartTime + StartDelayOf(player))
                                    : Mathf.Max(0f, (float)Runner.SimulationTime - RunStartTime) + 60f;   // (didn't finish: a minute's penalty)
                if (Marathon)
                {
                    RunTimes.Set(player, rt);
                    float tt;
                    if (TotalTimes.TryGet(player, out tt)) TotalTimes.Set(player, tt + rt);
                }
                // the match's fastest single run by a person (not a tie-break, not a bot)
                if (finished && !IsFinalRun && !NetPlayer.IsBotRef(player) && rt > 0f && (FastestRunTime <= 0f || rt < FastestRunTime))
                {
                    FastestRunTime = rt;
                    FastestRunner = player;
                }
            }

            Phase = MatchPhase.RunResults;
            Timer = TickTimer.CreateFromSeconds(Runner, resultsSeconds);
        }

        /// <summary>Last place 0, next 2, then +1 each, and the winner gets +2 over second place.</summary>
        public static int PointsFor(int placeIndex, int playerCount)
        {
            if (playerCount <= 1) return 0;
            int fromLast = playerCount - 1 - placeIndex;
            if (fromLast <= 0) return 0;
            int pts = 1 + fromLast;
            if (placeIndex == 0 && playerCount >= 3) pts += 1;
            return pts;
        }

        void AfterResults()
        {
            if (RunNumber < RunsPerMatch) { BeginRun(); return; }
            if (Marathon)
            {
                // the lowest total time wins (after a pursuit that's also who crossed the line first)
                PlayerRef fastest = PlayerRef.None;
                float bestTime = float.MaxValue;
                foreach (var kv in TotalTimes) if (IsPresent(kv.Key) && kv.Value < bestTime) { bestTime = kv.Value; fastest = kv.Key; }
                if (fastest == PlayerRef.None) { Phase = MatchPhase.Waiting; return; }
                Winner = fastest;
                Phase = MatchPhase.MatchOver;
                Timer = TickTimer.CreateFromSeconds(Runner, matchOverSeconds);
                return;
            }

            int best = int.MinValue, countBest = 0;
            PlayerRef bestPlayer = PlayerRef.None;
            foreach (var kv in Totals)
            {
                if (!IsPresent(kv.Key)) continue;
                if (kv.Value > best) { best = kv.Value; countBest = 1; bestPlayer = kv.Key; }
                else if (kv.Value == best) countBest++;
            }

            if (countBest == 0) { Phase = MatchPhase.Waiting; return; }
            if (countBest > 1) { BeginRun(); return; }   // tie for first: final run

            Winner = bestPlayer;
            Phase = MatchPhase.MatchOver;
            Timer = TickTimer.CreateFromSeconds(Runner, matchOverSeconds);
        }

        static List<PlayerRef> Keys(NetworkDictionary<PlayerRef, int> dict)
        {
            var list = new List<PlayerRef>();
            foreach (var kv in dict) list.Add(kv.Key);
            return list;
        }
    }
}
