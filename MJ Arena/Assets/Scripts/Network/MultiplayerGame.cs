using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace MJArena.Net
{
    /// <summary>A public room as shown in the Join list.</summary>
    public class RoomListing
    {
        public string Code;
        public string Name;
        public string Host;
        public int Players;
        public int MaxPlayers;
        public bool Open;
        public bool IsFull { get { return Players >= MaxPlayers; } }
        /// <summary>A 1 km sprint room (the straight only) instead of the full track.</summary>
        public bool Sprint;
        public bool Marathon;
    }

    /// <summary>
    /// Networking side of the game: room create / join / browse, and running the matches.
    /// The menus (MenuController) call into this; this never draws UI itself.
    /// </summary>
    public partial class MultiplayerGame : MonoBehaviour, INetworkRunnerCallbacks
    {
        public static MultiplayerGame Instance { get; private set; }
        public static string LocalNick = "Player";
        public const int NickMaxLength = 10;
        public const int RoomNameMaxLength = 16;
        public const int CodeLength = 5;
        const string NickKey = "MJArena.Nick";
        const string CodeChars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        [Header("Scene")]
        public RunnerController runner;
        public LevelGenerator level;
        public CameraFollow cameraFollow;

        [Header("Network prefabs")]
        public NetworkObject playerPrefab;
        public NetworkObject matchPrefab;

        [Header("Look")]
        public bool enableBloom = true;
        public float bloomIntensity = 1.6f;
        public float bloomThreshold = 0.9f;

        public enum State { Offline, Connecting, InRoom, Practice, BotMatch }
        public State Status { get; private set; }
        public string RoomCode { get; private set; }
        public string RoomName { get; private set; }
        public bool RoomIsPublic { get; private set; }
        /// <summary>Player limit of the current room (set when it was created).</summary>
        public int RoomMaxPlayers { get; private set; }
        /// <summary>Runs per match of the current room (set when it was created).</summary>
        public int RoomRuns { get; private set; }
        /// <summary>The current room races the 1 km straight instead of the full track (set when it was created).</summary>
        public bool RoomSprint { get; private set; }
        /// <summary>The room is a MARATHON 10 KM room (session property "mode" = 2).</summary>
        public bool RoomMarathon { get; private set; }
        /// <summary>The current room's sprint map (Maps).</summary>
        public int RoomMap { get; private set; }
        /// <summary>The current room is a QUICK PLAY room (starts and fills itself, BACKLOG 6).</summary>
        public bool RoomQuickPlay { get; private set; }
        public int RoomBucket { get; private set; }

        const string MaxPlayersKey = "MJArena.CreateMaxPlayers";
        const string RunsKey = "MJArena.CreateRuns", SprintKey = "MJArena.CreateSprint";
        public static int SavedMaxPlayers { get { return Mathf.Clamp(PlayerPrefs.GetInt(MaxPlayersKey, MatchState.MaxPlayers), MatchState.MinRoomPlayers, MatchState.MaxPlayers); } }
        public static int SavedRuns { get { return Mathf.Clamp(PlayerPrefs.GetInt(RunsKey, 3), 1, MatchState.MaxRuns); } }
        public static bool SavedSprint { get { return PlayerPrefs.GetInt(SprintKey, 0) == 1; } }
        public bool RoomListReceived { get; private set; }
        public readonly List<RoomListing> PublicRooms = new List<RoomListing>();
        public NetworkRunner Runner { get { return net; } }

        /// <summary>Message the menu should show in a popup (errors, kicked, disconnected).</summary>
        public event Action<string> Notice;
        public event Action RoomsChanged;

        NetworkRunner net;

        // ---------- solo practice (offline, no network) ----------
        public enum PracticePhase { Countdown, Running, Crashed }
        [Header("Practice")]
        public float practiceCountdownSeconds = 3f;
        // practice keeps the best TIME of a finished run in both modes (BACKLOG 16); the old full-track best distance
        // ("MJArena.PracticeBest") isn't used any more
        public const string PracticeFullTimeKey = "MJArena.PracticeFullBestTime", PracticeSprintBestKey = "MJArena.PracticeSprintBest",
            PracticeMarathonBestKey = "MJArena.PracticeMarathonBest";
        /// <summary>Game modes (the MODE window): FULL 2.5 KM, SPRINT 1 KM, MARATHON 10 KM.</summary>
        public const int ModeFull = 0, ModeSprint = 1, ModeMarathon = 2;
        public static LevelGenerator.TrackKind KindOf(int mode)
        {
            return mode == ModeSprint ? LevelGenerator.TrackKind.Sprint : mode == ModeMarathon ? LevelGenerator.TrackKind.Marathon : LevelGenerator.TrackKind.Normal;
        }
        /// <summary>The practice mode being run (ModeFull / ModeSprint / ModeMarathon).</summary>
        public int PracticeMode { get; private set; }
        public bool PracticeIsMarathon { get { return PracticeMode == ModeMarathon; } }
        /// <summary>Where practice keeps its best time for a mode.</summary>
        public static string PracticeBestKeyOf(int mode) { return mode == ModeSprint ? PracticeSprintBestKey : mode == ModeMarathon ? PracticeMarathonBestKey : PracticeFullTimeKey; }
        public PracticePhase Practice { get; private set; }
        /// <summary>Practice on the 1 km straight: the score is your time, not how far you got.</summary>
        public bool PracticeIsSprint { get; private set; }
        /// <summary>Best distance (normal track) or best time in seconds (sprint; 0 = none yet).</summary>
        public float PracticeBest { get; private set; }
        public bool PracticeNewBest { get; private set; }
        public float PracticeCountdownLeft { get { return Mathf.Max(0f, practiceGoTime - Time.time); } }
        public float PracticeDistance { get { return Practice == PracticePhase.Crashed ? practiceLastDistance : Mathf.Max(0f, runner.Distance); } }
        float practiceGoTime, practiceLastDistance;
        NetworkRunner lobbyRunner;
        float connectedTime;
        float matchSpawnTime = -10f;
        float hostDutyTime;
        int localRunId = -1;
        int startedRunId = -1;
        MatchPhase lastPhase = MatchPhase.Waiting;

        public Vector3 SpawnPoint { get { return new Vector3(0f, level.baseGroundY + 0.92f, 0f); } }

        /// <summary>The menus' background: this map's start (only while no game is on).</summary>
        public void PreviewMap(bool sprint, int map)
        {
            if (Status != State.Offline) return;
            runner.ResetAt(SpawnPoint);
            level.ResetTrack(0, sprint ? LevelGenerator.TrackKind.Sprint : LevelGenerator.TrackKind.Normal, map);
            cameraFollow.target = runner.transform;
            cameraFollow.Snap();
        }

        // ---------- nickname ----------

        public static bool HasNick { get { return PlayerPrefs.HasKey(NickKey); } }

        public static string CleanNick(string nick)
        {
            nick = (nick ?? "").Trim();
            if (nick.Length > NickMaxLength) nick = nick.Substring(0, NickMaxLength);
            return nick;
        }

        public static void SaveNick(string nick)
        {
            nick = CleanNick(nick);
            if (nick.Length == 0) return;
            LocalNick = nick;
            PlayerPrefs.SetString(NickKey, nick);
            PlayerPrefs.Save();
            if (NetPlayer.Local != null) NetPlayer.Local.SetNick(nick);
        }

        // ---------- lifecycle ----------

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            LocalNick = PlayerPrefs.GetString(NickKey, "Player");
            if (enableBloom) NeonPostFx.SetupBloom(bloomIntensity, bloomThreshold);
        }

        void Start()
        {
            // our own buttons / crumbling platforms are sent to the others (for their spectator view)
            TrackSwitch.Reported = id =>
            {
                if (Status == State.InRoom && NetPlayer.Local != null) NetPlayer.Local.ReportSwitch(id);
            };
            runner.Died += OnLocalDied;
            HookSprintBoxes();
            HookStats();
            runner.ResetAt(SpawnPoint);
            level.ResetTrack(0);
        }

        void OnDestroy()
        {
            if (runner != null) runner.Died -= OnLocalDied;
            UnhookSprintBoxes();
            UnhookStats();
            if (Instance == this) Instance = null;
        }

        // ---------- per frame ----------

        void Update()
        {
            UpdateStats();
            if (Status == State.InRoom && (net == null || !net.IsRunning))
            {
                Leave();
                if (Notice != null) Notice("Disconnected from the room.");
                return;
            }
            if (Status == State.Practice) { UpdatePractice(); return; }
            if (Status == State.BotMatch)
            {
                if (Bots != null) Bots.Tick();
                if (Bots == null || Bots.Finished) { ReturnToBotSetup = true; Leave(); }
                return;
            }
            if (Status != State.InRoom) return;

            var ms = MatchState.Instance;
            if (ms == null)
            {
                if (net.IsSharedModeMasterClient && Time.time - connectedTime > 1f && Time.time - matchSpawnTime > 5f)
                {
                    matchSpawnTime = Time.time;
                    net.Spawn(matchPrefab, Vector3.zero, Quaternion.identity);
                }
                return;
            }

            var me = NetPlayer.Local;
            if (me == null) return;

            if (net.IsSharedModeMasterClient) HostDuties(ms);

            var phase = ms.Phase;
            bool participant = ms.IsParticipant(net.LocalPlayer);

            if ((phase == MatchPhase.Countdown || phase == MatchPhase.Running) && localRunId != ms.RunNumber)
            {
                PrepareRun(ms.RunNumber, ms.Seed, ms.RunKind, !participant, me);
                // host: the bots take their places in the start line too and set off with everyone
                if (ms.HasStateAuthority)
                    foreach (var np in NetPlayer.All)
                        if (np != null && np.IsBot && np.HasStateAuthority && ms.IsParticipant(np.Owner))
                            np.PrepareBotRun(ms.RunNumber, StartSpot(ms, np.Owner), SpawnPoint.x, 0f);
                pursuitStarted.Clear();
            }
            if (ms.HasStateAuthority && (phase == MatchPhase.Running || (phase == MatchPhase.Countdown && ms.Timer.Expired(net))))
                foreach (var np in NetPlayer.All) if (np != null && np.IsBot && np.HasStateAuthority && PursuitDue(ms, np.Owner)) np.BotGo();
            if (ms.Pursuit && (phase == MatchPhase.Countdown || phase == MatchPhase.Running)) UpdateOnlineQueue(ms);

            // Start on the countdown's own end tick (the same moment on every machine) instead of
            // waiting for the host's "Running" to arrive over the network - otherwise whoever hears
            // it later starts later and trails behind everyone for the whole run.
            bool go = phase == MatchPhase.Running || (phase == MatchPhase.Countdown && ms.Timer.Expired(net));
            if (go && participant && localRunId == ms.RunNumber && startedRunId != ms.RunNumber && !runner.IsDead && PursuitDue(ms, net.LocalPlayer))
            {
                startedRunId = ms.RunNumber;
                runner.StartRunning();
            }

            // last one standing: outrun the furthest crash to win the run
            ChaseTarget = phase == MatchPhase.Running ? OnlineChaseTarget(ms) : -1f;
            if (ChaseTarget >= 0f && participant && runner.IsRunning && !runner.IsDead && !me.Outran
                && runner.Distance > ChaseTarget + OutrunMargin)
            {
                runner.Freeze();
                me.ReportOutran();
            }
            // run over while we're still standing (we won it): stay put instead of running on and crashing
            if (phase == MatchPhase.RunResults || phase == MatchPhase.MatchOver)
            {
                if (runner.IsRunning && !runner.IsDead) runner.Freeze();
                foreach (var np in NetPlayer.All) if (np != null && np.IsBot && np.HasStateAuthority) np.FreezeBot();   // the host's bots too
            }
            ShowChaseLine(ChaseTarget);
            if (ms.HasStateAuthority) UpdateBotFastForward(ms, phase);
            if (RoomRanked && UpdateRanked(ms)) return;   // left the empty room to look around: the room is gone
            else if (ms.HasStateAuthority && RoomQuickPlay) UpdateQuickPlay(ms);

            if (phase == MatchPhase.Waiting && lastPhase != MatchPhase.Waiting)
            {
                foreach (var np in NetPlayer.All) if (np != null && np.IsBot && np.HasStateAuthority) np.BotToLobby();
                localRunId = -1;
                startedRunId = -1;   // a new match restarts at run 1 - without this nobody would start running
                runner.ResetAt(SpawnPoint);
                runner.SetHidden(false);
                level.ResetTrack(0);
                me.ResetForRun(0, false);
                me.SetReady(false);
                cameraFollow.target = runner.transform;
                cameraFollow.Snap();
            }
            lastPhase = phase;

            UpdateTrackRange(ms);
            UpdateCamera(ms);
        }
    }
}
