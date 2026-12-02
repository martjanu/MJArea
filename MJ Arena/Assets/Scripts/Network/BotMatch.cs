using System.Collections.Generic;
using UnityEngine;

namespace MJArena.Net
{
    /// <summary>
    /// Offline match against bots. Same rules and scoring as an online match
    /// (runs, last one standing, PointsFor, final run on a tie), all on this device.
    /// </summary>
    public class BotMatch
    {
        public enum Phase { Countdown, Running, RunResults, MatchOver }

        public class Participant
        {
            public string Name;
            public Color Color;
            public bool IsBot;
            public RunnerController Runner;
            public BotBrain Brain;
            public int Total, RunPoints, RunPlace;
            public bool Dead;
            public float DeathDistance;
            public int FinishOrder;   // 1 = crossed the finish line first, 0 = didn't
            public float FinishTime;
            public float StartDelay;
            public bool Started;
            /// <summary>MARATHON: this run's time and the time over all runs so far (seconds; the lower the better).</summary>
            public float RunTime, TotalTime;
        }

        public const int MaxBots = 14;
        /// <summary>Once you've crashed, the rest of the run plays this much faster (bots think in
        /// FixedUpdate, so they behave exactly the same - only the waiting gets shorter).</summary>
        public const float SpectateSpeed = 3f;
        /// <summary>The runner the camera follows while you spectate (the leader), or null.</summary>
        public Participant Watched { get; private set; }
        public bool FastForward { get { return Time.timeScale > 1.01f && Spectating && !SimRunUntilAllDead; } }

        /// <summary>Tests only: a run lasts until every runner crashed (to measure how far bots get).</summary>
        public static bool SimRunUntilAllDead;
        public const string BotsKey = "MJArena.BotCount", RunsKey = "MJArena.BotRuns", DiffKey = "MJArena.BotDifficulty", SprintKey = "MJArena.BotSprint";

        public static readonly string[] Names =
        {
            "Tomas", "Eva", "Rokas", "Lina", "Matas", "Ema", "Lukas", "Gabija", "Jonas", "Ieva",
            "Paulius", "Greta", "Dovydas", "Kotryna", "Marius", "Agne", "Nojus", "Ruta", "Simas", "Austeja",
            "Leo", "Mia", "Max", "Zoe", "Alex", "Nina", "Oskar", "Sara",
        };

        static readonly Color[] Palette =
        {
            new Color(1f, 0.24f, 0.66f), new Color(1f, 0.82f, 0.24f), new Color(0.55f, 1f, 0.3f),
            new Color(1f, 0.55f, 0.2f), new Color(0.65f, 0.45f, 1f), new Color(1f, 1f, 1f),
            new Color(1f, 0.32f, 0.32f), new Color(0.4f, 1f, 0.72f), new Color(0.38f, 0.55f, 1f),
            new Color(1f, 0.62f, 0.86f), new Color(1f, 0.78f, 0.58f), new Color(0.82f, 0.72f, 1f),
            new Color(0.85f, 1f, 0.45f), new Color(0.78f, 0.36f, 1f), new Color(1f, 0.42f, 0.5f),
        };

        public readonly List<Participant> Players = new List<Participant>();
        public Phase CurrentPhase { get; private set; }
        public int RunNumber { get; private set; }
        public int Runs { get; private set; }
        public BotDifficulty Difficulty { get; private set; }
        public Participant Winner { get; private set; }
        public bool IsFinalRun { get { return RunNumber > Runs; } }
        /// <summary>Every run is the 1 km straight (chosen in the bot match setup).</summary>
        public bool Sprint { get; private set; }
        /// <summary>The track of the current run: a sprint match always sprints, and so does the tie-break run.</summary>
        public LevelGenerator.TrackKind RunKind { get { return Marathon ? LevelGenerator.TrackKind.Marathon : Sprint || IsFinalRun ? LevelGenerator.TrackKind.Sprint : LevelGenerator.TrackKind.Normal; } }
        /// <summary>MARATHON 10 KM: times instead of points, the last run a pursuit start (developer 2026-12-01).</summary>
        public bool Marathon { get; private set; }
        /// <summary>MARATHON: this run is the pursuit (the last of 2+): everyone sets off as far behind the leader as
        /// their total time is (the leader first, like the pentathlon's final event).</summary>
        public bool Pursuit { get { return Marathon && Runs >= 2 && RunNumber == Runs; } }
        /// <summary>Who ran the match's fastest single run (bots too), and its time - the stopwatch icon; +25 XP if it's
        /// you at the end (developer 2026-12-01). Not the tie-break run.</summary>
        public Participant FastestRunner { get; private set; }
        public float FastestRunTime { get; private set; }
        public float SecondsLeft { get { return Mathf.Max(0f, phaseEnd - Time.time); } }
        public bool Finished { get; private set; }
        public Participant Me { get { return Players[0]; } }

        readonly MultiplayerGame game;
        readonly List<GameObject> botObjects = new List<GameObject>();
        float phaseEnd;
        readonly float countdownSeconds = 3f, resultsSeconds = 5f, matchOverSeconds = 7f;
        const float SameMomentDistance = 0.15f;
        /// <summary>Crossings closer than this (seconds) share a place - only a real photo finish.</summary>
        const float SameMomentSeconds = 0.02f;

        public BotMatch(MultiplayerGame g, int bots, int runs, BotDifficulty difficulty, bool sprint = false, bool marathon = false)
        {
            game = g;
            Marathon = marathon;
            if (marathon) sprint = false;
            Sprint = sprint;
            Runs = Mathf.Clamp(runs, 1, MatchState.MaxRuns);
            Difficulty = sprint || marathon ? BotDifficulty.Normal : difficulty;   // a sprint / the marathon has no difficulty levels
            bots = Mathf.Clamp(bots, 1, MaxBots);

            // same timing as online matches (values from the MatchState prefab)
            var ms = g.matchPrefab != null ? g.matchPrefab.GetComponent<MatchState>() : null;
            if (ms != null)
            {
                countdownSeconds = ms.countdownSeconds;
                resultsSeconds = ms.resultsSeconds;
                matchOverSeconds = ms.matchOverSeconds;
            }

            Players.Add(new Participant { Name = MultiplayerGame.LocalNick, Color = MJArena.UI.NeonUI.Cyan, IsBot = false, Runner = g.runner });

            var names = new List<string>(Names);
            var rnd = new System.Random();
            for (int i = 0; i < bots; i++)
            {
                int k = rnd.Next(names.Count);
                string name = names[k];
                names.RemoveAt(k);

                var go = Object.Instantiate(g.runner.gameObject, g.SpawnPoint, Quaternion.identity);
                go.name = "Bot " + name;
                botObjects.Add(go);
                var r = go.GetComponent<RunnerController>();
                r.level = g.level;
                var brain = go.AddComponent<BotBrain>();
                // a sprint has no difficulty levels: every bot is the same (Normal timing, average talent)
                if (sprint || marathon) brain.Setup(r, g.level, BotDifficulty.Normal, 1f, rnd.Next());
                else brain.Setup(r, g.level, difficulty, Talent(rnd), rnd.Next());
                if (r.Outfit != null) r.Outfit.look = Cosmetics.Random(rnd);   // after Setup: no longer the local player
                var vis = go.GetComponentInChildren<StickmanVisual>();
                Color c = Palette[i % Palette.Length];
                if (vis != null)
                {
                    // see-through and behind you, like other players online: your own runner stays easy to read
                    vis.SetColor(c, 1.6f, 0.55f);
                    vis.SetSortingOffset(-10);
                }
                Players.Add(new Participant { Name = name, Color = c, IsBot = true, Runner = r, Brain = brain });
            }

            // runners pass through each other
            foreach (var a in Players)
                foreach (var b in Players)
                    if (a != b && a.Runner.Collider != null && b.Runner.Collider != null)
                        Physics2D.IgnoreCollision(a.Runner.Collider, b.Runner.Collider, true);
        }

        /// <summary>Each bot's personal skill: around 1, a few clearly better or worse (lower = fewer mistakes).</summary>
        public static float Talent(System.Random rnd)
        {
            double u1 = System.Math.Max(1e-6, rnd.NextDouble()), u2 = rnd.NextDouble();
            double g = System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Cos(2.0 * System.Math.PI * u2);
            return Mathf.Clamp((float)System.Math.Exp(g * 0.35), 0.45f, 2.2f);
        }

        public void Begin()
        {
            foreach (var p in Players) { p.Total = 0; p.TotalTime = 0f; p.RunTime = 0f; }
            FastestRunner = null;
            FastestRunTime = 0f;
            RunNumber = 0;
            Winner = null;
            BeginRun();
        }

        void BeginRun()
        {
            RunNumber++;
            int seed = Random.Range(1, int.MaxValue);
            // the start line: a sprint all on one spot; the full track 1 m apart, the most points at the back,
            // equal points in a random order (as online, `MultiplayerGame.StartSpot`)
            bool sprint = RunKind != LevelGenerator.TrackKind.Normal;   // (sprint and marathon: all on one spot)
            float leaderTime = float.MaxValue;
            foreach (var q in Players) leaderTime = Mathf.Min(leaderTime, q.TotalTime);
            var line = new List<Participant>(Players);
            line.Sort((a, b) => a.Total != b.Total ? b.Total.CompareTo(a.Total)
                : MultiplayerGame.TieKey(seed, Players.IndexOf(a)).CompareTo(MultiplayerGame.TieKey(seed, Players.IndexOf(b))));
            // the marathon pursuit: a queue behind the line, the best total time at the front (it sets off first)
            var queueOrder = new List<Participant>(Players);
            queueOrder.Sort((a, b) => a.TotalTime.CompareTo(b.TotalTime));
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                float ahead = Pursuit ? -queueOrder.IndexOf(p) * QueueGap : sprint ? 0f : line.IndexOf(p) * MultiplayerGame.StartLineGap;
                p.Runner.ResetAt(game.SpawnPoint + new Vector3(ahead, 0f, 0f), game.SpawnPoint.x);
                p.StartDelay = Pursuit ? p.TotalTime - leaderTime : 0f;   // everyone together - or the marathon pursuit
                p.RunTime = 0f;
                p.Started = false;
                p.Runner.SetHidden(false);
                p.Dead = false;
                p.RunPoints = 0;
                p.RunPlace = 0;
                p.DeathDistance = 0f;
                p.FinishOrder = 0;
                if (p.Brain != null) p.Brain.ResetForRun();
            }
            // HARD: two bots (a new pair every run) always make it to the finish - no mistakes, and a crash brings
            // them back like a second life - so there is always someone to beat
            var bots = new List<Participant>();
            foreach (var p in Players)
                if (p.IsBot) { p.Runner.keepGoing = false; if (p.Brain != null) p.Brain.anchor = false; bots.Add(p); }
            if (Difficulty == BotDifficulty.Hard)
                for (int k = 0; k < 2 && bots.Count > 0; k++)
                {
                    int i = Random.Range(0, bots.Count);
                    bots[i].Runner.keepGoing = true;
                    if (bots[i].Brain != null) bots[i].Brain.anchor = true;
                    bots.RemoveAt(i);
                }
            finishers = 0;
            game.level.ClearInterestRange();
            game.level.ResetTrack(seed, RunKind, Marathon ? Maps.Galaxy : Maps.OnlineChoice(Sprint));   // a tie-break sprint: the same map id (castle -> castle sprint)
            game.cameraFollow.target = game.runner.transform;
            game.cameraFollow.Snap();
            CurrentPhase = Phase.Countdown;
            phaseEnd = Time.time + countdownSeconds;
        }

        /// <summary>Still running: not crashed and not past the finish line.</summary>
        public int AliveCount
        {
            get { int n = 0; foreach (var p in Players) if (!p.Dead && p.FinishOrder == 0) n++; return n; }
        }
        int finishers;

        public bool Spectating { get { return (Me.Dead || Me.FinishOrder > 0) && CurrentPhase == Phase.Running; } }

        float runStartTime;

        void StartDueRunners()
        {
            foreach (var p in Players)
                if (!p.Started && Time.time >= runStartTime + p.StartDelay)
                {
                    p.Started = true;
                    p.Runner.StartRunning();
                    if (Pursuit) AudioManager.Play(Sfx.StartGun, p.IsBot ? 0.5f : 1f);   // the starting pistol for each one
                }
            UpdateQueue();
        }

        // ---------- MARATHON pursuit: the start queue ----------

        /// <summary>How far apart runners stand in the pursuit queue (m) and how fast they shuffle up to the line.</summary>
        public const float QueueGap = 1.3f, QueueWalk = 1.1f;
        readonly List<Participant> queue = new List<Participant>();

        /// <summary>Everyone still waiting walks slowly up the queue; the next to go reaches the line just in time
        /// (quicker when their turn comes soon after the one before - developer 2026-12-01).</summary>
        void UpdateQueue()
        {
            if (!Pursuit) return;
            queue.Clear();
            foreach (var p in Players) if (!p.Started) queue.Add(p);
            queue.Sort((a, b) => a.StartDelay.CompareTo(b.StartDelay));
            float lineX = game.SpawnPoint.x;
            for (int k = 0; k < queue.Count; k++)
            {
                var r = queue[k].Runner;
                float target = lineX - k * QueueGap;
                float dueIn = runStartTime + queue[k].StartDelay - Time.time;
                float dist = target - r.transform.position.x;
                r.QueueTargetX = target;
                r.QueueWalkSpeed = k == 0 ? Mathf.Max(QueueWalk, dist / Mathf.Max(0.15f, dueIn)) : QueueWalk;
            }
        }

        /// <summary>MARATHON pursuit: seconds until you set off (0 = running or not a pursuit).</summary>
        public float MyStartIn
        {
            get { return Pursuit && CurrentPhase == Phase.Running && !Me.Started ? Mathf.Max(0f, runStartTime + Me.StartDelay - Time.time) : 0f; }
        }

        public void Tick()
        {
            switch (CurrentPhase)
            {
                case Phase.Countdown:
                    if (Time.time >= phaseEnd)
                    {
                        runStartTime = Time.time;
                        CurrentPhase = Phase.Running;
                        StartDueRunners();
                    }
                    break;

                case Phase.Running:
                    StartDueRunners();
                    foreach (var p in Players)
                    {
                        if (!p.Dead && p.Runner.IsDead) { p.Dead = true; p.DeathDistance = Mathf.Max(0f, p.Runner.Distance); }
                        if (p.FinishOrder == 0 && p.Runner.Finished)
                        {
                            p.FinishOrder = ++finishers;
                            p.FinishTime = p.Runner.CrossTime;
                            p.RunTime = p.FinishTime - (runStartTime + p.StartDelay);   // (from its own start: the pursuit gap isn't run time)
                        }
                    }
                    if (AliveCount == 0 || (!Marathon && Players.Count >= 2 && !SimRunUntilAllDead && finishers == 0 && LastOneOutran()))
                    {
                        if (!SimRunUntilAllDead) SetSpeed(1f);
                        Watched = null;
                        game.ChaseTarget = -1f;
                        game.ShowChaseLine(-1f);
                        FinishRun();
                        break;
                    }
                    UpdateCameraAndTrack();
                    if (!SimRunUntilAllDead) SetSpeed(Me.Dead || Me.FinishOrder > 0 ? SpectateSpeed : 1f);
                    break;

                case Phase.RunResults:
                case Phase.MatchOver:
                    break;   // wait for the player to press NEXT (Continue)
            }
        }

        /// <summary>
        /// Last one standing has to outrun the furthest crash to win the run (otherwise they're
        /// ranked by where they crash). Shows the finish line meanwhile.
        /// </summary>
        /// <summary>Tests: everyone runs on to the finish (or a crash) - no "last one standing" end.</summary>
        public static bool NoLastStanding;

        bool LastOneOutran()
        {
            if (NoLastStanding) return false;
            Participant last = null;
            int alive = 0;
            float best = 0f;
            foreach (var p in Players)
            {
                if (!p.Dead && p.FinishOrder == 0) { alive++; last = p; }
                else if (p.Dead) best = Mathf.Max(best, p.DeathDistance);
            }
            game.ChaseTarget = alive == 1 ? best : -1f;
            game.ShowChaseLine(game.ChaseTarget);
            if (alive != 1 || !last.Started || last.Runner.Distance <= best + MultiplayerGame.OutrunMargin) return false;
            last.Runner.Freeze();
            return true;
        }

        float spectateSince = -1f;
        /// <summary>Bots still running (how many you can switch between while spectating).</summary>
        public int AliveBots { get { return spectateList.Count; } }
        readonly List<Participant> spectateList = new List<Participant>();

        void UpdateCameraAndTrack()
        {
            Participant leader = null;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var p in Players)
            {
                if (p.Dead) continue;
                float x = p.Runner.transform.position.x;
                lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x);
                if (leader == null || p.Runner.Distance > leader.Runner.Distance) leader = p;
            }
            // (the marathon keeps the whole flat track between the last runner and the first: a pursuit spreads them
            // over kilometres, and the ground mustn't vanish under the ones behind)
            if (leader != null) game.level.SetInterestRange(game.level.IsMarathon ? lo : Mathf.Max(lo, hi - 400f), hi);

            // spectating: lock onto one bot (the leader at first); tap / click = the next one by distance
            if (Me.Dead || Me.FinishOrder > 0)
            {
                if (spectateSince < 0f) spectateSince = Time.time;
                spectateList.Clear();
                foreach (var p in Players) if (!p.Dead && p.FinishOrder == 0 && p.IsBot) spectateList.Add(p);
                spectateList.Sort((a, b) => b.Runner.Distance.CompareTo(a.Runner.Distance));
                if (spectateList.Count > 0)
                {
                    int idx = spectateList.IndexOf(Watched);
                    if (idx < 0) idx = 0;
                    else if (Time.time - spectateSince > 0.6f && GameInput.SpectateTapThisFrame()) idx = (idx + 1) % spectateList.Count;
                    Watched = spectateList[idx];
                }
                else Watched = null;
            }
            else { Watched = null; spectateSince = -1f; }
            Transform target = !(Me.Dead || Me.FinishOrder > 0) ? game.runner.transform : (Watched != null ? Watched.Runner.transform : game.runner.transform);
            if (game.cameraFollow.target != target)
            {
                game.cameraFollow.target = target;
                game.cameraFollow.Snap();
            }
        }

        readonly List<RunScore> scores = new List<RunScore>();

        void FinishRun()
        {
            scores.Clear();
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                // finishers by time, then the last one standing, then by crash distance
                var s = new RunScore { index = i };
                if (p.FinishOrder > 0) { s.outcome = RunOutcome.Finished; s.value = p.FinishTime; }
                else if (p.Dead) { s.outcome = RunOutcome.Crashed; s.value = p.DeathDistance; }
                else { s.outcome = RunOutcome.Standing; p.Runner.Freeze(); }
                scores.Add(s);
            }
            RunRanking.Rank(scores, SameMomentDistance, SameMomentSeconds);   // crashes within 0.15 m, or crossings within 0.02 s

            int n = scores.Count;
            foreach (var s in scores)
            {
                var p = Players[s.index];
                int pts = MatchState.PointsFor(s.place, n);
                p.RunPlace = s.place + 1;
                p.RunPoints = pts;
                p.Total += pts;   // (the marathon still keeps points for XP / coins; its standings are by time)
                if (p.FinishOrder > 0 && !IsFinalRun && p.RunTime > 0f && (FastestRunTime <= 0f || p.RunTime < FastestRunTime))
                {
                    FastestRunTime = p.RunTime;
                    FastestRunner = p;
                }
                if (Marathon)
                {
                    if (p.FinishOrder == 0) p.RunTime = Mathf.Max(0f, Time.time - (runStartTime + p.StartDelay)) + 60f;   // (never happens on a flat track: a minute's penalty)
                    p.TotalTime += p.RunTime;
                }
            }
            CurrentPhase = Phase.RunResults;
            phaseEnd = Time.time + resultsSeconds;
        }

        /// <summary>The player pressed NEXT on the results card.</summary>
        public void Continue()
        {
            if (CurrentPhase == Phase.RunResults) AfterResults();
            else if (CurrentPhase == Phase.MatchOver) Finished = true;
        }

        /// <summary>What the results-card button should say.</summary>
        public string ContinueLabel
        {
            get
            {
                if (CurrentPhase == Phase.MatchOver) return "DONE";
                if (RunNumber < Runs) return "NEXT RUN";
                return "CONTINUE";
            }
        }

        void AfterResults()
        {
            if (RunNumber < Runs) { BeginRun(); return; }
            if (Marathon)
            {
                // the lowest total time wins (after a pursuit that's also who crossed the line first)
                Participant fastest = null;
                foreach (var p in Players) if (fastest == null || p.TotalTime < fastest.TotalTime) fastest = p;
                Winner = fastest;
                CurrentPhase = Phase.MatchOver;
                phaseEnd = Time.time + matchOverSeconds;
                return;
            }

            int best = int.MinValue, countBest = 0;
            Participant bestP = null;
            foreach (var p in Players)
            {
                if (p.Total > best) { best = p.Total; countBest = 1; bestP = p; }
                else if (p.Total == best) countBest++;
            }
            if (countBest > 1) { BeginRun(); return; }   // tie for first: final run

            Winner = bestP;
            CurrentPhase = Phase.MatchOver;
            phaseEnd = Time.time + matchOverSeconds;
        }

        readonly List<Participant> zapPick = new List<Participant>();

        /// <summary>LIGHTNING opened by this runner: strikes up to 3 random rivals still running (stunned, their
        /// effect gone - unless a shield or ice takes it), and jolts everyone else close to a strike (not the caster).</summary>
        public void CastLightning(RunnerController caster)
        {
            zapPick.Clear();
            foreach (var p in Players)
                if (p.Runner != caster && p.Started && !p.Dead && p.FinishOrder == 0) zapPick.Add(p);
            // only the leading 80% of them can be struck
            zapPick.Sort((a, b) => b.Runner.Distance.CompareTo(a.Runner.Distance));
            int pool = BoxEffects.LightningPool(zapPick.Count);
            zapPick.RemoveRange(pool, zapPick.Count - pool);
            for (int i = 0; i < (caster != null ? caster.LightningTargetsNow : BoxEffects.LightningTargets) && zapPick.Count > 0; i++)
            {
                int k = Random.Range(0, zapPick.Count);
                var hit = zapPick[k].Runner;
                zapPick.RemoveAt(k);
                int style = caster != null && caster.Outfit != null ? caster.Outfit.look[CosmeticSlot.Lightning] : 0;
                LightningFx.Strike(hit.transform.position, style);
                hit.Zap(style);   // the shock in the caster's style too
                foreach (var p in Players)
                    if (p.Runner != hit && p.Runner != caster && Mathf.Abs(p.Runner.transform.position.x - hit.transform.position.x) <= BoxEffects.SplashMeters)
                        p.Runner.Jolt(style);
            }
        }

        /// <summary>ICE STORM (a third FREEZE on the straight): every rival still running is frozen.</summary>
        public void CastFreeze(RunnerController caster)
        {
            if (caster == null) return;
            foreach (var p in Players)
                if (p.Runner != caster && p.Started && !p.Dead && p.FinishOrder == 0)
                    p.Runner.FreezeBy();
        }

        /// <summary>Rivals of this runner still in the race (running or finished; crashed ones don't count),
        /// and how many of them are ahead of it.</summary>
        public int RunnersAhead(RunnerController asking, out int rivals, out float leader)
        {
            int ahead = 0;
            rivals = 0;
            leader = asking.Distance;
            foreach (var p in Players)
            {
                if (p.Dead || p.Runner == asking || p.Runner.IsDead) continue;
                float d = p.FinishOrder > 0 || p.Runner.Finished ? game.level.FinishDistance : p.Runner.Distance;
                rivals++;
                if (d > asking.Distance) ahead++;
                leader = Mathf.Max(leader, d);
            }
            return ahead;
        }

        static void SetSpeed(float scale)
        {
            if (GameSettings.Paused) scale = 0f;   // the in-game settings are open
            if (!Mathf.Approximately(Time.timeScale, scale)) Time.timeScale = scale;
        }

        public void Dispose()
        {
            game.ChaseTarget = -1f;
            game.ShowChaseLine(-1f);
            if (!SimRunUntilAllDead) SetSpeed(1f);
            Watched = null;
            foreach (var go in botObjects) if (go != null) Object.Destroy(go);
            botObjects.Clear();
        }
    }
}
