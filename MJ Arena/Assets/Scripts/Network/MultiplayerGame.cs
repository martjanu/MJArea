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
    }

    /// <summary>
    /// Networking side of the game: room create / join / browse, and running the matches.
    /// The menus (MenuController) call into this; this never draws UI itself.
    /// </summary>
    public class MultiplayerGame : MonoBehaviour, INetworkRunnerCallbacks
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

        const string MaxPlayersKey = "MJArena.CreateMaxPlayers";
        const string RunsKey = "MJArena.CreateRuns";
        public static int SavedMaxPlayers { get { return Mathf.Clamp(PlayerPrefs.GetInt(MaxPlayersKey, MatchState.MaxPlayers), MatchState.MinRoomPlayers, MatchState.MaxPlayers); } }
        public static int SavedRuns { get { return Mathf.Clamp(PlayerPrefs.GetInt(RunsKey, 3), 1, MatchState.MaxRuns); } }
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
        const string PracticeBestKey = "MJArena.PracticeBest";
        public PracticePhase Practice { get; private set; }
        public float PracticeBest { get; private set; }
        public bool PracticeNewBest { get; private set; }
        public float PracticeCountdownLeft { get { return Mathf.Max(0f, practiceGoTime - Time.time); } }
        public float PracticeDistance { get { return Practice == PracticePhase.Crashed ? practiceLastDistance : Mathf.Max(0f, runner.Distance); } }
        float practiceGoTime, practiceLastDistance;
        NetworkRunner lobbyRunner;
        bool leaving;
        float connectedTime;
        float matchSpawnTime = -10f;
        float hostDutyTime;
        int localRunId = -1;
        int startedRunId = -1;
        MatchPhase lastPhase = MatchPhase.Waiting;

        public Vector3 SpawnPoint { get { return new Vector3(0f, level.baseGroundY + 0.92f, 0f); } }

        // ---------- bot match (offline) ----------
        public BotMatch Bots { get; private set; }
        /// <summary>Set when a bot match ends: the menu goes back to the bot setup screen.</summary>
        public bool ReturnToBotSetup { get; set; }

        public static int SavedBotCount { get { return Mathf.Clamp(PlayerPrefs.GetInt(BotMatch.BotsKey, 5), 1, BotMatch.MaxBots); } }
        public static int SavedBotRuns { get { return Mathf.Clamp(PlayerPrefs.GetInt(BotMatch.RunsKey, 3), 1, MatchState.MaxRuns); } }
        public static BotDifficulty SavedBotDifficulty { get { return (BotDifficulty)Mathf.Clamp(PlayerPrefs.GetInt(BotMatch.DiffKey, 1), 0, 2); } }

        public void StartBotMatch(int bots, int runs, BotDifficulty difficulty)
        {
            if (Status != State.Offline) return;
            StopBrowsing();
            PlayerPrefs.SetInt(BotMatch.BotsKey, bots);
            PlayerPrefs.SetInt(BotMatch.RunsKey, runs);
            PlayerPrefs.SetInt(BotMatch.DiffKey, (int)difficulty);
            PlayerPrefs.Save();
            Status = State.BotMatch;
            Bots = new BotMatch(this, bots, runs, difficulty);
            Bots.Begin();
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
            if (enableBloom) GameManager.SetupBloom(bloomIntensity, bloomThreshold);
        }

        void Start()
        {
            // our own buttons / crumbling platforms are sent to the others (for their spectator view)
            TrackSwitch.Reported = id =>
            {
                if (Status == State.InRoom && NetPlayer.Local != null) NetPlayer.Local.ReportSwitch(id);
            };
            runner.Died += OnLocalDied;
            runner.ResetAt(SpawnPoint);
            level.ResetTrack(0);
        }

        void OnDestroy()
        {
            if (runner != null) runner.Died -= OnLocalDied;
            if (Instance == this) Instance = null;
        }

        // ---------- solo practice ----------

        /// <summary>Single-player test run: no room, no network, endless random track.</summary>
        public void StartPractice()
        {
            if (Status != State.Offline) return;
            StopBrowsing();
            Status = State.Practice;
            PracticeBest = PlayerPrefs.GetFloat(PracticeBestKey, 0f);
            RestartPractice();
        }

        public void RestartPractice()
        {
            if (Status != State.Practice) return;
            runner.ResetAt(SpawnPoint);
            runner.SetHidden(false);
            level.ResetTrack(UnityEngine.Random.Range(1, int.MaxValue));
            cameraFollow.target = runner.transform;
            cameraFollow.Snap();
            Practice = PracticePhase.Countdown;
            practiceGoTime = Time.time + practiceCountdownSeconds;
            // the RETRY button must not stay selected (keyboard Space/Enter would "click" it again)
            if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            PracticeNewBest = false;
        }

        void UpdatePractice()
        {
            // safety: the runner must be alive and standing during the countdown
            if (Practice == PracticePhase.Countdown && runner.IsDead) runner.ResetAt(SpawnPoint);
            if (Practice == PracticePhase.Countdown && Time.time >= practiceGoTime)
            {
                Practice = PracticePhase.Running;
                runner.StartRunning();
            }
            // safety: running phase but the runner never started (e.g. it was reset late)
            if (Practice == PracticePhase.Running && !runner.IsRunning && !runner.IsDead && !runner.Finished) runner.StartRunning();
            // the finish line in practice: a moment of dancing, then the end card (3 km is the best there is)
            if (Practice == PracticePhase.Running && runner.Finished && !runner.IsRunning)
            {
                if (practiceFinishedAt < 0f) practiceFinishedAt = Time.time;
                else if (Time.time - practiceFinishedAt > 2.5f) { practiceFinishedAt = -1f; OnLocalDied("finish"); }
            }
            else practiceFinishedAt = -1f;
        }
        float practiceFinishedAt = -1f;

        // ---------- browsing public rooms ----------

        public bool IsBrowsing { get { return lobbyRunner != null; } }

        public async void StartBrowsing()
        {
            if (lobbyRunner != null || Status != State.Offline) return;
            RoomListReceived = false;
            var go = new GameObject("LobbyRunner");
            var r = go.AddComponent<NetworkRunner>();
            r.AddCallbacks(this);
            lobbyRunner = r;

            StartGameResult result = null;
            try { result = await r.JoinSessionLobby(SessionLobby.Shared); }
            catch (Exception e) { Debug.LogException(e); }

            if (lobbyRunner == r && (result == null || !result.Ok))
            {
                StopBrowsing();
                if (Notice != null) Notice("Could not load the room list. Check your internet connection.");
            }
        }

        public void StopBrowsing()
        {
            if (lobbyRunner != null)
            {
                var r = lobbyRunner;
                lobbyRunner = null;
                if (r != null) r.Shutdown();
            }
            PublicRooms.Clear();
            RoomListReceived = false;
        }

        // ---------- create / join / leave ----------

        public void CreateRoom(string roomName, bool isPublic, int maxPlayers, int runs)
        {
            roomName = (roomName ?? "").Trim();
            if (roomName.Length == 0) roomName = LocalNick + " room";
            if (roomName.Length > RoomNameMaxLength) roomName = roomName.Substring(0, RoomNameMaxLength);
            maxPlayers = Mathf.Clamp(maxPlayers, MatchState.MinRoomPlayers, MatchState.MaxPlayers);
            runs = Mathf.Clamp(runs, 1, MatchState.MaxRuns);
            PlayerPrefs.SetInt(MaxPlayersKey, maxPlayers);
            PlayerPrefs.SetInt(RunsKey, runs);
            PlayerPrefs.Save();
            StartSession(NewCode(), roomName, isPublic, true, maxPlayers, runs);
        }

        public void JoinRoom(string code)
        {
            code = (code ?? "").Trim().ToUpperInvariant();
            if (code.Length == 0) return;
            StartSession(code, null, false, false, MatchState.MaxPlayers, 0);
        }

        static string NewCode()
        {
            var chars = new char[CodeLength];
            for (int i = 0; i < chars.Length; i++) chars[i] = CodeChars[UnityEngine.Random.Range(0, CodeChars.Length)];
            return new string(chars);
        }

        async void StartSession(string code, string roomName, bool isPublic, bool create, int maxPlayers, int runs)
        {
            if (Status != State.Offline) return;
            StopBrowsing();
            Status = State.Connecting;
            leaving = false;

            var go = new GameObject("NetworkRunner");
            var r = go.AddComponent<NetworkRunner>();
            r.ProvideInput = false;
            r.AddCallbacks(this);
            net = r;
            var sceneManager = go.AddComponent<NetworkSceneManagerDefault>();
            var objectProvider = go.AddComponent<NetworkObjectProviderDefault>();

            var args = new StartGameArgs
            {
                GameMode = GameMode.Shared,
                SessionName = code,
                PlayerCount = maxPlayers,
                SceneManager = sceneManager,
                ObjectProvider = objectProvider,
                EnableClientSessionCreation = create,
            };
            if (create)
            {
                args.IsVisible = isPublic;
                args.SessionProperties = new Dictionary<string, SessionProperty>
                {
                    { "name", roomName },
                    { "host", LocalNick },
                    { "runs", runs },
                };
            }

            StartGameResult result = null;
            try { result = await r.StartGame(args); }
            catch (Exception e) { Debug.LogException(e); }

            if (net != r) return; // left while connecting

            if (result != null && result.Ok)
            {
                Status = State.InRoom;
                RoomCode = code;
                RoomIsPublic = create ? isPublic : r.SessionInfo.IsVisible;
                RoomName = ReadProperty(r.SessionInfo.Properties, "name", create ? roomName : code);
                RoomMaxPlayers = Mathf.Clamp(r.SessionInfo.MaxPlayers > 0 ? r.SessionInfo.MaxPlayers : maxPlayers, 1, MatchState.MaxPlayers);
                RoomRuns = Mathf.Clamp(ReadIntProperty(r.SessionInfo.Properties, "runs", create ? runs : 3), 1, MatchState.MaxRuns);
                connectedTime = Time.time;
                matchSpawnTime = -10f;
                localRunId = -1;
                startedRunId = -1;
                lastPhase = MatchPhase.Waiting;
                r.Spawn(playerPrefab, SpawnPoint, Quaternion.identity, r.LocalPlayer);
            }
            else
            {
                string message = result == null ? "Could not connect." : FriendlyReason(result.ShutdownReason, create);
                net = null;
                Status = State.Offline;
                if (go != null) Destroy(go);
                if (Notice != null) Notice(message);
            }
        }

        static string FriendlyReason(ShutdownReason reason, bool creating)
        {
            switch (reason)
            {
                case ShutdownReason.GameNotFound: return "Room not found. Check the code.";
                case ShutdownReason.GameIsFull: return "This room is full.";
                case ShutdownReason.GameClosed: return "This room is already playing. Try again after the match.";
                case ShutdownReason.PhotonCloudTimeout:
                case ShutdownReason.ConnectionTimeout:
                case ShutdownReason.OperationTimeout: return "Connection timed out. Check your internet connection.";
                default: return (creating ? "Could not create the room" : "Could not join the room") + " (" + reason + ").";
            }
        }

        public void Leave()
        {
            leaving = true;
            ChaseTarget = -1f;
            ShowChaseLine(-1f);
            if (Bots != null)
            {
                Bots.Dispose();
                Bots = null;
                ReturnToBotSetup = true;
            }
            if (net != null)
            {
                var r = net;
                net = null;
                r.Shutdown();
            }
            Status = State.Offline;
            RoomCode = null;
            TrackSwitch.Mirror = null;
            localRunId = -1;
            startedRunId = -1;
            runner.ResetAt(SpawnPoint);
            runner.SetHidden(false);
            level.ResetTrack(0);
            cameraFollow.target = runner.transform;
            cameraFollow.Snap();
        }

        /// <summary>Called on the kicked player's machine.</summary>
        public void KickedByHost()
        {
            if (Status != State.InRoom) return;
            Leave();
            if (Notice != null) Notice("The host removed you from the room.");
        }

        // ---------- per frame ----------

        void Update()
        {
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
                PrepareRun(ms.RunNumber, ms.Seed, !participant, me);
                // host: the bots line up at the start too (they set off a moment after the humans)
                if (ms.HasStateAuthority)
                {
                    int k = 0;
                    foreach (var np in NetPlayer.All)
                        if (np != null && np.IsBot && np.HasStateAuthority && ms.IsParticipant(np.Owner))
                            np.PrepareBotRun(ms.RunNumber, SpawnPoint, BotStartGap + (k++) * BotStartSpread);
                }
            }
            if (ms.HasStateAuthority && (phase == MatchPhase.Running || (phase == MatchPhase.Countdown && ms.Timer.Expired(net))))
                foreach (var np in NetPlayer.All) if (np != null && np.IsBot && np.HasStateAuthority) np.BotGo();

            // Start on the countdown's own end tick (the same moment on every machine) instead of
            // waiting for the host's "Running" to arrive over the network - otherwise whoever hears
            // it later starts later and trails behind everyone for the whole run.
            bool go = phase == MatchPhase.Running || (phase == MatchPhase.Countdown && ms.Timer.Expired(net));
            if (go && participant && localRunId == ms.RunNumber && startedRunId != ms.RunNumber && !runner.IsDead)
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
            if ((phase == MatchPhase.RunResults || phase == MatchPhase.MatchOver) && runner.IsRunning && !runner.IsDead)
                runner.Freeze();
            ShowChaseLine(ChaseTarget);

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

        /// <summary>The host keeps the room list entry up to date (open/closed, host name).</summary>
        const float BotStartGap = 0.22f, BotStartSpread = 0.04f;   // seconds: bots set off just after the humans

        /// <summary>Host: fill the empty slots of the room with bots (Normal difficulty).</summary>
        public void AddBots()
        {
            var ms = MatchState.Instance;
            if (net == null || ms == null || !ms.HasStateAuthority || ms.Phase != MatchPhase.Waiting) return;
            var players = SortedPlayers();
            int max = RoomMaxPlayers > 0 ? RoomMaxPlayers : MatchState.MaxPlayers;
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
                    });
                }
            }
            catch (Exception e) { Debug.LogWarning("Room update failed: " + e.Message); }
        }

        void PrepareRun(int runId, int seed, bool spectator, NetPlayer me)
        {
            localRunId = runId;
            runner.ResetAt(SpawnPoint);
            level.ClearInterestRange();
            level.ResetTrack(seed);
            runner.SetHidden(spectator);
            me.ResetForRun(runId, spectator);
            cameraFollow.target = runner.transform;
            cameraFollow.Snap();
        }

        void OnLocalDied(string reason)
        {
            if (Status == State.Practice && Practice == PracticePhase.Running)
            {
                practiceLastDistance = Mathf.Max(0f, runner.Distance);
                Practice = PracticePhase.Crashed;
                if (practiceLastDistance > PracticeBest)
                {
                    PracticeBest = practiceLastDistance;
                    PracticeNewBest = true;
                    PlayerPrefs.SetFloat(PracticeBestKey, PracticeBest);
                    PlayerPrefs.Save();
                }
                return;
            }
            if (Status == State.InRoom && NetPlayer.Local != null)
                NetPlayer.Local.ReportDeath(Mathf.Max(0f, runner.Distance));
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
                chaseLine = NeonDraw.Line(go.transform, "Line", NeonDraw.Hdr(new Color(1f, 0.82f, 0.24f), 2.2f), 0.14f, false,
                    new[] { new Vector3(0f, -60f, 0f), new Vector3(0f, 60f, 0f) }, 5);
                chaseLine.useWorldSpace = false;
            }
            if (!chaseLine.gameObject.activeSelf) chaseLine.gameObject.SetActive(true);
            chaseLine.transform.parent.position = new Vector3(level.XOf(distance + OutrunMargin), level.baseGroundY, 0f);
            if (!chaseLine.transform.parent.gameObject.activeSelf) chaseLine.transform.parent.gameObject.SetActive(true);
        }

        /// <summary>The player the camera follows while you spectate (the leader), or null.</summary>
        public NetPlayer Watched { get; private set; }
        public PlayerRef LocalPlayerRef { get { return net != null ? net.LocalPlayer : PlayerRef.None; } }

        public bool IsSpectating
        {
            get
            {
                var ms = MatchState.Instance;
                return ms != null && net != null && (runner.IsDead || runner.Finished || !ms.IsParticipant(net.LocalPlayer));
            }
        }

        /// <summary>
        /// Tells the level generator where everyone still running is, so the ground is built
        /// ahead of the leader and kept under the last player - not only around our own runner.
        /// </summary>
        void UpdateTrackRange(MatchState ms)
        {
            if (ms.Phase != MatchPhase.Running && ms.Phase != MatchPhase.Countdown) { level.ClearInterestRange(); return; }

            bool any = false;
            float lo = 0f, hi = 0f;
            bool meRunning = !runner.IsDead && ms.IsParticipant(net.LocalPlayer);
            if (meRunning) { lo = hi = runner.transform.position.x; any = true; }
            foreach (var np in NetPlayer.All)
            {
                if (np == null || np == NetPlayer.Local || np.Object == null || !np.Object.IsValid) continue;
                if (np.Dead || np.Hidden || !np.Running || np.RunId != ms.RunNumber) continue;
                float x = np.DisplayPosition.x;
                if (!any) { lo = hi = x; any = true; }
                else { lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x); }
            }
            if (!any) { level.ClearInterestRange(); return; }
            lo = Mathf.Max(lo, hi - 400f);   // don't keep an endless track behind a straggler
            level.SetInterestRange(lo, hi);
        }

        // Spectating: the camera locks onto one runner (the leader at first) and only switches when
        // you tap / click (next runner, by position) or when the one you watch crashes. It never
        // flips between runners on its own - that made the view jump about when they ran side by side.
        NetPlayer spectateTarget;
        /// <summary>How many runners you could switch between while spectating.</summary>
        public int SpectateChoices { get { return spectateList.Count; } }
        float spectateSince = -1f;
        readonly List<NetPlayer> spectateList = new List<NetPlayer>();

        void UpdateCamera(MatchState ms)
        {
            Transform target = runner.transform;
            bool spectating = IsSpectating && (ms.Phase == MatchPhase.Running || ms.Phase == MatchPhase.Countdown);
            if (spectating)
            {
                if (spectateSince < 0f) spectateSince = Time.time;
                spectateList.Clear();
                foreach (var np in NetPlayer.All)
                {
                    if (np == null || np == NetPlayer.Local || np.Object == null || !np.Object.IsValid) continue;
                    if (np.Dead || np.Hidden || np.Finished || np.RunId != ms.RunNumber) continue;
                    spectateList.Add(np);
                }
                spectateList.Sort((a, b) => b.DisplayPosition.x.CompareTo(a.DisplayPosition.x));   // leader first
                if (spectateList.Count > 0)
                {
                    int idx = spectateList.IndexOf(spectateTarget);
                    if (idx < 0) idx = 0;                                                             // nobody yet / they crashed: the leader
                    else if (Time.time - spectateSince > 0.6f && GameInput.SpectateTapThisFrame()) idx = (idx + 1) % spectateList.Count;
                    spectateTarget = spectateList[idx];
                    target = spectateTarget.DisplayTransform;
                }
            }
            else { spectateTarget = null; spectateSince = -1f; }

            // while watching someone, show the track the way THEY see it (their buttons, fallen platforms)
            NetPlayer watched = null;
            if (target != runner.transform)
                foreach (var np in NetPlayer.All)
                    if (np != null && np.DisplayTransform == target) { watched = np; break; }
            Watched = watched;
            if (watched != null) { var w = watched; TrackSwitch.Mirror = id => w.HasSwitch(id); }
            else TrackSwitch.Mirror = null;
            if (cameraFollow.target != target)
            {
                cameraFollow.target = target;
                cameraFollow.Snap();
            }
        }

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

        public List<NetPlayer> SortedPlayers()
        {
            var list = new List<NetPlayer>();
            foreach (var np in NetPlayer.All) if (np != null && np.Object != null && np.Object.IsValid) list.Add(np);
            list.Sort((a, b) => a.Owner.PlayerId.CompareTo(b.Owner.PlayerId));
            return list;
        }

        /// <summary>Same names get #2, #3… in join order.</summary>
        public string DisplayName(PlayerRef p)
        {
            var counts = new Dictionary<string, int>();
            foreach (var np in SortedPlayers())
            {
                string n = np.NickText;
                int c;
                counts.TryGetValue(n, out c);
                c++;
                counts[n] = c;
                if (np.Owner == p) return c > 1 ? n + "#" + c : n;
            }
            return "?";
        }

        static string ReadProperty(IReadOnlyDictionary<string, SessionProperty> props, string key, string fallback)
        {
            if (props == null) return fallback;
            SessionProperty p;
            if (props.TryGetValue(key, out p) && p != null && p.IsString) return (string)p;
            return fallback;
        }

        static int ReadIntProperty(IReadOnlyDictionary<string, SessionProperty> props, string key, int fallback)
        {
            if (props == null) return fallback;
            SessionProperty p;
            if (props.TryGetValue(key, out p) && p != null && p.IsInt) return (int)p;
            return fallback;
        }

        static string ReadProperty(Dictionary<string, SessionProperty> props, string key, string fallback)
        {
            return ReadProperty((IReadOnlyDictionary<string, SessionProperty>)props, key, fallback);
        }

        // ---------- Fusion callbacks ----------

        public void OnSessionListUpdated(NetworkRunner r, List<SessionInfo> sessionList)
        {
            if (r != lobbyRunner) return;
            PublicRooms.Clear();
            foreach (var s in sessionList)
            {
                if (s == null || !s.IsValid || !s.IsVisible) continue;
                PublicRooms.Add(new RoomListing
                {
                    Code = s.Name,
                    Name = ReadProperty(s.Properties, "name", s.Name),
                    Host = ReadProperty(s.Properties, "host", "?"),
                    Players = s.PlayerCount,
                    MaxPlayers = s.MaxPlayers,
                    Open = s.IsOpen,
                });
            }
            PublicRooms.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            RoomListReceived = true;
            if (RoomsChanged != null) RoomsChanged();
        }

        public void OnShutdown(NetworkRunner r, ShutdownReason shutdownReason) { }
        public void OnObjectExitAOI(NetworkRunner r, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner r, NetworkObject obj, PlayerRef player) { }
        public void OnPlayerJoined(NetworkRunner r, PlayerRef player) { }
        public void OnPlayerLeft(NetworkRunner r, PlayerRef player) { }
        public void OnDisconnectedFromServer(NetworkRunner r, NetDisconnectReason reason) { }
        public void OnConnectRequest(NetworkRunner r, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        public void OnConnectFailed(NetworkRunner r, NetAddress remoteAddress, NetConnectFailedReason reason) { }
        public void OnUserSimulationMessage(NetworkRunner r, SimulationMessagePtr message) { }
        public void OnReliableDataReceived(NetworkRunner r, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner r, PlayerRef player, ReliableKey key, float progress) { }
        public void OnInput(NetworkRunner r, NetworkInput input) { }
        public void OnInputMissing(NetworkRunner r, PlayerRef player, NetworkInput input) { }
        public void OnConnectedToServer(NetworkRunner r) { }
        public void OnCustomAuthenticationResponse(NetworkRunner r, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner r, HostMigrationToken hostMigrationToken) { }
        public void OnSceneLoadDone(NetworkRunner r) { }
        public void OnSceneLoadStart(NetworkRunner r) { }
    }
}
