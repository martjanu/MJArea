using Fusion;
using MJArena.Net;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // Room (lobby) screen: player slots, ready / start, kick, add bots.
    public partial class MenuController
    {
        // room
        Text roomTitle, roomCount, roomBadge, roomCode, roomStatus, copiedText;
        Button roomMainBtn;
        GridLayoutGroup slotGrid;
        readonly Slot[] slots = new Slot[MatchState.MaxPlayers];
        float copiedUntil;

        class Slot
        {
            public RectTransform box, filled, empty;
            public UIStickman avatar;   // the player in their outfit
            public Text name, status;
            public Button kick;
            public Button addBots;
            public Text waiting;
            public PlayerRef player;
        }

        void BuildRoom()
        {
            var s = NewScreen(ScreenId.Room);

            // compact header (one 40px row) so the player list gets most of the screen
            var leave = NeonUI.IconButton(s, "Leave", NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(16, -10), 40, Sfx.Back);
            NeonUI.IconBack(leave.transform, NeonUI.TextColor);
            leave.onClick.AddListener(() => game.Leave());
            roomTitle = NeonUI.Label(s, "", NeonUI.Display, 20, NeonUI.TextColor, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(68, -9), new Vector2(380, 24));
            roomTitle.horizontalOverflow = HorizontalWrapMode.Overflow;
            roomCount = NeonUI.Label(s, "", NeonUI.Body, 12, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(68, -33), new Vector2(300, 16));

            var badge = NeonUI.Box(s, "CodeBadge", NeonUI.Surface, NeonUI.Magenta);
            NeonUI.Place(badge, NeonUI.TopRight, NeonUI.TopRight, new Vector2(-16, -10), new Vector2(214, 40));
            roomBadge = NeonUI.Label(badge, "PRIVATE", NeonUI.Body, 11, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(12, 0), new Vector2(62, 16));
            roomCode = NeonUI.Label(badge, "-----", NeonUI.Display, 18, NeonUI.Magenta, TextAnchor.MiddleLeft,
                NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(74, 0), new Vector2(84, 24));
            var copy = NeonUI.Button(badge, "COPY", ButtonStyle.Ghost, 11,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-5, 0), new Vector2(52, 30));
            copy.onClick.AddListener(() =>
            {
                Clipboard.Copy(game.RoomCode);
                copiedUntil = Time.time + 1.5f;
            });
            copiedText = NeonUI.Label(s, "Code copied", NeonUI.Body, 12, NeonUI.Cyan, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-240, -22), new Vector2(110, 16));

            // Scrollable player list between the header and the bottom bar (drag / swipe to scroll).
            var list = NeonUI.Node("PlayerList", s);
            NeonUI.Stretch(list, 16, 16, 60, 58);
            var grid = NeonUI.VerticalScroll(list, 14f);
            slotGrid = grid.gameObject.AddComponent<GridLayoutGroup>();
            slotGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            slotGrid.constraintCount = 3;
            slotGrid.spacing = new Vector2(10, 10);
            slotGrid.cellSize = new Vector2(250, 70);
            slotGrid.padding = new RectOffset(0, 0, 0, 4);
            var fit = grid.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            for (int i = 0; i < slots.Length; i++)
            {
                var slot = new Slot();
                slot.box = NeonUI.Box(grid, "Slot" + i, NeonUI.Surface, NeonUI.Border);

                slot.filled = NeonUI.Node("Filled", slot.box);
                NeonUI.Stretch(slot.filled);
                var avatarNode = NeonUI.Node("Avatar", slot.filled);
                NeonUI.Place(avatarNode, NeonUI.MidLeft, NeonUI.Center, new Vector2(30, 0), new Vector2(46, 64));
                avatarNode.gameObject.AddComponent<CanvasRenderer>();
                slot.avatar = avatarNode.gameObject.AddComponent<UIStickman>();
                slot.avatar.raycastTarget = false;
                // name spans the whole card width (minus avatar and kick button)
                slot.name = NeonUI.Label(slot.filled, "", NeonUI.BodyBold, 17, NeonUI.TextColor, TextAnchor.MiddleLeft);
                NeonUI.TopStretch(slot.name.rectTransform, 11, 24, 58, 50);
                slot.name.horizontalOverflow = HorizontalWrapMode.Wrap;
                slot.name.verticalOverflow = VerticalWrapMode.Truncate;
                slot.status = NeonUI.Label(slot.filled, "", NeonUI.Display, 12, NeonUI.Muted, TextAnchor.MiddleLeft);
                slot.status.supportRichText = true;   // last season's badge ("S1 GOLD") in its tier colour
                NeonUI.TopStretch(slot.status.rectTransform, 37, 18, 58, 50);
                slot.kick = NeonUI.IconButton(slot.filled, "Kick", NeonUI.MidRight, NeonUI.MidRight, new Vector2(-8, 0), 40);
                NeonUI.IconClose(slot.kick.transform, NeonUI.Muted, 14);
                var captured = slot;
                slot.kick.onClick.AddListener(() =>
                {
                    var target = NetPlayer.Find(captured.player);
                    if (target == null) return;
                    if (target.IsBot) game.RemoveBot(target);   // bots live on the host: just remove them
                    else target.RPC_Kick();
                });

                slot.empty = NeonUI.Node("Empty", slot.box);
                NeonUI.Stretch(slot.empty);
                slot.waiting = NeonUI.Label(slot.empty, "Waiting for player...", NeonUI.Body, 14, NeonUI.Muted, TextAnchor.MiddleCenter);
                NeonUI.Stretch(slot.waiting.rectTransform);
                // host only, in the first empty slot: fill the rest of the room with bots
                slot.addBots = NeonUI.Button(slot.empty, "+ ADD BOTS", ButtonStyle.Secondary, 15,
                    NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(170, 40));
                slot.addBots.onClick.AddListener(() => game.AddBots());
                slot.addBots.gameObject.SetActive(false);
                slots[i] = slot;
            }

            // compact footer
            roomStatus = NeonUI.Label(s, "", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(16, 17), new Vector2(460, 20));
            roomMainBtn = NeonUI.Button(s, "READY", ButtonStyle.Primary, 19,
                NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-16, 8), new Vector2(180, 42));
            roomMainBtn.onClick.AddListener(OnRoomMainButton);
        }

        void OnRoomMainButton()
        {
            var ms = MatchState.Instance;
            if (ms == null || NetPlayer.Local == null) return;
            if (ms.HasStateAuthority) ms.StartMatch();
            else NetPlayer.Local.SetReady(!NetPlayer.Local.Ready);
        }

        void UpdateRoom()
        {
            var ms = MatchState.Instance;
            var me = NetPlayer.Local;
            var players = game.PlayersInOrder;
            bool iAmHost = ms != null && ms.HasStateAuthority;

            roomTitle.text = (game.RoomName ?? "").ToUpperInvariant();
            int roomMax = game.RoomMaxPlayers > 0 ? game.RoomMaxPlayers : MatchState.MaxPlayers;
            int runs = ms != null ? ms.RunsPerMatch : game.RoomRuns;
            bool sprint = ms != null ? ms.Sprint : game.RoomSprint;
            bool marathon = ms != null ? ms.Marathon : game.RoomMarathon;
            roomCount.text = players.Count + "/" + roomMax + " players  ·  " + runs + (runs == 1 ? " run" : " runs") + (sprint ? "  ·  SPRINT 1 KM" : marathon ? "  ·  GALAXY RUN 10 KM" : "");
            roomBadge.text = game.RoomIsPublic ? "PUBLIC" : "PRIVATE";
            roomCode.text = game.RoomCode ?? "";
            copiedText.enabled = Time.time < copiedUntil;

            float width = ((RectTransform)slotGrid.transform).rect.width;
            slotGrid.cellSize = new Vector2(Mathf.Max(120f, (width - 20f) / 3f), 70f);

            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                bool filled = i < players.Count;
                bool exists = i < Mathf.Max(roomMax, players.Count);   // only show as many slots as the room allows
                NeonUI.SetShown(slot.box, exists);
                if (!exists) continue;
                NeonUI.SetShown(slot.filled, filled);
                NeonUI.SetShown(slot.empty, !filled);
                if (!filled)
                {
                    NeonUI.SetBoxColors(slot.box, NeonUI.Alpha(NeonUI.Surface, 0.5f), NeonUI.Alpha(NeonUI.Border, 0.6f), 0f);
                    bool showAdd = iAmHost && i == players.Count && ms.Phase == MatchPhase.Waiting && !game.RoomQuickPlay;   // (quick play adds its own bots)
                    NeonUI.SetShown(slot.addBots, showAdd);
                    NeonUI.SetShown(slot.waiting, !showAdd);
                    continue;
                }

                var np = players[i];
                bool isMe = np == me;
                bool isHost = ms != null && np.Owner == ms.Host;
                slot.player = np.Owner;
                // ranked: last season's badge after the name ("S1 GOLD"), this season's tier on the status line, a crown for the top 3
                var rank = np.IsBot ? new Ranked.Info { tier = -1, lastTier = -1 } : np.Rank;
                string badge = rank.SeasonLabel.Length > 0
                    ? "<color=#" + ColorUtility.ToHtmlStringRGB(Ranked.TierColors[rank.lastTier]) + ">" + rank.SeasonLabel + "</color>  ·  " : "";
                NeonUI.SetText(slot.name, isMe ? game.DisplayName(np.Owner) + " (you)" : game.DisplayName(np.Owner));
                NeonUI.SetCrown(slot.name, rank.crown);
                string state = isHost ? "HOST" : (np.IsBot ? "BOT" : (np.Ready ? "READY" : "NOT READY"));
                if (game.RoomQuickPlay && !np.IsBot) state = "";   // quick play / ranked: no host powers, no READY
                string tierText = (rank.tier >= 0 ? rank.TierLabel + "  ·  " : "") + badge;
                string line = (np.Level > 0 ? "LV " + np.Level + "  ·  " : "") + tierText + state;   // bots have no level
                if (line.EndsWith("  ·  ")) line = line.Substring(0, line.Length - 5);
                NeonUI.SetText(slot.status, line);
                NeonUI.SetColor(slot.status, isHost ? NeonUI.Yellow : (np.IsBot ? NeonUI.Magenta : (np.Ready ? NeonUI.Cyan : NeonUI.Muted)));
                slot.avatar.Set(isMe ? NeonUI.Cyan : np.PlayerColor, isMe ? Cosmetics.Mine : np.Look);
                slot.avatar.Ready = np.Ready && !isHost;   // dances once ready
                NeonUI.SetBoxColors(slot.box, NeonUI.Surface, (np.Ready && !isHost) ? NeonUI.Alpha(NeonUI.Cyan, 0.6f) : NeonUI.Border, 0f);
                NeonUI.SetShown(slot.kick, iAmHost && !isMe && !game.RoomQuickPlay);   // quick play has no host powers
            }

            if (ms == null || me == null)
            {
                roomStatus.text = "Joining...";
                NeonUI.SetEnabled(roomMainBtn, false);
                return;
            }

            // QUICK PLAY runs itself: no READY / PLAY, just how long until it starts
            NeonUI.SetShown(roomMainBtn, !game.RoomQuickPlay);
            if (game.RoomRanked)
            {
                int people = game.HumansInRoom();
                float wait = game.RankedStartsIn;
                string range = game.RankedRange > 0 ? "  (range +-" + (game.RankedRange * Ranked.BucketSize) + ")" : "";
                if (people < MultiplayerGame.RankedMinHumans) roomStatus.text = "RANKED  ·  looking for players near your rating" + range + "...";
                else if (iAmHost && wait >= 0f) roomStatus.text = "RANKED  ·  starting in " + Mathf.CeilToInt(wait) + " s  (up to 8 players, no bots)";
                else roomStatus.text = "RANKED  ·  starting soon...";
                return;
            }
            if (game.RoomQuickPlay)
            {
                int humans = game.HumansInRoom();
                float left = game.QuickPlayStartsIn;
                if (humans < MultiplayerGame.QuickPlayMinHumans) roomStatus.text = "QUICK PLAY  ·  waiting for another player to join...";
                else if (iAmHost && left >= 0f) roomStatus.text = "QUICK PLAY  ·  starting in " + Mathf.CeilToInt(left) + " s  (bots fill the empty seats)";
                else roomStatus.text = "QUICK PLAY  ·  starting soon...";
                return;
            }

            if (iAmHost)
            {
                NeonUI.SetText(roomMainBtn, "PLAY");
                NeonUI.SetStyle(roomMainBtn, ButtonStyle.Primary);
                NeonUI.SetEnabled(roomMainBtn, ms.CanStart);
                int notReady = 0;
                string oneName = "";
                foreach (var np in players)
                {
                    if (np.Owner == ms.Host || np.Ready) continue;
                    notReady++;
                    oneName = game.DisplayName(np.Owner);
                }
                if (players.Count < ms.minPlayersToStart) roomStatus.text = "Need at least " + ms.minPlayersToStart + " players. Share the code " + game.RoomCode + "!";
                else if (notReady == 1) roomStatus.text = "Waiting for " + oneName + " to get ready";
                else if (notReady > 1) roomStatus.text = "Waiting for " + notReady + " players to get ready";
                else roomStatus.text = "Everyone is ready. Press PLAY!";
            }
            else
            {
                bool ready = me.Ready;
                NeonUI.SetText(roomMainBtn, ready ? "CANCEL" : "READY");
                NeonUI.SetStyle(roomMainBtn, ready ? ButtonStyle.Ghost : ButtonStyle.Primary);
                NeonUI.SetEnabled(roomMainBtn, true);
                roomStatus.text = ready ? "You're ready. Waiting for the host to start." : "Press READY when you're set.";
            }
        }
    }
}
