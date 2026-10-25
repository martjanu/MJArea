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
    public class MenuController : MonoBehaviour
    {
        public MultiplayerGame game;

        enum ScreenId { Nickname, Main, Settings, Create, Join, Room, Match, Practice, Online, BotSetup }

        ScreenId current = ScreenId.Main;
        readonly Dictionary<ScreenId, RectTransform> screens = new Dictionary<ScreenId, RectTransform>();
        RectTransform root;

        // nickname
        InputField nickInput;
        Text nickCounter;
        Button nickContinue;
        // main
        Button mainNickChip;
        // settings
        InputField settingsNick;
        Text settingsCounter, settingsSaved;
        Button settingsSave;
        float savedUntil;
        // create
        InputField roomNameInput;
        Button publicBtn, privateBtn, createBtn;
        bool createPublic = true;
        Text maxPlayersValue, runsValue;
        int createMaxPlayers = MatchState.MaxPlayers, createRuns = 3;
        // join
        InputField searchInput, codeInput;
        RectTransform listContent;
        Text listEmpty;
        Button joinCodeBtn;
        bool listDirty = true;
        float nextBrowseAttempt;
        // room
        Text roomTitle, roomCount, roomBadge, roomCode, roomStatus, copiedText;
        Button roomMainBtn;
        GridLayoutGroup slotGrid;
        readonly Slot[] slots = new Slot[MatchState.MaxPlayers];
        float copiedUntil;
        // match hud
        Text hudDistance, hudMine, hudRun, hudAlive, hudSpectate, countdownLabel, countdownBig;
        RectTransform countdownRoot, resultsCard, resultsList, resultsContent;
        ResultRow myRow;            // your own line, always visible under the list
        RectTransform myRowBox;
        Button resultsNext;         // bot match: go on when you're done reading
        bool resultsWasOpen;
        Text resultsTitle, resultsWinner, resultsFooter;
        readonly ResultRow[] resultRows = new ResultRow[MatchState.MaxPlayers];
        readonly Text[] nameTags = new Text[MatchState.MaxPlayers];
        // overlays
        RectTransform connectingOverlay, popup;
        Text popupText;

        class Slot
        {
            public RectTransform box, filled, empty, avatar;
            public Text name, status;
            public Button kick;
            public Button addBots;
            public Text waiting;
            public PlayerRef player;
        }

        class ResultRow
        {
            public RectTransform root;
            public Text place, name, pts, total;
        }

        // =====================================================================
        // setup
        // =====================================================================

        void Start()
        {
            if (game == null) game = FindFirstObjectByType<MultiplayerGame>();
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
            BuildOverlays();

            game.Notice += ShowPopup;
            game.RoomsChanged += () => listDirty = true;
            Show(MultiplayerGame.HasNick ? ScreenId.Main : ScreenId.Nickname);
        }

        void OnDestroy()
        {
            if (game != null) game.Notice -= ShowPopup;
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

        /// <summary>Full-screen backgrounds bleed past the safe area so the notch strip is covered too.</summary>
        const float Bleed = 400f;
        static void FullScreen(RectTransform rt)
        {
            NeonUI.Stretch(rt, -Bleed, -Bleed, -Bleed, -Bleed);
        }

        /// <summary>Stretch a top-anchored element horizontally between left/right insets, keeping its y and height.</summary>
        static void SpanWidth(RectTransform rt, float left, float right)
        {
            float y = rt.anchoredPosition.y, h = rt.sizeDelta.y;
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0, 1);
            rt.offsetMin = new Vector2(left, y - h);
            rt.offsetMax = new Vector2(-right, y);
        }

        /// <summary>
        /// Touch-friendly vertical ScrollRect filling <paramref name="area"/>, with a thin auto-hiding
        /// scrollbar on the right. Returns the content node (top-anchored, full width).
        /// </summary>
        static RectTransform MakeVerticalScroll(RectTransform area, float scrollbarGap)
        {
            var scroll = area.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = 0.1f;
            scroll.inertia = true;
            scroll.decelerationRate = 0.135f;
            scroll.scrollSensitivity = 25f;

            var viewport = NeonUI.Node("Viewport", area);
            NeonUI.Stretch(viewport, 0, scrollbarGap, 0, 0);
            viewport.gameObject.AddComponent<RectMask2D>();
            var vpImg = viewport.gameObject.AddComponent<Image>();
            vpImg.color = Color.clear;          // catches drags in the gaps between items

            var content = NeonUI.Node("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;

            var bar = NeonUI.Node("Scrollbar", area);
            bar.anchorMin = new Vector2(1, 0);
            bar.anchorMax = new Vector2(1, 1);
            bar.pivot = new Vector2(1, 0.5f);
            bar.sizeDelta = new Vector2(4, 0);
            bar.anchoredPosition = Vector2.zero;
            var track = bar.gameObject.AddComponent<Image>();
            track.sprite = NeonUI.Fill;
            track.type = Image.Type.Sliced;
            track.color = NeonUI.Alpha(NeonUI.Border, 0.5f);
            var slide = NeonUI.Node("Sliding", bar);
            NeonUI.Stretch(slide);
            var handle = NeonUI.Img(slide, "Handle", NeonUI.Fill, NeonUI.Alpha(NeonUI.Cyan, 0.75f), true);
            NeonUI.Stretch(handle.rectTransform);
            var sb = bar.gameObject.AddComponent<Scrollbar>();
            sb.handleRect = handle.rectTransform;
            sb.targetGraphic = handle;
            sb.direction = Scrollbar.Direction.BottomToTop;

            scroll.viewport = viewport;
            scroll.content = content;
            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }

        RectTransform NewScreen(ScreenId id, bool dim = true)
        {
            var s = NeonUI.Node(id.ToString(), root);
            NeonUI.Stretch(s);
            if (dim)
            {
                var bg = NeonUI.Img(s, "Dim", null, NeonUI.Alpha(NeonUI.Bg, 0.82f), false);
                FullScreen(bg.rectTransform);
                bg.raycastTarget = true;
            }
            screens[id] = s;
            s.gameObject.SetActive(false);
            return s;
        }

        void Show(ScreenId id)
        {
            if (current == ScreenId.Join && id != ScreenId.Join) game.StopBrowsing();
            current = id;
            foreach (var kv in screens) kv.Value.gameObject.SetActive(kv.Key == id);

            switch (id)
            {
                case ScreenId.Main:
                    NeonUI.SetText(mainNickChip, MultiplayerGame.LocalNick);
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
                    break;
                case ScreenId.BotSetup:
                    SetBotCount(MultiplayerGame.SavedBotCount);
                    SetBotRuns(MultiplayerGame.SavedBotRuns);
                    SetBotDifficulty((int)MultiplayerGame.SavedBotDifficulty);
                    break;
                case ScreenId.Join:
                    codeInput.text = "";
                    searchInput.text = "";
                    listDirty = true;
                    nextBrowseAttempt = 0f;
                    break;
            }
        }

        // ---------- shared pieces ----------

        static Button BackHeader(RectTransform parent, string title, UnityEngine.Events.UnityAction onBack)
        {
            var back = NeonUI.IconButton(parent, "Back", NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -20));
            NeonUI.IconBack(back.transform, NeonUI.TextColor);
            back.onClick.AddListener(onBack);
            NeonUI.Label(parent, title, NeonUI.Display, 28, NeonUI.TextColor, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(88, -20), new Vector2(520, 48));
            return back;
        }

        static void Logo(RectTransform parent, Vector2 pos, float scale)
        {
            var logo = NeonUI.Node("Logo", parent);
            NeonUI.Place(logo, NeonUI.MidLeft, NeonUI.MidLeft, pos, new Vector2(340, 140) * scale);
            var man = NeonUI.Stickman(logo, NeonUI.Cyan, 120 * scale, true);
            NeonUI.Place(man, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(0, 0), new Vector2(96, 120) * scale);
            var mj = NeonUI.Label(logo, "MJ", NeonUI.Display, Mathf.RoundToInt(64 * scale), NeonUI.Cyan, TextAnchor.LowerLeft,
                NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(112, 22) * scale, new Vector2(220, 70) * scale);
            Glow(mj, NeonUI.Cyan);
            var arena = NeonUI.Label(logo, "ARENA", NeonUI.Display, Mathf.RoundToInt(44 * scale), Color.white, TextAnchor.UpperLeft,
                NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(112, -30) * scale, new Vector2(240, 54) * scale);
            Glow(arena, NeonUI.Magenta);
        }

        static void Glow(Text t, Color c)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = NeonUI.Alpha(c, 0.2f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = NeonUI.Alpha(c, 0.25f);
            s.effectDistance = new Vector2(0f, 0f);
        }

        static RectTransform TopStretch(RectTransform rt, float top, float height, float left = 0, float right = 0)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(left, -top - height);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        static void Tint(Transform t, Color c)
        {
            foreach (var img in t.GetComponentsInChildren<Image>(true)) img.color = c;
        }

        // =====================================================================
        // screens
        // =====================================================================

        void BuildNickname()
        {
            var s = NewScreen(ScreenId.Nickname);
            Logo(s, new Vector2(64, 10), 0.9f);

            var card = NeonUI.Box(s, "Card", NeonUI.Surface, NeonUI.Border);
            NeonUI.Place(card, NeonUI.MidRight, NeonUI.MidRight, new Vector2(-56, 0), new Vector2(340, 254));
            NeonUI.Label(card, "CHOOSE YOUR NICKNAME", NeonUI.Display, 18, NeonUI.TextColor, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -22), new Vector2(292, 26));
            nickInput = NeonUI.Input(card, "Your name", MultiplayerGame.NickMaxLength, NeonUI.BodyBold, 20, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -58), new Vector2(292, 52));
            NeonUI.Label(card, "Shown to other players", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -118), new Vector2(220, 18));
            nickCounter = NeonUI.Label(card, "0/10", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-24, -118), new Vector2(60, 18));
            nickContinue = NeonUI.Button(card, "CONTINUE", ButtonStyle.Primary, 18,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -146), new Vector2(292, 52));
            nickContinue.onClick.AddListener(() =>
            {
                if (MultiplayerGame.CleanNick(nickInput.text).Length == 0) return;
                MultiplayerGame.SaveNick(nickInput.text);
                Show(ScreenId.Main);
            });
            NeonUI.Label(card, "You can change it later in Settings.", NeonUI.Body, 12, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -210), new Vector2(292, 18));
        }

        void BuildMain()
        {
            var s = NewScreen(ScreenId.Main);

            mainNickChip = NeonUI.Button(s, MultiplayerGame.LocalNick, ButtonStyle.Ghost, 16,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -20), new Vector2(150, 44));
            var label = mainNickChip.transform.Find("Label").GetComponent<Text>();
            label.font = NeonUI.BodyBold;
            label.alignment = TextAnchor.MiddleLeft;
            NeonUI.Stretch(label.rectTransform, 40, 12, 0, 0);
            var person = NeonUI.Img(mainNickChip.transform, "Person", NeonUI.CircleRing, NeonUI.Cyan, false);
            NeonUI.Place(person.rectTransform, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(14, 0), new Vector2(16, 16));
            mainNickChip.onClick.AddListener(() => Show(ScreenId.Settings));

            var gear = NeonUI.IconButton(s, "Settings", NeonUI.TopRight, NeonUI.TopRight, new Vector2(-24, -20));
            NeonUI.IconGear(gear.transform, NeonUI.TextColor);
            gear.onClick.AddListener(() => Show(ScreenId.Settings));

            Logo(s, new Vector2(64, 10), 1f);

            var practice = NeonUI.Button(s, "PRACTICE", ButtonStyle.Ghost, 22,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-64, 72), new Vector2(280, 60));
            practice.onClick.AddListener(() => game.StartPractice());
            var multi = NeonUI.Button(s, "MULTIPLAYER", ButtonStyle.Primary, 22,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-64, 0), new Vector2(280, 60));
            multi.onClick.AddListener(() => Show(ScreenId.Online));
            var bots = NeonUI.Button(s, "BOT MATCH", ButtonStyle.Secondary, 22,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-64, -72), new Vector2(280, 60));
            bots.onClick.AddListener(() => Show(ScreenId.BotSetup));

            NeonUI.Label(s, "UP TO 15 PLAYERS  ·  UP TO 10 RUNS  ·  LAST ONE STANDING", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 16), new Vector2(700, 20));
        }

        void BuildSettings()
        {
            var s = NewScreen(ScreenId.Settings);
            BackHeader(s, "SETTINGS", () => Show(ScreenId.Main));

            var card = NeonUI.Box(s, "Card", NeonUI.Surface, NeonUI.Border);
            NeonUI.Place(card, NeonUI.Center, NeonUI.Center, new Vector2(-156, -16), new Vector2(370, 150));
            NeonUI.Label(card, "NICKNAME", NeonUI.Display, 16, NeonUI.Cyan, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -20), new Vector2(200, 22));
            settingsSaved = NeonUI.Label(card, "SAVED", NeonUI.Display, 14, NeonUI.Cyan, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-24, -20), new Vector2(120, 22));
            settingsNick = NeonUI.Input(card, "Your name", MultiplayerGame.NickMaxLength, NeonUI.BodyBold, 20, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -50), new Vector2(222, 52));
            settingsSave = NeonUI.Button(card, "SAVE", ButtonStyle.Primary, 16,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-24, -50), new Vector2(94, 52));
            settingsSave.onClick.AddListener(() =>
            {
                if (MultiplayerGame.CleanNick(settingsNick.text).Length == 0) return;
                MultiplayerGame.SaveNick(settingsNick.text);
                settingsNick.text = MultiplayerGame.LocalNick;
                savedUntil = Time.time + 2f;
            });
            NeonUI.Label(card, "Taken names get #2, #3...", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -112), new Vector2(250, 18));

            // sound card (right)
            var sound = NeonUI.Box(s, "SoundCard", NeonUI.Surface, NeonUI.Border);
            NeonUI.Place(sound, NeonUI.Center, NeonUI.Center, new Vector2(191, -16), new Vector2(300, 150));
            NeonUI.Label(sound, "SOUND", NeonUI.Display, 16, NeonUI.Cyan, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -20), new Vector2(200, 22));
            musicValue = Stepper(sound, new Vector2(24, -44), 252, d => SetMusicVolume(AudioManager.MusicVolume + d * 0.1f));
            sfxValue = Stepper(sound, new Vector2(24, -96), 252, d => SetSfxVolume(AudioManager.SfxVolume + d * 0.1f));
            musicValue.fontSize = sfxValue.fontSize = 15;
            SetMusicVolume(AudioManager.MusicVolume);
            SetSfxVolume(AudioManager.SfxVolume);
            settingsCounter = NeonUI.Label(card, "0/10", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-24, -112), new Vector2(60, 18));
        }

        void BuildCreate()
        {
            var s = NewScreen(ScreenId.Create);
            BackHeader(s, "CREATE ROOM", () => Show(ScreenId.Online));

            // two columns: left = name + visibility, right = player limit + runs
            var card = NeonUI.Box(s, "Card", NeonUI.Surface, NeonUI.Border);
            NeonUI.Place(card, NeonUI.Center, NeonUI.Center, new Vector2(0, -4), new Vector2(624, 236));
            const float L = 24f, R = 336f, W = 264f;

            NeonUI.Label(card, "ROOM NAME", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(L, -18), new Vector2(200, 20));
            roomNameInput = NeonUI.Input(card, "Room name", MultiplayerGame.RoomNameMaxLength, NeonUI.BodyBold, 18, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(L, -42), new Vector2(W, 48));
            NeonUI.Label(card, "VISIBILITY", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(L, -104), new Vector2(200, 20));
            publicBtn = NeonUI.Button(card, "PUBLIC", ButtonStyle.Ghost, 16,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(L, -128), new Vector2(127, 48));
            privateBtn = NeonUI.Button(card, "PRIVATE", ButtonStyle.Ghost, 16,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(L + 137, -128), new Vector2(127, 48));
            publicBtn.onClick.AddListener(() => SetVisibility(true));
            privateBtn.onClick.AddListener(() => SetVisibility(false));
            NeonUI.Label(card, "Public rooms show up in the room list. Private rooms can only be joined with a code.",
                NeonUI.Body, 12, NeonUI.Muted, TextAnchor.UpperLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(L, -186), new Vector2(W, 40));

            var divider = NeonUI.Img(card, "Divider", null, NeonUI.Alpha(NeonUI.Border, 0.8f), false);
            NeonUI.Place(divider.rectTransform, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(311, -18), new Vector2(1, 200));

            NeonUI.Label(card, "MAX PLAYERS", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(R, -18), new Vector2(200, 20));
            maxPlayersValue = Stepper(card, new Vector2(R, -42), W, d => SetCreateMaxPlayers(createMaxPlayers + d));
            NeonUI.Label(card, "RUNS", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(R, -104), new Vector2(200, 20));
            runsValue = Stepper(card, new Vector2(R, -128), W, d => SetCreateRuns(createRuns + d));
            NeonUI.Label(card, "Points add up over all runs. Most points wins the match.",
                NeonUI.Body, 12, NeonUI.Muted, TextAnchor.UpperLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(R, -186), new Vector2(W, 40));

            createBtn = NeonUI.Button(s, "CREATE", ButtonStyle.Primary, 20,
                NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-24, 20), new Vector2(180, 56));
            createBtn.onClick.AddListener(() => game.CreateRoom(roomNameInput.text, createPublic, createMaxPlayers, createRuns));
        }

        /// <summary>[ - ]  value  [ + ] row. Returns the value label.</summary>
        static Text Stepper(RectTransform parent, Vector2 pos, float width, System.Action<int> onStep)
        {
            var minus = NeonUI.Button(parent, "-", ButtonStyle.Ghost, 24,
                NeonUI.TopLeft, NeonUI.TopLeft, pos, new Vector2(48, 48));
            minus.name = "Minus";
            minus.onClick.AddListener(() => onStep(-1));
            var plus = NeonUI.Button(parent, "+", ButtonStyle.Ghost, 24,
                NeonUI.TopLeft, NeonUI.TopLeft, pos + new Vector2(width - 48, 0), new Vector2(48, 48));
            plus.name = "Plus";
            plus.onClick.AddListener(() => onStep(1));
            var box = NeonUI.Box(parent, "Value", NeonUI.Alpha(NeonUI.Bg, 0.6f), NeonUI.Border);
            NeonUI.Place(box, NeonUI.TopLeft, NeonUI.TopLeft, pos + new Vector2(56, 0), new Vector2(width - 112, 48));
            var value = NeonUI.Label(box, "", NeonUI.Display, 22, NeonUI.Cyan, TextAnchor.MiddleCenter);
            NeonUI.Stretch(value.rectTransform);
            return value;
        }

        Text musicValue, sfxValue;

        void SetMusicVolume(float v)
        {
            v = Mathf.Round(Mathf.Clamp01(v) * 10f) / 10f;
            AudioManager.MusicVolume = v;
            musicValue.text = "MUSIC  " + Mathf.RoundToInt(v * 100) + "%";
        }

        void SetSfxVolume(float v)
        {
            v = Mathf.Round(Mathf.Clamp01(v) * 10f) / 10f;
            AudioManager.SfxVolume = v;
            sfxValue.text = "EFFECTS  " + Mathf.RoundToInt(v * 100) + "%";
        }

        void SetCreateMaxPlayers(int n)
        {
            createMaxPlayers = Mathf.Clamp(n, MatchState.MinRoomPlayers, MatchState.MaxPlayers);
            maxPlayersValue.text = createMaxPlayers.ToString();
        }

        void SetCreateRuns(int n)
        {
            createRuns = Mathf.Clamp(n, 1, MatchState.MaxRuns);
            runsValue.text = createRuns.ToString();
        }

        void SetVisibility(bool isPublic)
        {
            createPublic = isPublic;
            SetToggle(publicBtn, isPublic);
            SetToggle(privateBtn, !isPublic);
        }

        static void SetToggle(Button b, bool on)
        {
            var box = (RectTransform)b.transform;
            NeonUI.SetBoxColors(box, on ? NeonUI.Alpha(NeonUI.Cyan, 0.12f) : NeonUI.Surface, on ? NeonUI.Cyan : NeonUI.Border, 0f);
            b.transform.Find("Label").GetComponent<Text>().color = on ? NeonUI.Cyan : NeonUI.Muted;
        }

        void BuildJoin()
        {
            var s = NewScreen(ScreenId.Join);
            BackHeader(s, "JOIN ROOM", () => Show(ScreenId.Online));

            // left: public rooms
            var column = NeonUI.Node("PublicRooms", s);
            NeonUI.Stretch(column, 24, 294, 84, 16);

            searchInput = NeonUI.Input(column, "Search by room or host name", 24, NeonUI.Body, 16, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, Vector2.zero, new Vector2(100, 44));
            TopStretch((RectTransform)searchInput.transform, 0, 44);
            var text = searchInput.textComponent.rectTransform;
            NeonUI.Stretch(text, 40, 16, 0, 0);
            NeonUI.Stretch(searchInput.placeholder.rectTransform, 40, 16, 0, 0);
            NeonUI.IconSearch(searchInput.transform, new Vector2(0, 0), NeonUI.Muted);
            var icon = searchInput.transform.Find("Lens");
            ((RectTransform)icon).anchorMin = ((RectTransform)icon).anchorMax = NeonUI.MidLeft;
            ((RectTransform)icon).anchoredPosition = new Vector2(20, 2);
            var iconBar = searchInput.transform.Find("Bar");
            ((RectTransform)iconBar).anchorMin = ((RectTransform)iconBar).anchorMax = NeonUI.MidLeft;
            ((RectTransform)iconBar).anchoredPosition = new Vector2(27, -5);
            searchInput.onValueChanged.AddListener(_ => listDirty = true);

            var scrollRt = NeonUI.Node("List", column);
            NeonUI.Stretch(scrollRt, 0, 0, 54, 0);
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20f;
            var viewport = NeonUI.Node("Viewport", scrollRt);
            NeonUI.Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            var vpImg = viewport.gameObject.AddComponent<Image>();
            vpImg.color = Color.clear;
            listContent = NeonUI.Node("Content", viewport);
            listContent.anchorMin = new Vector2(0, 1);
            listContent.anchorMax = new Vector2(1, 1);
            listContent.pivot = new Vector2(0.5f, 1);
            listContent.offsetMin = Vector2.zero;
            listContent.offsetMax = Vector2.zero;
            var layout = listContent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = listContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = listContent;

            listEmpty = NeonUI.Label(scrollRt, "", NeonUI.Body, 15, NeonUI.Muted, TextAnchor.MiddleCenter);
            NeonUI.Stretch(listEmpty.rectTransform, 0, 0, 0, 40);

            // right: private room by code
            var panel = NeonUI.Box(s, "PrivatePanel", NeonUI.Surface, NeonUI.Magenta, 0.25f);
            NeonUI.Place(panel, NeonUI.TopRight, NeonUI.TopRight, new Vector2(-24, -84), new Vector2(250, 190));
            NeonUI.Label(panel, "PRIVATE ROOM", NeonUI.Display, 15, NeonUI.Magenta, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(18, -16), new Vector2(214, 22));
            codeInput = NeonUI.Input(panel, "CODE", MultiplayerGame.CodeLength, NeonUI.Display, 26, TextAnchor.MiddleCenter,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(18, -50), new Vector2(214, 56));
            codeInput.onValidateInput += (string t, int i, char c) =>
            {
                c = char.ToUpperInvariant(c);
                return char.IsLetterOrDigit(c) && c < 128 ? c : '\0';
            };
            joinCodeBtn = NeonUI.Button(panel, "JOIN WITH CODE", ButtonStyle.Secondary, 16,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(18, -122), new Vector2(214, 50));
            joinCodeBtn.onClick.AddListener(() => game.JoinRoom(codeInput.text));
        }

        void RebuildRoomList()
        {
            listDirty = false;
            for (int i = listContent.childCount - 1; i >= 0; i--) Destroy(listContent.GetChild(i).gameObject);

            string q = searchInput.text.Trim();
            int shown = 0;
            foreach (var room in game.PublicRooms)
            {
                if (q.Length > 0 && room.Name.IndexOf(q, System.StringComparison.OrdinalIgnoreCase) < 0
                                 && room.Host.IndexOf(q, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                AddRoomRow(room);
                shown++;
            }

            if (shown > 0) listEmpty.text = "";
            else if (!game.RoomListReceived) listEmpty.text = "Loading rooms...";
            else if (q.Length > 0) listEmpty.text = "No rooms match \"" + q + "\"";
            else listEmpty.text = "No public rooms right now.\nCreate one, or join a friend with a code.";
        }

        void AddRoomRow(RoomListing room)
        {
            var row = NeonUI.Box(listContent, "Room " + room.Code, NeonUI.Surface, NeonUI.Border);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 50;
            le.preferredHeight = 50;
            NeonUI.Label(row, room.Name, NeonUI.BodyBold, 16, NeonUI.TextColor, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(14, -5), new Vector2(260, 22));
            NeonUI.Label(row, "Host: " + room.Host, NeonUI.Body, 12, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(14, -27), new Vector2(260, 18));
            NeonUI.Label(row, room.Players + "/" + room.MaxPlayers, NeonUI.BodyBold, 15, NeonUI.TextColor, TextAnchor.MiddleRight,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-100, 0), new Vector2(50, 22));
            if (room.Open && !room.IsFull)
            {
                var b = NeonUI.Button(row, "JOIN", ButtonStyle.Primary, 14,
                    NeonUI.MidRight, NeonUI.MidRight, new Vector2(-8, 0), new Vector2(80, 36));
                string code = room.Code;
                b.onClick.AddListener(() => game.JoinRoom(code));
            }
            else
            {
                NeonUI.Label(row, room.IsFull ? "FULL" : "IN GAME", NeonUI.Display, 12, NeonUI.Muted, TextAnchor.MiddleCenter,
                    NeonUI.MidRight, NeonUI.MidRight, new Vector2(-8, 0), new Vector2(80, 36));
            }
        }

        void BuildRoom()
        {
            var s = NewScreen(ScreenId.Room);

            // compact header (one 40px row) so the player list gets most of the screen
            var leave = NeonUI.IconButton(s, "Leave", NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(16, -10), 40);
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
            var grid = MakeVerticalScroll(list, 14f);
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
                slot.avatar = NeonUI.Stickman(slot.filled, NeonUI.Cyan, 40, false);
                NeonUI.Place(slot.avatar, NeonUI.MidLeft, NeonUI.Center, new Vector2(28, 0), new Vector2(32, 40));
                // name spans the whole card width (minus avatar and kick button)
                slot.name = NeonUI.Label(slot.filled, "", NeonUI.BodyBold, 17, NeonUI.TextColor, TextAnchor.MiddleLeft,
                    NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(54, -11), new Vector2(150, 24));
                SpanWidth(slot.name.rectTransform, 54, 50);
                slot.name.horizontalOverflow = HorizontalWrapMode.Wrap;
                slot.name.verticalOverflow = VerticalWrapMode.Truncate;
                slot.status = NeonUI.Label(slot.filled, "", NeonUI.Display, 12, NeonUI.Muted, TextAnchor.MiddleLeft,
                    NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(54, -37), new Vector2(150, 18));
                SpanWidth(slot.status.rectTransform, 54, 50);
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

        void BuildMatch()
        {
            var s = NewScreen(ScreenId.Match, false);

            hudDistance = NeonUI.Label(s, "0 m", NeonUI.Display, 28, Color.white, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -14), new Vector2(300, 40));
            // while spectating the big number is the leader's distance; yours goes underneath
            hudMine = NeonUI.Label(s, "", NeonUI.Body, 14, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(26, -52), new Vector2(300, 20));
            hudRun = NeonUI.Label(s, "", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -14), new Vector2(300, 20));
            hudAlive = NeonUI.Label(s, "", NeonUI.Body, 14, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -34), new Vector2(300, 20));
            hudSpectate = NeonUI.Label(s, "SPECTATING", NeonUI.Display, 20, NeonUI.Magenta, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -62), new Vector2(400, 28));
            Glow(hudSpectate, NeonUI.Magenta);

            var leave = NeonUI.IconButton(s, "LeaveMatch", NeonUI.TopRight, NeonUI.TopRight, new Vector2(-20, -14), 40);
            NeonUI.IconClose(leave.transform, NeonUI.Muted, 14);
            leave.onClick.AddListener(() => game.Leave());

            countdownRoot = NeonUI.Node("Countdown", s);
            NeonUI.Stretch(countdownRoot);
            countdownLabel = NeonUI.Label(countdownRoot, "", NeonUI.Display, 18, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.Center, NeonUI.Center, new Vector2(0, 74), new Vector2(400, 26));
            countdownBig = NeonUI.Label(countdownRoot, "3", NeonUI.Display, 96, NeonUI.Cyan, TextAnchor.MiddleCenter,
                NeonUI.Center, NeonUI.Center, new Vector2(0, 0), new Vector2(300, 120));
            Glow(countdownBig, NeonUI.Cyan);

            for (int i = 0; i < nameTags.Length; i++)
            {
                nameTags[i] = NewNameTag(s);
            }

            resultsCard = NeonUI.Box(s, "Results", NeonUI.Alpha(NeonUI.Surface, 1f), NeonUI.Border);
            NeonUI.Place(resultsCard, NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(520, 300));
            resultsTitle = NeonUI.Label(resultsCard, "", NeonUI.Display, 22, NeonUI.Cyan, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -16), new Vector2(480, 28));
            resultsWinner = NeonUI.Label(resultsCard, "", NeonUI.Display, 34, NeonUI.Yellow, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -46), new Vector2(480, 42));
            Glow(resultsWinner, NeonUI.Yellow);
            resultsList = NeonUI.Node("RowsList", resultsCard);
            NeonUI.Stretch(resultsList, 0, 8, 62, 44);
            resultsContent = MakeVerticalScroll(resultsList, 0f);
            for (int i = 0; i < resultRows.Length; i++)
            {
                var r = new ResultRow();
                r.root = NeonUI.Node("Row" + i, resultsContent);
                NeonUI.Place(r.root, NeonUI.TopLeft, NeonUI.TopLeft, Vector2.zero, new Vector2(520, 30));
                r.place = NeonUI.Label(r.root, "", NeonUI.Display, 18, NeonUI.Muted, TextAnchor.MiddleLeft,
                    NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(28, 0), new Vector2(40, 30));
                r.name = NeonUI.Label(r.root, "", NeonUI.BodyBold, 18, NeonUI.TextColor, TextAnchor.MiddleLeft,
                    NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(72, 0), new Vector2(230, 30));
                r.pts = NeonUI.Label(r.root, "", NeonUI.Display, 16, NeonUI.Cyan, TextAnchor.MiddleRight,
                    NeonUI.MidRight, NeonUI.MidRight, new Vector2(-150, 0), new Vector2(70, 30));
                r.total = NeonUI.Label(r.root, "", NeonUI.Body, 16, NeonUI.TextColor, TextAnchor.MiddleRight,
                    NeonUI.MidRight, NeonUI.MidRight, new Vector2(-28, 0), new Vector2(110, 30));
                resultRows[i] = r;
            }
            resultsFooter = NeonUI.Label(resultsCard, "", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 12), new Vector2(480, 20));

            // your own result, pinned under the list
            myRowBox = NeonUI.Box(resultsCard, "MyRow", NeonUI.Alpha(NeonUI.Cyan, 0.10f), NeonUI.Alpha(NeonUI.Cyan, 0.6f));
            NeonUI.Place(myRowBox, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 44), new Vector2(500, 32));
            myRow = new ResultRow();
            myRow.root = NeonUI.Node("Row", myRowBox);
            NeonUI.Place(myRow.root, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(-10, 0), new Vector2(520, 30));
            myRow.place = NeonUI.Label(myRow.root, "", NeonUI.Display, 18, NeonUI.Cyan, TextAnchor.MiddleLeft,
                NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(28, 0), new Vector2(40, 30));
            myRow.name = NeonUI.Label(myRow.root, "", NeonUI.BodyBold, 18, NeonUI.Cyan, TextAnchor.MiddleLeft,
                NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(72, 0), new Vector2(230, 30));
            myRow.pts = NeonUI.Label(myRow.root, "", NeonUI.Display, 16, NeonUI.Cyan, TextAnchor.MiddleRight,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-150, 0), new Vector2(70, 30));
            myRow.total = NeonUI.Label(myRow.root, "", NeonUI.BodyBold, 16, NeonUI.TextColor, TextAnchor.MiddleRight,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-28, 0), new Vector2(110, 30));

            resultsNext = NeonUI.Button(resultsCard, "NEXT RUN", ButtonStyle.Primary, 16,
                NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 8), new Vector2(200, 34));
            resultsNext.onClick.AddListener(() => { if (game.Bots != null) game.Bots.Continue(); });
        }

        /// <summary>
        /// Sizes the results card: header (top), scrolling list, your pinned row, and the footer or NEXT button.
        /// </summary>
        void LayoutResults(float top, int rowCount, bool showMine, bool showButton)
        {
            float bottom = showButton ? 50f : 36f;           // NEXT button or the countdown text
            float rowsHeight = rowCount * 32f;
            float maxHeight = ((RectTransform)resultsCard.parent).rect.height - 16f;
            // the pinned copy of your row is only needed when the list has to scroll - otherwise you'd see yourself twice
            if (showMine && top + rowsHeight + 8f + bottom <= maxHeight) showMine = false;
            float pinned = showMine ? 38f : 0f;
            float height = Mathf.Min(top + rowsHeight + 8f + pinned + bottom, maxHeight);
            resultsCard.sizeDelta = new Vector2(520, height);
            resultsList.offsetMax = new Vector2(-8, -top);
            resultsList.offsetMin = new Vector2(0, bottom + pinned + 4f);
            resultsContent.sizeDelta = new Vector2(0, rowsHeight);
            myRowBox.gameObject.SetActive(showMine);
            myRowBox.anchoredPosition = new Vector2(0, bottom + 2f);
            resultsNext.gameObject.SetActive(showButton);
            resultsFooter.gameObject.SetActive(!showButton);
        }

        /// <summary>"850 m" below a kilometre, "1.24 km" from there on.</summary>
        static string FormatDistance(float meters)
        {
            meters = Mathf.Max(0f, meters);
            if (meters < 1000f) return Mathf.FloorToInt(meters) + " m";
            return (Mathf.Floor(meters / 10f) / 100f).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " km";
        }

        /// <summary>Big number: your distance - or, while you watch someone, theirs (and yours small below it).</summary>
        void ShowDistances(float watched, float mine)
        {
            bool watching = watched >= 0f;
            hudDistance.text = FormatDistance(watching ? watched : mine);
            hudDistance.color = watching ? NeonUI.Magenta : Color.white;
            // last one standing: the distance to beat (the finish line on the track)
            float chase = game.ChaseTarget;
            bool beat = !watching && chase >= 0f;
            bool showMine = (watching && mine > 0.5f) || beat;
            if (hudMine.gameObject.activeSelf != showMine) hudMine.gameObject.SetActive(showMine);
            if (!showMine) return;
            hudMine.text = beat ? "BEAT  " + FormatDistance(chase + MultiplayerGame.OutrunMargin) : "YOU  " + FormatDistance(mine);
            hudMine.color = beat ? new Color(1f, 0.82f, 0.24f) : NeonUI.Muted;
        }

        static void FillRow(ResultRow r, string place, string name, Color nameColor, string pts, string total)
        {
            r.place.text = place;
            r.name.text = name;
            r.name.color = nameColor;
            r.pts.text = pts;
            r.total.text = total;
        }

        // ---------- mystery box HUD: what you have, what you just got, fog ----------

        Text effectLabel, toastTitle, toastHint;
        RectTransform fogRamp, fogSolid;
        CanvasGroup fogGroup, toastGroup;
        float toastAge = 99f, fogAge;
        RunnerController boxRunner;
        const float ToastSeconds = 2.4f, FogMeters = 8f;

        void BuildBoxHud()
        {
            // fog goes behind every screen (first child of the canvas), the rest on top
            var canvasT = root.parent;
            var fog = NeonUI.Node("Fog", canvasT);
            fog.SetAsFirstSibling();
            NeonUI.Stretch(fog);
            fogGroup = fog.gameObject.AddComponent<CanvasGroup>();
            fogGroup.blocksRaycasts = false;
            var rampTex = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 64; i++) rampTex.SetPixel(i, 0, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, i / 63f)));
            rampTex.Apply();
            var rampSprite = Sprite.Create(rampTex, new Rect(0, 0, 64, 1), new Vector2(0.5f, 0.5f));
            Color fogColor = new Color(0.13f, 0.13f, 0.19f, 0.985f);   // grey-blue smoke, hides the track
            var ramp = NeonUI.Img(fog, "Ramp", rampSprite, fogColor, false);
            ramp.raycastTarget = false;
            fogRamp = ramp.rectTransform;
            var solid = NeonUI.Img(fog, "Solid", null, fogColor, false);
            solid.raycastTarget = false;
            fogSolid = solid.rectTransform;
            foreach (var rt in new[] { fogRamp, fogSolid })
            {
                rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 0.5f);
                rt.offsetMin = new Vector2(0f, -Bleed); rt.offsetMax = new Vector2(0f, Bleed);
            }
            fog.gameObject.SetActive(false);

            effectLabel = NeonUI.Label(root, "", NeonUI.Display, 15, Color.white, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(26, -76), new Vector2(420, 22));
            effectLabel.gameObject.SetActive(false);

            var toast = NeonUI.Node("BoxToast", root);
            NeonUI.Place(toast, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 14), new Vector2(560, 64));
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            toastTitle = NeonUI.Label(toast, "", NeonUI.Display, 24, Color.white, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, 0), new Vector2(560, 32));
            Glow(toastTitle, Color.white);
            toastHint = NeonUI.Label(toast, "", NeonUI.Body, 14, NeonUI.TextColor, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -32), new Vector2(560, 22));
            toast.gameObject.SetActive(false);
        }

        void OnBoxTaken(BoxEffect e)
        {
            toastAge = 0f;
            Color c = BoxEffects.ColorOf(e);
            toastTitle.text = BoxEffects.Title(e);
            toastTitle.color = c;
            foreach (var sh in toastTitle.GetComponents<Shadow>()) sh.effectColor = NeonUI.Alpha(c, 0.25f);   // glow in the effect's colour
            toastHint.text = BoxEffects.Hint(e);
            if (e == BoxEffect.Fog) fogAge = 0f;
        }

        /// <summary>You crossed the finish line.</summary>
        void OnCrossed()
        {
            toastAge = 0f;
            Color c = new Color(1f, 0.82f, 0.24f);
            toastTitle.text = "FINISH!";
            toastTitle.color = c;
            foreach (var sh in toastTitle.GetComponents<Shadow>()) sh.effectColor = NeonUI.Alpha(c, 0.25f);
            toastHint.text = "3 km - you made it to the line";
        }

        /// <summary>SECOND LIFE just saved you.</summary>
        void OnSaved(BoxEffect e)
        {
            toastAge = 0f;
            Color c = BoxEffects.ColorOf(e);
            toastTitle.text = "SECOND LIFE!";
            toastTitle.color = c;
            foreach (var sh in toastTitle.GetComponents<Shadow>()) sh.effectColor = NeonUI.Alpha(c, 0.25f);
            toastHint.text = "Back 10 m - keep going";
        }

        void UpdateBoxHud()
        {
            if (effectLabel == null) return;
            var r = game.runner;
            if (r != boxRunner)
            {
                if (boxRunner != null) { boxRunner.BoxTaken -= OnBoxTaken; boxRunner.Saved -= OnSaved; boxRunner.Crossed -= OnCrossed; }
                boxRunner = r;
                if (r != null) { r.BoxTaken += OnBoxTaken; r.Saved += OnSaved; r.Crossed += OnCrossed; }
            }
            bool inRun = game.Status == MultiplayerGame.State.Practice || game.Status == MultiplayerGame.State.BotMatch
                         || game.Status == MultiplayerGame.State.InRoom;
            bool live = inRun && r != null && r.IsRunning && !r.IsDead;

            // what you have right now
            string status = "";
            if (live)
            {
                switch (r.Effect)
                {
                    case BoxEffect.None:
                    case BoxEffect.Teleport: break;
                    default:
                        status = BoxEffects.Title(r.Effect) + "  " + r.EffectSecondsLeft.ToString("0.0") + "s";
                        break;
                }
            }
            bool showStatus = status.Length > 0;
            if (effectLabel.gameObject.activeSelf != showStatus) effectLabel.gameObject.SetActive(showStatus);
            if (showStatus)
            {
                effectLabel.text = status;
                effectLabel.color = BoxEffects.ColorOf(r.Effect);
            }

            // what you just got (bottom of the screen)
            toastAge += Time.unscaledDeltaTime;
            bool showToast = toastAge < ToastSeconds && inRun;
            if (toastGroup.gameObject.activeSelf != showToast) toastGroup.gameObject.SetActive(showToast);
            if (showToast) toastGroup.alpha = Mathf.Clamp01(Mathf.Min(toastAge / 0.12f, (ToastSeconds - toastAge) / 0.5f));

            // fog: only ~8 m ahead of you is visible
            bool fogOn = live && r.Effect == BoxEffect.Fog && Camera.main != null;
            if (fogGroup.gameObject.activeSelf != fogOn) fogGroup.gameObject.SetActive(fogOn);
            if (fogOn)
            {
                fogAge += Time.deltaTime;
                fogGroup.alpha = Mathf.Clamp01(Mathf.Min(fogAge / 0.5f, r.EffectSecondsLeft / 0.6f));
                var canvasRt = (RectTransform)root.parent;
                Vector3 sp = Camera.main.WorldToScreenPoint(r.transform.position + new Vector3(FogMeters, 0f, 0f));
                Vector2 local;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, null, out local);
                float x = local.x + canvasRt.rect.width * 0.5f;   // from the canvas' left edge
                const float rampW = 140f;
                fogRamp.anchoredPosition = new Vector2(x, 0f);
                fogRamp.sizeDelta = new Vector2(rampW, fogRamp.sizeDelta.y);
                fogSolid.anchoredPosition = new Vector2(x + rampW - 1f, 0f);
                fogSolid.sizeDelta = new Vector2(Mathf.Max(0f, canvasRt.rect.width - x - rampW + Bleed), fogSolid.sizeDelta.y);
            }
            else fogAge = 0f;
        }

        void BuildOverlays()
        {
            BuildBoxHud();
            connectingOverlay = NeonUI.Node("Connecting", root);
            NeonUI.Stretch(connectingOverlay);
            var dim = NeonUI.Img(connectingOverlay, "Dim", null, NeonUI.Alpha(Color.black, 0.65f), false);
            FullScreen(dim.rectTransform);
            dim.raycastTarget = true;
            var t = NeonUI.Label(connectingOverlay, "CONNECTING...", NeonUI.Display, 24, NeonUI.Cyan, TextAnchor.MiddleCenter,
                NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(400, 40));
            Glow(t, NeonUI.Cyan);
            connectingOverlay.gameObject.SetActive(false);

            popup = NeonUI.Node("Popup", root);
            NeonUI.Stretch(popup);
            var pdim = NeonUI.Img(popup, "Dim", null, NeonUI.Alpha(Color.black, 0.6f), false);
            FullScreen(pdim.rectTransform);
            pdim.raycastTarget = true;
            var card = NeonUI.Box(popup, "Card", NeonUI.Surface, NeonUI.Magenta, 0.25f);
            NeonUI.Place(card, NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(420, 180));
            popupText = NeonUI.Label(card, "", NeonUI.Body, 17, NeonUI.TextColor, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -20), new Vector2(372, 90));
            var ok = NeonUI.Button(card, "OK", ButtonStyle.Primary, 18,
                NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 20), new Vector2(160, 48));
            ok.onClick.AddListener(() => popup.gameObject.SetActive(false));
            popup.gameObject.SetActive(false);
        }

        void ShowPopup(string message)
        {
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

            connectingOverlay.gameObject.SetActive(game.Status == MultiplayerGame.State.Connecting);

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
            else if (current == ScreenId.Room || current == ScreenId.Match || current == ScreenId.Practice)
            {
                Show(game.ReturnToBotSetup ? ScreenId.BotSetup : ScreenId.Main);
                game.ReturnToBotSetup = false;
            }

            switch (current)
            {
                case ScreenId.Nickname:
                    int n = MultiplayerGame.CleanNick(nickInput.text).Length;
                    nickCounter.text = n + "/" + MultiplayerGame.NickMaxLength;
                    NeonUI.SetEnabled(nickContinue, n > 0);
                    if (n > 0 && EnterPressed()) nickContinue.onClick.Invoke();
                    break;
                case ScreenId.Settings:
                    int sn = MultiplayerGame.CleanNick(settingsNick.text).Length;
                    settingsCounter.text = sn + "/" + MultiplayerGame.NickMaxLength;
                    NeonUI.SetEnabled(settingsSave, sn > 0);
                    settingsSaved.enabled = Time.time < savedUntil;
                    break;
                case ScreenId.Create:
                    NeonUI.SetEnabled(createBtn, game.Status == MultiplayerGame.State.Offline);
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
            }

            UpdateAudio();
            if (BackPressed()) OnBack();
        }

        // ---------- music & event sounds ----------

        string lastAudioPhase = "";
        readonly HashSet<PlayerRef> heardCrash = new HashSet<PlayerRef>();
        int heardCrashRun = -1;
        int lastCountdown = -1;
        float newBestAt = -1f;

        void UpdateAudio()
        {
            bool practice = game.Status == MultiplayerGame.State.Practice;
            var ms = game.Status == MultiplayerGame.State.InRoom ? MatchState.Instance : null;
            var bm = game.Status == MultiplayerGame.State.BotMatch ? game.Bots : null;
            bool inGame = practice || (ms != null && ms.Phase != MatchPhase.Waiting) || bm != null;
            AudioManager.SetMusic(inGame ? Music.Game : Music.Menu);

            int countdown = -1;
            if (practice && game.Practice == MultiplayerGame.PracticePhase.Countdown) countdown = Mathf.CeilToInt(game.PracticeCountdownLeft);
            else if (ms != null && ms.Phase == MatchPhase.Countdown) countdown = Mathf.CeilToInt(ms.SecondsLeft);
            else if (bm != null && bm.CurrentPhase == BotMatch.Phase.Countdown) countdown = Mathf.CeilToInt(bm.SecondsLeft);
            if (countdown > 0 && countdown != lastCountdown) AudioManager.Play(Sfx.Tick);
            lastCountdown = countdown;

            // other players crashing: everyone hears it (a bit quieter and lower than your own crash)
            if (ms != null && (ms.Phase == MatchPhase.Running || ms.Phase == MatchPhase.Countdown))
            {
                if (heardCrashRun != ms.RunNumber) { heardCrash.Clear(); heardCrashRun = ms.RunNumber; }
                foreach (var np in NetPlayer.All)
                {
                    if (np == null || np == NetPlayer.Local || np.Object == null || !np.Object.IsValid) continue;
                    if (!np.Dead || np.RunId != ms.RunNumber || heardCrash.Contains(np.Owner)) continue;
                    heardCrash.Add(np.Owner);
                    AudioManager.Play(Sfx.Crash, 0.6f, Random.Range(0.85f, 0.95f));
                }
            }

            string phase = practice ? "P" + game.Practice : (ms != null ? "M" + (ms.Phase == MatchPhase.Countdown && ms.SecondsLeft <= 0f ? MatchPhase.Running : ms.Phase) : (bm != null ? "B" + bm.CurrentPhase + bm.RunNumber : ""));
            if (phase != lastAudioPhase)
            {
                if (phase == "PRunning" || phase == "MRunning" || (bm != null && bm.CurrentPhase == BotMatch.Phase.Running)) AudioManager.Play(Sfx.Go);
                else if (phase == "MRunResults" || (bm != null && bm.CurrentPhase == BotMatch.Phase.RunResults)) AudioManager.Play(Sfx.RunResults);
                else if (phase == "MMatchOver" || (bm != null && bm.CurrentPhase == BotMatch.Phase.MatchOver)) AudioManager.Play(Sfx.Winner);
                else if (phase == "PCrashed" && game.PracticeNewBest) newBestAt = Time.time + 0.8f;
                lastAudioPhase = phase;
            }
            if (newBestAt > 0f && Time.time >= newBestAt)
            {
                newBestAt = -1f;
                if (practice) AudioManager.Play(Sfx.NewBest);
            }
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
            switch (current)
            {
                case ScreenId.Settings:
                case ScreenId.Online:
                case ScreenId.BotSetup:
                    Show(ScreenId.Main);
                    break;
                case ScreenId.Create:
                case ScreenId.Join:
                    Show(ScreenId.Online);
                    break;
                case ScreenId.Room:
                case ScreenId.Practice:
                    game.Leave();
                    break;
            }
        }

        void UpdateJoin()
        {
            if (!game.IsBrowsing && game.Status == MultiplayerGame.State.Offline && Time.time >= nextBrowseAttempt)
            {
                nextBrowseAttempt = Time.time + 10f;
                game.StartBrowsing();
                listDirty = true;
            }
            if (listDirty) RebuildRoomList();
            NeonUI.SetEnabled(joinCodeBtn, codeInput.text.Trim().Length == MultiplayerGame.CodeLength && game.Status == MultiplayerGame.State.Offline);
            if (codeInput.isFocused == false && EnterPressed() && joinCodeBtn.interactable) joinCodeBtn.onClick.Invoke();
        }

        void UpdateRoom()
        {
            var ms = MatchState.Instance;
            var me = NetPlayer.Local;
            var players = game.SortedPlayers();
            bool iAmHost = ms != null && ms.HasStateAuthority;

            roomTitle.text = (game.RoomName ?? "").ToUpperInvariant();
            int roomMax = game.RoomMaxPlayers > 0 ? game.RoomMaxPlayers : MatchState.MaxPlayers;
            int runs = ms != null ? ms.RunsPerMatch : game.RoomRuns;
            roomCount.text = players.Count + "/" + roomMax + " players  ·  " + runs + (runs == 1 ? " run" : " runs");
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
                if (slot.box.gameObject.activeSelf != exists) slot.box.gameObject.SetActive(exists);
                if (!exists) continue;
                slot.filled.gameObject.SetActive(filled);
                slot.empty.gameObject.SetActive(!filled);
                if (!filled)
                {
                    NeonUI.SetBoxColors(slot.box, NeonUI.Alpha(NeonUI.Surface, 0.5f), NeonUI.Alpha(NeonUI.Border, 0.6f), 0f);
                    bool showAdd = iAmHost && i == players.Count && ms.Phase == MatchPhase.Waiting;
                    if (slot.addBots.gameObject.activeSelf != showAdd) slot.addBots.gameObject.SetActive(showAdd);
                    if (slot.waiting.gameObject.activeSelf == showAdd) slot.waiting.gameObject.SetActive(!showAdd);
                    continue;
                }

                var np = players[i];
                bool isMe = np == me;
                bool isHost = ms != null && np.Owner == ms.Host;
                slot.player = np.Owner;
                slot.name.text = game.DisplayName(np.Owner) + (isMe ? " (you)" : "");
                Color statusColor = isHost ? NeonUI.Yellow : (np.IsBot ? NeonUI.Magenta : (np.Ready ? NeonUI.Cyan : NeonUI.Muted));
                slot.status.text = isHost ? "HOST" : (np.IsBot ? "BOT" : (np.Ready ? "READY" : "NOT READY"));
                slot.status.color = statusColor;
                Tint(slot.avatar, isMe ? NeonUI.Cyan : np.PlayerColor);
                NeonUI.SetBoxColors(slot.box, NeonUI.Surface, (np.Ready && !isHost) ? NeonUI.Alpha(NeonUI.Cyan, 0.6f) : NeonUI.Border, 0f);
                slot.kick.gameObject.SetActive(iAmHost && !isMe);
            }

            if (ms == null || me == null)
            {
                roomStatus.text = "Joining...";
                NeonUI.SetEnabled(roomMainBtn, false);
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

        // =====================================================================
        // solo practice
        // =====================================================================

        Text practiceDistance, practiceBest, practiceCountdown, crashDistance, crashBest, practiceNameTag, crashTitle;
        RectTransform practiceCountdownRoot, crashCard;

        void BuildPractice()
        {
            var s = NewScreen(ScreenId.Practice, false);

            practiceDistance = NeonUI.Label(s, "0 m", NeonUI.Display, 28, Color.white, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -14), new Vector2(300, 40));
            practiceBest = NeonUI.Label(s, "", NeonUI.Body, 14, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(26, -52), new Vector2(300, 20));
            var tag = NeonUI.Label(s, "SOLO PRACTICE", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -14), new Vector2(300, 20));
            tag.raycastTarget = false;

            practiceNameTag = NewNameTag(s);
            practiceNameTag.color = NeonUI.Cyan;

            var leave = NeonUI.IconButton(s, "LeavePractice", NeonUI.TopRight, NeonUI.TopRight, new Vector2(-20, -14), 40);
            NeonUI.IconClose(leave.transform, NeonUI.Muted, 14);
            leave.onClick.AddListener(() => game.Leave());

            practiceCountdownRoot = NeonUI.Node("Countdown", s);
            NeonUI.Stretch(practiceCountdownRoot);
            NeonUI.Label(practiceCountdownRoot, "GET READY", NeonUI.Display, 18, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.Center, NeonUI.Center, new Vector2(0, 74), new Vector2(400, 26));
            practiceCountdown = NeonUI.Label(practiceCountdownRoot, "3", NeonUI.Display, 96, NeonUI.Cyan, TextAnchor.MiddleCenter,
                NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(300, 120));
            Glow(practiceCountdown, NeonUI.Cyan);
            NeonUI.Label(practiceCountdownRoot, "Tap = jump  ·  hold = jump higher", NeonUI.Body, 14, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.Center, NeonUI.Center, new Vector2(0, -74), new Vector2(400, 20));

            crashCard = NeonUI.Box(s, "Crashed", NeonUI.Alpha(NeonUI.Surface, 0.94f), NeonUI.Magenta, 0.2f);
            NeonUI.Place(crashCard, NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(380, 230));
            crashTitle = NeonUI.Label(crashCard, "CRASHED", NeonUI.Display, 26, NeonUI.Magenta, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -18), new Vector2(340, 32));
            Glow(crashTitle, NeonUI.Magenta);
            crashDistance = NeonUI.Label(crashCard, "", NeonUI.Display, 44, Color.white, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -56), new Vector2(340, 54));
            crashBest = NeonUI.Label(crashCard, "", NeonUI.Display, 16, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -114), new Vector2(340, 22));
            var menu = NeonUI.Button(crashCard, "MENU", ButtonStyle.Ghost, 18,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(24, 20), new Vector2(156, 50));
            menu.onClick.AddListener(() => game.Leave());
            var retry = NeonUI.Button(crashCard, "RETRY", ButtonStyle.Primary, 20,
                NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-24, 20), new Vector2(156, 50));
            retry.onClick.AddListener(() => game.RestartPractice());
        }

        void UpdatePractice()
        {
            var phase = game.Practice;
            bool crashed = phase == MultiplayerGame.PracticePhase.Crashed;
            practiceDistance.text = Mathf.FloorToInt(game.PracticeDistance) + " m";
            practiceBest.text = "BEST " + Mathf.FloorToInt(game.PracticeBest) + " m";
            practiceDistance.gameObject.SetActive(!crashed);
            practiceBest.gameObject.SetActive(!crashed);

            bool counting = phase == MultiplayerGame.PracticePhase.Countdown;
            practiceCountdownRoot.gameObject.SetActive(counting);
            if (counting) practiceCountdown.text = Mathf.Max(1, Mathf.CeilToInt(game.PracticeCountdownLeft)).ToString();

            // own nickname above the runner (same as in a match)
            var cam = Camera.main;
            bool tagOn = !crashed && cam != null && !game.runner.IsDead && PlaceNameTag(practiceNameTag, cam, game.runner.transform.position, game.runner.GravityDir);
            if (tagOn) practiceNameTag.text = MultiplayerGame.LocalNick;
            if (practiceNameTag.gameObject.activeSelf != tagOn) practiceNameTag.gameObject.SetActive(tagOn);

            crashCard.gameObject.SetActive(crashed);
            if (crashed)
            {
                crashDistance.text = Mathf.FloorToInt(game.PracticeDistance) + " m";
                bool fin = game.runner != null && game.runner.Finished;
                crashTitle.text = fin ? "FINISH!" : "CRASHED";
                crashTitle.color = fin ? NeonUI.Yellow : NeonUI.Magenta;
                crashBest.text = game.PracticeNewBest ? "NEW BEST!" : "BEST " + Mathf.FloorToInt(game.PracticeBest) + " m";
                crashBest.color = game.PracticeNewBest ? NeonUI.Yellow : NeonUI.Muted;
                if (EnterPressed()) game.RestartPractice();
            }
        }

        // =====================================================================
        // multiplayer menu (create / join)
        // =====================================================================

        void BuildOnline()
        {
            var s = NewScreen(ScreenId.Online);
            BackHeader(s, "MULTIPLAYER", () => Show(ScreenId.Main));
            var create = NeonUI.Button(s, "CREATE ROOM", ButtonStyle.Primary, 22,
                NeonUI.Center, NeonUI.Center, new Vector2(0, 40), new Vector2(300, 64));
            create.onClick.AddListener(() => Show(ScreenId.Create));
            var join = NeonUI.Button(s, "JOIN ROOM", ButtonStyle.Secondary, 22,
                NeonUI.Center, NeonUI.Center, new Vector2(0, -40), new Vector2(300, 64));
            join.onClick.AddListener(() => Show(ScreenId.Join));
            NeonUI.Label(s, "Play online with friends: create a room and share the code, or join one.", NeonUI.Body, 13, NeonUI.Muted,
                TextAnchor.MiddleCenter, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 16), new Vector2(700, 20));
        }

        // =====================================================================
        // bot match setup
        // =====================================================================

        Text botCountValue, botRunsValue, botDiffValue;
        int botCount = 5, botRuns = 3, botDiff = 1;
        static readonly string[] DiffNames = { "EASY", "NORMAL", "HARD" };
        static readonly Color[] DiffColors = { new Color(0.55f, 1f, 0.3f), new Color(1f, 0.82f, 0.24f), new Color(1f, 0.24f, 0.66f) };

        void BuildBotSetup()
        {
            var s = NewScreen(ScreenId.BotSetup);
            BackHeader(s, "BOT MATCH", () => Show(ScreenId.Main));

            var card = NeonUI.Box(s, "Card", NeonUI.Surface, NeonUI.Border);
            NeonUI.Place(card, NeonUI.Center, NeonUI.Center, new Vector2(0, -6), new Vector2(440, 214));
            string[] labels = { "BOTS", "RUNS", "DIFFICULTY" };
            for (int i = 0; i < 3; i++)
            {
                float y = -18 - i * 64;
                NeonUI.Label(card, labels[i], NeonUI.Display, 15, NeonUI.Muted, TextAnchor.MiddleLeft,
                    NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, y - 12), new Vector2(150, 24));
            }
            botCountValue = Stepper(card, new Vector2(170, -18), 246, d => SetBotCount(botCount + d));
            botRunsValue = Stepper(card, new Vector2(170, -82), 246, d => SetBotRuns(botRuns + d));
            botDiffValue = Stepper(card, new Vector2(170, -146), 246, d => SetBotDifficulty(botDiff + d));

            NeonUI.Label(s, "Same rules and points as multiplayer  ·  bots play offline on this device", NeonUI.Body, 13, NeonUI.Muted,
                TextAnchor.MiddleLeft, NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(24, 34), new Vector2(520, 20));
            var start = NeonUI.Button(s, "START", ButtonStyle.Primary, 20,
                NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-24, 20), new Vector2(180, 56));
            start.onClick.AddListener(() => game.StartBotMatch(botCount, botRuns, (BotDifficulty)botDiff));
        }

        void SetBotCount(int n)
        {
            botCount = Mathf.Clamp(n, 1, BotMatch.MaxBots);
            botCountValue.text = botCount.ToString();
        }

        void SetBotRuns(int n)
        {
            botRuns = Mathf.Clamp(n, 1, MatchState.MaxRuns);
            botRunsValue.text = botRuns.ToString();
        }

        void SetBotDifficulty(int n)
        {
            botDiff = Mathf.Clamp(n, 0, 2);
            botDiffValue.text = DiffNames[botDiff];
            botDiffValue.color = DiffColors[botDiff];
        }

        // =====================================================================
        // bot match HUD (same screen as an online match)
        // =====================================================================

        void UpdateBotMatch()
        {
            var bm = game.Bots;
            if (bm == null) return;
            var phase = bm.CurrentPhase;
            bool running = phase == BotMatch.Phase.Countdown || phase == BotMatch.Phase.Running;
            string runName = bm.IsFinalRun ? "FINAL RUN" : "RUN " + bm.RunNumber + " / " + bm.Runs;

            hudDistance.gameObject.SetActive(running);
            if (!running && hudMine.gameObject.activeSelf) hudMine.gameObject.SetActive(false);
            hudRun.gameObject.SetActive(running);
            hudAlive.gameObject.SetActive(phase == BotMatch.Phase.Running);
            hudSpectate.gameObject.SetActive(bm.Spectating);
            countdownRoot.gameObject.SetActive(phase == BotMatch.Phase.Countdown);
            bool resultsOpen = phase == BotMatch.Phase.RunResults || phase == BotMatch.Phase.MatchOver;
            resultsCard.gameObject.SetActive(resultsOpen);
            if (resultsOpen && !resultsWasOpen) resultsContent.anchoredPosition = Vector2.zero;
            resultsWasOpen = resultsOpen;

            if (running)
            {
                var w = bm.Watched;
                ShowDistances(w != null ? w.Runner.Distance : -1f, game.runner.Distance);
                hudSpectate.text = (w == null ? "SPECTATING" : "WATCHING " + w.Name.ToUpperInvariant()) + (bm.FastForward ? "   x" + (int)BotMatch.SpectateSpeed : "") + (w != null && bm.AliveBots > 1 ? "   ·   TAP = NEXT" : "");
                hudRun.text = runName;
                hudAlive.text = "ALIVE " + bm.AliveCount + " / " + bm.Players.Count;
            }
            if (phase == BotMatch.Phase.Countdown)
            {
                countdownLabel.text = runName;
                countdownBig.text = Mathf.Max(1, Mathf.CeilToInt(bm.SecondsLeft)).ToString();
            }

            // names above everyone still running
            var cam = Camera.main;
            for (int i = 0; i < nameTags.Length; i++)
            {
                var tag = nameTags[i];
                bool visible = false;
                if (running && cam != null && i < bm.Players.Count)
                {
                    var p = bm.Players[i];
                    if (!p.Dead && PlaceNameTag(tag, cam, p.Runner.transform.position, p.Runner.GravityDir))
                    {
                        visible = true;
                        tag.text = p.Name;
                        tag.color = p.IsBot ? NeonUI.Alpha(p.Color, 0.5f) : NeonUI.Cyan;   // yours stands out
                        if (!p.IsBot && tag.transform.GetSiblingIndex() != tag.transform.parent.childCount - 1)
                            tag.transform.SetAsLastSibling();                                  // and is drawn on top
                    }
                }
                if (tag.gameObject.activeSelf != visible) tag.gameObject.SetActive(visible);
            }

            if (resultsOpen) UpdateBotResults(bm, phase == BotMatch.Phase.MatchOver);
        }

        void UpdateBotResults(BotMatch bm, bool matchOver)
        {
            var rows = new List<BotMatch.Participant>(bm.Players);
            // Standings by total points; equal totals: better place in this run first.
            rows.Sort((a, b) => a.Total != b.Total ? b.Total.CompareTo(a.Total) : a.RunPlace.CompareTo(b.RunPlace));

            string runName = bm.IsFinalRun ? "FINAL RUN" : "RUN " + bm.RunNumber;
            resultsTitle.text = matchOver ? "WINNER" : runName + " RESULTS";
            resultsTitle.color = matchOver ? NeonUI.Muted : NeonUI.Cyan;
            resultsWinner.gameObject.SetActive(matchOver);
            if (matchOver && bm.Winner != null) resultsWinner.text = bm.Winner.IsBot ? bm.Winner.Name.ToUpperInvariant() : "YOU WIN!";

            float top = matchOver ? 100f : 62f;
            int count = Mathf.Min(rows.Count, resultRows.Length);
            for (int i = 0; i < resultRows.Length; i++)
            {
                var r = resultRows[i];
                bool on = i < count;
                r.root.gameObject.SetActive(on);
                if (!on) continue;
                var p = rows[i];
                r.root.anchoredPosition = new Vector2(0, -i * 32f);
                int rank = 1;   // equal totals share a place
                foreach (var o in rows) if (o.Total > p.Total) rank++;
                string placeText = rank + ".";
                string nameText = p.IsBot ? p.Name + "  ·  BOT" : p.Name + " (you)";
                string ptsText = matchOver ? "" : "+" + p.RunPoints;
                FillRow(r, placeText, nameText, p.IsBot ? p.Color : NeonUI.Cyan, ptsText, p.Total + " pts");
                if (!p.IsBot) FillRow(myRow, placeText, nameText, NeonUI.Cyan, ptsText, p.Total + " pts");
            }

            LayoutResults(top, count, true, true);
            NeonUI.SetText(resultsNext, bm.ContinueLabel);
            if (EnterPressed()) bm.Continue();
        }

        void UpdateMatch()
        {
            if (game.Status == MultiplayerGame.State.BotMatch) { UpdateBotMatch(); return; }
            var ms = MatchState.Instance;
            if (ms == null) return;
            var phase = ms.Phase;
            bool running = phase == MatchPhase.Countdown || phase == MatchPhase.Running;
            string runName = ms.IsFinalRun ? "FINAL RUN" : "RUN " + ms.RunNumber + " / " + ms.RunsPerMatch;

            hudDistance.gameObject.SetActive(running);
            if (!running && hudMine.gameObject.activeSelf) hudMine.gameObject.SetActive(false);
            hudRun.gameObject.SetActive(running);
            hudAlive.gameObject.SetActive(phase == MatchPhase.Running);
            hudSpectate.gameObject.SetActive(phase == MatchPhase.Running && game.IsSpectating);
            // the countdown ends on the shared timer (the moment everyone starts), not when the host's
            // "Running" arrives over the network - otherwise you'd see yourself run while "1" is still up
            countdownRoot.gameObject.SetActive(phase == MatchPhase.Countdown && ms.SecondsLeft > 0f);
            bool resultsOpen = phase == MatchPhase.RunResults || phase == MatchPhase.MatchOver;
            resultsCard.gameObject.SetActive(resultsOpen);
            if (resultsOpen && !resultsWasOpen) resultsContent.anchoredPosition = Vector2.zero;   // start at the top
            resultsWasOpen = resultsOpen;

            if (running)
            {
                var w = game.IsSpectating ? game.Watched : null;
                bool ranThisRun = ms.IsParticipant(game.LocalPlayerRef);
                ShowDistances(w != null ? game.level.DistanceOf(w.DisplayPosition.x) : -1f, ranThisRun ? game.runner.Distance : -1f);
                hudSpectate.text = (w != null ? "WATCHING " + game.DisplayName(w.Owner).ToUpperInvariant() : "SPECTATING") + (game.SpectateChoices > 1 ? "   ·   TAP = NEXT" : "");
                hudRun.text = runName;
                int participants;
                int alive = game.AliveCount(ms, out participants);
                hudAlive.text = "ALIVE " + alive + " / " + participants;
            }
            if (phase == MatchPhase.Countdown)
            {
                countdownLabel.text = runName;
                countdownBig.text = Mathf.Max(1, Mathf.CeilToInt(ms.SecondsLeft)).ToString();
            }

            UpdateNameTags(running);

            if (phase == MatchPhase.RunResults || phase == MatchPhase.MatchOver) UpdateResults(ms, phase == MatchPhase.MatchOver);
        }

        /// <summary>Name label that floats above a runner (readable on any background).</summary>
        static Text NewNameTag(RectTransform parent)
        {
            var t = NeonUI.Label(parent, "", NeonUI.BodyBold, 14, Color.white, TextAnchor.MiddleCenter,
                NeonUI.BottomLeft, NeonUI.Center, Vector2.zero, new Vector2(160, 20));
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.85f);
            o.effectDistance = new Vector2(1.2f, -1.2f);
            t.gameObject.SetActive(false);
            return t;
        }

        /// <summary>Moves a name tag above a world position. False if it is off screen / behind the camera.</summary>
        static bool PlaceNameTag(Text tag, Camera cam, Vector3 runnerPos, float gravityDir = 1f)
        {
            Vector3 sp = cam.WorldToScreenPoint(runnerPos + Vector3.up * 1.4f * gravityDir);
            Vector2 local;
            var space = (RectTransform)tag.rectTransform.parent;
            if (sp.z <= 0 || !RectTransformUtility.ScreenPointToLocalPointInRectangle(space, sp, null, out local)) return false;
            tag.rectTransform.anchorMin = tag.rectTransform.anchorMax = NeonUI.Center;
            tag.rectTransform.anchoredPosition = local;
            return true;
        }

        void UpdateNameTags(bool show)
        {
            var cam = Camera.main;
            var players = game.SortedPlayers();
            for (int i = 0; i < nameTags.Length; i++)
            {
                var tag = nameTags[i];
                bool visible = false;
                if (show && cam != null && i < players.Count)
                {
                    var np = players[i];
                    bool isMe = np == NetPlayer.Local;
                    bool hidden = (bool)np.Hidden || (isMe ? (game.runner.IsDead || game.IsSpectating) : (bool)np.Dead);
                    if (!hidden)
                    {
                        Vector3 world = isMe ? game.runner.transform.position : np.DisplayPosition;
                        float dir = isMe ? game.runner.GravityDir : ((bool)np.Flipped ? -1f : 1f);
                        if (PlaceNameTag(tag, cam, world, dir))
                        {
                            visible = true;
                            tag.text = game.DisplayName(np.Owner);
                            tag.color = isMe ? NeonUI.Cyan : np.PlayerColor;
                        }
                    }
                }
                if (tag.gameObject.activeSelf != visible) tag.gameObject.SetActive(visible);
            }
        }

        void UpdateResults(MatchState ms, bool matchOver)
        {
            var rows = new List<KeyValuePair<PlayerRef, int>>();
            foreach (var kv in ms.Totals) rows.Add(kv);
            rows.Sort((a, b) =>
            {
                // Standings by total points; equal totals: better place in this run first.
                if (a.Value != b.Value) return b.Value.CompareTo(a.Value);
                int pa, pb;
                if (!ms.RunPlaces.TryGet(a.Key, out pa)) pa = 99;
                if (!ms.RunPlaces.TryGet(b.Key, out pb)) pb = 99;
                return pa != pb ? pa.CompareTo(pb) : b.Value.CompareTo(a.Value);
            });

            string runName = ms.IsFinalRun ? "FINAL RUN" : "RUN " + ms.RunNumber;
            resultsTitle.text = matchOver ? "WINNER" : runName + " RESULTS";
            resultsTitle.color = matchOver ? NeonUI.Muted : NeonUI.Cyan;
            resultsWinner.gameObject.SetActive(matchOver);
            if (matchOver) resultsWinner.text = game.DisplayName(ms.Winner).ToUpperInvariant();

            float top = matchOver ? 100f : 62f;
            int count = Mathf.Min(rows.Count, resultRows.Length);
            bool mine = false;
            for (int i = 0; i < resultRows.Length; i++)
            {
                var r = resultRows[i];
                bool on = i < count;
                r.root.gameObject.SetActive(on);
                if (!on) continue;
                var kv = rows[i];
                var np = NetPlayer.Find(kv.Key);
                int place, pts;
                bool ran = ms.RunPlaces.TryGet(kv.Key, out place);
                ms.RunPoints.TryGet(kv.Key, out pts);
                Color c = np == null ? NeonUI.Muted : (np == NetPlayer.Local ? NeonUI.Cyan : np.PlayerColor);

                r.root.anchoredPosition = new Vector2(0, -i * 32f);
                int rank = 1;   // equal totals share a place
                foreach (var o in rows) if (o.Value > kv.Value) rank++;
                string placeText = rank + ".";
                string nameText = np == null ? "(left)" : game.DisplayName(kv.Key) + (np == NetPlayer.Local ? " (you)" : "");
                string ptsText = (!matchOver && ran) ? "+" + pts : "";
                FillRow(r, placeText, nameText, c, ptsText, kv.Value + " pts");
                if (np != null && np == NetPlayer.Local) { FillRow(myRow, placeText, nameText, NeonUI.Cyan, ptsText, kv.Value + " pts"); mine = true; }
            }

            // Fit the card to the rows, but never taller than the screen; extra rows scroll.
            LayoutResults(top, count, mine, false);

            int secs = Mathf.CeilToInt(ms.SecondsLeft);
            if (matchOver) resultsFooter.text = "Back to the room in " + secs + "s";
            else if (ms.RunNumber >= ms.RunsPerMatch) resultsFooter.text = "Final standings in " + secs + "s";
            else resultsFooter.text = "Next run in " + secs + "s";
        }
    }
}
