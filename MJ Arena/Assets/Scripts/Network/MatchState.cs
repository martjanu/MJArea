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
        /// <summary>The track of the current run: a sprint room always sprints, and so does a match's tie-break
        /// (final) run - a plain race to the line on the straight, everyone from the same start.</summary>
        public LevelGenerator.TrackKind RunKind { get { return Sprint || IsFinalRun ? LevelGenerator.TrackKind.Sprint : LevelGenerator.TrackKind.Normal; } }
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
                TrackMode = game != null && game.RoomSprint ? 2 : 1;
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
            foreach (var np in NetPlayer.All)
                if (np != null && np.Object != null && np.Object.IsValid && IsPresent(np.Owner) && Totals.Count < Cap)
                    Totals.Set(np.Owner, 0);
            RunNumber = 0;
            Winner = PlayerRef.None;
            BeginRun();
        }

        void BeginRun()
        {
            RunNumber++;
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
                    if (Timer.Expired(Runner)) { Phase = MatchPhase.Running; Timer = TickTimer.None; }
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
