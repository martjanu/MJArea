using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace MJArena.Net
{
    // Rooms: browsing, creating, joining and leaving sessions, plus the Fusion callbacks.
    public partial class MultiplayerGame
    {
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

        public void CreateRoom(string roomName, bool isPublic, int maxPlayers, int runs, bool sprint = false)
        {
            CreateRoom(roomName, isPublic, maxPlayers, runs, sprint ? ModeSprint : ModeFull);
        }

        /// <summary>A room in a mode (ModeFull / ModeSprint / ModeMarathon).</summary>
        public void CreateRoom(string roomName, bool isPublic, int maxPlayers, int runs, int mode)
        {
            bool sprint = mode == ModeSprint, marathon = mode == ModeMarathon;
            roomName = (roomName ?? "").Trim();
            if (roomName.Length == 0) roomName = LocalNick + " room";
            if (roomName.Length > RoomNameMaxLength) roomName = roomName.Substring(0, RoomNameMaxLength);
            maxPlayers = Mathf.Clamp(maxPlayers, MatchState.MinRoomPlayers, MatchState.MaxPlayers);
            runs = Mathf.Clamp(runs, 1, MatchState.MaxRuns);
            PlayerPrefs.SetInt(MaxPlayersKey, maxPlayers);
            PlayerPrefs.SetInt(RunsKey, runs);
            PlayerPrefs.SetInt(SprintKey, mode);
            PlayerPrefs.Save();
            StartSession(NewCode(), roomName, isPublic, true, maxPlayers, runs, sprint, marathon ? Maps.Galaxy : Maps.OnlineChoice(sprint), false, -1, marathon);
        }

        /// <summary>
        /// QUICK PLAY (BACKLOG 6): drop into any open quick-play room; if there is none, make one (a random mode and
        /// map, 3 runs, up to 8) and wait there. No room code, no settings: it starts by itself (UpdateQuickPlay).
        /// </summary>
        public void QuickPlay()
        {
            StartSession(null, null, true, false, QuickPlayMaxPlayers, QuickPlayRuns, false, 0, true);
        }

        /// <summary>No open quick-play room to join: make a new one.</summary>
        void CreateQuickPlayRoom()
        {
            bool sprint = UnityEngine.Random.value < 0.5f;
            int map = UnityEngine.Random.Range(0, Maps.OnlineCount(sprint));
            StartSession(NewCode(), "QUICK PLAY", true, true, QuickPlayMaxPlayers, QuickPlayRuns, sprint, map, true);
        }

        public void JoinRoom(string code)
        {
            code = (code ?? "").Trim().ToUpperInvariant();
            if (code.Length == 0) return;
            StartSession(code, null, false, false, MatchState.MaxPlayers, 0, false, 0);
        }

        static string NewCode()
        {
            var chars = new char[CodeLength];
            for (int i = 0; i < chars.Length; i++) chars[i] = CodeChars[UnityEngine.Random.Range(0, CodeChars.Length)];
            return new string(chars);
        }

        /// <param name="quick">A QUICK PLAY room: with no code, join a random open one (none: CreateQuickPlayRoom).</param>
        /// <param name="rankedBucket">A RANKED room (BACKLOG 15): join one in this rating bucket, or make one carrying it (-1 = not ranked).</param>
        async void StartSession(string code, string roomName, bool isPublic, bool create, int maxPlayers, int runs, bool sprint, int map, bool quick = false, int rankedBucket = -1, bool marathon = false)
        {
            if (Status != State.Offline) return;
            StopBrowsing();
            Status = State.Connecting;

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
            // QUICK PLAY: no code = any open room marked "qp" (the marker is the matchmaking filter)
            if (quick && !create) args.SessionProperties = new Dictionary<string, SessionProperty> { { "qp", 1 }, { "ver", NetVersion } };
            if (rankedBucket >= 0 && !create) args.SessionProperties = RankedFilter(rankedBucket);
            if (create)
            {
                args.IsVisible = isPublic;
                args.SessionProperties = new Dictionary<string, SessionProperty>
                {
                    { "name", roomName },
                    { "host", LocalNick },
                    { "runs", runs },
                    { "mode", marathon ? 2 : sprint ? 1 : 0 },
                    { "map", map },
                    { "qp", quick ? 1 : 0 },
                    { "ver", NetVersion },
                    { "rk", rankedBucket >= 0 ? 1 : 0 },
                    { "rb", rankedBucket },
                };
            }

            StartGameResult result = null;
            try { result = await r.StartGame(args); }
            catch (Exception e) { Debug.LogException(e); }

            if (net != r) return; // left while connecting

            // a room made by another game version: leave at once ("Update required")
            if (result != null && result.Ok && !create && ReadIntProperty(r.SessionInfo.Properties, "ver", 0) != NetVersion)
            {
                net = null;
                Status = State.Offline;
                r.Shutdown();
                if (Notice != null) Notice("This room uses a different version of the game. Update required.");
                return;
            }

            if (result != null && result.Ok)
            {
                Status = State.InRoom;
                RoomCode = code;
                RoomIsPublic = create ? isPublic : r.SessionInfo.IsVisible;
                RoomName = ReadProperty(r.SessionInfo.Properties, "name", create ? roomName : code);
                RoomMaxPlayers = Mathf.Clamp(r.SessionInfo.MaxPlayers > 0 ? r.SessionInfo.MaxPlayers : maxPlayers, 1, MatchState.MaxPlayers);
                RoomRuns = Mathf.Clamp(ReadIntProperty(r.SessionInfo.Properties, "runs", create ? runs : 3), 1, MatchState.MaxRuns);
                int roomMode = ReadIntProperty(r.SessionInfo.Properties, "mode", create ? (marathon ? 2 : sprint ? 1 : 0) : 0);
                RoomSprint = roomMode == 1;
                RoomMarathon = roomMode == 2;
                RoomMap = ReadIntProperty(r.SessionInfo.Properties, "map", create ? map : 0);
                RoomRanked = ReadIntProperty(r.SessionInfo.Properties, "rk", rankedBucket >= 0 ? 1 : 0) == 1;
                RoomBucket = ReadIntProperty(r.SessionInfo.Properties, "rb", rankedBucket);
                // a ranked room runs itself like QUICK PLAY (no READY / host buttons), but never with bots
                RoomQuickPlay = RoomRanked || ReadIntProperty(r.SessionInfo.Properties, "qp", quick ? 1 : 0) == 1;
                rankedAloneSince = -1f;
                rankedStartAt = -1f;
                rankedRatings.Clear();
                rankedCounted = false;
                RoomCode = r.SessionInfo.Name;   // (a quick-play join had no code of its own)
                quickPlayAt = -1f;
                connectedTime = Time.time;
                matchSpawnTime = -10f;
                localRunId = -1;
                startedRunId = -1;
                lastPhase = MatchPhase.Waiting;
                r.Spawn(playerPrefab, SpawnPoint, Quaternion.identity, r.LocalPlayer);
            }
            else if (rankedBucket >= 0 && !create && RankedSearching)
            {
                // no ranked room in that bucket: the next one, or make our own
                net = null;
                Status = State.Offline;
                if (go != null) Destroy(go);
                TryNextRanked();
            }
            else if (quick && !create)
            {
                // no open quick-play room: start one and wait in it for others
                net = null;
                Status = State.Offline;
                if (go != null) Destroy(go);
                CreateQuickPlayRoom();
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
            RankedForfeit();          // leaving a ranked match early = last place
            RankedSearching = false;
            RoomRanked = false;
            ChaseTarget = -1f;
            BotFastForward = false;
            if (Status == State.InRoom && !Mathf.Approximately(Time.timeScale, 1f)) Time.timeScale = 1f;   // bots-only fast-forward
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
                if (ReadIntProperty(s.Properties, "qp", 0) == 1) continue;   // quick-play rooms are found by QUICK PLAY, not listed
                if (ReadIntProperty(s.Properties, "rk", 0) == 1) continue;   // ranked rooms: only by RANKED matchmaking
                if (ReadIntProperty(s.Properties, "ver", 0) != NetVersion) continue;   // another game version: can't play together
                PublicRooms.Add(new RoomListing
                {
                    Code = s.Name,
                    Name = ReadProperty(s.Properties, "name", s.Name),
                    Host = ReadProperty(s.Properties, "host", "?"),
                    Players = s.PlayerCount,
                    MaxPlayers = s.MaxPlayers,
                    Open = s.IsOpen,
                    Sprint = ReadIntProperty(s.Properties, "mode", 0) == 1,
                    Marathon = ReadIntProperty(s.Properties, "mode", 0) == 2,
                });
            }
            PublicRooms.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            RoomListReceived = true;
            if (RoomsChanged != null) RoomsChanged();
        }

        public void OnShutdown(NetworkRunner r, ShutdownReason shutdownReason)
        {
            // the room-list connection dropped on its own (StopBrowsing clears lobbyRunner first):
            // forget it, or IsBrowsing stays true and browsing can never start again
            if (r == null || r != lobbyRunner) return;
            lobbyRunner = null;
            PublicRooms.Clear();
            RoomListReceived = false;
            if (Notice != null) Notice("Lost the room list. Check your internet connection.");
        }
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
