using System.Collections.Generic;
using Fusion;
using MJArena.Net;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MJArena.UI
{
    /// <summary>
    /// All menus and the in-match HUD, built in code to match the agreed neon mockup:
    /// Nickname → Main → Create / Join / Settings → Room (lobby) → Match HUD and results.
    /// </summary>
    [DefaultExecutionOrder(1000)]   // after CameraFollow, so name tags sit on the runners even when fast-forwarding
    public partial class MenuController : MonoBehaviour
    {
        public MultiplayerGame game;

        enum ScreenId { Nickname, Main, Settings, Create, Join, Room, Match, Practice, Online, BotSetup, PracticeSetup, Customize, Stats, Account, Leaderboard, Shop, Friends }

        ScreenId current = ScreenId.Main;
        readonly Dictionary<ScreenId, RectTransform> screens = new Dictionary<ScreenId, RectTransform>();
        RectTransform root;

        // overlays
        RectTransform connectingOverlay, popup;
        Text popupText;

        // =====================================================================
        // setup
        // =====================================================================

        void Start()
        {
            if (game == null) game = FindFirstObjectByType<MultiplayerGame>();
            if (game == null)
            {
                Debug.LogError("MenuController: no MultiplayerGame in the scene - menus disabled.");
                enabled = false;
                return;
            }
            EnsureEventSystem();
            BuildCanvas();
            BuildNickname();
            BuildMain();
            BuildSettings();
            BuildCreate();
            BuildJoin();
            BuildRoom();
            BuildMatch();
            BuildPractice();
            BuildOnline();
            BuildBotSetup();
            BuildPracticeSetup();
            BuildCustomize();
            BuildStats();
            BuildAccount();
            BuildLeaderboard();
            BuildShop();
            BuildFriends();
            BuildOverlays();

            game.Notice += ShowPopup;
            game.RoomsChanged += OnRoomsChanged;
            Show(MultiplayerGame.HasNick ? ScreenId.Main : ScreenId.Nickname);
        }

        void OnRoomsChanged() { listDirty = true; }

        void OnDestroy()
        {
            if (game != null)
            {
                game.Notice -= ShowPopup;
                game.RoomsChanged -= OnRoomsChanged;
            }
            CloudSync.Synced -= OnCloudSynced;
            if (CloudSync.AskWhichToKeep == (System.Action<System.Action<bool>>)AskWhichToKeep) CloudSync.AskWhichToKeep = null;
            WatchRunner(null);   // the box HUD's runner events
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            DontDestroyOnLoad(es);
        }

        void BuildCanvas()
        {
            var go = new GameObject("MenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = 5;
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(844, 390);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Everything lives inside the phone's safe area (notch / rounded corners / camera hole).
            root = NeonUI.Node("SafeArea", go.transform);
            NeonUI.Stretch(root);
            root.gameObject.AddComponent<SafeAreaFitter>();
        }

        RectTransform NewScreen(ScreenId id, bool dim = true)
        {
            var s = NeonUI.Node(id.ToString(), root);
            NeonUI.Stretch(s);
            if (dim)
            {
                var bg = NeonUI.Img(s, "Dim", null, NeonUI.Alpha(NeonUI.Bg, 0.82f), false);
                NeonUI.FullScreen(bg.rectTransform);
                bg.raycastTarget = true;
            }
            screens[id] = s;
            s.gameObject.SetActive(false);
            return s;
        }

        void Show(ScreenId id)
        {
            if (current == ScreenId.Join && id != ScreenId.Join) game.StopBrowsing();
            if (current == ScreenId.Customize && id != ScreenId.Customize) LeaveCustomize();
            current = id;
            foreach (var kv in screens) kv.Value.gameObject.SetActive(kv.Key == id);

            switch (id)
            {
                case ScreenId.Main:
                    NeonUI.SetText(mainNickChip, MultiplayerGame.LocalNick);
                    RefreshMenuLevel();
                    break;
                case ScreenId.Settings:
                    settingsNick.text = MultiplayerGame.LocalNick;
                    savedUntil = 0f;
                    break;
                case ScreenId.Create:
                    roomNameInput.text = MultiplayerGame.LocalNick + " room";
                    SetVisibility(true);
                    SetCreateMaxPlayers(MultiplayerGame.SavedMaxPlayers);
                    SetCreateRuns(MultiplayerGame.SavedRuns);
                    SetCreateSprint(MultiplayerGame.SavedSprint);
                    createModeChosen = createMapChosen = false;   // a room needs its mode and map picked every time
                    RefreshMapButtons();
                    break;
                case ScreenId.BotSetup:
                    SetBotCount(MultiplayerGame.SavedBotCount);
                    SetBotRuns(MultiplayerGame.SavedBotRuns);
                    SetBotDifficulty((int)MultiplayerGame.SavedBotDifficulty);
                    SetBotSprint(MultiplayerGame.SavedBotSprint);
                    break;
                case ScreenId.Customize:
                    EnterCustomize();
                    break;
                case ScreenId.Stats:
                    RefreshStats();
                    break;
                case ScreenId.Leaderboard:
                    RefreshLeaderboard();
                    break;
                case ScreenId.Online:
                    NeonUI.SetText(onlineRankLine, CloudSync.LoggedIn ? Ranked.TierText + "   ·   RATING " + Ranked.Rating
                        + (Ranked.Mine.SeasonLabel.Length > 0 ? "   ·   " + Ranked.Mine.SeasonLabel : "") : "LOG IN TO PLAY RANKED");
                    NeonUI.SetCrown(onlineRankLine, Ranked.Crown);
                    NeonUI.SetText(onlineSeasonLine, Ranked.SeasonDates);
                    NeonUI.SetColor(onlineRankLine, CloudSync.LoggedIn ? Ranked.TierColor : NeonUI.Muted);
                    break;
                case ScreenId.Shop:
                    RefreshShop();
                    break;
                case ScreenId.Friends:
                    RefreshFriends();
                    break;
                case ScreenId.Join:
                    codeInput.text = "";
                    searchInput.text = "";
                    listDirty = true;
                    nextBrowseAttempt = 0f;
                    break;
            }
        }

        void BuildOverlays()
        {
            BuildBoxHud();
            BuildPing();
            BuildTrackBar();
            connectingOverlay = NeonUI.Node("Connecting", root);
            NeonUI.Stretch(connectingOverlay);
            var dim = NeonUI.Img(connectingOverlay, "Dim", null, NeonUI.Alpha(Color.black, 0.65f), false);
            NeonUI.FullScreen(dim.rectTransform);
            dim.raycastTarget = true;
            var t = NeonUI.Label(connectingOverlay, "CONNECTING...", NeonUI.Display, 24, NeonUI.Cyan, TextAnchor.MiddleCenter,
                NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(600, 40));
            NeonUI.GlowText(t, NeonUI.Cyan);
            connectingText = t;
            connectingCancel = NeonUI.Button(connectingOverlay, "CANCEL", ButtonStyle.Secondary, 16,
                NeonUI.Center, NeonUI.Center, new Vector2(0, -64), new Vector2(160, 44), Sfx.Back);
            connectingCancel.onClick.AddListener(() => game.CancelRanked());
            connectingOverlay.gameObject.SetActive(false);

            popup = NeonUI.Node("Popup", root);
            NeonUI.Stretch(popup);
            var pdim = NeonUI.Img(popup, "Dim", null, NeonUI.Alpha(Color.black, 0.6f), false);
            NeonUI.FullScreen(pdim.rectTransform);
            pdim.raycastTarget = true;
            var card = NeonUI.Box(popup, "Card", NeonUI.Surface, NeonUI.Magenta, 0.25f);
            NeonUI.Place(card, NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(420, 180));
            popupText = NeonUI.Label(card, "", NeonUI.Body, 17, NeonUI.TextColor, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -20), new Vector2(372, 90));
            popupOk = NeonUI.Button(card, "OK", ButtonStyle.Primary, 18,
                NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 20), new Vector2(160, 48));
            popupOk.onClick.AddListener(() =>
            {
                popup.gameObject.SetActive(false);
                var yes = popupYes;
                popupYes = null;
                if (yes != null) yes();
            });
            // a second button for questions (ShowChoice): the answer that does nothing
            popupNo = NeonUI.Button(card, "NO", ButtonStyle.Ghost, 18,
                NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(90, 20), new Vector2(160, 48), Sfx.Back);
            popupNo.onClick.AddListener(() => { popupYes = null; popup.gameObject.SetActive(false); });
            popupNo.gameObject.SetActive(false);
            popup.gameObject.SetActive(false);
            BuildGameMenu();
            BuildGoFlash();
            BuildMapPicker();
        }

        Button popupOk, popupNo;
        Text connectingText;
        Button connectingCancel;
        System.Action popupYes;

        /// <summary>A question with two answers: `yes` runs only on the first button.</summary>
        void ShowChoice(string message, string yesText, string noText, System.Action yes)
        {
            ShowPopup(message);
            popupYes = yes;
            NeonUI.SetText(popupOk, yesText);
            NeonUI.SetText(popupNo, noText);
            popupNo.gameObject.SetActive(true);
            ((RectTransform)popupOk.transform).anchoredPosition = new Vector2(-90, 20);
        }

        void ShowPopup(string message)
        {
            popupYes = null;
            if (popupNo != null)
            {
                popupNo.gameObject.SetActive(false);
                NeonUI.SetText(popupOk, "OK");
                ((RectTransform)popupOk.transform).anchoredPosition = new Vector2(0, 20);
            }
            popupText.supportRichText = true;
            popupText.text = message;
            popup.gameObject.SetActive(true);
            popup.SetAsLastSibling();
        }

        // =====================================================================
        // per frame
        // =====================================================================

        // LateUpdate: the camera has already moved this frame, so name tags line up with the runners.
        void LateUpdate()
        {
            if (game == null) return;
            UpdateBoxHud();
            UpdatePing();
            UpdateChestReel();

            // connecting, or between the tries of a ranked search
            bool searching = game.RankedSearching && game.Status != MultiplayerGame.State.InRoom;
            NeonUI.SetShown(connectingOverlay, game.Status == MultiplayerGame.State.Connecting || searching);
            NeonUI.SetText(connectingText, game.RankedSearching ? "FINDING A RANKED MATCH..." : "CONNECTING...");
            NeonUI.SetShown(connectingCancel, game.RankedSearching);

            if (game.Status == MultiplayerGame.State.InRoom)
            {
                var ms = MatchState.Instance;
                var want = (ms == null || ms.Phase == MatchPhase.Waiting) ? ScreenId.Room : ScreenId.Match;
                if (current != want) Show(want);
            }
            else if (game.Status == MultiplayerGame.State.Practice)
            {
                if (current != ScreenId.Practice) Show(ScreenId.Practice);
            }
            else if (game.Status == MultiplayerGame.State.BotMatch)
            {
                if (current != ScreenId.Match) Show(ScreenId.Match);
            }
            else if ((current == ScreenId.Room || current == ScreenId.Match || current == ScreenId.Practice) && !searching)
            {
                Show(game.ReturnToBotSetup ? ScreenId.BotSetup : ScreenId.Main);
                game.ReturnToBotSetup = false;
            }

            switch (current)
            {
                case ScreenId.Nickname:
                    UpdateNickGoogle();
                    if (current != ScreenId.Nickname) break;
                    int n = NickCounter(nickInput, nickCounter);
                    NeonUI.SetEnabled(nickContinue, n > 0);
                    if (n > 0 && EnterPressed()) nickContinue.onClick.Invoke();
                    break;
                case ScreenId.Settings:
                    NeonUI.SetEnabled(settingsSave, NickCounter(settingsNick, settingsCounter) > 0);
                    settingsSaved.enabled = Time.time < savedUntil;
                    UpdateAccountCard();
                    break;
                case ScreenId.Account:
                    UpdateAccount();
                    break;
                case ScreenId.Create:
                    NeonUI.SetEnabled(createBtn, game.Status == MultiplayerGame.State.Offline && createModeChosen && createMapChosen);
                    break;
                case ScreenId.Join:
                    UpdateJoin();
                    break;
                case ScreenId.Room:
                    UpdateRoom();
                    break;
                case ScreenId.Match:
                    UpdateMatch();
                    break;
                case ScreenId.Practice:
                    UpdatePractice();
                    break;
                case ScreenId.Customize:
                    UpdateCustomize();
                    break;
            }

            UpdateFriends();
            UpdateRankedNotes();
            UpdateTrackBar();
            UpdateGameMenu();
            UpdateGoStyle();
            UpdateAudio();
            UpdateMapPreview();
            if (BackPressed()) OnBack();
        }

        static bool EnterPressed()
        {
            var k = Keyboard.current;
            return k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
        }

        static bool BackPressed()
        {
            var k = Keyboard.current;
            return k != null && k.escapeKey.wasPressedThisFrame;
        }

        void OnBack()
        {
            if (popup.gameObject.activeSelf) { popup.gameObject.SetActive(false); return; }
            if (gameMenu != null && gameMenu.gameObject.activeSelf) { CloseGameMenu(); return; }
            switch (current)
            {
                case ScreenId.Settings:
                case ScreenId.Online:
                case ScreenId.BotSetup:
                case ScreenId.PracticeSetup:
                case ScreenId.Customize:
                case ScreenId.Stats:
                case ScreenId.Leaderboard:
                case ScreenId.Shop:
                case ScreenId.Friends:
                    Show(ScreenId.Main);
                    break;
                case ScreenId.Create:
                case ScreenId.Join:
                    Show(ScreenId.Online);
                    break;
                case ScreenId.Account:
                    Show(ScreenId.Settings);
                    break;
                case ScreenId.Room:
                case ScreenId.Practice:
                    game.Leave();
                    break;
            }
        }
    }
}
