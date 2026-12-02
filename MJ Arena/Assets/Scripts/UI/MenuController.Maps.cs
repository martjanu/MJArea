using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // The mode and map windows (docs/design/MAP_PLAN.md): CREATE / BOT MATCH / PRACTICE have a MODE button (FULL 2.5 KM or
    // SPRINT 1 KM) and a MAP button. Picking a mode opens the map window with that mode's maps (a card each: a neon
    // icon and the map's name), so more modes and maps just mean more cards.
    public partial class MenuController
    {
        RectTransform picker, pickerCards;
        ScrollRect pickerScroll;
        Text pickerTitle;
        // the mode and map buttons on the set-up screens, each with how to read that screen's mode
        readonly List<Button> mapButtons = new List<Button>(), modeButtons = new List<Button>();
        readonly List<System.Func<bool>> mapButtonSprint = new List<System.Func<bool>>();
        readonly List<System.Func<int>> modeButtonMode = new List<System.Func<int>>();
        // whether a screen's mode / map counts as picked (CREATE asks for both every time; null = always)
        readonly List<System.Func<bool>> mapButtonChosen = new List<System.Func<bool>>(), modeButtonChosen = new List<System.Func<bool>>();
        // what a screen does when one of its maps is picked
        readonly Dictionary<Button, System.Action> mapPicked = new Dictionary<Button, System.Action>();

        /// <summary>Every map you can pick: (its mode - sprint track?, map of that track).</summary>
        static readonly bool[] EntrySprint = { false, false, true, true, true, true };
        static readonly int[] EntryMap = { Maps.NeonGauntlet, Maps.CastleFull, Maps.NeonDash, Maps.DarkMageCastle, Maps.SpartaSprint, Maps.Galaxy };
        /// <summary>GALAXY RUN has its own map and only it (the sprint maps aren't offered there, GALAXY isn't offered elsewhere).</summary>
        static bool IsGalaxyEntry(int e) { return EntrySprint[e] && EntryMap[e] == Maps.Galaxy; }
        static bool IsGalaxyMode(int mode) { return mode == MJArena.Net.MultiplayerGame.ModeMarathon; }
        readonly List<int> mapButtonModeIndex = new List<int>();
        /// <summary>The mode of a map button's screen (its mode button), or -1.</summary>
        int MapButtonMode(int i) { int m = mapButtonModeIndex[i]; return m >= 0 && m < modeButtonMode.Count ? modeButtonMode[m]() : -1; }
        /// <summary>The picker being opened belongs to PRACTICE (the only screen that lists practice-only maps).</summary>
        static bool pickingForPractice;
        readonly List<bool> mapButtonPractice = new List<bool>();
        /// <summary>The modes, in the mode window's order (MultiplayerGame.ModeFull / ModeSprint / ModeMarathon).</summary>
        static readonly int[] Modes = { MJArena.Net.MultiplayerGame.ModeFull, MJArena.Net.MultiplayerGame.ModeSprint, MJArena.Net.MultiplayerGame.ModeMarathon };
        /// <summary>How a mode is named in the menus.</summary>
        static string ModeName(int mode)
        {
            return mode == MJArena.Net.MultiplayerGame.ModeMarathon ? "GALAXY RUN" : TrackName(mode == MJArena.Net.MultiplayerGame.ModeSprint);
        }
        /// <summary>A mode runs on the sprint maps (sprint and marathon) or on the full-track maps.</summary>
        static bool SprintMaps(int mode) { return mode != MJArena.Net.MultiplayerGame.ModeFull; }
        /// <summary>The mode window's icon for a mode.</summary>
        static int ModeIcon(int mode) { return mode == MJArena.Net.MultiplayerGame.ModeFull ? UIMapIcon.ModeFull : mode == MJArena.Net.MultiplayerGame.ModeMarathon ? UIMapIcon.ModeMarathon : UIMapIcon.ModeSprint; }
        /// <summary>The mode whose maps the map window shows (for its title).</summary>
        static int pickerMode;

        static string EntryName(int e) { return Maps.Name(EntrySprint[e], EntryMap[e]); }
        static string EntryTrack(int e) { return TrackName(EntrySprint[e]); }
        static int EntryIcon(int e) { return EntrySprint[e] ? EntryMap[e] : (EntryMap[e] == Maps.CastleFull ? UIMapIcon.CastleTall : EntryMap[e] == Maps.SpartaFull ? Maps.SpartaSprint : UIMapIcon.Gauntlet); }
        static int EntryOf(bool sprint, bool galaxy = false)
        {
            for (int e = 0; e < EntrySprint.Length; e++)
                if (galaxy && IsGalaxyEntry(e)) return e;
            for (int e = 0; e < EntrySprint.Length; e++)
                if (EntrySprint[e] == sprint && EntryMap[e] == Maps.Choice(sprint)) return e;
            return 0;
        }
        /// <summary>The maps of one mode.</summary>
        static List<int> EntriesOf(bool sprint, bool galaxy = false)
        {
            var list = new List<int>();
            for (int e = 0; e < EntrySprint.Length; e++)
                if (EntrySprint[e] == sprint && IsGalaxyEntry(e) == galaxy && (pickingForPractice || !Maps.PracticeOnly(sprint, EntryMap[e]))) list.Add(e);
            return list;
        }

        int previewKey = -1;

        /// <summary>
        /// On CREATE / BOT MATCH / PRACTICE the track behind the menu is the picked map's start (developer: you see
        /// where you'll run); anywhere else in the menus the default track. Only while no game is on - a room or a run
        /// owns the track then.
        /// </summary>
        void UpdateMapPreview()
        {
            if (game == null || game.Status != MJArena.Net.MultiplayerGame.State.Offline) { previewKey = -1; return; }
            bool sprint = false; int map = 0;
            if (current == ScreenId.Create || current == ScreenId.BotSetup || current == ScreenId.PracticeSetup)
            {
                RectTransform scr;
                if (screens.TryGetValue(current, out scr))
                    for (int i = 0; i < mapButtons.Count; i++)
                    {
                        if (mapButtons[i] == null || !mapButtons[i].transform.IsChildOf(scr)) continue;
                        sprint = mapButtonSprint[i]();
                        map = IsGalaxyMode(MapButtonMode(i)) ? Maps.Galaxy : mapButtonPractice[i] ? Maps.Choice(sprint) : Maps.OnlineChoice(sprint);
                        break;
                    }
            }
            // NEON DASH is a bare straight with no scenery: behind a menu it's just an empty strip (developer: "the
            // multiplayer menu background is empty") - show the neon full track's start instead, as PRACTICE 2.5 km does
            if (sprint && map == Maps.NeonDash) sprint = false;
            int key = (sprint ? 100 : 0) + map;
            if (key == previewKey) return;
            bool fromGame = previewKey < 0;
            previewKey = key;
            if (fromGame && key == 0) return;   // back from a game: it already put the default track back
            game.PreviewMap(sprint, map);
        }

        const string MapPickedKey = "MJArena.MapPicked";
        /// <summary>A map was ever picked: until then the map buttons say CHOOSE MAP (unless the mode has one map).</summary>
        static bool MapPicked { get { return PlayerPrefs.GetInt(MapPickedKey, 0) == 1; } }

        void BuildMapPicker()
        {
            picker = NeonUI.Node("MapPicker", root);
            NeonUI.Stretch(picker);
            var dim = NeonUI.Img(picker, "Dim", null, new Color(0.01f, 0.01f, 0.03f, 0.97f), false);
            NeonUI.Stretch(dim.rectTransform);
            dim.raycastTarget = true;   // taps outside the cards don't reach the screen below
            pickerTitle = NeonUI.Label(picker, "CHOOSE A MAP", NeonUI.Display, 24, NeonUI.TextColor, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -40), new Vector2(600, 40));
            // the cards sit in a row that scrolls sideways (drag, swipe or the wheel): there will be many modes and maps
            var area = NeonUI.Node("CardScroll", picker);
            NeonUI.Stretch(area, 16, 16, 72, 66);
            pickerScroll = area.gameObject.AddComponent<ScrollRect>();
            pickerScroll.horizontal = true;
            pickerScroll.vertical = false;
            pickerScroll.movementType = ScrollRect.MovementType.Elastic;
            pickerScroll.elasticity = 0.1f;
            pickerScroll.inertia = true;
            pickerScroll.decelerationRate = 0.135f;
            pickerScroll.scrollSensitivity = 25f;
            var viewport = NeonUI.Node("Viewport", area);
            NeonUI.Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;   // catches drags in the gaps between cards
            pickerCards = NeonUI.Node("Cards", viewport);
            pickerCards.anchorMin = new Vector2(0f, 0f);
            pickerCards.anchorMax = new Vector2(0f, 1f);
            pickerCards.pivot = new Vector2(0f, 0.5f);
            pickerScroll.viewport = viewport;
            pickerScroll.content = pickerCards;
            var close = NeonUI.Button(picker, "CLOSE", ButtonStyle.Secondary, 16, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 20), new Vector2(160, 44), Sfx.Back);
            close.onClick.AddListener(() => picker.gameObject.SetActive(false));
            picker.gameObject.SetActive(false);
        }

        /// <summary>Fills the window with one card per choice (icon, name, a muted line under it); the `current`
        /// card is lit and a tap on a card closes the window and calls `pick` with the card's index.</summary>
        void ShowPicker(string title, int n, System.Func<int, int> icon, System.Func<int, string> name, System.Func<int, string> sub,
            int current, System.Action<int> pick)
        {
            for (int c = pickerCards.childCount - 1; c >= 0; c--) Destroy(pickerCards.GetChild(c).gameObject);
            NeonUI.SetText(pickerTitle, title);
            const float w = 200f, gap = 18f, pad = 8f;
            // the row is as wide as its cards; a short row is centred, a long one scrolls and starts at the lit card
            float rowW = n * w + (n - 1) * gap + pad * 2f;
            float viewW = pickerScroll.viewport.rect.width;
            pickerScroll.StopMovement();
            pickerCards.sizeDelta = new Vector2(Mathf.Max(rowW, viewW), 0f);
            float startX = Mathf.Max(pad, (viewW - rowW) * 0.5f + pad);
            for (int i = 0; i < n; i++)
            {
                int k = i;
                float x = startX + i * (w + gap) + w * 0.5f;
                var card = NeonUI.Button(pickerCards, "", ButtonStyle.Ghost, 14, NeonUI.MidLeft, NeonUI.Center, new Vector2(x, 0), new Vector2(w, 200));
                NeonUI.SetToggle(card, i == current);
                card.onClick.AddListener(() =>
                {
                    picker.gameObject.SetActive(false);
                    pick(k);
                });
                var node = NeonUI.Node("Icon", card.transform);
                NeonUI.Place(node, NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -14), new Vector2(160, 112));
                node.gameObject.AddComponent<CanvasRenderer>();   // code-made graphics need one
                var g = node.gameObject.AddComponent<UIMapIcon>();
                g.map = icon(i);
                g.raycastTarget = false;
                var top = NeonUI.Label(card.transform, name(i), NeonUI.Display, 14, NeonUI.TextColor, TextAnchor.MiddleCenter,
                    NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 34), new Vector2(w - 12, 24));
                top.raycastTarget = false;
                var line = NeonUI.Label(card.transform, sub(i), NeonUI.Body, 12, NeonUI.Muted, TextAnchor.MiddleCenter,
                    NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 12), new Vector2(w - 12, 20));
                line.raycastTarget = false;
            }
            picker.SetAsLastSibling();
            picker.gameObject.SetActive(true);
            float scrollable = pickerCards.sizeDelta.x - viewW;
            pickerScroll.horizontalNormalizedPosition = scrollable > 0f && current > 0
                ? Mathf.Clamp01((startX + current * (w + gap) + w * 0.5f - viewW * 0.5f) / scrollable) : 0f;
        }

        /// <summary>The mode window: picking a mode sets it and, when the mode has more than one map, opens its maps.</summary>
        void OpenModePicker(int modeNow, System.Action<int> setMode, System.Action onMapPicked)
        {
            ShowPicker("CHOOSE A MODE", Modes.Length,
                i => ModeIcon(Modes[i]),
                i => ModeName(Modes[i]),
                i => { int c = EntriesOf(SprintMaps(Modes[i]), IsGalaxyMode(Modes[i])).Count; return (IsGalaxyMode(Modes[i]) ? "10 KM  ·  " : "") + (c == 1 ? "1 MAP" : c + " MAPS"); },
                System.Array.IndexOf(Modes, modeNow),
                i =>
                {
                    setMode(Modes[i]);
                    RefreshMapButtons();
                    pickerMode = Modes[i];
                    if (EntriesOf(SprintMaps(Modes[i]), IsGalaxyMode(Modes[i])).Count > 1) OpenMapPicker(SprintMaps(Modes[i]), onMapPicked);
                    else if (onMapPicked != null && IsGalaxyMode(Modes[i])) onMapPicked();   // its one map is picked with it
                });
        }

        /// <summary>The map window: the maps of the screen's mode; the current map's card is lit.</summary>
        void OpenMapPicker(bool sprint, System.Action onPicked)
        {
            bool galaxy = IsGalaxyMode(pickerMode);
            var list = EntriesOf(sprint, galaxy);
            int current = MapPicked || list.Count == 1 ? list.IndexOf(EntryOf(sprint, galaxy)) : -1;
            ShowPicker("CHOOSE A MAP  ·  " + (galaxy ? ModeName(pickerMode) : TrackName(sprint)), list.Count,
                i => EntryIcon(list[i]), i => EntryName(list[i]), i => EntryTrack(list[i]), current,
                i =>
                {
                    if (!IsGalaxyEntry(list[i])) Maps.SetChoice(sprint, EntryMap[list[i]]);
                    PlayerPrefs.SetInt(MapPickedKey, 1);
                    PlayerPrefs.Save();
                    if (onPicked != null) onPicked();
                    RefreshMapButtons();
                });
        }

        /// <summary>The mode button of a set-up screen: shows the mode; `mode` reads it, `setMode` sets it.</summary>
        Button ModeButton(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, System.Func<int> mode, System.Action<int> setMode,
            System.Func<bool> chosen = null, bool practice = false)
        {
            var b = NeonUI.Button(parent, ModeName(mode()), ButtonStyle.Ghost, 13, anchor, anchor, pos, size);
            modeButtons.Add(b);
            modeButtonMode.Add(mode);
            modeButtonChosen.Add(chosen);
            // the screen's map button (made right after this one) gets told when the follow-up map window picks
            int mapIndex = mapButtons.Count;
            b.onClick.AddListener(() =>
            {
                System.Action after = null;
                if (mapIndex < mapButtons.Count) mapPicked.TryGetValue(mapButtons[mapIndex], out after);
                pickingForPractice = practice;
                OpenModePicker(mode(), setMode, after);
            });
            return b;
        }

        /// <summary>The map button of a set-up screen: "CHOOSE MAP" until a map has been picked, then its icon and
        /// name. `sprint` reads the screen's mode: the window lists only that mode's maps.</summary>
        Button MapButton(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, System.Func<bool> sprint,
            System.Func<bool> chosen = null, System.Action onPicked = null, bool practice = false)
        {
            var b = NeonUI.Button(parent, "CHOOSE MAP", ButtonStyle.Ghost, 13, anchor, anchor, pos, size);
            var icon = NeonUI.Node("MapIcon", b.transform);
            NeonUI.Place(icon, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(8, 0), new Vector2(size.y * 1.3f, size.y - 8));
            icon.gameObject.AddComponent<CanvasRenderer>();   // code-made graphics need one
            icon.gameObject.AddComponent<UIMapIcon>().raycastTarget = false;
            // the screen's mode button (made just before this one): with no mode picked yet, choose that first
            int modeIndex = modeButtons.Count - 1;
            b.onClick.AddListener(() =>
            {
                pickingForPractice = practice;
                if (modeIndex >= 0 && modeButtonChosen[modeIndex] != null && !modeButtonChosen[modeIndex]()) modeButtons[modeIndex].onClick.Invoke();
                else { pickerMode = modeIndex >= 0 ? modeButtonMode[modeIndex]() : 0; OpenMapPicker(sprint(), onPicked); }
            });
            mapButtons.Add(b);
            mapButtonModeIndex.Add(modeIndex);
            mapButtonPractice.Add(practice);
            mapButtonSprint.Add(sprint);
            mapButtonChosen.Add(chosen);
            if (onPicked != null) mapPicked[b] = onPicked;
            return b;
        }

        /// <summary>Shows each screen's mode and map (or CHOOSE MAP) on its buttons.</summary>
        void RefreshMapButtons()
        {
            for (int i = 0; i < modeButtons.Count; i++)
                if (modeButtons[i] != null)
                    NeonUI.SetText(modeButtons[i], modeButtonChosen[i] == null || modeButtonChosen[i]() ? ModeName(modeButtonMode[i]()) : "CHOOSE MODE");
            for (int i = 0; i < mapButtons.Count; i++)
            {
                var b = mapButtons[i];
                if (b == null) continue;
                bool sprint = mapButtonSprint[i]();
                bool galaxy = IsGalaxyMode(MapButtonMode(i));
                pickingForPractice = mapButtonPractice[i];
                // a mode with one map needs no choosing; CREATE shows its map only once picked there
                bool shown = galaxy || (mapButtonChosen[i] != null ? mapButtonChosen[i]() : MapPicked || EntriesOf(sprint).Count == 1);
                int e = EntryOf(sprint, galaxy);
                // (a practice-only pick shows as the first map on the other screens: that is what they will use)
                if (!galaxy && !pickingForPractice && Maps.PracticeOnly(sprint, EntryMap[e])) e = EntriesOf(sprint)[0];
                var label = NeonUI.LabelOf(b);
                NeonUI.SetText(label, shown ? EntryName(e) : "CHOOSE MAP");
                var g = b.GetComponentInChildren<UIMapIcon>(true);
                if (g != null) { g.gameObject.SetActive(shown); g.map = EntryIcon(e); }
                // the name moves right of the icon when there is one
                if (label != null) label.rectTransform.offsetMin = new Vector2(shown ? b.GetComponent<RectTransform>().rect.height * 1.3f + 10f : 0f, label.rectTransform.offsetMin.y);
            }
        }
    }

    /// <summary>A map's neon icon (the map window and the map buttons).</summary>
    public class UIMapIcon : MaskableGraphic
    {
        public int map;   // Maps.NeonDash / DarkMageCastle, or Gauntlet / CastleTall (the full-track maps)
        public const int Gauntlet = 100, CastleTall = 101;
        /// <summary>The mode window's own symbols (developer 2026-12-01: every mode its unique icon, not a map's).</summary>
        public const int ModeFull = 110, ModeSprint = 111, ModeMarathon = 112;
        float t;

        void Update()
        {
            t += Time.unscaledDeltaTime;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            float s = r.height;
            Vector2 o = new Vector2(r.center.x, r.yMin);
            System.Func<float, float, Vector2> P = (x, y) => o + new Vector2(x * s, y * s);
            if (map == ModeFull)
            {
                // FULL 2.5 KM: an obstacle course - two hurdles, a jump arc over them, a waving checkered flag at the end
                Color cyan = new Color(0.13f, 0.9f, 1f), mag = new Color(1f, 0.24f, 0.66f), yel = new Color(1f, 0.85f, 0.25f), white = new Color(0.95f, 0.97f, 1f);
                Bar(vh, P(-0.78f, 0.12f), P(0.78f, 0.12f), 3f, cyan);
                for (int i = 0; i < 2; i++)
                {
                    float hx = -0.5f + i * 0.5f;
                    Bar(vh, P(hx - 0.1f, 0.12f), P(hx - 0.1f, 0.38f), 3f, mag);
                    Bar(vh, P(hx + 0.1f, 0.12f), P(hx + 0.1f, 0.38f), 3f, mag);
                    Bar(vh, P(hx - 0.14f, 0.38f), P(hx + 0.14f, 0.38f), 4f, mag);
                }
                // the dotted jump arc over the hurdles, a dot running along it
                for (int i = 0; i < 9; i++)
                {
                    float u = i / 8f, x = -0.72f + u * 0.97f, y = 0.18f + Mathf.Sin(u * Mathf.PI) * 0.5f;
                    Bar(vh, P(x - 0.015f, y), P(x + 0.015f, y), 3f, new Color(yel.r, yel.g, yel.b, 0.5f));
                }
                float run = Mathf.Repeat(t * 0.5f, 1f);
                Ring(vh, P(-0.72f + run * 0.97f, 0.18f + Mathf.Sin(run * Mathf.PI) * 0.5f), 0.045f * s, 3f, yel);
                // the finish flag: a pole and a 3 x 2 checkered cloth that ripples
                Bar(vh, P(0.55f, 0.12f), P(0.55f, 0.95f), 2.5f, white);
                for (int cx = 0; cx < 3; cx++)
                    for (int cy = 0; cy < 2; cy++)
                    {
                        if ((cx + cy) % 2 == 1) continue;
                        float wave = Mathf.Sin(t * 5f + cx * 1.2f) * 0.025f;
                        float x0 = 0.56f + cx * 0.07f, y0 = 0.8f - cy * 0.07f + wave;
                        Bar(vh, P(x0, y0 + 0.035f), P(x0 + 0.07f, y0 + 0.035f), 0.07f * s, white);
                    }
                Bar(vh, P(0.56f, 0.87f + Mathf.Sin(t * 5f) * 0.025f), P(0.77f, 0.87f + Mathf.Sin(t * 5f + 2.4f) * 0.025f), 1.5f, white);
                Bar(vh, P(0.56f, 0.73f + Mathf.Sin(t * 5f) * 0.025f), P(0.77f, 0.73f + Mathf.Sin(t * 5f + 2.4f) * 0.025f), 1.5f, white);
            }
            else if (map == ModeSprint)
            {
                // SPRINT 1 KM: a lightning bolt racing right, speed lines streaming past it
                Color cyan = new Color(0.13f, 0.9f, 1f), yel = new Color(1f, 0.85f, 0.25f);
                for (int i = 0; i < 5; i++)
                {
                    float y = 0.18f + i * 0.17f, len = 0.25f + (i % 2) * 0.15f;
                    float x = 0.75f - Mathf.Repeat(t * 1.8f + i * 0.37f, 1.6f);
                    float a0 = Mathf.Max(-0.78f, x), a1 = Mathf.Min(0.78f, x + len);
                    if (a1 > a0) Bar(vh, P(a0, y), P(a1, y), 2f, new Color(cyan.r, cyan.g, cyan.b, 0.55f));
                }
                float j = Mathf.Sin(t * 14f) * 0.012f;   // a little buzz
                Vector2[] bolt = { P(0.12f + j, 0.95f), P(-0.16f + j, 0.48f), P(0.04f + j, 0.48f), P(-0.12f + j, 0.05f), P(0.22f + j, 0.58f), P(0.02f + j, 0.58f), P(0.12f + j, 0.95f) };
                for (int i = 0; i < bolt.Length - 1; i++) Bar(vh, bolt[i], bolt[i + 1], 3.5f, yel);
            }
            else if (map == ModeMarathon)
            {
                // GALAXY RUN: a stickman on a hoverboard streaking past a ringed planet, stars around
                Color cyan = new Color(0.13f, 0.9f, 1f), mag = new Color(1f, 0.24f, 0.66f), gold = new Color(1f, 0.78f, 0.35f), white = new Color(0.95f, 0.97f, 1f);
                Vector2 pc = P(-0.45f, 0.62f);
                Ring(vh, pc, 0.22f * s, 3f, gold);
                for (int i = 0; i < 20; i++)   // the ring round it, tilted
                {
                    float a0 = i * Mathf.PI * 2f / 20f, a1 = (i + 1) * Mathf.PI * 2f / 20f;
                    Vector2 e0 = new Vector2(Mathf.Cos(a0) * 0.4f, Mathf.Sin(a0) * 0.09f), e1 = new Vector2(Mathf.Cos(a1) * 0.4f, Mathf.Sin(a1) * 0.09f);
                    Bar(vh, pc + Rot(e0, 0.3f) * s, pc + Rot(e1, 0.3f) * s, 2f, new Color(gold.r, gold.g, gold.b, 0.7f));
                }
                for (int i = 0; i < 6; i++)   // twinkling stars
                {
                    float tw = 0.5f + 0.5f * Mathf.Sin(t * 3f + i * 1.7f);
                    Vector2 sp = P(-0.7f + (i * 0.29f) % 1.4f, 0.15f + (i * 0.37f) % 0.8f);
                    Bar(vh, sp - new Vector2(0.02f * s, 0f), sp + new Vector2(0.02f * s, 0f), 2.5f, new Color(1f, 1f, 1f, tw));
                }
                float bob = Mathf.Sin(t * 3f) * 0.03f;
                Vector2 bd = P(0.25f, 0.28f + bob);
                // speed streaks behind the board
                for (int i = 0; i < 3; i++)
                {
                    float y = 0.2f + i * 0.07f + bob, len = Mathf.Repeat(t * 1.5f + i * 0.3f, 1f) * 0.35f;
                    Bar(vh, P(-0.15f - len, y), P(-0.05f, y), 2f, new Color(cyan.r, cyan.g, cyan.b, 0.5f));
                }
                // the board: deck + upturned nose, a flame at the tail
                Bar(vh, bd + new Vector2(-0.28f * s, 0f), bd + new Vector2(0.24f * s, 0f), 4f, cyan);
                Bar(vh, bd + new Vector2(0.24f * s, 0f), bd + new Vector2(0.32f * s, 0.05f * s), 4f, cyan);
                Bar(vh, bd + new Vector2(-0.3f * s, 0f), bd + new Vector2(-0.4f * s, 0f), 5f, new Color(1f, 0.55f, 0.25f, 0.6f + 0.4f * Mathf.Sin(t * 20f)));
                // the rider: knees bent, arms out
                Vector2 hip = bd + new Vector2(0f, 0.22f * s), neck = hip + new Vector2(0.04f * s, 0.2f * s);
                Bar(vh, hip, neck, 3f, white);
                Ring(vh, neck + new Vector2(0.02f * s, 0.08f * s), 0.065f * s, 2.5f, white);
                Bar(vh, hip, bd + new Vector2(0.12f * s, 0.11f * s), 3f, white); Bar(vh, bd + new Vector2(0.12f * s, 0.11f * s), bd + new Vector2(0.1f * s, 0.01f * s), 3f, white);
                Bar(vh, hip, bd + new Vector2(-0.12f * s, 0.1f * s), 3f, white); Bar(vh, bd + new Vector2(-0.12f * s, 0.1f * s), bd + new Vector2(-0.13f * s, 0.01f * s), 3f, white);
                Vector2 sh = Vector2.Lerp(hip, neck, 0.85f);
                Bar(vh, sh, sh + new Vector2(0.16f * s, 0.05f * s), 3f, mag); Bar(vh, sh, sh + new Vector2(-0.16f * s, -0.02f * s), 3f, mag);
            }
            else if (map == Maps.Galaxy)
            {
                // GALAXY: a turning spiral galaxy, a little planet and stars
                Color arm = new Color(0.75f, 0.45f, 1f), core = new Color(1f, 0.85f, 0.6f), blue = new Color(0.35f, 0.7f, 1f);
                Vector2 c = P(0f, 0.5f);
                for (int a = 0; a < 2; a++)
                {
                    Vector2 prev = c;
                    for (int i = 1; i < 22; i++)
                    {
                        float th = i * 0.28f + a * Mathf.PI + t * 0.8f, rr = i * 0.018f;
                        Vector2 pt = c + new Vector2(Mathf.Cos(th) * rr, Mathf.Sin(th) * rr * 0.6f) * s;
                        Bar(vh, prev, pt, 3f - i * 0.1f, new Color(arm.r, arm.g, arm.b, 1f - i / 26f));
                        prev = pt;
                    }
                }
                Ring(vh, c, 0.05f * s, 4f, core);
                Ring(vh, P(0.55f, 0.82f), 0.09f * s, 3f, blue);
                for (int i = 0; i < 5; i++)
                {
                    float tw = 0.5f + 0.5f * Mathf.Sin(t * 2.5f + i * 2.1f);
                    Vector2 sp = P(-0.7f + i * 0.33f, 0.12f + (i % 3) * 0.33f);
                    Bar(vh, sp - new Vector2(0.018f * s, 0f), sp + new Vector2(0.018f * s, 0f), 2.5f, new Color(1f, 1f, 1f, tw));
                }
            }
            else if (map == Maps.DarkMageCastle)
            {
                Color edge = new Color(0.45f, 0.78f, 1f), stone = new Color(0.3f, 0.35f, 0.85f), violet = new Color(0.55f, 0.35f, 1f);
                // a castle hall: floor bricks, two columns, a pointed window with the moon, a flame
                Bar(vh, P(-0.7f, 0.12f), P(0.7f, 0.12f), 3f, stone);
                for (int i = 0; i < 6; i++) Bar(vh, P(-0.7f + i * 0.28f, 0.12f), P(-0.7f + i * 0.28f, 0.02f), 2f, stone);
                Bar(vh, P(-0.5f, 0.12f), P(-0.5f, 0.9f), 3f, stone);
                Bar(vh, P(0.5f, 0.12f), P(0.5f, 0.9f), 3f, stone);
                Bar(vh, P(-0.6f, 0.9f), P(0.6f, 0.9f), 3f, edge);
                Bar(vh, P(-0.18f, 0.3f), P(-0.18f, 0.6f), 3f, edge);
                Bar(vh, P(0.18f, 0.3f), P(0.18f, 0.6f), 3f, edge);
                Bar(vh, P(-0.18f, 0.6f), P(0f, 0.8f), 3f, edge);
                Bar(vh, P(0.18f, 0.6f), P(0f, 0.8f), 3f, edge);
                Ring(vh, P(0.06f, 0.6f), 0.06f * s, 2.5f, new Color(0.9f, 0.92f, 1f));
                float f = 0.06f + Mathf.Sin(t * 9f) * 0.015f;
                Bar(vh, P(-0.38f, 0.55f), P(-0.38f, 0.55f + f), 6f, violet);   // a torch flickering
                Bar(vh, P(0.38f, 0.55f), P(0.38f, 0.55f + f), 6f, violet);
            }
            else if (map == CastleTall)
            {
                // DARK MAGE CASTLE 2.5 km: three stacked floors, a chandelier swinging between them, torches
                Color edge = new Color(0.45f, 0.78f, 1f), stone = new Color(0.3f, 0.35f, 0.85f), violet = new Color(0.55f, 0.35f, 1f), gold = new Color(1f, 0.78f, 0.35f);
                Bar(vh, P(-0.75f, 0.08f), P(0.75f, 0.08f), 3f, stone);
                Bar(vh, P(-0.1f, 0.42f), P(0.75f, 0.42f), 3f, edge);
                Bar(vh, P(-0.75f, 0.76f), P(0.3f, 0.76f), 3f, edge);
                Bar(vh, P(-0.75f, 0.08f), P(-0.75f, 0.98f), 2f, stone);
                Bar(vh, P(0.75f, 0.08f), P(0.75f, 0.98f), 2f, stone);
                float a = Mathf.Sin(t * 2.2f) * 0.5f;
                Vector2 pv = P(-0.35f, 0.72f), ring = pv + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * 0.24f * s;
                Bar(vh, pv, ring, 2f, gold);
                Bar(vh, ring - new Vector2(0.09f * s, 0f), ring + new Vector2(0.09f * s, 0f), 3f, gold);
                float f = 0.05f + Mathf.Sin(t * 9f) * 0.015f;
                Bar(vh, P(0.5f, 0.55f), P(0.5f, 0.55f + f), 6f, violet);
                Bar(vh, P(-0.5f, 0.88f), P(-0.5f, 0.88f + f), 6f, violet);
                Bar(vh, P(0.3f, 0.2f), P(0.3f, 0.2f + f), 6f, violet);
            }
            else if (map == Maps.SpartaSprint)
            {
                // SPARTA: a bronze aspis with a red lambda, a spear behind it, the dusk road
                Color bronze = new Color(0.88f, 0.66f, 0.37f), red = new Color(0.8f, 0.15f, 0.22f), dusk = new Color(0.55f, 0.3f, 0.18f);
                Bar(vh, P(-0.75f, 0.1f), P(0.75f, 0.1f), 3f, dusk);
                float bob = Mathf.Sin(t * 2f * Mathf.PI * 128f / 120f) * 0.02f;   // on the beat
                Bar(vh, P(0.5f, 0.1f), P(-0.45f, 0.98f), 2.5f, new Color(0.7f, 0.6f, 0.5f));
                Bar(vh, P(-0.45f, 0.98f), P(-0.52f, 0.88f), 4f, bronze);
                Ring(vh, P(0f, 0.52f + bob), 0.32f * s, 3f, bronze);
                Bar(vh, P(-0.14f, 0.38f + bob), P(0f, 0.7f + bob), 3f, red);
                Bar(vh, P(0f, 0.7f + bob), P(0.14f, 0.38f + bob), 3f, red);
            }
            else if (map == Gauntlet)
            {
                // NEON GAUNTLET: the full track - a run of spikes, a block and an orb
                Color cyan = new Color(0.13f, 0.9f, 1f), mag = new Color(1f, 0.24f, 0.66f), yel = new Color(1f, 0.85f, 0.25f);
                Bar(vh, P(-0.75f, 0.2f), P(0.75f, 0.2f), 3f, cyan);
                for (int i = 0; i < 4; i++)
                {
                    Bar(vh, P(-0.6f + i * 0.12f, 0.2f), P(-0.54f + i * 0.12f, 0.36f), 3f, mag);
                    Bar(vh, P(-0.54f + i * 0.12f, 0.36f), P(-0.48f + i * 0.12f, 0.2f), 3f, mag);
                }
                Bar(vh, P(0.05f, 0.45f), P(0.45f, 0.45f), 3f, yel); Bar(vh, P(0.05f, 0.6f), P(0.45f, 0.6f), 3f, yel);
                Bar(vh, P(0.05f, 0.45f), P(0.05f, 0.6f), 3f, yel); Bar(vh, P(0.45f, 0.45f), P(0.45f, 0.6f), 3f, yel);
                Ring(vh, P(0.62f, 0.8f), 0.07f * s, 2.5f, yel);
            }
            else
            {
                // NEON DASH: a cyan straight with speed chevrons
                Color cyan = new Color(0.13f, 0.9f, 1f), mag = new Color(1f, 0.24f, 0.66f);
                Bar(vh, P(-0.75f, 0.2f), P(0.75f, 0.2f), 3f, cyan);
                float shift = Mathf.Repeat(t * 0.6f, 0.3f);
                for (int i = 0; i < 4; i++)
                {
                    float x = -0.55f + i * 0.3f + shift;
                    if (x > 0.65f) continue;
                    Bar(vh, P(x, 0.35f), P(x + 0.1f, 0.5f), 3f, mag);
                    Bar(vh, P(x + 0.1f, 0.5f), P(x, 0.65f), 3f, mag);
                }
                Bar(vh, P(-0.7f, 0.82f), P(0.7f, 0.82f), 2f, new Color(cyan.r, cyan.g, cyan.b, 0.4f));
            }
        }

        static Vector2 Rot(Vector2 v, float ang) { float c = Mathf.Cos(ang), sn = Mathf.Sin(ang); return new Vector2(v.x * c - v.y * sn, v.x * sn + v.y * c); }

        static void Bar(VertexHelper vh, Vector2 a, Vector2 b, float w, Color col)
        {
            Vector2 d = b - a;
            if (d.sqrMagnitude < 1e-6f) d = Vector2.up;
            Vector2 n = new Vector2(-d.y, d.x).normalized * w * 0.5f;
            int s = vh.currentVertCount;
            Color32 c = col;
            vh.AddVert(a + n, c, Vector4.zero); vh.AddVert(b + n, c, Vector4.zero);
            vh.AddVert(b - n, c, Vector4.zero); vh.AddVert(a - n, c, Vector4.zero);
            vh.AddTriangle(s, s + 1, s + 2); vh.AddTriangle(s, s + 2, s + 3);
        }

        static void Ring(VertexHelper vh, Vector2 c, float r, float w, Color col)
        {
            const int n = 16;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Bar(vh, c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, w, col);
            }
        }
    }
}
